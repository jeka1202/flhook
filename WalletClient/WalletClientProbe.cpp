// Wallet.NET v0.1: external, read-only client sampler for the pinned PE32.
// No injection, no memory writes, no DACOM hook conflict with Warehouse.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <tlhelp32.h>
#include <wincrypt.h>
#include <cstdio>
#include <cwchar>
#include <cstring>
#include <string>
#include <cstdint>
#pragma comment(lib,"advapi32.lib")
static_assert(sizeof(void*)==4,"x86 required");
static const wchar_t* expectedHash=L"74e21e7ee177d605f73361149d552381ebd8693b6ac25dcc4e110677ba778f9a";
static volatile LONG stop=0;
static BOOL WINAPI Ctrl(DWORD type){
    if(type==CTRL_C_EVENT||type==CTRL_BREAK_EVENT){InterlockedExchange(&stop,1);return TRUE;}
    return FALSE;
}
static bool HashFile(const wchar_t* path,std::wstring& result){
    HCRYPTPROV provider=0;HCRYPTHASH hash=0;
    HANDLE f=CreateFileW(path,GENERIC_READ,FILE_SHARE_READ,nullptr,OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(f==INVALID_HANDLE_VALUE)return false;
    bool ok=CryptAcquireContextW(&provider,nullptr,nullptr,PROV_RSA_AES,CRYPT_VERIFYCONTEXT)!=FALSE;
    if(ok)ok=CryptCreateHash(provider,CALG_SHA_256,0,0,&hash)!=FALSE;
    BYTE buf[32768];DWORD got=0;
    while(ok){
        if(!ReadFile(f,buf,sizeof(buf),&got,nullptr)){ok=false;break;}
        if(!got)break;
        if(!CryptHashData(hash,buf,got,0)){ok=false;break;}
    }
    BYTE digest[32]={};DWORD count=sizeof(digest);
    if(ok)ok=CryptGetHashParam(hash,HP_HASHVAL,digest,&count,0)&&count==sizeof(digest);
    if(ok){
        const wchar_t* hex=L"0123456789abcdef";
        result.clear();
        for(BYTE b:digest){result+=hex[b>>4];result+=hex[b&15];}
    }
    if(hash)CryptDestroyHash(hash);
    if(provider)CryptReleaseContext(provider,0);
    CloseHandle(f);return ok;
}
static DWORD FindGame(DWORD requested){
    HANDLE s=CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS,0);
    if(s==INVALID_HANDLE_VALUE)return 0;
    PROCESSENTRY32W p={};p.dwSize=sizeof(p);
    DWORD id=0;unsigned count=0;
    if(Process32FirstW(s,&p))do{
        if(!_wcsicmp(p.szExeFile,L"Freelancer.exe")&&(!requested||requested==p.th32ProcessID)){
            id=p.th32ProcessID;++count;
        }
    }while(Process32NextW(s,&p));
    CloseHandle(s);
    if(count!=1){fwprintf(stderr,L"Expected one Freelancer.exe; found %u. Use --pid if needed.\n",count);return 0;}
    return id;
}
template<class T>static bool Read(HANDLE p,uintptr_t address,T& value){
    SIZE_T got=0;
    return ReadProcessMemory(p,reinterpret_cast<const void*>(address),&value,sizeof(value),&got)&&got==sizeof(value);
}
static bool Validate(HANDLE process,DWORD pid){
    wchar_t path[32768]={};DWORD n=sizeof(path)/sizeof(path[0]);
    if(!QueryFullProcessImageNameW(process,0,path,&n))return false;
    std::wstring actual;
    if(!HashFile(path,actual)||actual!=expectedHash){
        fwprintf(stderr,L"Unsupported Freelancer.exe SHA256: %ls\n",actual.c_str());return false;
    }
    HANDLE m=CreateToolhelp32Snapshot(TH32CS_SNAPMODULE|TH32CS_SNAPMODULE32,pid);
    if(m==INVALID_HANDLE_VALUE)return false;
    MODULEENTRY32W me={};me.dwSize=sizeof(me);
    bool ok=Module32FirstW(m,&me)&&reinterpret_cast<uintptr_t>(me.modBaseAddr)==0x400000;
    CloseHandle(m);if(!ok)return false;
    IMAGE_DOS_HEADER dos={};IMAGE_NT_HEADERS32 pe={};
    if(!Read(process,0x400000,dos)||dos.e_magic!=IMAGE_DOS_SIGNATURE||dos.e_lfanew<=0||dos.e_lfanew>4096||
       !Read(process,0x400000+dos.e_lfanew,pe)||pe.Signature!=IMAGE_NT_SIGNATURE||
       pe.FileHeader.Machine!=IMAGE_FILE_MACHINE_I386||pe.FileHeader.TimeDateStamp!=0x00534d69||
       pe.OptionalHeader.SizeOfImage!=0x286000)return false;
    // Verified getter: mov eax,[00673364]; ret. Refuse unknown mappings.
    BYTE actualSig[6]={},expected[]={0xa1,0x64,0x33,0x67,0x00,0xc3};
    return Read(process,0x4c4ce0,actualSig)&&!memcmp(actualSig,expected,sizeof(expected));
}
static void Utc(char (&out)[40]){
    SYSTEMTIME t={};GetSystemTime(&t);
    sprintf_s(out,"%04u-%02u-%02uT%02u:%02u:%02u.%03uZ",t.wYear,t.wMonth,t.wDay,t.wHour,t.wMinute,t.wSecond,t.wMilliseconds);
}
static bool ParseUInt(const wchar_t* s,unsigned min,unsigned max,unsigned& out){
    if(!s||!*s)return false;
    unsigned long long v=0;
    for(;*s;s++){
        if(*s<L'0'||*s>L'9')return false;
        v=v*10+(*s-L'0');if(v>max)return false;
    }
    if(v<min)return false;out=(unsigned)v;return true;
}
static long long Delta(int a,int b){return (long long)a-b;}
int wmain(int argc,wchar_t** argv){
    if(argc==2&&!wcscmp(argv[1],L"--self-test")){
        unsigned v=0;
        if(!ParseUInt(L"60",1,240,v)||v!=60||ParseUInt(L"999999999999999",1,240,v)||
           ParseUInt(L"-1",1,240,v)||Delta(INT32_MAX,INT32_MIN)!=4294967295LL)return 1;
        puts("PASS: bounded arguments and non-overflowing signed cash deltas");return 0;
    }
    unsigned minutes=60,pid=0;
    for(int i=1;i<argc;i++){
        if(!wcscmp(argv[i],L"--minutes")&&i+1<argc&&ParseUInt(argv[++i],1,240,minutes))continue;
        if(!wcscmp(argv[i],L"--pid")&&i+1<argc&&ParseUInt(argv[++i],1,0xffffffffu,pid))continue;
        fwprintf(stderr,L"Usage: WalletClientProbe.exe [--minutes 60] [--pid 1234]\n");return 2;
    }
    pid=FindGame(pid);if(!pid)return 3;
    HANDLE p=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION|PROCESS_VM_READ|SYNCHRONIZE,FALSE,pid);
    if(!p){fprintf(stderr,"OpenProcess failed: %lu\n",GetLastError());return 4;}
    if(!Validate(p,pid)){fputs("Client fingerprint check failed; no cash sampling performed.\n",stderr);CloseHandle(p);return 5;}
    SYSTEMTIME stamp={};GetSystemTime(&stamp);
    wchar_t file[120]={};
    swprintf_s(file,L"wallet-client-%04u%02u%02u-%02u%02u%02u-%03u-%u.csv",
        stamp.wYear,stamp.wMonth,stamp.wDay,stamp.wHour,stamp.wMinute,stamp.wSecond,stamp.wMilliseconds,pid);
    // Keep files separate for each session; never overwrite existing logs.
    HANDLE h=CreateFileW(file,GENERIC_WRITE,FILE_SHARE_READ,nullptr,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(h==INVALID_HANDLE_VALUE){CloseHandle(p);return 6;}
    auto write=[&](const char* text)->bool{
        DWORD n=(DWORD)strlen(text),written=0;return WriteFile(h,text,n,&written,nullptr)&&written==n;
    };
    bool ok=write("utc,ms,pid,kind,base_id,native_cash,previous,delta\n");
    SetConsoleCtrlHandler(Ctrl,TRUE);
    wprintf(L"Read-only sampling of Freelancer PID %u. Log: %ls\nCtrl+C stops sampling.\n",pid,file);
    ULONGLONG start=GetTickCount64(),nextHeartbeat=0;
    bool prior=false;int last=0;unsigned lastBase=0;unsigned failures=0;
    while(ok&&!InterlockedCompareExchange(&stop,0,0)&&WaitForSingleObject(p,0)==WAIT_TIMEOUT){
        ULONGLONG elapsed=GetTickCount64()-start;
        if(elapsed>=(ULONGLONG)minutes*60000)break;
        int cash=0;unsigned base=0;
        if(!Read(p,0x673364,cash)||!Read(p,0x66873c,base)){
            if(++failures>=10){fputs("Repeated read failures; stopped.\n",stderr);ok=false;break;}
        }else{
            failures=0;char time[40]={},line[240]={};Utc(time);
            if(!prior||base!=lastBase){
                sprintf_s(line,"%s,%llu,%u,baseline,%u,%d,,\n",time,elapsed,pid,base,cash);
                ok=write(line);prior=true;nextHeartbeat=elapsed+5000;
            }else if(cash!=last){
                sprintf_s(line,"%s,%llu,%u,change,%u,%d,%d,%lld\n",time,elapsed,pid,base,cash,last,Delta(cash,last));
                ok=write(line);
            }else if(elapsed>=nextHeartbeat){
                sprintf_s(line,"%s,%llu,%u,heartbeat,%u,%d,,\n",time,elapsed,pid,base,cash);
                ok=write(line);nextHeartbeat=elapsed+5000;
            }
            last=cash;lastBase=base;
        }
        Sleep(100);
    }
    FlushFileBuffers(h);CloseHandle(h);CloseHandle(p);SetConsoleCtrlHandler(Ctrl,FALSE);
    wprintf(L"Sampling finished: %ls\n",file);return ok?0:7;
}
