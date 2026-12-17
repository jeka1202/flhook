#pragma once
#include "Cargo.h"
#include "Layout.h"
namespace cargo {
struct Display {
 Store state;
 wchar_t captions[live::Capacity][live::Chars]={};
 const wchar_t* names[4]={};
 void draw(const live::Layout& layout){
  for(int j=0;j<layout.header.count;j++){
   const auto& p=layout.items[j];
   if(p.box.action>=1&&p.box.action<=4){
    const int n=p.box.action-1;
    names[n]=p.text[n==0?1:0];
   }
  }
  for(int j=0;j<layout.header.count;j++){
   const auto& p=layout.items[j];const int a=p.box.action;
   auto& dst=captions[j];
   const auto& s=state;
   const wchar_t* label=p.text[s.source];
   if(a>=Cell){
    int index=a-Cell,entry=s.item(index),opt=s.option(index);
    if(opt>=0)swprintf(dst,live::Chars,L"[ %.24ls ]",names[opt]);
    else if(s.menu||entry<0)dst[0]=0;
    else swprintf(dst,live::Chars,L"%ls%ls x %d",entry==s.selected?L"> ":L"",goods[entry],s.units[s.source][entry]);
   }else if(a==Destination)swprintf(dst,live::Chars,L"%.27ls  v",names[s.target]);
   else if(a==Capacity){
    wchar_t bar[11]={};for(int k=0;k<10;k++)bar[k]=(k*10<s.used()?L'|':L'.');
    swprintf(dst,live::Chars,L"[%ls] %d / 100",bar,s.used());
   }else if(a==Quantity)swprintf(dst,live::Chars,L"QTY  %d / %d",s.qty,s.limit());
   else if(a==Status)swprintf(dst,live::Chars,L"%ls",s.menu==Open?L"Choose source":s.menu?L"Choose target":s.note);
   else if(a==Range){
    int end=s.offset+Visible;if(end>s.count())end=s.count();
    swprintf(dst,live::Chars,L"%d-%d / %d",s.count()?s.offset+1:0,end,s.count());
   }else swprintf(dst,live::Chars,L"%.63ls",label);
   dst[live::Chars-1]=0;
  }
 }
};
}
