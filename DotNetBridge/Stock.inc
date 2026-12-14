// Stock plugin support for the SHA256-pinned FLHook binary.
typedef int (__stdcall *StockAdminCallback)(const wchar_t*,const wchar_t*,const wchar_t*);
typedef int (__stdcall *StockLoginCallback)(unsigned,const wchar_t*);
static StockAdminCallback stockAdmin=nullptr;
static StockLoginCallback stockLogin=nullptr;
extern "C" int __stdcall FLBridge_RegisterStock(StockAdminCallback admin,StockLoginCallback login) {
    if(state!=1||GetCurrentThreadId()!=gameThread||stockAdmin||stockLogin||!admin||!login)return 0;
    stockAdmin=admin;stockLogin=login;return 1;
}
static bool CopyStockText(const std::wstring& text,wchar_t* output,unsigned capacity) {
    if(!output||!capacity||text.size()>=capacity)return false;
    memcpy(output,text.c_str(),(text.size()+1)*sizeof(wchar_t));return true;
}
extern "C" int __stdcall FLBridge_StockAccount(int op,const wchar_t* character,wchar_t* output,unsigned capacity,unsigned* number) {
    if(state!=2||GetCurrentThreadId()!=gameThread)return -1;
    if(!character||!output||!number||capacity<1||capacity>32768||wcsnlen_s(character,24)>=24)return -3;
    output[0]=0;*number=0;
    try{
        // Export ordinals 55,58,65,57,196 independently read from the pinned FLHook.dll.
        std::wstring name(character);
        if(name.empty())return -3;
        void* account=Hook<void*(__cdecl*)(const std::wstring&)>(55)(name);
        if(!account)return 3;
        if(op==1){
            std::wstring id=Hook<std::wstring(__cdecl*)(void*)>(58)(account);
            return !id.empty()&&CopyStockText(id,output,capacity)?0:-4;
        }
        if(op==2){*number=Hook<unsigned(__cdecl*)(void*)>(65)(account);return 0;}
        if(op==4){
            if(!engineVerified)return -2; // HkGetCharFileName uses the same pinned server RVA.
            std::wstring file;
            int code=Hook<int(__cdecl*)(WS,std::wstring&)>(63)(name,file);
            if(code)return code;
            if(file.empty()||file.find_first_not_of(L"abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-")!=std::wstring::npos)return -3;
            return CopyStockText(file,output,capacity)?0:-4;
        }
        if(op==3){
            if(!engineVerified)return -2; // HkGetAccountDirName depends on a fixed server.dll RVA.
            std::wstring dir;
            int code=Hook<int(__cdecl*)(void*,std::wstring&)>(57)(account,dir);
            if(code)return code;
            if(dir.empty()||dir==L"."||dir==L".."||dir.find_first_not_of(L"abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-")!=std::wstring::npos)return -3;
            const std::string& root=*Hook<const std::string*>(196);
            if(root.empty()||root.size()>16000)return -3;
            int n=MultiByteToWideChar(CP_ACP,0,root.c_str(),-1,nullptr,0);
            if(n<=1)return -3;
            std::wstring full(n,L'\0');
            if(!MultiByteToWideChar(CP_ACP,0,root.c_str(),-1,&full[0],n))return -3;
            full.resize(n-1);
            if(full.back()!=L'\\'&&full.back()!=L'/')full+=L'\\';
            full+=dir;
            wchar_t canonical[32768];
            DWORD len=GetFullPathNameW(full.c_str(),32768,canonical,nullptr);
            if(!len||len>=32768)return -3;
            return CopyStockText(std::wstring(canonical,len),output,capacity)?0:-4;
        }
        return -2;
    }catch(int code){return code;}catch(...){Log("Stock account operation exception");return -5;}
}
// Original tempban observes PLUGIN_HkIServerImpl_Login (43), after Server.Login,
// before the rest of FLHook's login handling. Copy ONLY its bounded account ID.
static void __stdcall StockLogin(const void* login,unsigned client) {
    returncode=DEFAULT_RETURNCODE;
    if(state!=2||!stockLogin||!login||client<1||client>249||GetCurrentThreadId()!=gameThread||inCommand||inEvent)return;
    wchar_t account[37]={};
    memcpy(account,login,36*sizeof(wchar_t));
    if(!account[0])return;
    try {
        if(stockLogin(client,account)==1) {
            int code=Hook<int(__cdecl*)(const std::wstring&)>(87)(L"id "+std::to_wstring(client));
            if(!code){returncode=SKIPPLUGINS_NOFUNCTIONCALL;Log("Stock login rejected by managed policy");}
            else Log("Stock login kick failed");
        }
    }catch(...){Log("Stock login policy exception");}
}
static void AddStockHooks(PLUGIN_INFO* p) {
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&StockLogin,(PLUGIN_CALLBACKS)43,0));
}
