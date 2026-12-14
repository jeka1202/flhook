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
    if(inbox.size()<12)inbox.push_back(s);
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
    notice=act?L"Processing transaction...":L"Loading...";Log("WH2: native snapshot request sent.");return true;
}
static void Refresh(){
    active=true;ticket.clear();rows.clear();selected=0;amount=1;dirty=true;
    if(!busyRequest)Begin(L"page "+mode+L" "+std::to_wstring(category)+L" "+std::to_wstring(page),false);
}
static long long MaxAmount(){
    if(selected<0||selected>=(int)rows.size())return 0;
    return std::min<long long>(maxTransfer,rows[selected].qty);
}
static void ProcessFrames(){
    std::vector<std::wstring> local;
    {Lock guard;local.swap(inbox);}
    for(auto& s:local){
        if(!busyRequest)break;
        auto a=Split(s);if(a.size()<3||a[0]!=L"WH2"||a[1]!=request)continue;
        long long n=0,v=0;
        if(a[2]==L"ERROR"||a[2]==L"OK"){
            if(a.size()!=4)continue;
            bool act=actionRequest;notice=Short(Decode(a[3]),120);ticket.clear();
            Log("WH2: response error or completion received.");
            CloseRequest();
            if(act){refreshLater=true;refreshTime=GetTickCount64()+200;}
            continue;
        }
        if(actionRequest)continue;
        if(a[2]==L"BEGIN"&&a.size()==13){
            long long cat,p,b,rowCount,m,pending,limit,credits;
            if(a[3]!=mode||!Num(a[4],4,cat)||cat!=category||!Num(a[5],100000,p)||p!=page||
               !Num(a[6],0xffffffffLL,b)||b==0||(a[7]!=L"-"&&!Hex(a[7]))||
               !Num(a[8],3,rowCount)||!Num(a[9],1,m)||!Num(a[10],1,pending)||
               !Num(a[11],100000,limit)||limit==0||!Num(a[12],2147483647LL,credits)){
                notice=L"Invalid warehouse reply";ticket.clear();CloseRequest();continue;
            }
            ticket=a[7]==L"-"?L"":a[7];wantedRows=(unsigned)rowCount;more=m!=0;locked=pending!=0;
            maxTransfer=(int)limit;cashBalance=(int)credits;staged.clear();gotBegin=true;continue;
        }
        if(a[2]==L"ROW"&&a.size()==8&&gotBegin){
            long long index,arch,qty,price;
            if(!Num(a[3],2,index)||index!=(long long)staged.size()||staged.size()>=wantedRows||
               !Num(a[4],0xffffffffLL,arch)||!arch||!Num(a[5],1000000000000LL,qty)||!Num(a[6],2147483647LL,price))continue;
            Row r;r.arch=(unsigned)arch;r.qty=qty;r.price=(int)price;r.name=Short(Decode(a[7]),56);staged.push_back(r);continue;
        }
        if(a[2]==L"END"&&a.size()==4&&gotBegin&&Num(a[3],3,n)&&n==wantedRows&&staged.size()==wantedRows){
            rows=staged;selected=0;amount=1;
            notice=locked?L"Pending transaction - contact administrator":rows.empty()?L"No items in this category":L"Select an item and quantity";
            Log("WH2: complete native warehouse response received.");
            CloseRequest();continue;
        }
    }
    if(busyRequest&&GetTickCount64()-requestTime>8000){
        bool act=actionRequest;CloseRequest();ticket.clear();
        notice=act?L"No confirmation. Refresh; do not repeat automatically.":L"No warehouse response. Check server WH2 config.";Log("WH2: native snapshot timed out.");
    }
    if(refreshLater&&!busyRequest&&GetTickCount64()>=refreshTime){refreshLater=false;Refresh();}
}

// Native layout discovery. Never mutate the game's backing inventory or
// replace stock item labels while original trade handlers still own them.
// This snapshot-only build deliberately performs no stock/cash operations.
static void* auditRoot=nullptr;
static unsigned auditContext=0;
static ULONGLONG lastAudit=0;
static unsigned previousSelection=0xffffffffu;
static unsigned previousSelectionItem=0;
static bool snapshotReported=false;
static bool Visible(void* p){return p&&(Read<unsigned char>(p,0x6c)&3)==3;}
static void LogLine(const char* scope,void* p,unsigned depth){
    if(!p)return;
    char name[65]={};const char* n=reinterpret_cast<const char*>(p)+0x18;
    size_t j=0;for(;j<64&&n[j];j++){unsigned char ch=n[j];name[j]=(ch>=32&&ch<127)?(char)ch:'?';}
    Vec pos=Read<Vec>(p,0xa8);
    char line[360]={};
    sprintf_s(line,"%s depth=%u name=%s type=%08x flags=%02x pos=(%.5f,%.5f,%.5f)",scope,depth,name,
        (unsigned)Read<uintptr_t>(p,0),Read<unsigned char>(p,0x6c),pos.x,pos.y,pos.z);
    Log(line);
}
static void Tree(const char* scope,void* p,unsigned depth,unsigned& budget){
    if(!p||!budget||depth>6)return;
    --budget;LogLine(scope,p,depth);
    void* c=Read<void*>(p,0x0c);
    for(unsigned n=0;c&&budget&&n<256;n++){
        if(Read<void*>(c,4)!=p)break;
        Tree(scope,c,depth+1,budget);
        void* next=Read<void*>(c,8);if(next==c)break;c=next;
    }
}
static void ReportRows(const char* scope,void* root){
    if(!root)return;
    const char* fields[]={"PlayerTitle","PlayerCash","Inventory_Scroll","Filter_Commodity","Filter_CargoBay","Filter_Equipment","Filter_Weapons","Filter_Ammo","CargoLabel","ShipView_Control","ShipView_Toggle","InfoCard_Info","Inventory_Close","BuyArrow","SellArrow","BuySellTradeButton","QuantityEdit","QuantitySlider"};
    for(auto name:fields){void* p=Child(root,name);if(p)LogLine(scope,p,1);}
    for(int i=1;i<=5;i++){
        const char* formats[]={"ItemButton%d","ItemView0%d","ItemMesh%d","ItemName0%d","ItemQuantity0%d","ItemPrice0%d","EquipToggle%d","ItemDamage%d"};
        for(auto fmt:formats){char name[40];sprintf_s(name,fmt,i);void* p=Child(root,name);if(p)LogLine(scope,p,1);}
    }
}

static void* FindDescendant(void* root,const char* name,unsigned depth,unsigned& budget){
    if(!root||!budget||depth>7)return nullptr;
    --budget;
    if(Named(root,name))return root;
    void* child=Read<void*>(root,0x0c);
    for(unsigned i=0;child&&i<256&&budget;i++){
        if(Read<void*>(child,4)!=root)break;
        void* found=FindDescendant(child,name,depth+1,budget);
        if(found)return found;
        void* next=Read<void*>(child,8);if(next==child)break;child=next;
    }
    return nullptr;
}
// Warehouse rows are rendered in native inventory controls, not a new window.
// Read-only until vanilla trade selection handlers can be safely isolated.
static bool RenderStockInPane(void* pane){
    if(!pane||busyRequest||!snapshotReported||rows.empty())return false;
    unsigned budget=350;
    void* anchor=FindDescendant(pane,"ItemName01",0,budget);
    if(!anchor||Read<uintptr_t>(anchor,0)!=textTable)return false;
    Vec origin=Read<Vec>(anchor,0xa8);
    bool changed=false;
    for(unsigned i=0;i<3;i++){
        char key[32];sprintf_s(key,"FLCW_native_row%u",i);
        std::wstring value;
        if(i<rows.size())value=Short(rows[i].name,40)+L" x "+std::to_wstring(rows[i].qty);
        void* label=Child(pane,key);
        if(!label){
            Vec pos={origin.x,origin.y-(float)i*0.105f,origin.z};
            label=reinterpret_cast<TextFactory>(0x5a0e30)(
                pane,key,"ItemName",pos,nullptr,1.25f,0.045f,1.0f,0,1,0,true);
        }
        if(label&&SetText(label,value.c_str()))changed=true;
    }
    return changed;
}

static void Inspect(void* self,unsigned context){
    if(!Visible(self))return;
    if(context==1){
        if(Read<uintptr_t>(self,0)!=dealerTable||!Named(self,"NN_Dealer"))return;
    }else{
        if(Read<uintptr_t>(self,0)!=inventoryTable||!Named(self,"NN_Inventory"))return;
        // Paired ship pane is inspected through the dealer, not as a separate screen.
        if(Read<void*>(self,0x360)!=nullptr)return;
    }
    ULONGLONG now=GetTickCount64();
    bool fresh=self!=auditRoot||context!=auditContext||now-lastAudit>1000;
    lastAudit=now;
    if(fresh){
        auditRoot=self;auditContext=context;previousSelection=0xffffffffu;previousSelectionItem=0;snapshotReported=false;
        CloseRequest();ticket.clear();rows.clear();mode=L"local";category=0;page=1;refreshLater=false;
        Log(context==1?"=== DEALER: left warehouse / right merchant ===":"=== PERSONAL INVENTORY: left ship / right warehouse ===");
        unsigned budget=240;Tree(context==1?"dealer":"inventory",self,0,budget);
        ReportRows(context==1?"dealer-fields":"inventory-fields",self);
        if(context==1){
            void* linked=Read<void*>(self,0x974);
            if(linked&&Read<uintptr_t>(linked,0)==inventoryTable&&Read<void*>(linked,0x360)==self){
                Log("Linked inventory verified at dealer+0x974, backlink inventory+0x360.");
                budget=180;Tree("dealer-left",linked,0,budget);ReportRows("dealer-left-fields",linked);
            }else Log("Linked inventory pointer or backlink did not match; no assumptions made.");
        }
        // Read-only query. In space the server rejects it; the vanilla UI is never hidden.
        Begin(L"page local 0 1",false);
    }
    ProcessFrames();
    if(!busyRequest&&!snapshotReported){
        snapshotReported=true;
        char line[160];sprintf_s(line,"WH2 result: rows=%u category=%d page=%d ticket=%s",(unsigned)rows.size(),category,page,ticket.empty()?"none":"present");Log(line);
        for(auto& r:rows){sprintf_s(line,"WH2 item id=%u quantity=%lld",r.arch,r.qty);Log(line);}
    }
    // Dealer left = linked inventory; personal inventory = its own pane.
    void* stockPane=context==1?Read<void*>(self,0x974):self;
    if(!busyRequest&&snapshotReported&&stockPane)RenderStockInPane(stockPane);
    // Only read the cached selection populated by the original game; never
    // call the native selection resolver or fabricate a Good ID.
    unsigned sel=Read<unsigned>(self,0x3a4),item=0;
    if(sel!=0xffffffffu){
        void* row=Read<void*>(self,0x4f4);
        if(row)item=Read<unsigned>(row,4);
    }
    if(sel!=previousSelection||item!=previousSelectionItem){
        previousSelection=sel;previousSelectionItem=item;
        char line[160];sprintf_s(line,"Native selection context=%u index=%u cached field+4=%u (not yet used for purchases)",context,sel,item);Log(line);
    }
}
void __fastcall DealerUpdate(void* self,void*){
    reinterpret_cast<Method>(dealerUpdate)(self);
    if(fault)return;
    __try{Inspect(self,1);}__except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Dealer audit exception; inspection disabled.");}
}
void __fastcall InventoryUpdate(void* self,void*){
    reinterpret_cast<Method>(inventoryUpdate)(self);
    if(fault)return;
    __try{Inspect(self,2);}__except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Inventory audit exception; inspection disabled.");}
}
