// FLNativeUI Live v0.7. Independent native UI experiment, no network
// or wallet actions. Verified static addresses for one supplied PE32 build.
// All calls occur at the ordinary UI tick, outside the engine's list walk.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
#include "Layout.h"
#include "CargoUI.h"
#include "Models.h"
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
constexpr char rootName[]="FNU_LiveRoot";
struct Vec {float x,y,z;};
struct VTable {uintptr_t locator;uintptr_t slots[ROOT_SLOTS];};
static VTable shadow={};
static HMODULE dll=nullptr;
static wchar_t logPath[MAX_PATH]={};
static void* root=nullptr;
static bool keyDown=false,failed=false,pinned=false,installed=false;
struct Node{void* frame;void* inner;char innerId[28];void* caption;char buttonId[28],labelId[28];};
static Node nodes[live::Capacity];
static live::Layout current,incoming;
static unsigned char bytes[live::MaxBytes];
static wchar_t filePath[MAX_PATH];
static DWORD lastRead=0;
static int pending=-1,page=0,lastAction=0;
static DWORD lastClick=0;
static cargo::Display display;
static bool Demo(){return current.header.magic==0x36554c46||current.header.magic==0x37554c46;}
static const wchar_t* Caption(int i){return Demo()?display.captions[i]:current.items[i].text[page];}
static void Prepare(){
    if(Demo()){page=display.state.source;display.draw(current);}
}
static bool rejected=false;
static bool ReadLayout(){
    HANDLE f=CreateFileW(filePath,GENERIC_READ,FILE_SHARE_READ|FILE_SHARE_DELETE,nullptr,OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(f==INVALID_HANDLE_VALUE)return false;
    LARGE_INTEGER size;DWORD got=0;
    bool ok=GetFileSizeEx(f,&size)&&size.QuadPart>0&&size.QuadPart<=sizeof bytes&&
      ReadFile(f,bytes,(DWORD)size.QuadPart,&got,nullptr)&&got==size.QuadPart;
    CloseHandle(f);
    if(!ok)return false;
    memset(&incoming,0,sizeof incoming);
    return live::Decode(incoming,bytes,got);
}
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
static void Reset(){root=nullptr;pending=-1;}
static void Show(void* p,bool yes){
    auto& flags=field<unsigned char>(p,0x6c);
    flags=static_cast<unsigned char>(yes?(flags|3):(flags&~3));
}
static bool SetText(void* p,const wchar_t* s){
    if(!Is(p,TEXT_VT,root)||*reinterpret_cast<uintptr_t*>(TEXT_VT+0xa8)!=0x58b360)return false;
    fn<EventFn>(0x58b360)(p,0x1d,reinterpret_cast<unsigned>(s),0);return true;
}
static int __fastcall RootEvent(void* self,void*,int op,unsigned sender,unsigned arg){
    if(self==root&&sender&&(op==0x1a||op==0x26)){
        for(int i=0;i<current.header.count;i++)if(sender==reinterpret_cast<unsigned>(nodes[i].frame)||sender==reinterpret_cast<unsigned>(nodes[i].inner)){
            int action=current.items[i].box.action;
            DWORD now=GetTickCount();
            if(action&&pending<0&&(action!=lastAction||now-lastClick>=190)){
                pending=action;lastClick=now;lastAction=action;
            }
            return 1;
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
    Vec pos={x,y,-.999f};
    auto p=fn<TextFn>(0x5a0e30)(root,name,"ItemName",pos,nullptr,width,.045f,1.0f,0,1,0,true);
    if(!Is(p,TEXT_VT,root)||!SetText(p,text))return nullptr;
    Show(p,true);return p;
}
struct Matrix {float axes[9];float translation[3];};
static_assert(sizeof(Matrix)==48,"model transform");
using GetMatrix=const Matrix*(__stdcall*)(void*,int);
using SetMatrix=void(__stdcall*)(void*,int,const Matrix*);
using RefreshModel=void(__stdcall*)(void*,int,int,int);
static bool FitFrame(const live::Fit& fit){
    if(!OwnRoot())return false;
    auto slot=*reinterpret_cast<void***>(0x5c6d90);
    void* engine=slot?*slot:nullptr;
    int model=field<int>(root,0x84);
    if(!engine||model<0)return false;
    auto vt=field<uintptr_t*>(engine,0);
    if(!vt||!vt[0xa0/4]||!vt[0x9c/4]||!vt[0x6c/4])return false;
    const Matrix* base=fn<GetMatrix>(vt[0xa0/4])(engine,model);
    if(!base)return false;
    Matrix m=*base;
    for(int i=0;i<3;i++){m.axes[i]*=fit.sx;m.axes[i+3]*=fit.sy;}
    m.translation[0]+=fit.dx;m.translation[1]+=fit.dy;
    fn<SetMatrix>(vt[0x9c/4])(engine,model,&m);
    fn<RefreshModel>(vt[0x6c/4])(engine,model,0,0);
    char line[128];sprintf_s(line,"Fitted root style=%d scale=%.3f/%.3f offset=%.3f/%.3f",fit.kind,fit.sx,fit.sy,fit.dx,fit.dy);Log(line);
    return true;
}
static const char* SkinPath(int kind){
    if(kind==4||kind==5){
        wchar_t path[MAX_PATH];wcscpy_s(path,filePath);
        wchar_t* tail=wcsrchr(path,L'\\');
        if(tail&&tail-path<MAX_PATH-64){
            tail[1]=0;
            wcscat_s(path,kind==4?L"..\\DATA\\INTERFACE\\NEURONET\\FLV05_OUT.cmp":L"..\\DATA\\INTERFACE\\NEURONET\\FLV05_MIN.cmp");
            WIN32_FILE_ATTRIBUTE_DATA stat={};
            if(GetFileAttributesExW(path,GetFileExInfoStandard,&stat)&&!stat.nFileSizeHigh&&stat.nFileSizeLow==31896)
                return kind==4?"Interface\\NeuroNet\\FLV05_OUT.cmp":"Interface\\NeuroNet\\FLV05_MIN.cmp";
        }
        Log("Optional frame unavailable. Using NeuroNet.");
    }
    return "Interface\\NeuroNet\\errorexplanation.cmp";
}
// Freelancer factory signatures cross-checked with TheStarport/FLUF,
// modules/FLUF.UI/Include/Vanilla/AbstractVanillaInterface.hpp.
using GraphicButton=void*(__thiscall*)(void*,const char*,const char*,const char*,const char*,const char*,const Vec&,const char*,const Vec&,bool,bool,bool,bool,unsigned,unsigned,unsigned);
using GraphicStatic=void*(__thiscall*)(void*,const char*,const char*,const Vec&,const char*,const Vec&,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned,const Vec&);
static const char* Available(int id){
    if(id<1||id>31)return nullptr;
    wchar_t path[MAX_PATH],relative[112];
    if(!MultiByteToWideChar(CP_ACP,0,modelNames[id],-1,relative,112))return nullptr;
    wcscpy_s(path,filePath);
    wchar_t* tail=wcsrchr(path,L'\\');
    if(!tail||tail-path+wcslen(relative)+12>=MAX_PATH)return nullptr;
    tail[1]=0;wcscat_s(path,L"..\\DATA\\");wcscat_s(path,relative);
    HANDLE f=CreateFileW(path,GENERIC_READ,FILE_SHARE_READ,nullptr,OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(f==INVALID_HANDLE_VALUE)return nullptr;
    DWORD got=0;char head[56]={};
    bool valid=ReadFile(f,head,sizeof head,&got,nullptr)&&got==sizeof head&&!memcmp(head,"UTF ",4);
    CloseHandle(f);
    return valid?modelNames[id]:nullptr;
}
static bool Child(void* control){
    return control&&field<void*>(control,4)==root&&field<uintptr_t>(control,0)!=0;
}
static bool Open(){
    if(Find(rootName))return false;
    root=fn<CreateFn>(0x59db20)(rootName,"StaticControl",nullptr,nullptr);
    if(!Is(root,STATIC_VT,nullptr)||Find(rootName)!=root){Reset();return false;}
    Show(root,false);
    Prepare();
    auto fit=live::Bounds(current);
    Vec pos={0,0,-1.7f},zero={0,0,0};
    int background=0;
    for(int j=0;j<current.header.count;j++)if(live::Panel(current.items[j].box.kind)){
        background=current.items[j].model;break;
    }
    const char* mesh=Available(background);
    if(background&&!mesh)Log("Window resource missing, using default.");
    if(mesh){Log(mesh);if(background!=1){fit.sx=1;fit.sy=1;}}
    fn<InitStatic>(0x588540)(root,mesh?mesh:SkinPath(fit.kind),
        pos,nullptr,zero,0,0,0,1,0,0,1,0,0,0,zero);
    fn<PosFn>(0x5896b0)(root,zero);
    // Coordinate scale estimated from the independent F11 probe at 800x600.
    constexpr float unit=1.f/780.f;
    memset(nodes,0,sizeof nodes);
    for(int i=0;i<current.header.count;i++){
        auto& n=nodes[i];auto& part=current.items[i];auto b=part.box;
        sprintf_s(n.buttonId,"FLV_B_%03d",i);sprintf_s(n.labelId,"FLV_T_%03d",i);
        const float cx=(b.x+b.w*.5f-400)*unit,cy=(300-b.y-b.h*.5f)*unit;
        bool panel=live::Panel(b.kind);
        bool visible=b.kind!=9||Caption(i)[0]!=0;
        if(b.kind&&(!panel||fit.index!=i||b.kind==6)){
            int inset=panel&&fit.index==i?10:0;
            if(b.w<=2*inset||b.h<=2*inset)inset=0;
            Vec center={cx,cy,-1.f},half={(b.w*.5f-inset)*unit,(b.h*.5f-inset)*unit,0};
            auto graphic=panel?nullptr:Available(part.model);
            if(graphic){
                if(b.kind==10){
                    n.frame=fn<GraphicStatic>(0x5a0db0)(root,n.buttonId,graphic,center,nullptr,zero,0,0,0,1,0,0,1,0,0,0,zero);
                }else{
                    n.frame=fn<GraphicButton>(0x5a0c90)(root,n.buttonId,graphic,nullptr,"ui_select_item",nullptr,center,nullptr,half,false,false,false,false,0,0,0);
                }
                if(n.frame&&!Child(n.frame))return false;
                if(!n.frame)Log("Mesh control unavailable, switching to wire.");
            }
            if(!n.frame)n.frame=fn<ButtonFn>(0x5a1950)(root,n.buttonId,nullptr,center,half,0,0,0,0,0,0);
            if(!Child(n.frame))return false;
            Show(n.frame,visible);
            if((b.kind==7||b.kind==8||(panel&&b.kind==6&&fit.index!=i))&&b.w>10&&b.h>10){
                half.x-=3*unit;half.y-=3*unit;
                sprintf_s(n.innerId,"FLV_I_%03d",i);
                n.inner=fn<ButtonFn>(0x5a1950)(root,n.innerId,nullptr,center,half,0,0,0,0,0,0);
                if(!Is(n.inner,BUTTON_VT,root))return false;
                Show(n.inner,true);
            }
        }
        if(b.w>=14&&b.h>=12){
            float top=panel?(300-b.y-10)*unit:cy+.012f;
            n.caption=AddText(n.labelId,Caption(i),(b.x-400)*unit,top,b.w*unit);
            if(!n.caption)return false;
        }
    }
    // Only our root instance gets a private vtable. The 45 entries and
    // boundary at 5E4E30 were checked against the actual binary.
    shadow.locator=*reinterpret_cast<uintptr_t*>(STATIC_VT-4);
    memcpy(shadow.slots,reinterpret_cast<void*>(STATIC_VT),sizeof(shadow.slots));
    if(shadow.slots[0xa8/4]!=0x589050)return false;
    shadow.slots[0xa8/4]=reinterpret_cast<uintptr_t>(&RootEvent);
    field<uintptr_t>(root,0)=reinterpret_cast<uintptr_t>(shadow.slots);
    Show(root,true);
    if(!FitFrame(fit))Log("Frame transform unavailable.");
    Log("Live layout opened. F11 closes.");
    return true;
}
static bool UpdateLabels(){
    if(!OwnRoot())return false;
    Prepare();
    for(int i=0;i<current.header.count;i++){
        Node& n=nodes[i];
        if(current.items[i].box.kind==9){
            if(!Child(n.frame))return false;
            Show(n.frame,Caption(i)[0]!=0);
        }
        if(n.caption&&!SetText(n.caption,Caption(i)))return false;
    }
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
    if(pressed&&root){Close();return;}
    if(root&&pending>=0){
        const int action=pending;pending=-1;
        if(Demo()){
            if(Foreground())display.state.press(action,(GetAsyncKeyState(VK_SHIFT)&0x8000)?10:1);
        }else page=action-1;
        if(page>=current.header.pages||!UpdateLabels()){Fail();return;}
    }
    DWORD now=GetTickCount();
    if(!pressed&&now-lastRead<450)return;
    lastRead=now;
    if(!ReadLayout()){
        if(!rejected||pressed)Log("Missing or invalid EXE/FLNativeUI.live. No changes.");
        rejected=true;return;
    }
    rejected=false;
    if(root&&!memcmp(&current,&incoming,sizeof current))return;
    bool refresh=root&&live::SameGeometry(current,incoming);
    if(root&&!refresh)Close();
    if(!root||!Demo()||incoming.header.magic!=current.header.magic)display.state=cargo::Store{};
    current=incoming;page=current.header.page;pending=-1;
    if(refresh){
        if(!UpdateLabels()){Fail();return;}
        Log("Live labels refreshed.");return;
    }
    if(!Open()){Close();failed=true;Log("Native layout creation failed. Preview disabled.");}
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
    if(wcslen(path)+wcslen(L"FLNativeUILive.log")>=MAX_PATH)return false;
    wcscpy_s(filePath,path);wcscat_s(filePath,L"FLNativeUI.live");
    wcscpy_s(logPath,path);wcscat_s(logPath,L"FLNativeUILive.log");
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
    Log(installed?"Live 0.7 loaded. F11.":"UI tick call site occupied or unpatchable; no probe.");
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

