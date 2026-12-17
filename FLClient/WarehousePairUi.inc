// Native WH2 interface for the exact tested executable. No external windows.
// Client data is only advisory. Every mutation is authorized by Warehouse.NET.
static SRWLOCK inboxLock=SRWLOCK_INIT;
struct Lock { Lock(){AcquireSRWLockExclusive(&inboxLock);} ~Lock(){ReleaseSRWLockExclusive(&inboxLock);} };
static std::wstring waitingId;
static std::vector<std::wstring> inbox;
static const unsigned maxFrame=1800;
static std::wstring request, ticket, notice=L"Select Warehouse, Cargo or Buy";
static std::wstring mode=L"local";
static int category=0,page=1,selected=0,amount=1,stepIndex=0,maxTransfer=100000,cashBalance=0;
static bool active=false,busyRequest=false,more=false,locked=false,dirty=true,actionRequest=false,refreshLater=false,gotBegin=false;
static unsigned wantedRows=0;
static ULONGLONG requestTime=0,refreshTime=0;
static const int steps[]={1,10,100,1000,10000};
static const wchar_t* cats[]={L"Commodity",L"Internal",L"External",L"Weapons",L"Ammunition"};
struct Row {unsigned arch=0;long long qty=0;int price=0;std::wstring name;};
static std::vector<Row> rows,staged;

static std::vector<std::wstring> Split(const std::wstring& s){
    std::vector<std::wstring> r;size_t i=0;
    for(;;){size_t j=s.find(L'|',i);r.push_back(s.substr(i,j-i));if(j==std::wstring::npos)break;i=j+1;if(r.size()>16)return {};}
    return r;
}
static bool Num(const std::wstring& s,long long max,long long& value){
    if(s.empty()||s.size()>19)return false;long long n=0;
    for(wchar_t c:s){if(c<L'0'||c>L'9'||n>(max-(c-L'0'))/10)return false;n=n*10+(c-L'0');}
    if(n>max)return false;value=n;return true;
}
static bool Hex(const std::wstring& s){if(s.size()!=32)return false;for(auto c:s)if(!((c>=L'0'&&c<=L'9')||(c>=L'a'&&c<=L'f')))return false;return true;}
static std::wstring Decode(const std::wstring& b64){
    if(b64.size()>800)return L"?";
    BYTE bytes[600]={};DWORD n=sizeof(bytes);
    if(!CryptStringToBinaryW(b64.c_str(),(DWORD)b64.size(),CRYPT_STRING_BASE64,bytes,&n,nullptr,nullptr))return L"?";
    wchar_t out[601]={};
    int chars=MultiByteToWideChar(CP_UTF8,MB_ERR_INVALID_CHARS,(const char*)bytes,(int)n,out,600);
    if(chars<=0)return L"?";
    std::wstring s(out,chars);for(auto& c:s)if(c<32)c=L' ';
    return s;
}
static std::wstring Short(const std::wstring& s,size_t n){return s.size()<=n?s:s.substr(0,n-3)+L"...";}
static std::wstring NewId(){
    GUID guid={};if(FAILED(CoCreateGuid(&guid)))return L"";
    wchar_t out[33]={};const unsigned char* b=reinterpret_cast<const unsigned char*>(&guid);
    const wchar_t* h=L"0123456789abcdef";
    for(int i=0;i<16;i++){out[2*i]=h[b[i]>>4];out[2*i+1]=h[b[i]&15];}
    return out;
}
template<class T>static T Export(HMODULE m,const char* n){return reinterpret_cast<T>(GetProcAddress(m,n));}
using Constructor=void*(__thiscall*)(void*);
using Destructor=void(__thiscall*)(void*);
using ReadXml=bool(__thiscall*)(void*,void*,const char*,unsigned);
using WriteRdl=bool(__thiscall*)(void*,const void*,char*,unsigned,unsigned&);
using ExtractRdl=bool(__thiscall*)(void*,unsigned short*,unsigned,unsigned&,const char*,unsigned);
using GetChat=void*(__cdecl*)();
using SubmitChat=void(__thiscall*)(void*,unsigned,unsigned,const void*,unsigned,int);
using Incoming=void(__thiscall*)(void*,unsigned,unsigned,unsigned,const char*);
static bool Send(const std::wstring& command){
    // RemoteServer's actual IChatServer vtable slot zero was verified in the
    // supplied binary: exported GetChatServerInterface -> SubmitChat.
    HMODULE common=GetModuleHandleW(L"common.dll"),remote=GetModuleHandleW(L"remoteserver.dll");
    if(!common||!remote||command.size()>240||command.find_first_of(L"<>&\r\n")!=std::wstring::npos)return false;
    auto getter=Export<GetChat>(remote,"GetChatServerInterface");
    auto submit=Export<SubmitChat>(remote,"?SubmitChat@IServerImpl@@UAEXUCHAT_ID@@KPBX0H@Z");
    auto rc=Export<Constructor>(common,"??0RenderDisplayList@@QAE@XZ");
    auto rd=Export<Destructor>(common,"??1RenderDisplayList@@QAE@XZ");
    auto xc=Export<Constructor>(common,"??0XMLReader@@QAE@XZ");
    auto wc=Export<Constructor>(common,"??0BinaryRDLWriter@@QAE@XZ");
    auto xr=Export<ReadXml>(common,"?read_buffer@XMLReader@@UAE_NAAVRenderDisplayList@@PBDI@Z");
    auto wr=Export<WriteRdl>(common,"?write_buffer@BinaryRDLWriter@@UAE_NABVRenderDisplayList@@PADIAAI@Z");
    if(!getter||!submit||!rc||!rd||!xc||!wc||!xr||!wr)return false;
    if(reinterpret_cast<uintptr_t>(getter)!=reinterpret_cast<uintptr_t>(remote)+0x9890||
       reinterpret_cast<uintptr_t>(submit)!=reinterpret_cast<uintptr_t>(remote)+0x9040)return false;
    void* chat=getter();if(!chat||!*reinterpret_cast<void***>(chat)||(*reinterpret_cast<void***>(chat))[0]!=reinterpret_cast<void*>(submit))return false;
    // All three native objects have bounded SDK storage. Allocate more than
    // the legacy 1024-byte SDK placeholders, aligned for x86.
    alignas(16) unsigned char display[4096]={},xmlReader[4096]={},writer[4096]={};
    rc(display);xc(xmlReader);wc(writer);
    std::wstring xml=L"<?xml version=\"1.0\" encoding=\"UTF-16\"?><RDL><PUSH/><TEXT>"+command+L"</TEXT><PARA/><POP/></RDL>\n\n";
    char wire[4096]={};unsigned n=0;
    bool ok=xr(xmlReader,display,reinterpret_cast<const char*>(xml.data()),(unsigned)(xml.size()*2))&&wr(writer,display,wire,sizeof(wire),n)&&n>0&&n<=sizeof(wire);
    rd(display);
    if(!ok)return false;
    // The remote engine supplies the actual authenticated client identity.
    // Channel 0x10001 is the ordinary system command path, consumed by FLHook.
    submit(chat,0,n,wire,0x10001,-1);
    return true;
}
static bool SendProtected(const std::wstring& cmd){
    __try{return Send(cmd);}
    __except(EXCEPTION_EXECUTE_HANDLER){Log("WH2 native send exception");return false;}
}
static bool Consume(unsigned channel,unsigned length,const char* bytes){
    if(channel!=0x10000||!bytes||!length||length>4096)return false;
    HMODULE common=GetModuleHandleW(L"common.dll");if(!common)return false;
    auto ctor=Export<Constructor>(common,"??0BinaryRDLReader@@QAE@XZ");
    auto extract=Export<ExtractRdl>(common,"?extract_text_from_buffer@BinaryRDLReader@@UAE_NPAGIAAIPBDI@Z");
    if(!ctor||!extract)return false;
    alignas(16) unsigned char reader[4096]={};
    // Oversized output buffer also accommodates legacy callers that pass bytes.
    wchar_t out[4096]={};unsigned used=0;
    ctor(reader);
    if(!extract(reader,reinterpret_cast<unsigned short*>(out),2048,used,bytes,length))return false;
    size_t count=wcsnlen_s(out,2048);if(!count||count>=2048||count>maxFrame)return false;
    std::wstring s(out,count);
    while(!s.empty()&&(s.back()==L'\n'||s.back()==L'\r'))s.pop_back();
    if(s.size()<38||s.compare(0,4,L"WH2|")||s[36]!=L'|')return false;
    Lock guard;
    if(waitingId.empty()||s.compare(4,32,waitingId)!=0)return false;
    if(inbox.size()<32)inbox.push_back(s);
    return true;
}
void __fastcall ReceiveChat(void* self,void*,unsigned target,unsigned channel,unsigned length,const char* bytes){
    bool consumed=false;
    __try{consumed=Consume(channel,length,bytes);}
    __except(EXCEPTION_EXECUTE_HANDLER){Log("WH2 native receive exception");}
    if(!consumed)reinterpret_cast<Incoming>(0x5a6250)(self,target,channel,length,bytes);
}
static void CloseRequest(){
    Lock guard;waitingId.clear();inbox.clear();
    busyRequest=false;request.clear();gotBegin=false;staged.clear();dirty=true;
}
static bool Begin(const std::wstring& args,bool act){
    if(busyRequest)return false;
    std::wstring id=NewId();if(id.empty()){notice=L"Request ID unavailable";dirty=true;return false;}
    {Lock guard;waitingId=id;inbox.clear();}
    request=id;busyRequest=true;actionRequest=act;gotBegin=false;staged.clear();requestTime=GetTickCount64();dirty=true;
    if(!SendProtected(L"/whui2 "+id+L" "+args)){
        CloseRequest();ticket.clear();notice=L"Game connection unavailable";return false;
    }
    notice=act?L"Processing transaction...":L"Loading...";return true;
}

// Stock commodity trader integration, exact PE32 ABI.
// No control factories, UI layout, cargo/market entries or client money writes.
// 480432: NN_Dealer::calculateMax(GoodId, int& reason), __thiscall ret 8.
// 482833: NN_Inventory::buySelected(quantity), __thiscall ret 4.
// 483580: NN_Dealer::selectedGood() (the same resolver called by native buy).
// common.dll Good2Arch converts the GoodId to the server's archetype ID.
static unsigned storageBin=0,spaceArch=0;
static long long usedMilli=-1,freeMilli=-1,unitMilli=-1;
static std::wstring pilotName;
static bool binOpen=false;
static unsigned binPage=0;
static std::vector<std::wstring> binNames={L"STORAGE",L"CONTAINER 1",L"CONTAINER 2",L"CONTAINER 3"};
static bool ReadBins(const std::vector<std::wstring>& a){
    if(a.size()<7||a.size()>15||storageBin>=a.size()-3)return false;
    std::vector<std::wstring> list;
    for(size_t i=3;i<a.size();++i){
        auto n=Decode(a[i]);
        if(n.empty()||n.size()>16||n==L"?")return false;
        list.push_back(n);
    }
    if(list.front()!=L"STORAGE")return false;
    binNames.swap(list);if(binPage>=binNames.size())binPage=0;
    return true;
}
static void HideBinControls(void*);
static bool SpaceFrame(const std::vector<std::wstring>& a,unsigned expectedArch){
    long long bin,arch,used,free,unit;
    auto value=[](const std::wstring& v,long long& n){if(v==L"-"){n=-1;return true;}return Num(v,1000000000000LL,n);};
    if(a.size()!=9||!Num(a[3],11,bin)||bin!=storageBin||!Num(a[4],0xffffffffLL,arch)||arch!=expectedArch||
       !value(a[5],used)||!value(a[6],free)||!value(a[7],unit))return false;
    spaceArch=(unsigned)arch;usedMilli=used;freeMilli=free;unitMilli=unit;pilotName=Decode(a[8]);return true;
}
struct StockKey {
    unsigned bin=0;
    void* dealer=nullptr;
    unsigned good=0,arch=0,baseId=0;
    int price=0,cash=0;
    bool withdraw=false,deposit=false,sale=false;
    bool Transfer() const {return withdraw||deposit;}
    const wchar_t* Mode() const {return sale?L"sell":deposit?L"cargo":withdraw?L"local":L"shop";}
    bool Valid() const {return dealer&&good&&arch&&baseId&&(Transfer()?price==0:price>0)&&((int)withdraw+(int)deposit+(int)sale<=1)&&cash>=0;}
    bool operator==(const StockKey& b) const {
        return bin==b.bin&&dealer==b.dealer&&good==b.good&&arch==b.arch&&baseId==b.baseId&&price==b.price&&cash==b.cash&&withdraw==b.withdraw&&deposit==b.deposit&&sale==b.sale;
    }
};
struct StockQuote {
    StockKey key;
    std::wstring token;
    int limit=0;
    long long qty=0;
    bool begun=false,row=false,valid=false;
    ULONGLONG when=0;
};
using NativeMax=int(__thiscall*)(void*,unsigned,int*);
using NativeBuy=void(__thiscall*)(void*,unsigned);
using NativeSelected=unsigned(__thiscall*)(void*);
using NativePrice=int(__thiscall*)(void*,unsigned);
using Good2ArchFn=unsigned(__cdecl*)(unsigned);
static StockKey wanted,requested;
static StockQuote offer;
static void* updatingDealer=nullptr;
static void* previousDealer=nullptr;
static ULONGLONG lastDealerTick=0,nextSend=0;
static bool uncertain=false;
static int lastReportedMax=-1;
static bool transferMode=false,transferPainting=false;
// Called only on the UI thread. A queued WM_KEYDOWN survives a quick tap
// between game updates; the held-state edge remains a DirectInput fallback.
struct TransferInputEdge {
    bool held=false, queued=false, accepted=false;
    ULONGLONG queuedAt=0,lastAccepted=0;
    void Note(ULONGLONG now){queued=true;queuedAt=now;}
    void Reset(){*this=TransferInputEdge();}
    bool Poll(bool foreground,bool down,ULONGLONG now){
        if(!foreground){queued=false;held=down;return false;}
        bool edge=down&&!held;
        bool message=queued&&now>=queuedAt&&now-queuedAt<=400;
        held=down;queued=false;
        if((!edge&&!message)||(accepted&&now-lastAccepted<220))return false;
        lastAccepted=now;accepted=true;return true;
    }
};
static TransferInputEdge transferInput;
static HHOOK transferKeyHook=nullptr;
static DWORD transferKeyThread=0;
static bool transferKeyArmed=false;
static bool OwnForeground(){
    DWORD pid=0;GetWindowThreadProcessId(GetForegroundWindow(),&pid);
    return pid==GetCurrentProcessId();
}
// Shared local NN_Dealer coordinates. Caption and input use the same grid.
static constexpr float BinY(unsigned id){return 424.f+30.f*id;}
static int BinHit(int x,int y,int w,int h){
    if(w<=0||h<=0||x<0||y<0||x>=w||y>=h)return -1;
    float dx=(x-w*.5f)*600.f/h, cy=y*600.f/h;
    if(std::fabs(dx-5.f)>77.f)return -1;
    for(unsigned i=0;i<=5;i++)
        if(std::fabs(cy-(384.f+1.023f*(BinY(i)-412.f)))<=12.5f)return (int)i;
    return -1;
}
static int GameBinHit(){
    const auto state=reinterpret_cast<const volatile int*>(0x616840);
    const auto size=reinterpret_cast<const volatile int*>(0x610850);
    return BinHit(state[0],state[1],size[0],size[1]);
}
static LRESULT CALLBACK TransferGetMessage(int code,WPARAM removal,LPARAM argument){
    if(code==HC_ACTION&&removal==PM_REMOVE&&argument&&transferKeyArmed){
        const MSG* m=reinterpret_cast<const MSG*>(argument);
        const ULONG_PTR flags=(ULONG_PTR)m->lParam;
        if((m->message==WM_KEYDOWN||m->message==WM_SYSKEYDOWN)&&m->wParam==VK_F8&&
           (flags&(1ul<<30))==0&&OwnForeground())transferInput.Note(GetTickCount64());
    }
    return CallNextHookEx(nullptr,code,removal,argument);
}
static void RemoveTransferKeyHook(){
    transferKeyArmed=false;
    if(transferKeyHook)UnhookWindowsHookEx(transferKeyHook);
    transferKeyHook=nullptr;transferKeyThread=0;transferInput.Reset();
}
static void AttachTransferKeyHook(){
    DWORD thread=GetCurrentThreadId();
    if(transferKeyThread==thread)return;
    if(transferKeyThread!=0)RemoveTransferKeyHook();
    transferKeyThread=thread;
    transferKeyHook=SetWindowsHookExW(WH_GETMESSAGE,&TransferGetMessage,nullptr,thread);
    Log(transferKeyHook?"Transfer input: game-thread F8 messages enabled.":
                        "Transfer input: no game-thread hook; held F8 fallback only.");
}
static void* transferRoot=nullptr;
static unsigned transferArch=0,transferScroll=0,transferAmount=1;
static unsigned transferVisible[5]={},cargoVisible[5]={};
static unsigned cargoScroll=0;
static bool transferDeposit=false;
static void* saleRoot=nullptr;
static void* saleTotalLabel=nullptr;
static void* saleTotalValue=nullptr;
static unsigned saleArch=0,saleVisible[5]={};
static void PaintSale(void* self);
static void CancelSale(void* self);
static void ChooseSale(void* self,unsigned arch);
static void ClearNativeSelection(void* self);
static std::wstring transferError;
static void RestoreTransferWelcome(void* self);
static void ChooseTransfer(unsigned arch,bool deposit);
static int transferMaximum=0;
static void UpdateTransferMode(void* self);
static void PrepareTransfer(void* self);
static void PaintTransfer(void* self);
static void RestoreTransferAppearance(void* self);
static bool IsTransfer(void* self){
    return transferMode&&self&&self==transferRoot&&Read<uintptr_t>(self,0)==dealerTable&&
           Read<unsigned>(self,0x978)==1&&(Read<unsigned char>(self,0x6c)&1)!=0;
}

static bool DealerMenu(void* self){
    return self&&self==transferRoot&&Read<uintptr_t>(self,0)==dealerTable&&
        Read<unsigned>(self,0x978)==1&&(Read<unsigned char>(self,0x6c)&1);
}
static bool SaleActive(void* self){
    return saleArch&&self&&self==saleRoot&&!IsTransfer(self)&&
           Read<uintptr_t>(self,0)==dealerTable&&Read<unsigned>(self,0x978)==1&&
           (Read<unsigned char>(self,0x6c)&1)!=0;
}
// Read-only warehouse data adapter. A complete sequence of server pages is
// committed atomically. The display never becomes an actual cargo list.
struct WarehousePages {
    std::vector<Row> loaded,building;
    std::wstring mode=L"sell";
    unsigned base=0,page=1,count=0,seen=0;
    bool begun=false,more=false,ready=false,refresh=true;
    bool Feed(const std::vector<std::wstring>& a){
        long long cat,p,b,n,m,pend,lim,cash,idx,arch,qty,price;
        if(a.size()<3)return false;
        if(a[2]==L"BEGIN"){
            if(begun||a.size()!=13||a[3]!=mode||!Num(a[4],0,cat)||
               !Num(a[5],128,p)||p!=page||!Num(a[6],0xffffffffLL,b)||b!=base||
               (a[7]!=L"-"&&!Hex(a[7]))||!Num(a[8],3,n)||!Num(a[9],1,m)||
               (m&&n!=3)||!Num(a[10],1,pend)||!Num(a[11],100000,lim)||!lim||
               !Num(a[12],2147483647LL,cash))return false;
            if(building.size()+n>384)return false;
            count=(unsigned)n;seen=0;more=m!=0;begun=true;return true;
        }
        if(a[2]==L"ROW"){
            if(!begun||a.size()!=8||seen>=count||!Num(a[3],2,idx)||idx!=seen||
               !Num(a[4],0xffffffffLL,arch)||!arch||!Num(a[5],(std::numeric_limits<long long>::max)(),qty)||!qty||
               !Num(a[6],2147483647LL,price))return false;
            for(const auto& r:building)if(r.arch==arch)return false;
            Row r;r.arch=(unsigned)arch;r.qty=qty;r.price=(int)price;r.name=Decode(a[7]);
            building.push_back(r);++seen;return true;
        }
        if(a[2]==L"END"){
            if(!begun||a.size()!=4||!Num(a[3],3,n)||n!=count||seen!=count)return false;
            if(more&&page>=128)return false;
            begun=false;
            if(more){++page;}else{loaded.swap(building);building.clear();ready=true;refresh=false;page=1;}
            return true;
        }
        return false;
    }
    void Restart(){building.clear();page=1;count=seen=0;begun=more=false;refresh=true;}
};
static WarehousePages stockView,cargoView;
static bool cargoPageRequest=false;
static bool pageRequest=false,painting=false;
static void* viewOwner=nullptr;
static unsigned stockScroll=0;
static void* paintedPane=nullptr;
static void* paintedTitle=nullptr;
static void* paintedGauge[4]={};
static unsigned char gaugeFlags[4]={};
static void ResetView(void* dealer,unsigned baseId){
    storageBin=0;binPage=0;binNames={L"STORAGE",L"CONTAINER 1",L"CONTAINER 2",L"CONTAINER 3"};binOpen=false;spaceArch=0;usedMilli=freeMilli=unitMilli=-1;pilotName.clear();
    stockView=WarehousePages();if(IsTransfer(dealer))stockView.mode=L"local";stockView.base=baseId;viewOwner=dealer;stockScroll=0;
    cargoView=WarehousePages();cargoView.mode=L"cargo";cargoView.base=baseId;cargoScroll=0;
    transferArch=0;transferDeposit=false;transferMaximum=0;
    saleRoot=nullptr;saleArch=0;
    for(auto& a:saleVisible)a=0;
    for(auto& a:cargoVisible)a=0;
}
static void RetryView(){
    (cargoPageRequest?cargoView:stockView).Restart();pageRequest=false;cargoPageRequest=false;nextSend=GetTickCount64()+2500;
}
static bool ParseView(const std::vector<std::wstring>& a){
    if(a.size()<3||a[0]!=L"WH2"||a[1]!=request)return false;
    if(a[2]==L"ERROR"&&a.size()==4){
        transferError=Decode(a[3]);Log("Warehouse list refused by server.");CloseRequest();RetryView();return true;
    }
    WarehousePages& view=cargoPageRequest?cargoView:stockView;
    if(!view.Feed(a))return false;
    if(a[2]==L"END"){
        CloseRequest();pageRequest=false;cargoPageRequest=false;nextSend=GetTickCount64()+150;
        if(view.ready&&!view.refresh){
            char s[96];sprintf_s(s,"Native warehouse snapshot committed: %u rows",(unsigned)view.loaded.size());Log(s);
        }
    }
    return true;
}
static void DropOfferForList();
static bool ScheduleView(){
    if(!viewOwner||!stockView.base)return false;
    bool cargo=IsTransfer(viewOwner)&&cargoView.refresh;
    if(!stockView.refresh&&!cargo)return false;
    if(busyRequest||uncertain||GetTickCount64()<nextSend)return true;
    DropOfferForList();
    cargoPageRequest=!stockView.refresh&&cargo;
    WarehousePages& view=cargoPageRequest?cargoView:stockView;
    pageRequest=true;
    std::wstring args=IsTransfer(viewOwner)?L"storage9 "+std::to_wstring(storageBin)+L" "+view.mode+L" ":L"sellpage "+std::to_wstring(storageBin)+L" ";
    if(!Begin(args+std::to_wstring(view.page),false))RetryView();
    return true;
}
static bool Root(void* p){
    return p&&Read<uintptr_t>(p,0)==dealerTable&&Named(p,"NN_Dealer");
}
static bool StockMode(void* p){
    // Mode 1 is the commodity-trader branch. Equipment (3), sell (2),
    // standalone inventory and space remain original, without this hook.
    return Root(p)&&Read<unsigned>(p,0x978)==1&&
      (Read<unsigned char>(p,0x6c)&1)!=0&&Read<unsigned>(p,0x3a4)!=0xffffffffu;
}
static StockKey MakeKey(void* p,unsigned good){
    StockKey k;
    if(!good||!StockMode(p)||IsTransfer(p)||SaleActive(p))return k;
    void* linked=Read<void*>(p,0x974);
    if(!linked||Read<uintptr_t>(linked,0)!=inventoryTable||Read<void*>(linked,0x360)!=p)return k;
    HMODULE common=GetModuleHandleW(L"common.dll");
    auto convert=common?Export<Good2ArchFn>(common,"?Good2Arch@@YAII@Z"):nullptr;
    if(!convert||reinterpret_cast<uintptr_t>(convert)!=*reinterpret_cast<uintptr_t*>(0x5c6360))return k;
    k.bin=storageBin;k.dealer=p;k.good=good;k.arch=convert(good);
    k.baseId=*reinterpret_cast<const unsigned*>(0x66873c);
    k.price=reinterpret_cast<NativePrice>(0x47f040)(p,good);
    k.cash=*reinterpret_cast<const int*>(0x673364);
    if(!k.Valid())return StockKey();
    return k;
}
static int QuotedLimit(const StockQuote& q,const StockKey& k,ULONGLONG now){
    if(!q.valid||!k.Valid()||!(q.key==k)||q.token.empty()||now-q.when>=105000)return 0;
    long long limit=(std::min<long long>)(q.limit,q.qty);
    if(k.Transfer())return (int)limit;
    if(k.sale)return (int)(std::min<long long>)(limit,(2147483647LL-k.cash)/k.price);
    return (int)(std::min<long long>)(limit,k.cash/k.price);
}
static void DropOffer(){offer=StockQuote();lastReportedMax=-1;}
static void DropOfferForList(){DropOffer();}
static void LogKey(const char* tag,const StockKey& k,int n){
    char s[200]={};sprintf_s(s,"%s good=%u arch=%u base=%u price=%d cash=%d quantity=%d",tag,k.good,k.arch,k.baseId,k.price,k.cash,n);Log(s);
}
static void LogReply(const wchar_t* prefix,const std::wstring& msg){
    std::wstring line=std::wstring(prefix)+msg;
    char buf[900]={};int n=WideCharToMultiByte(CP_UTF8,0,line.c_str(),-1,buf,sizeof(buf),nullptr,nullptr);
    if(n>0)Log(buf);
}
static bool ParseStock(const std::vector<std::wstring>& a){
    if(a.size()<3||a[0]!=L"WH2"||a[1]!=request)return true;
    if(a[2]==L"BINS")return pageRequest&&!actionRequest&&ReadBins(a);
    if(a[2]==L"SPACE")return !actionRequest&&(pageRequest||requested.Transfer())&&SpaceFrame(a,pageRequest?0:requested.arch);
    if(pageRequest)return ParseView(a);
    if(a[2]==L"OK"||a[2]==L"ERROR"){
        if(a.size()!=4)return false;
        bool wasAction=actionRequest;
        std::wstring reply=Decode(a[3]);
        LogReply(wasAction?L"Warehouse action result: ":L"Stock quote rejected: ",reply);
        if(wasAction||requested.Transfer()||requested.sale){
            transferError=a[2]==L"ERROR"?reply:L"";
            if(transferError==L"Invalid warehouse UI request"&&requested.withdraw)
                transferError=L"Update server Warehouse plugin to v0.5.2.";
        }
        CloseRequest();DropOffer();if(wasAction){stockView.Restart();cargoView.Restart();}nextSend=GetTickCount64()+(wasAction?300:2500);
        return true;
    }
    if(actionRequest)return false;
    long long cat,p,b,n,m,pending,lim,cash,idx,arch,qty,price;
    if(a[2]==L"BEGIN"){
        if(offer.begun||a.size()!=13||a[3]!=requested.Mode()||
           !Num(a[4],0,cat)||!Num(a[5],1,p)||p!=1||
           !Num(a[6],0xffffffffLL,b)||b!=requested.baseId||
           !Hex(a[7])||!Num(a[8],1,n)||n!=1||
           !Num(a[9],1,m)||m||!Num(a[10],1,pending)||pending||
           !Num(a[11],100000,lim)||!lim||
           !Num(a[12],2147483647LL,cash)||cash!=requested.cash)return false;
        offer.key=requested;offer.token=a[7];offer.limit=(int)lim;offer.begun=true;return true;
    }
    if(a[2]==L"ROW"){
        if(a.size()!=8||!offer.begun||offer.row||
           !Num(a[3],0,idx)||!Num(a[4],0xffffffffLL,arch)||arch!=requested.arch||
           !Num(a[5],(std::numeric_limits<long long>::max)(),qty)||qty<=0||
           !Num(a[6],2147483647LL,price)||price!=requested.price)return false;
        if(!requested.Transfer()&&!requested.sale&&(qty>offer.limit||qty>requested.cash/requested.price))return false;
        offer.qty=qty;offer.row=true;return true;
    }
    if(a[2]==L"END"){
        if(a.size()!=4||!offer.begun||!offer.row||!Num(a[3],1,n)||n!=1)return false;
        offer.valid=true;offer.when=GetTickCount64();
        if(requested.Transfer()||requested.sale)transferError.clear();
        LogKey("Stock quote accepted",offer.key,QuotedLimit(offer,offer.key,offer.when));
        CloseRequest();return true;
    }
    return false;
}
static void ProcessStock(){
    std::vector<std::wstring> frames;
    {Lock guard;frames.swap(inbox);}
    for(auto& s:frames){
        if(!busyRequest)break;
        if(!ParseStock(Split(s))){
            if(actionRequest)uncertain=true;
            if(pageRequest)RetryView();
            CloseRequest();DropOffer();nextSend=GetTickCount64()+2500;
            Log("Invalid stock WH2 response; no purchase retry.");break;
        }
    }
    if(busyRequest&&GetTickCount64()-requestTime>8000){
        if(actionRequest)uncertain=true;
        if(pageRequest)RetryView();
        CloseRequest();DropOffer();nextSend=GetTickCount64()+3000;
        Log(uncertain?"Purchase confirmation missing; restart after checking /wh list.":"Stock quote timed out.");
    }
}
static std::wstring QuotePrefix(const StockKey& k){
    if(k.Transfer())return L"quote8 "+std::to_wstring(k.bin)+L" "+k.Mode()+L" ";
    return std::wstring(k.sale?L"sellquote ":L"buyquote ")+std::to_wstring(k.bin)+L" ";
}
static std::wstring BinAction(const StockKey& k,unsigned count){
    return L"binact "+offer.token+L" "+std::to_wstring(k.arch)+L" "+std::to_wstring(count)+L" "+std::to_wstring(k.bin);
}
static void ScheduleStock(){
    if(!wanted.Valid()||(!wanted.Transfer()&&!wanted.sale&&wanted.cash<wanted.price)||busyRequest||uncertain||GetTickCount64()<nextSend)return;
    if(QuotedLimit(offer,wanted,GetTickCount64())>0)return;
    DropOffer();requested=wanted;nextSend=GetTickCount64()+250;
    std::wstring query=QuotePrefix(requested);
    if(Begin(query+std::to_wstring(requested.arch),false))LogKey(requested.Transfer()?"Transfer quote requested":"Stock quote requested",requested,0);
    else nextSend=GetTickCount64()+3000;
}
static int ComputeStockMax(void* self,unsigned good,int* reason,int original){
    if(fault||!reason||updatingDealer!=self)return original;
    StockKey k=MakeKey(self,good);
    if(!k.Valid())return original;
    wanted=k;
    // Keep all original error paths except hold/cash-limited calculations.
    // The original caller still performs its own rank/reputation/filter checks.
    if(*reason!=0&&*reason!=1&&*reason!=2)return original;
    int n=!busyRequest&&!uncertain?QuotedLimit(offer,k,GetTickCount64()):0;
    if(n<=0)return original;
    *reason=0;
    if(n!=lastReportedMax){LogKey("Native slider maximum",k,n);lastReportedMax=n;}
    return n;
}
int __fastcall StockMaxHook(void* self,void*,unsigned good,int* reason){
    int n=reinterpret_cast<NativeMax>(0x4837a0)(self,good,reason);
    __try{return ComputeStockMax(self,good,reason,n);}
    __except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Stock max hook exception; warehouse purchase disabled.");return n;}
}
static bool TargetPurchase(void* inv){
    if(!inv||Read<uintptr_t>(inv,0)!=inventoryTable)return false;
    void* p=Read<void*>(inv,0x360);
    return StockMode(p)&&Read<void*>(p,0x974)==inv;
}
// Only this call site is hooked. All sell and noncommodity calls are stock.
// For a targeted purchase NEVER call the original routine after sending (or
// failing to send) WH2: it would debit cash/add cargo a second time.
static bool RoutePurchase(void* inv,unsigned n){
    if(inv&&Read<uintptr_t>(inv,0)==inventoryTable&&(IsTransfer(Read<void*>(inv,0x360))||SaleActive(Read<void*>(inv,0x360)))){Log("Native purchase suppressed during warehouse transfer/sale.");return true;}
    if(!TargetPurchase(inv))return false;
    if(fault||busyRequest||uncertain||!n){Log("Stock buy blocked: no fresh authorization or action pending.");return true;}
    void* p=Read<void*>(inv,0x360);
    unsigned good=reinterpret_cast<NativeSelected>(0x483580)(p);
    StockKey k=MakeKey(p,good);
    int max=QuotedLimit(offer,k,GetTickCount64());
    if(max<=0||n>(unsigned)max){LogKey("Stock buy blocked: quote missing or amount changed",k,(int)n);return true;}
    std::wstring args=BinAction(k,n);
    DropOffer();nextSend=GetTickCount64()+300;
    if(!Begin(args,true)){
        uncertain=true;Log("Stock buy send failed; verify stock before restarting.");
    }else LogKey("Native BUY redirected to warehouse",k,(int)n);
    return true;
}
void __fastcall StockBuyHook(void* self,void*,unsigned n){
    bool handled=true;
    __try{handled=RoutePurchase(self,n);}
    __except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Stock buy hook exception; native purchase suppressed.");}
    if(!handled)reinterpret_cast<NativeBuy>(0x47eab0)(self,n);
}
static void PollBinMenu(void*);
static void RestoreBinDetails(void*);
static void BeforeStock(void* self){
    updatingDealer=nullptr;
    if(!Root(self))return;
    RestoreBinDetails(self);
    RestoreTransferWelcome(self);
    HideBinControls(self);
    if((Read<unsigned char>(self,0x6c)&1)==0||Read<unsigned>(self,0x978)!=1){
        if(transferRoot==self){binOpen=false;transferKeyArmed=false;transferInput.Reset();}
        if(saleRoot==self)CancelSale(self);
        if(transferMode&&transferRoot==self){
            if(Read<unsigned>(self,0x978)==1)RestoreTransferAppearance(self);
            else {storageBin=0;binOpen=false;stockView=WarehousePages();}
            transferMode=false;transferArch=0;transferMaximum=0;
            if(busyRequest&&!actionRequest){CloseRequest();if(pageRequest)RetryView();pageRequest=false;}
            DropOffer();
        }
        return;
    }
    ProcessStock();
    ULONGLONG now=GetTickCount64();
    unsigned currentBase=*reinterpret_cast<const unsigned*>(0x66873c);
    if(previousDealer!=self||now-lastDealerTick>2000||stockView.base!=currentBase){
        if(busyRequest&&!actionRequest){CloseRequest();pageRequest=false;cargoPageRequest=false;}
        if(!busyRequest)DropOffer();
        ResetView(self,currentBase);
        previousDealer=self;lastReportedMax=-1;
    }
    lastDealerTick=now;
    UpdateTransferMode(self);
    PollBinMenu(self);
    wanted=StockKey();updatingDealer=self;
    if(IsTransfer(self)||SaleActive(self))PrepareTransfer(self);
}
static void HideStorageGauge(void*);
static void PaintMenu(void*);
static void AfterStock(){
    updatingDealer=nullptr;
    if(paintedPane&&!IsTransfer(previousDealer)&&previousDealer&&Root(previousDealer)&&Read<void*>(previousDealer,0x974)==paintedPane)
        HideStorageGauge(paintedPane);
    if(IsTransfer(previousDealer))PaintTransfer(previousDealer);
    else if(SaleActive(previousDealer))PaintSale(previousDealer);
    if(DealerMenu(previousDealer)&&!IsTransfer(previousDealer))PaintMenu(previousDealer);
    if(ScheduleView())return;
    if(!wanted.Valid()){if(!busyRequest)DropOffer();return;}
    ScheduleStock();
}
void __fastcall DealerUpdate(void* self,void*){
    if(!fault){
        __try{BeforeStock(self);}
        __except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Stock update pre-hook exception.");}
    }
    reinterpret_cast<Method>(dealerUpdate)(self);
    if(!fault&&updatingDealer==self){
        __try{AfterStock();}
        __except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Stock update post-hook exception.");}
    }else updatingDealer=nullptr;
}
// Exact original commodity list: 47C740 receives 13 stack arguments,
// increments the logical row index, and populates the original controls.
using NativeRow=bool(__thiscall*)(void*,unsigned*,unsigned,unsigned,int,int,
    unsigned,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned);
using NativeFinish=void(__thiscall*)(void*,unsigned);
using NativeFill=void(__thiscall*)(void*,void*,unsigned,unsigned);
template<class T>static void WriteUi(void* p,unsigned off,T value){
    *reinterpret_cast<T*>(reinterpret_cast<unsigned char*>(p)+off)=value;
}
static bool CommodityLinked(void* self){
    if(!self||Read<uintptr_t>(self,0)!=inventoryTable)return false;
    void* dealer=Read<void*>(self,0x360);
    return Root(dealer)&&Read<unsigned>(dealer,0x978)==1&&
        (Read<unsigned char>(dealer,0x6c)&1)&&Read<void*>(dealer,0x974)==self;
}
static bool WarehousePane(void* self){return CommodityLinked(self)&&!IsTransfer(Read<void*>(self,0x360));}
static int ControlOp(void* p,int op,unsigned a,unsigned b){
    if(!p)return 0;
    auto vt=Read<uintptr_t>(p,0);
    return reinterpret_cast<Perform>(*reinterpret_cast<uintptr_t*>(vt+0xa8))(p,op,a,b);
}
static std::string LowerName(void*);
static std::vector<std::pair<void*,unsigned char>> extraGauges;
static void HideStorageGauge(void* self){
    void* p=Read<void*>(self,0xc);
    for(unsigned i=0;p&&i<512&&Read<void*>(p,4)==self;i++){
        auto name=LowerName(p);
        if(name.find("cargo")!=std::string::npos||name.find("holdspace")!=std::string::npos||name.find("capacity")!=std::string::npos){
            bool seen=false;for(auto& saved:extraGauges)if(saved.first==p)seen=true;
            if(!seen)extraGauges.emplace_back(p,Read<unsigned char>(p,0x6c));
            ControlOp(p,1,1,0);
        }
        auto next=Read<void*>(p,8);if(next==p)break;p=next;
    }
    const unsigned offsets[]={0x4cc,0x4d4,0x4dc,0x338};
    for(unsigned i=0;i<4;i++){
        void* gauge=Read<void*>(self,offsets[i]);
        if(gauge&&paintedGauge[i]==gauge&&Read<void*>(gauge,4)==self)ControlOp(gauge,1,1,0);
    }
}
static void RestorePaneAppearance(void* self){
    if(paintedPane!=self)return;
    void* child=Read<void*>(self,0xc);
    for(unsigned i=0;child&&i<512&&Read<void*>(child,4)==self;i++){
        for(auto& saved:extraGauges)if(child==saved.first)ControlOp(child,1,(saved.second&1)?0:1,0);
        auto next=Read<void*>(child,8);if(next==child)break;child=next;
    }
    extraGauges.clear();
    void* title=Read<void*>(self,0x384);
    if(title==paintedTitle&&title)ControlOp(title,0x1e,0x213f,0);
    const unsigned offsets[]={0x4cc,0x4d4,0x4dc,0x338};
    for(unsigned i=0;i<4;++i){
        void* p=Read<void*>(self,offsets[i]);
        if(p&&p==paintedGauge[i])WriteUi<unsigned char>(p,0x6c,gaugeFlags[i]);
        paintedGauge[i]=nullptr;
    }
    paintedPane=nullptr;paintedTitle=nullptr;
}
static void PaintWarehouse(void* self){
    if(!WarehousePane(self)||Read<unsigned>(self,0x32c)!=4)return;
    void* dealer=Read<void*>(self,0x360);
    bool same=stockView.ready&&dealer==viewOwner&&stockView.base==*reinterpret_cast<const unsigned*>(0x66873c);
    unsigned total=same?(unsigned)stockView.loaded.size():0;
    stockScroll=(std::min)(stockScroll,total>5?total-5:0);
    // The highlight belongs only to this renderer. Clear the synthetic
    // selection before handing the control back to the game.
    unsigned chosen=0xffffffffu;
    if(SaleActive(dealer))for(unsigned i=stockScroll;i<total&&i<stockScroll+5;++i)
        if(stockView.loaded[i].arch==saleArch)chosen=i;
    WriteUi<unsigned>(self,0x3a4,chosen);
    WriteUi<unsigned>(self,0x3cc,0xffffffffu);
    WriteUi<void*>(self,0x4f4,nullptr);
    WriteUi<unsigned>(self,0x3c4,stockScroll);
    unsigned index=stockScroll;
    for(auto& arch:saleVisible)arch=0;
    auto row=reinterpret_cast<NativeRow>(0x47c740);
    for(unsigned i=stockScroll;i<total&&i<stockScroll+5;++i){
        const Row& r=stockView.loaded[i];
        int count=(int)(std::min<long long>)(r.qty,2147483647LL);
        unsigned before=index;
        row(self,&index,r.arch,4,count,r.price,0,0,0,0,1,0,0,0);
        if(index==before+1&&before-stockScroll<5)saleVisible[before-stockScroll]=r.arch;
    }
    reinterpret_cast<NativeFinish>(0x47f3e0)(self,index);
    ClearNativeSelection(self);
    WriteUi<unsigned>(self,0x3c8,total);
    void* scroll=Read<void*>(self,0x3d0);
    ControlOp(scroll,0x37,0,total?total-1:0);
    ControlOp(scroll,0x38,stockScroll,0);
    void* title=Read<void*>(self,0x384);
    const unsigned offsets[]={0x4cc,0x4d4,0x4dc,0x338};
    if(paintedPane!=self){extraGauges.clear();paintedPane=self;paintedTitle=title;
        for(unsigned i=0;i<4;++i){paintedGauge[i]=nullptr;gaugeFlags[i]=0;}}
    if(title){
        std::wstring name=storageBin&&storageBin<binNames.size()?std::to_wstring(storageBin)+L" / "+binNames[storageBin]:L"WAREHOUSE";
        SetText(title,name.c_str());
    }
    for(unsigned i=0;i<4;++i){
        void* p=Read<void*>(self,offsets[i]);
        if(!p)continue;
        if(paintedGauge[i]!=p){paintedGauge[i]=p;gaugeFlags[i]=Read<unsigned char>(p,0x6c);}
        WriteUi<unsigned char>(p,0x6c,(unsigned char)(Read<unsigned char>(p,0x6c)&~3));
    }
}
// Render only server-verified transferable commodity stacks in the original
// left inventory rows. The native fill still maintains the real hold gauge,
// and no synthetic row is passed to vanilla sell/equip handlers.
static void PaintTransferCargo(void* self){
    if(!CommodityLinked(self)||!IsTransfer(Read<void*>(self,0x360))||Read<unsigned>(self,0x32c)!=4)return;
    bool ready=cargoView.ready&&!cargoView.refresh&&cargoView.base==*reinterpret_cast<const unsigned*>(0x66873c);
    unsigned total=ready?(unsigned)cargoView.loaded.size():0;
    cargoScroll=(std::min)(cargoScroll,total>5?total-5:0);
    unsigned chosen=0xffffffffu;
    if(transferDeposit)for(unsigned i=cargoScroll;i<total&&i<cargoScroll+5;++i)
        if(cargoView.loaded[i].arch==transferArch)chosen=i;
    WriteUi<unsigned>(self,0x3a4,chosen);
    WriteUi<unsigned>(self,0x3cc,0xffffffffu);
    WriteUi<void*>(self,0x4f4,nullptr);
    WriteUi<unsigned>(self,0x3c4,cargoScroll);
    for(auto& arch:cargoVisible)arch=0;
    unsigned index=cargoScroll;
    auto row=reinterpret_cast<NativeRow>(0x47c740);
    for(unsigned i=cargoScroll;i<total&&i<cargoScroll+5;++i){
        const Row& r=cargoView.loaded[i];
        unsigned before=index;
        row(self,&index,r.arch,4,(int)(std::min<long long>)(r.qty,2147483647LL),0,0,0,0,0,1,0,0,0);
        if(index==before+1&&before-cargoScroll<5)cargoVisible[before-cargoScroll]=r.arch;
    }
    reinterpret_cast<NativeFinish>(0x47f3e0)(self,index);
    WriteUi<unsigned>(self,0x3c8,total);
    void* scroll=Read<void*>(self,0x3d0);
    ControlOp(scroll,0x37,0,total?total-1:0);
    ControlOp(scroll,0x38,cargoScroll,0);
    for(unsigned i=0;i<5;++i){
        ControlOp(Read<void*>(self,0x410+i*4),1,1,0);
        ControlOp(Read<void*>(self,0x460+i*4),1,1,0);
    }
    WriteUi<unsigned>(self,0x3a4,0xffffffffu);
    WriteUi<unsigned>(self,0x3cc,0xffffffffu);
    WriteUi<void*>(self,0x4f4,nullptr);
}
static void FillWarehouse(void* self,void* list,unsigned a,unsigned b){
    auto native=reinterpret_cast<NativeFill>(0x47d2f0);
    if(!WarehousePane(self)||Read<unsigned>(self,0x32c)!=4){
        RestorePaneAppearance(self);native(self,list,a,b);
        if(CommodityLinked(self)&&IsTransfer(Read<void*>(self,0x360))){
            painting=true;PaintTransferCargo(self);painting=false;
        }
        return;
    }
    // Let the original update refresh native credits and construct its controls
    // using only its own cargo data. Clear synthetic display indices first.
    WriteUi<unsigned>(self,0x3a4,0xffffffffu);
    WriteUi<unsigned>(self,0x3c4,0);
    WriteUi<void*>(self,0x4f4,nullptr);
    native(self,list,a,b);
    painting=true;PaintWarehouse(self);painting=false;
}
void __fastcall WarehouseFillHook(void* self,void*,void* list,unsigned a,unsigned b){
    if(fault){reinterpret_cast<NativeFill>(0x47d2f0)(self,list,a,b);return;}
    __try{FillWarehouse(self,list,a,b);}
    __except(EXCEPTION_EXECUTE_HANDLER){painting=false;fault=true;Log("Warehouse native row exception; restart client.");}
}
static bool LeftEvent(void* self,int op,unsigned sender,unsigned value,int* result){
    if(CommodityLinked(self)&&IsTransfer(Read<void*>(self,0x360))){
        *result=1;
        if(painting||transferPainting||fault)return true;
        if(op==0x3e&&sender==(unsigned)Read<void*>(self,0x3d0)){
            cargoScroll=value;return true;
        }
        if(op==0x1a||op==0x26){
            if(sender&&sender==(unsigned)Read<void*>(self,0x4d8))return false;
            for(unsigned i=0;i<5;++i){
                if(sender&&(sender==(unsigned)Read<void*>(self,0x438+i*4)||
                   sender==(unsigned)Read<void*>(self,0x3fc+i*4)||
                   sender==(unsigned)Read<void*>(self,0x460+i*4))){
                    if(cargoVisible[i])ChooseTransfer(cargoVisible[i],true);
                    return true;
                }
            }
        }
        // Never route synthetic row indices to the vanilla sale/equip logic.
        return true;
    }
    if(!WarehousePane(self))return false;
    if(op==0x3e&&sender==(unsigned)Read<void*>(self,0x3d0)){
        if(!painting)stockScroll=value;
        *result=1;return true;
    }
    // Stock rows contain warehouse items, never actual cargo records.
    if(op==0x1a||op==0x26){
        if(sender&&sender==(unsigned)Read<void*>(self,0x4d8))return false;
        *result=1;
        if(painting||transferPainting||fault)return true;
        for(unsigned i=0;i<5;++i){
            if(sender&&(sender==(unsigned)Read<void*>(self,0x438+i*4)||
               sender==(unsigned)Read<void*>(self,0x3fc+i*4)||
               sender==(unsigned)Read<void*>(self,0x460+i*4))){
                if(saleVisible[i])ChooseSale(Read<void*>(self,0x360),saleVisible[i]);
                return true;
            }
        }
        return true;
    }
    if(op==0x2c||op==0x2d){*result=1;return true;}
    return false;
}
int __fastcall WarehouseLeftEvent(void* self,void*,int op,unsigned sender,unsigned value){
    int result=0;
    __try{if(LeftEvent(self,op,sender,value,&result))return result;}
    __except(EXCEPTION_EXECUTE_HANDLER){fault=true;return 1;}
    return reinterpret_cast<Perform>(0x479d10)(self,op,sender,value);
}
void __fastcall WarehouseSellGuard(void* self,void*,unsigned n){
    __try{if(CommodityLinked(self)){Log("Native sale suppressed in warehouse modes.");return;}}
    __except(EXCEPTION_EXECUTE_HANDLER){fault=true;return;}
    reinterpret_cast<NativeBuy>(0x47eea0)(self,n);
}
// Stock Transfer mode. Uses only controls constructed by NN_Dealer itself.
// All synthetic selection lives in this adapter; no item is inserted into
// actual ship cargo or global market records.
static void UiVisible(void* self,unsigned off,bool show){
    ControlOp(Read<void*>(self,off),1,show?0:1,0);
}
static void UiText(void* self,unsigned off,const wchar_t* s){
    ControlOp(Read<void*>(self,off),0x1d,(unsigned)s,0);
}
static void ClearNativeSelection(void* self){
    if(!self)return;
    WriteUi<unsigned>(self,0x3a4,0xffffffffu);
    WriteUi<unsigned>(self,0x3cc,0xffffffffu);
    WriteUi<void*>(self,0x4f4,nullptr);
}
static void RestoreTransferAppearance(void* self){
    if(!Root(self))return;
    HideBinControls(self);binOpen=false;
    stockView=WarehousePages();stockView.base=*reinterpret_cast<const unsigned*>(0x66873c);
    void* pane=Read<void*>(self,0x974);
    if(pane&&Read<uintptr_t>(pane,0)==inventoryTable)ControlOp(Read<void*>(pane,0x384),0x1e,0x213f,0);
    RestoreTransferWelcome(self);
    ControlOp(Read<void*>(self,0x384),0x1e,0x2143,0);
    ControlOp(Read<void*>(self,0x9a0),0x1e,0xbc9,0);
    ControlOp(Read<void*>(self,0x9a8),0x1e,0xbc8,0);
    ClearNativeSelection(self);
    WriteUi<unsigned>(self,0x3c4,0);
    WriteUi<unsigned>(self,0x3c8,0xffffffffu);
}
static void CancelSale(void* self){
    if(saleRoot!=self)return;
    saleRoot=nullptr;saleArch=0;transferMaximum=0;transferAmount=1;transferError.clear();
    if(busyRequest&&!actionRequest&&!pageRequest)CloseRequest();
    DropOffer();
    if(Root(self)){
        RestoreTransferWelcome(self);
        ControlOp(Read<void*>(self,0x9a0),0x1e,0xbc9,0);
        ControlOp(Read<void*>(self,0x9a8),0x1e,0xbc8,0);
        ClearNativeSelection(self);
    }
}
static void ChooseSale(void* self,unsigned arch){
    if(!Root(self)||IsTransfer(self)||!arch||busyRequest&&actionRequest||uncertain)return;
    if(saleRoot==self&&saleArch==arch)return;
    if(busyRequest&&!pageRequest)CloseRequest();
    saleRoot=self;saleArch=arch;transferAmount=1;transferMaximum=0;transferError.clear();
    DropOffer();ClearNativeSelection(self);nextSend=GetTickCount64()+150;
}
static void UpdateTransferMode(void* self){
    AttachTransferKeyHook();
    bool foreground=OwnForeground();
    if(transferRoot!=self){
        transferMode=false;transferRoot=self;transferArch=0;transferScroll=0;cargoScroll=0;transferDeposit=false;transferError.clear();
        transferAmount=1;transferMaximum=0;transferInput.Reset();
    }
    transferKeyArmed=true;
    bool down=(GetAsyncKeyState(VK_F8)&0x8000)!=0;
    if(!transferInput.Poll(foreground,down,GetTickCount64()))return;
    if(busyRequest&&actionRequest){
        Log("Transfer input: F8 ignored while transaction confirmation is pending.");return;
    }
    if(busyRequest){CloseRequest();if(pageRequest)RetryView();pageRequest=false;}
    CancelSale(self);DropOffer();transferMode=!transferMode;transferArch=0;transferScroll=0;cargoScroll=0;transferDeposit=false;transferError.clear();
    if(transferMode){binPage=storageBin/4*4;binOpen=false;spaceArch=0;usedMilli=freeMilli=unitMilli=-1;pilotName.clear();
        stockView=WarehousePages();stockView.mode=L"local";stockView.base=*reinterpret_cast<const unsigned*>(0x66873c);
        cargoView.Restart();cargoView.base=stockView.base;cargoView.mode=L"cargo";}
    transferAmount=1;transferMaximum=0;
    for(auto& x:transferVisible)x=0;
    for(auto& x:cargoVisible)x=0;
    ClearNativeSelection(self);
    void* left=Read<void*>(self,0x974);
    if(left&&Read<uintptr_t>(left,0)==inventoryTable){
        ClearNativeSelection(left);WriteUi<unsigned>(left,0x3c4,0);
        RestorePaneAppearance(left);
    }
    if(!transferMode)RestoreTransferAppearance(self);
    nextSend=GetTickCount64()+150;
    Log(transferMode?"Native Transfer mode entered (F8).":"Native Trade mode restored (F8).");
}
static void PrepareTransfer(void* self){
    ClearNativeSelection(self);
    void* left=Read<void*>(self,0x974);
    if(left&&Read<uintptr_t>(left,0)==inventoryTable)ClearNativeSelection(left);
}
static void ChooseTransfer(unsigned arch,bool deposit){
    if(busyRequest&&actionRequest)return;
    if(arch==transferArch&&deposit==transferDeposit)return;
    if(busyRequest&&!pageRequest)CloseRequest();
    transferArch=arch;transferDeposit=deposit;transferAmount=1;transferMaximum=0;transferError.clear();
    DropOffer();nextSend=GetTickCount64()+150;
}
static const Row* TransferRow(unsigned arch){
    const WarehousePages& source=transferDeposit?cargoView:stockView;
    if(!source.ready||source.refresh||!arch||source.base!=*reinterpret_cast<const unsigned*>(0x66873c))return nullptr;
    for(const auto& r:source.loaded)if(r.arch==arch)return &r;
    return nullptr;
}
static StockKey TransferKey(void* self){
    StockKey k;
    if(!IsTransfer(self)||stockView.base!=*reinterpret_cast<const unsigned*>(0x66873c))return k;
    const Row* r=TransferRow(transferArch);
    if(!r)return k;
    k.bin=storageBin;k.dealer=self;k.good=k.arch=r->arch;k.baseId=stockView.base;k.price=0;
    k.cash=*reinterpret_cast<const int*>(0x673364);k.withdraw=!transferDeposit;k.deposit=transferDeposit;
    return k;
}
// The server's loadquote uses the same hold and volume APIs as the actual
// transfer. No guessed client-side cargo structure or duplicate calculation.
static const Row* SaleRow(unsigned arch){
    if(!stockView.ready||stockView.refresh||!arch||stockView.base!=*reinterpret_cast<const unsigned*>(0x66873c))return nullptr;
    for(const auto& r:stockView.loaded)if(r.arch==arch)return &r;
    return nullptr;
}
static StockKey SaleKey(void* self){
    StockKey k;
    if(!SaleActive(self))return k;
    const Row* r=SaleRow(saleArch);
    if(!r||r->price<=0)return k;
    k.dealer=self;k.good=k.arch=r->arch;k.baseId=stockView.base;k.price=r->price;
    k.cash=*reinterpret_cast<const int*>(0x673364);k.sale=true;k.bin=storageBin;return k;
}
static int TransferLimit(void* self,const StockKey& k){
    if(fault||uncertain||busyRequest||stockView.refresh||(k.Transfer()&&cargoView.refresh)||!k.Valid()||(!k.Transfer()&&!k.sale))return 0;
    int quoted=QuotedLimit(offer,k,GetTickCount64());
    return quoted;
}

// The stock dealer update reconstructs its welcome/help text whenever the
// native market selection is empty. In Transfer that selection must stay
// empty for safety. Mask obsolete text in the live dealer control tree after
// rendering, restore it before every original update and when leaving.
// Protect the real row widgets, detail controls, info card and close controls.
struct WelcomeHidden {void* control;std::string name;unsigned char flags;};
static void* welcomeOwner=nullptr;
static std::vector<WelcomeHidden> welcomeHidden;
static std::vector<std::string> welcomeReported;
static std::string LowerName(void* p){
    const char* raw=reinterpret_cast<const char*>(p)+0x18;
    std::string n(raw,strnlen_s(raw,64));
    for(auto& c:n)if(c>='A'&&c<='Z')c=(char)(c-'A'+'a');
    return n;
}
static bool Starts(const std::string& n,const char* prefix){return n.compare(0,strlen(prefix),prefix)==0;}
static bool IsWelcomeName(const std::string& n){
    return n.find("welcome")!=std::string::npos||n.find("instruction")!=std::string::npos||
           n.find("buyhelp")!=std::string::npos||n.find("sellhelp")!=std::string::npos||
           n.find("dealerhelp")!=std::string::npos||n.find("introtext")!=std::string::npos;
}
static bool ProtectedTransferControl(void* self,void* p,const std::string& name){
    if(p==saleTotalLabel||p==saleTotalValue)return true;
    const unsigned keep[]={0x364,0x368,0x36c,0x370,0x384,0x3d0,0x4d8,
        0x9a0,0x9a4,0x9a8,0x9ac,0x9b0,0x9b4,0x9b8,0x9bc,0x9cc,0x9d0,0x9d4};
    for(unsigned off:keep)if(p==Read<void*>(self,off))return true;
    // Each five-row stock list uses these existing controls; no replacement.
    for(unsigned off=0x3fc;off<=0x4c4;off+=4)if(p==Read<void*>(self,off))return true;
    return Starts(name,"itemname")||Starts(name,"itemquantity")||Starts(name,"itemview")||
        Starts(name,"itemmesh")||Starts(name,"itembutton")||Starts(name,"itemdamage")||
        Starts(name,"itemprice")||Starts(name,"infocard")||Starts(name,"filter_")||
        Starts(name,"inventory_close")||Starts(name,"dealer_close")||Starts(name,"playertitle")||
        Starts(name,"playercash")||Starts(name,"cargolabel");
}
static void WalkWelcome(void* self,void* parent,unsigned depth,unsigned& budget,bool restore){
    if(!parent||depth>6||!budget)return;
    void* p=Read<void*>(parent,0x0c);
    for(unsigned i=0;p&&i<256&&budget;++i){
        if(Read<void*>(p,4)!=parent)break;
        --budget;
        void* next=Read<void*>(p,8);
        if(p!=Read<void*>(self,0x974)&&!Named(p,"NN_Inventory")){
            std::string name=LowerName(p);
            if(restore){
                for(const auto& h:welcomeHidden)if(h.control==p&&h.name==name){
                    unsigned char flags=Read<unsigned char>(p,0x6c);
                    WriteUi<unsigned char>(p,0x6c,(unsigned char)((flags&~3)|(h.flags&3)));
                    break;
                }
                WalkWelcome(self,p,depth+1,budget,true);
            }else{
                bool explicitWelcome=IsWelcomeName(name);
                bool keep=ProtectedTransferControl(self,p,name);
                bool text=Read<uintptr_t>(p,0)==textTable;
                if(explicitWelcome||(!keep&&text)){
                    unsigned char flags=Read<unsigned char>(p,0x6c);
                    if(flags&3){
                        WelcomeHidden h;h.control=p;h.name=name;h.flags=flags;
                        welcomeHidden.push_back(h);
                        WriteUi<unsigned char>(p,0x6c,(unsigned char)(flags&~3));
                        if(std::find(welcomeReported.begin(),welcomeReported.end(),name)==welcomeReported.end()){
                            welcomeReported.push_back(name);
                            char line[180]={};sprintf_s(line,"Transfer hid obsolete text control: %s type=%08x",name.c_str(),(unsigned)Read<uintptr_t>(p,0));Log(line);
                        }
                    }
                }else if(!keep)WalkWelcome(self,p,depth+1,budget,false);
            }
        }
        if(next==p)break;p=next;
    }
}
static void RestoreTransferWelcome(void* self){
    if(self!=welcomeOwner||welcomeHidden.empty())return;
    unsigned budget=700;WalkWelcome(self,self,0,budget,true);welcomeHidden.clear();
}
static void HideTransferWelcome(void* self){
    if(welcomeOwner!=self){welcomeOwner=self;welcomeHidden.clear();welcomeReported.clear();}
    unsigned budget=700;WalkWelcome(self,self,0,budget,false);
}

// Use the stock price controls, not the warning/status control (0x9d4).
// Prefer the actual Total field by native name and its row beneath Quantity.
// The original TextControl owns the font, alignment, colour and position;
// no extra controls are constructed and no coordinate offsets are rewritten.
struct TotalField {
    void* p=nullptr;
    unsigned off=0;
    float x=0,y=0;
    std::string name;
};
struct TotalChoice {int label=-1,value=-1;};
static bool TotalName(const std::string& n){
    return n.find("total")!=std::string::npos;
}
static TotalChoice ChooseTotalRow(const std::vector<TotalField>& fields,
                                  float quantityX,float quantityY,float valueX){
    TotalChoice result;
    float span=(std::max)(0.1f,std::fabs(valueX-quantityX));
    float tolerance=(std::max)(0.015f,span*0.12f);
    float best=-1.0e30f;
    // The pinned UI coordinate space has increasing Y upwards. Pair two
    // native text fields on the same row, left label and right amount.
    for(int i=0;i<(int)fields.size();++i){
        for(int j=0;j<(int)fields.size();++j){
            if(i==j)continue;
            const auto& a=fields[i];const auto& b=fields[j];
            if(a.x>=b.x||std::fabs(a.y-b.y)>tolerance||
               a.y>=quantityY-tolerance||b.y>=quantityY-tolerance)continue;
            float separation=b.x-a.x;
            if(separation<span*0.15f)continue;
            float score=(TotalName(a.name)||TotalName(b.name)?20.0f:0.0f)
                -4.0f*std::fabs(a.x-quantityX)/span
                -4.0f*std::fabs(b.x-valueX)/span
                -std::fabs(a.y-quantityY)/span;
            if(score>best){best=score;result.label=i;result.value=j;}
        }
    }
    if(result.value>=0)return result;
    // Some stock layouts use a single text control for the total.
    for(int i=0;i<(int)fields.size();++i){
        const auto& a=fields[i];
        if(a.y>=quantityY-tolerance)continue;
        float score=(TotalName(a.name)?20.0f:0.0f)
            -std::fabs(a.x-quantityX)/span-std::fabs(a.y-quantityY)/span;
        if(score>best){best=score;result.value=i;}
    }
    // Named original Total controls are a safe fallback if a modified
    // layout reports positions in a different local coordinate system.
    if(result.value<0){
        for(int i=0;i<(int)fields.size();++i)if(TotalName(fields[i].name)){
            result.value=i;break;
        }
    }
    return result;
}
static std::wstring FormatSaleMoney(long long value){
    std::wstring digits=std::to_wstring(value);
    for(int i=(int)digits.size()-3;i>0;i-=3)digits.insert((size_t)i,L",");
    return L"$"+digits;
}
static void* totalLogOwner=nullptr;
static bool totalLogDone=false;
static void AddTotalField(std::vector<TotalField>& fields,void* p,unsigned off){
    if(!p||Read<uintptr_t>(p,0)!=textTable)return;
    for(const auto& f:fields)if(f.p==p)return;
    Vec pos=Read<Vec>(p,0xa8);
    if(!std::isfinite(pos.x)||!std::isfinite(pos.y))return;
    TotalField f;f.p=p;f.off=off;f.x=pos.x;f.y=pos.y;f.name=LowerName(p);
    fields.push_back(f);
}
static void FindNamedTotalFields(std::vector<TotalField>& fields,void* parent,unsigned depth,unsigned& budget){
    if(!parent||depth>6||!budget)return;
    void* p=Read<void*>(parent,0x0c);
    for(unsigned i=0;p&&i<256&&budget;++i){
        if(Read<void*>(p,4)!=parent)break;
        --budget;
        void* next=Read<void*>(p,8);
        if(!Named(p,"NN_Inventory")){
            if(TotalName(LowerName(p)))AddTotalField(fields,p,0);
            FindNamedTotalFields(fields,p,depth+1,budget);
        }
        if(next==p)break;p=next;
    }
}
static void PaintNativeSaleTotal(void* self,long long total){
    saleTotalLabel=saleTotalValue=nullptr;
    void* quantityLabel=Read<void*>(self,0x9bc);
    void* quantityValue=Read<void*>(self,0x9cc);
    if(!quantityLabel||!quantityValue)return;
    Vec q=Read<Vec>(quantityLabel,0xa8),v=Read<Vec>(quantityValue,0xa8);
    if(!std::isfinite(q.x)||!std::isfinite(q.y)||!std::isfinite(v.x))return;
    std::vector<TotalField> fields;
    const unsigned nativePriceFields[]={0x9c0,0x9c4,0x9c8,0x9d8};
    for(unsigned off:nativePriceFields)AddTotalField(fields,Read<void*>(self,off),off);
    unsigned budget=600;
    FindNamedTotalFields(fields,self,0,budget);
    // Exclude the current Quantity widgets and the error field regardless
    // of names. Only native price text is eligible for the sale total.
    fields.erase(std::remove_if(fields.begin(),fields.end(),[&](const TotalField& f){
        return f.p==quantityLabel||f.p==quantityValue||f.p==Read<void*>(self,0x9d4);
    }),fields.end());
    TotalChoice choice=ChooseTotalRow(fields,q.x,q.y,v.x);
    if(totalLogOwner!=self){totalLogOwner=self;totalLogDone=false;}
    if(!totalLogDone){
        totalLogDone=true;
        char line[220]={};
        for(const auto& f:fields){
            sprintf_s(line,"Native sale total candidate: offset=%03x name=%s pos=(%.4f,%.4f)",f.off,f.name.c_str(),f.x,f.y);Log(line);
        }
        sprintf_s(line,"Native sale total anchors=(%.4f,%.4f)/(%.4f,%.4f) label=%d value=%d",q.x,q.y,v.x,v.y,choice.label,choice.value);Log(line);
    }
    if(choice.value<0){return;} // Never fall back to the misplaced warning.
    const std::wstring money=FormatSaleMoney(total);
    void* value=fields[choice.value].p;
    if(choice.label>=0){
        void* label=fields[choice.label].p;
        if(!SetText(label,L"Total:")||!SetText(value,money.c_str()))return;
        saleTotalLabel=label;ControlOp(label,1,0,0);
    }else{
        const std::wstring text=L"Total: "+money;
        if(!SetText(value,text.c_str()))return;
    }
    saleTotalValue=value;ControlOp(value,1,0,0);
}

static void PaintActionCenter(void* self,const StockKey& k){
    saleTotalLabel=saleTotalValue=nullptr;
    wanted=k;
    int max=TransferLimit(self,k);
    transferMaximum=max;
    if(max>0)transferAmount=(std::max)(1u,(std::min)(transferAmount,(unsigned)max));
    else transferAmount=1;
    const bool chosen=k.Valid();
    const bool sale=SaleActive(self);
    const bool rightward=sale||transferDeposit;
    // Clear stale central detail and quantity/status controls when no transfer
    // selection exists. The native renderer repopulates them only on selection.
    if(!chosen){
        const unsigned detailControls[]={0x364,0x368,0x36c,0x370,0x9d0,0x9d4};
        for(unsigned off:detailControls)UiVisible(self,off,false);
    }
    const unsigned priceControls[]={0x378,0x37c,0x380,0x9c0,0x9c4,0x9c8,0x9d8};
    for(unsigned off:priceControls)UiVisible(self,off,false);
    // The 0x9a8/0x9ac pair was observed pointing right in Transfer.
    // The opposite stock pair is used for warehouse -> ship.
    unsigned activeLabel=rightward?0x9a8:0x9a0;
    ControlOp(Read<void*>(self,activeLabel),0x1e,sale?0xbc9:0x48a,0);
    UiVisible(self,0x9a0,chosen&&!rightward);UiVisible(self,0x9a4,chosen&&!rightward);
    UiVisible(self,0x9a8,chosen&&rightward);UiVisible(self,0x9ac,chosen&&rightward);
    UiVisible(self,0x9b0,chosen);
    if(chosen){
        ControlOp(Read<void*>(self,0x9b0),0x03,0x32d,0);
        UiVisible(self,0x364,true);UiVisible(self,0x368,true);
        UiVisible(self,0x36c,true);UiVisible(self,0x370,true);
        // Original renderer sets selected model, name, and description.
        reinterpret_cast<void(__thiscall*)(void*,unsigned,unsigned)>(0x47ba90)(self,k.arch,0);
        const Row* r=sale?SaleRow(k.arch):TransferRow(k.arch);
        if(r){wchar_t q[32]={};swprintf_s(q,L"%lld",r->qty);UiText(self,0x9d0,q);}
        UiVisible(self,0x9d0,true);
    }
    // Only enable action/slider after a matching live server quote.
    UiVisible(self,0x9b0,max>0);
    UiVisible(self,0x9a0,max>0&&!rightward);UiVisible(self,0x9a4,max>0&&!rightward);
    UiVisible(self,0x9a8,max>0&&rightward);UiVisible(self,0x9ac,max>0&&rightward);
    UiVisible(self,0x9b4,max>0);UiVisible(self,0x9b8,max>0);
    UiVisible(self,0x9bc,max>0);UiVisible(self,0x9cc,max>0);
    if(max>0){
        void* slider=Read<void*>(self,0x9b8);
        ControlOp(slider,0x37,1,max);ControlOp(slider,0x38,transferAmount,0);
        WriteUi<unsigned>(self,0x988,transferAmount);
        wchar_t q[32]={};swprintf_s(q,L"%u",transferAmount);UiText(self,0x9cc,q);
        ControlOp(Read<void*>(self,0x9cc),0x43,max>1?1:0,max>1?8:0);
        UiVisible(self,0x9d4,false);
        if(sale)PaintNativeSaleTotal(self,(long long)k.price*transferAmount);
    }else if(chosen||sale){
        const wchar_t* statusText=uncertain?L"Check warehouse before retrying.":
            !transferError.empty()?transferError.c_str():
            busyRequest||stockView.refresh||(!sale&&cargoView.refresh)?L"Loading warehouse...":sale&&!chosen?L"Dealer does not buy this commodity.":sale?L"Waiting for sale authorization.":L"Waiting for transfer authorization.";
        UiText(self,0x9d4,statusText);
        UiVisible(self,0x9d4,true);
    }
    HideTransferWelcome(self);
}

static void PaintSale(void* self){
    if(!SaleActive(self))return;
    transferPainting=true;
    ClearNativeSelection(self);
    PaintActionCenter(self,SaleKey(self));
    transferPainting=false;
}
#include "StoragePanel.inc"
static void PaintTransfer(void* self){
    if(!IsTransfer(self)||!Root(self)||!(Read<unsigned char>(self,0x6c)&1))return;
    transferPainting=true;
    // The original update ran with no selected market row. Populate only
    // the visible right-side warehouse rows using its shared row routine.
    unsigned total=stockView.ready&&stockView.base==*reinterpret_cast<const unsigned*>(0x66873c)?
        (unsigned)stockView.loaded.size():0;

    transferScroll=(std::min)(transferScroll,total>5?total-5:0);
    unsigned selectedIndex=0xffffffffu;
    for(unsigned i=transferScroll;i<total&&i<transferScroll+5;++i){
        if(!transferDeposit&&stockView.loaded[i].arch==transferArch)selectedIndex=i;
    }
    if(!transferDeposit&&selectedIndex==0xffffffffu)transferArch=0;
    WriteUi<unsigned>(self,0x32c,4);
    WriteUi<unsigned>(self,0x3c4,transferScroll);
    WriteUi<unsigned>(self,0x3a4,selectedIndex);
    for(auto& x:transferVisible)x=0;
    auto row=reinterpret_cast<NativeRow>(0x47c740);
    unsigned index=transferScroll;
    for(unsigned i=transferScroll;i<total&&i<transferScroll+5;++i){
        const Row& r=stockView.loaded[i];
        unsigned before=index;
        int count=(int)(std::min<long long>)(r.qty,2147483647LL);
        row(self,&index,r.arch,4,count,0,0,0,0,0,1,0,0,0);
        if(index!=before+1)continue;
        unsigned slot=before-transferScroll;if(slot>=5)break;
        transferVisible[slot]=r.arch;
        // Stock dealer suppresses merchant quantity; reuse its quantity label
        // to show the actual server-side warehouse count.
        wchar_t q[32]={};swprintf_s(q,L"%lld",r.qty);
        UiText(self,0x424+slot*4,q);UiVisible(self,0x424+slot*4,true);
    }
    reinterpret_cast<NativeFinish>(0x47f3e0)(self,index);
    WriteUi<unsigned>(self,0x3c8,total);
    void* scroll=Read<void*>(self,0x3d0);
    ControlOp(scroll,0x37,0,total?total-1:0);
    ControlOp(scroll,0x38,transferScroll,0);
    for(unsigned i=0;i<5;++i){
        UiVisible(self,0x410+i*4,false);UiVisible(self,0x460+i*4,false);
        if(transferVisible[i]){
            wchar_t q[32]={};const Row* r=nullptr;
            for(const auto& v:stockView.loaded)if(v.arch==transferVisible[i]){r=&v;break;}
            if(r){swprintf_s(q,L"%lld",r->qty);UiText(self,0x424+i*4,q);UiVisible(self,0x424+i*4,true);}
        }
    }

    // Never leave a synthetic selection available to native market handlers.
    ClearNativeSelection(self);
    auto key=TransferKey(self);
    PaintActionCenter(self,key);
    PaintBins(self,key);
    transferPainting=false;
}
void __fastcall TransferDealerFill(void* self,void*){
    // In Transfer mode the original market never supplies the right list.
    // PaintTransfer binds the already-created rows after the stock update.
    if(!IsTransfer(self))reinterpret_cast<Method>(0x482a90)(self);
}
static void CommitTransfer(void* self){
    StockKey k=SaleActive(self)?SaleKey(self):TransferKey(self);int max=TransferLimit(self,k);
    if(!max||!transferAmount||transferAmount>(unsigned)max){Log("Transfer rejected: stale server quote or unavailable quantity.");return;}
    std::wstring args=BinAction(k,transferAmount);
    DropOffer();transferMaximum=0;nextSend=GetTickCount64()+300;
    if(!Begin(args,true)){uncertain=true;Log("Transfer send failed; verify warehouse and cargo before retrying.");}
    else LogKey(k.sale?"Native SELL warehouse -> dealer":k.deposit?"Native TRANSFER cargo -> warehouse":"Native TRANSFER warehouse -> cargo",k,(int)transferAmount);
}
static ULONGLONG binLastPage=0,binLastToggle=0;
static void ActivateBin(void* self,unsigned i){
    if(!DealerMenu(self)||(busyRequest&&actionRequest)||uncertain||i>5)return;
    auto tick=GetTickCount64();
    if(i==0){
        if(tick-binLastToggle<180)return;
        binLastToggle=tick;binPage=storageBin/4*4;binOpen=!binOpen;return;
    }
    if(!binOpen)return;
    if(i==5){
        if(binNames.size()<=4||tick-binLastPage<220)return;
        binLastPage=tick;binPage=binPage+4<binNames.size()?binPage+4:0;return;
    }
    unsigned choice=binPage+i-1;
    if(choice>=binNames.size())return;
    binOpen=false;
    if(choice==storageBin)return;
    if(busyRequest)CloseRequest();
    DropOffer();pageRequest=cargoPageRequest=false;
    char msg[96];sprintf_s(msg,"Storage selector: %u -> %u",storageBin,choice);Log(msg);
    storageBin=choice;spaceArch=0;transferArch=transferScroll=0;transferAmount=1;transferMaximum=0;
    transferError.clear();wanted=StockKey();requested=StockKey();
    CancelSale(self);stockScroll=0;for(auto& slot:saleVisible)slot=0;
    stockView=WarehousePages();stockView.mode=IsTransfer(self)?L"local":L"sell";stockView.base=*reinterpret_cast<const unsigned*>(0x66873c);
    cargoScroll=0;for(auto& slot:cargoVisible)slot=0;
    cargoView.Restart();for(auto& slot:transferVisible)slot=0;
    nextSend=GetTickCount64()+160;ClearNativeSelection(self);return;
}
static void PollBinMenu(void* self){
    static unsigned previous=0;
    static int armed=-1;
    if(!DealerMenu(self)||!OwnForeground()){previous=0;armed=-1;return;}
    const int keys[]={'1','2','3','4',VK_NEXT,VK_ESCAPE};
    unsigned mask=(*reinterpret_cast<const volatile unsigned*>(0x616850)&1u);
    for(unsigned i=0;i<6;i++)if(GetAsyncKeyState(keys[i])&0x8000)mask|=2u<<i;
    unsigned pressed=mask&~previous,released=previous&~mask;previous=mask;
    if(!binOpen){armed=-1;return;}
    if(pressed&64){binOpen=false;armed=-1;return;}
    for(unsigned i=1;i<=5;i++)if(pressed&(1u<<i)){armed=-1;ActivateBin(self,i);return;}
    int hit=GameBinHit();
    if(pressed&1){
        armed=hit;
        char msg[120];sprintf_s(msg,"Storage 0.8.5: game mouse down row=%d page=%u",hit,binPage);Log(msg);
    }
    if(released&1){
        int choice=armed;armed=-1;
        if(choice>0&&choice==hit)ActivateBin(self,(unsigned)choice);
    }
}
static bool TransferEvent(void* self,int op,unsigned sender,unsigned value,int* result){
    const bool sale=SaleActive(self);
    if(DealerMenu(self)&&!transferPainting&&!painting&&!fault&&(op==0x1a||op==0x26)){
        *result=1;
        if(sender){
            for(unsigned i=0;i<6;i++){
                if(sender!=(unsigned)Child(self,binControls[i])&&
                   sender!=(unsigned)Child(self,binControls[LabelIndex(i)]))continue;
                ActivateBin(self,i);return true;
            }
            if(binOpen&&sender!=(unsigned)Read<void*>(self,0x4d8))return true;
        }
    }
    if(binOpen&&DealerMenu(self)&&(op==0x3e||op==0x45)){*result=1;return true;}
    if(!IsTransfer(self)&&!sale)return false;
    *result=1;
    if(transferPainting||painting||fault)return true;
    if(op==0x3e){
        if(sender==(unsigned)Read<void*>(self,0x3d0)){
            if(sale){if(busyRequest&&actionRequest)return true;CancelSale(self);return false;}
            transferScroll=value;
        }
        if(sender==(unsigned)Read<void*>(self,0x9b8)&&transferMaximum>0)
            transferAmount=(std::max)(1u,(std::min)(value,(unsigned)transferMaximum));
        return true;
    }
    if(op==0x45){
        if(!sender||transferMaximum<=0)return true;
        const wchar_t* p=reinterpret_cast<const wchar_t*>(sender);
        unsigned n=0;unsigned i=0;
        for(;i<8&&p[i]>=L'0'&&p[i]<=L'9';++i)n=n*10+(p[i]-L'0');
        if(i&&p[i]==0)transferAmount=(std::max)(1u,(std::min)(n,(unsigned)transferMaximum));
        return true;
    }
    if(op==0x1a||op==0x26){
        if(sender&&sender==(unsigned)Read<void*>(self,0x4d8)){
            if(sale){CancelSale(self);return false;}
            // Restore stock labels and disarm transfer before the original close.
            transferKeyArmed=false;transferInput.Reset();
            transferMode=false;transferArch=0;transferMaximum=0;
            if(busyRequest&&!actionRequest){CloseRequest();if(pageRequest)RetryView();pageRequest=false;}
            DropOffer();RestoreTransferAppearance(self);
            return false;
        }
        if(sender&&(sender==(unsigned)Read<void*>(self,0x9b0)||
           sender==(unsigned)Read<void*>(self,0x9a0)||sender==(unsigned)Read<void*>(self,0x9a4)||
           sender==(unsigned)Read<void*>(self,0x9a8)||sender==(unsigned)Read<void*>(self,0x9ac))){
            CommitTransfer(self);return true;
        }
        for(unsigned i=0;i<5;++i){
            if(sender&&(sender==(unsigned)Read<void*>(self,0x438+i*4)||
               sender==(unsigned)Read<void*>(self,0x3fc+i*4)||
               sender==(unsigned)Read<void*>(self,0x460+i*4))){
                if(sale){
                    if(busyRequest&&actionRequest)return true;
                    CancelSale(self);return false; // original merchant selection resumes
                }
                unsigned arch=transferVisible[i];
                if(arch)ChooseTransfer(arch,false);
                return true;
            }
        }
        return true;
    }
    // Native market handlers (including drag/drop and hotkeys) must never
    // receive the warehouse row selection. Other original windows unaffected.
    return true;
}
int __fastcall WarehouseDealerEvent(void* self,void*,int op,unsigned sender,unsigned value){
    int result=0;
    __try{if(TransferEvent(self,op,sender,value,&result))return result;}
    __except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Transfer event fault; original transaction suppressed.");return 1;}
    return reinterpret_cast<Perform>(0x4822a0)(self,op,sender,value);
}
static bool TestTransferInput(){
    TransferInputEdge input;
    input.Note(100);
    if(!input.Poll(true,false,115))return false; // Press and release between ticks.
    if(input.Poll(true,true,130))return false;   // Same press from both sources.
    if(input.Poll(true,true,500))return false;   // No repeats while held.
    if(input.Poll(true,false,510))return false;
    if(!input.Poll(true,true,540))return false;  // Held-key fallback.
    input.Note(800);
    if(input.Poll(false,false,805)||input.Poll(true,false,815))return false;
    input.Note(900);
    if(input.Poll(true,false,1400))return false; // No deferred toggle after stall.
    input.Note(1500);
    return input.Poll(true,false,1510)&&!input.Poll(true,false,1520);
}
static bool TestNativeTotalRow(){
    std::vector<TotalField> f(4);
    f[0].x=-0.5f;f[0].y=0.5f;f[0].name="price";
    f[1].x=0.1f;f[1].y=0.5f;f[1].name="pricevalue";
    f[2].x=-0.5f;f[2].y=-0.2f;f[2].name="total";
    f[3].x=0.1f;f[3].y=-0.2f;f[3].name="totalvalue";
    TotalChoice row=ChooseTotalRow(f,-0.5f,0.0f,0.1f);
    if(row.label!=2||row.value!=3||FormatSaleMoney(1808136)!=L"$1,808,136")return false;
    f.erase(f.begin()+2);
    row=ChooseTotalRow(f,-0.5f,0.0f,0.1f);
    return row.label==-1&&row.value==2&&FormatSaleMoney(0)==L"$0";
}
static int PairTest(){
    const int centers[]={396,427,458,488,519,550};
    for(int i=0;i<=5;i++){
        if(BinHit(405,centers[i],800,600)!=i||BinHit(810,centers[i]*2,1600,1200)!=i||
           BinHit(965,centers[i]*2,1920,1200)!=i)return 0;
    }
    if(BinHit(405,442,800,600)!=-1||BinHit(650,304,800,600)!=-1)return 0;
    for(unsigned i=0;i<6;++i){
        if(LabelIndex(i)<6||LabelIndex(i)>=sizeof(binControls)/sizeof(*binControls))return 0;
        if(i&&BinY(i)-BinY(i-1)<=24.f)return 0;
    }
    if(!ReadBins(Split(L"WH2|id|BINS|U1RPUkFHRQ==|QQ==|Qg==|Qw==|V2F0ZXI="))||binNames[4]!=L"Water")return 0;
    if(!SpaceFrame(Split(L"WH2|id|SPACE|0|123|125000|125000|1000|SmVrYQ=="),123)||pilotName!=L"Jeka"||
       SpaceFrame(Split(L"WH2|id|SPACE|3|123|125000|125000|1000|SmVrYQ=="),123)||
       VolumeText(125250)!=L"125.25"||VolumeText(0)!=L"0")return 0;
    if(!TestTransferInput()||!TestNativeTotalRow())return 0;
    const std::wstring id=L"0123456789abcdef0123456789abcdef",p=L"WH2|"+id+L"|";
    StockKey k;k.dealer=reinterpret_cast<void*>(1);k.good=101;k.arch=1007;k.baseId=12;k.cash=2684;k.price=66;
    requested=k;request=id;busyRequest=true;actionRequest=false;DropOffer();
    auto feed=[&](const std::wstring& s){return ParseStock(Split(p+s));};
    if(!feed(L"BEGIN|shop|0|1|12|"+id+L"|1|0|0|100000|2684"))return 0;
    if(!feed(L"ROW|0|1007|40|66|R29vZHM=")||offer.valid)return 0;
    if(!feed(L"END|1")||QuotedLimit(offer,k,offer.when)!=40)return 0;
    StockKey other=k;other.bin=4;
    if(QuotedLimit(offer,other,offer.when)||QuotePrefix(other)!=L"buyquote 4 "||
       BinAction(other,2)!=L"binact "+id+L" 1007 2 4")return 0;
    other.deposit=true;if(QuotePrefix(other)!=L"quote8 4 cargo ")return 0;
    other=k;other.arch=1008;
    if(QuotedLimit(offer,other,offer.when)!=0||QuotedLimit(offer,k,offer.when+105000)!=0)return 0;
    other=k;other.cash=1;if(QuotedLimit(offer,other,offer.when)!=0)return 0;
    request=id;busyRequest=true;actionRequest=false;DropOffer();
    if(!feed(L"BEGIN|shop|0|1|12|"+id+L"|1|0|0|100000|2684"))return 0;
    if(feed(L"ROW|0|1008|40|66|R29vZHM=")||offer.valid)return 0;
    if(feed(L"END|1")||offer.valid)return 0;
    CloseRequest();DropOffer();
    // A withdrawal is independent of cash, and a stock count can exceed
    // the server's per-transaction bound.
    k.withdraw=true;k.price=0;k.cash=14;requested=k;request=id;busyRequest=true;actionRequest=false;
    if(!feed(L"BEGIN|local|0|1|12|"+id+L"|1|0|0|7|14"))return 0;
    if(!feed(L"ROW|0|1007|178|0|V2F0ZXI=")||!feed(L"END|1"))return 0;
    if(QuotedLimit(offer,k,offer.when)!=7)return 0;
    other=k;other.bin=1;if(QuotedLimit(offer,other,offer.when))return 0;
    other=k;other.withdraw=false;other.price=15;
    if(QuotedLimit(offer,other,offer.when)!=0)return 0;
    CloseRequest();DropOffer();
    k.withdraw=false;k.deposit=true;k.price=0;k.cash=0;
    requested=k;request=id;busyRequest=true;actionRequest=false;
    if(feed(L"BEGIN|local|0|1|12|"+id+L"|1|0|0|100000|0"))return 0;
    if(!feed(L"BEGIN|cargo|0|1|12|"+id+L"|1|0|0|100000|0"))return 0;
    if(!feed(L"ROW|0|1007|250000|0|V2F0ZXI=")||!feed(L"END|1"))return 0;
    if(QuotedLimit(offer,k,offer.when)!=100000)return 0;
    other=k;other.deposit=false;other.withdraw=true;
    if(QuotedLimit(offer,other,offer.when)!=0)return 0;
    CloseRequest();DropOffer();
    // Selling is not limited by purchase funds, but by stock, server limit
    // and remaining space in the signed 32-bit credit balance.
    k.deposit=false;k.sale=true;k.price=25;k.cash=0;
    requested=k;request=id;busyRequest=true;actionRequest=false;
    if(feed(L"BEGIN|shop|0|1|12|"+id+L"|1|0|0|100000|0"))return 0;
    if(!feed(L"BEGIN|sell|0|1|12|"+id+L"|1|0|0|100000|0"))return 0;
    if(!feed(L"ROW|0|1007|250000|25|V2F0ZXI=")||!feed(L"END|1"))return 0;
    if(QuotedLimit(offer,k,offer.when)!=100000)return 0;
    other=k;other.sale=false;
    if(QuotedLimit(offer,other,offer.when)!=0)return 0;
    k.cash=2147483622;offer.key=k;
    if(QuotedLimit(offer,k,offer.when)!=1)return 0;
    CloseRequest();DropOffer();
    WarehousePages cv;cv.mode=L"cargo";cv.base=12;
    auto cf=[&](const std::wstring& a){return cv.Feed(Split(p+a));};
    if(cf(L"BEGIN|sell|0|1|12|-|1|0|0|100000|0"))return 0;
    if(!cf(L"BEGIN|cargo|0|1|12|-|1|0|0|100000|0")||
       !cf(L"ROW|0|1007|250000|0|V2F0ZXI=")||!cf(L"END|1")||
       !cv.ready||cv.loaded.size()!=1||cv.loaded[0].qty!=250000)return 0;
    WarehousePages v;v.base=12;
    auto vf=[&](const std::wstring& s){return v.Feed(Split(p+s));};
    if(!vf(L"BEGIN|sell|0|1|12|-|3|1|0|100000|2684"))return 0;
    if(!vf(L"ROW|0|1007|40|66|R29vZHM=")||!vf(L"ROW|1|1008|4|7|QQ==")||!vf(L"ROW|2|1009|1|8|Qg=="))return 0;
    if(!vf(L"END|3")||v.ready||v.page!=2)return 0;
    if(!vf(L"BEGIN|sell|0|2|12|-|1|0|0|100000|2684"))return 0;
    if(vf(L"ROW|0|1007|3|4|QQ=="))return 0;
    if(!vf(L"ROW|0|1010|5|9|Qw==")||!vf(L"END|1")||!v.ready||v.refresh||v.loaded.size()!=4)return 0;
    v.Restart();
    if(!vf(L"BEGIN|sell|0|1|12|-|1|0|0|100000|2684")||vf(L"END|1")||v.loaded.size()!=4)return 0;
    return 1;
}
