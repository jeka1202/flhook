using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.ComponentModel;

public enum LinkRole { None,Pilot,Storage,Container,Destination,Transfer,Capacity,AssetsScroll,ContainersScroll,SourceMenu }
public partial class Item {
 [Browsable(false)] public string Space {get;set;}
 [Browsable(false)] public LinkRole Role {get;set;}
 [Browsable(false)] public string[] Links {get;set;}
 [Category("AssetSpace")] public int Columns {get;set;}
 [Category("AssetSpace")] public int RowHeight {get;set;}
 [Category("AssetSpace")] public int Gap {get;set;}
 public bool Location(){return Role==LinkRole.Pilot||Role==LinkRole.Storage||Role==LinkRole.Container;}
 public void Unlink(){Role=LinkRole.None;Links=null;Space=null;}
 public void Retarget(string old,string next){
  if(Space==old){if(next==null)Unlink();else Space=next;}
  if(Links!=null)Links=Links.Select(x=>x==old?next:x).Where(x=>x!=null).ToArray();
 }
}
partial class Editor {
 static Rectangle[] Slots(Item field,Rectangle r,out int cols,out int lines){
  int gap=Math.Max(0,Math.Min(40,field.Gap));
  cols=Math.Max(1,Math.Min(Math.Min(12,field.Columns),(r.Width+gap)/(32+gap)));
  int width=(r.Width+gap)/cols-gap;
  int h=Math.Min(r.Height,Math.Max(14,Math.Min(field.RowHeight,200)));
  lines=Math.Max(1,(r.Height+gap)/(h+gap));
  var cells=new Rectangle[cols*lines];
  for(int n=0;n<cells.Length;n++)cells[n]=new Rectangle(r.Left+n%cols*(width+gap),r.Top+n/cols*(h+gap),width,h);
  return cells;
 }
 void Guide(Graphics g){
  if(selected==null)return;
  Item field=selected.Type==Kind.AssetSpace?selected:p.Find(selected.Space);
  if(field==null)return;
  Rectangle r=p.Box(field);
  using(var pen=new Pen(Color.FromArgb(180,255,193,55),1.4f)){
   pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;
   foreach(Item i in p.Items.Where(x=>x.Space==field.Name&&p.Shown(x))){
    if(selected!=field&&i!=selected)continue;
    var t=p.Box(i);
    int x=t.X+t.Width/2,y=t.Y+t.Height/2;
    g.DrawLine(pen,x,y,Math.Min(r.Right,Math.Max(x,r.Left)),Math.Min(r.Bottom,Math.Max(y,r.Top)));
    g.FillEllipse(Brushes.Gold,x-3,y-3,6,6);
   }
  }
 }
 void BindSelected(){
  var i=selected;
  if(i==null){MessageBox.Show("Выберите кнопку, список, индикатор или полосу прокрутки.");return;}
  if(i.Type==Kind.AssetSpace){
   MessageBox.Show("Связи "+i.Name+"\n"+String.Join("\n",p.Items.Where(x=>x.Space==i.Name).Select(x=>x.Name+" → "+x.Role))+"\n\nДля изменения выберите нужную кнопку и нажмите «Привязки».");return;
  }
  var fields=p.Items.Where(x=>x.Type==Kind.AssetSpace).ToArray();
  if(fields.Length==0){MessageBox.Show("Добавьте AssetSpace из палитры.");return;}
  using(var f=new Form{Text="Привязки  /  "+i.Name,ClientSize=new Size(435,435),FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false}){
   var field=new ComboBox{Left=16,Top=36,Width=400,DropDownStyle=ComboBoxStyle.DropDownList};
   field.Items.AddRange(fields);field.SelectedIndex=Math.Max(0,Array.IndexOf(fields,p.Find(i.Space)));
   var role=new ComboBox{Left=16,Top=99,Width=400,DropDownStyle=ComboBoxStyle.DropDownList};
   var roles=new System.Collections.Generic.List<LinkRole>();
   Action<LinkRole,string> add=(k,t)=>{roles.Add(k);role.Items.Add(t);};
   add(LinkRole.None,"Без привязки");
   if(i.Type==Kind.Button){
    add(LinkRole.Pilot,"Открыть трюм пилота");add(LinkRole.Storage,"Открыть склад");add(LinkRole.Container,"Открыть контейнер");add(LinkRole.Transfer,"Перенести выбранный груз");
   }
   if(i.Type==Kind.Button||i.Type==Kind.ComboBox){
    add(LinkRole.SourceMenu,"Раскрыть список источников");add(LinkRole.Destination,"Раскрыть список назначений");
   }
   if(i.Type==Kind.ProgressBar)add(LinkRole.Capacity,"Заполнение трюма");
   if(i.Type==Kind.ScrollBar){add(LinkRole.AssetsScroll,"Прокрутка грузов");add(LinkRole.ContainersScroll,"Прокрутка контейнеров");}
   if(roles.Count==1){MessageBox.Show("Для этого типа пока нет привязок.");return;}
   role.SelectedIndex=Math.Max(0,roles.IndexOf(i.Role));
   var list=new CheckedListBox{Left=16,Top=190,Width=400,Height=168,CheckOnClick=true};
   var all=new CheckBox{Text="Все источники, включая новые",Left=16,Top=150,Width=396,Checked=i.Links==null};
   Action update=()=>{
    LinkRole r=roles[role.SelectedIndex];all.Enabled=r==LinkRole.Destination||r==LinkRole.SourceMenu;
    list.Enabled=all.Enabled&&!all.Checked;
   };
   Action fill=()=>{
    list.Items.Clear();
    foreach(var loc in p.Items.Where(x=>x!=i&&x.Location()&&x.Space==((Item)field.SelectedItem).Name))
     list.Items.Add(loc.Name+"   /   "+loc.Text,i.Links==null||i.Links.Contains(loc.Name));
    update();
   };
   fill();role.SelectedIndexChanged+=delegate{update();};field.SelectedIndexChanged+=delegate{fill();};all.CheckedChanged+=delegate{update();};
   var ok=new Button{Text="Применить",Left=284,Width=132,Height=32,Top=384,DialogResult=DialogResult.OK};
   f.Controls.AddRange(new Control[]{new Label{Text="Поле предметов",Left=16,Top=14,Width=380},new Label{Text="Действие",Left=16,Top=76},field,role,all,list,ok});
   f.AcceptButton=ok;
   if(f.ShowDialog(this)!=DialogResult.OK)return;
   var next=roles[role.SelectedIndex];var name=((Item)field.SelectedItem).Name;
   if(next!=LinkRole.None&&next!=LinkRole.Container&&next!=LinkRole.Storage&&next!=LinkRole.SourceMenu&&p.Items.Any(x=>x!=i&&x.Space==name&&x.Role==next)){
    MessageBox.Show("Такая роль уже назначена в "+name+". Сначала снимите прежнюю привязку.");return;
   }
   if(i.Location()&&(i.Space!=name||next<LinkRole.Pilot||next>LinkRole.Container))
    foreach(var x in p.Items)if(x.Links!=null)x.Links=x.Links.Where(n=>n!=i.Name).ToArray();
   i.Unlink();
   if(next!=LinkRole.None){
    i.Role=next;i.Space=name;
    if(all.Enabled&&!all.Checked)i.Links=list.CheckedItems.Cast<string>().Select(t=>t.Split(' ')[0]).ToArray();
   }
   Commit();
  }
 }
}
