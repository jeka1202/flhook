#ifndef PILOTSEAT_TEST
#include "PCH.hpp"
#include "Fluf.hpp"
#include "FlufModule.hpp"
#include <cwchar>
#include <cstring>
#include <cstdlib>
#endif

class PilotSeat final : public FlufModule
{
    bool attempted = false;
    struct Pipe {
        HANDLE h;
        ~Pipe() { if(h != INVALID_HANDLE_VALUE) CloseHandle(h); }
    };
public:
    std::string_view GetModuleName() override { return "PilotSeat"; }
    bool BeforeLogin(SLoginInfo& li, uint) override {
        wchar_t session[80]{}, owner[20]{};
        auto n=GetEnvironmentVariableW(L"FLPILOT_SEAT",session,80);
        if(n==0) return true; // Ordinary launch: keep the player's profile.
        if(attempted||n!=56||std::wcsncmp(session,L"FLPilot-",8)!=0)return false;
        attempted=true;
        if(std::wcsspn(session+8,L"0123456789ABCDEF")!=48)return false;
        auto length=GetEnvironmentVariableW(L"FLPILOT_OWNER",owner,20);
        if(!length||length>=20)return false;
        std::wstring endpoint=LR"(\\.\pipe\)";
        endpoint+=session;
        Pipe pipe{CreateFileW(endpoint.c_str(),GENERIC_READ|GENERIC_WRITE,0,nullptr,OPEN_EXISTING,
            SECURITY_SQOS_PRESENT|SECURITY_IDENTIFICATION,nullptr)};
        if(pipe.h==INVALID_HANDLE_VALUE)return false;
        ULONG pid=0;
        if(!GetNamedPipeServerProcessId(pipe.h,&pid)||pid!=std::wcstoul(owner,nullptr,10))return false;
        DWORD done=0;
        unsigned char signal=20;
        if(!WriteFile(pipe.h,&signal,1,&done,nullptr)||done!=1)return false;
        SLoginInfo temp{};
        static_assert(sizeof(temp.account)==72);
        DWORD bytes=0;
        while(bytes<72){
            if(!ReadFile(pipe.h,reinterpret_cast<unsigned char*>(temp.account)+bytes,72-bytes,&done,nullptr)||!done){
                SecureZeroMemory(&temp,sizeof(temp));return false;
            }
            bytes+=done;
        }
        bool valid=temp.account[0]&&temp.account[35]==0;
        for(auto c:temp.account)if(c&&c!='-'&&!(c>='a'&&c<='z')&&!(c>='0'&&c<='9'))valid=false;
        if(valid)std::memcpy(li.account,temp.account,72);
        SecureZeroMemory(&temp,sizeof(temp));
        signal=valid?1:0;
        return WriteFile(pipe.h,&signal,1,&done,nullptr)&&done==1&&valid;
    }
};
SETUP_MODULE(PilotSeat);
