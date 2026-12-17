using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Text;

partial class Editor {
 static readonly string[] Models=ReadModels();
 void TestGallery(){
  Check(Models.Length==32);
  Item btn=p.Find("Button4");
  var prev=btn.Resource;
  btn.Resource=Models[15];
  Check(Model(Project.Load(p.Save()).Find("Button4"))==15);
  Check(BitConverter.ToInt32(Snapshot(),0)==0x37554c46);
  btn.Resource="../any.cmp";Check(Model(btn)==0);btn.Resource=prev;
  string original=p.Save();
  ApplyTheme();
  Check(Model(p.Find("PILOT"))==15);
  File.WriteAllText("StorageGraphic.flui",p.Save(),new UTF8Encoding(false));
  AtomicLive("StorageGraphic.live",Snapshot());
  History(undo,redo);Check(original==p.Save());
  redo.Clear();
  SelectItem(p.Find("Button4"));bool opened=false;
  BeginInvoke(new Action(delegate{
   foreach(Form form in Application.OpenForms.Cast<Form>().ToArray())if(form!=this&&form.Text.Contains("Freelancer  /")){
    opened=form.Controls.OfType<ListView>().Single().Items.Count==19;form.Close();
   }
  }));
  Gallery();Check(opened);SelectItem(null);
  byte[] raw=new byte[25];raw[2]=10;raw[12]=2;raw[14]=1;raw[16]=24;raw[18]=129;raw[21]=255;
  using(var bmp=Tga(raw,0,22))Check(bmp.Width==2&&bmp.GetPixel(1,0).R==255);
  byte[] utf=new byte[144];Array.Copy(Encoding.ASCII.GetBytes("UTF "),utf,4);
  utf[8]=56;utf[12]=44;utf[20]=44;utf[24]=100;utf[36]=110;utf[64]=128;utf[80]=22;
  Array.Copy(Encoding.ASCII.GetBytes("MIP0"),0,utf,100,4);Array.Copy(raw,0,utf,110,22);
  using(var img=UtfImage(utf))Check(img.GetPixel(0,0).R==255);
  using(var stream=new MemoryStream()){
   using(var zip=new ZipArchive(stream,ZipArchiveMode.Create,true)){
    var entry=zip.CreateEntry("original/"+Models[15].Replace("/","__")+"__Texture_library_mock_MIP0.png");
    using(var img=UtfImage(utf))using(var output=entry.Open())using(var png=new MemoryStream()){img.Save(png,ImageFormat.Png);png.Position=0;png.CopyTo(output);}
   }
   stream.Position=0;using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))
    using(var img=FromZip(zip,Models[15]))Check(img.Width==2);
  }
 }
 static string[] ReadModels(){
  using(var f=new StreamReader(typeof(Editor).Assembly.GetManifestResourceStream("Models.txt")))
   return new[]{""}.Concat(f.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)).ToArray();
 }
 static bool Background(Item i){return i.Type==Kind.Window||i.Type==Kind.Panel;}
 static bool Graphic(Item i){return Background(i)||i.Type==Kind.Button||i.Type==Kind.ComboBox||i.Type==Kind.Icon||i.Type==Kind.AssetSlot||i.Type==Kind.AssetSpace;}
 static int Model(Item i){
  if(!Graphic(i)||String.IsNullOrEmpty(i.Resource))return 0;
  int n=Array.FindIndex(Models,x=>String.Equals(x,i.Resource.Replace('\\','/'),StringComparison.OrdinalIgnoreCase));
  return n>0&&Background(i)==(n<=12)?n:0;
 }
 readonly Dictionary<int,Bitmap> textures=new Dictionary<int,Bitmap>();

 void ClearArt(){foreach(var img in textures.Values)img.Dispose();textures.Clear();}
 // TGA MIP0 textures in Freelancer UTF containers. Indexed, RLE and true colour.
 static Bitmap Tga(byte[] b,int pos,int length){
  if(length<18||pos<0||pos>b.Length-length)return null;
  int end=pos+length,w=BitConverter.ToUInt16(b,pos+12),h=BitConverter.ToUInt16(b,pos+14);
  int kind=b[pos+2],depth=b[pos+16],flags=b[pos+17],first=BitConverter.ToUInt16(b,pos+3),count=BitConverter.ToUInt16(b,pos+5);
  if(w==0||h==0||w>1024||h>1024||!(kind==1||kind==9||kind==2||kind==10||kind==3||kind==11))return null;
  bool indexed=kind==1||kind==9;
  int bits=indexed?b[pos+7]:depth;
  if(indexed&&(depth!=8||count>256||first+count>256))return null;
  if(bits!=8&&bits!=16&&bits!=24&&bits!=32)return null;
  int cursor=pos+18+b[pos];Func<int> read=()=>{if(cursor>=end)throw new InvalidDataException();return b[cursor++];};
  Func<int> color=()=>{
   int v=read();
   if(bits==8)return Color.FromArgb(v,v,v).ToArgb();
   if(bits==16){v+=read()<<8;return Color.FromArgb((v>>10&31)*255/31,(v>>5&31)*255/31,(v&31)*255/31).ToArgb();}
   int green=read(),red=read(),alpha=bits==32?read():255;return Color.FromArgb(alpha,red,green,v).ToArgb();
  };
  int[] palette=new int[256],pixels=new int[w*h];
  if(indexed)for(int j=0;j<count;j++)palette[first+j]=color();
  int k=0;
  while(k<pixels.Length){
   int packet=kind>=9?read():0,run=(packet&127)+1,value=0;
   if(run>pixels.Length-k)return null;
   for(int q=0;q<run;q++,k++){
    if(q==0||packet<128)value=indexed?palette[read()]:color();
    int x=k%w,y=k/w;
    pixels[((flags&32)!=0?y:h-y-1)*w+((flags&16)==0?x:w-x-1)]=value;
   }
  }
  if(pixels.All(v=>(v>>24)==0))for(int i=0;i<pixels.Length;i++)pixels[i]|=unchecked((int)0xff000000);
  Bitmap bmp=new Bitmap(w,h,PixelFormat.Format32bppArgb);
  var data=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
  System.Runtime.InteropServices.Marshal.Copy(pixels,0,data.Scan0,pixels.Length);bmp.UnlockBits(data);
  return bmp;
 }
 static Bitmap UtfImage(byte[] b){
  if(b.Length<56||Encoding.ASCII.GetString(b,0,4)!="UTF ")return null;
  Func<int,int> u=at=>BitConverter.ToInt32(b,at);
  int start=u(8),len=u(12),names=u(24),data=u(36);
  if(start<0||len<44||len>b.Length-start||len>440000||u(20)!=44)return null;
  Bitmap best=null;
  for(int off=start;off+44<=start+len;off+=44){
   long name=(long)names+u(off+4),at=(long)data+u(off+16);
   if(name<0||name>b.Length-5||at<0||at>=b.Length||(u(off+8)&128)==0||Encoding.ASCII.GetString(b,(int)name,5)!="MIP0\0")continue;
   try{Keep(ref best,Tga(b,(int)at,u(off+24)));}catch(InvalidDataException){}
  }
  return best;
 }
 static void Keep(ref Bitmap a,Bitmap b){
  if(b==null)return;
  if(a==null||a.Width*a.Height<b.Width*b.Height){if(a!=null)a.Dispose();a=b;}else b.Dispose();
 }
 static Bitmap FromZip(ZipArchive zip,string model){
  string prefix="original/"+model.Replace("/","__")+"__Texture";
  Bitmap best=null;
  foreach(var item in zip.Entries.Where(e=>e.FullName.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&e.FullName.EndsWith("_MIP0.png",StringComparison.OrdinalIgnoreCase)&&e.Length<4000000).Take(16)){
   using(var stream=item.Open())using(var img=Image.FromStream(stream))
    if(img.Width<=1024&&img.Height<=1024)Keep(ref best,new Bitmap(img));
  }
  return best;
 }
 void ReadArt(string file){
  ClearArt();
  using(var stream=Path.GetExtension(file).Equals(".zip",StringComparison.OrdinalIgnoreCase)?File.OpenRead(file):null)
  using(var zip=stream==null?null:new ZipArchive(stream,ZipArchiveMode.Read)){
   for(int n=1;n<Models.Length;n++){
    try{
     string path=Path.Combine(Path.GetDirectoryName(file),"..","DATA",Models[n]);
     Bitmap image=zip!=null?FromZip(zip,Models[n]):File.Exists(path)&&new FileInfo(path).Length<=16000000?UtfImage(File.ReadAllBytes(path)):null;
     if(image!=null)textures.Add(n,image);
    }catch(IOException){}catch(ArgumentException){}catch(InvalidDataException){}catch(UnauthorizedAccessException){}
   }
  }
  canvas.Invalidate();
 }
 void PaintArt(Graphics g,Item i,Rectangle r){
  int n=Model(i);Bitmap img;
  if(n==0||!textures.TryGetValue(n,out img)||r.Width<6||r.Height<6)return;
  var state=g.Save();g.SetClip(r,System.Drawing.Drawing2D.CombineMode.Intersect);
  bool frame=n<=15;
  if(frame)r.Inflate(-3,-3);
  else{
   int edge=Math.Min(r.Width,r.Height)-4;
   r=new Rectangle(r.X+(i.Type==Kind.Icon||i.Text==""?(r.Width-edge)/2:2),r.Y+(r.Height-edge)/2,edge,edge);
  }
  if(r.Width>0&&r.Height>0)using(var attr=new ImageAttributes()){
   var matrix=new ColorMatrix();matrix.Matrix33=(frame?.47f:1f)*i.Opacity/100f;
   attr.SetColorMatrix(matrix);
   g.DrawImage(img,r,0,0,img.Width,img.Height,GraphicsUnit.Pixel,attr);
  }
  g.Restore(state);
 }
 void ApplyTheme(){
  foreach(var i in p.Items){
   if(i.Type==Kind.Button||i.Type==Kind.ComboBox){
    if(i.Width>=100){i.Resource=Models[15];i.DoubleBorder=false;}
    if(i.Name=="Plus"||i.Name=="Minus")i.Resource=Models[i.Name=="Plus"?21:22];
   }
   if(i.Type==Kind.AssetSpace)i.CellStyle=BorderSkin.OccupiedOnly;
   if(Background(i))i.WindowStyle=WindowSkin.Inset;
  }
  Commit();
 }
 void Gallery(){
  Item target=selected;
  using(var dialog=new Form{Text="Freelancer  /  Библиотека графики",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(790,552),MinimumSize=new Size(650,490)})
  using(var images=new ImageList{ImageSize=new Size(96,64),ColorDepth=ColorDepth.Depth32Bit}){
   var head=new Panel{Dock=DockStyle.Top,Height=73};
   var bottom=new Panel{Dock=DockStyle.Bottom,Height=85};
   var list=new ListView{Dock=DockStyle.Fill,View=View.LargeIcon,LargeImageList=images,MultiSelect=false,HideSelection=false,BackColor=Color.FromArgb(14,23,42),ForeColor=Color.LightBlue};
   var filter=new TextBox{Left=14,Width=178,Top=12};
   var open=new Button{Text="Freelancer.exe или ZIP…",Left=205,Top=8,Width=194,Height=30};
   var summary=new Label{Left=14,Top=46,Width=730};
   var path=new Label{Left=14,Top=6,Width=735};
   var apply=new Button{Text="Применить",Left=14,Top=36,Width=125,Height=32,Enabled=false};
   var clear=new Button{Text="Сбросить модель",Left=150,Top=36,Width=154,Height=32,Enabled=target!=null&&Graphic(target)};
   var help=new Label{Text="Миниатюра показывает текстуру. Модель видна в F11.",Left=320,Top=40,Width=305,Height=40};
   head.Controls.AddRange(new Control[]{filter,open,summary});bottom.Controls.AddRange(new Control[]{path,apply,clear,help});
   dialog.Controls.AddRange(new Control[]{list,head,bottom});
   Action refresh=()=>{
    list.BeginUpdate();list.Items.Clear();images.Images.Clear();apply.Enabled=false;path.Text="";
    summary.Text=(target!=null&&Graphic(target)?target.Name:"Сначала выберите окно, кнопку, поле предметов или Icon")+"    •    Текстуры "+textures.Count+" / 31";
    for(int n=1;n<Models.Length;n++){
     if(target!=null&&Graphic(target)&&Background(target)!=(n<=12))continue;
     if(Models[n].IndexOf(filter.Text,StringComparison.OrdinalIgnoreCase)<0)continue;
     Bitmap pic;
     using(var thumb=new Bitmap(96,64)){
      using(var g=Graphics.FromImage(thumb)){
       g.Clear(Color.FromArgb(18,32,57));
       if(textures.TryGetValue(n,out pic)){
        float z=Math.Min(92f/pic.Width,60f/pic.Height);int w=Math.Max(1,(int)(pic.Width*z)),h=Math.Max(1,(int)(pic.Height*z));
        g.DrawImage(pic,(96-w)/2,(64-h)/2,w,h);
       }else g.DrawString(n<=15?"CMP":"3DB",SystemFonts.DefaultFont,Brushes.LightSteelBlue,31,24);
      }
      images.Images.Add(thumb);var force=images.Handle;
     }
     var item=new ListViewItem(Path.GetFileNameWithoutExtension(Models[n]),images.Images.Count-1){Tag=n};
     list.Items.Add(item);if(target!=null&&n==Model(target))item.Selected=true;
    }
    list.EndUpdate();
   };
   list.SelectedIndexChanged+=delegate{apply.Enabled=list.SelectedItems.Count==1&&target!=null&&Graphic(target);if(list.SelectedItems.Count==1)path.Text=Models[(int)list.SelectedItems[0].Tag];};
   filter.TextChanged+=delegate{refresh();};
   open.Click+=delegate{
    using(var d=new OpenFileDialog{Filter="Freelancer.exe или каталог FL_UI|Freelancer.exe;*.zip"}){
     if(d.ShowDialog()!=DialogResult.OK)return;
     try{ReadArt(d.FileName);}catch(Exception ex){MessageBox.Show(ex.Message);}
     refresh();
    }
   };
   apply.Click+=delegate{target.Resource=Models[(int)list.SelectedItems[0].Tag];if(target.Type==Kind.Icon&&target.Text=="Icon")target.Text="";dialog.DialogResult=DialogResult.OK;};
   clear.Click+=delegate{target.Resource=null;dialog.DialogResult=DialogResult.OK;};
   list.DoubleClick+=delegate{if(apply.Enabled)apply.PerformClick();};
   refresh();if(dialog.ShowDialog(this)==DialogResult.OK)Commit();
  }
 }
}
