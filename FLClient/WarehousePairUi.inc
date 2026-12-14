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

// Native controls use the same Button/Text factories exercised by the probe.
// The original inventory and dealer engine data are never overwritten.
// Only controls under the current window are touched. Old state is restored
// before the native update. New controls belong to the original UI tree.
static const char* arrow="Interface\\NeuroNet\\Inventory\\INV_sellarrow.3db";
static const char* rightArrow="Interface\\NeuroNet\\Inventory\\INV_buyarrow.3db";
static const char* icons[]={"Interface\\NeuroNet\\Inventory\\commodities.3db","Interface\\NeuroNet\\Inventory\\equipmenticon.3db","Interface\\NeuroNet\\Inventory\\INV_MOUNT_shield.3db","Interface\\NeuroNet\\Inventory\\weaponsicon.3db","Interface\\NeuroNet\\Inventory\\ammo.3db"};
struct SavedFlag {void* parent;void* child;std::string name;unsigned char flags;};
static std::vector<SavedFlag> saved;
static unsigned char& Flags(void* p){return *reinterpret_cast<unsigned char*>(reinterpret_cast<unsigned char*>(p)+0x6c);}
static bool Prefix(const char* n,const char* prefix){return strncmp(n,prefix,strlen(prefix))==0;}
static bool Ours(const char* n){return Prefix(n,"FLCW2_");}
static const char* Name(void* p){return reinterpret_cast<const char*>(p)+0x18;}
static bool RootType(void* p,uintptr_t type,const char* name){return p&&Read<uintptr_t>(p,0)==type&&Named(p,name);}
static void RestoreTree(void* parent){
    if(!parent)return;
    for(auto i=saved.begin();i!=saved.end();){
        if(i->parent!=parent){++i;continue;}
        void* p=Child(parent,i->name.c_str());
        if(p==i->child)Flags(p)=(Flags(p)&~3)|(i->flags&3);
        i=saved.erase(i);
    }
}
static void HideVanilla(void* parent){
    if(!parent)return;
    void* child=Read<void*>(parent,0x0c);
    for(unsigned i=0;child&&i<256;i++){
        if(Read<void*>(child,4)!=parent)break;
        const char* n=Name(child);
        // Window closing/navigation remain native. All item/quantity widgets
        // and the old controls for trading are suppressed in warehouse mode.
        bool close=Prefix(n,"Inventory_Close")||Prefix(n,"Dealer_Close")||Prefix(n,"Close");
        if(!Ours(n)&&!close&&(Flags(child)&3)){
            SavedFlag f;f.parent=parent;f.child=child;f.name=std::string(n,strnlen_s(n,64));f.flags=Flags(child);
            saved.push_back(f);Flags(child)&=~3;
        }
        void* next=Read<void*>(child,8);if(next==child)break;child=next;
    }
}
static void SetOwnVisible(void* parent,bool visible){
    if(!parent)return;
    void* p=Read<void*>(parent,0x0c);
    for(unsigned i=0;p&&i<256;i++){
        if(Read<void*>(p,4)!=parent)break;
        if(Ours(Name(p))){if(visible)Flags(p)|=3;else Flags(p)&=~3;}
        void* next=Read<void*>(p,8);if(next==p)break;p=next;
    }
}
static void* Label(void* parent,const char* name,float x,float y,float width,const std::wstring& value){
    void* t=Child(parent,name);
    if(!t){
        Vec pos={x,y,-1.0f};
        t=reinterpret_cast<TextFactory>(0x5a0e30)(parent,name,"ItemName",pos,nullptr,width,0.045f,1.0f,0,1,0,true);
    }
    if(!t||!SetText(t,value.c_str()))throw 1;
    return t;
}
static void Button(void* parent,const char* name,float x,float y,const char* model){
    if(Child(parent,name))return;
    Vec pos={x,y,-1.0f},size={0.05f,0.024f,0};
    void* b=reinterpret_cast<ButtonFactory>(0x5a0c90)(parent,name,model,nullptr,"ui_select_item",nullptr,pos,nullptr,size,false,false,false,false,0,0,0);
    if(!b||Read<uintptr_t>(b,0)!=buttonTable||Read<void*>(b,4)!=parent)throw 2;
}
// Layout measured in the reference 800x600 client area (26px title bar
// excluded). Factory coordinates are LOCAL to the native parent, not global.
// From the live screenshots: dealer origin ~(185,188); independent inventory
// origin ~(403,275); scale ~340px per native unit on both axes.
// These are reference-space coordinates, not actual desktop mouse pixels.
struct NativeLayout {
    float ox,oy,scale;
    float X(float x) const {return (x-ox)/scale;}
    float Y(float y) const {return (oy-y)/scale;}
    float W(float w) const {return w/scale;}
};
static const NativeLayout dealerLayout={185.0f,188.0f,340.0f};
static const NativeLayout inventoryLayout={403.0f,275.0f,340.0f};
static void LayoutText(void* root,const NativeLayout& l,const char* id,float x,float y,float width,const std::wstring& text){
    Label(root,id,l.X(x),l.Y(y),l.W(width),text);
}
static void LayoutButton(void* root,const NativeLayout& l,const char* id,float x,float y,const char* model){
    Button(root,id,l.X(x),l.Y(y),model);
}
static void LayoutControl(void* root,const NativeLayout& l,const char* id,float x,float y,float width,const std::wstring& text,const char* model){
    char label[64];sprintf_s(label,"%sT",id);
    LayoutButton(root,l,id,x,y,model);
    LayoutText(root,l,label,x+12.0f,y+3.0f,width-12.0f,text);
}
static void DrawCategory(void* root,const NativeLayout& l,int i,float x,float y,float width,const wchar_t* caption){
    char id[32];sprintf_s(id,"FLCW2_cat%d",i);
    LayoutControl(root,l,id,x,y,width,(i==category?L"> ":L"")+std::wstring(caption),icons[i]);
}
static std::wstring ActionLabel(){
    return chosenSide<0?L"Confirm":context==1?(chosenSide?L"BUY":L"SELL"):(chosenSide?L"LOAD":L"STORE");
}
static std::wstring QuantityLabel(){
    std::wstring q=L"Qty "+std::to_wstring(amount);
    if(context==1&&chosenSide>=0&&chosenRow>=0&&Limit()>0)
        q+=L" | $"+std::to_wstring((long long)quote.row.price*amount);
    return q;
}
static void DrawPane(void* root,const NativeLayout& l,int side,float left,float right,float headY,float rowY,float rowStep,float pageY){
    Pane& t=shown.sides[side];
    char id[32];sprintf_s(id,"FLCW2_head%d",side);
    LayoutText(root,l,id,left,headY,right-left,context==1?(side?L"DEALER":L"WAREHOUSE"):(side?L"WAREHOUSE":L"SHIP CARGO"));
    for(int i=0;i<5;i++){
        const float y=rowY+i*rowStep;
        char key[32],label[32],detail[32];
        sprintf_s(key,"FLCW2_row%d%d",side,i);
        sprintf_s(label,"FLCW2_val%d%d",side,i);
        sprintf_s(detail,"FLCW2_detail%d%d",side,i);
        bool available=shown.valid&&i<(int)t.rows.size();
        LayoutButton(root,l,key,left+11.0f,y,rightArrow);
        std::wstring name,info;
        if(available){
            const Row& r=t.rows[i];
            name=(chosenSide==side&&chosenRow==i?L"> ":L"")+Short(r.name,24);
            if(context==1){
                info=(side?L"Can buy: ":L"Stock: ")+std::to_wstring(r.qty);
                info+=r.price?L"  $"+std::to_wstring(r.price):L"  N/A";
            }else info=L"Quantity: "+std::to_wstring(r.qty);
        }else if(i==0&&shown.valid)name=L"(empty)";
        LayoutText(root,l,label,left+24.0f,y-5.0f,right-left-28.0f,name);
        LayoutText(root,l,detail,left+24.0f,y+8.0f,right-left-28.0f,info);
    }
    char prev[32],next[32],pg[32];sprintf_s(prev,"FLCW2_prev%d",side);sprintf_s(next,"FLCW2_next%d",side);sprintf_s(pg,"FLCW2_page%d",side);
    LayoutButton(root,l,prev,left+15.0f,pageY,arrow);
    LayoutButton(root,l,next,right-15.0f,pageY,rightArrow);
    LayoutText(root,l,pg,left+30.0f,pageY+3.0f,right-left-60.0f,L"Page "+std::to_wstring(pages2[side])+(t.more?L" +":L""));
}
static void RenderDealer(void* root){
    const auto& l=dealerLayout;
    // IMPORTANT: the right-hand merchant remains the real NN_Dealer list.
    // Never draw a replacement list over its model, icons, names or scrollbar.
    DrawPane(root,l,0,31,260,123,178,34,365);
    LayoutText(root,l,"FLCW2_cash",31,140,229,L"Credits $"+std::to_wstring(shown.cash));
    LayoutText(root,l,"FLCW2_title",300,119,200,L"WAREHOUSE TRADE");
    LayoutText(root,l,"FLCW2_base",300,136,200,Short(shown.baseName,25));
    // Categories here apply only to warehouse stock, not the native merchant.
    DrawCategory(root,l,0,312,161,93,L"Goods");
    DrawCategory(root,l,1,412,161,93,L"Internal");
    DrawCategory(root,l,2,312,188,93,L"External");
    DrawCategory(root,l,3,412,188,93,L"Weapons");
    DrawCategory(root,l,4,312,215,180,L"Ammo");
    std::wstring caption=quote.valid?Short(quote.row.name,26)+L" / "+std::to_wstring(Limit())+L" max":L"Select item in native dealer";
    LayoutText(root,l,"FLCW2_selected",300,237,200,caption);
    LayoutText(root,l,"FLCW2_quantity",300,252,200,QuantityLabel());
    LayoutControl(root,l,"FLCW2_minus",312,273,90,L"- Qty",arrow);
    LayoutControl(root,l,"FLCW2_plus",412,273,90,L"+ Qty",rightArrow);
    LayoutControl(root,l,"FLCW2_step",312,299,90,L"Step "+std::to_wstring(steps[stepIndex]),arrow);
    LayoutControl(root,l,"FLCW2_max",412,299,90,L"MAX",rightArrow);
    LayoutControl(root,l,"FLCW2_action",312,326,190,ActionLabel(),rightArrow);
    LayoutControl(root,l,"FLCW2_refresh",312,350,190,L"Refresh",arrow);
    LayoutText(root,l,"FLCW2_status",299,376,202,Short(notice,32));
}
static void RenderInventory(void* root){
    const auto& l=inventoryLayout;
    // The standalone inventory uses ONE central frame, not the dealer
    // origin. Split the interior into two columns without a lower overlay.
    LayoutText(root,l,"FLCW2_title",171,107,458,L"WAREHOUSE | "+Short(shown.baseName,25));
    LayoutText(root,l,"FLCW2_cash",171,123,458,L"Credits $"+std::to_wstring(shown.cash));
    const wchar_t* brief[]={L"Goods",L"Int.",L"Ext.",L"Guns",L"Ammo"};
    for(int i=0;i<5;i++)DrawCategory(root,l,i,164+i*99.0f,143,91,brief[i]);
    DrawPane(root,l,0,160,393,166,191,29,338);
    DrawPane(root,l,1,411,644,166,191,29,338);
    LayoutControl(root,l,"FLCW2_minus",164,360,77,L"- Qty",arrow);
    LayoutControl(root,l,"FLCW2_plus",245,360,77,L"+ Qty",rightArrow);
    LayoutControl(root,l,"FLCW2_step",326,360,77,L"Step "+std::to_wstring(steps[stepIndex]),arrow);
    LayoutControl(root,l,"FLCW2_max",407,360,69,L"MAX",rightArrow);
    LayoutControl(root,l,"FLCW2_action",480,360,78,ActionLabel(),rightArrow);
    LayoutControl(root,l,"FLCW2_refresh",564,360,80,L"Refresh",arrow);
    LayoutText(root,l,"FLCW2_quantity",260,382,378,QuantityLabel()+L" | Free hold "+shown.hold);
    LayoutText(root,l,"FLCW2_status",159,403,484,Short(notice,78));
}
// Only named native widgets with a known role are suppressed in dealer
// mode. The merchant row widgets and scroll controls are never hidden.
static bool CentralTradeControl(const char* n){
    return !strcmp(n,"BuySellTradeButton")||!strcmp(n,"BuyArrow")||
      !strcmp(n,"SellArrow")||!strcmp(n,"QuantityEdit")||
      !strcmp(n,"QuantitySlider")||!strcmp(n,"InfoCard_Info");
}
static void HideNamedDealerControls(void* parent,unsigned depth=0){
    if(!parent||depth>6)return;
    void* p=Read<void*>(parent,0x0c);
    for(unsigned i=0;p&&i<256;i++){
        if(Read<void*>(p,4)!=parent)break;
        const char* n=Name(p);
        if(CentralTradeControl(n)&&(Flags(p)&3)){
            SavedFlag f;f.parent=parent;f.child=p;f.name=std::string(n,strnlen_s(n,64));f.flags=Flags(p);
            saved.push_back(f);Flags(p)&=~3;
        }
        // Do not walk the paired ship pane here.
        if(!Ours(n)&&Read<uintptr_t>(p,0)!=inventoryTable)HideNamedDealerControls(p,depth+1);
        void* next=Read<void*>(p,8);if(next==p)break;p=next;
    }
}
static void RestoreNamedDealerControls(void* parent,unsigned depth=0){
    if(!parent||depth>6)return;
    RestoreTree(parent);
    void* p=Read<void*>(parent,0x0c);
    for(unsigned i=0;p&&i<256;i++){
        if(Read<void*>(p,4)!=parent)break;
        if(!Ours(Name(p))&&Read<uintptr_t>(p,0)!=inventoryTable)RestoreNamedDealerControls(p,depth+1);
        void* next=Read<void*>(p,8);if(next==p)break;p=next;
    }
}
static void ObserveMerchant(void* root){
    if(!nativeClickPending||busyRequest||GetTickCount64()<nextRequest)return;
    nativeClickPending=false;
    unsigned sel=Read<unsigned>(root,0x3a4);
    void* selectedItem=Read<void*>(root,0x4f4);
    unsigned candidate=sel!=0xffffffffu&&selectedItem?Read<unsigned>(selectedItem,4):0;
    char line[160];sprintf_s(line,"Native dealer selection: index=%u candidate=%u",sel,candidate);Log(line);
    // This cached field is a candidate, not a proven archetype mapping.
    // Only an exact server quote and visible item confirmation authorize BUY.
    if(!candidate){notice=L"Native selection unavailable";return;}
    previousNativeArch=candidate;chosenSide=1;chosenRow=0;
    if(!RequestQuote(1,candidate))notice=L"Select item again";
}
static void RenderPair(void* root){
    if(!uiReady)return;
    if(context==1)RenderDealer(root);else RenderInventory(root);
    SetOwnVisible(root,true);
}
static void Leave(void* root){
    if(root){if(context==1)RestoreNamedDealerControls(root);else RestoreTree(root);SetOwnVisible(root,false);}
    if(root==ownerRoot){CloseRequest();Invalidate();uiReady=false;needRefresh=false;ownerRoot=nullptr;}
}
static void UpdatePair(void* root,int type){
    if(!IsVisible(root)){Leave(root);return;}
    if(type==2&&Read<void*>(root,0x360)!=nullptr)return;
    if(ownerRoot!=root||context!=type){
        // Do not dereference previously destroyed windows. Restore flags only
        // through callbacks on the current live tree.
        saved.clear();CloseRequest();Invalidate();incomingPair=Pair();shown=Pair();nativeClickPending=false;previousNativeArch=0;
        ownerRoot=root;context=type;category=0;pages2[0]=pages2[1]=1;uiReady=false;
        needRefresh=true;nextRequest=GetTickCount64()+150;
        Log(type==1?"Warehouse trade pair requested.":"Warehouse inventory pair requested.");
    }
    ProcessPair();
    if(!uiReady){SetOwnVisible(root,false);return;}
    // Keep the linked dealer inventory hidden while the paired view owns the
    // original dealer. Verify reciprocal linkage before touching it.
    void* linked=nullptr;
    if(type==1){
        linked=Read<void*>(root,0x974);
        if(!RootType(linked,inventoryTable,"NN_Inventory")||Read<void*>(linked,0x360)!=root){uiReady=false;Invalidate();SetOwnVisible(root,false);return;}
    }
    if(type==1)ObserveMerchant(root);
    RenderPair(root);
    if(type==1){HideNamedDealerControls(root);if(linked)HideVanilla(linked);}
    else HideVanilla(root);
}
static void BeforeUpdate(void* root,int type){
    if(type==1)RestoreNamedDealerControls(root);else RestoreTree(root);
    if(type==1){
        void* linked=Read<void*>(root,0x974);
        if(RootType(linked,inventoryTable,"NN_Inventory")&&Read<void*>(linked,0x360)==root)RestoreTree(linked);
    }
}
static void AfterUpdate(void* root,int type){
    if(fault)return;
    try{UpdatePair(root,type);}catch(...){fault=true;Leave(root);Log("Warehouse native UI construction failed.");}
}
void __fastcall DealerUpdate(void* self,void*){
    __try{BeforeUpdate(self,1);}__except(EXCEPTION_EXECUTE_HANDLER){fault=true;}
    reinterpret_cast<Method>(dealerUpdate)(self);
    __try{AfterUpdate(self,1);}__except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Warehouse dealer UI fault.");}
}
void __fastcall InventoryUpdate(void* self,void*){
    __try{BeforeUpdate(self,2);}__except(EXCEPTION_EXECUTE_HANDLER){fault=true;}
    reinterpret_cast<Method>(inventoryUpdate)(self);
    __try{AfterUpdate(self,2);}__except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Warehouse inventory UI fault.");}
}
static bool HandleButton(void* self){
    if(!self||Read<uintptr_t>(self,0)!=buttonTable)return false;
    const char* n=Name(self);void* parent=Read<void*>(self,4);
    if(!Ours(n)){
        if(!uiReady||!ownerRoot||fault)return false;
        void* p=parent;bool onRoot=false,onLinked=false;
        for(unsigned depth=0;p&&depth<8;depth++){
            if(context==1&&p==Read<void*>(ownerRoot,0x974)){onLinked=true;break;}
            if(p==ownerRoot){onRoot=true;break;}
            p=Read<void*>(p,4);
        }
        if(!onRoot&&!onLinked)return false;
        if(Prefix(n,"Inventory_Close")||Prefix(n,"Dealer_Close")||Prefix(n,"Close"))return false;
        if(context!=1||onLinked)return true;
        if(CentralTradeControl(n)){
            // The old native transaction is not sent. The explicit warehouse
            // confirmation uses the displayed server quote and quantity.
            notice=L"Use warehouse confirmation";return true;
        }
        if(Prefix(n,"ItemButton")){
            if(busyRequest)return true;
            ClearSelection();nativeClickPending=true;
            char line[100];sprintf_s(line,"Original merchant click: %.64s",n);Log(line);
        }
        return false; // All native merchant list/filter/scroll input survives.
    }
    if(fault||parent!=ownerRoot||!uiReady||!IsVisible(parent))return true;
    if(busyRequest)return true;
    if(!strcmp(n,"FLCW2_refresh")){needRefresh=true;return true;}
    if(!strncmp(n,"FLCW2_cat",9)&&n[9]>='0'&&n[9]<='4'&&!n[10]){
        category=n[9]-'0';pages2[0]=pages2[1]=1;needRefresh=true;Invalidate();return true;
    }
    if(!strncmp(n,"FLCW2_row",9)&&n[9]>='0'&&n[9]<='1'&&n[10]>='0'&&n[10]<='4'&&!n[11]){
        int s=n[9]-'0',i=n[10]-'0';
        if(shown.valid&&i<(int)shown.sides[s].rows.size()){
            if(context==1){
                if(s==0){nativeClickPending=false;chosenSide=0;chosenRow=i;RequestQuote(0,shown.sides[0].rows[i].arch);}
            }else{chosenSide=s;chosenRow=i;amount=1;}
        }
        return true;
    }
    if((Prefix(n,"FLCW2_prev")||Prefix(n,"FLCW2_next"))&&(n[10]=='0'||n[10]=='1')&&!n[11]){
        int s=n[10]-'0';bool next=Prefix(n,"FLCW2_next");
        if(shown.valid&&(next?shown.sides[s].more&&pages2[s]<100000:pages2[s]>1)){pages2[s]+=next?1:-1;Invalidate();needRefresh=true;}
        return true;
    }
    if(!strcmp(n,"FLCW2_step"))stepIndex=(stepIndex+1)%5;
    else if(!strcmp(n,"FLCW2_minus"))amount=(int)(std::max<long long>)(1,(long long)amount-steps[stepIndex]);
    else if(!strcmp(n,"FLCW2_plus"))amount=(int)(std::max<long long>)(1,(std::min<long long>)(Limit(),(long long)amount+steps[stepIndex]));
    else if(!strcmp(n,"FLCW2_max"))amount=(int)(std::max<long long>)(1,Limit());
    else if(!strcmp(n,"FLCW2_action"))CommitAction();
    return true;
}
void __fastcall ButtonExecute(void* self,void*){
    bool handled=false;
    __try{handled=HandleButton(self);}__except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Warehouse button fault.");return;}
    if(!handled)reinterpret_cast<Method>(buttonExecute)(self);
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
