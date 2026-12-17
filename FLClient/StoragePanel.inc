// Local offsets calibrated against NN_Dealer, 800x600. All controls belong
// to this dealer instance and are hidden whenever the original trade resumes.
static const wchar_t* BinName(unsigned n){
    return n<binNames.size()?binNames[n].c_str():L"?";
}
static std::wstring VolumeText(long long value){
    if(value<0)return L"--";
    std::wstring text=std::to_wstring(value/1000);
    if(value%1000){
        text+=L"."+std::to_wstring(1000+value%1000).substr(1);
        while(text.back()==L'0')text.pop_back();
    }
    return text;
}
static const char* binControls[]={"WH9_toggle","WH9_b0","WH9_b1","WH9_b2","WH9_b3","WH9_next","WH9_label","WH9_unit","WH9_total","WH9_free","WH9_t0","WH9_t1","WH9_t2","WH9_t3","WH9_more"};
static void HideBinControls(void* self){
    void* p=Read<void*>(self,0xc);
    for(unsigned i=0;p&&i<512&&Read<void*>(p,4)==self;++i){
        void* next=Read<void*>(p,8);
        if(!strncmp(reinterpret_cast<const char*>(p)+0x18,"WH9_",4))ControlOp(p,1,1,0);
        if(next==p)break;
        p=next;
    }
}
// Button and text origins differ by nine reference pixels vertically.
// Keep the menu and hit targets on one shared grid, including page navigation.
static constexpr float binWidth=152.f, binX=399.f;

static constexpr unsigned LabelIndex(unsigned id){return id?9+id:6;}
static_assert(BinY(5)+24.f<BinY(0)&&BinY(0)+12.f<440.f,"Menu must fit above the lower edge");
// Native WireStaticControl draws a pair of horizontal edges with mask 5.
// Overlap dark opaque strips inside the border. Create them once per button,
// before its caption. They share its visibility and are never input targets.
static void BinBacking(void* root,unsigned id,bool active){
    using StaticWire=void*(__thiscall*)(void*,const char*,const Vec&,const Vec&,unsigned,unsigned,unsigned,unsigned);
    const unsigned char signature[]={0x8b,0x44,0x24,0x04,0x56,0x6a,0x00,0x51,0x68,0x50,0x5f,0x5e,0};
    if(memcmp(reinterpret_cast<const void*>(0x5a0d60),signature,sizeof(signature)))return;
    Vec center={(binX-182.f)/333.f,(220.f-BinY(id))/333.f,-1.f};
    for(unsigned j=0;j<16;j++){
        char name[32];sprintf_s(name,"WH9_bg%u_%u",id,j);
        void* p=Child(root,name);
        if(!p){
            Vec half={(binWidth*.5f-1.f)/333.f,(.32f+j*.72f)/333.f,0};
            p=reinterpret_cast<StaticWire>(0x5a0d60)(root,name,center,half,0,0,0,5);
        }
        if(!p||Read<void*>(p,4)!=root)return;
        WriteUi<unsigned>(p,0x378,active?0xff154563u:0xff0c1732u);
        WriteUi<unsigned char>(p,0x37c,1);
        ControlOp(p,1,0,0);
        WriteUi<unsigned char>(p,0x6c,Read<unsigned char>(p,0x6c)&~1u);
    }
}
static void BinControl(void* root,unsigned id,float x,float y,float width,const std::wstring& label){
    const char* name=binControls[id];void* p=Child(root,name);
    Vec pos={(x-182.f)/333.f,(220.f-y)/333.f,-1.f};
    if(!p){
        if(id<6){
            using Wire=void*(__thiscall*)(void*,const char*,const char*,const Vec&,const Vec&,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned);
            Vec size={width/666.f,12.f/333.f,0};
            p=reinterpret_cast<Wire>(0x5a1950)(root,name,nullptr,pos,size,0,0,0,0,0,0);
        }else{
            pos.x-=width/666.f;
            p=reinterpret_cast<TextFactory>(0x5a0e30)(root,name,"ItemName",pos,nullptr,width/333.f,.045f,1.f,0,1,0,true);
        }
    }
    if(!p||Read<void*>(p,4)!=root)return;
    if(id>=6&&!SetText(p,label.c_str()))return;
    ControlOp(p,1,0,0);
    if(id>=6)WriteUi<unsigned char>(p,0x6c,Read<unsigned char>(p,0x6c)&~1u);
}
static void MenuButton(void* root,unsigned id,const std::wstring& text,bool active=false){
    BinBacking(root,id,active);
    BinControl(root,id,binX,BinY(id),binWidth,L"");
    BinControl(root,LabelIndex(id),binX,BinY(id)-9.f,binWidth-4.f,text);
}
// Temporarily suppress only the stock central transaction controls.
static const unsigned detailOffsets[]={0x364,0x368,0x36c,0x370,0x378,0x37c,0x380,
    0x9a0,0x9a4,0x9a8,0x9ac,0x9b0,0x9b4,0x9b8,0x9bc,0x9c0,0x9c4,0x9c8,0x9cc,0x9d0,0x9d4,0x9d8};
struct BinDetail {void* p;unsigned char bits;};
static BinDetail binDetails[sizeof(detailOffsets)/sizeof(*detailOffsets)]={};
static void* detailRoot=nullptr;
static void RestoreBinDetails(void* self){
    if(detailRoot!=self)return;
    for(unsigned i=0;i<sizeof(detailOffsets)/sizeof(*detailOffsets);i++){
        auto saved=binDetails[i];
        if(saved.p&&Read<void*>(self,detailOffsets[i])==saved.p)
            WriteUi<unsigned char>(saved.p,0x6c,(Read<unsigned char>(saved.p,0x6c)&~3u)|saved.bits);
    }
    detailRoot=nullptr;
}
static void PaintMenu(void* self){
    if(binOpen){
        HideTransferWelcome(self);
        detailRoot=self;
        for(unsigned i=0;i<sizeof(detailOffsets)/sizeof(*detailOffsets);i++){
            void* p=Read<void*>(self,detailOffsets[i]);
            binDetails[i]={p,0};
            if(!p)continue;
            unsigned char flags=Read<unsigned char>(p,0x6c);
            binDetails[i].bits=flags&3;
            WriteUi<unsigned char>(p,0x6c,flags&~3u);
        }
    }
    MenuButton(self,0,binOpen?L"CLOSE LIST  v":L"SELECT CONTAINER  ^");
    if(binOpen)for(unsigned i=0;i<5;i++){
        unsigned n=binPage+i;
        bool more=i==4;
        if(more?binNames.size()<=4:n>=binNames.size())continue;
        std::wstring line=more?L"PgDn   NEXT PAGE":L"["+std::to_wstring(i+1)+L"]   "+BinName(n);
        if(GameBinHit()==(int)i+1)line=L"> "+line;
        MenuButton(self,1+i,line,!more&&n==storageBin);
    }
}
static void PaintBins(void* self,const StockKey& key){
    HideBinControls(self);
    void* left=Read<void*>(self,0x974);
    if(left&&Read<uintptr_t>(left,0)==inventoryTable){
        std::wstring title=L"PILOT";
        if(!pilotName.empty())title+=L"  /  "+Short(pilotName,20);
        SetText(Read<void*>(left,0x384),title.c_str());
    }
    std::wstring title=storageBin?std::to_wstring(storageBin)+L" / "+BinName(storageBin):L"STORAGE";
    SetText(Read<void*>(self,0x384),title.c_str());
    PaintMenu(self);
    if(!binOpen&&key.Valid()&&spaceArch==key.arch&&unitMilli>=0&&freeMilli>=0){
        long long total=unitMilli*transferAmount;
        long long after=freeMilli+(transferDeposit?total:-total);
        BinControl(self,7,402,353,204,L"Volume   "+VolumeText(unitMilli)+L"  x  "+std::to_wstring(transferAmount)+L"  =  "+VolumeText(total));
        BinControl(self,8,402,374,204,L"Free after   "+VolumeText(after));
    }
}
