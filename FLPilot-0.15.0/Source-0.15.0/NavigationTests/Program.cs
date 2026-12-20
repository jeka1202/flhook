using System.Numerics;
using FLTestClient;

static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
static (int ticks,float total) Simulate(Vector3 spawn,Vector3? departure,MiningDestination d)
{
    var plan=new MiningFlight(spawn,departure,d);
    Check(plan.Length>=Vector3.Distance(spawn,d.Center)-0.1f,"Path is shorter than straight flight");
    float sum=0;int ticks=0;
    for(;!plan.Arrived&&ticks<2600;ticks++){
        Vector3 next=plan.Step(spawn,0.5,out var direction);
        float step=Vector3.Distance(spawn,next);
        Check(step<=40.02f,"Telemetry step exceeded 80 m/s");
        Check(MiningFlight.Clear(spawn,next,d.Hazards),"Position inside prohibited volume");
        if(step>0.1f)Check(Math.Abs(direction.Length()-1)<0.001f,"Non-unit heading");
        sum+=step;spawn=next;
    }
    Check(plan.Arrived&&Vector3.Distance(spawn,d.Center)<0.1f,"Did not arrive at center");
    Console.WriteLine($"{d.Zone}: {plan.Waypoints} legs; {sum:F1} m; arrival at {spawn}; {ticks/2.0:F1} s");
    return (ticks,sum);
}
var journal=new JournalTail(80);
journal.Add("first");
var keep=journal.Since(0);
Check(!keep.Replace&&keep.Text.Trim()=="first","Journal failed to append first event");
journal.Add("second");
Check(journal.Since(keep.End).Text.Trim()=="second","Journal did not return only new text");
var hiddenCursor=journal.End;
for(int i=0;i<20;i++)journal.Add($"retained line {i}");
var resumed=journal.Since(hiddenCursor);
Check(resumed.Replace&&resumed.Text.Length<=80&&resumed.Text.StartsWith("retained line ")&&
      resumed.Text.TrimEnd().EndsWith("retained line 19")&&!resumed.Text.Contains("first"),"Journal catch-up fragmented or unbounded");
Check(journal.Since(resumed.End).Text.Length==0,"Journal repeated text without events");
Check(journal.Since(-1).Text==resumed.Text,"Copy did not include all retained text");
Console.WriteLine("Journal: exact batches, bounded complete lines, catch-up after pause, and full copy passed.");
foreach(float motion in new[]{-8f,0f,8f}){
    var ship=Vector3.Zero;
    var drift=new Vector3(motion,0,0);
    var rock=new RockMarker(1,new(120,0,0),drift,8);
    var velocity=Vector3.Zero;
    for(int t=0;t<180;t++){
        var newVel=RockApproach.Velocity(ship,velocity,rock,.1f);
        Check(newVel.Length()<=25.001f&&Vector3.Distance(velocity,newVel)<=2.401f,"Approach exceeded limits");
        var probeStep=ship+newVel*.1f;
        Check(RockApproach.Clear(ship,probeStep,new[]{rock},.1f),"Approach hit moving model rock");
        ship=probeStep;velocity=newVel;rock=rock with {Position=rock.Position+drift*.1f};
        if(t>130)Check(Math.Abs(RockApproach.Gap(ship,rock)-50)<.6f,"Surface gap did not stabilize");
    }
}
Check(!RockApproach.Clear(Vector3.Zero,new(30,0,0),new[]{new RockMarker(2,new(15,0,0),Vector3.Zero,8)},1),
    "Swept obstruction was not respected");
Check(!RockApproach.Clear(Vector3.Zero,Vector3.Zero,new[]{new RockMarker(2,new(0,20,0),new(0,-40,0),8)},1),
    "Moving rock crossing a stationary ship was missed");
Console.WriteLine("Rock approach: 50m surface gap at ±8m/s drift, speed/acceleration caps, swept safety passed.");
var localRange=new ModelRange();
var frontRock=new RockMarker(41,new(0,0,-60),Vector3.Zero,8);
var backRock=new RockMarker(42,new(0,0,-100),Vector3.Zero,8);
localRange.Advance(0,[backRock,frontRock]);
localRange.Fire(Vector3.Zero,backRock,0);
Check(localRange.Shots==1&&localRange.Hits==0&&localRange.Tracer.HasValue,"Local shot was an instant hit or not started");
Check(localRange.Advance(.2,[backRock,frontRock]) is null,"Premature hit");
Check(localRange.Advance(.7,[backRock,frontRock]) is {Id:41}&&localRange.Hits==1&&localRange.Tracer is null,
    "Local collision did not pick the first obstruction");
Check(localRange.Advance(.8,[backRock,frontRock]) is null&&localRange.Hits==1,"One local shot hit twice");
var misses=new ModelRange();
misses.Advance(0,[frontRock]);misses.Fire(Vector3.Zero,frontRock,0);
Check(misses.Advance(1.0,[]) is null&&misses.Hits==0&&misses.Tracer is null,"Vanished target got a hit or projectile failed to expire");
Check(Math.Abs(ModelRange.Intersection(new(10,0,0),new(-10,0,0),2)-.4)<1e-5&&
    float.IsPositiveInfinity(ModelRange.Intersection(new(10,3,0),new(-10,3,0),2)),"Continuous path tests failed");
Check(FieldCamera.Project(Vector3.Zero,Quaternion.Identity,new(10,0,-50),out var screen)&&Math.Abs(screen.X-.2f)<1e-5&&
    !FieldCamera.Project(Vector3.Zero,Quaternion.Identity,new(0,0,50),out _),"Perspective front/behind projection failed");
var leftTurn=Quaternion.CreateFromAxisAngle(Vector3.UnitY,MathF.PI/2);
Check(FieldCamera.Project(Vector3.Zero,leftTurn,new(-50,0,0),out var centered)&&Math.Abs(centered.X)<1e-5,"First-person view did not turn with the ship");
Console.WriteLine("Model fire: actual flight, first local collision, no phantom target, miss expiry. First-person projection: front, back and rotated camera passed.");
var monitor=new CargoWindow(ComparisonPhase.Original,100);
var nearCargo=new SeenLoot(123,2,1,new(40,0,0));
var farCargo=new SeenLoot(124,2,1,new(800,0,0));
Check(!monitor.Receive([nearCargo],Vector3.Zero,99).Any(),"Pre-window cargo leaked into comparison");
Check(monitor.Receive([nearCargo,farCargo,nearCargo],Vector3.Zero,101).Single().Id==123&&monitor.Nearby==1,
    "Cargo compare did not filter duplicate and distant observations");
Check(!monitor.Receive(null,Vector3.Zero,103).Any()&&monitor.Frames==2&&monitor.BadFrames==1,"Unknown cargo format was treated as decoded");
Check(!monitor.Receive([new SeenLoot(125,2,1,Vector3.Zero)],Vector3.Zero,110).Any()&&monitor.Nearby==1,
    "Post-window cargo leaked into comparison");
Console.WriteLine("Field comparison: bounded observation window, duplicate suppression, out-of-range and undecodable cargo tests passed.");
static byte[] Invite(uint id)=>new PacketWriter(Ch.Common,CommonOp.ChatMsg).U32(GroupMessage.Invited).U32(id).ToArray()[2..];
var groupOpt=new BotOptions{AutoJoinGroups=false};
using(var invites=new Bot(1,groupOpt)){
    const uint host=10;
    Check(invites.TakeGroupInvite(5,true,true)==0,"Accepted without invite");
    invites.OnGroupControl(Invite(0));
    Check(invites.TakeGroupInvite(5,true,true)==0,"Accepted empty inviter");
    invites.OnGroupControl(Invite(host));
    Check(invites.TakeGroupInvite(5,true,false)==0,"Auto accepted while off");
    Check(invites.TakeGroupInvite(5,false,true)==0,"Accepted while out of game");
    Check(invites.TakeGroupInvite(5,true,true)==host,"Did not accept selected invite");
    Check(invites.TakeGroupInvite(5,true,true)==0,"Invite accepted twice");
    groupOpt.AutoJoinGroups=true;
    invites.OnGroupControl(Invite(14));
    Check(invites.TakeGroupInvite(.01,true,false)==0,"Group autopilot delay bypassed");
    Check(invites.TakeGroupInvite(5,true,false)==14,"Autopilot did not join valid invite");
    invites.OnGroupControl(Invite(15));
    Check(invites.TakeGroupInvite(35,true,false)==0,"Accepted expired invite");
    var pkt=new PacketReader(Bot.GroupCommand(GroupMessage.Join,host).ToArray());
    Check(pkt.U8()==CommonOp.ChatMsg&&pkt.U8()==Ch.Common&&pkt.U32()==8&&pkt.U32()==2&&pkt.U32()==host&&
        pkt.U32()==ChatId.GroupControl&&pkt.U32()==0&&pkt.Remaining==0,"Invalid standard group response frame");
}
Console.WriteLine("Group invite: manual/automatic, invalid and expired invitations, single accept, wire format passed.");
var account=new NativeAccount("ABCDEF01-23456789-ABCDEF02-ABCDEF03","Miner");
using(var bot=new Bot(1,new BotOptions{ NativeProfile=account })){
    Check(bot.CharName=="Miner"&&bot.Account==account.Account,"Client did not use the selected native account");
}
using(var bot=new Bot(9,new BotOptions{ AccountPrefix="oldprefix", NamePrefix="Lab" })){
    Check(bot.Account=="oldprefix-009"&&bot.CharName=="Lab09","Changed identity for legacy virtual pilot");
}
try{ _=new NativeAccount("oldprefix-009","Miner");throw new Exception("Virtual string accepted as a native account"); }catch(ArgumentException){}
var point=new Vector3(100,0,0);
Check(FieldVolley.ReadPoint("100 0 0")==point&&FieldVolley.ReadPoint("") is null,"Coordinate parsing failed");
Check(FieldVolley.Allowed(Vector3.Zero,point,Vector3.Zero,Array.Empty<Vector3>(),out _),"Center shot rejected");
Check(!FieldVolley.Allowed(Vector3.Zero,point,Vector3.Zero,new[]{new Vector3(400,0,0)},out _),"Known ship beyond aim not rejected");
Check(!FieldVolley.Allowed(new(300,0,0),new(400,0,0),Vector3.Zero,Array.Empty<Vector3>(),out _),"Shot outside field allowed");
Check(!FieldVolley.Allowed(Vector3.Zero,new(0,0,180),Vector3.Zero,Array.Empty<Vector3>(),out _),"Overlong shot allowed");
foreach(var ids in new ushort[][]{ new ushort[]{23}, new ushort[]{23,29} }){
    var reader=new PacketReader(FieldVolley.Encode(101,point,ids));
    Check(reader.U8()==CommonOp.FireWeapon&&reader.U8()==Ch.Common&&reader.U32()==101,"Not an ordinary FireWeapon frame");
    var flags=reader.U8();
    Check(flags==(ids.Length==1?0x40:0)&&reader.Vec()==point,"Invalid shot position or flags");
    if(ids.Length>1)Check(reader.U8()==ids.Length,"Wrong count");
    foreach(ushort id in ids)Check(reader.U16()==id,"Wrong mounted gun ID");
    Check(reader.Remaining==0,"Shot appended other events");
}
Console.WriteLine("Native identity, single/multiple gun frames and field safety tests passed.");
foreach(bool start in new[]{false,true})
{
    var frame=new PacketReader(TravelWire.Cruise(1001,start).ToArray());
    Check(frame.U8()==0x0e && frame.U8()==1 && frame.U32()==1001 && frame.U8()==(start?1:0) && frame.U8()==0 && frame.Remaining==0,
        "Wrong cruise frame");
}
foreach(uint next in new uint[]{0,3003})
{
    var frame=new PacketReader(TravelWire.Request(1001,2002,next).ToArray());
    Check(frame.U8()==0x31 && frame.U8()==3 && frame.U8()==(next==0?0:2) && frame.U32()==1001 &&
        frame.U32()==2002 && frame.U32()==next && frame.U8()==0 && frame.Remaining==0,"Wrong normal entrance request");
    foreach(bool start in new[]{false,true})
    {
        var e=new PacketReader(TravelWire.Lane(1001,2002,3003,start).ToArray());
        Check(e.U8()==(start?0x0f:0x10)&&e.U8()==1&&e.U32()==1001&&e.U32()==2002&&e.U32()==3003,"Wrong lane frame");
        Check(start ? e.Remaining==1&&e.U8()==0 : e.Remaining==0,"Wrong lane frame length");
    }
}
Check(TravelWire.Allowed(0,4,0,false)&&TravelWire.Allowed(2,5,1,true),"Successful server permission not recognized");
Check(!TravelWire.Allowed(2,4,0,false)&&!TravelWire.Allowed(0,4,255,false)&&!TravelWire.Allowed(0,3,0,false)&&
    !TravelWire.Allowed(0,0,0,false),"Gate advanced without permission");
Console.WriteLine("Cruise, gate, lane and permission encoders passed.");
var inFire=new PacketReader(FieldVolley.Encode(100,new Vector3(0,0,10),new ushort[]{15}),2);
Check(IncomingFire.Read(inFire) is {Shooter:100} && inFire.Remaining==0,"Missing ordinary incoming gunshot");
var compact=new PacketWriter(Ch.Common,CommonOp.FireWeapon).U32(100).U8(0x40|0x01|0x08|0x10)
    .U8(127).U16(32767).U8(0).U16(15).ToArray();
Check(IncomingFire.Read(new PacketReader(compact,2)) is {Aim:var cp} && Vector3.Distance(cp,new(64,8192,0))<.01,"Bad compressed aim");
var shooter=new Vector3(0,0,-250);
Check(IncomingFire.Threatens(shooter,new(0,0,12),Vector3.Zero),"Directed volley was ignored");
Check(!IncomingFire.Threatens(shooter,new(150,0,0),Vector3.Zero),"Side shot treated as attack");
Check(!IncomingFire.Threatens(shooter,new(0,0,-150),Vector3.Zero),"Shot ended well before the pilot");
var tracked=new DefensiveTrack();
tracked.Confirm(100,10);
tracked.Seed(100,new CombatPosition(shooter,Vector3.Zero,9.6),10);
Check(tracked.Lead(Vector3.Zero,10,600,600,out _),"Last known position before damage was ignored");
Check(!tracked.Lead(Vector3.Zero,11,600,600,out _),"Expired position still eligible");
var lootFrame=new PacketWriter(Ch.Server,0x28).U32(10).U8(5).U8(1)
 .U32(101).U16(15).F32(100).U16(2).U16(16).F32(100).F32(0).Vec(new(25,0,0)).U8(0).U8(0).ToArray();
Check(ObservationWire.Loot(new PacketReader(lootFrame,2)) is {Length:1} cargo&&cargo[0].Id==101&&cargo[0].Units==2,"Cargo observation layout mismatch");
Check(ObservationWire.Loot(new PacketReader(lootFrame[..^1],2)) is null,"Truncated air cargo accepted");
using(var pilot=new Bot(1,new BotOptions{AutoJoinGroups=false}))
{
    var logs=new List<string>();
    pilot.Logged+=(b,l,x)=>logs.Add(x);
    var ty=typeof(Bot);
    var wireIn=ty.GetMethod("Dispatch",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!;
    void Receive(byte[] bytes)=>wireIn.Invoke(pilot,new object[]{bytes});
    ty.GetProperty("State")!.SetValue(pilot,BotState.InSpace);
    ty.GetProperty("ShipId")!.SetValue(pilot,404u);
    pilot.SetDefensiveFire(true);
    Receive(new PacketWriter(Ch.Common,CommonOp.UpdateObject).U8(0).U32(505).Vec(new(0,0,-250))
        .U32(0).U8(0).F32(1).ToArray());
    Receive(FieldVolley.Encode(505,new Vector3(200,0,0),new ushort[]{15}));
    Check(!logs.Any(x=>x.Contains("DIRECTED_FIRE")),"Protocol routed an unrelated shot to defence");
    Receive(FieldVolley.Encode(505,Vector3.Zero,new ushort[]{15}));
    Check(logs.Any(x=>x.Contains("DIRECTED_FIRE #505")),"Receive path discarded directed shot");
    Receive(new PacketWriter(Ch.Server,ServerOp.CreateGuided).U16(1).U32(505).U16(15).U32(404).U16(0)
        .U32(103).Vec(Vector3.Zero).U32(0).ToArray());
    Check(logs.Any(x=>x.Contains("103")),"Receive path ignored targeted incoming object");
    pilot.ToggleFieldObservation();
    Receive(lootFrame);
    Check(logs.Any(x=>x.Contains("LOOT_SEEN #101")),"Receive path dropped genuine fixture cargo");
    pilot.ToggleFieldObservation();
    Check(logs.Any(x=>x.Contains("frames=1 decoded=1 nearby=1")),"Observation counter disagrees with packet path");
}
Console.WriteLine("Defence: ordinary/compressed shot, threat direction, pre-attack contact and fresh-position gate passed; passive cargo parser passed.");
var noHazards=Array.Empty<FlightSphere>();
var towardX=Vector3.UnitX;
var planOrigin=Vector3.Zero;
var step=CombatSteering.Plan(planOrigin,towardX,Vector3.Zero,planOrigin,new(700,0,0),new(0,0,24),600,1,.5f,false,1,noHazards);
Check(step.Mode==CombatMoveMode.Chase&&step.Position.X>20&&step.Position.Z>0&&step.Speed<=80.01f,"No bounded lead pursuit");
step=CombatSteering.Plan(planOrigin,towardX,Vector3.Zero,planOrigin,new(280,0,0),Vector3.Zero,600,1,.5f,false,1,noHazards);
var opposite=CombatSteering.Plan(planOrigin,towardX,Vector3.Zero,planOrigin,new(280,0,0),Vector3.Zero,600,1,.5f,false,-1,noHazards);
Check(step.Mode==CombatMoveMode.Strafe&&Math.Sign(step.Position.Z)==-Math.Sign(opposite.Position.Z),"Strafe didn't change side");
step=CombatSteering.Plan(planOrigin,towardX,Vector3.Zero,planOrigin,new(65,0,0),Vector3.Zero,600,1,.5f,false,1,noHazards);
Check(step.Mode==CombatMoveMode.BreakAway&&step.Position.X<0&&Math.Abs(step.Position.Z)>10,"Too-close target did not trigger a break");
step=CombatSteering.Plan(planOrigin,towardX,Vector3.Zero,planOrigin,new(650,0,0),Vector3.Zero,600,1,.5f,false,1,
    new[]{new FlightSphere("dock",new(58,0,0),25)});
Check(step.Mode==CombatMoveMode.Avoid&&step.Position.X<1,"Approach continued through a mapped obstacle");
var returnStep=CombatSteering.Plan(new(1230,0,0),towardX,Vector3.Zero,planOrigin,new(1780,0,0),Vector3.Zero,600,1,.5f,false,1,noHazards);
Check(returnStep.Position.X<1230&&returnStep.Mode==CombatMoveMode.Avoid,"Leash did not turn the virtual pilot back");
var newFacing=CombatSteering.Turn(towardX,-towardX,.3f);
Check(Math.Abs(Math.Acos(Vector3.Dot(towardX,newFacing))-.3)<.001,"Instant U-turn slipped through angle limit");
Console.WriteLine("Combat steering: lead pursuit, both strafing sides, close break, mapped obstacle, turn cap and leash passed.");
var d2=new MiningDestination("li01","synthetic","scrap",new(10000,0,0),new[]{new FlightSphere("obstacle",new(5000,0,0),1500)});
Check(new MiningFlight(Vector3.Zero,null,d2).Waypoints>1,"Obstacle was not routed around");
Simulate(Vector3.Zero,null,d2);
try{ _=new MiningFlight(new(5000,0,0),null,d2);throw new Exception("Unsafe start accepted"); }catch(InvalidOperationException){}
Check(!MiningFlight.Clear(Vector3.Zero,d2.Center,d2.Hazards),"Obstacle did not intersect original path");
if(args.Length>0)
{
    var chart=FlightCatalog.Load(args[0]);
    var names=UniverseNames.Load(args[0]);
    using(var virtualPilot=new Bot(2,new BotOptions{AutoJoinGroups=false}))
    {
        var ty=typeof(Bot);
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var receive=ty.GetMethod("Dispatch",flags)!;
        var move=ty.GetMethod("MoveCombat",flags)!;
        var now=ty.GetProperty("Now",flags)!;
        ty.GetProperty("State")!.SetValue(virtualPilot,BotState.InSpace);
        ty.GetProperty("ShipId")!.SetValue(virtualPilot,900u);
        ty.GetProperty("SystemId")!.SetValue(virtualPilot,FLHash.CreateID("li01"));
        var start=new Vector3(-55000,0,-2900);
        ty.GetProperty("Position")!.SetValue(virtualPilot,start);
        var enemy=start+new Vector3(500,0,0);
        virtualPilot.SetCombatManeuvers(true,chart);
        void Feed(byte[] bytes)=>receive.Invoke(virtualPilot,new object[]{bytes});
        bool Step(double offset=0)=>(bool)move.Invoke(virtualPilot,new object[]{(double)now.GetValue(virtualPilot)!+offset,.25})!;
        Feed(new PacketWriter(Ch.Common,CommonOp.UpdateObject).U8(0).U32(901).Vec(enemy).U32(0).U8(0).F32(1).ToArray());
        Check(!Step()&&virtualPilot.Position==start,"Pilot attacked neutral traffic");
        Feed(FieldVolley.Encode(901,start,new ushort[]{5}));
        Check(Step()&&Vector3.Distance(virtualPilot.Position,enemy)<500,"Directed fire did not start maneuver");
        var interrupt=virtualPilot.Position;
        Check(!Step(2)&&virtualPilot.Position==interrupt,"Pilot continued on stale contact");
        Console.WriteLine("Combat integration: neutral ignored, directed fire starts pursuit, stale target stops.");
    }
    uint ny=FLHash.CreateID("li01");
    var rally=chart.Manhattan;
    Check(rally.Nickname.Equals("dock_ring_li01_01",StringComparison.OrdinalIgnoreCase),"Wrong docking ring");
    Check(rally.ObjectPosition==new Vector3(-33267,0,-28810),"Stock Manhattan ring center mismatch");
    Check(Math.Abs(chart.CruiseSpeed-300)<.01,"Stock cruise speed unexpected");
    Check(names.SystemOfBase(FLHash.CreateID("li01_01_base"))==ny,"Stock BINI base-system not mapped");
    var destinations=chart.Stops(ny);
    Check(destinations.Any(x=>x.Label.StartsWith("Питтсбург")),"Pittsburgh ring missing");
    Check(destinations.Any(x=>x.JumpTo is not null && names.JumpDestination(FLHash.CreateID(x.Nickname))==FLHash.CreateID(x.JumpTo)),"Jump map diverged");
    Check(destinations.Any(x=>x.Label.StartsWith("Торговое кольцо")),"No trade lane rings");
    var lanes=destinations.Select(x=>chart.Lane(x)).Where(x=>x is not null).Select(x=>x!.Value.Stops).ToArray();
    Check(lanes.Length>=2&&lanes.All(l=>l.Length>=2),"Could not reconstruct stock lane chains");
    Check(lanes.All(l=>l.Select(x=>x.Nickname).Distinct().Count()==l.Length),"Loop in trade lane");
    Check(lanes.Any(l=>lanes.Any(rev=>l.Select(x=>x.Nickname).SequenceEqual(rev.Reverse().Select(x=>x.Nickname)))),"No reciprocal trade lane");
    Console.WriteLine($"Stock lane directions: {lanes.Length}, longest: {lanes.Max(l=>l.Length)} rings.");
    var formation=Enumerable.Range(0,8).Select(n=>chart.Target(rally,n,8)).ToArray();
    for(var i=0;i<8;i++)for(var j=i+1;j<8;j++)
        Check(Vector3.Distance(formation[i].Center,formation[j].Center)>55,"Formation overlaps");
    foreach(var pos in formation){
        Check(Vector3.Distance(pos.Center,rally.ObjectPosition) is >400 and <800,"Rally is not by ring");
        Check(MiningFlight.Clear(pos.Center,pos.Center,pos.Hazards),"Rally inside hazard");
    }
    var deter=chart.Target(destinations.Single(x=>x.Nickname==MiningDestination.Detroit));
    Vector3 loc=formation[0].Center;
    var fast=new MiningFlight(loc,null,deter,360000);
    var elapsed=0d; float v=80, peak=0;
    while(!fast.Arrived&&elapsed<300)
    {
        var remain=fast.LegRemaining(loc);
        v=MiningFlight.CruiseStep(v,chart.CruiseSpeed,remain,.2,elapsed>=3);
        peak=Math.Max(peak,v);
        Check(remain>300||v<=80.1f,"Failed to slow near end of leg");
        var next=fast.Step(loc,.2,out _,v);
        Check(Vector3.Distance(next,loc)<=v*.2+.02,"Discontinuous fast movement");
        Check(MiningFlight.Clear(loc,next,deter.Hazards),"Fast movement crosses hazards");
        loc=next;elapsed+=.2;
    }
    Check(fast.Arrived&&elapsed is >110 and <155&&peak==300,"Cruise route did not meet expected duration");
    Console.WriteLine($"Rally {rally.Parking}; {destinations.Count} NY stops; 8 safe slots; cruise Detroit: {elapsed:F1} s");
    var defender=new DefensiveTrack();
    defender.Update(10,new(100,0,0),1);
    Check(!defender.Lead(Vector3.Zero,1,600,200,out _),"Defence started without damage");
    defender.Confirm(10,1);
    defender.Update(11,new(100,0,0),1);
    Check(!defender.Lead(Vector3.Zero,1,600,200,out _),"Defence chose different contact");
    defender.Update(10,new(100,0,0),1.1);
    defender.Update(10,new(110,0,0),1.2);
    Check(defender.Lead(Vector3.Zero,1.2,600,200,out var intercept)&&intercept.X>110,"Moving attacker lead failed");
    Check(!defender.Lead(Vector3.Zero,2.5,600,200,out _),"Stale attacker accepted");
    defender.Clear();
    Check(!defender.Lead(Vector3.Zero,1.2,600,200,out _),"Destroyed attacker was not cleared");
    Console.WriteLine("Defence: damage, matching fresh contact, stale rejection and clear passed.");
    var d=MiningDestination.ReadNewYork(args[0]);
    var settings=LocalAsteroidSettings.ReadDetroit(args[0]);
    Check(settings.Count==10&&settings.Radius==150&&settings.Offset==90&&settings.MaxSpeed==8,"Wrong stock DynamicAsteroids settings");
    var patrol=new SearchPattern(d,settings,1);
    var p=d.Center;
    var visited=new HashSet<Vector3>();
    for(int i=0;i<8;i++)
    {
        var targetPoint=patrol.Next(p,d);
        Check(targetPoint is not null,"No safe patrol sector");
        var next=targetPoint!.Value;
        Check(visited.Add(next),"Patrol revisited a sector before finishing the first loop");
        Check(Vector3.Distance(d.Center,next)+settings.Radius<settings.ZoneCore,"Sector outside the stock field");
        Check(MiningFlight.Clear(p,next,d.Hazards),"Patrol crosses hazard");
        var nav=new MiningFlight(p,null,d with { Center=next });
        while(!nav.Arrived)p=nav.Step(p,.5,out _);
    }
    // Exercise the real Bot navigation handler and its move tick without a network.
    var ring=FieldPatrolPath.Create(d,settings,FieldPatrol.Ring,0);
    var zig=FieldPatrolPath.Create(d,settings,FieldPatrol.Zigzag,0);
    Check(ring.Length==18&&zig.Length==17&&ring[^1]==d.Center&&zig[^1]==d.Center,
        "Patrol shapes are incomplete");
    Check(ring.All(p=>p.Y==d.Center.Y)&&zig.Select(p=>p.Y).Distinct().Count()==3,
        "Patrol flight levels incorrect");
    Check(ring[0]!=FieldPatrolPath.Create(d,settings,FieldPatrol.Ring,1)[0],
        "Different pilots reused the initial waypoint");
    var bounds=Math.Min(450,Math.Min(settings.Radius*3,settings.ZoneCore-settings.Radius-35));
    Check(ring.Concat(zig).All(p=>Vector3.Distance(p,d.Center)<bounds),"Patrol left safe volume");
    var blocked=d with {Hazards=new[]{new FlightSphere("block",ring[0],15)}};
    bool rejected=false;
    try{FieldPatrolPath.Create(blocked,settings,FieldPatrol.Ring,0);}
    catch(InvalidOperationException){rejected=true;}
    Check(rejected,"Patrol crossed hazard");

    var botType=typeof(Bot);
    var navFlags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
    var patrolMove=botType.GetMethod("MoveMining",navFlags)!;
    var patrolNow=botType.GetProperty("Now",navFlags)!;
    foreach(var mode in new[]{FieldPatrol.Ring,FieldPatrol.Zigzag}){
        using var b=new Bot(1,new BotOptions());
        var fixes=new List<Vector3>();
        var lines=new List<string>();
        b.Logged+=(_,_,line)=>lines.Add(line);
        botType.GetProperty("State")!.SetValue(b,BotState.InSpace);
        botType.GetProperty("ShipId")!.SetValue(b,711u);
        botType.GetProperty("Position")!.SetValue(b,d.Center);
        botType.GetProperty("SystemId")!.SetValue(b,FLHash.CreateID("li02"));
        b.StartFieldPatrol(d,mode,args[0],300);
        Check(!b.MiningStatus.Contains("к полю"),"Patrol started in wrong system");
        botType.GetProperty("SystemId")!.SetValue(b,FLHash.CreateID("li01"));
        b.StartFieldPatrol(d,mode,args[0],300);
        double t=(double)patrolNow.GetValue(b)!;
        bool Step(double dt)=>(bool)patrolMove.Invoke(b,new object[]{t+=dt,dt})!;
        for(int k=0;k<600&&!b.MiningStatus.Contains("завершён");k++){
            var prev=b.Position;
            Check(Step(.25),"Live navigation path did not advance");
            Check(Vector3.Distance(prev,b.Position)<=20.02f&&MiningFlight.Clear(prev,b.Position,d.Hazards),
                "Patrol step exceeded normal speed or crossed hazard");
            fixes.Add(b.Position);
        }
        var expected=mode==FieldPatrol.Ring?ring:zig;
        Check(b.Position==d.Center&&b.MiningStatus.EndsWith("завершён")
            &&expected.All(p=>fixes.Contains(p)), "Bot did not visit the chosen pattern and return");
        Check(lines.Count(l=>l.StartsWith("FLPATROL DONE"))==1&&!Step(.25),"Patrol repeated after one pass");
        b.StartFieldPatrol(d,mode,args[0],300);
        Check(Step(.25)&&Step(.25),"Second run did not start");
        var stoppedAt=b.Position;
        b.StopFieldPatrol();
        Check(!Step(.25)&&b.Position==stoppedAt,"Stop patrol did not freeze route");
        Console.WriteLine($"FLPilot {mode}: {expected.Length} exact waypoints, {(fixes.Count-1)*.25:F2} seconds at up to 80m/s; complete and stop verified offline.");
    }

    using(var inspectionBot=new Bot(1,new BotOptions())){
        botType.GetProperty("State")!.SetValue(inspectionBot,BotState.InSpace);
        botType.GetProperty("ShipId")!.SetValue(inspectionBot,719u);
        botType.GetProperty("Position")!.SetValue(inspectionBot,d.Center);
        botType.GetProperty("SystemId")!.SetValue(inspectionBot,FLHash.CreateID("li01"));
        var begin=botType.GetMethod("MoveMining",navFlags)!;
        var inspect=botType.GetMethod("MoveRockInspection",navFlags)!;
        var validate=botType.GetMethod("CheckMiningState",navFlags)!;
        var modelField=botType.GetField("inspectionField",navFlags)!;
        var events=new List<string>();
        inspectionBot.Logged+=(_,_,line)=>events.Add(line);
        inspectionBot.StartRockInspection(d,args[0],300);
        var sec=(double)patrolNow.GetValue(inspectionBot)!;
        Check((bool)begin.Invoke(inspectionBot,new object[]{sec,.1})!,"Inspection route was not entered");
        modelField.SetValue(inspectionBot,new LocalAsteroidField(settings,72));
        RockInspectionSnapshot? view=null;
        int stable=0, targetId=0;
        bool Move(double dt=.1)=>(bool)inspect.Invoke(inspectionBot,new object[]{sec+=dt,dt})!;
        for(int k=0;k<250;k++){
            var old=inspectionBot.Position;
            Check(Move(),"Inspection move was not handled");
            view=inspectionBot.Snapshot().RockField;
            Check(view is {Rocks.Count:10}&&view.Ship==inspectionBot.Position,"View does not show the navigated field");
            Check(Vector3.Distance(old,inspectionBot.Position)<=2.51f,"Inspection teleported or exceeded speed cap");
            var mark=view!.Rocks.SingleOrDefault(r=>r.Id==view.TargetId);
            if(view.Gap is float gap){
                Check(mark.Id!=0&&Math.Abs(gap-(Vector3.Distance(view.Ship,mark.Position)-mark.Radius))<.01,
                    "Visor gap does not match pilot geometry");
                stable=gap is >=45 and <=55&&view.TargetId==targetId?stable+1:0;
            }else stable=0;
            targetId=view.TargetId;
            if(stable>=25)break;
        }
        Check(stable>=25&&view!.TargetId!=0,"Pilot failed to retain a target in the 45–55 m band");
        var beforeLoss=inspectionBot.Position;
        Check(((LocalAsteroidField)modelField.GetValue(inspectionBot)!).Remove(view!.TargetId),"Could not remove probe target");
        Check(Move()&&inspectionBot.Snapshot().RockField is { TargetId:0, Gap:null }&&inspectionBot.Position==beforeLoss,
            "Pilot kept moving toward a disappeared target");
        for(int k=0;k<20&&inspectionBot.Snapshot().RockField?.TargetId==0;k++)Move();
        Check(inspectionBot.Snapshot().RockField?.TargetId>0
            &&events.Any(l=>l.StartsWith("FLVISOR LOST")),"Pilot did not reacquire after target loss");
        var stopped=inspectionBot.Position;
        inspectionBot.StopRockInspection();
        Check(!Move()&&inspectionBot.Snapshot().RockField is null&&inspectionBot.Position==stopped,"Inspection stop retained motion or stale view");
        inspectionBot.StartRockInspection(d,args[0],300);
        validate.Invoke(inspectionBot,new object[]{sec+1500});
        Check(!Move()&&inspectionBot.Snapshot().RockField is null,"Inspection survived its timeout");
        botType.GetProperty("Position")!.SetValue(inspectionBot,d.Center);
        sec=(double)patrolNow.GetValue(inspectionBot)!;
        var sourceGun=WeaponData.Load(args[0]).Gun(FLHash.CreateID("li_gun01_mark01"))!;
        Check(sourceGun.MuzzleVelocity==750&&Math.Abs(sourceGun.Range-600)<.01,"Stock ammunition did not resolve");
        var hull=AsteroidHull.Load(MiningDestination.Resolve(args[0],settings.CollisionPath!));
        Check(hull.Faces==22 && hull.Extent<5 &&
            float.IsFinite(hull.Intersect(new(0,0,-12),new(0,0,12))) &&
            float.IsPositiveInfinity(hull.Intersect(new(7,0,-12),new(7,0,12))) &&
            float.IsFinite(ModelRange.Intersection(new(7,0,-12),new(7,0,12),8)),
            "Original stock hull must reject the old sphere false-hit case");
        var stockRange=new ModelRange(hull,sourceGun);
        stockRange.Advance(0,[frontRock]);
        stockRange.Fire(Vector3.Zero,frontRock,0);
        Check(stockRange.Tracer is { } tracer && Math.Abs(tracer.Velocity.Length()-750)<.001 &&
            stockRange.Advance(.05,[frontRock]) is null &&
            stockRange.Advance(.10,[frontRock]) is {Id:41},
            "Stock projectile has wrong speed or impact timing");
        var expiry=new ModelRange(hull,sourceGun);
        expiry.Advance(0,[frontRock]);expiry.Fire(Vector3.Zero,frontRock,0);
        Check(expiry.Advance(.81,[]) is null&&expiry.Tracer is null&&expiry.Hits==0,"Stock tracer lifetime leaked");
        var fitted=(List<(ushort,string,GunInfo)>)botType.GetField("guns",navFlags)!.GetValue(inspectionBot)!;
        fitted.Add((34,"HpWeapon01",sourceGun));
        inspectionBot.StartRockInspection(d,args[0],300,localFire:true);
        Check((bool)begin.Invoke(inspectionBot,new object[]{sec,.1})!,"Local range did not start");
        modelField.SetValue(inspectionBot,new LocalAsteroidField(settings,72));
        for(int k=0;k<250&&(inspectionBot.Snapshot().RockField?.LocalHits??0)<1;k++)Move();
        var fireView=inspectionBot.Snapshot().RockField;
        Check(fireView is {LocalFire:true,LocalShots:>0,LocalHits:>0,Impact:not null}&&
            fireView.Rocks.All(r=>r.Id!=fireView.Impact.Value.Id)&&
            events.Any(l=>l.Contains("HIT_LOCAL"))&&events.Any(l=>l.Contains("BALLISTICS")&&l.Contains("750")),"Simulator and cockpit disagree about impact");
        inspectionBot.StopRockInspection();
        Check(inspectionBot.Snapshot().RockField is null,"Stopping local fire did not clear the frame");
        Console.WriteLine("FLPilot range: opt-in local fire hit a moving marker, removed it from both views and logged HIT_LOCAL.");
        Console.WriteLine("FLPilot visor: real client controller entered Detroit field, held 45–55m, reacquired, and stopped offline.");
    }
    using(var observer=new Bot(1,new BotOptions())){
        botType.GetProperty("State")!.SetValue(observer,BotState.InSpace);
        botType.GetProperty("ShipId")!.SetValue(observer,721u);
        botType.GetProperty("Position")!.SetValue(observer,d.Center);
        botType.GetProperty("SystemId")!.SetValue(observer,FLHash.CreateID("li01"));
        var lines=new List<string>();
        observer.Logged+=(_,_,l)=>lines.Add(l);
        observer.StartFieldComparison(d,ComparisonPhase.Background,null,null);
        var record=botType.GetMethod("CompareCargo",navFlags)!;
        var readTime=(double)patrolNow.GetValue(observer)!;
        record.Invoke(observer,new object[]{new[]{nearCargo with {Position=d.Center}},readTime});
        botType.GetMethod("TickComparison",navFlags)!.Invoke(observer,new object[]{readTime+11});
        Check(lines.Any(x=>x.Contains("CARGO_SEEN"))&&lines.Any(x=>x.Contains("рядом=1"))&&
            lines.All(x=>!x.Contains("SHOT_SENT")),"Passive comparison did not track cargo independently");
        observer.StartFieldComparison(d,ComparisonPhase.Pilot,null,null);
        Check(lines.Any(x=>x.Contains("выстрел не отправлен"))&&lines.All(x=>!x.Contains("SHOT_SENT")),
            "Failed shot was claimed as sent");
        Console.WriteLine("FLPilot comparison: passive cargo is logged without firing; unsent shot is not claimed.");
    }
    var secondPatrol=new SearchPattern(d,settings,2);
    Check(secondPatrol.Next(d.Center,d)!=patrol.Next(d.Center,d),"Pilots reused the same starting sector");
    var simGun=new GunInfo("test",1,"test",1,10,600,600);
    var gunList=new[]{((ushort)17,simGun)};
    var testField=new LocalAsteroidField(settings,13);
    var origin=new Vector3(-300,0,0);var movingRock=new LocalRock(1,new(-125,0,0),new(8,0,0));
    RockSolution? Solve(IReadOnlyList<Vector3> ships,IReadOnlyList<FlightSphere> hazards,Func<int,bool> tried) =>
        RockSearch.Select(origin,Vector3.UnitX,Vector3.Zero,800,new[]{movingRock},gunList,ships,hazards,tried);
    var solution=Solve(Array.Empty<Vector3>(),Array.Empty<FlightSphere>(),_=>false);
    Check(solution is not null&&solution.Value.Aim.X>movingRock.Position.X&&solution.Value.Eta>.29,
        "Target past hardcoded limit with valid range was not selected");
    Check(!FieldVolley.Allowed(origin,movingRock.Position,Vector3.Zero,Array.Empty<Vector3>(),out _),
        "Fixture did not expose obsolete center restriction");
    Check(Solve(new[]{new Vector3(0,0,0)},Array.Empty<FlightSphere>(),_=>false) is null,"Shot crossed another ship behind the target");
    Check(Solve(Array.Empty<Vector3>(),new[]{new FlightSphere("planet",Vector3.Zero,100)},_=>false) is null,"Shot crossed hazard");
    Check(Solve(Array.Empty<Vector3>(),Array.Empty<FlightSphere>(),id=>id==movingRock.Id) is null,"Repeated shot during target cooldown");
    var first=testField.Update(d.Center,0);
    var retained=testField.Update(d.Center,.25);
    Check(retained.Any(x=>x.Id==first[0].Id&&x.Position!=first[0].Position),"Moving target track not retained");
    Console.WriteLine($"Search: visited {visited.Count} safe patrol points, independent squad start, lead beyond old cap, obstruction and repeat-fire filters passed.");
    var field=new LocalAsteroidField(settings,42);
    var initially=field.Update(d.Center,0);
    Check(initially.Length==10&&initially.All(r=>Vector3.Distance(r.Position,d.Center)<=150&&r.Velocity.Length()<=8.01),"Invalid local spawn");
    var later=field.Update(d.Center,.5);
    Check(later.Any(r=>initially.Any(before=>before.Id==r.Id&&Vector3.Distance(before.Position,r.Position)>.2)),"Rocks did not move");
    var target=later.OrderBy(r=>Vector3.DistanceSquared(d.Center,r.Position)).First();
    Check(LocalAsteroidField.Lead(d.Center,target,600,155,out var aim,out var seconds),"No lead for visible rock");
    Check(Vector3.Distance(aim,target.Position+target.Velocity*(float)seconds)<.01&&
      Vector3.Distance(aim,d.Center+Vector3.Normalize(aim-d.Center)*(float)(600*seconds))<.02,
      "Local interception does not meet moving target");
    Check(!LocalAsteroidField.Lead(d.Center,target,0,155,out _,out _),"Invalid projectile accepted");
    Check(!LocalAsteroidField.Lead(d.Center,target,600,5,out _,out _),"Out of range shot accepted");
    Check(field.Remove(target.Id)&&field.Update(d.Center,.6).All(t=>t.Id!=target.Id),"Target did not expire after local prediction");
    var relocated=field.Update(d.Center+new Vector3(1000,0,0),2);
    Check(relocated.All(r=>Vector3.Distance(r.Position,d.Center+new Vector3(1000,0,0))<=150),"Local field did not relocate");
    var otherField=new LocalAsteroidField(settings,43);
    Check(otherField.Update(d.Center,0)[0].Position!=initially[0].Position,"Pilot model reused another client's positions");
    Console.WriteLine($"Local detector: {settings.Archetype}, {settings.Count} moving rocks, radius={settings.Radius}; lead flight {seconds:F3}s");
    var w=WeaponData.Load(args[0]);
    var basicGun=w.Gun(FLHash.CreateID("li_gun01_mark01"));
    var basicPlant=w.Power(FLHash.CreateID("ge_fighter_power01"));
    Check(w.GunCount>20&&basicGun is { Range: >160 and <2000, RefireDelay: >0 }&&basicPlant is { Capacity: >0 },"Stock gun / power plant not loaded from BINI");
    Console.WriteLine($"Stock BINI equipment: {w.GunCount} guns; test gun {basicGun!.Nickname} range {basicGun.Range:F0} m; power {basicPlant!.Capacity:F0}");

    Check(d.Center==new Vector3(-55238,0,-2532)&&d.Commodity=="commodity_scrap_metal","Wrong stock field");
    var from=new Vector3(-33267,0,-28810); // Stock Manhattan docking-ring coordinates; live origin is supplied by FLServer.
    var flown=Simulate(from,from+new Vector3(0,0,1000),d);
    Check(flown.total>34000&&flown.total<41000,"Unexpected Manhattan–Detroit distance");
    Simulate(from,from+new Vector3(0,0,-1000),d); // Rejects the departure leg that crosses the burn-zone sphere.
    Simulate(new(-33520,0,-28300),null,d);
}
Console.WriteLine("Navigation tests passed.");
Bot.RunMiningTests();
Bot.RunProfileTests();
Bot.RunMapTests();
Bot.TestLanes();
Bot.MultiTests();
