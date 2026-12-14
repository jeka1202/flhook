// Synthetic common.dll for ABI regression only. Never distributed.
#include <windows.h>
#include <cstring>
class Vector {public:float x,y,z;};
namespace Archetype {
    struct Equipment {unsigned char data[160];};
    struct Ship {unsigned char data[328];};
    static Equipment launcher={},ammo={},ore={},bots={},bats={};
    static Ship ship={};
    __declspec(dllexport) Equipment* GetEquipment(unsigned id){
        float volume=1.0f;unsigned projectile=1002;
        memcpy(launcher.data+92,&volume,4);memcpy(launcher.data+152,&projectile,4);
        memcpy(ammo.data+92,&volume,4);memcpy(ore.data+92,&volume,4);
        memcpy(bots.data+92,&volume,4);memcpy(bats.data+92,&volume,4);
        switch(id){case 999:return &launcher;case 1002:return &ammo;case 1003:return &bots;case 1004:return &bats;case 1005:return &ore;default:return nullptr;}
    }
    __declspec(dllexport) Ship* GetShip(unsigned id){
        if(id!=999)return nullptr;unsigned limit=3;
        memcpy(ship.data+320,&limit,4);memcpy(ship.data+324,&limit,4);return &ship;
    }
}
namespace Universe {
    struct IBase{unsigned char data[84];};
    struct IZone{unsigned char data[136];};
    static IBase base={};
    static IZone zone={};
    __declspec(dllexport) IBase* get_base(unsigned id){
        if(id!=12)return nullptr;unsigned solar=901;
        memcpy(base.data+4,&id,4);memcpy(base.data+40,&solar,4);return &base;
    }
}
namespace CmnAsteroid {
    struct LootableZone {unsigned fields[10];};
    static LootableZone loot={{0,9999,0,1005,0,0,1,100,0,1}};
    class CAsteroidField {
    public:
        __declspec(dllexport) bool near_field(const Vector& pos){return pos.x>=0;}
        __declspec(dllexport) const Universe::IZone* get_lootable_zone(const Vector&) const {
            unsigned id=123,sys=77;const void* p=&loot;
            memcpy(Universe::zone.data+4,&id,4);memcpy(Universe::zone.data+8,&sys,4);
            memcpy(Universe::zone.data+132,&p,4);return &Universe::zone;
        }
    };
    static CAsteroidField field;
    class CAsteroidSystem{
    public:
        __declspec(dllexport) CAsteroidField* FindFirst(){return &field;}
        __declspec(dllexport) CAsteroidField* FindNext(){return nullptr;}
    };
    static CAsteroidSystem system;
    __declspec(dllexport) CAsteroidSystem* Find(unsigned id){return id==77?&system:nullptr;}
}
extern "C" __declspec(dllexport) int __cdecl BridgeCommonMarker(){return 1;}
