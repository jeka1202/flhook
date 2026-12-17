// Wallet.NET native dealer panel. Compiled into a compatibility build of
// FLClientWarehouse, with a single shared receive hook and game-thread input.
static SRWLOCK wbLock=SRWLOCK_INIT;
struct WbGuard{WbGuard(){AcquireSRWLockExclusive(&wbLock);}~WbGuard(){ReleaseSRWLockExclusive(&wbLock);}};
struct WbPilot{std::wstring id,key,name;};
static std::wstring wbWaiting,wbRequest,wbKey,wbLocal=L"-",wbExtended=L"-",wbAmount,wbNotice=L"F9 to close";
static std::vector<std::wstring> wbInbox,wbHistory,wbHistStage;
static std::vector<WbPilot> wbRows,wbStaged;
static bool wbActive=false,wbFault=false,wbPending=false,wbAction=false,wbValid=false,wbMore=false,wbLocked=false,wbBegin=false,wbUncertain=false;
static bool wbFromBank=false,wbToBank=true,wbConfirm=false,wbRefresh=false;
static int wbPage=0,wbSelected=-1,wbCount=0;
static ULONGLONG wbAt=0,wbRefreshAt=0,wbConfirmAt=0,wbClickAt=0;
static void* flyRoot=nullptr;
static void* wbRoot=nullptr;
static unsigned wbBase=0;
static TransferInputEdge wbEdge,wbAuditEdge;
static ULONGLONG wbAuditUntil=0;
static unsigned wbAuditEvents=0;
struct WbHidden{void* p;void* parent;std::string name;unsigned char flags;};
static bool wbPaintLogged=false;
static std::vector<WbHidden> wbHidden;
static bool WbHex(const std::wstring& s,size_t n){if(s.size()!=n)return false;for(auto c:s)if(!((c>=L'0'&&c<=L'9')||(c>=L'a'&&c<=L'f')))return false;return true;}
static bool WbNum(const std::wstring& s,unsigned long long& n){
    n=0;if(s.empty()||s.size()>20)return false;
    for(auto c:s){if(c<L'0'||c>L'9'||n>(~0ULL-(c-L'0'))/10)return false;n=n*10+(c-L'0');}return true;
}
static bool WbConsumeText(const std::wstring& s){
    if(s.size()<38||s.compare(0,4,L"WB4|")||s[36]!=L'|')return false;
    if(!WbHex(s.substr(4,32),32))return false;
    WbGuard g;if(wbWaiting.empty()||s.compare(4,32,wbWaiting)!=0)return true;
    if(wbInbox.size()<16)wbInbox.push_back(s);return true;
}
static void WbCloseRequest(){
    {WbGuard g;wbInbox.clear();wbWaiting.clear();}
    wbPending=false;wbBegin=false;wbRequest.clear();wbStaged.clear();
}
static bool WbSend(const std::wstring& args,bool act){
    if(wbPending||wbUncertain)return false;
    wbRequest=NewId();if(wbRequest.empty())return false;
    {WbGuard g;wbWaiting=wbRequest;wbInbox.clear();}
    wbAt=GetTickCount64();wbPending=true;wbAction=act;wbBegin=false;wbStaged.clear();wbValid=false;wbConfirm=false;
    if(!SendProtected(L"/walletui4 "+wbRequest+L" "+args)){
        WbCloseRequest();wbUncertain=act;wbNotice=act?L"Send uncertain - do not retry":L"Connection unavailable";return false;
    }
    wbNotice=act?L"Processing transfer...":L"Loading wallets...";return true;
}
static void WbPage(int page){
    if(wbPending||wbUncertain||page<0||page>49)return;
    wbPage=page;wbSelected=-1;wbRows.clear();WbSend(L"page "+std::to_wstring(page),false);
}
static void WbProcess(){
    std::vector<std::wstring> local;{WbGuard g;local.swap(wbInbox);}
    for(const auto& s:local){
        if(!wbPending)break;
        auto a=Split(s);if(a.size()<3||a[0]!=L"WB4"||a[1]!=wbRequest)continue;
        if((a[2]==L"OK"||a[2]==L"ERROR"||a[2]==L"UNCERTAIN")&&a.size()==4){
            wbNotice=Short(Decode(a[3]),110);wbUncertain=a[2]==L"UNCERTAIN";
            bool act=wbAction;WbCloseRequest();
            if(act&&!wbUncertain){wbRefresh=true;wbRefreshAt=GetTickCount64()+350;wbAmount.clear();}
            continue;
        }
        if(wbAction)continue;
        unsigned long long cash,bank,page,count,id;
        if(a[2]==L"BAL"&&a.size()==10&&WbNum(a[3],cash)&&cash<=2147483647ULL&&WbNum(a[4],bank)&&WbHex(a[5],64)&&
            (a[6]==L"0"||a[6]==L"1")&&WbNum(a[7],page)&&page==(unsigned)wbPage&&(a[8]==L"0"||a[8]==L"1")&&WbNum(a[9],count)&&count<=5){
            wbKey=a[5];wbLocal=a[3];wbExtended=a[4];wbLocked=a[6]==L"1";wbMore=a[8]==L"1";wbCount=(int)count;wbHistStage.clear();wbStaged.clear();wbBegin=true;continue;
        }
        if(a[2]==L"ROW"&&a.size()==6&&wbBegin&&WbNum(a[3],id)&&id>=1&&id<=249&&WbHex(a[4],64)&&wbStaged.size()<(size_t)wbCount){
            bool duplicate=false;for(const auto& r:wbStaged)if(r.id==a[3]||r.key==a[4])duplicate=true;
            if(!duplicate){WbPilot r;r.id=a[3];r.key=a[4];r.name=Short(Decode(a[5]),40);wbStaged.push_back(r);}continue;
        }
        if(a[2]==L"HIST"&&a.size()==4&&wbBegin&&wbHistStage.size()<4){wbHistStage.push_back(Decode(a[3]));continue;}
        if(a[2]==L"END"&&a.size()==4&&wbBegin&&WbNum(a[3],count)&&count==(unsigned)wbCount&&wbStaged.size()==count){
            wbHistory=wbHistStage;wbRows=wbStaged;wbValid=true;wbNotice=wbLocked?L"Wallet locked - contact administrator":L"Type digits to enter amount. Click amount to clear. Select a wallet or pilot.";
            WbCloseRequest();continue;
        }
    }
    if(wbPending&&GetTickCount64()-wbAt>8500){
        wbUncertain=wbAction;wbNotice=wbAction?L"No confirmation - do not retry; contact administrator":L"No server reply; refresh";
        WbCloseRequest();
    }
    if(wbRefresh&&!wbPending&&GetTickCount64()>=wbRefreshAt){wbRefresh=false;WbPage(wbPage);}
}
static void WbOwn(bool toBank){
    unsigned long long n;
    if(!wbValid||wbLocked||wbPending||!WbNum(wbAmount,n)||!n){wbNotice=L"Enter a positive amount and refresh if needed";return;}
    WbSend(L"own "+wbKey+L" "+(toBank?L"E":L"L")+L" "+wbAmount,true);
}
static void WbPeer(){
    unsigned long long n;
    if(!wbValid||wbLocked||wbPending||wbSelected<0||wbSelected>=(int)wbRows.size()||!WbNum(wbAmount,n)||!n){wbNotice=L"Select a pilot and enter a positive amount";return;}
    const auto& r=wbRows[wbSelected];
    if(!wbConfirm||GetTickCount64()-wbConfirmAt>15000){wbConfirmAt=GetTickCount64();wbConfirm=true;wbNotice=L"Confirm "+wbAmount+L" CR to "+r.name+L" (click Send again)";return;}
    if(GetTickCount64()-wbConfirmAt<500)return;
    WbSend(L"peer "+wbKey+L" "+r.id+L" "+r.key+L" "+(wbFromBank?L"E":L"L")+L" "+(wbToBank?L"E":L"L")+L" "+wbAmount,true);
}
static bool WbNamed(void* p){return p&&strncmp(reinterpret_cast<const char*>(p)+0x18,"WB4_",4)==0;}
static void WbVisible(void* p,bool visible){if(p)ControlOp(p,1,visible?0:1,0);}
// The left inventory is a linked NN window, not always a direct child of
// NN_Dealer. Walk both live trees; restore only matching current objects.
static void WbWalk(void* parent,bool restore,unsigned depth,unsigned& budget){
    if(!parent||depth>6||!budget)return;
    for(void* p=Read<void*>(parent,0x0c);p&&budget;){
        if(Read<void*>(p,4)!=parent)break;
        --budget;void* next=Read<void*>(p,8);
        if(!WbNamed(p)&&p!=Read<void*>(wbRoot,0x974)){
            std::string name=LowerName(p);
            if(restore){
                for(const auto& h:wbHidden)if(h.p==p&&h.parent==parent&&h.name==name){
                    unsigned char f=Read<unsigned char>(p,0x6c);
                    WriteUi<unsigned char>(p,0x6c,(unsigned char)((f&~3)|(h.flags&3)));break;
                }
            }else{
                unsigned char f=Read<unsigned char>(p,0x6c);
                if(f&3){WbHidden h={p,parent,name,f};wbHidden.push_back(h);WriteUi<unsigned char>(p,0x6c,(unsigned char)(f&~3));}
            }
            WbWalk(p,restore,depth+1,budget);
        }
        if(next==p)break;p=next;
    }
}
static void WbTrees(void* root,bool restore){
    unsigned budget=1200;WbWalk(root,restore,0,budget);
    void* linked=Read<void*>(root,0x974);
    if(linked&&Read<uintptr_t>(linked,0)==inventoryTable&&Read<void*>(linked,0x360)==root)
        WbWalk(linked,restore,0,budget);
}
static void WbRestore(void* root){
    if(wbHidden.empty())return;
    if(root==wbRoot&&Root(root))WbTrees(root,true);
    wbHidden.clear();
}
static void WbHide(void* root){
    wbHidden.clear();WbTrees(root,false);
}
static void WbHideOwn(void* root){
    unsigned budget=512;for(void* p=Read<void*>(root,0x0c);p&&budget--;){
        if(Read<void*>(p,4)!=root)break;if(WbNamed(p))WbVisible(p,false);
        void* next=Read<void*>(p,8);if(next==p)break;p=next;
    }
}
static std::wstring WbMoney(std::wstring s){
    for(int i=(int)s.size()-3;i>0;i-=3)s.insert((size_t)i,L",");
    return s;
}
// Same NN_Dealer coordinate space as StoragePanel, using 800x600 as reference.
struct WbBox{int x,y,w,h;};
static const WbBox wbBoxes[]={
    {658,286,184,32},{144,286,184,32},{342,378,78,23},{466,378,78,23},
    {144,402,156,25},{144,356,182,28},{658,356,182,28},{404,413,190,28},
    {404,237,206,23},{404,265,206,23},{404,293,206,23},{404,321,206,23},{404,349,206,23},
    {86,240,50,24},{144,240,50,24},{202,240,50,24},
    {600,240,50,24},{658,240,50,24},{716,240,50,24},{658,402,156,25},
    {404,177,206,30}
};
static int WbHit(int x,int y,int w,int h){
    if(w<1||h<1)return -1;
    float px=(x-w*.5f)*600.f/h+400.f,py=y*600.f/h+26.f;
    for(int i=0;i<21;i++){auto b=wbBoxes[i];if(std::fabs(px-b.x)<=b.w*.5f&&std::fabs(py-b.y)<=b.h*.5f)return i;}
    return -1;
}
static void WbLabel(void* root,const char* name,int x,int y,int width,const std::wstring& text,bool large=false){
    void* p=Child(root,name);
    if(!p){
        Vec pos={(x-400.f-width*.5f)/341.f+.64f,(224.f-y)/341.f,-1.f};
        if(root==flyRoot)pos=Vec{(x-400.f-width*.5f)/780.f,(326.f-y)/780.f+.012f,-.999f};
        p=reinterpret_cast<TextFactory>(0x5a0e30)(root,name,large?"ButtonText":"ItemName",pos,nullptr,width/(root==flyRoot?780.f:341.f),.045f,large?1.15f:1.f,0,1,0,true);
    }
    if(!p||Read<void*>(p,4)!=root||!SetText(p,text.c_str()))throw 1;
    WbVisible(p,true);
}
static void WbButton(void* root,int i,const std::wstring& text,int hover,bool selected=false){
    auto b=wbBoxes[i];char name[32],label[32];
    sprintf_s(name,"WB4_btn%d",i);sprintf_s(label,"WB4_txt%d",i);
    void* p=Child(root,name);
    if(!p){
        using Wire=void*(__thiscall*)(void*,const char*,const char*,const Vec&,const Vec&,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned);
        Vec pos={(b.x-405.f)/341.f+.652f,(214.f-b.y)/341.f,-1.f},size={b.w/682.f,b.h/682.f,0};
        if(root==flyRoot){pos=Vec{(b.x-400.f)/780.f,(326.f-b.y)/780.f,-1.f};size=Vec{b.w/1560.f,b.h/1560.f,0};}
        p=reinterpret_cast<Wire>(0x5a1950)(root,name,nullptr,pos,size,0,0,0,0,0,0);
    }
    if(!p||Read<void*>(p,4)!=root)throw 1;
    WbVisible(p,true);
    WriteUi<unsigned char>(p,0x35c,(Read<unsigned char>(p,0x35c)&~2u)|(hover==i?2u:0u));
    WriteUi<unsigned>(p,0x378,0xff65d9ffu);
    WriteUi<unsigned char>(p,0x37c,selected&&hover!=i?1:0);
    WbLabel(root,label,b.x,b.y,b.w-6,text,i<2||i==7||i==20);
}
static bool wbExit=false;
static int wbPressed=-1;
static bool wbHeld=false;
static void WbClick(int i){
    if(i==19){if(!wbPending||!wbAction)wbExit=true;return;}
    if(wbPending||wbUncertain)return;
    if(i==0||i==1){WbOwn(i==1);return;}
    if(i==7){WbPeer();return;}
    wbConfirm=false;
    if(i==2&&wbPage>0)WbPage(wbPage-1);
    else if(i==3&&wbMore)WbPage(wbPage+1);
    else if(i==4)WbPage(wbPage);
    else if(i==5)wbFromBank=!wbFromBank;
    else if(i==6)wbToBank=!wbToBank;
    else if(i>=8&&i<13&&i-8<(int)wbRows.size())wbSelected=i-8;
    else if(i>=13&&i<=18&&wbValid){
        unsigned long long local,bank;
        if(!WbNum(wbLocal,local)||!WbNum(wbExtended,bank)||local>2147483647ULL)return;
        auto cap=i<16?(std::min)(local,bank>9223372036854775807ULL?0ULL:9223372036854775807ULL-bank):(std::min)(bank,2147483647ULL-local);
        wbAmount=std::to_wstring(cap/((i-13)%3==0?4:(i-13)%3==1?2:1));
    }else if(i==20)wbAmount.clear();
}
static void WbPaint(void* root){
    if(root!=flyRoot)WbHide(root);WbHideOwn(root);
    const auto state=reinterpret_cast<const volatile int*>(0x616840);
    const auto size=reinterpret_cast<const volatile int*>(0x610850);
    bool fg=OwnForeground(),down=fg&&(*reinterpret_cast<const volatile unsigned*>(0x616850)&1u);
    int hover=fg?WbHit(state[0],state[1],size[0],size[1]):-1;
    if(down&&!wbHeld)wbPressed=hover;
    if(!down&&wbHeld){int old=wbPressed;wbPressed=-1;if(old>=0&&old==hover)WbClick(old);}
    wbHeld=down;
    WbLabel(root,"WB4_localTitle",144,155,211,L"LOCAL WALLET",true);
    WbLabel(root,"WB4_extTitle",658,155,211,L"EXTENDED WALLET",true);
    WbLabel(root,"WB4_local",144,191,220,WbMoney(wbLocal)+L" CR",true);
    WbLabel(root,"WB4_ext",658,191,225,WbMoney(wbExtended)+L" CR",wbExtended.size()<16);
    WbLabel(root,"WB4_localLimit",144,214,212,L"Limit   2,147,483,647");
    WbLabel(root,"WB4_extLimit",658,214,215,L"Available to withdraw");
    for(int i=13;i<=18;i++)WbButton(root,i,(i-13)%3==0?L"25%":(i-13)%3==1?L"50%":L"MAX",hover);
    WbButton(root,1,L"TO EXTENDED   >>",hover);
    WbButton(root,0,L"<<   TO LOCAL",hover);
    WbLabel(root,"WB4_from",144,328,211,L"Send to pilot from");
    WbLabel(root,"WB4_to",658,328,211,L"Credit pilot to");
    WbButton(root,5,wbFromBank?L"EXTENDED   v":L"LOCAL   v",hover);
    WbButton(root,6,wbToBank?L"EXTENDED   v":L"LOCAL   v",hover);
    WbButton(root,4,L"REFRESH",hover);
    WbButton(root,19,L"CLOSE    F9",hover);
    WbLabel(root,"WB4_amount",404,145,212,L"AMOUNT   /   CR",true);
    WbButton(root,20,wbAmount.empty()?L"_":wbAmount+L"_",hover);
    WbLabel(root,"WB4_pilots",404,209,205,L"ONLINE PILOTS    /    "+std::to_wstring(wbPage+1));
    if(wbRows.empty())WbLabel(root,"WB4_empty",404,287,202,wbPending?L"Loading...":L"No other pilots online");
    for(int i=0;i<(int)wbRows.size();i++)WbButton(root,8+i,Short(wbRows[i].name,25),hover,i==wbSelected);
    WbButton(root,2,L"PREV",hover);WbButton(root,3,L"NEXT",hover);
    WbButton(root,7,wbConfirm?L"CONFIRM SEND":L"SEND TO PILOT",hover);
    WbLabel(root,"WB4_status",402,466,650,Short(wbNotice,82));
    WbLabel(root,"WB4_log",402,494,620,L"RECENT TRANSFERS    /    UTC",true);
    if(wbHistory.empty())WbLabel(root,"WB4_nolog",402,542,620,L"No confirmed transfers");
    for(int i=0;i<(int)wbHistory.size();i++){
        char name[32];sprintf_s(name,"WB4_log%d",i);WbLabel(root,name,402,521+23*i,650,Short(wbHistory[i],78));
    }
}
static bool WbMessage(MSG* m){
    if(!wbActive||!OwnForeground())return false;
    if(m->message==WM_KEYDOWN&&m->wParam==VK_ESCAPE){WbClick(19);return true;}
    if(m->message==WM_MOUSEWHEEL){int delta=(short)HIWORD(m->wParam);if(delta>0&&wbPage>0)WbPage(wbPage-1);else if(delta<0&&wbMore)WbPage(wbPage+1);return true;}
    if(m->message==WM_CHAR){
        if(!wbPending&&!wbUncertain){
            wchar_t c=(wchar_t)m->wParam;if(c>=L'0'&&c<=L'9'&&wbAmount.size()<19){wbAmount+=c;wbConfirm=false;}
            else if(c==8&&!wbAmount.empty()){wbAmount.pop_back();wbConfirm=false;}
        }return true;
    }
    if(m->message==WM_KEYDOWN){
        const auto key=m->wParam;
        if(key==VK_F8||key==VK_F10)return true;
        if(key==VK_RETURN||key=='L'||key=='E'||key=='S'||key=='D'||key=='R'||key==VK_UP||key==VK_DOWN||key==VK_PRIOR||key==VK_NEXT){
            if(!wbPending&&!wbUncertain&&!(m->lParam&(1ul<<30))){
                if(key=='L')WbOwn(false);else if(key=='E')WbOwn(true);
                else if(key=='S'){wbFromBank=!wbFromBank;wbConfirm=false;}
                else if(key=='D'){wbToBank=!wbToBank;wbConfirm=false;}
                else if(key=='R')WbPage(wbPage);
                else if(key==VK_RETURN)WbPeer();
                else if(key==VK_PRIOR&&wbPage>0)WbPage(wbPage-1);
                else if(key==VK_NEXT&&wbMore)WbPage(wbPage+1);
                else if(key==VK_UP||key==VK_DOWN){
                    if(!wbRows.empty()){wbSelected=(std::max)(0,(std::min)((int)wbRows.size()-1,wbSelected+(key==VK_UP?-1:1)));wbConfirm=false;}
                }
            }
            return true;
        }
    }
    return false;
}
static void WbAuditEvent(void* self,int op,unsigned sender){
    if(GetTickCount64()>wbAuditUntil||wbAuditEvents>=100||!(op==0x1a||op==0x26||op==0x3e||op==0x45))return;
    ++wbAuditEvents;
    char line[160]={};char name[65]={};
    unsigned budget=512;for(void* p=Read<void*>(self,0x0c);p&&budget;--budget){
        if(Read<void*>(p,4)!=self)break;
        if(sender==(unsigned)p){strncpy_s(name,LowerName(p).c_str(),_TRUNCATE);break;}
        void* next=Read<void*>(p,8);if(next==p)break;p=next;
    }
    sprintf_s(line,"UIAUDIT event op=%02x control=%s (text/value omitted)",op,name[0]?name:"unknown");Log(line);
}
static bool WbEvent(void* self,int op,unsigned sender,unsigned value){
    if(self==wbRoot&&wbAuditUntil)WbAuditEvent(self,op,sender);
    if(!wbActive||self!=wbRoot)return false;
    if(!Root(self)||!(Read<unsigned char>(self,0x6c)&1)||Read<unsigned>(self,0x978)!=1)return true;
    // Mouse handling is performed once on release in WbPaint.
    return true;
}
// Read-only live catalog. Names and widget vtables are useful; do not dump
// widget text, input buffers, player identity, network or transaction data.
static void WbAuditOne(const char* scope,void* p,unsigned depth,unsigned field=0){
    if(!p)return;
    const auto type=Read<uintptr_t>(p,0);
    const char* kind=type==textTable?"text":type==buttonTable?"button":type==dealerTable?"dealer":type==inventoryTable?"inventory":"unidentified";
    std::string name=LowerName(p);
    Vec v=Read<Vec>(p,0xa8);
    char line[300]={};
    sprintf_s(line,"UIAUDIT scope=%s depth=%u field=%03x name=%s class=%s vtable=%08x flags=%02x raw_a8=(%.5f,%.5f,%.5f)",scope,depth,field,name.c_str(),kind,(unsigned)type,Read<unsigned char>(p,0x6c),v.x,v.y,v.z);
    Log(line);
}
static void WbAuditTree(const char* scope,void* p,unsigned depth,unsigned& budget){
    if(!p||!budget||depth>7)return;
    --budget;WbAuditOne(scope,p,depth);
    void* c=Read<void*>(p,0x0c);
    for(unsigned i=0;c&&budget&&i<256;i++){
        if(Read<void*>(c,4)!=p)break;
        WbAuditTree(scope,c,depth+1,budget);
        void* next=Read<void*>(c,8);if(next==c)break;c=next;
    }
}
static void WbAuditCapture(void* root){
    char line[200]={};RECT rc={};GetClientRect(GetForegroundWindow(),&rc);
    sprintf_s(line,"=== UIAUDIT v0.4.2 F10 wallet=%u client=%ldx%ld mode=%u ===",wbActive?1:0,rc.right-rc.left,rc.bottom-rc.top,Read<unsigned>(root,0x978));Log(line);
    unsigned budget=700;WbAuditTree("dealer",root,0,budget);
    const unsigned fields[]={0x3d0,0x4d8,0x9a0,0x9a4,0x9a8,0x9ac,0x9b0,0x9b4,0x9b8,0x9bc,0x9c0,0x9c4,0x9c8,0x9cc,0x9d0,0x9d4,0x9d8};
    for(unsigned off:fields)WbAuditOne("dealer-field",Read<void*>(root,off),1,off);
    void* linked=Read<void*>(root,0x974);
    if(linked&&Read<uintptr_t>(linked,0)==inventoryTable&&Read<void*>(linked,0x360)==root){
        budget=700;WbAuditTree("linked-inventory",linked,0,budget);
        WbAuditOne("inventory-field",Read<void*>(linked,0x3d0),1,0x3d0);
    }
    Log("=== UIAUDIT END ===");
    wbAuditUntil=GetTickCount64()+30000;wbAuditEvents=0;
}
static void WbAuditProtected(void* root){
    __try{WbAuditCapture(root);}
    __except(EXCEPTION_EXECUTE_HANDLER){Log("UIAUDIT stopped at unreadable control; wallet unaffected.");}
}
static bool WbPre(void* self){
    if(flyRoot||wbFault||!Root(self))return false;
    unsigned b=*reinterpret_cast<const unsigned*>(0x66873c);
    if(wbRoot!=self||wbBase!=b){if(wbPending&&wbAction)wbUncertain=true;WbCloseRequest();wbHidden.clear();wbRoot=self;wbBase=b;wbActive=false;wbValid=false;wbEdge.Reset();wbAuditEdge.Reset();wbAuditUntil=0;}
    WbRestore(self);
    if(!(Read<unsigned char>(self,0x6c)&1)||Read<unsigned>(self,0x978)!=1){
        if(wbActive){WbHideOwn(self);wbActive=false;wbValid=false;if(wbPending&&wbAction)wbUncertain=true;WbCloseRequest();}
        return false;
    }
    AttachTransferKeyHook();transferKeyArmed=true;
    if(wbAuditEdge.Poll(OwnForeground(),(GetAsyncKeyState(VK_F10)&0x8000)!=0,GetTickCount64()))WbAuditProtected(self);
    if(wbExit||wbEdge.Poll(OwnForeground(),(GetAsyncKeyState(VK_F9)&0x8000)!=0,GetTickCount64())){
        wbExit=false;
        if(wbActive){if(!wbPending||!wbAction){wbActive=false;stockView.Restart();cargoView.Restart();DropOffer();transferInput.Reset();WbHideOwn(self);WbCloseRequest();wbValid=false;Log("Wallet F9 closed; stock controls restored.");}}
        else if(!busyRequest||!actionRequest){
            if(busyRequest&&!actionRequest){CloseRequest();if(pageRequest)RetryView();pageRequest=false;}
            RestoreTransferWelcome(self);HideBinControls(self);binOpen=false;binPage=0;DropOffer();transferInput.Reset();
            wbHistory.clear();wbRefresh=false;wbLocal=wbExtended=L"-";wbPressed=-1;wbHeld=true;wbFromBank=false;wbToBank=true;
            wbPaintLogged=false;
            Log("Pilot Bank 0.5 F9 open.");
            wbActive=true;wbAmount.clear();wbRows.clear();wbPage=0;wbSelected=-1;wbConfirm=false;
            if(!wbUncertain)WbPage(0);else wbNotice=L"Previous transfer uncertain; contact administrator";
        }
    }
    if(wbActive){WbProcess();return true;}
    return false;
}
static bool WbOwnsLeft(void* self){return !flyRoot&&wbActive&&wbRoot&&self&&Read<void*>(self,0x360)==wbRoot&&self==Read<void*>(wbRoot,0x974);}
static bool WbTest(){
    unsigned long long n=0;
    for(int i=0;i<21;i++){
        const auto& b=wbBoxes[i];
        if(WbHit(b.x,b.y-26,800,600)!=i||WbHit(2*b.x,2*(b.y-26),1600,1200)!=i)return false;
    }
    if(WbMoney(L"1234567890")!=L"1,234,567,890")return false;
    return WbNum(L"18446744073709551615",n)&&n==~0ULL&&!WbNum(L"18446744073709551616",n)&&!WbNum(L"-1",n)&&!WbNum(L"",n)&&WbHex(L"0123456789abcdef0123456789abcdef",32);
}

#include "Flight.inc"
