// Fake server.dll confined to smoke/ (never part of distribution).
#include <windows.h>
class Vector {public:float x,y,z;};
class Matrix {public:float data[3][3];};
static float fraction=0.5f;
namespace pub {
namespace Player {
    __declspec(dllexport) int GetBase(const unsigned& id,unsigned& out){out=12;return id==42?0:3;}
    __declspec(dllexport) int GetSystem(const unsigned& id,unsigned& out){out=77;return id==42?0:3;}
    __declspec(dllexport) int GetShip(const unsigned& id,unsigned& out){out=900;return id==42?0:3;}
    __declspec(dllexport) int GetRemainingHoldSize(const unsigned& id,float& out){out=50;return id==42?0:3;}
}
namespace SpaceObj {
    __declspec(dllexport) int GetLocation(unsigned id,Vector& pos,Matrix& rot){pos={1,2,3};rot={};return id==900?0:3;}
    __declspec(dllexport) int GetHealth(const unsigned& id,float& a,float& b){a=100*fraction;b=100;return id==900?0:3;}
    __declspec(dllexport) int GetShieldHealth(const unsigned& id,float& a,float& b,bool& up){a=40;b=80;up=true;return id==900?0:3;}
    __declspec(dllexport) int GetTarget(const unsigned& id,unsigned& target){target=901;return id==900?0:3;}
    __declspec(dllexport) int GetMotion(unsigned id,Vector& speed,Vector& spin){speed={4,5,6};spin={};return id==900?0:3;}
    __declspec(dllexport) int SetRelativeHealth(const unsigned& id,float value){fraction=value;return id==900?0:3;}
}
}
extern "C" __declspec(dllexport) int __cdecl BridgeEngineMarker(){return 1;}
