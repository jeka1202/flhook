using FLTestClient;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using Microsoft.Win32;

sealed partial class PanelForm : Form {
    readonly TextBox host=new(){Text="127.0.0.1",Width=155}, password=new(){UseSystemPasswordChar=true,Width=105}, prefix=new(){Text="LabPilot",Width=110}, command=new(){Width=290,MaxLength=160,Text="/wallet balance"};
    readonly NumericUpDown count=new(){Minimum=1,Maximum=8,Value=2,Width=52},port=new(){Minimum=1,Maximum=65535,Value=2302,Width=75};
    readonly ListView pilots=new(){Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false};
    readonly TextBox log=new(){Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.FromArgb(17,30,45),ForeColor=Color.LightCyan};
    readonly Queue<string> messages=new();
    readonly JournalTail journal=new();
    readonly TabControl tabs=new(){Dock=DockStyle.Fill};
    readonly TabPage pilotsPage=new("Пилоты"),navPage=new("Навигация"),settingsPage=new("Настройки"),journalPage=new("Журнал");
    readonly TabPage fieldPage=new("Поле");
    readonly FieldVisor visor=new();
    readonly Label visorStatus=Caption("Выберите пилота");
    readonly CheckBox pauseJournal=new(){Text="Пауза обновления",AutoSize=true};
    readonly ToolStripStatusLabel sessionState=new(){Text="Не подключено"};
    readonly ToolStripStatusLabel selectedPilot=new(){Text="Пилот не выбран"};
    readonly ToolStripStatusLabel lastEvent=new(){Spring=true,TextAlign=ContentAlignment.MiddleLeft};
    long displayedJournal;
    int unseenEvents;
    readonly System.Windows.Forms.Timer timer=new(){Interval=300};
    BotManager? manager;
    readonly TextBox dataPath=new(){Width=300,ReadOnly=true};
    MiningDestination? miningDestination;
    WeaponData? fieldWeapons;
    FlightCatalog? navigation;
    UniverseNames? universe;
    readonly CheckBox autoGroups=new(){Text="Автоприём в группу",AutoSize=true};
    readonly ComboBox navStop=new(){Width=325,DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=490};
    readonly CheckBox allPilots=new(){Text="Все пилоты",AutoSize=true,Checked=true};
    readonly ComboBox navType=new(){Width=134,DropDownStyle=ComboBoxStyle.DropDownList};
    readonly Label navSystem=new(){AutoSize=true,Margin=new Padding(5,8,3,3)};
    readonly ComboBox destinationSystem=new(){Width=270,DropDownWidth=430,DropDownStyle=ComboBoxStyle.DropDownList,FormattingEnabled=true};
    uint shownSystem;
    void FillDestinations(bool force=false){
        var snapshot=pilots.SelectedItems.Count==1?manager?.Snapshots.FirstOrDefault(s=>s.Index==(int)pilots.SelectedItems[0].Tag!):null;
        uint sy=snapshot?.SystemId is uint current && current!=0?current:FLHash.CreateID("li01");
        if(!force&&shownSystem==sy)return;
        shownSystem=sy;
        navSystem.Text=navigation?.Display(navigation.SystemName(sy))??"Нет DATA";
        if(destinationSystem.SelectedIndex>0&&destinationSystem.SelectedItem is string dest)sy=FLHash.CreateID(dest);
        var chosen=(navStop.SelectedItem as FlightStop)?.Nickname;
        navStop.Items.Clear();
        if(navigation is null)return;
        var entries=navigation.Stops(sy).Where(s=>navType.SelectedIndex switch {
            1=>s.JumpTo is not null,
            2=>s.Label.StartsWith("Торговое кольцо"),
            _=>s.JumpTo is null&&!s.Label.StartsWith("Торговое кольцо")
        }).Cast<object>().ToArray();
        navStop.Items.AddRange(entries);
        navStop.SelectedIndex=Array.FindIndex(entries,x=>((FlightStop)x).Nickname==chosen);
        if(navStop.SelectedIndex<0&&entries.Length>0)navStop.SelectedIndex=0;
    }
    void GoToStop(FlightStop? goal,bool group){
        if(navigation is not FlightCatalog chart||goal is null){Write("Сначала выберите DATA и цель.");return;}
        if(manager is null){Write("Сначала подключите пилотов.");return;}
        var ids=group?manager.Snapshots.Where(s=>s.State is BotState.InBase or BotState.InSpace).Select(s=>s.Index).Order().ToArray()
                     :pilots.SelectedItems.Count==1?new[]{(int)pilots.SelectedItems[0].Tag!}:Array.Empty<int>();
        if(ids.Length==0){Write("Нужен пилот на базе или в космосе.");return;}
        manager.Post(m=>{
            for(int slot=0;slot<ids.Length;slot++){
                if(m.Find(ids[slot]) is not Bot b)continue;
                try{b.StartMapTravel(chart,goal,slot,ids.Length);}
                catch(InvalidOperationException ex){Write($"[{b.CharName}] {ex.Message}");}
            }
        });
    }
    static Label Caption(string text)=>new(){Text=text,AutoSize=true,Margin=new Padding(5,8,3,3)};
    static FlowLayoutPanel Row(params object[] parts){
        var row=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=new Padding(0,2,0,2)};
        foreach(var part in parts)row.Controls.Add(part as Control??Caption(part.ToString()??""));
        return row;
    }
    static TableLayoutPanel Stack(params Control[] children){
        var panel=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,Margin=new Padding(0)};
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(var child in children){
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.Controls.Add(child,0,panel.RowCount++);
        }
        return panel;
    }
    static GroupBox Section(string text,params Control[] rows){
        var group=new GroupBox{Text=text,Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(9,4,9,4),Margin=new Padding(0,0,0,9)};
        group.Controls.Add(Stack(rows));
        return group;
    }
    static void AddSections(TabPage page,params Control[] sections){
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(10,6,10,0)};
        scroll.Controls.Add(Stack(sections));
        page.Controls.Add(scroll);
    }
    static void FillWithBar(Control page,Control content,Control bar){
        var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(8)};
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        panel.Controls.Add(bar,0,0);panel.Controls.Add(content,0,1);
        page.Controls.Add(panel);
    }
    static Button Btn(string label,Action action){
        var b=new Button{AutoSize=true,Text=label};
        b.Click+=(_,_)=>action();return b;
    }
    record Connection(string Host,int Port,string Prefix,int First,int Count,bool Short,bool Native,string Character);
    static string Identity(string name,bool create=false){
        var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FLPilot");
        Directory.CreateDirectory(dir);
        var path=Path.Combine(dir,"test.id");
        if(!File.Exists(path)){
            if(!create||Directory.Exists(Path.Combine(dir,"known","virtual")))throw new IOException("Нет test.id в "+dir+". Восстановите исходный файл для виртуальных пилотов.");
            using var w=new StreamWriter(File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None));
            w.Write(Convert.ToHexString(RandomNumberGenerator.GetBytes(16)));
        }
        string id=File.ReadAllText(path);
        if(!Regex.IsMatch(id,@"\A[A-F0-9]{32}\z"))throw new IOException("Повреждён test.id");
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(id+name)))[..20];
    }
    static BotOptions Settings(string server,int port,string name,string key,string pass){
        if(Uri.CheckHostName(server)==UriHostNameType.Unknown||!Regex.IsMatch(name,@"\A[A-Za-z][A-Za-z0-9]{0,12}\z"))
            throw new ArgumentException("Проверьте хост и префикс (латиница и цифры, до 13 знаков, сначала буква).");
        return new BotOptions{Host=server,Port=port,Password=pass,NamePrefix=name,AccountPrefix=key,ChatReplies=false,AutoJoinGroups=false,AutoLaunch=false};
    }
    static NativeAccount ReadNativeAccount(string character){
        using var profile=RegistryKey.OpenBaseKey(RegistryHive.CurrentUser,RegistryView.Registry32);
        using var game=profile.OpenSubKey(@"Software\Microsoft\Microsoft Games\Freelancer\1.0",writable:false);
        string mp=game?.GetValue("MPAccountName") as string??"";
        if(mp.Length==0)throw new IOException("Сначала создай отдельного тестового пилота в обычной игре под этой учёткой Windows.");
        return new NativeAccount(mp,character);
    }
    void Write(string s){
        lock(messages){
            if(messages.Count>=2048)messages.Dequeue();
            messages.Enqueue($"{DateTime.Now:HH:mm:ss}  {s.TrimEnd()}");
        }
    }
    void RefreshJournal(){
        if(tabs.SelectedTab!=journalPage||pauseJournal.Checked||displayedJournal==journal.End)return;
        var delta=journal.Since(displayedJournal);
        // Replace also when the text box still contains a pruned prefix.
        if(delta.Replace||log.TextLength+delta.Text.Length>96_000)
            log.Text=journal.Since(-1).Text;
        else if(delta.Text.Length>0)
            log.AppendText(delta.Text);
        if(displayedJournal!=delta.End){log.SelectionStart=log.TextLength;log.ScrollToCaret();}
        displayedJournal=delta.End;unseenEvents=0;
        if(journalPage.Text!="Журнал")journalPage.Text="Журнал";
    }
    void DrainJournal(){
        string? latest=null;
        int added=0;
        lock(messages){
            while(added<256&&messages.TryDequeue(out var line)){
                journal.Add(line);latest=line;added++;
            }
        }
        if(latest is not null){
            var flat=latest.Replace('\r',' ').Replace('\n',' ');
            lastEvent.Text=flat.Length>95?flat[..92]+"…":flat;
            lastEvent.ToolTipText=flat;
            if(tabs.SelectedTab!=journalPage||pauseJournal.Checked){
                unseenEvents=Math.Min(100,unseenEvents+added);
                journalPage.Text=unseenEvents==100?"Журнал (99+)":$"Журнал ({unseenEvents})";
            }
        }
        RefreshJournal();
    }
    void UpdateSelectedPilot(){
        var label=pilots.SelectedItems.Count==1?$"Пилот: {pilots.SelectedItems[0].Text}":"Пилот не выбран";
        if(selectedPilot.Text!=label)selectedPilot.Text=label;
    }
    void Act(Action<Bot> fn,bool needsPlay=true){
        if(manager==null||pilots.SelectedItems.Count!=1){Write("Выберите одного пилота.");return;}
        int index=(int)pilots.SelectedItems[0].Tag!;
        manager.Post(m=>{
            if(m.Find(index) is not Bot b||(needsPlay&&!b.IsInGame)){Write("Пилот ещё не в игре.");return;}
            fn(b);
        });
    }
    void Send(string s){if(s.Length>0)Act(b=>b.Say(s));}
    void RefreshVisor(){
        if(tabs.SelectedTab!=fieldPage)return;
        var s=pilots.SelectedItems.Count==1?manager?.Snapshots.FirstOrDefault(p=>p.Index==(int)pilots.SelectedItems[0].Tag!):null;
        var field=s?.RockField;
        var text=s is null?"Выберите пилота на первой вкладке":$"{s.Name}   ·   {s.MiningStatus}";
        if(field?.Mining is {} mining)
            text=$"{s!.Name}   ·   {mining.Status}   ·   Залпы {mining.Shots}   ·   Отчёты {mining.Reports}   ·   Груз {mining.Matched} шт. / {mining.Units} ед.";
        else if(field is {LocalFire:true})text+=$"   ·   Локально {field.LocalHits} из {field.LocalShots}";
        if(s is {Cargo.Count:>0}){
            if(field is null){
                var radius=Math.Max(150,s.Cargo.Max(c=>System.Numerics.Vector3.Distance(c.Position,s.Position)));
                field=new RockInspectionSnapshot(s.Position,radius,s.Position,default,[],0,null,"Груз поблизости");
                var last=s.Cargo[0];
                text=$"{s.Name}   ·   Груз за минуту {s.Cargo.Count} шт.   ·   Последний #{last.Id}   ·   {last.Units} ед.   ·   {s.MiningStatus}";
            }
            field=field with {Cargo=s.Cargo};
        }
        if(visorStatus.Text!=text)visorStatus.Text=text;
        visor.ShowField(field);
    }
    void RefreshData(){
        foreach(var s in manager?.Snapshots??Array.Empty<BotSnapshot>()){
            var key=s.Index.ToString();
            var item=pilots.Items[key];
            if(item==null){
                item=new ListViewItem(new[]{s.Name,"","","","","","","",""}){Name=key,Tag=s.Index};
                pilots.Items.Add(item);
                if(pilots.Items.Count==1)item.Selected=true;
            }
            var loc=s.State==BotState.InSpace?FormattableString.Invariant($"{s.Position.X:F0}, {s.Position.Y:F0}, {s.Position.Z:F0}"):
                navigation?.Display(universe?.Name(s.BaseId)??"")??"";
            var sys=navigation?.Display(navigation.SystemName(s.SystemId))??"—";
            string[] values={s.Name,s.State.ToString(),sys,loc,s.MiningStatus,s.Cash.ToString("N0"),
                s.PingMs.ToString(),s.ShipId==0?"—":s.ShipId.ToString(),s.ClientId.ToString()};
            for(int i=0;i<values.Length;i++)if(item.SubItems[i].Text!=values[i])item.SubItems[i].Text=values[i];
        }
        FillDestinations();
        UpdateSelectedPilot();
        RefreshVisor();
        DrainJournal();
    }
    PanelForm(){
        Text="FLPilot 0.15.0 · Навигация · поиск 500 м";
        AutoScaleMode=AutoScaleMode.Font;
        ClientSize=new Size(1000,560);
        MinimumSize=new Size(780,430);
        var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(8,5,8,0)};
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(grid);
        tabs.TabPages.AddRange([pilotsPage,navPage,fieldPage,settingsPage,journalPage]);
        InstallSystemFieldsTab();
        destinationSystem.Format+=(_,e)=>{if(e.ListItem is string code&&navigation!=null&&code!="Текущая система")e.Value=navigation.Display(code);};
        destinationSystem.SelectedIndexChanged+=(_,_)=>FillDestinations(true);
        tabs.SelectedIndexChanged+=(_,_)=>{DrainJournal();RefreshVisor();};
        var serverRow=Row("Сервер",host,"Порт",port,"Пароль",password);
        var register=new CheckBox{Text="Разрешить создание новых пилотов",AutoSize=true};
        var pilotCount=Row("Префикс",prefix,"Пилотов",count,register);
        var faction=new TextBox{Text="new_player",Width=120};
        var home=new TextBox{Text="li01_01_base",Width=125};
        var package=new TextBox{Text="ge_fighter",Width=115};
        var pilot=new TextBox{Text="trent",Width=85};
        var fresh=new CheckBox{Text="Короткий профиль",AutoSize=true};
        var config=Row("Фракция",faction,"База",home,"Пакет",package,"Пилот",pilot,fresh);
        var first=new NumericUpDown{Minimum=1,Maximum=99,Value=1,Width=60};
        var path=new TextBox{Width=330,ReadOnly=true};
        bool ready=false;
        void LoadFile(string file){
            ready=false;path.Text=file;
            try{
                var values=StartData.Parse(File.ReadAllBytes(file));
                faction.Text=values[0];home.Text=values[1];package.Text=values[2];pilot.Text=values[3];
                StartData.CheckTemplate(file);
                ready=true;Write("Параметры создания из "+file+"  "+string.Join(" / ",values));
            }catch(Exception e){Write("Создание отключено. "+e.Message);}
        }
        void LoadMining(string folder){
            miningDestination=null;fieldWeapons=null;navigation=null;universe=null;dataPath.Text=folder;
            try{
                navigation=FlightCatalog.Load(folder);
                universe=UniverseNames.Load(folder);
                Write($"Карта загружена. Скорость быстрого полёта: {navigation.CruiseSpeed:F0} м/с.");
            }catch(Exception e){Write("Карта маршрутов недоступна: "+e.Message);}
            destinationSystem.Items.Clear();
            destinationSystem.Items.Add("Текущая система");
            if(navigation!=null)destinationSystem.Items.AddRange(navigation.SystemNicknames.OrderBy(navigation.Display).Cast<object>().ToArray());
            destinationSystem.SelectedIndex=0;
            FillDestinations(true);
            try{
                miningDestination=navigation?.MiningField(FLHash.CreateID("li01"),null,null);
                fieldWeapons=WeaponData.Load(folder);
                Write($"Определения пушек: {fieldWeapons.GunCount}. Установленные пушки будут прочитаны из персонажа.");
            }catch(Exception e){Write("Маршрут недоступен: "+e.Message);}
        }
        var files=Row("Первый №",first,Btn("Выбрать newcharacter.ini",()=>{
            using var d=new OpenFileDialog{Filter="newcharacter.ini|newcharacter.ini|INI|*.ini"};
            if(d.ShowDialog()==DialogResult.OK){
                LoadFile(d.FileName);
                if(Path.GetDirectoryName(Path.GetDirectoryName(d.FileName)) is string data)LoadMining(data);
            }
        }),path);
        foreach(var field in new[]{faction,home,package,pilot})field.ReadOnly=true;
        if(StartData.Detect() is string autoPath){
            LoadFile(autoPath);
            if(Path.GetDirectoryName(Path.GetDirectoryName(autoPath)) is string data)LoadMining(data);
        }
        else Write("Для создания выберите DATA/CHARACTERS/newcharacter.ini сервера. Доступен вход к существующим пилотам.");
        var native=new CheckBox{Text="Учётка обычной игры",AutoSize=true};
        var nativeName=new TextBox{Width=180,MaxLength=23,Enabled=false};
        var nativeRow=Row(native,"Имя готового пилота",nativeName,"Сначала отключи персонажа в Freelancer");
        native.CheckedChanged+=(_,_)=>{register.Checked=false;register.Enabled=fresh.Enabled=!native.Checked;nativeName.Enabled=native.Checked;count.Enabled=prefix.Enabled=!native.Checked;};
        var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FLPilot");
        var settingsFile=Path.Combine(folder,"connection.json");
        try{
            if(File.Exists(settingsFile)){
                var c=System.Text.Json.JsonSerializer.Deserialize<Connection>(File.ReadAllText(settingsFile))!;
                host.Text=c.Host;port.Value=c.Port;prefix.Text=c.Prefix;first.Value=c.First;count.Value=c.Count;
                fresh.Checked=c.Short;nativeName.Text=c.Character;native.Checked=c.Native;
            }
        }catch(Exception ex){Write("Проверьте параметры входа. "+ex.Message);}
        var start=Btn("Подключить",()=>{});
        var stop=Btn("Отключить всех",()=>{});
        var stopAll=Btn("Стоп всем",()=>{
            var ids=manager?.Snapshots.Select(s=>s.Index).ToArray()??Array.Empty<int>();
            manager?.Post(m=>{foreach(int id in ids)if(m.Find(id) is Bot b){b.SetDefensiveFire(false);b.StopLocalRockSearch();b.CancelMiningFlight();}});
        });
        var resetSettings=Btn("Настройки…",()=>tabs.SelectedTab=settingsPage);
        stop.Enabled=stopAll.Enabled=false;
        var status=new StatusStrip{Dock=DockStyle.Fill,SizingGrip=false,ShowItemToolTips=true};
        status.Items.AddRange([sessionState,selectedPilot,lastEvent]);
        void Connected(bool yes){
            serverRow.Enabled=start.Enabled=pilotCount.Enabled=!yes;
            stop.Enabled=stopAll.Enabled=yes;
            config.Enabled=files.Enabled=nativeRow.Enabled=!yes;
            sessionState.Text=yes?$"Сеанс: {host.Text.Trim()}:{port.Value:0}":"Не подключено";
        }
        start.Click+=(_,_)=>{
            try{
                bool create=register.Checked&&!native.Checked;
                register.Checked=false;
                if(create){
                    if(!ready)throw new IOException("Для создания пилотов выберите DATA.");
                    StartData.CheckTemplate(path.Text);
                    if(MessageBox.Show("Создавать новых пилотов на пустых аккаунтах? Если пропал старый персонаж, нажмите Нет.","Регистрация",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                }
                var o=native.Checked?Settings(host.Text.Trim(),(int)port.Value,"Manual","manual",password.Text)
                    :Settings(host.Text.Trim(),(int)port.Value,prefix.Text,Identity(prefix.Text,create),password.Text);
                if(native.Checked){
                    if(MessageBox.Show("Используй отдельную тестовую учётку и тот же сервер. Обычный Freelancer должен быть отключён. Продолжить?",
                       "Ручной пилот",MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
                    o.NativeProfile=ReadNativeAccount(nativeName.Text);
                }
                o.AutoJoinGroups=autoGroups.Checked;
                o.Weapons=fieldWeapons;
                o.Universe=universe;
                if(!native.Checked&&fresh.Checked){
                    o.AccountPrefix=Identity("short:"+prefix.Text)[..10];
                    o.NamePrefix=prefix.Text[..Math.Min(9,prefix.Text.Length)]+Identity("display:"+prefix.Text)[..4];
                }
                o.Faction=faction.Text.Trim();o.Base=home.Text.Trim();o.Package=package.Text.Trim();o.Pilot=pilot.Text.Trim();
                if(new[]{o.Faction,o.Base,o.Package,o.Pilot}.Any(x=>!Regex.IsMatch(x,@"^[a-zA-Z0-9_-]{1,63}$")))throw new ArgumentException("Проверьте стартовые параметры.");
                int n=native.Checked?1:(int)count.Value,begin=native.Checked?1:(int)first.Value;
                if(begin+n>100)throw new ArgumentException("Последний номер должен быть до 99.");
                o.AllowRegistration=create;
                Directory.CreateDirectory(folder);
                o.ProfileDirectory=Path.Combine(folder,"known",native.Checked?"native":"virtual");
                var tmp=settingsFile+"."+Guid.NewGuid();
                File.WriteAllText(tmp,System.Text.Json.JsonSerializer.Serialize(new Connection(host.Text.Trim(),(int)port.Value,prefix.Text,(int)first.Value,(int)count.Value,fresh.Checked,native.Checked,nativeName.Text)));
                File.Move(tmp,settingsFile,true);
                Write($"FLPROFILE режим={(native.Checked?"Freelancer":fresh.Checked?"короткий":"обычный виртуальный")} сервер={o.Host}:{o.Port}");
                if(o.AllowRegistration)StartData.CheckTemplate(path.Text);
                else Write("Только выбор существующего персонажа. Создание отключено.");
                manager=new BotManager(o){StaggerSeconds=1.5};
                manager.Logged+=(b,level,line)=>Write($"[{b?.CharName}] {line}");
                manager.ChatReceived+=(b,msg)=>Write($"[{b.CharName}] ← {msg.Text}");
                Connected(true);manager.Post(m=>m.AddBots(begin,n));
            }catch(Exception ex){Write(ex.Message);manager?.Dispose();manager=null;Connected(false);}
        };
        stop.Click+=(_,_)=>{manager?.Dispose();manager=null;pilots.Items.Clear();Connected(false);Write("Сеанс завершён.");};
        autoGroups.CheckedChanged+=(_,_)=>{
            bool accept=autoGroups.Checked;
            manager?.Post(m=>m.Options.AutoJoinGroups=accept);
        };
        grid.Controls.Add(Row(start,stop,stopAll,resetSettings),0,0);
        grid.Controls.Add(tabs,0,1);
        grid.Controls.Add(status,0,2);
        foreach(var c in new[]{("Пилот",105),("Состояние",82),("Система",172),("База / X, Y, Z",210),("Маршрут",150),
            ("Кредиты",65),("Пинг",48),("Корабль ID",72),("Клиент ID",68)})pilots.Columns.Add(c.Item1,c.Item2);
        pilots.SelectedIndexChanged+=(_,_)=>{FillDestinations();UpdateSelectedPilot();};
        var pilotBar=Row(Btn("Вылет",()=>Act(b=>b.Launch())),Btn("Баланс",()=>Send("/wallet balance")),
            Btn("Принять группу",()=>Act(b=>b.AcceptGroupInvite())),Btn("К навигации",()=>tabs.SelectedTab=navPage),Btn("К добыче",()=>tabs.SelectedTab=fieldPage));
        FillWithBar(pilotsPage,pilots,pilotBar);
        var dataRow=Row(Btn("Выбрать DATA",()=>{
            using var d=new FolderBrowserDialog{Description="Папка DATA той же копии Freelancer, которую использует тестовый FLServer",ShowNewFolderButton=false};
            if(d.ShowDialog()==DialogResult.OK)LoadMining(d.SelectedPath);
        }),dataPath);
        AddSections(settingsPage,Section("Подключение",serverRow,pilotCount,nativeRow),
            Section("Данные игры",dataRow),Section("Стартовые параметры",files,config),
            Section("Группа",Row(autoGroups,"Для всех подключённых пилотов")));
        void FieldAction(Action<Bot,MiningDestination> work){
            if(navigation is not FlightCatalog chart){Write("Сначала выберите DATA.");return;}
            var selected=(fieldsInSystem.SelectedItem as SystemField)?.Destination;
            Act(b=>{
                var field=chart.MiningField(b.SystemId,b.State==BotState.InSpace?b.Position:null,selected);
                if(field==null){
                    Write($"[{b.CharName}] Выберите безопасное поле в системе {chart.Display(chart.SystemName(b.SystemId))} на вкладке «Астероидные поля» и завершите перелёт.");
                    return;
                }
                Write($"[{b.CharName}] FLMINE FIELD {field.System} / {field.Zone}");
                work(b,field);
            });
        }
        var flyToField=Btn("Лететь к полю",()=>{
            if(fieldsInSystem.SelectedItem is SystemField chosen){FlyFromMap(chosen.Destination);return;}
            if(miningDestination is not MiningDestination target){Write("Выберите астероидное поле.");return;}
            if(navigation is FlightCatalog chart)Act(b=>b.StartMapTravel(chart,new FlightStop(target.System,target.Zone,target.Zone,target.Center,target.Center,null),0,1));
            else Act(b=>b.StartFastFlight(target,300));
        });
        var cancelRoute=Btn("Отмена маршрута",()=>Act(b=>{b.StopLocalRockSearch();b.CancelMiningFlight();},false));
        navType.Items.AddRange(new[]{"Базы и планеты","Прыжковые ворота","Торговые кольца"});
        navType.SelectedIndex=0;
        navType.SelectedIndexChanged+=(_,_)=>FillDestinations(true);
        FillDestinations(true);
        var navOptions=Row(allPilots,Btn("Сбор у Манхэттена",()=>GoToStop(navigation?.HomeRing,allPilots.Checked)),cancelRoute);
        var navTarget=Row(navType,navStop,Btn("Автопилот",()=>GoToStop(navStop.SelectedItem as FlightStop,allPilots.Checked)));
        var gate=Btn("Войти в ворота / трассу",()=>{
            if(navigation is not FlightCatalog chart||navStop.SelectedItem is not FlightStop point||navType.SelectedIndex==0){
                Write("Выбери прыжковые ворота или крайнее торговое кольцо. Вход выполняет только выделенный пилот.");return;
            }
            Act(b=>b.StartTravelEvent(chart,point));
        });
        var combat=Row(Btn("Ответный огонь",()=>Defend(true)),Btn("Боевые манёвры",()=>Maneuver()),Btn("Выключить бой",()=>Defend(false)));
        void Maneuver(){
            var chart=navigation;
            if(chart is null){Write("Для боевых манёвров сначала выбери DATA.");return;}
            if(manager is null){Write("Сначала подключи пилотов.");return;}
            if(!allPilots.Checked){Act(b=>b.SetCombatManeuvers(true,chart));return;}
            manager.Post(m=>{foreach(var b in m.Bots)b.SetCombatManeuvers(true,chart);});
        }
        void Defend(bool enabled){
            if(manager is null){Write("Сначала подключите пилотов.");return;}
            if(!allPilots.Checked){Act(b=>b.SetDefensiveFire(enabled));return;}
            var ids=manager?.Snapshots.Select(s=>s.Index).ToArray()??Array.Empty<int>();
            manager?.Post(m=>{foreach(int id in ids)if(m.Find(id) is Bot b)b.SetDefensiveFire(enabled);});
        }
        var aim=new TextBox{Width=245,MaxLength=64,PlaceholderText="X Y Z (пусто: 100 м вперёд)"};
        var testVolley=Row("Точка залпа",aim,Btn("Один залп в поле",()=>{
            if(fieldWeapons is not WeaponData weaponData){Write("Сначала выберите DATA с описаниями пушек.");return;}
            try{
                var point=FieldVolley.ReadPoint(aim.Text);
                FieldAction((b,target)=>b.FireFieldVolley(target,point,weaponData));
            }catch(ArgumentException e){Write(e.Message);}
        }),"Тестовый выстрел");
        var testRocks=Row(Btn("Облёт с залпами без добычи",()=>{
           if(fieldWeapons is not WeaponData weapons){Write("Сначала выбери папку DATA.");return;}
           var data=dataPath.Text;
           var cruise=navigation?.CruiseSpeed??300;
           FieldAction((b,target)=>b.StartLocalRockSearch(target,weapons,data,cruise));
        }),Btn("Стоп: поиск камней",()=>Act(b=>b.StopLocalRockSearch(),false)),
        Btn("Журнал груза: вкл. / выкл.",()=>Act(b=>b.ToggleFieldObservation())));
        var patrol=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=195};
        patrol.Items.AddRange(new[]{"Кольцо","Змейка · 2 высоты"});patrol.SelectedIndex=0;
        var patrolRow=Row(patrol,Btn("Начать облёт",()=>{

            var mode=patrol.SelectedIndex==0?FieldPatrol.Ring:FieldPatrol.Zigzag;
            var folder=dataPath.Text;var cruise=navigation?.CruiseSpeed??300;
            FieldAction((b,target)=>b.StartFieldPatrol(target,mode,folder,cruise));
        }),Btn("Стоп: облёт",()=>Act(b=>b.StopFieldPatrol(),false)));
        AddSections(navPage,Section("Пункт назначения",navOptions,Row("Пилот в системе",navSystem,"Цель",destinationSystem),navTarget,Row(gate)),
            Section("Облёт выбранного поля",Row(flyToField),patrolRow),Section("Оборона",combat),
            Section("Эксперименты · не подтверждают попадания",testRocks,testVolley));
        var view=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=148};
        view.Items.AddRange(["От первого лица","Сверху и сбоку"]);view.SelectedIndex=0;
        view.SelectedIndexChanged+=(_,_)=>visor.UseOverview(view.SelectedIndex==1);
        var compareAim=new TextBox{Width=170,PlaceholderText="X Y Z для залпа"};
        void Inspect(bool fire){

            var dir=dataPath.Text;var speed=navigation?.CruiseSpeed??300;
            FieldAction((b,target)=>b.StartRockInspection(target,dir,speed,fire));
        }
        void Mine(bool single){
            if(fieldWeapons is not {} guns){
                Write("Сначала выберите DATA сервера на вкладке «Настройки».");return;
            }
            var dir=dataPath.Text;var speed=navigation?.CruiseSpeed??300;
            FieldAction((b,target)=>b.StartNetworkMining(dir,guns,speed,single,target));
        }
        void Compare(ComparisonPhase phase){

            var guns=fieldWeapons;
            try{
                var point=phase==ComparisonPhase.Pilot?FieldVolley.ReadPoint(compareAim.Text):null;
                FieldAction((b,dest)=>b.StartFieldComparison(dest,phase,point,guns));
            }catch(ArgumentException ex){Write(ex.Message);}
        }
        var stopMining=Btn("Стоп",()=>Act(b=>b.StopRockInspection(),false));
        stopMining.ForeColor=Color.DarkRed;
        var networkRow=Row("FLServer",Btn("Добыча · 1 залп",()=>Mine(true)),Btn("Добыча · серия",()=>Mine(false)),
            stopMining,Btn("Журнал груза вкл/выкл",()=>Act(b=>b.ToggleFieldObservation())),view);
        networkRow.WrapContents=true;
        var modelRow=Row("Модель",Btn("Подлёт",()=>Inspect(false)),Btn("Тест стрельбы",()=>Inspect(true)),
            "Без отправки попаданий");
        var compareRow=Row("Сверка 10 с",Btn("Фон",()=>Compare(ComparisonPhase.Background)),
            Btn("Оригинал",()=>Compare(ComparisonPhase.Original)),compareAim,Btn("Залп FLPilot",()=>Compare(ComparisonPhase.Pilot)));
        compareRow.WrapContents=true;
        FillWithBar(fieldPage,visor,Stack(networkRow,modelRow,compareRow,Row(visorStatus)));
        pauseJournal.CheckedChanged+=(_,_)=>DrainJournal();
        var copy=Btn("Копировать журнал",()=>{
            DrainJournal();
            var content=journal.Since(-1).Text;
            if(content.Length==0)return;
            try{Clipboard.SetText(content);}
            catch(System.Runtime.InteropServices.ExternalException){Write("Не удалось открыть буфер обмена.");}
        });
        var send=Btn("Отправить команду",()=>Send(command.Text.Trim()));
        FillWithBar(journalPage,log,Stack(Row(copy,pauseJournal),Row("Команда пилоту",command,send)));
        timer.Tick+=(_,_)=>RefreshData();timer.Start();
        FormClosed+=(_,_)=>{timer.Dispose();manager?.Dispose();};
    }
    [STAThread] static int Main(string[] args){
        ApplicationConfiguration.Initialize();
        if(args.Contains("--test")){
            var o=Settings("127.0.0.1",2302,"Lab","unit","");
            using var bot=new Bot(2,o);
            if(bot.CharName!="Lab02"||bot.Account!="unit-002"||o.AutoLaunch||o.ChatReplies)return 1;
            try{Settings("localhost",2302,"bad name","unit","");return 2;}catch(ArgumentException){}
            byte[] ini=System.Text.Encoding.ASCII.GetBytes("[Faction]\nnickname = test\nbase = Li01_10_Base\npackage = starter\npilot = trent\n[Package]\nnickname=starter\n[Pilot]\nnickname=trent");
            if(StartData.Parse(ini)[1]!="Li01_10_Base")return 3;
            try{StartData.Parse(ini[..50]);return 4;}catch(InvalidDataException){}
            using var ui=new PanelForm();
            ui.Show();
            Application.DoEvents();
            if(ui.tabs.TabCount!=5||ui.tabs.SelectedTab!=ui.pilotsPage||ui.pilots.Height<150||ui.log.Visible)return 5;
            ui.Write("offline UI pulse");
            ui.DrainJournal();
            if(ui.log.TextLength!=0||!ui.journalPage.Text.StartsWith("Журнал ("))return 6;
            ui.tabs.SelectedTab=ui.journalPage;
            Application.DoEvents();
            if(!ui.log.Visible||!ui.log.Text.Contains("offline UI pulse")||ui.log.Height<140)return 7;
            ui.pauseJournal.Checked=true;
            ui.Write("offline paused pulse");
            ui.DrainJournal();
            if(ui.log.Text.Contains("offline paused pulse"))return 8;
            ui.pauseJournal.Checked=false;
            if(!ui.log.Text.Contains("offline paused pulse"))return 9;
            ui.Size=ui.MinimumSize;
            Application.DoEvents();
            if(ui.log.Height<140)return 10;
            ui.tabs.SelectedTab=ui.fieldPage;
            Application.DoEvents();
            if(!ui.visor.Visible||ui.visor.Height<90)return 11;
            var sample=new RockInspectionSnapshot(default,150,default,default,
                [new RockMarker(1,new(0,0,-60),default,3)],1,57,"Тест"){Mining=new(1,1,1,46,382,false,"Груз")};
            ui.visor.ShowField(sample);
            using var image=new Bitmap(ui.visor.Width,ui.visor.Height);
            foreach(var overview in new[]{false,true}){
                ui.visor.UseOverview(overview);ui.visor.DrawToBitmap(image,ui.visor.ClientRectangle);
            }
            ui.Close();return 0;
        }
        Application.Run(new PanelForm());return 0;
    }
}
