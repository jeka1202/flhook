using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
partial class Editor {
 const int MaxPages=16,MaxControls=96;
 readonly Timer debounce=new Timer{Interval=380};
 readonly ToolStripButton liveToggle=new ToolStripButton("Live F11"){CheckOnClick=true,ToolTipText="Выбрать EXE игры и обновлять макет после изменений"};
 readonly ToolStripStatusLabel liveStatus=new ToolStripStatusLabel();
 string liveFile;
 void LiveInit(StatusStrip status){
  bar.Items.Insert(0,liveToggle);status.Items.Insert(0,liveStatus);
  liveToggle.CheckedChanged+=delegate{
   debounce.Stop();liveFile=null;liveStatus.Text="";
   if(!liveToggle.Checked)return;
   using(var d=new OpenFileDialog{Title="Выберите Freelancer.exe тестового клиента",Filter="Freelancer|Freelancer.exe"}){
    if(d.ShowDialog()!=DialogResult.OK){liveToggle.Checked=false;return;}
    liveFile=Path.Combine(Path.GetDirectoryName(d.FileName),"FLNativeUI.live");
   }
   if(textures.Count==0)try{ReadArt(Path.Combine(Path.GetDirectoryName(liveFile),"Freelancer.exe"));}catch(IOException){}
   Publish();
  };
  debounce.Tick+=delegate{debounce.Stop();Publish();};
  FormClosed+=delegate{debounce.Dispose();};
 }
 void ScheduleLive(){
  if(liveFile==null)return;
  debounce.Stop();debounce.Start();
 }
 static void AtomicLive(string file,byte[] data){
  string tmp=file+"."+Guid.NewGuid()+".tmp";
  try{
   File.WriteAllBytes(tmp,data);
   if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 void Publish(){
  if(liveFile==null)return;
  try{
   AtomicLive(liveFile,Snapshot());
   liveStatus.Text="Live • записано "+DateTime.Now.ToString("HH:mm:ss")+"   ";
  }catch(Exception ex){liveStatus.Text="Live • ошибка записи";liveToggle.Checked=false;MessageBox.Show(ex.Message+"\nLive остановлен. Предыдущий макет сохранён.");}
 }
 sealed class Piece {
  internal Rectangle rect;
  internal int kind,action;
  internal string[] text;
 }
 byte[] Snapshot(){
  p.Validate();
  var pieces=new List<Piece>();
  var fields=p.Items.Where(t=>t.Type==Kind.AssetSpace&&p.Shown(t)).ToArray();
  var field=store!=null?space:fields.FirstOrDefault(t=>selected!=null&&(selected==t||t.Name==selected.Space))??fields.FirstOrDefault();
  var loc=store!=null?places:p.Items.Where(t=>field!=null&&t.Space==field.Name&&t.Location()&&p.Shown(t)).OrderBy(t=>t.Role).ThenBy(t=>p.Box(t).Y).ToList();
  if(loc.Count>MaxPages)throw new Exception("В Live помещается до 16 источников.");
  bool game=p.Description=="StorageDemo06"&&store==null&&loc.Count==4&&loc[0].Role==LinkRole.Pilot&&loc[1].Role==LinkRole.Storage&&loc[2].Role==LinkRole.Container&&loc[3].Role==LinkRole.Container;
  var actions=new Dictionary<string,int>{{"ComboBox1",20},{"Button4",21},{"ProgressBar1",22},{"QuickSource",23},{"Minus",24},{"Plus",25},{"Max",26},{"PrevRow",27},{"NextRow",28},{"Qty",29},{"Feedback",30},{"PageRange",31},{"One",32}};
  if(game){
   int c,h;Slots(field,p.Box(field),out c,out h);
   game=c==3&&h==9&&actions.Keys.All(name=>p.Find(name)!=null&&p.Shown(p.Find(name)))&&loc.All(x=>x.Name=="PILOT"||x.Name=="Button1"||x.Name=="Button2"||x.Name=="Button3")&&p.Find("ComboBox1").Links==null&&p.Find("QuickSource").Links==null;
  }
  int pages=Math.Max(1,loc.Count);
  var model=store??(loc.Count==0?null:new Storage(loc.Select(t=>t.Text).ToArray(),loc.FindIndex(t=>t.Role==LinkRole.Pilot),loc.FindIndex(t=>t.Role==LinkRole.Storage)));
  int modelId=0;
  Action<Rectangle,int,int,Func<int,string>> add=(r,k,a,label)=>{
   if(r.Width<2||r.Height<2||r.X<0||r.Y<0||r.Right>800||r.Bottom>600)return;
   if(pieces.Count>=MaxControls)throw new Exception("В Live помещается до 96 элементов с учётом ячеек. Уменьшите сетку.");
   pieces.Add(new Piece{rect=r,kind=k+256*modelId,action=a,text=Enumerable.Range(0,pages).Select(label).ToArray()});
  };
  foreach(var i in p.Items.Where(t=>p.Shown(t))){
   modelId=Model(i);
   var r=p.Box(i);int n=loc.IndexOf(i);
   if(n>=0&&store!=null)r=Place(n);
   string label=i.Text;
   if(i.Type==Kind.AssetSpace){
    int cols,lines;var slots=Slots(i,r,out cols,out lines);
    if(field!=i||model==null){add(r,1,0,j=>i.Name);continue;}
    for(int k=0;k<slots.Length;k++){
     int idx=k;
     add(slots[k],i.CellStyle==BorderSkin.DoubleLine?8:i.CellStyle==BorderSkin.OccupiedOnly?9:2,game?100+k:0,j=>{
      var item=model.ItemsAt(j).ElementAtOrDefault(idx+(j==model.source?model.offset*cols:0));
      return item==null?"":(item==model.chosen?"> ":"")+item.name+" x "+item.qty;
     });
    }
   }else if(i.Type==Kind.Panel||i.Type==Kind.Window){
    add(r,3+(int)i.WindowStyle,0,j=>label);
   }else if(n>=0){
    add(r,i.DoubleBorder?7:1,n+1,j=>(n==j?"> ":"")+label);
   }else if(i.Type==Kind.Table||i.Type==Kind.ListBox){
    string[] rows=label.Split(';');int height=r.Height/rows.Length;
    for(int q=0;q<rows.Length;q++){
     string line=rows[q].Replace("|","   ");add(new Rectangle(r.X,r.Y+q*height,r.Width,height),0,0,j=>line);
    }
   }else if(i.Type==Kind.Separator){
    add(new Rectangle(r.X,r.Y+r.Height/2-1,r.Width,2),1,0,j=>"");
   }else{
    if(i.Type==Kind.ProgressBar)label=(model!=null&&i.Role==LinkRole.Capacity?"PILOT "+model.Used+" / 100":i.Percent+"%");
    if(i.Type==Kind.Slider)label=i.Percent+"%";
    if(i.Type==Kind.ScrollBar)label="";
    if(store!=null&&i==combo)label=ToName();
    if(i.Type==Kind.ComboBox||i.Role==LinkRole.SourceMenu)label+="  v";
    add(r,i.Type==Kind.Icon&&modelId!=0?10:i.Type==Kind.Label?0:i.DoubleBorder&&(i.Type==Kind.Button||i.Type==Kind.ComboBox)?7:1,game&&actions.ContainsKey(i.Name)?actions[i.Name]:0,j=>label);
   }
  }
  if(pieces.Count==0)throw new Exception("Нет видимых элементов.");
  using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
   w.Write(game?0x37554c46:0x37554c50);w.Write(pieces.Count);w.Write(pages);w.Write(model==null?0:model.source);
   foreach(var c in pieces){
    w.Write(c.rect.X);w.Write(c.rect.Y);w.Write(c.rect.Width);w.Write(c.rect.Height);w.Write(c.kind);w.Write(c.action);
    foreach(string str in c.text){
     var s=new string(str.Take(63).Select(ch=>ch<' '||ch=='<'||char.IsSurrogate(ch)?' ':ch).ToArray());
     w.Write(Encoding.Unicode.GetBytes(s.PadRight(64,'\0')));
    }
   }
   return stream.ToArray();
  }
 }
}
