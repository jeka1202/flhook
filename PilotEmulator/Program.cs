using FLTestClient;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

sealed class PanelForm : Form {
    readonly TextBox host=new(){Text="127.0.0.1",Width=155}, password=new(){UseSystemPasswordChar=true,Width=105}, prefix=new(){Text="LabPilot",Width=110}, command=new(){Width=365,MaxLength=160,Text="/wallet balance"};
    readonly NumericUpDown count=new(){Minimum=1,Maximum=8,Value=2,Width=52},port=new(){Minimum=1,Maximum=65535,Value=2302,Width=75};
    readonly ListView pilots=new(){Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false};
    readonly TextBox log=new(){Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.FromArgb(17,30,45),ForeColor=Color.LightCyan};
    readonly ConcurrentQueue<string> messages=new();
    readonly System.Windows.Forms.Timer timer=new(){Interval=300};
    BotManager? manager;
    static FlowLayoutPanel Row(params object[] parts){
        var row=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true};
        foreach(var part in parts)row.Controls.Add(part as Control??new Label{Text=part.ToString(),AutoSize=true,Margin=new Padding(5,8,3,3)});
        return row;
    }
    static Button Btn(string label,Action action){
        var b=new Button{AutoSize=true,Text=label};
        b.Click+=(_,_)=>action();return b;
    }
    static string Identity(string name){
        var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FLPilot");
        Directory.CreateDirectory(dir);
        var path=Path.Combine(dir,"test.id");
        if(!File.Exists(path)){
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
    void Write(string s)=>messages.Enqueue($"{DateTime.Now:HH:mm:ss}  {s}");
    void Act(Action<Bot> fn){
        if(manager==null||pilots.SelectedItems.Count!=1){Write("Выберите одного пилота.");return;}
        int index=(int)pilots.SelectedItems[0].Tag!;
        manager.Post(m=>{
            if(m.Find(index) is not Bot b||!b.IsInGame){Write("Пилот ещё не в игре.");return;}
            fn(b);
        });
    }
    void Send(string s){if(s.Length>0)Act(b=>b.Say(s));}
    void RefreshData(){
        foreach(var s in manager?.Snapshots??Array.Empty<BotSnapshot>()){
            var key=s.Index.ToString();
            var item=pilots.Items[key];
            if(item==null){
                item=new ListViewItem(new[]{s.Name,"","","","",""}){Name=key,Tag=s.Index};
                pilots.Items.Add(item);
                if(pilots.Items.Count==1)item.Selected=true;
            }
            string[] values={s.Name,s.State.ToString(),s.ClientId.ToString(),s.Cash.ToString("N0"),s.BaseId.ToString("X8"),s.PingMs.ToString()};
            for(int i=0;i<values.Length;i++)if(item.SubItems[i].Text!=values[i])item.SubItems[i].Text=values[i];
        }
        if(log.TextLength>60000)log.Clear();
        for(int i=0;i<80&&messages.TryDequeue(out var line);i++)log.AppendText(line+Environment.NewLine);
    }
    PanelForm(){
        Text="FLPilot 0.3   /   Тестовый сервер Freelancer";
        ClientSize=new Size(1000,700);MinimumSize=new Size(880,510);
        var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(12)};
        foreach(int h in new[]{48,48,48,48,180,48,30,0})grid.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));
        Controls.Add(grid);
        grid.Controls.Add(Row("Сервер",host,"Порт",port,"Пароль",password,"Префикс",prefix,"Пилотов",count));
        var faction=new TextBox{Text="new_player",Width=120};
        var home=new TextBox{Text="li01_01_base",Width=125};
        var package=new TextBox{Text="ge_fighter",Width=115};
        var pilot=new TextBox{Text="trent",Width=85};
        var fresh=new CheckBox{Text="Новый профиль",AutoSize=true};
        var config=Row("Фракция",faction,"База",home,"Пакет",package,"Пилот",pilot,fresh);
        grid.Controls.Add(config);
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
        var files=Row("Первый №",first,Btn("Выбрать newcharacter.ini",()=>{
            using var d=new OpenFileDialog{Filter="newcharacter.ini|newcharacter.ini|INI|*.ini"};
            if(d.ShowDialog()==DialogResult.OK)LoadFile(d.FileName);
        }),path);
        grid.Controls.Add(files);
        foreach(var field in new[]{faction,home,package,pilot})field.ReadOnly=true;
        if(StartData.Detect() is string autoPath)LoadFile(autoPath);
        else Write("Для создания выберите DATA/CHARACTERS/newcharacter.ini сервера. Доступен вход к существующим пилотам.");
        var start=Btn("Подключить",()=>{});
        var stop=Btn("Отключить всех",()=>{});
        stop.Enabled=false;
        void Connected(bool yes){
            grid.GetControlFromPosition(0,0)!.Enabled=start.Enabled=!yes;stop.Enabled=yes;config.Enabled=files.Enabled=!yes;
        }
        start.Click+=(_,_)=>{
            try{
                var o=Settings(host.Text.Trim(),(int)port.Value,prefix.Text,Identity(prefix.Text),password.Text);
                if(fresh.Checked){
                    o.AccountPrefix=Identity("short:"+prefix.Text)[..10];
                    o.NamePrefix=prefix.Text[..Math.Min(9,prefix.Text.Length)]+Identity("display:"+prefix.Text)[..4];
                }
                o.Faction=faction.Text.Trim();o.Base=home.Text.Trim();o.Package=package.Text.Trim();o.Pilot=pilot.Text.Trim();
                if(new[]{o.Faction,o.Base,o.Package,o.Pilot}.Any(x=>!Regex.IsMatch(x,@"^[a-zA-Z0-9_-]{1,63}$")))throw new ArgumentException("Проверьте стартовые параметры.");
                int n=(int)count.Value,begin=(int)first.Value;
                if(begin+n>100)throw new ArgumentException("Последний номер должен быть до 99.");
                o.AllowRegistration=ready;
                if(ready)StartData.CheckTemplate(path.Text);
                else Write("Только выбор существующего персонажа. Создание отключено.");
                manager=new BotManager(o){StaggerSeconds=1.5};
                manager.Logged+=(b,level,line)=>Write($"[{b?.CharName}] {line}");
                manager.ChatReceived+=(b,msg)=>Write($"[{b.CharName}] ← {msg.Text}");
                Connected(true);manager.Post(m=>m.AddBots(begin,n));
            }catch(Exception ex){Write(ex.Message);manager?.Dispose();manager=null;Connected(false);}
        };
        stop.Click+=(_,_)=>{manager?.Dispose();manager=null;pilots.Items.Clear();Connected(false);Write("Сеанс завершён.");};
        grid.Controls.Add(Row(start,stop,"Используйте тестовый сервер. Созданные персонажи сохраняются."));
        foreach(var c in new[]{"Пилот","Состояние","ID","Кредиты","База (ID)","Пинг, мс"})pilots.Columns.Add(c,138);
        grid.Controls.Add(pilots);
        grid.Controls.Add(Row(Btn("Баланс",()=>Send("/wallet balance")),Btn("Вылет",()=>Act(b=>b.Launch())),command,Btn("Отправить от имени пилота",()=>Send(command.Text.Trim()))));
        grid.Controls.Add(Row("Журнал событий и ответы сервера   •   Кредиты в таблице — локальный баланс клиента"));
        grid.Controls.Add(log);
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
            using var ui=new PanelForm();ui.Show();Application.DoEvents();ui.Close();return 0;
        }
        Application.Run(new PanelForm());return 0;
    }
}
