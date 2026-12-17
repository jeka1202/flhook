#pragma once
#include <cwchar>
namespace cargo {
enum Action { Destination=20,Transfer,Capacity,Open,Minus,Plus,Max,Up,Down,Quantity,Status,Range,One,Cell=100 };
static constexpr int Items=41,Places=4,Visible=27;
static const wchar_t* const goods[Items]={
 L"Water",L"Oxygen",L"Food",L"Copper",L"Gold",L"Silver",L"Diamonds",L"Polymers",L"Artifacts",L"Luxury goods",L"Optics",L"Engine parts",L"Robots",L"Niobium",L"Cobalt",L"Helium",L"Scrap",L"Steel",L"Titanium",L"Beryllium",L"Pharmacies",L"Fertilizer",L"Platinum",L"Consumer goods",L"Machinery",L"Textiles",L"Hydrogen",L"Boron",L"Bauxite",L"Construction",L"Crystals",L"Neon",L"Silicon",L"Ceramics",L"Aluminium",L"Minerals",L"Chemicals",L"Seeds",L"Fruit",L"Batteries",L"Ice"};
inline int volume(int id){return id<2?id+1:1+(id-2)%4;}
struct Store {
 int units[Places][Items]={};
 int source=0,target=1,selected=-1,qty=0,offset=0,menu=0;
 const wchar_t* note=L"Select cargo";
 Store(){
  units[0][0]=15;units[0][1]=10;
  for(int j=2;j<Items;j++)units[1][j]=98+j;
  units[2][0]=60;units[3][0]=90;
 }
 int used()const{int n=0;for(int j=0;j<Items;j++)n+=units[0][j]*volume(j);return n;}
 int count()const{int n=0;for(int v:units[source])if(v)n++;return n;}
 int item(int pos)const{
  if(pos<0||pos>=Visible)return -1;
  int wanted=offset+pos;
  for(int j=0;j<Items;j++)if(units[source][j]&&wanted--==0)return j;
  return -1;
 }
 int limit()const{
  if(selected<0||target==source)return 0;
  int total=units[source][selected];
  if(target!=0)return total;
  int fit=(100-used())/volume(selected);
  return total<fit?total:fit;
 }
 void clear(){selected=-1;qty=0;note=L"Select cargo";}
 void choose(int n){
  if(n<0||n>=Places)return;
  if(target==n)target=source;
  source=n;offset=0;menu=0;clear();
 }
 void destination(int n){
  if(n<0||n>=Places||n==source)return;
  target=n;menu=0;
  if(selected>=0){
   int m=limit();if(qty>m)qty=m;if(!qty&&m)qty=1;
   note=m?L"Ready":L"Cargo hold full";
  }
 }
 int option(int cell)const{
  if(!menu||cell<0||cell%3!=1)return -1;
  int row=cell/3;
  for(int j=0;j<Places;j++)if((menu==Open||j!=source)&&row--==0)return j;
  return -1;
 }
 void press(int a,int step=1){
  if(a>=1&&a<=Places){choose(a-1);return;}
  if(a==Destination||a==Open){menu=menu==a?0:a;return;}
  if(menu){
   int j=option(a-Cell);
   if(j>=0){if(menu==Open)choose(j);else destination(j);}
   menu=0;return;
  }
  if(a==Up||a==Down){
   if(a==Up&&offset>0)offset-=3;
   else if(a==Down&&offset+Visible<count())offset+=3;
   else return;
   clear();return;
  }
  if(a>=Cell&&a<Cell+Visible){
   selected=item(a-Cell);qty=limit()?1:0;
   note=selected<0?L"Select cargo":qty?L"Ready":L"Cargo hold full";return;
  }
  if(selected<0){note=L"Select cargo";return;}
  const int m=limit();
  if(!m){note=L"Cargo hold full";return;}
  if(a==Plus)qty=qty+step>m?m:qty+step;
  if(a==Minus)qty=qty-step<1?1:qty-step;
  if(a==Max)qty=m;
  if(a==One)qty=1;
  if(a!=Transfer)return;
  if(qty<1||qty>m||source==target)return;
  units[source][selected]-=qty;units[target][selected]+=qty;
  if(offset&&offset>=count())offset-=3;
  clear();note=L"Test transfer complete";
 }
};
}
