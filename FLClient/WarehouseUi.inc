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
    notice=act?L"Processing transaction...":L"Loading...";return true;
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
            CloseRequest();continue;
        }
    }
    if(busyRequest&&GetTickCount64()-requestTime>8000){
        bool act=actionRequest;CloseRequest();ticket.clear();
        notice=act?L"No confirmation. Refresh; do not repeat automatically.":L"No warehouse response. Check server WH2 config.";
    }
    if(refreshLater&&!busyRequest&&GetTickCount64()>=refreshTime){refreshLater=false;Refresh();}
}
static void* Text(void* parent,const char* name,float x,float y,float width,const wchar_t* value){
    void* t=Child(parent,name);
    if(!t){
        Vec pos={x,y,-1.0f};
        t=reinterpret_cast<TextFactory>(0x5a0e30)(parent,name,"ItemName",pos,nullptr,width,0.045f,1.0f,0,1,0,true);
    }
    if(!SetText(t,value))throw 1;return t;
}
static void Click(void* parent,const char* name,float x,float y,const char* model,float width=0.05f){
    if(Child(parent,name))return;
    Vec pos={x,y,-1.0f},size={width,0.024f,0};
    void* b=reinterpret_cast<ButtonFactory>(0x5a0c90)(parent,name,model,nullptr,"ui_select_item",nullptr,pos,nullptr,size,false,false,false,false,0,0,0);
    if(!b||Read<uintptr_t>(b,0)!=buttonTable||Read<void*>(b,4)!=parent)throw 2;
}
static const char* arrow="Interface\\NeuroNet\\Inventory\\INV_sellarrow.3db";
static const char* rightArrow="Interface\\NeuroNet\\Inventory\\INV_buyarrow.3db";
static void Render(void* self){
    if(!dirty)return;dirty=false;
    std::wstring heading=L"WAREHOUSE | "+std::wstring(mode==L"shop"?L"BUY TO WAREHOUSE":mode==L"cargo"?L"SHIP CARGO":L"LOCAL STORAGE")+L" | "+cats[category]+L" | Page "+std::to_wstring(page);
    Text(self,"FLCWT_title",-1.60f,-0.71f,2.8f,heading.c_str());
    for(int i=0;i<3;i++){
        char name[32];sprintf_s(name,"FLCWT_row%d",i);
        std::wstring s=L"";
        if(i<(int)rows.size()){
            auto& r=rows[i];s=(i==selected?L"> ":L"  ")+r.name+L"  x "+std::to_wstring(r.qty);
            if(mode==L"shop")s+=L"  $"+std::to_wstring(r.price)+L" each";
        }else if(i==0)s=busyRequest?L"Loading...":L"";
        Text(self,name,-1.39f,-0.91f-i*0.105f,2.45f,s.c_str());
    }
    std::wstring q=L"Qty "+std::to_wstring(amount)+L"   Step "+std::to_wstring(steps[stepIndex]);
    if(mode==L"shop"&&selected<(int)rows.size())q+=L"   Total $"+std::to_wstring((long long)rows[selected].price*amount);
    Text(self,"FLCWT_qty",-1.60f,-1.235f,2.7f,q.c_str());
    Text(self,"FLCWT_status",-1.60f,-1.42f,3.05f,notice.c_str());
    Text(self,"FLCWT_action",0.95f,-1.33f,0.75f,mode==L"shop"?L"BUY":mode==L"cargo"?L"UNLOAD":L"LOAD");
}
static void AttachControls(void* self){
    if(fault||!self||Read<uintptr_t>(self,0)!=dealerTable||!Named(self,"NN_Dealer")||(Read<unsigned char>(self,0x6c)&3)!=3)return;
    if(!Child(self,"FLCW_refresh")){
        CloseRequest();rows.clear();ticket.clear();mode=L"local";category=0;page=1;selected=0;amount=1;active=false;refreshLater=false;notice=L"Choose a tab to open storage";dirty=true;
        // Native controls placed in the otherwise unused lower dealer panel.
        const char* icons[]={"Interface\\NeuroNet\\Inventory\\commodities.3db","Interface\\NeuroNet\\Inventory\\equipmenticon.3db","Interface\\NeuroNet\\Inventory\\INV_MOUNT_shield.3db","Interface\\NeuroNet\\Inventory\\weaponsicon.3db","Interface\\NeuroNet\\Inventory\\ammo.3db"};
        Text(self,"FLCWT_local",-1.35f,-0.61f,0.52f,L"Warehouse");Click(self,"FLCW_local",-1.62f,-0.61f,arrow);
        Text(self,"FLCWT_cargo",-0.43f,-0.61f,0.48f,L"Ship cargo");Click(self,"FLCW_cargo",-0.70f,-0.61f,arrow);
        Text(self,"FLCWT_shop",0.50f,-0.61f,0.60f,L"Buy to stock");Click(self,"FLCW_shop",0.23f,-0.61f,rightArrow);
        Text(self,"FLCWT_refresh",1.33f,-0.61f,0.38f,L"Refresh");Click(self,"FLCW_refresh",1.12f,-0.61f,arrow);
        for(int i=0;i<5;i++){
            char n[32],t[32];sprintf_s(n,"FLCW_cat%d",i);sprintf_s(t,"FLCWT_cat%d",i);
            float x=-1.60f+i*0.65f;
            Click(self,n,x,-0.80f,icons[i]);Text(self,t,x+0.10f,-0.80f,0.50f,cats[i]);
        }
        for(int i=0;i<3;i++){char n[32];sprintf_s(n,"FLCW_row%d",i);Click(self,n,-1.60f,-0.91f-i*0.105f,rightArrow);}
        Click(self,"FLCW_prev",1.35f,-0.94f,arrow);Text(self,"FLCWT_prev",1.47f,-0.94f,0.25f,L"Prev");
        Click(self,"FLCW_next",1.35f,-1.06f,rightArrow);Text(self,"FLCWT_next",1.47f,-1.06f,0.25f,L"Next");
        Click(self,"FLCW_minus",-1.55f,-1.33f,arrow);Text(self,"FLCWT_minus",-1.42f,-1.33f,0.22f,L"- Qty");
        Click(self,"FLCW_plus",-0.95f,-1.33f,rightArrow);Text(self,"FLCWT_plus",-0.82f,-1.33f,0.22f,L"+ Qty");
        Click(self,"FLCW_step",-0.35f,-1.33f,arrow);Text(self,"FLCWT_step",-0.22f,-1.33f,0.27f,L"Step");
        Click(self,"FLCW_max",0.25f,-1.33f,rightArrow);Text(self,"FLCWT_max",0.38f,-1.33f,0.30f,L"MAX");
        Click(self,"FLCW_action",0.82f,-1.33f,rightArrow);
        Log("Native WH2 dealer controls created.");
    }
    ProcessFrames();Render(self);
}
void __fastcall DealerUpdate(void* self,void*){
    reinterpret_cast<Method>(dealerUpdate)(self);
    if(fault)return;
    __try{AttachControls(self);}
    __except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Warehouse UI exception; disabled.");}
}
bool HandleButton(void* self){
    if(!self||Read<uintptr_t>(self,0)!=buttonTable)return false;
    const char* n=reinterpret_cast<const char*>(self)+0x18;
    if(strncmp(n,"FLCW_",5))return false;
    if(fault)return true;
    void* parent=Read<void*>(self,4);
    if(!parent||Read<uintptr_t>(parent,0)!=dealerTable||!Named(parent,"NN_Dealer"))return true;
    if(busyRequest){notice=L"Request in progress";dirty=true;return true;}
    refreshLater=false;dirty=true;
    if(!strcmp(n,"FLCW_local")||!strcmp(n,"FLCW_cargo")||!strcmp(n,"FLCW_shop")){
        mode=!strcmp(n,"FLCW_cargo")?L"cargo":!strcmp(n,"FLCW_shop")?L"shop":L"local";page=1;Refresh();
    }else if(!strcmp(n,"FLCW_refresh"))Refresh();
    else if(!strncmp(n,"FLCW_cat",8)&&n[8]>='0'&&n[8]<='4'){category=n[8]-'0';page=1;Refresh();}
    else if(!strcmp(n,"FLCW_prev")){if(page>1){--page;Refresh();}}
    else if(!strcmp(n,"FLCW_next")){if(more&&page<100000){++page;Refresh();}}
    else if(!strncmp(n,"FLCW_row",8)&&n[8]>='0'&&n[8]<='2'){int i=n[8]-'0';if(i<(int)rows.size()){selected=i;amount=1;}}
    else if(!strcmp(n,"FLCW_step"))stepIndex=(stepIndex+1)%5;
    else if(!strcmp(n,"FLCW_minus"))amount=(int)std::max<long long>(1,(long long)amount-steps[stepIndex]);
    else if(!strcmp(n,"FLCW_plus"))amount=(int)std::max<long long>(1,std::min<long long>(MaxAmount(),(long long)amount+steps[stepIndex]));
    else if(!strcmp(n,"FLCW_max"))amount=(int)std::max<long long>(1,MaxAmount());
    else if(!strcmp(n,"FLCW_action")){
        if(ticket.empty()||locked||selected>=(int)rows.size()||amount>MaxAmount()){notice=L"Select an available item or refresh";return true;}
        std::wstring t=ticket;ticket.clear();
        Begin(L"act "+t+L" "+std::to_wstring(rows[selected].arch)+L" "+std::to_wstring(amount),true);
    }
    return true;
}
void __fastcall ButtonExecute(void* self,void*){
    bool handled=false;
    __try{handled=HandleButton(self);}
    __except(EXCEPTION_EXECUTE_HANDLER){fault=true;Log("Warehouse UI click exception; disabled.");return;}
    if(!handled)reinterpret_cast<Method>(buttonExecute)(self);
}
