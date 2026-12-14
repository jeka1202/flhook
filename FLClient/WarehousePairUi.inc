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
struct StockKey {
    void* dealer=nullptr;
    unsigned good=0,arch=0,baseId=0;
    int price=0,cash=0;
    bool withdraw=false,sell=false;
    bool Valid() const {return dealer&&good&&arch&&baseId&&(withdraw?price==0:price>0)&&cash>=0;}
    bool operator==(const StockKey& b) const {
        return dealer==b.dealer&&good==b.good&&arch==b.arch&&baseId==b.baseId&&price==b.price&&cash==b.cash&&withdraw==b.withdraw&&sell==b.sell;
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
static bool transferMode=false,transferKeyDown=false,transferPainting=false;
static bool salePainting=false;
static void* saleRoot=nullptr;
static unsigned saleArch=0,saleAmount=1,stockVisible[5]={};
static int saleMaximum=0;
static HHOOK keyHook=nullptr;
static volatile LONG keyToggle=0;
static ULONGLONG lastToggle=0;
static bool IsSale(void* self){
    return saleArch&&self&&saleRoot==self&&!transferMode&&Read<uintptr_t>(self,0)==dealerTable&&
           Read<unsigned>(self,0x978)==1&&(Read<unsigned char>(self,0x6c)&1)!=0;
}
static void PaintSale(void* self);
static void SelectSale(void* self,unsigned arch);
static void CancelSale();
static bool SaleEvent(void* self,int op,unsigned sender,unsigned value,int* result);
static void* transferRoot=nullptr;
static unsigned transferArch=0,transferScroll=0,transferAmount=1;
static unsigned transferVisible[5]={};
static int transferMaximum=0;
static void UpdateTransferMode(void* self);
static void PrepareTransfer(void* self);
static void PaintTransfer(void* self);
static void RestoreTransferAppearance(void* self);
static bool IsTransfer(void* self){
    return transferMode&&self&&self==transferRoot&&Read<uintptr_t>(self,0)==dealerTable&&
           Read<unsigned>(self,0x978)==1&&(Read<unsigned char>(self,0x6c)&1)!=0;
}

// Read-only warehouse data adapter. A complete sequence of server pages is
// committed atomically. The display never becomes an actual cargo list.
struct WarehousePages {
    std::vector<Row> loaded,building;
    unsigned base=0,page=1,count=0,seen=0;
    bool begun=false,more=false,ready=false,refresh=true;
    bool Feed(const std::vector<std::wstring>& a){
        long long cat,p,b,n,m,pend,lim,cash,idx,arch,qty,price;
        if(a.size()<3)return false;
        if(a[2]==L"BEGIN"){
            if(begun||a.size()!=13||a[3]!=L"sell"||!Num(a[4],0,cat)||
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
static WarehousePages stockView;
static bool pageRequest=false,painting=false;
static void* viewOwner=nullptr;
static unsigned stockScroll=0;
static void* paintedPane=nullptr;
static void* paintedTitle=nullptr;
static void* paintedGauge[4]={};
static unsigned char gaugeFlags[4]={};
static void ResetView(void* dealer,unsigned baseId){
    stockView=WarehousePages();stockView.base=baseId;viewOwner=dealer;stockScroll=0;
}
static void RetryView(){
    pageRequest=false;stockView.Restart();nextSend=GetTickCount64()+2500;
}
static bool ParseView(const std::vector<std::wstring>& a){
    if(a.size()<3||a[0]!=L"WH2"||a[1]!=request)return false;
    if(a[2]==L"ERROR"&&a.size()==4){
        Log("Warehouse list refused by server.");CloseRequest();RetryView();return true;
    }
    if(!stockView.Feed(a))return false;
    if(a[2]==L"END"){
        CloseRequest();pageRequest=false;nextSend=GetTickCount64()+150;
        if(stockView.ready&&!stockView.refresh){
            char s[96];sprintf_s(s,"Native warehouse snapshot committed: %u rows",(unsigned)stockView.loaded.size());Log(s);
        }
    }
    return true;
}
static void DropOfferForList();
static bool ScheduleView(){
    if(!viewOwner||!stockView.base||!stockView.refresh)return false;
    if(busyRequest||uncertain||GetTickCount64()<nextSend)return true;
    DropOfferForList();
    pageRequest=true;
    if(!Begin(L"page sell 0 "+std::to_wstring(stockView.page),false))RetryView();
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
    if(!good||!StockMode(p)||IsTransfer(p)||IsSale(p))return k;
    void* linked=Read<void*>(p,0x974);
    if(!linked||Read<uintptr_t>(linked,0)!=inventoryTable||Read<void*>(linked,0x360)!=p)return k;
    HMODULE common=GetModuleHandleW(L"common.dll");
    auto convert=common?Export<Good2ArchFn>(common,"?Good2Arch@@YAII@Z"):nullptr;
    if(!convert||reinterpret_cast<uintptr_t>(convert)!=*reinterpret_cast<uintptr_t*>(0x5c6360))return k;
    k.dealer=p;k.good=good;k.arch=convert(good);
    k.baseId=*reinterpret_cast<const unsigned*>(0x66873c);
    k.price=reinterpret_cast<NativePrice>(0x47f040)(p,good);
    k.cash=*reinterpret_cast<const int*>(0x673364);
    if(!k.Valid())return StockKey();
    return k;
}
static int QuotedLimit(const StockQuote& q,const StockKey& k,ULONGLONG now){
    if(!q.valid||!k.Valid()||!(q.key==k)||q.token.empty()||now-q.when>=105000)return 0;
    long long limit=(std::min<long long>)(q.limit,q.qty);
    if(k.withdraw)return (int)limit;
    long long cashCap=k.sell?(2147483647LL-k.cash)/k.price:k.cash/k.price;
    return (int)(std::min<long long>)(limit,cashCap);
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
    if(pageRequest)return ParseView(a);
    if(a[2]==L"OK"||a[2]==L"ERROR"){
        if(a.size()!=4)return false;
        bool wasAction=actionRequest;
        LogReply(wasAction?L"Warehouse action result: ":L"Stock quote rejected: ",Decode(a[3]));
        CloseRequest();DropOffer();if(wasAction)stockView.Restart();nextSend=GetTickCount64()+(wasAction?300:2500);
        return true;
    }
    if(actionRequest)return false;
    long long cat,p,b,n,m,pending,lim,cash,idx,arch,qty,price;
    if(a[2]==L"BEGIN"){
        if(offer.begun||a.size()!=13||a[3]!=(requested.withdraw?L"local":requested.sell?L"sell":L"shop")||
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
        if(!requested.withdraw&&!requested.sell&&(qty>offer.limit||qty>requested.cash/requested.price))return false;
        offer.qty=qty;offer.row=true;return true;
    }
    if(a[2]==L"END"){
        if(a.size()!=4||!offer.begun||!offer.row||!Num(a[3],1,n)||n!=1)return false;
        offer.valid=true;offer.when=GetTickCount64();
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
static void ScheduleStock(){
    if(!wanted.Valid()||(!wanted.withdraw&&!wanted.sell&&wanted.cash<wanted.price)||busyRequest||uncertain||GetTickCount64()<nextSend)return;
    if(QuotedLimit(offer,wanted,GetTickCount64())>0)return;
    DropOffer();requested=wanted;nextSend=GetTickCount64()+250;
    if(Begin(std::wstring(requested.withdraw?L"select local ":requested.sell?L"select sell ":L"select shop ")+std::to_wstring(requested.arch),false))LogKey(requested.withdraw?"Transfer quote requested":requested.sell?"Sale quote requested":"Stock quote requested",requested,0);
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
    if(inv&&Read<uintptr_t>(inv,0)==inventoryTable&&(IsTransfer(Read<void*>(inv,0x360))||IsSale(Read<void*>(inv,0x360)))){Log("Native purchase suppressed in Transfer mode.");return true;}
    if(!TargetPurchase(inv))return false;
    if(fault||busyRequest||uncertain||!n){Log("Stock buy blocked: no fresh authorization or action pending.");return true;}
    void* p=Read<void*>(inv,0x360);
    unsigned good=reinterpret_cast<NativeSelected>(0x483580)(p);
    StockKey k=MakeKey(p,good);
    int max=QuotedLimit(offer,k,GetTickCount64());
    if(max<=0||n>(unsigned)max){LogKey("Stock buy blocked: quote missing or amount changed",k,(int)n);return true;}
    std::wstring args=L"act "+offer.token+L" "+std::to_wstring(k.arch)+L" "+std::to_wstring(n);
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
static void BeforeStock(void* self){
    updatingDealer=nullptr;
    if(!Root(self))return;
    if((Read<unsigned char>(self,0x6c)&1)==0||Read<unsigned>(self,0x978)!=1){
        if(saleRoot==self&&saleArch)CancelSale();
        if(transferMode&&transferRoot==self){
            if(Read<unsigned>(self,0x978)==1)RestoreTransferAppearance(self);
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
        if(busyRequest&&!actionRequest){CloseRequest();pageRequest=false;}
        if(!busyRequest)DropOffer();
        CancelSale();
        ResetView(self,currentBase);
        previousDealer=self;lastReportedMax=-1;
    }
    lastDealerTick=now;
    UpdateTransferMode(self);
    wanted=StockKey();updatingDealer=self;
    if(IsTransfer(self)||IsSale(self))PrepareTransfer(self);
}
static void AfterStock(){
    updatingDealer=nullptr;
    if(IsTransfer(previousDealer))PaintTransfer(previousDealer);
    else if(IsSale(previousDealer))PaintSale(previousDealer);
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
static void RestorePaneAppearance(void* self){
    if(paintedPane!=self)return;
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
    // These are display-only indices. Never cache a warehouse row as cargo.
    WriteUi<unsigned>(self,0x3a4,0xffffffffu);
    WriteUi<unsigned>(self,0x3cc,0xffffffffu);
    WriteUi<void*>(self,0x4f4,nullptr);
    WriteUi<unsigned>(self,0x3c4,stockScroll);
    // Map only rows actually accepted by the original renderer. Selection
    // indices are temporary during paint and never resolve real cargo.
    for(auto& x:stockVisible)x=0;
    if(salePainting&&IsSale(dealer)){
        for(unsigned i=stockScroll;i<total&&i<stockScroll+5;++i)
            if(stockView.loaded[i].arch==saleArch)WriteUi<unsigned>(self,0x3a4,i);
    }
    unsigned index=stockScroll;
    auto row=reinterpret_cast<NativeRow>(0x47c740);
    for(unsigned i=stockScroll;i<total&&i<stockScroll+5;++i){
        const Row& r=stockView.loaded[i];
        int count=(int)(std::min<long long>)(r.qty,2147483647LL);
        unsigned before=index;
        row(self,&index,r.arch,4,count,r.price,0,0,0,0,1,0,0,0);
        if(index==before+1&&before-stockScroll<5)stockVisible[before-stockScroll]=r.arch;
    }
    WriteUi<unsigned>(self,0x3a4,0xffffffffu);
    WriteUi<void*>(self,0x4f4,nullptr);
    reinterpret_cast<NativeFinish>(0x47f3e0)(self,index);
    WriteUi<unsigned>(self,0x3c8,total);
    void* scroll=Read<void*>(self,0x3d0);
    ControlOp(scroll,0x37,0,total?total-1:0);
    ControlOp(scroll,0x38,stockScroll,0);
    void* title=Read<void*>(self,0x384);
    const unsigned offsets[]={0x4cc,0x4d4,0x4dc,0x338};
    if(paintedPane!=self){paintedPane=self;paintedTitle=title;
        for(unsigned i=0;i<4;++i){paintedGauge[i]=nullptr;gaugeFlags[i]=0;}}
    if(title)SetText(title,L"WAREHOUSE");
    for(unsigned i=0;i<4;++i){
        void* p=Read<void*>(self,offsets[i]);
        if(!p)continue;
        if(paintedGauge[i]!=p){paintedGauge[i]=p;gaugeFlags[i]=Read<unsigned char>(p,0x6c);}
        WriteUi<unsigned char>(p,0x6c,(unsigned char)(Read<unsigned char>(p,0x6c)&~3));
    }
}
static void FillWarehouse(void* self,void* list,unsigned a,unsigned b){
    auto native=reinterpret_cast<NativeFill>(0x47d2f0);
    if(!WarehousePane(self)||Read<unsigned>(self,0x32c)!=4){
        RestorePaneAppearance(self);native(self,list,a,b);
        if(CommodityLinked(self)&&IsTransfer(Read<void*>(self,0x360))){
            // The left inventory stays the original ship cargo list.
            for(unsigned i=0;i<5;++i){
                ControlOp(Read<void*>(self,0x410+i*4),1,1,0);
                ControlOp(Read<void*>(self,0x460+i*4),1,1,0);
            }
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
        // This version is warehouse -> ship only. Keep native scrolling and
        // close; do not let a left click enter vanilla sell/equip paths.
        if(op==0x3e&&sender==(unsigned)Read<void*>(self,0x3d0))return false;
        if((op==0x1a||op==0x26)&&sender==(unsigned)Read<void*>(self,0x4d8))return false;
        if(op==0x1a||op==0x26||op==0x15||op==0x16||op==0x2c||op==0x2d||op==0x4f){*result=1;return true;}
        return false;
    }
    if(!WarehousePane(self))return false;
    if(op==0x3e&&sender==(unsigned)Read<void*>(self,0x3d0)){
        if(!painting&&!salePainting)stockScroll=value;
        *result=1;return true;
    }
    // Existing native row buttons only; bind their IDs to warehouse records.
    // Do not call the original cargo selection, equip or drag handlers.
    if(op==0x1a||op==0x26){
        if(sender&&sender==(unsigned)Read<void*>(self,0x4d8))return false;
        if(!painting&&!salePainting&&!fault){
            const unsigned slots[]={0x438,0x3fc,0x460,0x474,0x488};
            for(unsigned i=0;i<5;++i)for(unsigned off:slots)
                if(sender&&sender==(unsigned)Read<void*>(self,off+i*4)&&stockVisible[i]){
                    SelectSale(Read<void*>(self,0x360),stockVisible[i]);*result=1;return true;
                }
        }
        *result=1;return true;
    }
    if(op==0x15||op==0x16||op==0x2c||op==0x2d||op==0x4f){*result=1;return true;}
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
    ControlOp(Read<void*>(self,0x384),0x1e,0x2143,0);
    ControlOp(Read<void*>(self,0x9a0),0x1e,0xbc8,0);
    ControlOp(Read<void*>(self,0x9a8),0x1e,0xbc9,0);
    ClearNativeSelection(self);
    WriteUi<unsigned>(self,0x3c4,0);
    WriteUi<unsigned>(self,0x3c8,0xffffffffu);
}
// Listen only to the game's own UI thread, and only while its commodity
// dealer is active. No global keyboard hook. Polling is a fallback for
// input paths that do not post WM_KEYDOWN.
static LRESULT CALLBACK WarehouseKeys(int code,WPARAM wp,LPARAM lp){
    if(code>=0&&wp==PM_REMOVE&&lp){
        auto* msg=reinterpret_cast<MSG*>(lp);
        if(msg->wParam==VK_F8&&previousDealer&&GetTickCount64()-lastDealerTick<500){
            if(msg->message==WM_KEYDOWN||msg->message==WM_SYSKEYDOWN){
                if(!(msg->lParam&(1L<<30)))InterlockedExchange(&keyToggle,1);
                msg->message=WM_NULL;
            }else if(msg->message==WM_KEYUP||msg->message==WM_SYSKEYUP)msg->message=WM_NULL;
        }
    }
    return CallNextHookEx(keyHook,code,wp,lp);
}
static void StopWarehouseKeys(){
    if(keyHook){UnhookWindowsHookEx(keyHook);keyHook=nullptr;}
}
static void UpdateTransferMode(void* self){
    static bool attempted=false;
    if(!keyHook&&!attempted){
        attempted=true;
        keyHook=SetWindowsHookExW(WH_GETMESSAGE,WarehouseKeys,nullptr,GetCurrentThreadId());
        Log(keyHook?"Warehouse F8 message hook installed.":"Warehouse F8 message hook unavailable; polling fallback.");
    }
    DWORD pid=0;GetWindowThreadProcessId(GetForegroundWindow(),&pid);
    SHORT state=GetAsyncKeyState(VK_F8);
    bool down=(state&0x8000)!=0;
    bool queued=InterlockedExchange(&keyToggle,0)!=0;
    bool edge=queued||(pid==GetCurrentProcessId()&&((down&&!transferKeyDown)||(state&1)));
    transferKeyDown=down;
    ULONGLONG now=GetTickCount64();
    if(edge&&now-lastToggle<300)edge=false;
    if(transferRoot!=self){
        transferMode=false;transferRoot=self;transferArch=0;transferScroll=0;
        transferAmount=1;transferMaximum=0;
    }
    if(!edge)return;
    lastToggle=now;Log("Warehouse F8 received.");
    if(busyRequest&&actionRequest){Log("Mode switch blocked: transaction pending.");return;}
    CancelSale();
    if(busyRequest){CloseRequest();if(pageRequest)RetryView();pageRequest=false;}
    DropOffer();transferMode=!transferMode;transferArch=0;transferScroll=0;
    transferAmount=1;transferMaximum=0;
    for(auto& x:transferVisible)x=0;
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
static const Row* TransferRow(unsigned arch){
    if(!stockView.ready||stockView.refresh||!arch||stockView.base!=*reinterpret_cast<const unsigned*>(0x66873c))return nullptr;
    for(const auto& r:stockView.loaded)if(r.arch==arch)return &r;
    return nullptr;
}
static StockKey TransferKey(void* self){
    StockKey k;
    if(!IsTransfer(self)||stockView.base!=*reinterpret_cast<const unsigned*>(0x66873c))return k;
    const Row* r=TransferRow(transferArch);
    if(!r)return k;
    k.dealer=self;k.good=k.arch=r->arch;k.baseId=stockView.base;k.price=0;
    k.cash=*reinterpret_cast<const int*>(0x673364);k.withdraw=true;
    return k;
}
// Native cargo capacity helper 0x4c63e0: first output total hold, second used volume.
// Equipment lookup is the exact imported function used by the stock slider,
// and +0x5c is the item's volume (verified in 0x480589).
using EquipLookup=void*(__cdecl*)(unsigned);
using GetCapacity=void(__thiscall*)(void*,float*,float*);
static int FitInHold(void* self,unsigned arch,int cap){
    if(cap<=0)return 0;
    void* inv=Read<void*>(self,0x974);
    if(!inv||Read<uintptr_t>(inv,0)!=inventoryTable||Read<void*>(inv,0x360)!=self)return 0;
    auto lookup=reinterpret_cast<EquipLookup>(*reinterpret_cast<uintptr_t*>(0x5c603c));
    void* equip=lookup(arch);if(!equip)return 0;
    float volume=Read<float>(equip,0x5c),used=0,total=0;
    reinterpret_cast<GetCapacity>(0x4c63e0)(reinterpret_cast<unsigned char*>(inv)+0x330,&total,&used);
    if(!std::isfinite(volume)||!std::isfinite(used)||!std::isfinite(total)||volume<0||used<0||total<0)return 0;
    if(volume==0)return cap;
    double free=(std::max)(0.0,(double)total-(double)used);
    double fit=std::floor((free+0.0000001)/volume);
    return (int)(std::min)((double)cap,fit);
}
static int TransferLimit(void* self,const StockKey& k){
    if(fault||uncertain||busyRequest||stockView.refresh||!k.Valid()||!k.withdraw)return 0;
    int quoted=QuotedLimit(offer,k,GetTickCount64());
    return FitInHold(self,k.arch,quoted);
}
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
        if(stockView.loaded[i].arch==transferArch)selectedIndex=i;
    }
    if(selectedIndex==0xffffffffu)transferArch=0;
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
    SetText(Read<void*>(self,0x384),L"WAREHOUSE");
    // Never leave a synthetic selection available to native market handlers.
    ClearNativeSelection(self);
    StockKey k=TransferKey(self);wanted=k;
    int max=TransferLimit(self,k);
    transferMaximum=max;
    if(max>0)transferAmount=(std::max)(1u,(std::min)(transferAmount,(unsigned)max));
    else transferAmount=1;
    const bool chosen=k.Valid();
    const unsigned priceControls[]={0x378,0x37c,0x380,0x9c0,0x9c4,0x9c8,0x9d8};
    for(unsigned off:priceControls)UiVisible(self,off,false);
    UiVisible(self,0x9a8,false);UiVisible(self,0x9ac,false);
    ControlOp(Read<void*>(self,0x9a0),0x1e,0x48a,0);
    UiVisible(self,0x9a0,chosen);UiVisible(self,0x9a4,chosen);
    UiVisible(self,0x9b0,chosen);
    if(chosen){
        ControlOp(Read<void*>(self,0x9b0),0x03,0x32e,0);
        UiVisible(self,0x364,true);UiVisible(self,0x368,true);
        UiVisible(self,0x36c,true);UiVisible(self,0x370,true);
        // Original renderer sets selected model, name, and description.
        reinterpret_cast<void(__thiscall*)(void*,unsigned,unsigned)>(0x47ba90)(self,k.arch,0);
        const Row* r=TransferRow(k.arch);
        if(r){wchar_t q[32]={};swprintf_s(q,L"%lld",r->qty);UiText(self,0x9d0,q);}
        UiVisible(self,0x9d0,true);
    }
    // Only enable action/slider after a matching live server quote.
    UiVisible(self,0x9b0,max>0);
    UiVisible(self,0x9a0,max>0);UiVisible(self,0x9a4,max>0);
    UiVisible(self,0x9b4,max==1);UiVisible(self,0x9b8,max>0);
    UiVisible(self,0x9bc,max>0);UiVisible(self,0x9cc,max>0);
    if(max>0){
        void* slider=Read<void*>(self,0x9b8);
        ControlOp(slider,0x37,1,max);ControlOp(slider,0x38,transferAmount,0);
        WriteUi<unsigned>(self,0x988,transferAmount);
        wchar_t q[32]={};swprintf_s(q,L"%u",transferAmount);UiText(self,0x9cc,q);
        ControlOp(Read<void*>(self,0x9cc),0x43,max>1?1:0,max>1?8:0);
        UiVisible(self,0x9d4,false);
    }else if(chosen){
        UiText(self,0x9d4,busyRequest||stockView.refresh?L"Loading warehouse...":uncertain?L"Check warehouse before retrying.":QuotedLimit(offer,k,GetTickCount64())>0?L"Not enough cargo space.":L"Waiting for warehouse authorization.");
        UiVisible(self,0x9d4,true);
    }
    transferPainting=false;
}
void __fastcall TransferDealerFill(void* self,void*){
    // In Transfer mode the original market never supplies the right list.
    // PaintTransfer binds the already-created rows after the stock update.
    if(!IsTransfer(self))reinterpret_cast<Method>(0x482a90)(self);
}
static void CommitTransfer(void* self){
    StockKey k=TransferKey(self);int max=TransferLimit(self,k);
    if(!max||!transferAmount||transferAmount>(unsigned)max){Log("Transfer rejected: stale quote or insufficient hold.");return;}
    std::wstring args=L"act "+offer.token+L" "+std::to_wstring(k.arch)+L" "+std::to_wstring(transferAmount);
    DropOffer();transferMaximum=0;nextSend=GetTickCount64()+300;
    if(!Begin(args,true)){uncertain=true;Log("Transfer send failed; verify warehouse and cargo before retrying.");}
    else LogKey("Native TRANSFER warehouse -> cargo",k,(int)transferAmount);
}
static bool TransferEvent(void* self,int op,unsigned sender,unsigned value,int* result){
    if(!IsTransfer(self))return false;
    *result=1;
    if(transferPainting||fault)return true;
    if(op==0x3e){
        if(sender==(unsigned)Read<void*>(self,0x3d0))transferScroll=value;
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
            // Restore stock labels and disarm transfer before the original close.
            transferMode=false;transferArch=0;transferMaximum=0;
            if(busyRequest&&!actionRequest){CloseRequest();if(pageRequest)RetryView();pageRequest=false;}
            DropOffer();RestoreTransferAppearance(self);
            return false;
        }
        if(sender&&sender==(unsigned)Read<void*>(self,0x9b0)){
            CommitTransfer(self);return true;
        }
        for(unsigned i=0;i<5;++i){
            if(sender&&(sender==(unsigned)Read<void*>(self,0x438+i*4)||
               sender==(unsigned)Read<void*>(self,0x3fc+i*4)||
               sender==(unsigned)Read<void*>(self,0x460+i*4))){
                unsigned arch=transferVisible[i];
                if(arch&&arch!=transferArch){
                    transferArch=arch;transferAmount=1;transferMaximum=0;DropOffer();
                    nextSend=GetTickCount64()+150;
                }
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
    __try{if(TransferEvent(self,op,sender,value,&result)||SaleEvent(self,op,sender,value,&result))return result;}
    __except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Transfer event fault; original transaction suppressed.");return 1;}
    return reinterpret_cast<Perform>(0x4822a0)(self,op,sender,value);
}
// Sell mode uses the stock left pane for the selected row and the very
// same center controls as the stock BUY and Transfer modes. The selected
// arch is never copied into an actual cargo record.
static void CancelSale(){
    if(saleArch&&busyRequest&&!actionRequest&&!pageRequest)CloseRequest();
    if(saleArch)DropOffer();
    saleArch=0;saleRoot=nullptr;saleAmount=1;saleMaximum=0;
}
static void SelectSale(void* self,unsigned arch){
    if(!Root(self)||IsTransfer(self)||!arch||fault||uncertain||(busyRequest&&actionRequest))return;
    if(!TransferRow(arch))return;
    if(saleRoot==self&&saleArch==arch)return;
    if(busyRequest&&!pageRequest)CloseRequest();
    DropOffer();
    saleRoot=self;saleArch=arch;saleAmount=1;saleMaximum=0;
    ClearNativeSelection(self);
    nextSend=GetTickCount64()+150;
    char s[96]={};sprintf_s(s,"Native warehouse sale selected arch=%u",arch);Log(s);
}
static StockKey SaleKey(void* self){
    StockKey k;if(!IsSale(self))return k;
    const Row* r=TransferRow(saleArch);
    if(!r||r->price<=0)return k;
    k.dealer=self;k.good=k.arch=r->arch;k.baseId=stockView.base;k.price=r->price;
    k.cash=*reinterpret_cast<const int*>(0x673364);k.sell=true;
    return k;
}
static int SaleLimit(const StockKey& k){
    if(!k.Valid()||!k.sell||busyRequest||uncertain||fault||stockView.refresh)return 0;
    return QuotedLimit(offer,k,GetTickCount64());
}
static void PaintSale(void* self){
    if(!IsSale(self))return;
    void* inv=Read<void*>(self,0x974);
    if(!inv||!WarehousePane(inv))return;
    salePainting=true;painting=true;
    PaintWarehouse(inv);painting=false;
    bool visible=false;for(auto x:stockVisible)if(x==saleArch)visible=true;
    if(stockView.ready&&!stockView.refresh&&!visible){CancelSale();salePainting=false;return;}
    StockKey k=SaleKey(self);wanted=k;
    const Row* r=TransferRow(saleArch);
    bool chosen=r!=nullptr;
    // Native selected-row renderer filled the center model, price and name
    // through the shared +364..+37C pointers. Keep the original infocard.
    if(chosen)reinterpret_cast<void(__thiscall*)(void*,unsigned,unsigned)>(0x47ba90)(self,r->arch,0);
    UiVisible(self,0x9a0,false);UiVisible(self,0x9a4,false);
    ControlOp(Read<void*>(self,0x9a8),0x1e,0xbc9,0);
    ControlOp(Read<void*>(self,0x9b0),0x03,0x32f,0);
    const int max=SaleLimit(k);
    saleMaximum=max;
    if(max>0)saleAmount=(std::max)(1u,(std::min)(saleAmount,(unsigned)max));
    else saleAmount=1;
    bool allowed=max>0;
    const unsigned selectedControls[]={0x364,0x368,0x36c,0x370,0x378,0x37c,0x9d0};
    for(unsigned off:selectedControls)UiVisible(self,off,chosen);
    const unsigned actionControls[]={0x9a8,0x9ac,0x9b0,0x9b8,0x9bc,0x9c0,0x9c4,0x380,0x9c8,0x9cc,0x9d8};
    for(unsigned off:actionControls)UiVisible(self,off,allowed);
    UiVisible(self,0x9b4,max==1);
    if(r){
        wchar_t s[64]={};
        swprintf_s(s,L"%lld",r->qty);UiText(self,0x9d0,s);
        swprintf_s(s,L"$%d",r->price);UiText(self,0x378,s);UiText(self,0x380,s);
    }
    if(allowed){
        ControlOp(Read<void*>(self,0x9d8),0x1e,0x481,0);
        void* slider=Read<void*>(self,0x9b8);
        ControlOp(slider,0x37,1,max);ControlOp(slider,0x38,saleAmount,0);
        WriteUi<unsigned>(self,0x988,saleAmount);
        wchar_t s[64]={};
        swprintf_s(s,L"%u",saleAmount);UiText(self,0x9cc,s);
        swprintf_s(s,L"$%lld",(long long)k.price*saleAmount);UiText(self,0x9c8,s);
        ControlOp(Read<void*>(self,0x9cc),0x43,max>1?1:0,max>1?8:0);
        UiVisible(self,0x9d4,false);
    }else{
        UiText(self,0x9d4,uncertain?L"Check warehouse before retrying.":busyRequest||stockView.refresh?L"Loading warehouse...":L"Waiting for sale authorization.");
        UiVisible(self,0x9d4,true);
    }
    ClearNativeSelection(self);ClearNativeSelection(inv);
    salePainting=false;
}
static void CommitSale(void* self){
    StockKey k=SaleKey(self);
    int max=SaleLimit(k);
    if(!max||!saleAmount||saleAmount>(unsigned)max){Log("Native SELL blocked: stale quote or invalid amount.");return;}
    std::wstring args=L"act "+offer.token+L" "+std::to_wstring(k.arch)+L" "+std::to_wstring(saleAmount);
    DropOffer();saleMaximum=0;nextSend=GetTickCount64()+300;
    if(!Begin(args,true)){uncertain=true;Log("Sale send failed; verify warehouse and credits before retrying.");}
    else LogKey("Native SELL warehouse -> dealer",k,(int)saleAmount);
}
static bool SaleEvent(void* self,int op,unsigned sender,unsigned value,int* result){
    if(!IsSale(self))return false;
    *result=1;
    if(salePainting||fault)return true;
    if(op==0x3e){
        if(sender==(unsigned)Read<void*>(self,0x9b8)&&saleMaximum>0)
            saleAmount=(std::max)(1u,(std::min)(value,(unsigned)saleMaximum));
        else if(sender==(unsigned)Read<void*>(self,0x3d0))return false;
        return true;
    }
    if(op==0x45){
        if(!sender||saleMaximum<=0)return true;
        const wchar_t* p=reinterpret_cast<const wchar_t*>(sender);unsigned n=0,i=0;
        for(;i<8&&p[i]>=L'0'&&p[i]<=L'9';++i)n=n*10+(p[i]-L'0');
        if(i&&p[i]==0)saleAmount=(std::max)(1u,(std::min)(n,(unsigned)saleMaximum));
        return true;
    }
    if(op==0x1a||op==0x26){
        if(sender&&sender==(unsigned)Read<void*>(self,0x4d8)){CancelSale();return false;}
        if(sender&&sender==(unsigned)Read<void*>(self,0x9b0)){CommitSale(self);return true;}
        const unsigned offsets[]={0x438,0x3fc,0x460};
        for(unsigned i=0;i<5;++i)for(unsigned off:offsets)
            if(sender&&sender==(unsigned)Read<void*>(self,off+i*4)){
                // Clicking a genuine dealer row returns to the original BUY
                // path, but never while a sale is awaiting its result.
                if(busyRequest&&actionRequest)return true;
                CancelSale();return false;
            }
        return true;
    }
    if(op==0x15||op==0x16||op==0x2c||op==0x2d)return true;
    return false;
}
static int PairTest(){
    const std::wstring id=L"0123456789abcdef0123456789abcdef",p=L"WH2|"+id+L"|";
    StockKey k;k.dealer=reinterpret_cast<void*>(1);k.good=101;k.arch=1007;k.baseId=12;k.cash=2684;k.price=66;
    requested=k;request=id;busyRequest=true;actionRequest=false;DropOffer();
    auto feed=[&](const std::wstring& s){return ParseStock(Split(p+s));};
    if(!feed(L"BEGIN|shop|0|1|12|"+id+L"|1|0|0|100000|2684"))return 0;
    if(!feed(L"ROW|0|1007|40|66|R29vZHM=")||offer.valid)return 0;
    if(!feed(L"END|1")||QuotedLimit(offer,k,offer.when)!=40)return 0;
    StockKey other=k;other.arch=1008;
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
    if(!feed(L"BEGIN|local|0|1|12|"+id+L"|1|0|0|100000|14"))return 0;
    if(!feed(L"ROW|0|1007|178|0|V2F0ZXI=")||!feed(L"END|1"))return 0;
    if(QuotedLimit(offer,k,offer.when)!=178)return 0;
    other=k;other.withdraw=false;other.price=15;
    if(QuotedLimit(offer,other,offer.when)!=0)return 0;
    CloseRequest();DropOffer();
    k.withdraw=false;k.sell=true;k.cash=728422501;k.price=2000;requested=k;request=id;busyRequest=true;actionRequest=false;
    if(!feed(L"BEGIN|sell|0|1|12|"+id+L"|1|0|0|100000|728422501"))return 0;
    if(!feed(L"ROW|0|1007|25542|2000|Q3Jldw==")||!feed(L"END|1"))return 0;
    if(QuotedLimit(offer,k,offer.when)!=25542)return 0;
    other=k;other.sell=false;if(QuotedLimit(offer,other,offer.when)!=0)return 0;
    other=k;other.cash=2147483000;offer.key=other;
    if(QuotedLimit(offer,other,offer.when)!=0)return 0;
    CloseRequest();DropOffer();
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
