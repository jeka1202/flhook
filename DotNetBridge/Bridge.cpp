#include "Abi.h"
#include "GameApi.h"
#include <metahost.h>
#include <wincrypt.h>
#include <cwchar>
#include <cstring>
#include <cstdio>
#pragma comment(lib,"mscoree.lib")
#pragma comment(lib,"advapi32.lib")
typedef int (__stdcall *CommandCallback)(unsigned int,const wchar_t*);
typedef void (__cdecl *PrintFn)(unsigned int,std::wstring,...);
static HMODULE moduleHandle;
static DWORD gameThread=0;
static LONG state=0; // 0 not started, 1 initializing, 2 ready, -1 failed
static CommandCallback callback=nullptr;
static PrintFn printFn=nullptr;
static PLUGIN_RETURNCODE returncode=DEFAULT_RETURNCODE;
static bool inCommand=false;
static unsigned int activeClient=0;
BOOL WINAPI DllMain(HINSTANCE h,DWORD reason,LPVOID) {
    if(reason==DLL_PROCESS_ATTACH) { moduleHandle=h; DisableThreadLibraryCalls(h); }
    return TRUE;
}
static std::wstring Directory(HMODULE h) {
    wchar_t path[32768]; DWORD n=GetModuleFileNameW(h,path,32768);
    if(!n || n>=32768) return L"";
    std::wstring s(path,n); size_t p=s.find_last_of(L"\\/");
    return p==std::wstring::npos?L"":s.substr(0,p+1);
}
static void Log(const char* text) {
    OutputDebugStringA(text);
    std::wstring path=Directory(moduleHandle)+L"FLBridge.log";
    HANDLE f=CreateFileW(path.c_str(),FILE_APPEND_DATA,FILE_SHARE_READ|FILE_SHARE_WRITE,
        nullptr,OPEN_ALWAYS,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(f!=INVALID_HANDLE_VALUE) {
        DWORD written; WriteFile(f,text,(DWORD)strlen(text),&written,nullptr);
        WriteFile(f,"\r\n",2,&written,nullptr); CloseHandle(f);
    }
}
static bool HashMatches(HMODULE hook,const char* expected,std::string* diagnostic=nullptr) {
    if(diagnostic) *diagnostic="module not loaded";
    if(!hook) return false;
    wchar_t path[32768]; DWORD n=GetModuleFileNameW(hook,path,32768);
    if(!n || n>=32768) {if(diagnostic)*diagnostic="GetModuleFileNameW failed";return false;}
    if(diagnostic){char name[32768]={};WideCharToMultiByte(CP_UTF8,0,path,-1,name,sizeof(name),nullptr,nullptr);*diagnostic=std::string("loaded path=")+name;}
    HANDLE f=CreateFileW(path,GENERIC_READ,FILE_SHARE_READ|FILE_SHARE_DELETE,nullptr,
        OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(f==INVALID_HANDLE_VALUE){if(diagnostic)*diagnostic+="; open error="+std::to_string(GetLastError());return false;}
    HCRYPTPROV prov=0; HCRYPTHASH hash=0; bool ok=false;
    if(CryptAcquireContextW(&prov,nullptr,nullptr,PROV_RSA_AES,CRYPT_VERIFYCONTEXT) &&
       CryptCreateHash(prov,CALG_SHA_256,0,0,&hash)) {
        BYTE buffer[8192]; DWORD got; bool readOk=true;
        for(;;) {
            if(!ReadFile(f,buffer,sizeof(buffer),&got,nullptr)) {readOk=false;break;}
            if(!got) break;
            if(!CryptHashData(hash,buffer,got,0)) {readOk=false;break;}
        }
        BYTE digest[32]; DWORD len=sizeof(digest);
        if(readOk && CryptGetHashParam(hash,HP_HASHVAL,digest,&len,0) && len==32) {
            char hex[65]; const char* digits="0123456789abcdef";
            for(int i=0;i<32;i++) {hex[i*2]=digits[digest[i]>>4];hex[i*2+1]=digits[digest[i]&15];}
            hex[64]=0; ok=strcmp(hex,expected)==0;
            if(diagnostic)*diagnostic+=std::string("; actual SHA256=")+hex;
        }
    }
    if(diagnostic&&diagnostic->find("actual SHA256=")==std::string::npos)*diagnostic+="; hash calculation failed";
    if(hash) CryptDestroyHash(hash); if(prov) CryptReleaseContext(prov,0); CloseHandle(f);
    return ok;
}
static bool SupportedHook(HMODULE hook) {
#ifdef BRIDGE_SMOKE_TEST
    return hook && GetProcAddress(hook,"BridgeSmokeMarker")!=nullptr;
#else
    return HashMatches(hook,"7167eb81c20d90ce5e81d5eeec3c90af4e229cab7a77b19b1c16fe71317143ac");
#endif
}
#include "GameApi.inc"
static void ResetPurchase(unsigned client);
#include "Telemetry.inc"
#include "Events.inc"
#include "Extended.inc"
#include "Industry.inc"
#include "RawHooks.inc"
#include "Stock.inc"
#include "Control.inc"
extern "C" int __stdcall FLBridge_Register(CommandCallback fn) {
    if(state!=1 || GetCurrentThreadId()!=gameThread || callback || !fn) return 0;
    callback=fn; return 1;
}
extern "C" int __stdcall FLBridge_Reply(unsigned int client,const wchar_t* text) {
    if(state!=2 || !inCommand || client!=activeClient || gameThread!=GetCurrentThreadId() || !printFn || !text) return 0;
    if(wcsnlen_s(text,1025)>1024) return 0;
    try { printFn(client,std::wstring(L"%ls"),text); return 1; }
    catch(...) {Log("Reply failed");return 0;}
}
static bool StartClr() {
    ICLRMetaHost* meta=nullptr; ICLRRuntimeInfo* info=nullptr; ICLRRuntimeHost* host=nullptr;
    HRESULT hr=CLRCreateInstance(CLSID_CLRMetaHost,IID_ICLRMetaHost,(void**)&meta);
    if(SUCCEEDED(hr)) hr=meta->GetRuntime(L"v4.0.30319",IID_ICLRRuntimeInfo,(void**)&info);
    BOOL loadable=FALSE;
    if(SUCCEEDED(hr)) hr=info->IsLoadable(&loadable);
    if(SUCCEEDED(hr) && !loadable) hr=E_FAIL;
    if(SUCCEEDED(hr)) hr=info->GetInterface(CLSID_CLRRuntimeHost,IID_ICLRRuntimeHost,(void**)&host);
    if(SUCCEEDED(hr)) hr=host->Start();
    std::wstring root=Directory(moduleHandle)+L"..\\FLHook.NET\\";
    wchar_t full[32768];
    DWORD n=GetFullPathNameW(root.c_str(),32768,full,nullptr);
    if(n && n<32768) root.assign(full,n);
    std::wstring assembly=root+L"FLHook.NET.dll";
    char diag[256];
    sprintf_s(diag,sizeof(diag),"CLR host startup HRESULT=0x%08lX; managed assembly exists=%d",(unsigned long)hr,GetFileAttributesW(assembly.c_str())!=INVALID_FILE_ATTRIBUTES);
    Log(diag);
    DWORD result=1;
    if(SUCCEEDED(hr)) hr=host->ExecuteInDefaultAppDomain(assembly.c_str(),
        L"FLHook.NET.Bootstrap",L"Initialize",root.c_str(),&result);
    sprintf_s(diag,sizeof(diag),"ExecuteInDefaultAppDomain HRESULT=0x%08lX result=%lu callback=%d",(unsigned long)hr,(unsigned long)result,callback!=nullptr);
    Log(diag);
    if(host) host->Release(); if(info) info->Release(); if(meta) meta->Release();
    if(FAILED(hr)||result!=0||!callback) {callback=nullptr;Log("CLR initialization failed; see managed log");return false;}
    Log("CLR initialized; C# command dispatcher ready");return true;
}
static int __stdcall OnUpdate() {
    returncode=DEFAULT_RETURNCODE;
    if(InterlockedCompareExchange(&state,1,0)==0) {
        gameThread=GetCurrentThreadId();
        bool ok=false; try {InitCommon();ok=StartClr();} catch(...) {Log("CLR initialization exception");}
        InterlockedExchange(&state,ok?2:-1);
    }
    TickEvents();
    return 0;
}
// Trace slash-command routing only (never log arguments or normal chat).
static void TraceCommand(const char* stage,unsigned client,const std::wstring& text,int result=0) {
    wchar_t token[81]={};size_t n=0;
    for(wchar_t ch:text) {
        if(n>=80 || ch==L' ' || ch==L'\t' || ch==L'\r' || ch==L'\n')break;
        token[n++]=ch;
    }
    char utf8[325]={};
    WideCharToMultiByte(CP_UTF8,0,token,-1,utf8,sizeof(utf8),nullptr,nullptr);
    char line[640];
    sprintf_s(line,sizeof(line),"CMD %s client=%u thread=%lu updateThread=%lu state=%ld busy=%d len=%u token=%s result=%d",
        stage,client,(unsigned long)GetCurrentThreadId(),(unsigned long)gameThread,(long)state,inCommand?1:0,
        (unsigned)text.size(),utf8,result);
    Log(line);
}
// Cleanup even when an unmanaged exception unwinds through the CLR callback.
// Do not resume game API calls after such a fault; require a server restart.
static int CallManagedCommand(unsigned client,const wchar_t* command) {
    int handled=0;
    inCommand=true;activeClient=client;
    __try {
        handled=callback(client,command);
    } __finally {
        inCommand=false;activeClient=0;
        if(AbnormalTermination()) {
            InterlockedExchange(&state,-1);
            OutputDebugStringA("FLHook.NET: command callback fault; bridge disabled until restart");
        }
    }
    return handled;
}
static bool __cdecl OnUserCommand(unsigned int client,const std::wstring& command) {
    returncode=DEFAULT_RETURNCODE;
    if(command.empty() || command[0]!=L'/' || command.size()>4096)return false;
    TraceCommand("enter",client,command);
    if(state!=2 || !callback || inCommand || GetCurrentThreadId()!=gameThread) {
        TraceCommand("blocked",client,command);return false;
    }
    int handled=0;
    try {handled=CallManagedCommand(client,command.c_str());} catch(...) {Log("Managed command callback failed; restart server");}
    TraceCommand("return",client,command,handled);
    if(handled) {returncode=SKIPPLUGINS_NOFUNCTIONCALL;return true;}
    return false;
}
__declspec(dllexport) PLUGIN_INFO* Get_PluginInfo() {
    HMODULE hook=GetModuleHandleW(L"FLHook.dll");
    if(!SupportedHook(hook)) {Log("Unsupported FLHook SHA256; bridge refused to load");return nullptr;}
    hookModule=hook;
#ifdef BRIDGE_SMOKE_TEST
    HMODULE engine=GetModuleHandleW(L"server.dll");
    engineVerified=engine && GetProcAddress(engine,"BridgeEngineMarker");
#else
    engineVerified=HashMatches(GetModuleHandleW(L"server.dll"),"e24d42c5c722dbf03a3af08ccf6da7902c62d69249f07c4e85d4bc327b66a338");
#endif
    Log(engineVerified?"Extended server.dll API enabled":"Extended server.dll API unavailable (unverified engine)");
    printFn=reinterpret_cast<PrintFn>(GetProcAddress(hook,BRIDGE_PRINT_EXPORT));
    if(!printFn) {Log("PrintUserCmdText export missing");return nullptr;}
    PLUGIN_INFO* p=new PLUGIN_INFO();
    p->sName="FLHook.NET Bridge v0.5.0 / Warehouse 0.2.1";p->sShortName="dotnet";
    p->bMayPause=false;p->bMayUnload=false;p->ePluginReturnCode=&returncode;
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnUpdate,PLUGIN_HkIServerImpl_Update,0));
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnUserCommand,PLUGIN_UserCmd_Process,0));
    AddEventHooks(p);
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&ConsoleControl,(PLUGIN_CALLBACKS)189,0));
    AddStockHooks(p);
    AddRawHooks(p);
    return p;
}
__declspec(dllexport) PLUGIN_RETURNCODE Get_PluginReturnCode(){return returncode;}
