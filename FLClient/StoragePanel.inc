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
static const char* binControls[]={"WH9_toggle","WH9_b0","WH9_b1","WH9_b2","WH9_b3","WH9_next","WH9_label","WH9_unit","WH9_total","WH9_free"};
static void HideBinControls(void* self){
    for(auto name:binControls){
        void* p=Child(self,name);
        if(p)ControlOp(p,1,1,0);
    }
}
static void BinControl(void* root,unsigned id,float x,float y,float width,const std::wstring& label){
    const char* name=binControls[id];void* p=Child(root,name);
    Vec pos={(x-182.f)/333.f,(220.f-y)/333.f,-1.f};
    if(!p){
        if(id<6){
            using Wire=void*(__thiscall*)(void*,const char*,const char*,const Vec&,const Vec&,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned);
            Vec size={width/666.f,(id==0?14.f:17.f)/333.f,0};
            p=reinterpret_cast<Wire>(0x5a1950)(root,name,nullptr,pos,size,0,0,0,0,0,0);
        }else{
            pos.x-=width/666.f;
            p=reinterpret_cast<TextFactory>(0x5a0e30)(root,name,"ItemName",pos,nullptr,width/333.f,.045f,1.f,0,1,0,true);
        }
    }
    if(!p||Read<void*>(p,4)!=root)return;
    if(id>=6&&!SetText(p,label.c_str()))return;
    ControlOp(p,1,0,0);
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
    BinControl(self,0,402,406,166,L"");
    BinControl(self,6,402,410,162,binOpen?L"CLOSE LIST   ^":L"SELECT CONTAINER   v");
    if(binOpen)for(unsigned i=0;i<5;i++){
        unsigned n=binPage+i;
        bool more=i==4;
        if(more?binNames.size()<=4:n>=binNames.size())continue;
        std::wstring line=more?L"NEXT PAGE  >":std::wstring(n==storageBin?L">  ":L"")+std::to_wstring(n)+L"   "+BinName(n);
        BinControl(self,1+i,642,212.f+i*39.5f,196,L"");
        UiText(self,0x424+i*4,line.c_str());UiVisible(self,0x424+i*4,true);
    }
    if(key.Valid()&&spaceArch==key.arch&&unitMilli>=0&&freeMilli>=0){
        long long total=unitMilli*transferAmount;
        long long after=freeMilli+(transferDeposit?total:-total);
        BinControl(self,7,402,353,204,L"Volume   "+VolumeText(unitMilli)+L"  x  "+std::to_wstring(transferAmount)+L"  =  "+VolumeText(total));
        BinControl(self,8,402,374,204,L"Free after   "+VolumeText(after));
    }
}
