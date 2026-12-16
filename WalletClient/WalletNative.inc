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
// The left inventory is a linked NN window, not always a direct child of
// NN_Dealer. Walk both live trees; restore only matching current objects.
static void WbWalk(void* parent,bool restore,unsigned depth,unsigned& budget){
    if(!parent||depth>6||!budget)return;
    for(void* p=Read<void*>(parent,0x0c);p&&budget;){
        if(Read<void*>(p,4)!=parent)break;
        --budget;void* next=Read<void*>(p,8);
        if(!WbNamed(p)){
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
// Both control factories use the same origin; text is additionally centered
// inside its width. Verified against the two 800x600 live screenshots.
// Reference coordinates preserve relative spacing on the same aspect ratio.
static float WbTextX(float center,float width){return (center-182.0f-166.5f*width)/333.0f;}
static float WbButtonX(float center){return (center-182.0f)/333.0f;}
static float WbY(float y){return (220.0f-y)/333.0f;}
static void WbLabel(void* root,const char* name,float center,float y,float pxWidth,const std::wstring& value){
    float w=pxWidth/333.0f;WbText(root,name,WbTextX(center,w),WbY(y),w,value);
}
static void WbChoice(void* root,const char* b,const char* t,float bx,float tx,float y,const std::wstring& label,float pxWidth=170){
    WbButton(root,b,WbButtonX(bx),WbY(y));WbLabel(root,t,tx,y,pxWidth,label);
}
static void WbPaint(void* root){
    WbHide(root);
    // All controls stay above y=530, leaving the lower status area unclipped.
    WbLabel(root,"WB4_title",145,152,214,L"WALLET.NET");
    WbLabel(root,"WB4_locallabel",145,182,210,L"Local Wallet");
    WbLabel(root,"WB4_local",145,205,220,wbLocal+L" CR");
    WbLabel(root,"WB4_banklabel",145,234,210,L"Extended Wallet");
    WbLabel(root,"WB4_bank",145,257,220,wbExtended+L" CR");
    WbLabel(root,"WB4_amountlabel",145,290,210,L"Amount (type digits)");
    WbLabel(root,"WB4_amount",145,313,220,wbAmount+L"_");
    WbChoice(root,"WB4_toL","WB4_toLt",48,151,354,L"[L] To Local",165);
    WbChoice(root,"WB4_toE","WB4_toEt",48,151,390,L"[E] To Extended",165);
    WbLabel(root,"WB4_pilots",405,152,205,L"Online pilots | Page "+std::to_wstring(wbPage+1));
    for(int i=0;i<5;i++){
        char b[32],t[32];sprintf_s(b,"WB4_p%d",i);sprintf_s(t,"WB4_pt%d",i);
        std::wstring label=i<(int)wbRows.size()?(i==wbSelected?L"> ":L"  ")+Short(wbRows[i].name,24):L"";
        WbChoice(root,b,t,309,410,192+i*35.0f,label,195);
        WbVisible(Child(root,b),i<(int)wbRows.size());
    }
    WbChoice(root,"WB4_prev","WB4_prevt",312,350,386,L"Prev",70);
    WbChoice(root,"WB4_next","WB4_nextt",443,485,386,L"Next",70);
    WbLabel(root,"WB4_peertitle",658,152,210,L"Transfer to pilot");
    WbChoice(root,"WB4_src","WB4_srct",563,667,196,wbFromBank?L"[S] From: Extended":L"[S] From: Local",184);
    WbChoice(root,"WB4_dst","WB4_dstt",563,667,235,wbToBank?L"[D] To: Extended":L"[D] To: Local",184);
    WbChoice(root,"WB4_send","WB4_sendt",563,667,286,wbConfirm?L"[Enter] CONFIRM":L"[Enter] Send",184);
    WbChoice(root,"WB4_reload","WB4_reloadt",563,667,335,L"[R] Refresh",184);
    WbLabel(root,"WB4_closehint",658,386,210,L"F9 - Close");
    WbLabel(root,"WB4_notice",400,482,650,Short(wbNotice,80));
    WbLabel(root,"WB4_keys",400,521,650,L"Up / Down: pilot    PgUp / PgDn: page");
    if(!wbPaintLogged){wbPaintLogged=true;Log("Wallet v0.4.1 native layout rendered; linked inventory suppressed.");}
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
    if(wbFault||!Root(self))return false;
    unsigned b=*reinterpret_cast<const unsigned*>(0x66873c);
    if(wbRoot!=self||wbBase!=b){if(wbPending&&wbAction)wbUncertain=true;WbCloseRequest();wbHidden.clear();wbRoot=self;wbBase=b;wbActive=false;wbValid=false;wbEdge.Reset();wbAuditEdge.Reset();wbAuditUntil=0;}
    WbRestore(self);
    if(!(Read<unsigned char>(self,0x6c)&1)||Read<unsigned>(self,0x978)!=1){
        if(wbActive){WbHideOwn(self);wbActive=false;wbValid=false;if(wbPending&&wbAction)wbUncertain=true;WbCloseRequest();}
        return false;
    }
    AttachTransferKeyHook();transferKeyArmed=true;
    if(wbAuditEdge.Poll(OwnForeground(),(GetAsyncKeyState(VK_F10)&0x8000)!=0,GetTickCount64()))WbAuditProtected(self);
    if(wbEdge.Poll(OwnForeground(),(GetAsyncKeyState(VK_F9)&0x8000)!=0,GetTickCount64())){
        if(wbActive){if(!wbPending||!wbAction){wbActive=false;WbHideOwn(self);WbCloseRequest();wbValid=false;Log("Wallet F9 closed; stock controls restored.");}}
        else if(!busyRequest||!actionRequest){
            if(busyRequest&&!actionRequest){CloseRequest();if(pageRequest)RetryView();pageRequest=false;}
            RestoreTransferWelcome(self);wbPaintLogged=false;
            Log("Wallet v0.4.1 F9 open.");
            wbActive=true;wbAmount.clear();wbRows.clear();wbPage=0;wbSelected=-1;wbConfirm=false;
            if(!wbUncertain)WbPage(0);else wbNotice=L"Previous transfer uncertain; contact administrator";
        }
    }
    if(wbActive){WbProcess();return true;}
    return false;
}
static bool WbOwnsLeft(void* self){return wbActive&&wbRoot&&self&&Read<void*>(self,0x360)==wbRoot&&self==Read<void*>(wbRoot,0x974);}
static bool WbTest(){
    unsigned long long n=0;
    return WbNum(L"18446744073709551615",n)&&n==~0ULL&&!WbNum(L"18446744073709551616",n)&&!WbNum(L"-1",n)&&!WbNum(L"",n)&&WbHex(L"0123456789abcdef0123456789abcdef",32);
}
