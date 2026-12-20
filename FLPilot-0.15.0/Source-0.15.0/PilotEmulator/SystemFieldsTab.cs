using FLTestClient;

sealed partial class PanelForm
{
    readonly TabPage systemFieldsPage=new("Астероидные поля");
    readonly ComboBox fieldSystems=new(){Width=170,DropDownStyle=ComboBoxStyle.DropDownList};
    readonly ComboBox fieldsInSystem=new(){Width=430,DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=630};
    readonly CheckBox fieldsGroup=new(){Text="Все подключённые пилоты",AutoSize=true,Checked=true};
    readonly Label fieldSummary=Caption("");
    readonly Button fieldFly=new(){Text="Лететь к полю",AutoSize=true,Enabled=false};
    readonly Button fieldRally=new(){Text="Сбор у станции",AutoSize=true,Enabled=false};

    void InstallSystemFieldsTab()
    {
        fieldSystems.Width=300;
        fieldSystems.DropDownWidth=460;
        fieldSystems.FormattingEnabled=fieldsInSystem.FormattingEnabled=navStop.FormattingEnabled=true;
        fieldSystems.Format+=(_,e)=>{if(e.ListItem is string code&&navigation!=null)e.Value=navigation.Display(code);};
        navStop.Format+=(_,e)=>{if(e.ListItem is FlightStop stop&&navigation!=null)e.Value=navigation.Describe(stop);};
        fieldsInSystem.Format+=(_,e)=>{if(e.ListItem is SystemField f&&navigation!=null)
            e.Value=navigation.Display(f.Nickname)+(string.IsNullOrEmpty(f.Commodity)?"":" · "+f.Commodity);};
        tabs.TabPages.Insert(tabs.TabPages.IndexOf(fieldPage)+1,systemFieldsPage);
        AddSections(systemFieldsPage,Section("Пункт назначения",Row("Система",fieldSystems),
                    Row("Поле",fieldsInSystem),Row(fieldsGroup),Row(fieldFly,fieldRally),Row(fieldSummary)));
        fieldSystems.SelectedIndexChanged+=(_,_)=>RefreshSystemFields();
        fieldsInSystem.SelectedIndexChanged+=(_,_)=>RefreshFieldActions();
        fieldFly.Click+=(_,_)=>FlyFromMap((fieldsInSystem.SelectedItem as SystemField)?.Destination);
        fieldRally.Click+=(_,_)=>FlyFromMap(SelectedSystem() is string s?navigation?.MainRally(FLHash.CreateID(s)):null);
        tabs.SelectedIndexChanged+=(_,_)=>{if(tabs.SelectedTab==systemFieldsPage)SelectMapSystem();};
    }
    string? SelectedSystem()=>fieldSystems.SelectedItem as string;

    void SelectMapSystem()
    {
        string? previous=SelectedSystem();
        var available=navigation?.SystemNicknames ?? Array.Empty<string>();
        if(fieldSystems.Items.Cast<string>().SequenceEqual(available,StringComparer.OrdinalIgnoreCase)){
            RefreshSystemFields();
            return;
        }
        var snapshot=pilots.SelectedItems.Count==1?manager?.Snapshots.FirstOrDefault(s=>s.Index==(int)pilots.SelectedItems[0].Tag!):null;
        var active=snapshot is null?null:navigation?.SystemName(snapshot.SystemId);
        fieldSystems.BeginUpdate();
        try{
            fieldSystems.Items.Clear();
            fieldSystems.Items.AddRange(available.Cast<object>().ToArray());
            fieldSystems.SelectedItem=available.FirstOrDefault(s=>s.Equals(previous??active??"li01",StringComparison.OrdinalIgnoreCase));
            if(fieldSystems.SelectedIndex<0&&available.Count>0)fieldSystems.SelectedIndex=0;
        }finally{fieldSystems.EndUpdate();}
        RefreshSystemFields();
    }
    void RefreshSystemFields()
    {
        var items=SelectedSystem() is string s?navigation?.Fields(FLHash.CreateID(s)):null;
        var old=(fieldsInSystem.SelectedItem as SystemField)?.Nickname;
        fieldsInSystem.Items.Clear();
        if(items is not null){
            fieldsInSystem.Items.AddRange(items.Cast<object>().ToArray());
            var keep=items.FirstOrDefault(f=>string.Equals(f.Nickname,old,StringComparison.OrdinalIgnoreCase));
            if(keep is not null)fieldsInSystem.SelectedItem=keep;
            else if(items.Count>0)fieldsInSystem.SelectedIndex=0;
        }
        RefreshFieldActions();
    }
    void RefreshFieldActions()
    {
        var main=SelectedSystem() is string s?navigation?.MainRally(FLHash.CreateID(s)):null;
        var field=fieldsInSystem.SelectedItem as SystemField;
        fieldRally.Enabled=main is not null;
        fieldFly.Enabled=field?.Destination is not null;
        fieldSummary.Text=fieldSystems.Items.Count==0?"Сначала выбери DATA игры.":
            $"Полей: {fieldsInSystem.Items.Count}. Сбор без стыковки: {(main==null?"нет подходящей станции":navigation!.Describe(main))}."
            +(field is {Destination:null}?" Центр поля небезопасен для маршрута.":"");
    }
    void FlyFromMap(FlightStop? stop)
    {
        if(navigation is not FlightCatalog chart||stop is null||manager is null){
            Write("Выбери цель и подключи пилотов.");return;
        }
        int? selected=pilots.SelectedItems.Count==1?(int)pilots.SelectedItems[0].Tag!:null;
        var ids=manager.Snapshots.Where(s=>s.SystemId!=0&&(s.State is BotState.InSpace or BotState.InBase)
                   &&(fieldsGroup.Checked||s.Index==selected)).Select(s=>s.Index).Order().ToArray();
        if(ids.Length==0){Write("Нет пилотов с подтверждённой текущей системой.");return;}
        manager.Post(m=>{
            for(int slot=0;slot<ids.Length;slot++){
                if(m.Find(ids[slot]) is not Bot b)continue;
                try{b.StartMapTravel(chart,stop,slot,ids.Length);}
                catch(InvalidOperationException ex){Write($"[{b.CharName}] {ex.Message}");}
            }
        });
    }
}
