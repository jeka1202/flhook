#include "Cargo.h"
#include <cassert>
#include <cstdio>
using namespace cargo;
int main(){
 Store s;
 assert(s.used()==35);
 s.press(2);s.press(Cell);s.press(Max);assert(s.qty==65);
 s.press(Transfer);s.press(Transfer);assert(s.used()==100&&s.units[1][2]==35);
 s.press(Cell);s.press(Max);s.press(Transfer);assert(s.used()==100);
 s.press(Destination);assert(s.option(1)==0&&s.option(4)==2&&s.option(7)==3);
 s.press(Cell+4);s.press(Max);s.press(Transfer);assert(s.units[2][2]==35);
 s.press(Open);s.press(Cell+10);assert(s.source==3);
 s.press(2);for(int j=0;j<8;j++)s.press(Down);
 assert(s.offset==12&&s.item(25)==40);
 for(int j=0;j<8;j++)s.press(Up);assert(s.offset==0);
 Store start;unsigned seed=28;
 int actions[]={1,2,3,4,Open,Destination,Cell,Cell+1,Cell+4,Cell+7,Transfer,Max,Minus,Plus,Up,Down,One};
 for(int k=0;k<50000;k++){
  seed=1664525u*seed+1013904223u;
  s.press(actions[seed%17],seed&1?10:1);
  assert(s.used()>=0&&s.used()<=100&&s.source!=s.target&&s.qty<=s.limit()&&s.qty>=0);
  for(int item=0;item<Items;item++){
   int delta=0;
   for(int j=0;j<Places;j++){assert(s.units[j][item]>=0);delta+=s.units[j][item]-start.units[j][item];}
   assert(!delta);
  }
 }
 puts("PASS: 50000 storage actions, volume, conservation, menus, paging, no repeated transfer");
}
