// FLClient.NET read-only native interface proof for the supplied client.
// All addresses and signatures independently checked against the supplied PE32.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <cstring>
#include <cwchar>
#include <cstdint>
static_assert(sizeof(void*)==4,"x86 only");
namespace {
constexpr uintptr_t base=0x400000, dealerTable=0x5d192c, buttonTable=0x5e15f4, textTable=0x5e4f24;
constexpr uintptr_t dealerUpdate=0x47fef0, buttonExecute=0x55a660;
struct Vec {float x,y,z;};
using Method=void(__thiscall*)(void*);
using Perform=int(__thiscall*)(void*,int,unsigned,unsigned);
using ButtonFactory=void*(__thiscall*)(void*,const char*,const char*,const char*,const char*,const char*,const Vec&,const char*,const Vec&,bool,bool,bool,bool,unsigned,unsigned,unsigned);
using TextFactory=void*(__thiscall*)(void*,const char*,const char*,const Vec&,const char*,float,float,float,unsigned,int,unsigned,bool);
constexpr char buttonName[]="FLC_WarehouseProbe",labelName[]="FLC_WarehouseLabel";
static LONG status=-1;
static bool fault=false,updatePatched=false,buttonPatched=false;
static wchar_t logPath[MAX_PATH]={};
void Log(const char* message){
    if(!logPath[0])return;
    HANDLE f=CreateFileW(logPath,FILE_APPEND_DATA,FILE_SHARE_READ|FILE_SHARE_WRITE,nullptr,OPEN_ALWAYS,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(f==INVALID_HANDLE_VALUE)return;
    DWORD written=0;WriteFile(f,message,(DWORD)strlen(message),&written,nullptr);WriteFile(f,"\r\n",2,&written,nullptr);CloseHandle(f);
}
template<class T>T Read(void* p,unsigned offset){return *reinterpret_cast<T*>(reinterpret_cast<unsigned char*>(p)+offset);}
bool Named(void* p,const char* name){
    return p&&strncmp(reinterpret_cast<const char*>(p)+0x18,name,strlen(name)+1)==0;
}
void* Child(void* p,const char* name){
    void* c=Read<void*>(p,0x0c);
    for(unsigned n=0;c&&n<512;n++){
        if(Read<void*>(c,4)!=p)return nullptr;
        if(Named(c,name))return c;
        void* next=Read<void*>(c,8);if(next==c)break;c=next;
    }
    return nullptr;
}
bool SetText(void* p,const wchar_t* text){
    if(!p||Read<uintptr_t>(p,0)!=textTable)return false;
    auto method=reinterpret_cast<Perform>(*reinterpret_cast<uintptr_t*>(textTable+0xa8));
    if(reinterpret_cast<uintptr_t>(method)!=0x58b360)return false;
    method(p,0x1d,reinterpret_cast<unsigned>(text),0);return true;
}
void AttachControls(void* self){
    if(fault||!self||Read<uintptr_t>(self,0)!=dealerTable||!Named(self,"NN_Dealer")||(Read<unsigned char>(self,0x6c)&3)!=3)return;
    if(Child(self,buttonName))return;
    if(Child(self,labelName)){fault=true;Log("Partial control construction; probe disabled.");return;}
    const Vec labelPos={1.13f,-0.52f,-1.0f},buttonPos={1.38f,-0.52f,-1.0f},clickSize={0.05f,0.025f,0.0f};
    auto createLabel=reinterpret_cast<TextFactory>(0x5a0e30);
    auto createClick=reinterpret_cast<ButtonFactory>(0x5a0c90);
    void* label=createLabel(self,labelName,"ItemName",labelPos,nullptr,0.22f,0.035f,1.0f,0,1,0,true);
    if(!SetText(label,L"Warehouse [TEST]")){fault=true;Log("Native text construction failed.");return;}
    void* button=createClick(self,buttonName,"interface\\NEURONET\\INVENTORY\\inv_sellarrow.3db",nullptr,
                             "ui_select_item",nullptr,buttonPos,nullptr,clickSize,false,false,false,false,0,0,0);
    if(!button||Read<uintptr_t>(button,0)!=buttonTable||Read<void*>(button,4)!=self){
        fault=true;Log("Native button construction failed.");return;
    }
    Log("NN_Dealer: native Warehouse label and button created.");
}
void __fastcall DealerUpdate(void* self,void*){
    reinterpret_cast<Method>(dealerUpdate)(self);
    if(fault)return;
    __try{AttachControls(self);}
    __except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("UI construction exception; further creation disabled.");}
}
bool HandleButton(void* self){
    if(!self||Read<uintptr_t>(self,0)!=buttonTable||!Named(self,buttonName))return false;
    if(fault)return true;
    void* parent=Read<void*>(self,4);
    if(!parent||Read<uintptr_t>(parent,0)!=dealerTable||!Named(parent,"NN_Dealer"))return true;
    if(SetText(Child(parent,labelName),L"Warehouse: native click OK"))Log("Warehouse native click received.");
    else Log("Warehouse click: label missing.");
    return true;
}
void __fastcall ButtonExecute(void* self,void*){
    bool handled=false;
    __try{handled=HandleButton(self);}
    __except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("UI click exception; probe disabled.");return;}
    if(!handled)reinterpret_cast<Method>(buttonExecute)(self);
}
bool Match(uintptr_t p,const unsigned char* signature,size_t n){return memcmp(reinterpret_cast<void*>(p),signature,n)==0;}
bool ReplaceSlot(uintptr_t address,uintptr_t expected,uintptr_t replacement){
    auto* slot=reinterpret_cast<PVOID volatile*>(address);
    DWORD old=0;
    if(!VirtualProtect(reinterpret_cast<void*>(address),sizeof(void*),PAGE_READWRITE,&old))return false;
    PVOID previous=InterlockedCompareExchangePointer(slot,reinterpret_cast<void*>(replacement),reinterpret_cast<void*>(expected));
    DWORD unused=0;VirtualProtect(reinterpret_cast<void*>(address),sizeof(void*),old,&unused);
    return previous==reinterpret_cast<void*>(expected);
}
void Restore(){
    if(updatePatched)ReplaceSlot(dealerTable+0x2c,reinterpret_cast<uintptr_t>(&DealerUpdate),dealerUpdate);
    if(buttonPatched)ReplaceSlot(buttonTable+0xb4,reinterpret_cast<uintptr_t>(&ButtonExecute),buttonExecute);
    updatePatched=buttonPatched=false;
}
bool Init(){
    HMODULE image=GetModuleHandleW(nullptr);
    if(reinterpret_cast<uintptr_t>(image)!=base)return false;
    wchar_t path[MAX_PATH]={};DWORD n=GetModuleFileNameW(nullptr,path,MAX_PATH);
    if(!n||n>=MAX_PATH)return false;
    wchar_t* tail=wcsrchr(path,L'\\');if(!tail||_wcsicmp(tail+1,L"Freelancer.exe"))return false;
    *++tail=0;
    if(wcslen(path)+wcslen(L"FLClientProbe.log")>=MAX_PATH)return false;
    wcscpy_s(logPath,path);wcscat_s(logPath,L"FLClientProbe.log");
    auto* dos=reinterpret_cast<IMAGE_DOS_HEADER*>(image);
    if(dos->e_magic!=IMAGE_DOS_SIGNATURE||dos->e_lfanew<=0||dos->e_lfanew>4096)return false;
    auto* pe=reinterpret_cast<IMAGE_NT_HEADERS32*>(base+dos->e_lfanew);
    if(pe->Signature!=IMAGE_NT_SIGNATURE||pe->FileHeader.Machine!=IMAGE_FILE_MACHINE_I386||
       pe->FileHeader.TimeDateStamp!=0x00534d69||pe->OptionalHeader.SizeOfImage!=0x286000){Log("Unsupported executable.");return false;}
    static const unsigned char updateSig[]={0x83,0xec,0x1c,0x53,0x56,0x8b,0xf1,0x8b,0x86,0x74,0x09,0,0,0x85,0xc0,0x57};
    static const unsigned char clickSig[]={0x56,0x8b,0xf1,0x8b,0x86,0x4c,0x03,0,0,0x85,0xc0,0x57,0x74,0x0e,0x6a,0};
    static const unsigned char buttonSig[]={0x8b,0x44,0x24,0x04,0x56,0x6a,0,0x51,0x68,0x10,0x75,0x5d,0,0x50,0xe8,0x7d,0xce,0xff,0xff,0x8b};
    static const unsigned char textSig[]={0x8b,0x44,0x24,0x04,0x56,0x6a,0,0x51,0x68,0xfc,0x73,0x5d,0,0x50,0xe8,0xdd,0xcc,0xff,0xff,0x8b};
    if(!Match(dealerUpdate,updateSig,sizeof(updateSig))||!Match(buttonExecute,clickSig,sizeof(clickSig))||
       !Match(0x5a0c90,buttonSig,sizeof(buttonSig))||!Match(0x5a0e30,textSig,sizeof(textSig))||
       *reinterpret_cast<uintptr_t*>(dealerTable+0x2c)!=dealerUpdate||
       *reinterpret_cast<uintptr_t*>(buttonTable+0xb4)!=buttonExecute||
       *reinterpret_cast<uintptr_t*>(textTable+0xa8)!=0x58b360){
        Log("Unsupported or already modified UI signatures; no patch installed.");return false;
    }
    buttonPatched=ReplaceSlot(buttonTable+0xb4,buttonExecute,reinterpret_cast<uintptr_t>(&ButtonExecute));
    if(buttonPatched)updatePatched=ReplaceSlot(dealerTable+0x2c,dealerUpdate,reinterpret_cast<uintptr_t>(&DealerUpdate));
    if(!buttonPatched||!updatePatched){Restore();Log("UI vtable installation rejected.");return false;}
    Log("FLClient native probe ready. Read-only visual test; no Warehouse transactions.");return true;
}
}
extern "C" __declspec(dllexport) LONG __cdecl FLClientProbeStatus(){return status;}
BOOL WINAPI DllMain(HINSTANCE module,DWORD reason,LPVOID reserved){
    if(reason==DLL_PROCESS_ATTACH){
        DisableThreadLibraryCalls(module);
        __try{status=Init()?1:-1;}
        __except(EXCEPTION_EXECUTE_HANDLER){Restore();status=-1;}
    }else if(reason==DLL_PROCESS_DETACH&&!reserved)Restore();
    return TRUE;
}
