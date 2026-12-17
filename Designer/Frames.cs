using System;
using System.IO;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Linq;

public enum WindowSkin { NeuroNet, Outline, Compact, Inset }
public enum BorderSkin { Classic, DoubleLine, OccupiedOnly }
public partial class Item {
 [Category("Оформление"),DisplayName("Стиль окна"),Description("Window и Panel. В Live для Outline и Compact установите рамки.")]
 public WindowSkin WindowStyle {get;set;}
 [Category("Оформление"),DisplayName("Рамки ячеек"),Description("AssetSpace. OccupiedOnly скрывает пустые ячейки в просмотре.")]
 public BorderSkin CellStyle {get;set;}
 [Category("Оформление"),DisplayName("Рамка кнопки"),Description("Button и ComboBox. Вторая линия внутри кнопки.")]
 public bool DoubleBorder {get;set;}
}
partial class Editor {
 static void Skin(Graphics g,Rectangle r,WindowSkin skin,int opacity){
  int a=opacity*255/100;
  if(r.Width<38||r.Height<38){using(var p=new Pen(Color.FromArgb(a,30,193,218)))g.DrawRectangle(p,r.X,r.Y,r.Width-1,r.Height-1);return;}
  int x=r.Left+1,y=r.Top+1,u=r.Right-2,v=r.Bottom-2;
  int d=skin==WindowSkin.Compact?4:10,tab=Math.Min(130,r.Width/4);
  Point[] path={new Point(x,y+d),new Point(x+d,y),new Point(x+tab,y),new Point(x+tab+6,y+4),new Point(u-tab-6,y+4),new Point(u-tab,y),new Point(u-d,y),new Point(u,y+d),new Point(u,v-d),new Point(u-d,v),new Point(u-tab,v),new Point(u-tab-6,v-4),new Point(x+tab+6,v-4),new Point(x+tab,v),new Point(x+d,v),new Point(x,v-d)};
  using(var fill=new LinearGradientBrush(r,Color.FromArgb(a*9/10,34,30,83),Color.FromArgb(a*9/10,15,14,48),90f))
  using(var line=new Pen(Color.FromArgb(a,40,187,218),1.4f))
  using(var dark=new Pen(Color.FromArgb(a,5,32,53),5f))
  using(var inside=new Pen(Color.FromArgb(a*3/4,106,186,219),1f))
  using(var gridLine=new Pen(Color.FromArgb(a/24,150,215,255))){
   if(skin!=WindowSkin.Outline){
    g.FillPolygon(fill,path);
    for(int k=x+16;k<u-8;k+=16)g.DrawLine(gridLine,k,y+8,k,v-8);
    for(int k=y+16;k<v-8;k+=16)g.DrawLine(gridLine,x+8,k,u-8,k);
   }
   if(skin!=WindowSkin.Compact)g.DrawPolygon(dark,path);
   g.DrawPolygon(line,path);
   if(skin!=WindowSkin.Compact)g.DrawRectangle(inside,x+7,y+7,u-x-14,v-y-14);
   if(skin==WindowSkin.Inset)g.DrawRectangle(line,x+11,y+11,u-x-22,v-y-22);
  }
 }
 static byte[] Variant(byte[] input,bool outline){
  // Only this verified 2002 CMP layout has these offsets. Never edit the source.
  using(var hash=SHA256.Create())
   if(BitConverter.ToString(hash.ComputeHash(input)).Replace("-","").ToLowerInvariant()!="c596a471f4bd2d27cef9faf7a0bedb802faffe19ec65230204ea1281cf9e72a1")
    throw new InvalidDataException("Версия errorexplanation.cmp не подходит. Исходник не изменён.");
  var copy=(byte[])input.Clone();
  Action<int,int> omit=(mesh,wire)=>{
   foreach(int pos in new[]{mesh+14,mesh+18,wire+12}){copy[pos]=0;copy[pos+1]=0;}
  };
  omit(5216,5184);
  if(outline)omit(5124,5092);else omit(4624,4224);
  return copy;
 }
 static void InstallSkins(string game){
  string folder=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(game),@"..\DATA\INTERFACE\NEURONET"));
  string src=Path.Combine(folder,"errorexplanation.cmp");
  var data=File.ReadAllBytes(src);
  var variants=new[]{Variant(data,true),Variant(data,false)};
  var files=new[]{"FLV05_OUT.cmp","FLV05_MIN.cmp"}.Select(n=>Path.Combine(folder,n)).ToArray();
  for(int k=0;k<2;k++)
   if(File.Exists(files[k])&&!File.ReadAllBytes(files[k]).SequenceEqual(variants[k]))throw new IOException("Файл с таким именем уже существует: "+files[k]);
  for(int k=0;k<2;k++)if(!File.Exists(files[k])){
   string tmp=files[k]+"."+Guid.NewGuid()+".tmp";
   try{File.WriteAllBytes(tmp,variants[k]);File.Move(tmp,files[k]);}
   finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
 }
 void SetupSkins(){
  using(var d=new OpenFileDialog{Title="Создать две рамки FLV05 в DATA — выберите Freelancer.exe",Filter="Freelancer|Freelancer.exe"}){
   if(d.ShowDialog()!=DialogResult.OK)return;
   try{InstallSkins(d.FileName);MessageBox.Show("Рамки Outline и Compact готовы. Переоткройте F11.");}
   catch(Exception ex){MessageBox.Show(ex.Message+"\nСтандартная рамка NeuroNet доступна без установки.");}
  }
 }
}
