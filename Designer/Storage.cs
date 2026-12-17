using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;

// Session data only. Never write inventory to the layout or to Freelancer.
sealed class Storage {
 internal readonly string[] locations;
 readonly List<Stack> [] cargo;
 internal class Stack {
  public string name;public int qty,volume;
  public Stack(string n,int q,int v){name=n;qty=q;volume=v;}
 }
 internal const int Limit=100;
 internal int source,target=1,offset,first;
 internal Stack chosen;
 internal List<Stack> ItemsAt(int index){return cargo[index];}
 internal List<Stack> Current {get{return cargo[source];}}
 readonly int pilot;
 internal int Used {get{return pilot<0?0:cargo[pilot].Sum(a=>a.qty*a.volume);}}
 internal int Max {get{return chosen==null||target<0?0:target==pilot?Math.Min(chosen.qty,(Limit-Used)/chosen.volume):chosen.qty;}}
 public Storage(string[] names,int ship,int depot){
  pilot=ship;
  locations=names;cargo=names.Select(n=>new List<Stack>()).ToArray();
  if(ship>=0){cargo[ship].Add(new Stack("Water",15,1));cargo[ship].Add(new Stack("Oxygen",10,2));}
  string[] goods={"Food","Copper","Gold","Silver","Diamonds","Polymers","Artifacts","Luxury goods","Optics","Engine parts","Robots","Niobium","Cobalt","Helium","Scrap","Steel","Titanium","Beryllium","Pharmacies","Fertilizer","Platinum","Consumer goods","Machinery","Textiles","Hydrogen","Boron","Bauxite","Construction","Crystals","Neon","Silicon","Ceramics","Aluminium","Minerals","Chemicals","Seeds","Fruit","Batteries","Ice"};
  if(depot>=0)for(int i=0;i<goods.Length;i++)cargo[depot].Add(new Stack(goods[i],100+i,1+i%4));
  for(int j=0;j<names.Length;j++)if(j!=ship&&j!=depot)cargo[j].Add(new Stack("Water",Math.Max(1,j)*30,1));
 }
 internal void Select(int n){
  if(n==source)return;
  if(target==n)target=source;
  source=n;offset=0;chosen=null;
 }
 internal bool Move(int q){
  if(source==target||q<=0||q>Max||!Current.Contains(chosen))return false;
  var dest=cargo[target];var a=dest.Find(x=>x.name==chosen.name);
  if(a==null){a=new Stack(chosen.name,0,chosen.volume);dest.Add(a);}
  a.qty+=q;chosen.qty-=q;if(chosen.qty==0)Current.Remove(chosen);
  chosen=null;return true;
 }
 internal int Count(string name){return cargo.Sum(list=>list.Where(x=>x.name==name).Sum(x=>x.qty));}
}
partial class Editor {
 Storage store;
 List<Item> places;
 Rectangle[] cells;
 int rows,columns;
 Rectangle area;
 Item space,combo,capacity,send,goodsBar,placesBar;
 List<Item> menus;
 int firstContainer;
 Rectangle Rect(Item i){return i==null?Rectangle.Empty:p.Box(i);}
 string ToName(){return store.target<0?"—":store.locations[store.target];}
 string Hint(){return "Симуляция  /  "+space.Name+"   •   "+store.locations[store.source]+" → "+ToName()+"   •   Колесо мыши прокручивает грузы";}
 IEnumerable<int> Options(Item menu,bool dest){
  for(int n=0;n<places.Count;n++)
   if((!dest||n!=store.source)&&(menu==null||menu.Links==null||menu.Links.Contains(places[n].Name)))yield return n;
 }
 void ChangeSource(int n){
  store.Select(n);
  var targets=Options(combo,true);
  if(!targets.Contains(store.target))store.target=targets.DefaultIfEmpty(-1).First();
  info.Text=Hint();canvas.Invalidate();
 }
 void StartPreview(){
  store=null;canvas.Invalidate();
  if(!preview.Checked){SelectItem(selected);return;}
  var fields=p.Items.Where(t=>t.Type==Kind.AssetSpace&&p.Shown(t)).ToArray();
  space=fields.FirstOrDefault(t=>selected!=null&&(t==selected||t.Name==selected.Space))??fields.FirstOrDefault();
  if(space==null)return;
  var links=p.Items.Where(t=>t.Space==space.Name&&p.Shown(t)).ToList();
  combo=links.Find(t=>t.Role==LinkRole.Destination);send=links.Find(t=>t.Role==LinkRole.Transfer);
  capacity=links.Find(t=>t.Role==LinkRole.Capacity);goodsBar=links.Find(t=>t.Role==LinkRole.AssetsScroll);placesBar=links.Find(t=>t.Role==LinkRole.ContainersScroll);
  menus=links.FindAll(t=>t.Role==LinkRole.SourceMenu);
  places=links.Where(t=>t.Location()).OrderBy(t=>t.Role).ThenBy(t=>p.Box(t).Y).ToList();
  if(places.Count==0){info.Text="Выберите кнопку и привяжите её к "+space.Name+" через «Привязки».";return;}
  firstContainer=places.FindIndex(t=>t.Role==LinkRole.Container);
  area=p.Box(space);cells=Slots(space,area,out columns,out rows);
  store=new Storage(places.Select(i=>String.IsNullOrWhiteSpace(i.Text)?i.Name:i.Text).ToArray(),places.FindIndex(t=>t.Role==LinkRole.Pilot),places.FindIndex(t=>t.Role==LinkRole.Storage));
  ChangeSource(0);
 }
 int LastRow(){return Math.Max(0,(store.Current.Count+columns-1)/columns-rows);}
 int VisiblePlaces(){return placesBar==null||firstContainer<0?places.Count:Math.Max(1,(Rect(placesBar).Bottom-Rect(places[firstContainer]).Top)/(Rect(places[firstContainer]).Height+12));}
 int LastPlace(){return firstContainer<0?0:Math.Max(0,places.Count-firstContainer-VisiblePlaces());}
 Rectangle Place(int n){
  if(n<firstContainer||firstContainer<0||placesBar==null)return Rect(places[n]);
  if(n<firstContainer+store.first||n>=firstContainer+store.first+VisiblePlaces())return Rectangle.Empty;
  Rectangle r=Rect(places[firstContainer]);r.Offset(0,(r.Height+12)*(n-firstContainer-store.first));return r;
 }
 void ScrollStorage(Point pt,int dir){
  if(store==null)return;
  if(placesBar!=null&&(Rect(placesBar).Contains(pt)||places.Any(x=>x.Role==LinkRole.Container&&Place(places.IndexOf(x)).Contains(pt))))store.first=Math.Max(0,Math.Min(LastPlace(),store.first+dir));
  else if(area.Contains(pt)||Rect(goodsBar).Contains(pt))store.offset=Math.Max(0,Math.Min(LastRow(),store.offset+dir));
  canvas.Invalidate();ScheduleLive();
 }
 void Choose(Item anchor,bool dest){
  var options=Options(anchor,dest).ToArray();
  if(options.Length==0){info.Text="Нет доступных пунктов. Проверьте привязки.";return;}
  var menu=new ContextMenuStrip();
  foreach(int j in options){
   int index=j;
   var option=new ToolStripMenuItem(store.locations[j]){Checked=j==(dest?store.target:store.source)};
   option.Click+=delegate{if(dest)store.target=index;else ChangeSource(index);ScheduleLive();info.Text=Hint();canvas.Invalidate();};menu.Items.Add(option);
  }
  menu.Closed+=delegate{BeginInvoke(new Action(menu.Dispose));};
  var r=Rect(anchor);menu.Show(canvas,new Point((int)(r.Left*sx),(int)(r.Bottom*sy)));
 }
 void Transfer(){
  if(store.target<0){info.Text="Нет доступного назначения.";return;}
  if(store.chosen==null){info.Text="Сначала выберите груз в сетке.";return;}
  if(store.Max==0){info.Text="В трюме недостаточно свободного места.";return;}
  using(var f=new Form{Text="TRANSFER  /  "+store.chosen.name,ClientSize=new Size(360,124),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
   var num=new NumericUpDown{Minimum=1,Maximum=store.Max,Value=store.Max,Left=18,Top=48,Width=145};
   var ok=new Button{Text="TRANSFER",DialogResult=DialogResult.OK,Left=180,Top=44,Width=155,Height=30};
   f.Controls.Add(new Label{Text=store.locations[store.source]+" → "+store.locations[store.target]+"    /    максимум "+store.Max,Left=16,Top=16,Width=340});
   f.Controls.Add(num);f.Controls.Add(ok);f.AcceptButton=ok;
   f.Controls.Add(new Label{Text="Тестовый перенос. Объём единицы "+store.chosen.volume,Left=16,Top=90,Width=340});
   if(f.ShowDialog(this)==DialogResult.OK){
    string note=store.chosen.name+" × "+num.Value;
    if(store.Move((int)num.Value)){store.offset=Math.Min(store.offset,LastRow());info.Text=note+"    •    "+Hint();}
   }
  }
 }
 void StorageClick(Point pt){
  if(store==null)return;
  info.Text=Hint();
  for(int n=0;n<places.Count;n++)if(Place(n).Contains(pt)){ChangeSource(n);return;}
  foreach(var button in menus)if(Rect(button).Contains(pt)){Choose(button,false);return;}
  Rectangle r=Rect(combo);
  if(r.Contains(pt)){Choose(combo,true);return;}
  if(Rect(send).Contains(pt))Transfer();
  else if(Rect(goodsBar).Contains(pt)||Rect(placesBar).Contains(pt)){
   bool goods=Rect(goodsBar).Contains(pt);r=p.Box(goods?goodsBar:placesBar);
   int pos=(int)Math.Round((pt.Y-r.Y)*(goods?LastRow():LastPlace())/(r.Height-1.0));
   if(goods)store.offset=pos;else store.first=pos;
  }else{
   int j=Array.FindIndex(cells,x=>x.Contains(pt));
   if(j>=0){store.chosen=store.Current.ElementAtOrDefault(store.offset*columns+j);
    if(store.chosen!=null)info.Text=store.chosen.name+" × "+store.chosen.qty+"    •    Объём единицы "+store.chosen.volume+"    •    Доступно для переноса "+store.Max;}
  }
  canvas.Invalidate();ScheduleLive();
 }
 bool Dynamic(Item i){return store!=null&&(places.Contains(i)||i==send||i==combo||i==capacity||i==goodsBar||i==placesBar||i==space||menus.Contains(i));}
 void StorageDraw(Graphics g){
  if(store==null)return;
  Action<Item,Rectangle,string,bool> box=(i,r,t,active)=>{
   if(r.IsEmpty)return;
   g.FillRectangle(Brushes.MidnightBlue,r);g.DrawRectangle(active?Pens.Gold:Pens.LightBlue,r);
   if((i==space?i.CellStyle==BorderSkin.DoubleLine:i.DoubleBorder)&&r.Width>10&&r.Height>10)g.DrawRectangle(Pens.CadetBlue,r.X+3,r.Y+3,r.Width-6,r.Height-6);
   PaintArt(g,i,r);Caption(g,i,t,r,active?Brushes.Gold:Brushes.LightBlue);
  };
  for(int n=0;n<places.Count;n++)box(places[n],Place(n),places[n].Text,store.source==n);
  foreach(var menu in menus)box(menu,Rect(menu),menu.Text+" ▼",false);
  if(send!=null)box(send,Rect(send),send.Text,false);
  if(combo!=null)box(combo,Rect(combo),ToName()+"  ▼",false);
  g.FillRectangle(Brushes.MidnightBlue,area);g.DrawRectangle(Pens.SteelBlue,area);
  Rectangle rect;
  if(capacity!=null){
  rect=p.Box(capacity);g.DrawRectangle(Pens.LightBlue,rect);
  g.FillRectangle(store.Used==100?Brushes.Firebrick:Brushes.Teal,rect.X,rect.Y,rect.Width*store.Used/100,rect.Height);
  Caption(g,capacity,"PILOT  "+store.Used+" / 100",rect,Brushes.White);}
  if(store.Current.Count==0)Caption(g,space,"EMPTY",area,Brushes.LightBlue);
  for(int j=0;j<cells.Length;j++){
   var a=store.Current.ElementAtOrDefault(store.offset*columns+j);if(a==null){if(space.CellStyle!=BorderSkin.OccupiedOnly)box(space,cells[j],"",false);continue;}
   box(space,cells[j],a.name+"  × "+a.qty,a==store.chosen);
  }
  foreach(var bar in new[]{goodsBar,placesBar}){
   if(bar==null)continue;rect=p.Box(bar);g.DrawRectangle(Pens.LightBlue,rect);
   int max=bar==goodsBar?LastRow():LastPlace(),pos=bar==goodsBar?store.offset:store.first;
   int h=max==0?rect.Height:Math.Min(36,rect.Height);
   g.FillRectangle(max==0?Brushes.DarkSlateGray:Brushes.LightBlue,rect.X,rect.Y+pos*(rect.Height-h)/Math.Max(1,max),rect.Width,h);
  }
 }
}
