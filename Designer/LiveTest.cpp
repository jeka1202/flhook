#include <initializer_list>
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdio.h>
#include <assert.h>
#include "Layout.h"
#include "CargoUI.h"
static live::Layout layout;
static unsigned char data[live::MaxBytes+1];
int main(){
 FILE* f=nullptr;assert(!fopen_s(&f,"FLNativeUI.live","rb"));auto n=fread(data,1,sizeof data,f);fclose(f);
 assert(live::Decode(layout,data,n));assert(layout.header.pages==4&&layout.header.magic==0x37554c46);
 auto fit=live::Bounds(layout);
 assert(fit.index==0&&fit.sx>1.20f&&fit.sx<1.22f&&fit.sy>2.19f&&fit.sy<2.21f&&fit.dx==0&&fit.dy<0);
 for(int kind=3;kind<=6;++kind){
  data[32]=(unsigned char)kind;
  assert(live::Decode(layout,data,n)&&live::Bounds(layout).kind==kind);
 }
 data[33]=12;assert(live::Decode(layout,data,n)&&layout.items[0].model==12);
 data[33]=13;assert(!live::Decode(layout,data,n));data[33]=0;
 data[32]=3;assert(live::Decode(layout,data,n));
 int sources=0,slots=0;
 for(int i=0;i<layout.header.count;i++){
  auto& p=layout.items[i];if(p.box.action>0&&p.box.action<=4)sources++;
  if(p.box.kind==2&&!slots++){assert(p.box.x==245&&p.box.y==150);assert(!wcscmp(p.text[0],L"Water x 15"));assert(!wcscmp(p.text[1],L"Food x 100"));}
 }
 assert(slots==27&&sources==4);
 cargo::Display display;display.draw(layout);
 auto caption=[&](int a)->const wchar_t*{
  for(int i=0;i<layout.header.count;i++)if(layout.items[i].box.action==a)return display.captions[i];
  return L"missing";
 };
 assert(!wcscmp(caption(100),L"Water x 15"));
 display.state.press(20);display.draw(layout);assert(!wcscmp(caption(101),L"[ STORAGE ]"));
 display.state.press(104);display.state.press(100);display.state.press(26);display.state.press(21);display.draw(layout);
 assert(display.state.units[2][0]==75&&display.state.used()==20);
 assert(!wcscmp(caption(100),L"Oxygen x 10"));
 for(size_t q=0;q<n;q++)assert(!live::Decode(layout,data,q));
 for(int pos:{0,4,8,12,19,23,27,31,32,36,166}){
  auto save=data[pos];data[pos]=255;assert(!live::Decode(layout,data,n));data[pos]=save;
 }
 assert(live::Decode(layout,data,n));
 assert(!fopen_s(&f,"StorageGraphic.live","rb"));n=fread(data,1,sizeof data,f);fclose(f);
 assert(live::Decode(layout,data,n));
 int graphical=0;
 for(int i=0;i<layout.header.count;++i)if(layout.items[i].model)++graphical;
 assert(graphical>=6);
 puts("PASS: themed storage, model bindings and rejected invalid frame");
 HMODULE h=LoadLibraryW(L".\\FLNativeUILive.dll");assert(h);
 auto status=reinterpret_cast<LONG(__cdecl*)()>(GetProcAddress(h,"FLNativeUIStatus"));
 assert(status&&status()==-1);FreeLibrary(h);
 puts("PASS: Designer wire format, placement, four sources, 27 cells, bounds, truncated records, non-game refusal");
}
