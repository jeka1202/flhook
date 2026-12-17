// Local offsets calibrated against NN_Dealer, 800x600. All controls belong
// to this dealer instance and are hidden whenever the original trade resumes.
static const wchar_t* BinName(unsigned n){
    static const wchar_t* names[]={L"STORAGE",L"CONTAINER 1",L"CONTAINER 2",L"CONTAINER 3"};
    return n<4?names[n]:L"?";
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
static const char* binControls[]={"WH8_toggle","WH8_b0","WH8_b1","WH8_b2","WH8_b3","WH8_active","WH8_t0","WH8_t1","WH8_t2","WH8_t3","WH8_unit","WH8_total","WH8_free","WH8_summary"};
static void HideBinControls(void* self){
    for(auto name:binControls){
        void* p=Child(self,name);
        if(p)WriteUi<unsigned char>(p,0x6c,Read<unsigned char>(p,0x6c)&~3);
    }
}
static void BinControl(void* root,unsigned id,float x,float y,float width,const std::wstring& label){
    const char* name=binControls[id];void* p=Child(root,name);
    Vec pos={(x-182.f)/333.f,(220.f-y)/333.f,-1.f};
    if(!p){
        if(id<5){
            using Wire=void*(__thiscall*)(void*,const char*,const char*,const Vec&,const Vec&,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned);
            Vec size={width/666.f,(id==0?10.f:16.f)/333.f,0};
            p=reinterpret_cast<Wire>(0x5a1950)(root,name,nullptr,pos,size,0,0,0,0,0,0);
        }else{
            pos.x-=width/666.f;
            p=reinterpret_cast<TextFactory>(0x5a0e30)(root,name,"ItemName",pos,nullptr,width/333.f,.045f,1.f,0,1,0,true);
        }
    }
    if(!p||Read<void*>(p,4)!=root)return;
    if(id>=5&&!SetText(p,label.c_str()))return;
    unsigned char flags=Read<unsigned char>(p,0x6c);
    WriteUi<unsigned char>(p,0x6c,(unsigned char)((flags&~3)|(id<5?3:1)));
}
static void PaintBins(void* self,const StockKey& key){
    HideBinControls(self);
    void* left=Read<void*>(self,0x974);
    if(left&&Read<uintptr_t>(left,0)==inventoryTable){
        std::wstring title=L"PILOT";
        if(!pilotName.empty())title+=L"  /  "+Short(pilotName,20);
        SetText(Read<void*>(left,0x384),title.c_str());
    }
    SetText(Read<void*>(self,0x384),L"STORAGE");
    BinControl(self,0,658,152,178,L"");
    BinControl(self,5,658,156,174,std::wstring(BinName(storageBin))+(binOpen?L"   ^":L"   v"));
    if(binOpen)for(unsigned i=0;i<4;i++){
        float y=186.f+i*39.f;
        BinControl(self,1+i,658,y,194,L"");
        BinControl(self,6+i,658,y+4,188,std::wstring(i==storageBin?L">  ":L"")+BinName(i));
    }
    auto cap=usedMilli>=0&&freeMilli>=0?usedMilli+freeMilli:-1;
    bool selected=key.Valid()&&spaceArch==key.arch&&unitMilli>=0&&freeMilli>=0;
    if(selected){
        long long total=unitMilli*transferAmount;
        long long after=freeMilli+(transferDeposit?total:-total);
        BinControl(self,10,405,354,208,L"Unit volume     "+VolumeText(unitMilli));
        BinControl(self,11,405,376,208,L"Total volume     "+VolumeText(total));
        BinControl(self,12,405,398,210,L"Free after     "+VolumeText(after)+L" / "+VolumeText(cap));
        std::wstring route=transferDeposit?std::wstring(L"PILOT  ->  ")+BinName(storageBin):std::wstring(BinName(storageBin))+L"  ->  PILOT";
        BinControl(self,13,404,586,636,route+L"     x "+std::to_wstring(transferAmount)+L"     |     Hold after: "+VolumeText(cap>=0&&after>=0?cap-after:-1)+L" / "+VolumeText(cap));
    }else{
        std::wstring info=uncertain?L"Unconfirmed transfer. Check warehouse before retrying.":!transferError.empty()?Short(transferError,85):
            L"Cargo hold: "+VolumeText(usedMilli)+L" / "+VolumeText(cap)+L"     |     F8: Trade";
        BinControl(self,13,404,586,636,info);
    }
}
