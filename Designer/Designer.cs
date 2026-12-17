using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.ComponentModel;

public enum Kind { Window,Panel,Label,Button,TextBox,NumericBox,Slider,ScrollBar,ListBox,ComboBox,CheckBox,AssetSlot,Icon,Table,ProgressBar,Separator,AssetSpace }
public enum Align { Left,Center,Right }
public partial class Item {
 public string Name {get;set;}
 public Kind Type {get;set;}
 [Category("Layout")] public int X {get;set;}
 [Category("Layout")] public int Y {get;set;}
 [Category("Layout")] public int Width {get;set;}
 [Category("Layout")] public int Height {get;set;}
 [Category("Layout")] public string Parent {get;set;}
 [Category("Style")] public string Text {get;set;}
 [Category("Style")] public int FontSize {get;set;}
 [Category("Style")] public string RGB {get;set;}
 [Category("Style")] public Align Alignment {get;set;}
 [Category("Style")] public bool Visible {get;set;}
 [Category("Style")] public int Opacity {get;set;}
 [Category("Style")] public string Resource {get;set;}
 [Category("Events")] public string OnClick {get;set;}
 [Category("Events")] public string OnChange {get;set;}
 [Category("Events")] public string Notes {get;set;}
 public int Percent {get;set;}
 public Item(){Columns=3;Gap=8;RowHeight=32;Visible=true;Opacity=100;RGB="ACEAFF";FontSize=14;Alignment=Align.Center;Percent=35;Parent="";Text="";}
 public override string ToString(){return Name;}
}
public class Project {
 public int Version=1;
 public string Description="";
 public List<Item> Items=new List<Item>();
 public Item Find(string n){return Items.Find(i=>i.Name==n);}
 public Rectangle Box(Item i){
  Rectangle r=new Rectangle(i.X,i.Y,i.Width,i.Height);
  int depth=0;
  while(!String.IsNullOrEmpty(i.Parent)){
   i=Find(i.Parent);
   if(i==null||++depth>32)throw new Exception("Проверьте родителя и вложенность.");
   r.Offset(i.X,i.Y);
  }
  return r;
 }
 public bool Shown(Item i){return i.Visible&&(String.IsNullOrEmpty(i.Parent)||Shown(Find(i.Parent)));}
 public void Validate(){
  if(Version!=1||Items==null||Items.Count>500)throw new Exception("Нужен .flui v1, до 500 элементов.");
  var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(Item i in Items){
   if(i==null||!System.Text.RegularExpressions.Regex.IsMatch(i.Name??"",@"^[a-zA-Z_][a-zA-Z_0-9]{0,63}\z")||!names.Add(i.Name))throw new Exception("Нужно уникальное имя латиницей без пробелов.");
   if(!Enum.IsDefined(typeof(WindowSkin),i.WindowStyle)||!Enum.IsDefined(typeof(BorderSkin),i.CellStyle)||i.Width<2||i.Height<2||i.Width>800||i.Height>600||i.X<0||i.Y<0||i.X>800||i.Y>600||
    i.FontSize<6||i.FontSize>100||i.Percent<0||i.Percent>100||i.Opacity<0||i.Opacity>100||i.Text==null||
    !Enum.IsDefined(typeof(Kind),i.Type)||!Enum.IsDefined(typeof(Align),i.Alignment)||
    !System.Text.RegularExpressions.Regex.IsMatch(i.RGB??"",@"^[0-9a-fA-F]{6}\z"))throw new Exception("Проверьте размер, RGB (6 знаков) и проценты.");
  }
  foreach(Item i in Items){
   var r=Box(i);
   if(r.Right>800||r.Bottom>600)throw new Exception(i.Name+" выходит за пределы холста 800 × 600.");
  }
 }
 static JavaScriptSerializer Json(){return new JavaScriptSerializer();}
 public string Save(){Validate();return Json().Serialize(this);}
 public static Project Load(string s){var p=Json().Deserialize<Project>(s);p.Validate();return p;}
 public Item Add(Kind k,string n,string parent,int x,int y,int w,int h,string text){
  Item i=new Item{Type=k,Name=n,Parent=parent,X=x,Y=y,Width=w,Height=h,Text=text};
  Items.Add(i);return i;
 }
 public static Project Bank(){
  var p=new Project();
  p.Description="Local Int32 / Extended Int64. Проверка остатка и лимитов на сервере. Карты со счёта Extended поступают на склад.";
  p.Add(Kind.Panel,"Local","",10,92,260,300,"LOCAL WALLET");
  p.Add(Kind.Panel,"Extended","",530,92,260,300,"EXTENDED WALLET");
  p.Add(Kind.Panel,"Cards","",270,80,260,324,"CREDIT SIRIUS CARD");
  p.Add(Kind.Panel,"History","",42,410,716,174,"TRANSACTION HISTORY");
  foreach(string n in new[]{"Local","Extended"}){
   bool l=n=="Local";
   p.Add(Kind.Label,n+"Caption",n,10,42,240,20,l?"Pilot credits":"Account credits");
   p.Add(Kind.Label,n+"Balance",n,10,66,240,32,l?"$952,869,533":"$8,450,000,000").FontSize=21;
   p.Add(Kind.Label,n+"Prompt",n,10,110,240,22,"Transfer amount");
   p.Add(l?Kind.Label:Kind.NumericBox,n+"Amount",n,20,138,220,30,l?"$250,000,000":"100,000,000");
   p.Add(Kind.Button,l?"Deposit":"Withdraw",n,40,222,180,34,l?"TRANSFER   →":"←   TRANSFER").OnClick=l?"DepositCredits":"WithdrawCredits";
  }
  var slider=p.Add(Kind.Slider,"TransferSlider","Local",20,170,220,20,"");
  slider.Percent=26;slider.OnChange="UpdateAmount";
  p.Add(Kind.Label,"Limits","Local",20,192,220,18,"0                         952,869,533").FontSize=12;
  p.Add(Kind.Label,"MaxCash","Extended",10,264,240,20,"Local limit  2,147,483,647").FontSize=12;
  p.Add(Kind.Label,"Source","Cards",10,34,240,22,"From Extended Wallet");
  string[] amounts={"10,000","100,000","1,000,000","100,000,000"};
  for(int j=0;j<4;j++){
   var a=p.Add(Kind.AssetSlot,"Card"+j,"Cards",28,60+j*32,204,29,"$"+amounts[j]);
   a.OnClick="SelectCard";if(j==2)a.RGB="FFE042";
  }
  p.Add(Kind.NumericBox,"Quantity","Cards",40,194,180,24,"Quantity    1");
  p.Add(Kind.Label,"Total","Cards",20,220,220,22,"Total   $1,000,000");
  p.Add(Kind.Button,"ConvertCard","Cards",40,248,180,34,"CONVERT").OnClick="IssueToWarehouse";
  p.Add(Kind.Label,"Destination","Cards",20,286,220,22,"Delivery to Warehouse");
  p.Add(Kind.Table,"Transactions","History",22,38,650,116,"TIME|TRANSACTION|AMOUNT|STATUS;19:42|Extended → Warehouse|$1,000,000|Completed;19:38|Local → Extended|$250,000,000|Completed;19:30|Extended → Local|$100,000,000|Completed");
  p.Add(Kind.ScrollBar,"Scroll","History",682,38,12,116,"");
  return p;
 }
}
class Surface:Panel {public Surface(){DoubleBuffered=true;ResizeRedraw=true;}}
partial class Editor:Form {
 Project p=Project.Bank();
 Surface canvas=new Surface();
 Panel view=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Color.FromArgb(20,26,39)};
 PropertyGrid grid=new PropertyGrid{Dock=DockStyle.Fill,HelpVisible=false};
 TreeView tree=new TreeView{Dock=DockStyle.Fill,HideSelection=false};
 ToolStrip bar=new ToolStrip{GripStyle=ToolStripGripStyle.Hidden};
 ToolStripComboBox resolution=new ToolStripComboBox(),zoom=new ToolStripComboBox();
 ToolStripButton snap=new ToolStripButton("Сетка"),preview=new ToolStripButton("Просмотр");
 ToolStripStatusLabel info=new ToolStripStatusLabel();
 Stack<string> undo=new Stack<string>(),redo=new Stack<string>();
 Item selected;
 string path="",saved="",last="",before;
 bool busy,drag,size;
 Point start;
 Rectangle origin;
 float sx,sy;
 public Editor(){
  Width=1270;Height=830;MinimumSize=new Size(950,620);StartPosition=FormStartPosition.CenterScreen;
  var left=new SplitContainer{Dock=DockStyle.Left,Width=164,Orientation=Orientation.Horizontal,Height=740,SplitterDistance=385};
  var palette=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,Font=new Font("Segoe UI",10)};
  foreach(Kind k in Enum.GetValues(typeof(Kind)))palette.Items.Add(k);
  left.Panel1.Controls.Add(palette);left.Panel2.Controls.Add(tree);
  var right=new Panel{Dock=DockStyle.Right,Width=246};right.Controls.Add(grid);
  view.Controls.Add(canvas);
  Controls.Add(view);Controls.Add(left);Controls.Add(right);Controls.Add(bar);
  var status=new StatusStrip();status.Items.Add(info);Controls.Add(status);
  Btn("Графика",Gallery);Btn("Тема",ApplyTheme);Btn("Рамки",SetupSkins);Btn("Привязки",BindSelected);Btn("Склад",LoadStorage);Btn("Новый",()=>Replace(new Project(),""));Btn("Банк",()=>Replace(Project.Bank(),""));
  Btn("Открыть",OpenFile);Btn("Сохранить",()=>Write(false));Btn("Копия файла",()=>Write(true));
  Btn("↶",()=>History(undo,redo));Btn("↷",()=>History(redo,undo));Btn("Дубль",Duplicate);Btn("Удалить",Remove);
  Btn("↑",()=>Layer(1));Btn("↓",()=>Layer(-1));
  snap.CheckOnClick=preview.CheckOnClick=true;snap.Checked=true;bar.Items.Add(snap);bar.Items.Add(preview);
  snap.CheckedChanged+=delegate{canvas.Invalidate();};preview.CheckedChanged+=delegate{grid.Enabled=left.Enabled=!preview.Checked;StartPreview();ScheduleLive();};
  canvas.MouseWheel+=(s,e)=>ScrollStorage(World(e.Location),-Math.Sign(e.Delta));
  view.MouseWheel+=(s,e)=>ScrollStorage(World(canvas.PointToClient(view.PointToScreen(e.Location))),-Math.Sign(e.Delta));
  Combo(resolution,new[]{"800x600","1024x768","1280x720","1920x1080","2560x1440"});
  Combo(zoom,new[]{"Fit","50","75","100","125","150","200"});
  view.Resize+=delegate{ScaleView();};
  palette.DoubleClick+=delegate{if(palette.SelectedIndex>=0)Add((Kind)palette.SelectedItem,new Point(300,260));};
  palette.MouseMove+=(s,e)=>{if(e.Button==MouseButtons.Left&&palette.SelectedIndex>=0)palette.DoDragDrop(palette.SelectedItem.ToString(),DragDropEffects.Copy);};
  canvas.AllowDrop=true;
  canvas.DragEnter+=(s,e)=>{if(!preview.Checked&&e.Data.GetDataPresent(typeof(string)))e.Effect=DragDropEffects.Copy;};
  canvas.DragDrop+=(s,e)=>{Kind k;if(!preview.Checked&&Enum.TryParse((string)e.Data.GetData(typeof(string)),out k)&&Enum.IsDefined(typeof(Kind),k))Add(k,World(canvas.PointToClient(new Point(e.X,e.Y))));};
  canvas.Paint+=(s,e)=>Draw(e.Graphics);
  canvas.MouseDown+=Down;canvas.MouseMove+=MoveItem;canvas.MouseUp+=delegate{Finish();};
  canvas.MouseCaptureChanged+=delegate{Finish();};
  tree.AfterSelect+=(s,e)=>{if(!busy)SelectItem(e.Node.Tag as Item);};
  grid.PropertyValueChanged+=(s,e)=>{
   if(e.ChangedItem.PropertyDescriptor.Name=="Name")
    foreach(var i in p.Items){if(i.Parent==(string)e.OldValue)i.Parent=selected.Name;i.Retarget((string)e.OldValue,selected.Name);}
   if(e.ChangedItem.PropertyDescriptor.Name=="Type"){
    foreach(var x in p.Items)x.Retarget(selected.Name,null);
    selected.Unlink();
   }
   Commit();
  };
  FormClosing+=(s,e)=>{e.Cancel=!Discard();};
  Shown+=delegate{ScaleView();};
  FormClosed+=delegate{ClearArt();};
  LiveInit(status);ResetProject(p,"");LoadStorage();
 }
 void LoadStorage(){
  try{Replace(Project.Load(File.ReadAllText(Path.Combine(Application.StartupPath,"STORAGE.flui"))),"");}
  catch(Exception ex){MessageBox.Show(ex.Message);}
 }
 void Btn(string title,Action action){bar.Items.Add(title,null,delegate{if(preview.Checked)preview.Checked=false;action();});}
 void Combo(ToolStripComboBox c,string[] values){
  c.DropDownStyle=ComboBoxStyle.DropDownList;c.AutoSize=false;c.Width=c==zoom?62:104;
  c.Items.AddRange(values);c.SelectedIndex=0;bar.Items.Add(c);c.SelectedIndexChanged+=delegate{ScaleView();};
 }
 void ScaleView(){
  if(resolution.SelectedIndex<0||zoom.SelectedIndex<0)return;
  var a=resolution.Text.Split('x');int w=int.Parse(a[0]),h=int.Parse(a[1]);
  float z=zoom.SelectedIndex==0?Math.Max(.05f,Math.Min((view.Width-14f)/w,(view.Height-14f)/h)):int.Parse(zoom.Text)/100f;
  canvas.Size=new Size((int)(w*z),(int)(h*z));sx=canvas.Width/800f;sy=canvas.Height/600f;
  canvas.Location=new Point(Math.Max(0,(view.ClientSize.Width-canvas.Width)/2)+view.AutoScrollPosition.X,Math.Max(0,(view.ClientSize.Height-canvas.Height)/2)+view.AutoScrollPosition.Y);
  canvas.Invalidate();
 }
 void SelectItem(Item i){
  selected=i;grid.SelectedObject=i;busy=true;tree.SelectedNode=i==null?null:tree.Nodes.Find(i.Name,true).FirstOrDefault();busy=false;
  info.Text=i==null?"Перетащите элемент на холст  •  Ctrl+D — дубль  •  Ctrl+Z/Y — история  •  Проект 800 × 600":i.Name+"   X "+i.X+"   Y "+i.Y+"   "+i.Width+" × "+i.Height+"    •    Alt — без сетки";
  canvas.Invalidate();
 }
 void RefreshTree(){
  busy=true;tree.BeginUpdate();tree.Nodes.Clear();
  var map=p.Items.ToDictionary(i=>i.Name,i=>new TreeNode(i.Name){Tag=i,Name=i.Name});
  foreach(var i in p.Items)(String.IsNullOrEmpty(i.Parent)?tree.Nodes:map[i.Parent].Nodes).Add(map[i.Name]);
  tree.ExpandAll();tree.EndUpdate();busy=false;
  Text="FLNativeUI Designer 0.7   /   "+(path==""?"Без имени":Path.GetFileName(path))+(saved==last?"":" *");
  SelectItem(selected);ScheduleLive();
 }
 void Commit(){
  try{
   string now=p.Save();if(now!=last){undo.Push(last);redo.Clear();last=now;}
  }catch(Exception e){p=Project.Load(last);selected=null;MessageBox.Show(e.Message);}
  RefreshTree();
 }
 void History(Stack<string> from,Stack<string> to){
  if(from.Count==0)return;to.Push(last);p=Project.Load(last=from.Pop());selected=null;RefreshTree();
 }
 void ResetProject(Project project,string file){
  preview.Checked=false;p=project;path=file;last=saved=p.Save();undo.Clear();redo.Clear();selected=null;RefreshTree();
 }
 bool Discard(){
  if(saved==last)return true;
  var r=MessageBox.Show("Сохранить изменения?",Text,MessageBoxButtons.YesNoCancel);
  return r==DialogResult.No||(r==DialogResult.Yes&&Write(false));
 }
 void Replace(Project project,string file){if(Discard())ResetProject(project,file);}
 void OpenFile(){
  using(var d=new OpenFileDialog{Filter="FLNativeUI|*.flui"})if(d.ShowDialog()==DialogResult.OK)
   try{if(new FileInfo(d.FileName).Length>2097152)throw new Exception("Файл больше 2 МБ.");Replace(Project.Load(File.ReadAllText(d.FileName)),d.FileName);}
   catch(Exception e){MessageBox.Show(e.Message);}
 }
 bool Write(bool copy){
  string file=path;
  if(copy||file=="")using(var d=new SaveFileDialog{Filter="FLNativeUI|*.flui",DefaultExt="flui",FileName=path==""?(!p.Items.Any(z=>z.Type==Kind.AssetSpace)?"PilotBank.flui":"MyStorage.flui"):Path.GetFileName(path)}){
   if(d.ShowDialog()!=DialogResult.OK)return false;file=d.FileName;
  }
  try{
   string tmp=file+"."+Guid.NewGuid()+".tmp";File.WriteAllText(tmp,p.Save(),new UTF8Encoding(false));
   if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
   path=file;saved=last;RefreshTree();return true;
  }catch(Exception e){MessageBox.Show(e.Message);return false;}
 }
 string Unique(Kind k){int j=1;while(p.Items.Any(i=>String.Equals(i.Name,k.ToString()+j,StringComparison.OrdinalIgnoreCase)))j++;return k.ToString()+j;}
 void Add(Kind k,Point pt){
  if(preview.Checked)return;
  bool panel=k==Kind.Panel||k==Kind.Window;
  var parent=panel?null:p.Items.LastOrDefault(i=>(i.Type==Kind.Panel||i.Type==Kind.Window)&&p.Shown(i)&&p.Box(i).Contains(pt));
  int w=k==Kind.AssetSpace?360:panel?240:k==Kind.ScrollBar?14:150,h=k==Kind.AssetSpace?220:panel?180:k==Kind.Separator?4:k==Kind.Table||k==Kind.ListBox||k==Kind.ScrollBar?100:32;
  Rectangle r=parent==null?Rectangle.Empty:p.Box(parent);
  selected=p.Add(k,Unique(k),parent==null?"":parent.Name,Math.Max(0,Math.Min(800-w,Snap(pt.X))-r.X),Math.Max(0,Math.Min(600-h,Snap(pt.Y))-r.Y),w,h,k==Kind.Table?"A|B;1|2":k==Kind.ListBox?"One;Two;Three":k.ToString());
  Commit();
 }
 void Duplicate(){
  if(selected==null)return;
  var j=new JavaScriptSerializer();var i=j.Deserialize<Item>(j.Serialize(selected));i.Name=Unique(i.Type);if(i.Role!=LinkRole.Container&&i.Role!=LinkRole.Storage&&i.Role!=LinkRole.SourceMenu)i.Unlink();
  var r=p.Box(i);i.X+=Math.Min(10,800-r.Right);i.Y+=Math.Min(10,600-r.Bottom);p.Items.Add(i);selected=i;Commit();
 }
 void Remove(){
  if(selected==null)return;
  if(p.Items.Any(i=>i.Parent==selected.Name)){MessageBox.Show("Сначала перенесите или удалите дочерние элементы.");return;}
  foreach(var x in p.Items)x.Retarget(selected.Name,null);
  p.Items.Remove(selected);selected=null;Commit();
 }
 void Layer(int delta){
  if(selected==null)return;int n=p.Items.IndexOf(selected)+delta;if(n<0||n>=p.Items.Count)return;
  p.Items.Remove(selected);p.Items.Insert(n,selected);Commit();
 }
 protected override bool ProcessCmdKey(ref Message m,Keys k){
  if(k==(Keys.Control|Keys.S))return Write(false);
  if(k==(Keys.Control|Keys.O)){OpenFile();return true;}
  if(!preview.Checked&&!grid.ContainsFocus&&!drag){
   if(k==(Keys.Control|Keys.Z)){History(undo,redo);return true;}
   if(k==(Keys.Control|Keys.Y)){History(redo,undo);return true;}
   if(k==(Keys.Control|Keys.D)){Duplicate();return true;}
   if(k==Keys.Delete){Remove();return true;}
   if(selected!=null&&k>=Keys.Left&&k<=Keys.Down){
    selected.X+=k==Keys.Left?-1:k==Keys.Right?1:0;selected.Y+=k==Keys.Up?-1:k==Keys.Down?1:0;Commit();return true;
   }
  }
  return base.ProcessCmdKey(ref m,k);
 }
 int Snap(int x){return snap.Checked&&(ModifierKeys&Keys.Alt)==0?(int)Math.Round(x/5.0)*5:x;}
 Point World(Point pt){return new Point((int)Math.Round(pt.X/sx),(int)Math.Round(pt.Y/sy));}
 void Down(object s,MouseEventArgs e){
  if(e.Button!=MouseButtons.Left)return;
  if(preview.Checked){view.Focus();StorageClick(World(e.Location));ScheduleLive();return;}
  view.Focus();start=World(e.Location);
  SelectItem(p.Items.LastOrDefault(i=>p.Shown(i)&&p.Box(i).Contains(start)));
  if(selected==null)return;
  origin=p.Box(selected);size=start.X>=origin.Right-10&&start.Y>=origin.Bottom-10;
  drag=true;canvas.Capture=true;before=last;
 }
 void MoveItem(object s,MouseEventArgs e){
  if(!drag||selected==null)return;var pt=World(e.Location);int dx=pt.X-start.X,dy=pt.Y-start.Y;
  if(size){selected.Width=Math.Min(800-origin.X,Math.Max(4,Snap(origin.Width+dx)));selected.Height=Math.Min(600-origin.Y,Math.Max(4,Snap(origin.Height+dy)));}
  else{
   var r=p.Box(selected);int bx=r.X-selected.X,by=r.Y-selected.Y;
   selected.X=Math.Max(0,Math.Min(800-origin.Width,Snap(origin.X+dx))-bx);
   selected.Y=Math.Max(0,Math.Min(600-origin.Height,Snap(origin.Y+dy))-by);
  }
  canvas.Invalidate();
 }
 void Finish(){if(!drag)return;drag=false;canvas.Capture=false;if(last==before)Commit();}
 static void Caption(Graphics g,Item i,string t,Rectangle r,Brush b){
  using(var f=new Font("Arial Narrow",i.FontSize,FontStyle.Regular,GraphicsUnit.Pixel))
  using(var fmt=new StringFormat{Alignment=(StringAlignment)i.Alignment,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
   g.DrawString(t,f,b,r,fmt);
 }
 void Draw(Graphics g){
  g.Clear(Color.FromArgb(11,20,33));g.ScaleTransform(sx,sy);
  g.SmoothingMode=SmoothingMode.AntiAlias;
  foreach(var i in p.Items){
   if(!p.Shown(i)||Dynamic(i))continue;
   Rectangle r=p.Box(i);int x=r.X,y=r.Y,w=r.Width,h=r.Height,u=r.Right-1,v=r.Bottom-1,m=y+h/2;
   int alpha=i.Opacity*255/100;
   var state=g.Save();g.SetClip(r);
   using(var b=new SolidBrush(Color.FromArgb(alpha,ColorTranslator.FromHtml("#"+i.RGB))))
   using(var pen=new Pen(b,1.3f))
   using(var fill=new SolidBrush(Color.FromArgb(alpha*9/10,20,19,57)))
   using(var edge=new Pen(Color.FromArgb(alpha,35,190,222),1.5f)){
    switch(i.Type){
     case Kind.AssetSpace:
      g.FillRectangle(fill,r);g.DrawRectangle(edge,x,y,w-1,h-1);
      int slotColumns,lines;
      foreach(var slot in Slots(i,r,out slotColumns,out lines)){
       PaintArt(g,i,slot);g.DrawRectangle(edge,slot.X,slot.Y,slot.Width-1,slot.Height-1);
       if(i.CellStyle==BorderSkin.DoubleLine&&slot.Width>10&&slot.Height>10)g.DrawRectangle(pen,slot.X+3,slot.Y+3,slot.Width-7,slot.Height-7);
      }
      Caption(g,i,"ASSET SPACE  /  "+slotColumns+" × "+lines,r,b);break;
     case Kind.Panel:case Kind.Window:
      Skin(g,r,i.WindowStyle,i.Opacity);PaintArt(g,i,r);
      Caption(g,i,i.Text,new Rectangle(x,y+8,w,26),b);break;
     case Kind.Separator:g.DrawLine(pen,x,m,u,m);break;
     case Kind.Slider:case Kind.ProgressBar:
      int thickness=i.Type==Kind.Slider?Math.Min(h,8):h;
      int step=(w-1)*i.Percent/100;
      g.DrawRectangle(pen,x,m-thickness/2,w-1,thickness-1);
      g.FillRectangle(b,x,m-thickness/2,step,thickness);
      if(i.Type==Kind.Slider)g.FillRectangle(b,x+Math.Min(w-8,Math.Max(0,step-4)),y,8,h);break;
     case Kind.ScrollBar:g.DrawRectangle(pen,x,y,w-1,h-1);g.FillRectangle(b,x,y+3*h*i.Percent/400,w,h/4);break;
     case Kind.ListBox:case Kind.Table:
      var rows=i.Text.Split(';');int rh=Math.Max(1,h/rows.Length);
      for(int j=0;j<rows.Length;j++){
       string[] cols=rows[j].Split('|');int cx=x;
       for(int z=0;z<cols.Length;z++){
        int cw=cols.Length==4?w*new[]{15,39,26,20}[z]/100:w/cols.Length;
        Caption(g,i,cols[z],new Rectangle(cx,y+j*rh,cw,rh),b);cx+=cw;
       }
       g.DrawLine(edge,x,y+j*rh,u,y+j*rh);
      }
      g.DrawRectangle(pen,x,y,w-1,h-1);break;
     case Kind.Label:Caption(g,i,i.Text,r,b);break;
     default:
      g.FillRectangle(fill,r);g.DrawRectangle(pen,x,y,w-1,h-1);
      if(i.DoubleBorder&&(i.Type==Kind.Button||i.Type==Kind.ComboBox)&&w>10&&h>10)g.DrawRectangle(edge,x+3,y+3,w-7,h-7);
      PaintArt(g,i,r);
      string t=i.Text;
      if(i.Type==Kind.AssetSlot){g.DrawRectangle(pen,x+3,y+2,Math.Max(1,h-5),Math.Max(1,h-5));Caption(g,i,"S",new Rectangle(x,y,h,h),b);}
      if(i.Type==Kind.ComboBox)t+="   ▼";
      if(i.Type==Kind.CheckBox)t="☐  "+t;
      Caption(g,i,t,r,b);break;
    }
   }
   g.Restore(state);
  }
  if(preview.Checked){StorageDraw(g);return;}
  Guide(g);
  if(snap.Checked)using(var dot=new SolidBrush(Color.FromArgb(60,134,203,255)))
   for(int x=0;x<800;x+=10)for(int y=0;y<600;y+=10)g.FillRectangle(dot,x,y,1,1);
  if(selected!=null){
   Rectangle r=p.Box(selected);
   g.DrawRectangle(Pens.Gold,r);g.FillRectangle(Brushes.Gold,r.Right-8,r.Bottom-8,8,8);
   using(var line=new Pen(Color.FromArgb(115,255,213,65)){DashStyle=DashStyle.Dash}){
    g.DrawLine(line,0,r.Y,800,r.Y);g.DrawLine(line,r.X,0,r.X,600);
   }
  }
 }
 static void Check(bool ok){if(!ok)throw new Exception("Test failed");}
 public static void Test(){
  using(var e=new Editor()){
   e.Show();Application.DoEvents();
   e.resolution.SelectedIndex=0;e.zoom.SelectedItem="100";e.ScaleView();
   foreach(WindowSkin style in Enum.GetValues(typeof(WindowSkin))){
    e.p.Find("Window1").WindowStyle=style;
    Check(Project.Load(e.p.Save()).Find("Window1").WindowStyle==style);
    Check(BitConverter.ToInt32(e.Snapshot(),32)==3+(int)style);
    using(var img=new Bitmap(800,600))using(var g=Graphics.FromImage(img))e.Draw(g);
   }
   e.p.Find("Window1").WindowStyle=WindowSkin.NeuroNet;
   bool refused=false;
   try{Variant(new byte[31896],true);}catch(InvalidDataException){refused=true;}
   Check(refused);
   e.TestGallery();
   string layout=e.p.Save();AtomicLive("FLNativeUI.live",e.Snapshot());AtomicLive("FLNativeUI.live",e.Snapshot());e.preview.Checked=true;
   Check(e.store!=null&&e.columns==3&&e.store.Used==35);
   e.StorageClick(new Point(70,160));Check(e.store.source==1&&e.store.target==0);
   e.ScrollStorage(new Point(300,300),1);Check(e.store.offset==1);
   e.ScrollStorage(new Point(300,300),-1);e.StorageClick(new Point(260,160));
   Check(!e.Snapshot().SequenceEqual(File.ReadAllBytes("FLNativeUI.live")));Check(e.store.Max==65&&!e.store.Move(66)&&!e.store.Move(0)&&e.store.Move(65)&&e.store.Used==100);
   e.store.chosen=e.store.Current[0];Check(!e.store.Move(1));
   e.store.target=2;Check(e.store.Move(35)&&e.store.Count("Food")==100);
   e.store.Select(2);e.store.target=3;e.store.chosen=e.store.Current[0];
   Check(e.store.Move(60)&&e.store.Count("Water")==165&&layout==e.p.Save());
   e.store.Select(1);
   using(var img=new Bitmap(800,600)){using(var g=Graphics.FromImage(img))e.Draw(g);img.Save("StoragePreview.png");}
   var custom=new Project();
   custom.Add(Kind.AssetSpace,"Bay","",220,30,380,260,"");
   var ship=custom.Add(Kind.Button,"MyShip","",10,10,100,32,"SHIP");
   ship.Role=LinkRole.Pilot;ship.Space="Bay";
   var depot=custom.Add(Kind.Button,"Depot","",10,60,100,32,"BASE");
   depot.Role=LinkRole.Storage;depot.Space="Bay";
   var bin=custom.Add(Kind.Button,"Bag","",10,100,100,32,"BAG");
   bin.Role=LinkRole.Container;bin.Space="Bay";
   var menu=custom.Add(Kind.Button,"Choose","",10,150,120,32,"OPEN");
   menu.Role=LinkRole.SourceMenu;menu.Space="Bay";menu.Links=new[]{"Bag"};
   var target=custom.Add(Kind.ComboBox,"Destination","",10,200,140,32,"");
   target.Role=LinkRole.Destination;target.Space="Bay";target.Links=new[]{"Depot"};
   bin.Name="NewBag";foreach(var item in custom.Items)item.Retarget("Bag",bin.Name);
   e.ResetProject(Project.Load(custom.Save()),"");e.preview.Checked=true;
   Check(e.store!=null&&e.store.target==1&&e.Options(e.p.Find("Choose"),false).SequenceEqual(new[]{2}));
   e.StorageClick(new Point(30,72));Check(e.store.source==1&&e.store.target==-1);
   e.ChangeSource(2);Check(e.store.source==2&&e.store.target==1);
   using(var pic=new Bitmap(800,600))using(var gg=Graphics.FromImage(pic))e.Draw(gg);
   e.ResetProject(Project.Bank(),"");
   string s=e.p.Save();File.WriteAllText("PilotBank.flui",s,new UTF8Encoding(false));
   var q=Project.Load(File.ReadAllText("PilotBank.flui"));
   Check(q.Find("Deposit").OnClick=="DepositCredits"&&q.Box(q.Find("Deposit")).X==50&&q.Save()==s);
   q.Find("Local").Parent="Deposit";bool rejected=false;
   try{q.Validate();}catch{rejected=true;}Check(rejected);
   e.preview.Checked=true;
   foreach(string res in new[]{"800x600","1024x768","1280x720","1920x1080","2560x1440"}){
    e.resolution.SelectedItem=res;e.zoom.SelectedItem="100";e.ScaleView();
    using(var img=new Bitmap(e.canvas.Width,e.canvas.Height)){
     using(var g=Graphics.FromImage(img))e.Draw(g);
     if(res=="800x600")img.Save("PilotBank.png");
    }
   }
   e.preview.Checked=false;e.resolution.SelectedIndex=0;e.ScaleView();
   e.Down(null,new MouseEventArgs(MouseButtons.Left,1,70,325,0));
   e.MoveItem(null,new MouseEventArgs(MouseButtons.Left,1,80,330,0));e.Finish();
   Check(e.p.Find("Deposit").X==50);e.History(e.undo,e.redo);Check(e.p.Save()==s);
   e.History(e.redo,e.undo);Check(e.p.Find("Deposit").X==50);
   e.ResetProject(new Project(),"");
   foreach(Kind k in Enum.GetValues(typeof(Kind)))e.Add(k,new Point(100,100));
   Check(e.p.Items.Count==17);e.Duplicate();Check(e.p.Items.Count==18);e.Remove();Check(e.p.Items.Count==17);
   using(var img=new Bitmap(800,600))using(var g=Graphics.FromImage(img))e.Draw(g);
   e.ResetProject(Project.Bank(),"");
  }
 }
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length>0&&args[0]=="--test"){
   try{Test();return 0;}catch(Exception ex){File.WriteAllText("error.txt",ex.ToString());return 1;}
  }
  Application.Run(new Editor());return 0;
 }
}
