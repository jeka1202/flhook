// Independent NN control, owned and driven by the game UI thread.
static bool flyInstalled=false,flyFailed=false;
static TransferInputEdge flyEdge;
static unsigned flyBase=0;
static void* FlyFind(const char* name){
    return reinterpret_cast<void*(__cdecl*)(const char*)>(0x59da10)(name);
}
static bool FlyOwned(){
    return flyRoot&&FlyFind("WB5_Flight")==flyRoot&&Read<uintptr_t>(flyRoot,0)==0x5e4d7c&&!Read<void*>(flyRoot,4);
}
static void FlyClose(){
    if(wbPending&&wbAction)wbUncertain=true;
    WbCloseRequest();wbActive=false;wbExit=false;wbRefresh=false;wbValid=false;wbConfirm=false;
    transferKeyArmed=false;wbEdge.Reset();
    void* p=FlyOwned()?flyRoot:nullptr;flyRoot=nullptr;
    if(p){
        WriteUi<unsigned char>(p,0x6c,Read<unsigned char>(p,0x6c)&~3);
        reinterpret_cast<void(__cdecl*)(void*)>(0x43d2a0)(p);
    }
}
static void FlyOpen(){
    if(FlyFind("WB5_Flight")||wbActive||wbPending)return;
    using Create=void*(__cdecl*)(const char*,const char*,void*,const void*);
    using InitPanel=void(__thiscall*)(void*,const char*,const Vec&,const char*,const Vec&,int,int,int,int,int,int,int,int,int,int,const Vec&);
    flyRoot=reinterpret_cast<Create>(0x59db20)("WB5_Flight","StaticControl",nullptr,nullptr);
    if(!FlyOwned()){flyRoot=nullptr;Log("F9 flight root unavailable");return;}
    Vec pos={0,0,-1.7f},zero={0,0,0};
    reinterpret_cast<InitPanel>(0x588540)(flyRoot,"Interface\\NeuroNet\\errorexplanation.cmp",pos,nullptr,zero,0,0,0,1,0,0,1,0,0,0,zero);
    reinterpret_cast<void(__thiscall*)(void*,const Vec&)>(0x5896b0)(flyRoot,zero);
    // Scale only the backdrop model; children use the independent root's coordinates.
    struct Matrix {float axes[9],translation[3];};
    auto slot=*reinterpret_cast<void***>(0x5c6d90);
    void* engine=slot?*slot:nullptr;
    int model=Read<int>(flyRoot,0x84);
    if(engine&&model>=0){
        auto vt=Read<uintptr_t*>(engine,0);
        if(vt&&vt[40]&&vt[39]&&vt[27]){
            auto src=reinterpret_cast<const Matrix*(__stdcall*)(void*,int)>(vt[40])(engine,model);
            if(src){
                Matrix m=*src;
                for(int i=0;i<3;i++){m.axes[i]*=1.29f;m.axes[i+3]*=2.32f;}
                m.translation[1]-=.026f;
                reinterpret_cast<void(__stdcall*)(void*,int,const Matrix*)>(vt[39])(engine,model,&m);
                reinterpret_cast<void(__stdcall*)(void*,int,int,int)>(vt[27])(engine,model,0,0);
            }
        }
    }
    WriteUi<unsigned char>(flyRoot,0x6c,Read<unsigned char>(flyRoot,0x6c)|3);
    AttachTransferKeyHook();transferKeyArmed=true;
    flyBase=*reinterpret_cast<const unsigned*>(0x66873c);
    wbActive=true;wbExit=false;wbRefresh=false;wbConfirm=false;wbFromBank=true;wbToBank=true;
    wbPage=0;wbSelected=wbPressed=-1;wbHeld=true;wbValid=false;
    wbLocal=wbExtended=L"-";wbRows.clear();wbHistory.clear();wbAmount.clear();
    if(!wbUncertain)WbPage(0);else wbNotice=L"Previous transfer uncertain; contact administrator";
    Log("Wallet 0.7 independent panel open");
}
static void FlyUpdate(){
    const unsigned current=*reinterpret_cast<const unsigned*>(0x66873c);
    bool pressed=flyEdge.Poll(OwnForeground(),(GetAsyncKeyState(VK_F9)&0x8000)!=0,GetTickCount64());
    if(!flyRoot&&!pressed)return;
    if(!(*reinterpret_cast<void**>(0x67ecac)) || (flyRoot&&current!=flyBase)){
        if(flyRoot)FlyClose();return;
    }
    if(!flyRoot){
        if(!FlyFind("NN_MainButton")&&!current)return;
        if(busyRequest&&actionRequest){Log("F9 deferred: warehouse transaction pending");return;}
        wbRoot=nullptr;wbHidden.clear();
    }
    if(!flyRoot){FlyOpen();if(!flyRoot)return;}
    else if(!FlyOwned()||wbExit||(pressed&&!(wbPending&&wbAction))){FlyClose();return;}
    transferKeyArmed=true;WbProcess();WbPaint(flyRoot);
}
static void __cdecl FlyFrame(double dt){
    __try{if(!flyFailed)FlyUpdate();}
    __except(EXCEPTION_EXECUTE_HANDLER){
        flyFailed=true;Log("Wallet flight UI fault; flight panel disabled");
        __try{if(flyRoot)FlyClose();}__except(EXCEPTION_EXECUTE_HANDLER){flyRoot=nullptr;wbActive=false;}
    }
    reinterpret_cast<void(__cdecl*)(double)>(0x59e080)(dt);
}
bool Match(uintptr_t,const unsigned char*,size_t);
static bool FlySupported(){
    static const unsigned char sFind[]={0x53,0x56,0x8b,0x35,0xe8,0xdb,0x67,0x00,0x85,0xf6,0x57,0x74};
    static const unsigned char sCreate[]={0x53,0x55,0x8b,0x6c,0x24,0x10,0x33,0xdb,0x56,0x33,0xc0,0x3b};
    static const unsigned char sStatic[]={0x8b,0x44,0x24,0x04,0x83,0xec,0x3c,0x53,0x55,0x56,0x33,0xdb};
    static const unsigned char sPos[]={0x83,0xec,0x18,0x53,0x56,0x8b,0xf1,0x57,0x8b,0x7c,0x24,0x28};
    static const unsigned char sText[]={0x8b,0x44,0x24,0x04,0x56,0x6a,0x00,0x51,0x68,0xfc,0x73,0x5d};
    static const unsigned char sButton[]={0x8b,0x44,0x24,0x04,0x56,0x6a,0x00,0x51,0x68,0x64,0x5f,0x5e};
    static const unsigned char sDestroy[]={0x57,0x8b,0x7c,0x24,0x08,0x85,0xff,0x74,0x2a,0x8b,0x47,0x0c};
    static const unsigned char sTick[]={0xd9,0x05,0xe8,0xdc,0x67,0x00,0xdc,0x44,0x24,0x04,0xd8,0x15};

    return Match(0x59da10,sFind,sizeof sFind)&&Match(0x59db20,sCreate,sizeof sCreate)&&
        Match(0x588540,sStatic,sizeof sStatic)&&Match(0x5896b0,sPos,sizeof sPos)&&
        Match(0x5a0e30,sText,sizeof sText)&&Match(0x5a1950,sButton,sizeof sButton)&&
        Match(0x43d2a0,sDestroy,sizeof sDestroy)&&Match(0x59e080,sTick,sizeof sTick)&&
        *reinterpret_cast<uintptr_t*>(0x5e4d7c+0xa8)==0x589050;
}
