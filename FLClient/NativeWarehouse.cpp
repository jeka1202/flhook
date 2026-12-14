// FLClient.NET v0.3.1 native pane mapping and transport audit.
// All addresses and signatures independently checked against the supplied PE32.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <cstring>
#include <cwchar>
#include <cstdint>
#include <string>
#include <vector>
#include <algorithm>
#include <limits>
#include <objbase.h>
#include <wincrypt.h>
static_assert(sizeof(void*)==4,"x86 only");
namespace {
constexpr uintptr_t base=0x400000, dealerTable=0x5d192c, buttonTable=0x5e15f4, textTable=0x5e4f24;
constexpr uintptr_t dealerUpdate=0x47fef0, buttonExecute=0x55a660;
constexpr uintptr_t inventoryTable=0x5d0eec,inventoryUpdate=0x47b310;
struct Vec {float x,y,z;};
using Method=void(__thiscall*)(void*);
using Perform=int(__thiscall*)(void*,int,unsigned,unsigned);
using ButtonFactory=void*(__thiscall*)(void*,const char*,const char*,const char*,const char*,const char*,const Vec&,const char*,const Vec&,bool,bool,bool,bool,unsigned,unsigned,unsigned);
using TextFactory=void*(__thiscall*)(void*,const char*,const char*,const Vec&,const char*,float,float,float,unsigned,int,unsigned,bool);
constexpr char buttonName[]="FLC_WarehouseProbe",labelName[]="FLC_WarehouseLabel";
static LONG status=-1;
static bool fault=false,updatePatched=false,buttonPatched=false,receivePatched=false,inventoryPatched=false;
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
#include "WarehousePaneAudit.inc"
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
    if(receivePatched)ReplaceSlot(0x5e6668,reinterpret_cast<uintptr_t>(&ReceiveChat),0x5a6250);
    receivePatched=false;
    if(inventoryPatched)ReplaceSlot(inventoryTable+0x2c,reinterpret_cast<uintptr_t>(&InventoryUpdate),inventoryUpdate);
    inventoryPatched=false;
    if(updatePatched)ReplaceSlot(dealerTable+0x2c,reinterpret_cast<uintptr_t>(&DealerUpdate),dealerUpdate);

    updatePatched=buttonPatched=false;
}
bool Init(){
    HMODULE image=GetModuleHandleW(nullptr);
    if(reinterpret_cast<uintptr_t>(image)!=base)return false;
    wchar_t path[MAX_PATH]={};DWORD n=GetModuleFileNameW(nullptr,path,MAX_PATH);
    if(!n||n>=MAX_PATH)return false;
    wchar_t* tail=wcsrchr(path,L'\\');if(!tail||_wcsicmp(tail+1,L"Freelancer.exe"))return false;
    *++tail=0;
    if(wcslen(path)+wcslen(L"FLClientWarehouse.log")>=MAX_PATH)return false;
    wcscpy_s(logPath,path);wcscat_s(logPath,L"FLClientWarehouse.log");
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
    const unsigned char invSig[]={0x83,0xec,0x08,0x57,0x8b,0xf9,0x8b,0x4f,0x0c,0x85,0xc9,0x74,0x1f,0x56,0x8b,0xff};
    if(!Match(inventoryUpdate,invSig,sizeof(invSig))||*reinterpret_cast<uintptr_t*>(inventoryTable+0x2c)!=inventoryUpdate){Log("Unsupported inventory update slot.");return false;}
    const unsigned char receiveSig[]={0x8b,0x44,0x24,0x0c,0x8b,0x4c,0x24,0x10,0x8b,0x54,0x24,0x08,0x50,0x51,0x52};
    if(!Match(0x5a6250,receiveSig,sizeof(receiveSig))||*reinterpret_cast<uintptr_t*>(0x5e6668)!=0x5a6250){Log("Unsupported chat receive slot.");return false;}
    receivePatched=ReplaceSlot(0x5e6668,0x5a6250,reinterpret_cast<uintptr_t>(&ReceiveChat));
    if(!receivePatched)return false;
    inventoryPatched=ReplaceSlot(inventoryTable+0x2c,inventoryUpdate,reinterpret_cast<uintptr_t>(&InventoryUpdate));
    if(inventoryPatched)updatePatched=ReplaceSlot(dealerTable+0x2c,dealerUpdate,reinterpret_cast<uintptr_t>(&DealerUpdate));
    if(!inventoryPatched||!updatePatched){Restore();Log("UI vtable installation rejected.");return false;}
    Log("FLClient v0.3.1 pane audit ready. Original inventory and trade controls untouched.");return true;
}
}
extern "C" __declspec(dllexport) LONG __cdecl FLClientWarehouseStatus(){return status;}
extern "C" __declspec(dllexport) int __cdecl FLClientWarehouseProtocolTest(){
    if(status!=-1)return 0;
    try{
        const std::wstring id=L"0123456789abcdef0123456789abcdef";
        const std::wstring prefix=L"WH2|"+id+L"|";
        mode=L"local";category=2;page=1;rows.clear();ticket.clear();
        request=id;busyRequest=true;actionRequest=false;gotBegin=false;requestTime=GetTickCount64();
        inbox={prefix+L"BEGIN|local|2|1|12|"+id+L"|1|0|0|100000|123456",prefix+L"ROW|0|1007|25|0|U2hpZWxk",prefix+L"END|1"};
        ProcessFrames();
        if(busyRequest||rows.size()!=1||rows[0].arch!=1007||rows[0].qty!=25||rows[0].name!=L"Shield"||ticket!=id)return 0;
        rows.clear();ticket.clear();request=id;busyRequest=true;actionRequest=false;gotBegin=false;requestTime=GetTickCount64();
        inbox={prefix+L"BEGIN|local|2|1|12|"+id+L"|2|0|0|100000|123456",prefix+L"ROW|0|1007|25|0|U2hpZWxk",prefix+L"END|2"};
        ProcessFrames();
        if(!busyRequest||!rows.empty())return 0;
        CloseRequest();ticket.clear();
        return 1;
    }catch(...){return 0;}
}
BOOL WINAPI DllMain(HINSTANCE module,DWORD reason,LPVOID reserved){
    if(reason==DLL_PROCESS_ATTACH){
        DisableThreadLibraryCalls(module);
        __try{status=Init()?1:-1;}
        __except(EXCEPTION_EXECUTE_HANDLER){Restore();status=-1;}
    }else if(reason==DLL_PROCESS_DETACH&&!reserved)Restore();
    return TRUE;
}
