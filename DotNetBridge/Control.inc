// Local FLHook console only. The exact pinned binary exports CConsole::DoPrint;
// compare the first virtual slot rather than trusting a username or a chat command.
static volatile LONG pendingControl=0;
static bool __cdecl ConsoleControl(void* cmd,const std::wstring& token) {
    returncode=DEFAULT_RETURNCODE;
    if(state!=2||!cmd||GetCurrentThreadId()!=gameThread)return false;
    LONG action=0;
    if(token==L"csreload")action=1;
    else if(token==L"csplugins")action=2;
    else if(token==L"csautoon")action=3;
    else if(token==L"csautooff")action=4;
    else if(token==L"cscommands")action=6;
    else if(token==L"tempban"||token==L"tempunban"||token==L"tempbans"||token==L"getstats"||token==L"fleetlist"||token==L"csnpcvalidate"||token==L"csdronevalidate"||token==L"csdockmodules"||token==L"csrecipes"||token==L"csrecipe"||token==L"csevents"||token==L"cswarehousepending")action=5;
    else return false;
#ifndef BRIDGE_SMOKE_TEST
    FARPROC expected=GetProcAddress(hookModule,"?DoPrint@CConsole@@UAEXABV?$basic_string@_WU?$char_traits@_W@std@@V?$allocator@_W@2@@std@@@Z");
    if(!expected||!*reinterpret_cast<FARPROC**>(cmd)||(*reinterpret_cast<FARPROC**>(cmd))[0]!=expected)return false;
#else
    if(cmd!=reinterpret_cast<void*>(1))return false;
#endif
    if(action==5) {
        if(!stockAdmin)return false;
        try{
            std::wstring a,b;
#ifndef BRIDGE_SMOKE_TEST
            if(token==L"tempban"||token==L"tempunban"||token==L"csrecipe") {
                a=token==L"csrecipe"?Hook<std::wstring(__thiscall*)(void*,unsigned)>(8)(cmd,1):Hook<std::wstring(__thiscall*)(void*,unsigned)>(5)(cmd,1);
                b=Hook<std::wstring(__thiscall*)(void*,unsigned)>(8)(cmd,2);
            }
#else
            a=token==L"csrecipe"?L"fixture_recipe":L"CI Pilot";b=L"5";
#endif
            if(stockAdmin(token.c_str(),a.c_str(),b.c_str())!=1)return false;
            returncode=SKIPPLUGINS_NOFUNCTIONCALL;return true;
        }catch(...){Log("Stock admin dispatch exception");return false;}
    }
    if(InterlockedCompareExchange(&pendingControl,action,0)!=0) {
        Log("Console control request already pending");
    }else Log("Local console control request accepted");
    returncode=SKIPPLUGINS_NOFUNCTIONCALL;return true;
}
extern "C" int __stdcall FLBridge_TakeControl() {
    if(state!=2||GetCurrentThreadId()!=gameThread)return 0;
    return InterlockedExchange(&pendingControl,0);
}
extern "C" int __stdcall FLBridge_ConsolePrint(const wchar_t* text) {
    if(state!=2||GetCurrentThreadId()!=gameThread||!text||wcsnlen_s(text,2049)>2048)return 0;
#ifdef BRIDGE_SMOKE_TEST
    // Capture real managed output for startup and formatting regression tests.
    char utf8[8192]={};
    int len=WideCharToMultiByte(CP_UTF8,0,text,-1,utf8,sizeof(utf8),nullptr,nullptr);
    if(len<=0)return 0;
    FILE* file=nullptr;
    if(fopen_s(&file,"console-output.txt","ab")||!file)return 0;
    size_t written=fwrite(utf8,1,len-1,file);fclose(file);
    return written==static_cast<size_t>(len-1)?1:0;
#else
    try {
        Hook<void(__cdecl*)(std::wstring,...)>(17)(std::wstring(L"%ls"),text);
        return 1;
    }catch(...){return 0;}
#endif
}
