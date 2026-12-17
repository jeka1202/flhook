#include <initializer_list>
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdio.h>
#include <assert.h>
#include "Layout.h"
static live::Layout layout;
static unsigned char data[live::MaxBytes+1];
int main(){
 FILE* f=nullptr;assert(!fopen_s(&f,"FLNativeUI.live","rb"));auto n=fread(data,1,sizeof data,f);fclose(f);
 assert(live::Decode(layout,data,n));assert(layout.header.pages==4);
 auto fit=live::Bounds(layout);
 assert(fit.index==0&&fit.sx>1.20f&&fit.sx<1.22f&&fit.sy>2.19f&&fit.sy<2.21f&&fit.dx==0&&fit.dy<0);
 for(int kind=3;kind<=6;++kind){
  data[32]=(unsigned char)kind;
  assert(live::Decode(layout,data,n)&&live::Bounds(layout).kind==kind);
 }
 data[32]=3;assert(live::Decode(layout,data,n));
 int sources=0,slots=0;
 for(int i=0;i<layout.header.count;i++){
  auto& p=layout.items[i];if(p.box.action)sources++;
  if(p.box.kind==2&&!slots++){assert(p.box.x==245&&p.box.y==150);assert(!wcscmp(p.text[0],L"Water x 15"));assert(!wcscmp(p.text[1],L"Food x 100"));}
 }
 assert(slots==27&&sources==4);
 for(size_t q=0;q<n;q++)assert(!live::Decode(layout,data,q));
 for(int pos:{0,4,8,12,19,23,27,31,32,36,166}){
  auto save=data[pos];data[pos]=255;assert(!live::Decode(layout,data,n));data[pos]=save;
 }
 assert(live::Decode(layout,data,n));
 HMODULE h=LoadLibraryW(L".\\FLNativeUILive.dll");assert(h);
 auto status=reinterpret_cast<LONG(__cdecl*)()>(GetProcAddress(h,"FLNativeUIStatus"));
 assert(status&&status()==-1);FreeLibrary(h);
 puts("PASS: Designer wire format, placement, four sources, 27 cells, bounds, truncated records, non-game refusal");
}
