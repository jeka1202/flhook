// FLNativeUI research v0.1. Independent native UI experiment, no network
// or wallet actions. Verified static addresses for one supplied PE32 build.
// All calls occur at the ordinary UI tick, outside the engine's list walk.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
#include <wchar.h>
#pragma comment(lib,"user32.lib")
static_assert(sizeof(void*)==4,"Freelancer is x86");
namespace {
constexpr uintptr_t IMAGE=0x400000, TICK_SITE=0x5b2938, TICK=0x59e080;
constexpr uintptr_t STATIC_VT=0x5e4d7c, TEXT_VT=0x5e4f24,
    EDIT_VT=0x5e5bd4, BUTTON_VT=0x5e622c;
constexpr unsigned ROOT_SLOTS=45;
constexpr char rootName[]="FNU_ProbeRoot";
struct Vec {float x,y,z;};
struct VTable {uintptr_t locator;uintptr_t slots[ROOT_SLOTS];};
static VTable shadow={};
static HMODULE dll=nullptr;
static wchar_t logPath[MAX_PATH]={};
static void *root=nullptr,*label=nullptr,*edit=nullptr,*button=nullptr;
static bool keyDown=false,failed=false,clickPending=false,pinned=false,installed=false;
static unsigned clicks=0,loggedEvents=0;
static LONG status=-1;
template<class T>T& field(void* p,unsigned off){return *reinterpret_cast<T*>(static_cast<unsigned char*>(p)+off);}
template<class T>T fn(uintptr_t va){return reinterpret_cast<T>(va);}
using FindFn=void*(__cdecl*)(const char*);
using CreateFn=void*(__cdecl*)(const char*,const char*,void*,const void*);
using InitStatic=void(__thiscall*)(void*,const char*,const Vec&,const char*,const Vec&,int,int,int,int,int,int,int,int,int,int,const Vec&);
using TextFn=void*(__thiscall*)(void*,const char*,const char*,const Vec&,const char*,float,float,float,unsigned,int,unsigned,bool);
using EditFn=void*(__thiscall*)(void*,const char*,const Vec&,float,float,const void*);
using ButtonFn=void*(__thiscall*)(void*,const char*,const char*,const Vec&,const Vec&,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned);
using EventFn=int(__thiscall*)(void*,int,unsigned,unsigned);
using PosFn=void(__thiscall*)(void*,const Vec&);
using IntFn=void(__thiscall*)(void*,int);
using Method=void(__thiscall*)(void*);
using DestroyFn=void(__cdecl*)(void*);
using TickFn=void(__cdecl*)(double);
static void Log(const char* s){
    if(!logPath[0])return;
    HANDLE f=CreateFileW(logPath,FILE_APPEND_DATA,FILE_SHARE_READ|FILE_SHARE_WRITE,nullptr,OPEN_ALWAYS,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(f==INVALID_HANDLE_VALUE)return;
    DWORD n;WriteFile(f,s,(DWORD)strlen(s),&n,nullptr);WriteFile(f,"\r\n",2,&n,nullptr);CloseHandle(f);
}
static void* Find(const char* n){return fn<FindFn>(0x59da10)(n);}
static bool Is(void* p,uintptr_t table,void* parent){
    return p&&field<uintptr_t>(p,0)==table&&field<void*>(p,4)==parent;
}
static bool OwnRoot(){
    return root&&Find(rootName)==root&&field<void*>(root,4)==nullptr&&
       (field<uintptr_t>(root,0)==STATIC_VT||field<uintptr_t>(root,0)==reinterpret_cast<uintptr_t>(shadow.slots));
}
static void Reset(){root=label=edit=button=nullptr;clickPending=false;}
static void Show(void* p,bool yes){
    auto& flags=field<unsigned char>(p,0x6c);
    flags=static_cast<unsigned char>(yes?(flags|3):(flags&~3));
}
static bool SetText(void* p,const wchar_t* s){
    if(!Is(p,TEXT_VT,root)||*reinterpret_cast<uintptr_t*>(TEXT_VT+0xa8)!=0x58b360)return false;
    fn<EventFn>(0x58b360)(p,0x1d,reinterpret_cast<unsigned>(s),0);return true;
}
static int __fastcall RootEvent(void* self,void*,int op,unsigned sender,unsigned arg){
    // No unknown pointer dereference, no custom action while traversing UI.
    if(self==root&&sender&&(sender==reinterpret_cast<unsigned>(button)||sender==reinterpret_cast<unsigned>(edit))){
        if(loggedEvents<80){
            char s[100];sprintf_s(s,"Native event: control=%s op=%02x",sender==reinterpret_cast<unsigned>(button)?"button":"edit",op);
            Log(s);++loggedEvents;
        }
        if(sender==reinterpret_cast<unsigned>(button)&&(op==0x1a||op==0x26)){
            clickPending=true;return 1;
        }
    }
    return fn<EventFn>(0x589050)(self,op,sender,arg);
}
static void Close(){
    if(!OwnRoot()){Reset();return;}
    void* p=root;
    Show(p,false);
    field<uintptr_t>(p,0)=STATIC_VT; // undo instance-local dispatch before stock destruction
    Reset();
    // Stock recursive teardown used by BriefingParentWindow.
    fn<DestroyFn>(0x43d2a0)(p);
    Log("Independent root destroyed.");
}
static void Fail(){
    failed=true;
    __try{Close();}__except(EXCEPTION_EXECUTE_HANDLER){Reset();}
    Log("Probe disabled after native fault; original UI tick retained.");
}
static void* AddText(const char* name,const wchar_t* text,float x,float y,float width){
    Vec pos={x,y,-1.0f};
    auto p=fn<TextFn>(0x5a0e30)(root,name,"ItemName",pos,nullptr,width,.045f,1.0f,0,1,0,true);
    if(!Is(p,TEXT_VT,root)||!SetText(p,text))return nullptr;
    Show(p,true);return p;
}
static bool Open(){
    if(Find(rootName))return false;
    root=fn<CreateFn>(0x59db20)(rootName,"StaticControl",nullptr,nullptr);
    if(!Is(root,STATIC_VT,nullptr)||Find(rootName)!=root){Reset();return false;}
    Show(root,false);
    // Same ABI as 43D222 (top-level BriefingParentWindow). Model is the
    // original prompt frame used at 472B7E; no new model or overlay.
    Vec pos={0,0,-1.7f},zero={0,0,0};
    fn<InitStatic>(0x588540)(root,"Interface\\NeuroNet\\errorexplanation.cmp",
        pos,nullptr,zero,0,0,0,1,0,0,1,0,0,0,zero);
    fn<PosFn>(0x5896b0)(root,zero);
    // Confirm actual native class before every additional control.
    if(!AddText("FNU_Title",L"FLNativeUI | Independent window",-.46f,.17f,.92f))return false;
    if(!AddText("FNU_InputLabel",L"Native edit: type up to 20 digits",-.42f,.07f,.84f))return false;
    Vec editPos={-.32f,.015f,-1.0f};
    // Identical calling convention and style pointer as LoadSave_Edit2 (486739).
    edit=fn<EditFn>(0x5a1900)(root,"FNU_Edit",editPos,.64f,.04f,reinterpret_cast<const void*>(0x5c8ce0));
    if(!Is(edit,EDIT_VT,root))return false;
    fn<IntFn>(0x57bdb0)(edit,20);
    if(field<int>(edit,0x510)!=20)return false;
    Vec buttonPos={0,-.10f,-1.0f},buttonSize={.12f,.035f,0};
    // Stock RichTextWireButtonControl, IDS 0x411 as used by NN_Prompt.
    button=fn<ButtonFn>(0x5a1950)(root,"FNU_Button","ui_select_item",buttonPos,buttonSize,0,0,0x411,0,0,0);
    if(!Is(button,BUTTON_VT,root))return false;
    Show(button,true);
    label=AddText("FNU_Result",L"Click the native button | F11 closes",-.46f,-.20f,.92f);
    if(!label)return false;
    // Only our root instance gets a private vtable. The 45 entries and
    // boundary at 5E4E30 were checked against the actual binary.
    shadow.locator=*reinterpret_cast<uintptr_t*>(STATIC_VT-4);
    memcpy(shadow.slots,reinterpret_cast<void*>(STATIC_VT),sizeof(shadow.slots));
    if(shadow.slots[0xa8/4]!=0x589050)return false;
    shadow.slots[0xa8/4]=reinterpret_cast<uintptr_t>(&RootEvent);
    field<uintptr_t>(root,0)=reinterpret_cast<uintptr_t>(shadow.slots);
    Show(root,true);
    fn<Method>(0x57c750)(edit); // same native activation as stock LoadSave_Edit2
    clicks=loggedEvents=0;
    char line[160];sprintf_s(line,"Independent window created: root=%08X edit=%08X button=%08X max=%d",
       (unsigned)STATIC_VT,(unsigned)EDIT_VT,(unsigned)BUTTON_VT,field<int>(edit,0x510));Log(line);
    return true;
}
static bool Foreground(){
    DWORD pid=0;GetWindowThreadProcessId(GetForegroundWindow(),&pid);
    return pid==GetCurrentProcessId();
}
static void Probe(){
    if(!pinned){
        HMODULE h=nullptr;
        if(!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS|GET_MODULE_HANDLE_EX_FLAG_PIN,
           reinterpret_cast<LPCWSTR>(&Probe),&h)){failed=true;Log("Could not pin module.");return;}
        pinned=true;
    }
    bool down=(GetAsyncKeyState(VK_F11)&0x8000)!=0;
    bool pressed=down&&!keyDown&&Foreground();keyDown=down;
    if(failed)return;
    if(root&&!OwnRoot()){Reset();Log("Root removed by engine.");}
    if(!root&&!pressed)return;
    // NN_MainButton is present in the in-game NeuroNet hierarchy. No
    // dependence on NN_Dealer, inventory, any base id or Warehouse hooks.
    void* nn=Find("NN_MainButton");
    if(!nn||!(*reinterpret_cast<void**>(0x67ecac))){
        if(root)Close();return;
    }
    if(pressed){
        if(root){Close();return;}
        if(!Open()){Close();failed=true;Log("Native creation failed; probe disabled.");return;}
    }
    if(clickPending&&OwnRoot()){
        clickPending=false;++clicks;
        wchar_t text[100];swprintf_s(text,L"Native click received: %u | F11 closes",clicks);
        if(!SetText(label,text))Fail();
    }
}
static void __cdecl Frame(double elapsed){
    __try{Probe();}__except(EXCEPTION_EXECUTE_HANDLER){Fail();}
    fn<TickFn>(TICK)(elapsed);
}
static bool Match(uintptr_t a,const unsigned char* s,size_t n){return memcmp(reinterpret_cast<void*>(a),s,n)==0;}
static bool Patch(uintptr_t oldTarget,uintptr_t newTarget){
    unsigned char oldBytes[5]={0xe8},newBytes[5]={0xe8};
    uint32_t a=(uint32_t)(oldTarget-(TICK_SITE+5)),b=(uint32_t)(newTarget-(TICK_SITE+5));
    memcpy(oldBytes+1,&a,4);memcpy(newBytes+1,&b,4);
    if(!Match(TICK_SITE,oldBytes,5))return false;
    DWORD prot=0,ignore=0;
    if(!VirtualProtect(reinterpret_cast<void*>(TICK_SITE),5,PAGE_EXECUTE_READWRITE,&prot))return false;
    bool ok=Match(TICK_SITE,oldBytes,5);
    if(ok){memcpy(reinterpret_cast<void*>(TICK_SITE),newBytes,5);FlushInstructionCache(GetCurrentProcess(),reinterpret_cast<void*>(TICK_SITE),5);}
    VirtualProtect(reinterpret_cast<void*>(TICK_SITE),5,prot,&ignore);return ok;
}
static bool Init(){
    wchar_t path[MAX_PATH]={};DWORD n=GetModuleFileNameW(nullptr,path,MAX_PATH);
    if(!n||n>=MAX_PATH)return false;
    wchar_t* tail=wcsrchr(path,L'\\');
    if(!tail||_wcsicmp(tail+1,L"Freelancer.exe"))return false;
    tail[1]=0;
    if(wcslen(path)+wcslen(L"FLNativeUI.log")>=MAX_PATH)return false;
    wcscpy_s(logPath,path);wcscat_s(logPath,L"FLNativeUI.log");
    HMODULE exe=GetModuleHandleW(nullptr);
    if(reinterpret_cast<uintptr_t>(exe)!=IMAGE)return false;
    auto dos=reinterpret_cast<IMAGE_DOS_HEADER*>(exe);
    if(dos->e_magic!=IMAGE_DOS_SIGNATURE||dos->e_lfanew<=0||dos->e_lfanew>4096)return false;
    auto pe=reinterpret_cast<IMAGE_NT_HEADERS32*>(IMAGE+dos->e_lfanew);
    if(pe->Signature!=IMAGE_NT_SIGNATURE||pe->FileHeader.Machine!=IMAGE_FILE_MACHINE_I386||
       pe->FileHeader.TimeDateStamp!=0x00534d69||pe->OptionalHeader.SizeOfImage!=0x286000)return false;
    static const unsigned char sFind[]={0x53,0x56,0x8b,0x35,0xe8,0xdb,0x67,0x00,0x85,0xf6,0x57,0x74};
    static const unsigned char sCreate[]={0x53,0x55,0x8b,0x6c,0x24,0x10,0x33,0xdb,0x56,0x33,0xc0,0x3b};
    static const unsigned char sStatic[]={0x8b,0x44,0x24,0x04,0x83,0xec,0x3c,0x53,0x55,0x56,0x33,0xdb};
    static const unsigned char sPos[]={0x83,0xec,0x18,0x53,0x56,0x8b,0xf1,0x57,0x8b,0x7c,0x24,0x28};
    static const unsigned char sText[]={0x8b,0x44,0x24,0x04,0x56,0x6a,0x00,0x51,0x68,0xfc,0x73,0x5d};
    static const unsigned char sEdit[]={0x83,0xec,0x0c,0x8b,0x54,0x24,0x18,0x8b,0x44,0x24,0x1c,0x56};
    static const unsigned char sMax[]={0x8b,0x44,0x24,0x04,0x85,0xc0,0x7c,0x06,0x89,0x81,0x10,0x05};
    static const unsigned char sActivate[]={0x56,0x8b,0xf1,0x8a,0x56,0x6c,0x57,0x80,0xca,0x03,0x8d,0xbe};
    static const unsigned char sButton[]={0x8b,0x44,0x24,0x04,0x56,0x6a,0x00,0x51,0x68,0x64,0x5f,0x5e};
    static const unsigned char sDestroy[]={0x57,0x8b,0x7c,0x24,0x08,0x85,0xff,0x74,0x2a,0x8b,0x47,0x0c};
    static const unsigned char sTick[]={0xd9,0x05,0xe8,0xdc,0x67,0x00,0xdc,0x44,0x24,0x04,0xd8,0x15};
    if(!Match(0x59da10,sFind,sizeof(sFind))||!Match(0x59db20,sCreate,sizeof(sCreate))||
       !Match(0x588540,sStatic,sizeof(sStatic))||!Match(0x5896b0,sPos,sizeof(sPos))||
       !Match(0x5a0e30,sText,sizeof(sText))||!Match(0x5a1900,sEdit,sizeof(sEdit))||
       !Match(0x57bdb0,sMax,sizeof(sMax))||!Match(0x57c750,sActivate,sizeof(sActivate))||
       !Match(0x5a1950,sButton,sizeof(sButton))||!Match(0x43d2a0,sDestroy,sizeof(sDestroy))||
       !Match(TICK,sTick,sizeof(sTick))||*reinterpret_cast<uintptr_t*>(STATIC_VT+0xa8)!=0x589050||
       *reinterpret_cast<uintptr_t*>(TEXT_VT+0xa8)!=0x58b360){
        Log("Unsupported or modified executable; no patch.");return false;
    }
    installed=Patch(TICK,reinterpret_cast<uintptr_t>(&Frame));
    Log(installed?"FLNativeUI research loaded: F11 independent native test.":"UI tick call site occupied or unpatchable; no probe.");
    return installed;
}
}
extern "C" __declspec(dllexport) LONG __cdecl FLNativeUIStatus(){return status;}
BOOL WINAPI DllMain(HINSTANCE h,DWORD why,LPVOID reserved){
    if(why==DLL_PROCESS_ATTACH){
        dll=h;DisableThreadLibraryCalls(h);
        __try{status=Init()?1:-1;}__except(EXCEPTION_EXECUTE_HANDLER){status=-1;}
    }else if(why==DLL_PROCESS_DETACH&&!reserved&&installed&&!pinned){
        Patch(reinterpret_cast<uintptr_t>(&Frame),TICK);
    }
    return TRUE;
}
