// Wallet.NET native dealer panel. Compiled into a compatibility build of
// FLClientWarehouse, with a single shared receive hook and game-thread input.
static SRWLOCK wbLock=SRWLOCK_INIT;
struct WbGuard{WbGuard(){AcquireSRWLockExclusive(&wbLock);}~WbGuard(){ReleaseSRWLockExclusive(&wbLock);}};
struct WbPilot{std::wstring id,key,name;};
static std::wstring wbWaiting,wbRequest,wbKey,wbLocal=L"-",wbExtended=L"-",wbAmount,wbNotice=L"F9 to close";
static std::vector<std::wstring> wbInbox;
static std::vector<WbPilot> wbRows,wbStaged;
static bool wbActive=false,wbFault=false,wbPending=false,wbAction=false,wbValid=false,wbMore=false,wbLocked=false,wbBegin=false,wbUncertain=false;
static bool wbFromBank=false,wbToBank=true,wbConfirm=false,wbRefresh=false;
static int wbPage=0,wbSelected=-1,wbCount=0;
static ULONGLONG wbAt=0,wbRefreshAt=0,wbConfirmAt=0,wbClickAt=0;
static void* wbRoot=nullptr;
static unsigned wbBase=0;
static TransferInputEdge wbEdge;
struct WbHidden{void* p;unsigned char flags;};
static std::vector<WbHidden> wbHidden;
static bool WbHex(const std::wstring& s,size_t n){if(s.size()!=n)return false;for(auto c:s)if(!((c>=L'0'&&c<=L'9')||(c>=L'a'&&c<=L'f')))return false;return true;}
static bool WbNum(const std::wstring& s,unsigned long long& n){
    n=0;if(s.empty()||s.size()>20)return false;
    for(auto c:s){if(c<L'0'||c>L'9'||n>(~0ULL-(c-L'0'))/10)return false;n=n*10+(c-L'0');}return true;
}
static bool WbConsumeText(const std::wstring& s){
    if(s.size()<38||s.compare(0,4,L"WB4|")||s[36]!=L'|')return false;
    WbGuard g;if(wbWaiting.empty()||s.compare(4,32,wbWaiting)!=0)return false;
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
            wbKey=a[5];wbLocal=a[3];wbExtended=a[4];wbLocked=a[6]==L"1";wbMore=a[8]==L"1";wbCount=(int)count;wbStaged.clear();wbBegin=true;continue;
        }
        if(a[2]==L"ROW"&&a.size()==6&&wbBegin&&WbNum(a[3],id)&&id>=1&&id<=249&&WbHex(a[4],64)&&wbStaged.size()<(size_t)wbCount){
            bool duplicate=false;for(const auto& r:wbStaged)if(r.id==a[3]||r.key==a[4])duplicate=true;
            if(!duplicate){WbPilot r;r.id=a[3];r.key=a[4];r.name=Short(Decode(a[5]),40);wbStaged.push_back(r);}continue;
        }
        if(a[2]==L"END"&&a.size()==4&&wbBegin&&WbNum(a[3],count)&&count==(unsigned)wbCount&&wbStaged.size()==count){
            wbRows=wbStaged;wbValid=true;wbNotice=wbLocked?L"Wallet locked - contact administrator":L"Type amount; select destination or pilot";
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
    if(!wbConfirm){wbConfirmAt=GetTickCount64();wbConfirm=true;wbNotice=L"Confirm "+wbAmount+L" CR to "+r.name+L" (click Send again)";return;}
    if(GetTickCount64()-wbConfirmAt<500)return;
    WbSend(L"peer "+wbKey+L" "+r.id+L" "+r.key+L" "+(wbFromBank?L"E":L"L")+L" "+(wbToBank?L"E":L"L")+L" "+wbAmount,true);
}
static bool WbNamed(void* p){return p&&strncmp(reinterpret_cast<const char*>(p)+0x18,"WB4_",4)==0;}
static void WbVisible(void* p,bool visible){if(p)ControlOp(p,1,visible?0:1,0);}
static void WbRestore(void* root){
    if(root!=wbRoot){wbHidden.clear();return;}
    unsigned budget=512;for(void* p=Read<void*>(root,0x0c);p&&budget--;){
        if(Read<void*>(p,4)!=root)break;
        for(const auto& h:wbHidden)if(h.p==p){unsigned char f=Read<unsigned char>(p,0x6c);WriteUi<unsigned char>(p,0x6c,(unsigned char)((f&~3)|(h.flags&3)));break;}
        void* next=Read<void*>(p,8);if(next==p)break;p=next;
    }
    wbHidden.clear();
}
static void WbHide(void* root){
    wbHidden.clear();unsigned budget=512;
    for(void* p=Read<void*>(root,0x0c);p&&budget--;){
        if(Read<void*>(p,4)!=root)break;
        if(!WbNamed(p)){unsigned char f=Read<unsigned char>(p,0x6c);WbHidden h={p,f};wbHidden.push_back(h);WriteUi<unsigned char>(p,0x6c,(unsigned char)(f&~3));}
        void* next=Read<void*>(p,8);if(next==p)break;p=next;
    }
}
static void WbHideOwn(void* root){
    unsigned budget=512;for(void* p=Read<void*>(root,0x0c);p&&budget--;){
        if(Read<void*>(p,4)!=root)break;if(WbNamed(p))WbVisible(p,false);
        void* next=Read<void*>(p,8);if(next==p)break;p=next;
    }
}
static void WbText(void* root,const char* name,float x,float y,float width,const std::wstring& value){
    void* p=Child(root,name);
    if(!p){Vec pos={x,y,-1.0f};p=reinterpret_cast<TextFactory>(0x5a0e30)(root,name,"ItemName",pos,nullptr,width,0.045f,1.0f,0,1,0,true);}
    if(!p||Read<void*>(p,4)!=root||!SetText(p,value.c_str()))throw 1;
    WbVisible(p,true);
}
static void WbButton(void* root,const char* name,float x,float y){
    void* p=Child(root,name);
    if(!p){Vec pos={x,y,-1.0f},size={0.07f,0.024f,0};
        p=reinterpret_cast<ButtonFactory>(0x5a0c90)(root,name,"Interface\\NeuroNet\\Inventory\\INV_buyarrow.3db",nullptr,"ui_select_item",nullptr,pos,nullptr,size,false,false,false,false,0,0,0);}
    if(!p||Read<uintptr_t>(p,0)!=buttonTable||Read<void*>(p,4)!=root)throw 2;WbVisible(p,true);
}
static void WbChoice(void* root,const char* b,const char* t,float x,float y,const std::wstring& label,float width=1.2f){
    WbButton(root,b,x,y);WbText(root,t,x+0.13f,y,width,label);
}
static void WbPaint(void* root){
    WbHide(root);
    WbText(root,"WB4_title",-1.60f,0.40f,2.7f,L"WALLET.NET  |  F9 CLOSE");
    WbText(root,"WB4_local",-1.60f,0.25f,3.0f,L"Local Wallet: "+wbLocal+L" CR");
    WbText(root,"WB4_bank",-1.60f,0.13f,3.0f,L"Extended Wallet: "+wbExtended+L" CR");
    WbText(root,"WB4_amount",-1.60f,-0.01f,3.0f,L"Amount [type digits]: "+wbAmount+L"_");
    WbChoice(root,"WB4_toL","WB4_toLt",-1.60f,-0.17f,L"To Local Wallet",1.35f);
    WbChoice(root,"WB4_toE","WB4_toEt",0.05f,-0.17f,L"To Extended Wallet",1.35f);
    WbText(root,"WB4_pilots",-1.60f,-0.34f,3.0f,L"Docked pilots  |  Page "+std::to_wstring(wbPage+1));
    for(int i=0;i<5;i++){
        char b[32],t[32];sprintf_s(b,"WB4_p%d",i);sprintf_s(t,"WB4_pt%d",i);
        std::wstring label=i<(int)wbRows.size()?(i==wbSelected?L"> ":L"  ")+wbRows[i].name:L"";
        WbChoice(root,b,t,-1.60f,-0.46f-i*.105f,label,2.5f);
        WbVisible(Child(root,b),i<(int)wbRows.size());
    }
    WbChoice(root,"WB4_prev","WB4_prevt",-1.60f,-1.03f,L"Prev",.45f);
    WbChoice(root,"WB4_next","WB4_nextt",-.88f,-1.03f,L"Next",.45f);
    WbChoice(root,"WB4_reload","WB4_reloadt",.20f,-1.03f,L"Refresh",.7f);
    WbChoice(root,"WB4_src","WB4_srct",-1.60f,-1.16f,wbFromBank?L"From: Extended":L"From: Local",1.25f);
    WbChoice(root,"WB4_dst","WB4_dstt",.05f,-1.16f,wbToBank?L"To: Extended":L"To: Local",1.25f);
    WbChoice(root,"WB4_send","WB4_sendt",-1.60f,-1.30f,wbConfirm?L"CONFIRM SEND":L"Send to selected pilot");
    WbText(root,"WB4_notice",-1.60f,-1.43f,3.15f,wbNotice);
}
static bool WbMessage(MSG* m){
    if(!wbActive||!OwnForeground())return false;
    if(m->message==WM_MOUSEWHEEL){int delta=(short)HIWORD(m->wParam);if(delta>0&&wbPage>0)WbPage(wbPage-1);else if(delta<0&&wbMore)WbPage(wbPage+1);return true;}
    if(m->message==WM_CHAR){
        if(!wbPending&&!wbUncertain){
            wchar_t c=(wchar_t)m->wParam;if(c>=L'0'&&c<=L'9'&&wbAmount.size()<20){wbAmount+=c;wbConfirm=false;}
            else if(c==8&&!wbAmount.empty()){wbAmount.pop_back();wbConfirm=false;}
        }return true;
    }
    if(m->message==WM_KEYDOWN&&(m->wParam==VK_F8||m->wParam==VK_RETURN))return true;
    return false;
}
static bool WbEvent(void* self,int op,unsigned sender,unsigned value){
    if(!wbActive||self!=wbRoot)return false;
    if(!Root(self)||!(Read<unsigned char>(self,0x6c)&1)||Read<unsigned>(self,0x978)!=1)return true;
    if((op==0x1a||op==0x26)&&sender){
        // Only compare against known current children; never dereference an
        // arbitrary event sender. Suppress all original trader actions.
        const char* names[]={"WB4_toL","WB4_toE","WB4_prev","WB4_next","WB4_reload","WB4_src","WB4_dst","WB4_send","WB4_p0","WB4_p1","WB4_p2","WB4_p3","WB4_p4"};
        for(int i=0;i<13;i++)if(sender==(unsigned)Child(self,names[i])){
            if(wbPending||wbUncertain)return true;
            ULONGLONG now=GetTickCount64();if(now-wbClickAt<250)return true;wbClickAt=now;
            if(i==0)WbOwn(false);else if(i==1)WbOwn(true);else if(i==2&&wbPage>0)WbPage(wbPage-1);
            else if(i==3&&wbMore)WbPage(wbPage+1);else if(i==4)WbPage(wbPage);
            else if(i==5){wbFromBank=!wbFromBank;wbConfirm=false;}else if(i==6){wbToBank=!wbToBank;wbConfirm=false;}
            else if(i==7)WbPeer();else if(i>=8&&i-8<(int)wbRows.size()){wbSelected=i-8;wbConfirm=false;}
            return true;
        }
    }
    return true;
}
static bool WbPre(void* self){
    if(wbFault||!Root(self))return false;
    unsigned b=*reinterpret_cast<const unsigned*>(0x66873c);
    if(wbRoot!=self||wbBase!=b){if(wbPending&&wbAction)wbUncertain=true;WbCloseRequest();wbHidden.clear();wbRoot=self;wbBase=b;wbActive=false;wbValid=false;wbEdge.Reset();}
    WbRestore(self);
    if(!(Read<unsigned char>(self,0x6c)&1)||Read<unsigned>(self,0x978)!=1){
        if(wbActive){WbHideOwn(self);wbActive=false;wbValid=false;if(wbPending&&wbAction)wbUncertain=true;WbCloseRequest();}
        return false;
    }
    AttachTransferKeyHook();transferKeyArmed=true;
    if(wbEdge.Poll(OwnForeground(),(GetAsyncKeyState(VK_F9)&0x8000)!=0,GetTickCount64())){
        if(wbActive){if(!wbPending||!wbAction){wbActive=false;WbHideOwn(self);WbCloseRequest();wbValid=false;}}
        else if(!busyRequest||!actionRequest){
            wbActive=true;wbAmount.clear();wbRows.clear();wbPage=0;wbSelected=-1;wbConfirm=false;
            if(!wbUncertain)WbPage(0);else wbNotice=L"Previous transfer uncertain; contact administrator";
        }
    }
    if(wbActive){WbProcess();return true;}
    return false;
}
static bool WbTest(){
    unsigned long long n=0;
    return WbNum(L"18446744073709551615",n)&&n==~0ULL&&!WbNum(L"18446744073709551616",n)&&!WbNum(L"-1",n)&&!WbNum(L"",n)&&WbHex(L"0123456789abcdef0123456789abcdef",32);
}
