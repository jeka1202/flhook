#pragma once
#include <stdint.h>
#include <string.h>
#include <stddef.h>
namespace live {
constexpr int Capacity=96,Pages=16,Chars=64;
struct Box {int x,y,w,h,kind,action;};
struct Header {int magic,count,pages,page;};
struct Part {Box box;int model; wchar_t text[Pages][Chars];};
struct Layout {Header header; Part items[Capacity];};
static_assert(sizeof(Header)==16&&sizeof(Box)==24&&sizeof(wchar_t)==2,"wire ABI");
constexpr size_t MaxBytes=sizeof(Layout);
inline bool Decode(Layout& out,const unsigned char* bytes,size_t len){
 if(len<sizeof(Header)||len>MaxBytes)return false;
 Header h;memcpy(&h,bytes,sizeof h);bytes+=sizeof h;
 if((h.magic!=0x34554c46&&h.magic!=0x35554c46&&h.magic!=0x36554c46&&h.magic!=0x37554c46&&h.magic!=0x37554c50)||h.count<1||h.count>Capacity||h.pages<1||h.pages>Pages||h.page<0||h.page>=h.pages)return false;
 size_t labels=h.pages*Chars*2;
 if(len!=sizeof(Header)+h.count*(sizeof(Box)+labels))return false;
 bool demo=h.magic==0x36554c46||h.magic==0x37554c46;
 if(demo&&h.pages!=4)return false;
 bool seen[127]={};
 out.header=h;
 for(int n=0;n<h.count;n++){
  Part& p=out.items[n];Box& b=p.box;
  memcpy(&b,bytes,sizeof b);bytes+=sizeof b;
  if(b.kind<0||b.kind>0x1f0a)return false;
  p.model=b.kind>>8;b.kind&=255;
  if(p.model){
   if(h.magic!=0x37554c46&&h.magic!=0x37554c50)return false;
   if(p.model<=12?(b.kind<3||b.kind>6):(b.kind==0||(b.kind>=3&&b.kind<=6)))return false;
  }
  if(b.kind==10&&(!p.model||b.action))return false;
  if(b.x<0||b.x>798||b.y<0||b.y>598||b.w<2||b.w>800-b.x||b.h<2||b.h>600-b.y||
    b.kind<0||b.kind>10||b.action<0)return false;
  if(b.action<=h.pages){if(b.action&&b.kind!=1&&b.kind!=7)return false;}
  else if(!demo)return false;
  else if(b.action>=100&&b.action<=126){if(b.kind!=2&&b.kind!=8&&b.kind!=9)return false;}
  else if(b.action<20||b.action>32||(b.kind!=0&&b.kind!=1&&b.kind!=7))return false;
  if(demo&&b.action){
   if(seen[b.action])return false;
   seen[b.action]=true;
  }
  memcpy(p.text,bytes,labels);bytes+=labels;
  for(int j=0;j<h.pages;j++){
   if(p.text[j][Chars-1])return false;
   for(auto c:p.text[j])if((c&&c<32)||c=='<'||(c>=0xd800&&c<=0xdfff))return false;
  }
 }
 if(demo)for(int i=1;i<=126;i++)if((i<=4||(i>=20&&i<=32)||i>=100)&&!seen[i])return false;
 return true;
}
inline bool SameGeometry(const Layout& a,const Layout& b){
 if(a.header.count!=b.header.count)return false;
 for(int n=0;n<a.header.count;n++)if(a.items[n].model!=b.items[n].model||memcmp(&a.items[n].box,&b.items[n].box,sizeof(Box)))return false;
 return true;
}
}
namespace live {
inline bool Panel(int kind){return kind>=3&&kind<=6;}
struct Fit {float sx,sy,dx,dy;int kind,index;};
inline Fit Bounds(const Layout& layout){
 int x=800,y=600,r=0,b=0,index=-1,count=0;
 for(int i=0;i<layout.header.count;i++){
  const Box& box=layout.items[i].box;
  if(!Panel(box.kind))continue;
  if(index<0)index=i;
  count++;
  if(box.x<x)x=box.x;if(box.y<y)y=box.y;
  if(box.x+box.w>r)r=box.x+box.w;if(box.y+box.h>b)b=box.y+box.h;
 }
 if(index<0)return {1,1,0,0,3,-1};
 // Measurements of the stock 596 x 214 prompt and its 1.1464 model width.
 return {(r-x)/596.f,(b-y)/214.f,((x+r)*.5f-400)/520.f,(300-(y+b)*.5f)/520.f,
   layout.items[index].box.kind,count==1?index:-1};
}
}
