// Stock commodity trader: original controls with a server-backed left pane.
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
#include <cmath>
#pragma comment(lib,"user32.lib")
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
static bool fault=false,updatePatched=false,receivePatched=false,maxPatched=false,buyPatched=false;
static bool fillPatched=false,leftEventPatched=false,sellPatched=false;
static bool transferFillPatched=false,dealerEventPatched=false;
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
#include "WarehousePairUi.inc"
bool Match(uintptr_t p,const unsigned char* signature,size_t n){return memcmp(reinterpret_cast<void*>(p),signature,n)==0;}
bool ReplaceSlot(uintptr_t address,uintptr_t expected,uintptr_t replacement){
    auto* slot=reinterpret_cast<PVOID volatile*>(address);
    DWORD old=0;
    if(!VirtualProtect(reinterpret_cast<void*>(address),sizeof(void*),PAGE_READWRITE,&old))return false;
    PVOID previous=InterlockedCompareExchangePointer(slot,reinterpret_cast<void*>(replacement),reinterpret_cast<void*>(expected));
    DWORD unused=0;VirtualProtect(reinterpret_cast<void*>(address),sizeof(void*),old,&unused);
    return previous==reinterpret_cast<void*>(expected);
}
// Replace a single verified CALL rel32, not the surrounding game logic.
// These patches are installed at DACOM module startup, not during trading.
bool ReplaceCall(uintptr_t site,uintptr_t oldTarget,uintptr_t newTarget){
    unsigned char expected[5]={0xe8},replacement[5]={0xe8};
    uint32_t oldRel=(uint32_t)(oldTarget-(site+5)),newRel=(uint32_t)(newTarget-(site+5));
    memcpy(expected+1,&oldRel,4);memcpy(replacement+1,&newRel,4);
    if(!Match(site,expected,5))return false;
    DWORD old=0;
    if(!VirtualProtect(reinterpret_cast<void*>(site),5,PAGE_EXECUTE_READWRITE,&old))return false;
    bool ok=Match(site,expected,5);
    if(ok){
        memcpy(reinterpret_cast<void*>(site),replacement,5);
        FlushInstructionCache(GetCurrentProcess(),reinterpret_cast<void*>(site),5);
    }
    DWORD ignored=0;VirtualProtect(reinterpret_cast<void*>(site),5,old,&ignored);
    return ok;
}
void Restore(){
    RemoveTransferKeyHook();
    if(transferFillPatched)ReplaceCall(0x47ff89,reinterpret_cast<uintptr_t>(&TransferDealerFill),0x482a90);
    transferFillPatched=false;
    if(dealerEventPatched)ReplaceSlot(dealerTable+0xa8,reinterpret_cast<uintptr_t>(&WarehouseDealerEvent),0x4822a0);
    dealerEventPatched=false;
    if(fillPatched)ReplaceCall(0x47b365,reinterpret_cast<uintptr_t>(&WarehouseFillHook),0x47d2f0);
    fillPatched=false;
    if(leftEventPatched)ReplaceSlot(inventoryTable+0xa8,reinterpret_cast<uintptr_t>(&WarehouseLeftEvent),0x479d10);
    leftEventPatched=false;
    if(sellPatched)ReplaceCall(0x482859,reinterpret_cast<uintptr_t>(&WarehouseSellGuard),0x47eea0);
    sellPatched=false;
    if(maxPatched)ReplaceCall(0x480432,reinterpret_cast<uintptr_t>(&StockMaxHook),0x4837a0);
    maxPatched=false;
    if(buyPatched)ReplaceCall(0x482833,reinterpret_cast<uintptr_t>(&StockBuyHook),0x47eab0);
    buyPatched=false;
    if(updatePatched)ReplaceSlot(dealerTable+0x2c,reinterpret_cast<uintptr_t>(&DealerUpdate),dealerUpdate);
    updatePatched=false;
    if(receivePatched)ReplaceSlot(0x5e6668,reinterpret_cast<uintptr_t>(&ReceiveChat),0x5a6250);
    receivePatched=false;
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
    static const unsigned char maxCall[]={0xe8,0x69,0x33,0x00,0x00};
    static const unsigned char buyCall[]={0xe8,0x78,0xc2,0xff,0xff};
    static const unsigned char maxSig[]={0x83,0xec,0x08,0x53,0x55,0x8b,0x6c,0x24,0x18,0x56,0x57,0x8b,0xd9};
    static const unsigned char buySig[]={0x83,0xec,0x1c,0x53,0x55,0x56,0x57,0x8b,0x7c,0x24,0x30,0x85,0xff};
    static const unsigned char selectedSig[]={0x64,0xa1,0,0,0,0,0x6a,0xff,0x68,0x48,0xc0,0x5b,0};
    static const unsigned char priceSig[]={0x83,0xec,0x14,0xa1,0x3c,0x87,0x66,0x00,0x56};
    static const unsigned char cashSig[]={0xa1,0x64,0x33,0x67,0x00,0xc3};
    static const unsigned char receiveSig[]={0x8b,0x44,0x24,0x0c,0x8b,0x4c,0x24,0x10,0x8b,0x54,0x24,0x08,0x50,0x51,0x52};
    static const unsigned char fillCall[]={0xe8,0x86,0x1f,0x00,0x00};
    static const unsigned char sellCall[]={0xe8,0x42,0xc6,0xff,0xff};
    static const unsigned char rowSig[]={0x8b,0x54,0x24,0x08,0x83,0xec,0x10,0x53,0x55,0x56,0x57,0x33,0xff};
    static const unsigned char finishSig[]={0x83,0xec,0x08,0x53,0x55,0x8b,0xe9,0x8a,0x85,0x5c,0x03,0x00,0x00};
    static const unsigned char leftSig[]={0x64,0xa1,0,0,0,0,0x6a,0xff,0x68,0x8a,0xbe,0x5b,0};
    static const unsigned char transferFillCall[]={0xe8,0x02,0x2b,0x00,0x00};
    static const unsigned char dealerEventSig[]={0x53,0x55,0x56,0x8b,0xf1,0x8b,0x4c,0x24,0x10};
    static const unsigned char capacitySig[]={0x53,0x8b,0x5c,0x24,0x0c,0x56,0x57,0x8b,0x7c,0x24,0x10};
    static const unsigned char detailsSig[]={0x64,0xa1,0,0,0,0,0x6a,0xff,0x68,0x78,0xbf,0x5b,0};
    if(!Match(0x47ff89,transferFillCall,sizeof(transferFillCall))||
       !Match(0x4822a0,dealerEventSig,sizeof(dealerEventSig))||
       !Match(0x4c63e0,capacitySig,sizeof(capacitySig))||
       !Match(0x47ba90,detailsSig,sizeof(detailsSig))||
       *reinterpret_cast<uintptr_t*>(dealerTable+0xa8)!=0x4822a0||
       !Match(0x47b365,fillCall,sizeof(fillCall))||!Match(0x482859,sellCall,sizeof(sellCall))||
       !Match(0x47c740,rowSig,sizeof(rowSig))||!Match(0x47f3e0,finishSig,sizeof(finishSig))||
       !Match(0x479d10,leftSig,sizeof(leftSig))||
       *reinterpret_cast<uintptr_t*>(inventoryTable+0xa8)!=0x479d10||
       !Match(dealerUpdate,updateSig,sizeof(updateSig))||
       !Match(0x480432,maxCall,sizeof(maxCall))||!Match(0x482833,buyCall,sizeof(buyCall))||
       !Match(0x4837a0,maxSig,sizeof(maxSig))||!Match(0x47eab0,buySig,sizeof(buySig))||
       !Match(0x483580,selectedSig,sizeof(selectedSig))||!Match(0x47f040,priceSig,sizeof(priceSig))||
       !Match(0x4c4ce0,cashSig,sizeof(cashSig))||
       !Match(0x5a6250,receiveSig,sizeof(receiveSig))||
       *reinterpret_cast<uintptr_t*>(dealerTable+0x2c)!=dealerUpdate||
       *reinterpret_cast<uintptr_t*>(0x5e6668)!=0x5a6250){
        Log("Unsupported or modified stock call sites; no patches installed.");return false;
    }
    receivePatched=ReplaceSlot(0x5e6668,0x5a6250,reinterpret_cast<uintptr_t>(&ReceiveChat));
    if(receivePatched)updatePatched=ReplaceSlot(dealerTable+0x2c,dealerUpdate,reinterpret_cast<uintptr_t>(&DealerUpdate));
    if(updatePatched)buyPatched=ReplaceCall(0x482833,0x47eab0,reinterpret_cast<uintptr_t>(&StockBuyHook));
    // Never increase the slider unless the matching purchase redirect exists.
    if(buyPatched)maxPatched=ReplaceCall(0x480432,0x4837a0,reinterpret_cast<uintptr_t>(&StockMaxHook));
    if(!receivePatched||!updatePatched||!buyPatched||!maxPatched){
        Restore();Log("Stock warehouse patch installation failed; original calls restored.");return false;
    }
    // Enable the visual substitution only after all input/transaction guards.
    sellPatched=ReplaceCall(0x482859,0x47eea0,reinterpret_cast<uintptr_t>(&WarehouseSellGuard));
    if(sellPatched)leftEventPatched=ReplaceSlot(inventoryTable+0xa8,0x479d10,reinterpret_cast<uintptr_t>(&WarehouseLeftEvent));
    if(leftEventPatched)fillPatched=ReplaceCall(0x47b365,0x47d2f0,reinterpret_cast<uintptr_t>(&WarehouseFillHook));
    if(!sellPatched||!leftEventPatched||!fillPatched){
        Restore();Log("Warehouse native list hooks failed; original code restored.");return false;
    }
    dealerEventPatched=ReplaceSlot(dealerTable+0xa8,0x4822a0,reinterpret_cast<uintptr_t>(&WarehouseDealerEvent));
    if(dealerEventPatched)transferFillPatched=ReplaceCall(0x47ff89,0x482a90,reinterpret_cast<uintptr_t>(&TransferDealerFill));
    if(!dealerEventPatched||!transferFillPatched){
        Restore();Log("Transfer hooks rejected; original code restored.");return false;
    }
    Log("FLClient stock warehouse Transfer input test active: F8 toggles native trade/transfer.");return true;

}
}
extern "C" __declspec(dllexport) LONG __cdecl FLClientWarehouseStatus(){return status;}
extern "C" __declspec(dllexport) int __cdecl FLClientWarehouseProtocolTest(){
    if(status!=-1)return 0;
    try{return PairTest();}catch(...){return 0;}
}
BOOL WINAPI DllMain(HINSTANCE module,DWORD reason,LPVOID reserved){
    if(reason==DLL_PROCESS_ATTACH){
        DisableThreadLibraryCalls(module);
        __try{status=Init()?1:-1;}
        __except(EXCEPTION_EXECUTE_HANDLER){Restore();status=-1;}
    }else if(reason==DLL_PROCESS_DETACH&&!reserved)Restore();
    return TRUE;
}
