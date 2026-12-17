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
 internal List<Stack> Current {get{return cargo[source];}}
 internal int Used {get{return cargo[0].Sum(a=>a.qty*a.volume);}}
 internal int Max {get{return chosen==null?0:target==0?Math.Min(chosen.qty,(Limit-Used)/chosen.volume):chosen.qty;}}
 public Storage(string[] names){
  locations=names;cargo=names.Select(n=>new List<Stack>()).ToArray();
  cargo[0].Add(new Stack("Water",15,1));cargo[0].Add(new Stack("Oxygen",10,2));
  string[] goods={"Food","Copper","Gold","Silver","Diamonds","Polymers","Artifacts","Luxury goods","Optics","Engine parts","Robots","Niobium","Cobalt","Helium","Scrap","Steel","Titanium","Beryllium","Pharmacies","Fertilizer","Platinum","Consumer goods","Machinery","Textiles","Hydrogen","Boron","Bauxite","Construction","Crystals","Neon","Silicon","Ceramics","Aluminium","Minerals","Chemicals","Seeds","Fruit","Batteries","Ice"};
  for(int i=0;i<goods.Length;i++)cargo[1].Add(new Stack(goods[i],100+i,1+i%4));
  for(int j=2;j<names.Length;j++)cargo[j].Add(new Stack("Water",j*30,1));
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
 Item panel,combo,capacity,send,goodsBar,placesBar;
 string Hint(){return "Тестовые данные   •   "+store.locations[store.source]+" → "+store.locations[store.target]+"   •   Трюм "+store.Used+" / 100   •   Выберите груз и нажмите TRANSFER";}
 void StartPreview(){
  store=null;canvas.Invalidate();
  if(!preview.Checked){SelectItem(selected);return;}
  panel=p.Find("Window1");combo=p.Find("ComboBox1");capacity=p.Find("ProgressBar1");send=p.Find("Button4");goodsBar=p.Find("ScrollBar1");placesBar=p.Find("ScrollBar2");
  var a=p.Find("AssetSlot1");var b=p.Find("AssetSlot4");var c=p.Find("AssetSlot2");
  places=p.Items.Where(i=>i.Type==Kind.Button&&i.Parent=="Window1"&&p.Shown(i)&&(i.Name=="PILOT"||i.Name=="Button1"||i.Text.StartsWith("CONTAINER",StringComparison.OrdinalIgnoreCase))).OrderBy(i=>i.Name=="PILOT"?0:i.Name=="Button1"?1:2).ThenBy(i=>i.Y).ToList();
  if(new[]{panel,combo,capacity,send,goodsBar,placesBar,a,b,c}.Any(i=>i==null||!p.Shown(i))||places.Count<2||places[0].Name!="PILOT"||places[1].Name!="Button1"||combo.Type!=Kind.ComboBox)return;
  Rectangle r=p.Box(a);int dx=p.Box(b).X-r.X,dy=p.Box(c).Y-r.Y;
  if(dx<r.Width||dy<r.Height)return;
  columns=Math.Min(12,1+(p.Box(goodsBar).Left-r.Right)/dx);
  rows=Math.Min(24,1+(p.Box(panel).Bottom-12-r.Bottom)/dy);
  if(columns<1||rows<1)return;
  cells=Enumerable.Range(0,rows*columns).Select(j=>new Rectangle(r.X+j%columns*dx,r.Y+j/columns*dy,r.Width,r.Height)).ToArray();
  area=Rectangle.Union(cells.First(),cells.Last());
  store=new Storage(places.Select(i=>i.Text).ToArray());info.Text=Hint();
 }
 int LastRow(){return Math.Max(0,(store.Current.Count+columns-1)/columns-rows);}
 int VisiblePlaces(){return Math.Max(1,(p.Box(placesBar).Bottom-p.Box(places[2]).Top)/44);}
 int LastPlace(){return places.Count<=2?0:Math.Max(0,places.Count-2-VisiblePlaces());}
 Rectangle Place(int n){
  if(n<2)return p.Box(places[n]);
  if(n<2+store.first||n>=2+store.first+VisiblePlaces())return Rectangle.Empty;
  Rectangle r=p.Box(places[2]);r.Offset(0,44*(n-2-store.first));return r;
 }
 void ScrollStorage(Point pt,int dir){
  if(store==null)return;
  Rectangle bar=p.Box(placesBar);
  if(pt.X<=bar.Right)store.first=Math.Max(0,Math.Min(LastPlace(),store.first+dir));
  else store.offset=Math.Max(0,Math.Min(LastRow(),store.offset+dir));
  canvas.Invalidate();
 }
 void ChooseDestination(Point at){
  var menu=new ContextMenuStrip();
  for(int j=0;j<places.Count;j++)if(j!=store.source){
   int index=j;
   var option=new ToolStripMenuItem(store.locations[j]){Checked=j==store.target};
   option.Click+=delegate{store.target=index;info.Text=Hint();canvas.Invalidate();};menu.Items.Add(option);
  }
  menu.Closed+=delegate{BeginInvoke(new Action(menu.Dispose));};
  menu.Show(canvas,at);
 }
 void Transfer(){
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
  for(int n=0;n<places.Count;n++)if(Place(n).Contains(pt)){store.Select(n);info.Text=Hint();canvas.Invalidate();return;}
  Rectangle r=p.Box(combo);
  if(r.Contains(pt)){ChooseDestination(new Point((int)(r.Left*sx),(int)(r.Bottom*sy)));return;}
  if(p.Box(send).Contains(pt))Transfer();
  else if(p.Box(goodsBar).Contains(pt)||p.Box(placesBar).Contains(pt)){
   bool goods=p.Box(goodsBar).Contains(pt);r=p.Box(goods?goodsBar:placesBar);
   int pos=(int)Math.Round((pt.Y-r.Y)*(goods?LastRow():LastPlace())/(r.Height-1.0));
   if(goods)store.offset=pos;else store.first=pos;
  }else{
   int j=Array.FindIndex(cells,x=>x.Contains(pt));
   if(j>=0){store.chosen=store.Current.ElementAtOrDefault(store.offset*columns+j);
    if(store.chosen!=null)info.Text=store.chosen.name+" × "+store.chosen.qty+"    •    Объём единицы "+store.chosen.volume+"    •    Доступно для переноса "+store.Max;}
  }
  canvas.Invalidate();
 }
 bool Dynamic(Item i){return store!=null&&(places.Contains(i)||i==send||i==combo||i==capacity||i==goodsBar||i==placesBar||(i.Parent=="Window1"&&i.Type==Kind.AssetSlot));}
 void StorageDraw(Graphics g){
  if(store==null)return;
  Action<Item,Rectangle,string,bool> box=(i,r,t,active)=>{
   if(r.IsEmpty)return;
   g.FillRectangle(Brushes.MidnightBlue,r);g.DrawRectangle(active?Pens.Gold:Pens.LightBlue,r);
   Caption(g,i,t,r,active?Brushes.Gold:Brushes.LightBlue);
  };
  for(int n=0;n<places.Count;n++)box(places[n],Place(n),places[n].Text,store.source==n);
  box(send,p.Box(send),"TRANSFER",false);box(combo,p.Box(combo),store.locations[store.target]+"  ▼",false);
  var rect=p.Box(capacity);g.DrawRectangle(Pens.LightBlue,rect);
  g.FillRectangle(store.Used==100?Brushes.Firebrick:Brushes.Teal,rect.X,rect.Y,rect.Width*store.Used/100,rect.Height);
  Caption(g,capacity,"PILOT  "+store.Used+" / 100",rect,Brushes.White);
  for(int j=0;j<cells.Length;j++){
   var a=store.Current.ElementAtOrDefault(store.offset*columns+j);if(a==null)break;
   box(p.Find("AssetSlot1"),cells[j],a.name+"  × "+a.qty,a==store.chosen);
  }
  foreach(var bar in new[]{goodsBar,placesBar}){
   rect=p.Box(bar);g.DrawRectangle(Pens.LightBlue,rect);
   int max=bar==goodsBar?LastRow():LastPlace(),pos=bar==goodsBar?store.offset:store.first;
   int h=max==0?rect.Height:Math.Min(36,rect.Height);
   g.FillRectangle(max==0?Brushes.DarkSlateGray:Brushes.LightBlue,rect.X,rect.Y+pos*(rect.Height-h)/Math.Max(1,max),rect.Width,h);
  }
 }
}
