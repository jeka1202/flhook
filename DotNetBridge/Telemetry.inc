// Read-only, bounded movement telemetry for JSONBuddy.
// SSPObjUpdateInfo in archived FLCoreServer.h: ship, quaternion, vector,
// double timestamp, 2 floats, char state. No client pointer is retained.
struct MovementSample {uint64_t arrival;double timestamp;unsigned ship,state;};
static_assert(sizeof(MovementSample)==24,"movement sample ABI");
struct MovementWire {
    unsigned ship;float quaternion[4],position[3];double timestamp;
    float unused,throttle;unsigned char mode;
};
static_assert(offsetof(MovementWire,timestamp)==32&&offsetof(MovementWire,mode)==48,"movement wire ABI");
static const unsigned movementCapacity=256;
struct MovementQueue {MovementSample samples[movementCapacity];unsigned first,count,lost;uint64_t lastPoll;};
static MovementQueue movement[250]={};
static void ResetMovement(unsigned client){
    if(client>0&&client<250){
        auto& q=movement[client];q.first=q.count=q.lost=0;q.lastPoll=0;
    }
}
static void CaptureMovement(const void* ptr,unsigned client){
    if(state!=2||!engineVerified||!ptr||client<1||client>249||GetCurrentThreadId()!=gameThread)return;
    auto& q=movement[client];
    if(!q.lastPoll)return;
    uint64_t now=GetTickCount64();
    if(now-q.lastPoll>4000){ResetMovement(client);return;}
    MovementWire v={};SIZE_T got=0;
    if(!ReadProcessMemory(GetCurrentProcess(),ptr,&v,49,&got)||got!=49||!v.ship||!std::isfinite(v.timestamp)||v.timestamp<0)return;
    if(q.count==movementCapacity){
        q.first=(q.first+1)%movementCapacity;q.count--;q.lost++;
    }
    q.samples[(q.first+q.count)%movementCapacity]={now,v.timestamp,v.ship,v.mode};q.count++;
}
extern "C" int __stdcall FLBridge_ReadMovement(unsigned client,MovementSample* out,unsigned capacity,unsigned* used,unsigned* dropped){
    if(!out||!used||!dropped||capacity!=movementCapacity||client<1||client>249)return -3;
    *used=*dropped=0;
    if(state!=2||!engineVerified||GetCurrentThreadId()!=gameThread)return -1;
    try{
        if(!Valid(client))return 3;
        auto& q=movement[client];
        uint64_t now=GetTickCount64();
        if(q.lastPoll&&now-q.lastPoll>4000)ResetMovement(client);
        for(unsigned i=0;i<q.count;i++)out[i]=q.samples[(q.first+i)%movementCapacity];
        *used=q.count;*dropped=q.lost;q.first=q.count=q.lost=0;q.lastPoll=now;
        return 0;
    }catch(int code){return code;}catch(...){return -5;}
}
