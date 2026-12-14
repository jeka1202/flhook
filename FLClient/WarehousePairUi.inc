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

/* WH2 paired view. All displayed goods are server snapshots; no game cargo
   objects, prices, or native market entries are fabricated. */
struct Pane {
    std::wstring mode,ticket;
    std::vector<Row> rows;
    int page=1, count=0, limit=0;
    bool more=false, pending=false, begun=false, ended=false;
};
struct Pair {
    Pane sides[2];
    unsigned baseId=0;
    int cash=0;
    std::wstring baseName,hold;
    bool begun=false, valid=false;
};
static Pair shown, incomingPair;
// A native merchant click is resolved through the existing server select API.
// Never use a guessed price or the original cargo-limited quantity.
struct NativeQuote {
    std::wstring mode,ticket;
    Row row;
    unsigned arch=0;
    int limit=0;
    bool begun=false,gotRow=false,valid=false;
};
static NativeQuote quote;
static bool quoteRequest=false, nativeClickPending=false;
static int quoteSide=-1;
static unsigned clickedIndex=0xffffffffu;
static unsigned previousNativeArch=0;
static void ClearQuote(){quote=NativeQuote();quoteRequest=false;quoteSide=-1;}
static int context=0, pages2[2]={1,1}, chosenSide=-1, chosenRow=-1;
static bool uiReady=false, needRefresh=false, transactionUnknown=false;
static ULONGLONG nextRequest=0, shownAt=0;
static void* ownerRoot=nullptr;
static std::wstring ContextName(){return context==1?L"trade":L"inventory";}
static bool IsVisible(void* p){return p&&(Read<unsigned char>(p,0x6c)&3)==3;}
static bool PaneMatches(const std::vector<std::wstring>& a,int side){
    return a[3]==(context==1?(side==0?L"sell":L"shop"):(side==0?L"cargo":L"local"));
}
static void ClearSelection(){chosenSide=chosenRow=-1;amount=1;ClearQuote();}
static void Invalidate(){shown.valid=false;shown.sides[0].ticket.clear();shown.sides[1].ticket.clear();ClearSelection();}
static void RefreshPair(){
    if(busyRequest||GetTickCount64()<nextRequest)return;
    incomingPair=Pair();Invalidate();
    needRefresh=false;
    nextRequest=GetTickCount64()+150;
    Begin(L"pair "+ContextName()+L" "+std::to_wstring(category)+L" "+std::to_wstring(pages2[0])+L" "+std::to_wstring(pages2[1]),false);
}
static bool RequestQuote(int side,unsigned arch){
    if(context!=1||!arch||busyRequest||GetTickCount64()<nextRequest)return false;
    ClearQuote();
    quoteSide=side;quote.arch=arch;quote.mode=side?L"shop":L"sell";
    quoteRequest=true;amount=1;
    // A select request revokes the previous pair tickets on the server.
    shown.sides[0].ticket.clear();shown.sides[1].ticket.clear();
    nextRequest=GetTickCount64()+150;
    if(!Begin(L"select "+quote.mode+L" "+std::to_wstring(arch),false)){
        ClearQuote();return false;
    }
    return true;
}
static bool AcceptQuote(const std::vector<std::wstring>& a){
    long long cat,p,b,n,m,pending,lim,cash,idx,arch,qty,price;
    if(a[2]==L"BEGIN"){
        if(quote.begun||a.size()!=13||a[3]!=quote.mode||
           !Num(a[4],4,cat)||!Num(a[5],1,p)||p!=1||
           !Num(a[6],0xffffffffLL,b)||b!=shown.baseId||
           !Hex(a[7])||!Num(a[8],1,n)||n!=1||
           !Num(a[9],1,m)||m||!Num(a[10],1,pending)||pending||
           !Num(a[11],100000,lim)||!lim||
           !Num(a[12],2147483647LL,cash))return false;
        quote.ticket=a[7];quote.limit=(int)lim;quote.begun=true;return true;
    }
    if(a[2]==L"ROW"){
        if(a.size()!=8||!quote.begun||quote.gotRow||
           !Num(a[3],0,idx)||!Num(a[4],0xffffffffLL,arch)||arch!=quote.arch||
           !Num(a[5],(std::numeric_limits<long long>::max)(),qty)||qty<=0||
           !Num(a[6],2147483647LL,price)||price<=0)return false;
        quote.row.arch=(unsigned)arch;quote.row.qty=qty;quote.row.price=(int)price;
        quote.row.name=Short(Decode(a[7]),45);quote.gotRow=true;return true;
    }
    if(a[2]==L"END"){
        if(a.size()!=4||!quote.gotRow||!Num(a[3],1,n)||n!=1)return false;
        quote.valid=true;quoteRequest=false;chosenSide=quoteSide;chosenRow=0;amount=1;
        shownAt=GetTickCount64();notice=L"Check selected item and quantity";
        CloseRequest();Log("WH2 native merchant/warehouse selection accepted.");return true;
    }
    return false;
}
static bool AcceptFrame(const std::wstring& s){
    auto a=Split(s);
    if(a.size()<3||a[0]!=L"WH2"||a[1]!=request)return true;
    if(a[2]==L"OK"||a[2]==L"ERROR"){
        if(a.size()!=4)return false;
        const bool wasAction=actionRequest,wasQuote=quoteRequest;
        notice=Short(Decode(a[3]),110);
        CloseRequest();
        if(wasQuote){ClearSelection();return true;}
        Invalidate();
        if(wasAction){needRefresh=true;nextRequest=GetTickCount64()+200;}
        else {uiReady=false;needRefresh=false;}
        return true;
    }
    if(actionRequest)return false;
    if(quoteRequest)return AcceptQuote(a);
    long long c,l,r,b,cash,n,m,p,lim,idx,arch,qty,price;
    Pair& q=incomingPair;
    if(a[2]==L"PAIR"){
        if(q.begun||a.size()!=11||a[3]!=ContextName()||
          !Num(a[4],4,c)||c!=category||!Num(a[5],100000,l)||l!=pages2[0]||
          !Num(a[6],100000,r)||r!=pages2[1]||!Num(a[7],0xffffffffLL,b)||!b||
          !Num(a[10],2147483647LL,cash))return false;
        long long holdValue=0;
        if(a[9]!=L"-"&&!Num(a[9],1000000000000LL,holdValue))return false;
        q.begun=true;q.baseId=(unsigned)b;q.baseName=Short(Decode(a[8]),55);
        q.hold=a[9]==L"-"?L"?":std::to_wstring(holdValue/1000)+L"."+std::to_wstring((holdValue%1000)/100);
        q.cash=(int)cash;return true;
    }
    if(!q.begun)return false;
    int side=q.sides[0].ended?1:0;
    Pane& t=q.sides[side];
    if(a[2]==L"BEGIN"){
        if(a.size()!=13||t.begun||!PaneMatches(a,side)||
           !Num(a[4],4,c)||c!=category||!Num(a[5],100000,p)||p!=pages2[side]||
           !Num(a[6],0xffffffffLL,b)||b!=q.baseId||(a[7]!=L"-"&&!Hex(a[7]))||
           !Num(a[8],5,n)||!Num(a[9],1,m)||!Num(a[10],1,l)||
           !Num(a[11],100000,lim)||!lim||!Num(a[12],2147483647LL,cash)||cash!=q.cash)return false;
        t.mode=a[3];t.ticket=a[7]==L"-"?L"":a[7];t.page=(int)p;t.count=(int)n;
        t.more=m!=0;t.pending=l!=0;t.limit=(int)lim;t.begun=true;return true;
    }
    if(a[2]==L"ROW"){
        if(a.size()!=8||!t.begun||t.ended||t.rows.size()>=(size_t)t.count||
           !Num(a[3],4,idx)||idx!=(long long)t.rows.size()||
           !Num(a[4],0xffffffffLL,arch)||!arch||
           !Num(a[5],(std::numeric_limits<long long>::max)(),qty)||
           !Num(a[6],2147483647LL,price))return false;
        for(auto& item:t.rows)if(item.arch==(unsigned)arch)return false;
        Row item;item.arch=(unsigned)arch;item.qty=qty;item.price=(int)price;item.name=Short(Decode(a[7]),45);
        t.rows.push_back(item);return true;
    }
    if(a[2]==L"END"){
        if(a.size()!=4||!t.begun||t.ended||!Num(a[3],5,n)||n!=t.count||n!=(long long)t.rows.size())return false;
        t.ended=true;return true;
    }
    if(a[2]==L"PAIR_END"){
        if(a.size()!=3||!q.sides[0].ended||!q.sides[1].ended)return false;
        shown=q;shown.valid=true;shownAt=GetTickCount64();uiReady=true;transactionUnknown=false;
        ClearSelection();notice=L"Select an item and quantity";CloseRequest();Log("WH2 paired snapshot accepted.");return true;
    }
    return false;
}
static void ProcessPair(){
    std::vector<std::wstring> local;
    {Lock guard;local.swap(inbox);}
    for(auto& s:local){
        if(!busyRequest)break;
        if(!AcceptFrame(s)){CloseRequest();Invalidate();notice=L"Invalid server response - refresh";break;}
    }
    if(busyRequest&&GetTickCount64()-requestTime>8000){
        const bool wasAction=actionRequest;CloseRequest();Invalidate();
        transactionUnknown=wasAction;
        notice=wasAction?L"No confirmation. Refresh before another operation.":L"Warehouse unavailable";
        if(!uiReady)needRefresh=false;
    }
    if(shown.valid&&GetTickCount64()-shownAt>110000){Invalidate();notice=L"Selection expired - refresh";}
    if(needRefresh&&!busyRequest)RefreshPair();
}
static long long Limit(){
    if(!shown.valid||chosenSide<0||chosenSide>1||chosenRow<0)return 0;
    if(context==1)return quote.valid&&!quote.ticket.empty()?(std::min<long long>)(quote.limit,quote.row.qty):0;
    Pane& t=shown.sides[chosenSide];
    if(t.pending||t.ticket.empty()||chosenRow>=(int)t.rows.size())return 0;
    Row& r=t.rows[chosenRow];
    if(context==1&&r.price<=0)return 0;
    return (std::min<long long>)(t.limit,r.qty);
}
static void CommitAction(){
    if(busyRequest||transactionUnknown||Limit()<amount||amount<1)return;
    Pane& t=shown.sides[chosenSide];
    std::wstring args;
    if(context==1)args=L"act "+quote.ticket+L" "+std::to_wstring(quote.row.arch)+L" "+std::to_wstring(amount);
    else args=L"act "+t.ticket+L" "+std::to_wstring(t.rows[chosenRow].arch)+L" "+std::to_wstring(amount);
    Invalidate();nextRequest=GetTickCount64()+200;
    if(!Begin(args,true)){transactionUnknown=true;notice=L"Connection unavailable. Refresh.";}
}

// Stock mode: preserve ALL original windows, labels, controls, item models,
// icons, quantities, scrollbars, input handlers, and layout. No factories,
// visibility writes, synthetic rows, custom labels, or custom buy controls.
// Server's existing verified automatic purchase-to-warehouse path remains.
// Slider range and direct purchase interception require the actual PE32 ABI;
// do NOT write a guessed member or send an alternate purchase from this probe.
static const char* NativeName(void* p){return reinterpret_cast<const char*>(p)+0x18;}
static bool NativeVisible(void* p){return p&&(Read<unsigned char>(p,0x6c)&3)==3;}
static bool NativeDealer(void* p){
    return p&&Read<uintptr_t>(p,0)==dealerTable&&Named(p,"NN_Dealer");
}
static void* lastDealer=nullptr;
static ULONGLONG lastSeen=0;
static unsigned lastSel=0xffffffffu,lastArch=0;
static void RecordControl(void* p,unsigned depth,unsigned& budget){
    if(!p||!budget||depth>7)return;
    --budget;
    char name[65]={};const char* src=NativeName(p);
    for(unsigned i=0;i<64&&src[i];i++){unsigned char ch=src[i];name[i]=(ch>=32&&ch<127)?(char)ch:'?';}
    Vec pos=Read<Vec>(p,0xa8);
    char line[256]={};
    sprintf_s(line,"stock-control depth=%u name=%s vt=%08x flags=%02x pos=(%.4f,%.4f,%.4f)",
       depth,name,(unsigned)Read<uintptr_t>(p,0),Read<unsigned char>(p,0x6c),pos.x,pos.y,pos.z);
    Log(line);
    void* child=Read<void*>(p,0x0c);
    for(unsigned i=0;child&&budget&&i<256;i++){
        if(Read<void*>(child,4)!=p)break;
        RecordControl(child,depth+1,budget);
        void* next=Read<void*>(child,8);if(next==child)break;child=next;
    }
}
static void ObserveStockDealer(void* self){
    if(!NativeDealer(self)||!NativeVisible(self)){
        if(lastDealer==self){lastDealer=nullptr;lastSel=0xffffffffu;lastArch=0;}
        return;
    }
    ULONGLONG now=GetTickCount64();
    bool fresh=lastDealer!=self||now-lastSeen>1500;
    lastDealer=self;lastSeen=now;
    unsigned sel=Read<unsigned>(self,0x3a4),candidate=0;
    void* item=Read<void*>(self,0x4f4);
    if(sel!=0xffffffffu&&item)candidate=Read<unsigned>(item,4);
    if(fresh||sel!=lastSel||candidate!=lastArch){
        char line[160]={};
        sprintf_s(line,"stock-selection index=%u candidate=%u (not a validated good ID)",sel,candidate);
        Log(line);lastSel=sel;lastArch=candidate;
        unsigned budget=360;RecordControl(self,0,budget);
        void* inv=Read<void*>(self,0x974);
        if(inv&&Read<uintptr_t>(inv,0)==inventoryTable&&Read<void*>(inv,0x360)==self){
            Log("stock linked inventory");budget=180;RecordControl(inv,0,budget);
        }
    }
}
void __fastcall DealerUpdate(void* self,void*){
    reinterpret_cast<Method>(dealerUpdate)(self);
    if(fault)return;
    __try{ObserveStockDealer(self);}
    __except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Stock trace disabled after exception; UI untouched.");}
}
void __fastcall InventoryUpdate(void* self,void*){
    reinterpret_cast<Method>(inventoryUpdate)(self);
}
static void ObserveStockClick(void* self){
    if(!self||Read<uintptr_t>(self,0)!=buttonTable)return;
    void* p=Read<void*>(self,4);
    for(unsigned depth=0;p&&depth<8;depth++){
        if(NativeDealer(p)){
            char line[160]={};
            sprintf_s(line,"stock-click name=%.64s selection=%u",NativeName(self),Read<unsigned>(p,0x3a4));
            Log(line);return;
        }
        void* next=Read<void*>(p,4);if(next==p)break;p=next;
    }
}
void __fastcall ButtonExecute(void* self,void*){
    if(!fault){
        __try{ObserveStockClick(self);}
        __except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Stock click trace disabled after exception.");}
    }
    // Always call the exact original method; never swallow or redirect a click.
    reinterpret_cast<Method>(buttonExecute)(self);
}
static int PairTest(){
    const std::wstring id=L"0123456789abcdef0123456789abcdef",p=L"WH2|"+id+L"|";
    context=1;category=2;pages2[0]=pages2[1]=1;request=id;busyRequest=true;actionRequest=false;
    incomingPair=Pair();shown=Pair();uiReady=false;
    std::vector<std::wstring> f={
        p+L"PAIR|trade|2|1|1|12|QmFzZQ==|12000|123456",
        p+L"BEGIN|sell|2|1|12|"+id+L"|1|0|0|100000|123456",
        p+L"ROW|0|1007|25|5|U2hpZWxk",p+L"END|1",
        p+L"BEGIN|shop|2|1|12|"+id+L"|1|0|0|100000|123456",
        p+L"ROW|0|1008|40|20|R3Vu",p+L"END|1",p+L"PAIR_END"};
    for(size_t i=0;i<f.size()-1;i++){if(!AcceptFrame(f[i])||shown.valid)return 0;}
    if(!AcceptFrame(f.back())||!shown.valid||shown.sides[0].rows.size()!=1||shown.sides[1].rows.size()!=1)return 0;
    quoteRequest=true;quoteSide=1;quote.arch=1008;quote.mode=L"shop";request=id;busyRequest=true;actionRequest=false;
    if(!AcceptFrame(p+L"BEGIN|shop|2|1|12|"+id+L"|1|0|0|100000|123456"))return 0;
    if(!AcceptFrame(p+L"ROW|0|1008|40|20|R3Vu")||quote.valid)return 0;
    if(!AcceptFrame(p+L"END|1")||Limit()!=40)return 0;
    Invalidate();request=id;busyRequest=true;actionRequest=false;incomingPair=Pair();
    if(!AcceptFrame(f[0])||AcceptFrame(p+L"PAIR_END")||shown.valid)return 0;
    CloseRequest();uiReady=false;return 1;
}
