from pathlib import Path
root=Path(__file__).resolve().parent.parent
p=root/'FLClient'
s=(p/'WarehousePairUi.inc').read_text(encoding='utf-8')
def replace(old,new):
    global s
    assert s.count(old)==1,old
    s=s.replace(old,new)
replace('static bool Consume(unsigned channel', 'static bool WbConsumeText(const std::wstring& s);\nstatic bool Consume(unsigned channel')
replace('if(s.size()<38||s.compare(0,4,L"WH2|")', 'if(WbConsumeText(s))return true;\n    if(s.size()<38||s.compare(0,4,L"WH2|")')
replace('static LRESULT CALLBACK TransferGetMessage', 'static bool WbMessage(MSG* m);\nstatic void WbNoteF9();\nstatic void WbNoteF10();\nstatic LRESULT CALLBACK TransferGetMessage')
replace('const MSG* m=reinterpret_cast<const MSG*>(argument);','MSG* m=reinterpret_cast<MSG*>(argument);\n        if(m->message==WM_KEYDOWN&&m->wParam==VK_F9&&!(m->lParam&(1ul<<30)))WbNoteF9();\n        if(m->message==WM_KEYDOWN&&m->wParam==VK_F10&&!(m->lParam&(1ul<<30)))WbNoteF10();\n        if(WbMessage(m)){m->message=WM_NULL;return CallNextHookEx(nullptr,code,removal,argument);}')
replace('void __fastcall DealerUpdate(void* self,void*){','static bool WbPre(void* self);\nstatic void WbHide(void* self);\nstatic void WbFail(void* self);\nvoid __fastcall DealerUpdate(void* self,void*){\n    bool wallet=false;\n    __try{wallet=WbPre(self);}__except(EXCEPTION_EXECUTE_HANDLER){WbFail(self);}\n    if(wallet){\n        reinterpret_cast<Method>(dealerUpdate)(self);\n        __try{WbHide(self);}__except(EXCEPTION_EXECUTE_HANDLER){WbFail(self);}\n        return;\n    }')
replace('int __fastcall WarehouseDealerEvent(void* self,void*,int op,unsigned sender,unsigned value){','static bool WbEvent(void* self,int op,unsigned sender,unsigned value);\nint __fastcall WarehouseDealerEvent(void* self,void*,int op,unsigned sender,unsigned value){\n    __try{if(WbEvent(self,op,sender,value))return 1;}__except(EXCEPTION_EXECUTE_HANDLER){WbFail(self);return 1;}')
replace('if(waitingId.empty()||s.compare(4,32,waitingId)!=0)return false;', 'if(!Hex(s.substr(4,32)))return false;\n    if(waitingId.empty()||s.compare(4,32,waitingId)!=0)return true;')
replace('int __fastcall WarehouseLeftEvent(void* self,void*,int op,unsigned sender,unsigned value){','static bool WbOwnsLeft(void* self);\nint __fastcall WarehouseLeftEvent(void* self,void*,int op,unsigned sender,unsigned value){\n    __try{if(WbOwnsLeft(self))return 1;}__except(EXCEPTION_EXECUTE_HANDLER){return 1;}')

replace('static bool RoutePurchase(void* inv,unsigned n){','static bool WbOwnsLeft(void*);\nstatic bool RoutePurchase(void* inv,unsigned n){\n    if(WbOwnsLeft(inv))return true;')
# Hooks remain in the same DLL, one owner for each original call site.
s+='\n#include "../WalletClient/WalletNative.inc"\nstatic void WbNoteF9(){flyEdge.Note(GetTickCount64());}\nstatic void WbNoteF10(){wbAuditEdge.Note(GetTickCount64());}\nstatic void WbFail(void* self){wbFault=true;wbActive=false;__try{WbRestore(self);WbHideOwn(self);}__except(EXCEPTION_EXECUTE_HANDLER){}Log("Wallet native UI disabled after fault");}\n'
(p/'WalletWarehousePair.generated.inc').write_text(s,encoding='utf-8')
s=(p/'NativeWarehouse.cpp').read_text(encoding='utf-8')
assert s.count('#include "WarehousePairUi.inc"')==1
s=s.replace('#include "WarehousePairUi.inc"','#include "WalletWarehousePair.generated.inc"')
s=s.replace('try{return PairTest();}', 'try{return PairTest()&&WbTest();}')
s=s.replace('FLClient stock warehouse Transfer input test active: F8 toggles native trade/transfer.','FLClient Wallet v0.5 + Warehouse active: F8 trade/transfer, F9 wallet, F10 UI audit.')
assert 'void Restore(){' in s and 'Log("FLClient Wallet v0.5' in s
s=s.replace('void Restore(){','void Restore(){\n    if(flyInstalled){ReplaceCall(0x5b2938,reinterpret_cast<uintptr_t>(&FlyFrame),0x59e080);flyInstalled=false;}')
s=s.replace('Log("FLClient Wallet v0.5','flyInstalled=FlySupported()&&ReplaceCall(0x5b2938,0x59e080,reinterpret_cast<uintptr_t>(&FlyFrame));\n    Log(flyInstalled?"F9 independent hook ready":"F9 independent unavailable: unsupported UI or occupied tick");\n    Log("FLClient Wallet v0.7')
(p/'WalletWarehouse.generated.cpp').write_text(s,encoding='utf-8')
