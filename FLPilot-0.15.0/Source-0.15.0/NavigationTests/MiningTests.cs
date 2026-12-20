using System.Globalization;
using System.Numerics;
using System.Text;

namespace FLTestClient;

// This partial is compiled in NavigationTests only. No DirectPlay connection or real game account.
public sealed partial class Bot
{
    private static void Require(bool ok,string name){if(!ok)throw new Exception(name);}
    private sealed class TestClock : TimeProvider
    {
        public long Ticks;
        public override long TimestampFrequency=>1000;
        public override long GetTimestamp()=>Ticks;
    }
    private static readonly Vector3 CenterNY=new(-55238,0,-2532);
    private static readonly uint NY=FLHash.CreateID("li01");
    private static readonly GunInfo FixtureGun=new("test",0xb2c02087,"test_ammo",.25,10,750,600);
    private static FieldLoot Spec(ushort low,ushort high)=>new(FLHash.CreateID("lootcrate_ast_loot_metal"),FLHash.CreateID("commodity_scrap_metal"),low,high,"1"){Name="commodity_scrap_metal"};
    private static byte[] Reply(uint id,ushort units,Vector3 pos,ushort second=0x319)=>
        new PacketWriter(Ch.Server,ServerOp.CreateLoot).U32(0).U8(5).U8(1)
            .U32(id).U16(0x38b).F32(250).U16(units).U16(second).F32(250).F32(0).Vec(pos).U16(0).ToArray();

    private static void Replay()
    {
        var fixture=File.ReadAllLines(Path.Combine(AppContext.BaseDirectory,"capture.tsv")).Select(l=>l.Split('\t')).ToArray();
        Require(fixture.Length==92,"missing capture rows");
        int compressed=0;
        foreach(int group in new[]{0,1}){
            int shots=0,mined=0,hits=0,objects=0;
            var peers=new Dictionary<uint,HashSet<string>>();
            var drops=new Dictionary<uint,SeenLoot>();
            var accepted=new List<byte[]>();
            double lastShot=-10,latest=-10;
            int round=0;
            Vector3 center=default;
            MiningRun? run=null;
            var clock=new TestClock();
            using var shooter=new Bot(1,new BotOptions(),clock){State=BotState.InSpace,ShipId=8,SystemId=NY};
            using var a=new Bot(2,new BotOptions(),clock){State=BotState.InSpace,ShipId=165,SystemId=NY,Position=CenterNY};
            using var b=new Bot(3,new BotOptions(),clock){State=BotState.InSpace,ShipId=169,SystemId=NY,Position=CenterNY};
            shooter.Position=CenterNY;
            var log=new List<string>();
            shooter.Logged+=(_,_,s)=>log.Add(s);
            foreach(var row in fixture.Where(f=>f[0]==group.ToString())){
                string at=$"file {group} frame {row[1]}";
                double now=double.Parse(row[2],CultureInfo.InvariantCulture);
                clock.Ticks=(long)Math.Round(now*1000);
                var raw=Convert.FromHexString(row[4]);
                byte[] bytes=Codec.MaybeInflate(raw);
                var r=new PacketReader(bytes,2);
                switch(BitConverter.ToUInt16(bytes,0)){
                case 0x102:
                    var fire=IncomingFire.Read(r);
                    Require(fire?.Shooter==8&&r.Remaining==0&&bytes.AsSpan()[^7..].SequenceEqual(Convert.FromHexString("03470048004900")),at+" volley");
                    shots++;lastShot=now;break;
                case 0x320:
                    Require(now>lastShot&&now-lastShot<.5&&lastShot>latest&&(run==null||run.Done&&round==3),at+" order");
                    latest=now;round=0;mined++;
                    Require(r.U32()==NY,at+" system");center=r.Vec();
                    Require(r.U32()==Spec(1,1).Container&&r.U32()==Spec(1,1).Commodity,at+" DATA hashes");
                    ushort units=checked((ushort)r.U32());
                    Require(r.Remaining==0&&MiningWire.Mined(NY,center,Spec(units,units),units).SequenceEqual(bytes),at+" mine bytes");
                    accepted.Clear();
                    shooter.miningRun=run=new MiningRun(8,NY,Spec(units,units),FixtureGun,1,
                        packet=>{accepted.Add(packet);return true;},shooter.MinerNote);
                    Require(run.Launch(center,[71,72,73]),at+" test launch");
                    break;
                case 0x303:
                    Require(run!=null&&now-latest<.05&&now>=latest,at+" orphan collision");
                    hits++;round++;
                    Require(r.U32()==FixtureGun.MunitionId&&r.U32()==8&&r.U32()==0&&r.U16()==1,at+" collision fields");
                    var hit=r.Vec();
                    Require(Vector3.Distance(hit,center) is >0 and <4&&r.Remaining==0&&
                        MiningWire.Collision(FixtureGun.MunitionId,8,hit).SequenceEqual(bytes),at+" collision bytes");
                    if(round==1){
                        run!.Resolve(new ModelImpact(mined,hit){Center=center},latest,new Random(1));
                        Require(accepted.Count==5&&accepted[2].SequenceEqual(bytes),at+" production collision");
                    }
                    break;
                case 0x228:
                    if(raw[0]==0x78)compressed++;
                    var item=ObservationWire.Loot(r)!.Single();
                    Require(r.Remaining==0&&round==3&&now-latest is >=0 and <.25&&Vector3.Distance(item.Position,center)<1,at+" loot position/time");
                    if(!peers.TryGetValue(item.Id,out var set)){peers[item.Id]=set=[];drops.Add(item.Id,item);}
                    Require(set.Add(row[3])&&drops[item.Id]==item,at+" mismatched peers");
                    if(row[3]=="P"){
                        shooter.HandleNetEvent(new NetEvent(NetEventKind.Data,raw));
                        shooter.HandleNetEvent(new NetEvent(NetEventKind.Data,raw));
                        Require(run!.Progress is {Matched:1,Waiting:false}&&run.Progress.LastObject==item.Id&&
                            run.Progress.Units==item.Units,at+" server match");
                        objects++;
                    }else (row[3]=="A"?a:b).HandleNetEvent(new NetEvent(NetEventKind.Data,raw));
                    break;
                default:throw new Exception(at+" unexpected data");
                }
            }
            Require(mined==(group==0?6:4)&&shots==(group==0?14:20)&&hits==3*mined&&objects==mined&&
                peers.Count==mined&&peers.Values.All(p=>p.Count==(group==0?1:3))&&
                log.Count(x=>x.Contains("LOOT_MATCH"))==mined,"end counts");
            foreach(var client in group==0?new[]{shooter}:new[]{shooter,a,b}){
                var cargo=client.Snapshot().Cargo;
                Require(cargo.Count==mined&&cargo.All(q=>drops[q.Id].Position==q.Position&&drops[q.Id].Units==q.Units),"peer cargo mismatch");
                client.Dispatch(new PacketWriter(Ch.Server,ServerOp.DestroyObject).U32(cargo[0].Id).U8(0).ToArray());
                Require(client.Snapshot().Cargo.Count==mined-1,"destroyed cargo still shown");
            }
            clock.Ticks+=60000;
            Require(shooter.Snapshot().Cargo.Count==0,"stale cargo");
            Console.WriteLine($"Capture {group+1}: {shots} volleys, {mined} mining reports, {hits} collisions, {objects} server objects, {peers.Sum(x=>x.Value.Count)} deliveries. Unique matches and byte checks passed.");
        }
        Require(compressed is >0 and <18,"compressed and raw coverage");
        Console.WriteLine($"CREATELOOT: {compressed} compressed and {18-compressed} raw messages passed.");
    }

    private static void NegativeCases()
    {
        var packets=new List<byte[]>();
        var run=new MiningRun(8,NY,Spec(1,1),FixtureGun,4,p=>{packets.Add(p);return true;},(_,_)=>{});
        var hit=new ModelImpact(1,CenterNY+Vector3.UnitX){Center=CenterNY};
        var good=new SeenLoot(234,0x38b,1,CenterNY,0x319);
        var rng=new Random(15);
        run.Resolve(hit,0,rng);
        Require(!run.Launch(CenterNY,[0])&&!run.Launch(CenterNY,[2,2])&&packets.Count==0,"phantom hit or invalid gun");
        run.Launch(CenterNY,[2]);run.Resolve(null,.1,rng);
        Require(packets.Count==1&&run.Ready,"miss caused a message");
        run.Receive(good,1);
        run.Launch(CenterNY,[2]);run.Resolve(hit,2,rng);run.Resolve(hit,2.1,rng);
        run.Receive(good,2.1);
        run.Receive(good with {Id=5,Units=2},2.2);
        run.Receive(good with {Id=6,SecondIndex=3},2.2);
        run.Receive(good with {Id=7,Position=CenterNY+5*Vector3.UnitY},2.2);
        Require(run.Progress is {Matched:0,Waiting:true}&&packets.Count==4&&!run.Launch(CenterNY,[2]),"false match or double send");
        run.Receive(good with {Id=8},5);run.Expire(5);
        Require(run.Ready&&packets.Count==4&&run.Progress.Matched==0,"late delivery or retry");
        var refused=new MiningRun(8,NY,Spec(1,1),FixtureGun,1,_=>false,(_,_)=>{});
        Require(!refused.Launch(CenterNY,[2]),"failed fire accepted");
        refused.Resolve(hit,3,rng);
        Require(refused.Done&&refused.Progress.Reports==0,"rejected fire caused mining");
        var longRun=new MiningRun(8,NY,Spec(1,1),FixtureGun,null,_=>true,(_,_)=>{});
        for(uint n=1;n<=5000;n++){
            Require(longRun.Launch(CenterNY,[2]),"continuous launch");
            longRun.Resolve(hit,n,rng);
            longRun.Receive(good with {Id=n},n+.1);
            longRun.Receive(good with {Id=n},n+.2);
        }
        Require(longRun.Progress.Matched==5000&&longRun.Ready,"continuous receipt after cache turnover");
        Console.WriteLine("5000 cargo matches, duplicate filtering and rolling window passed.");
        int calls=0;
        var partialSend=new MiningRun(8,NY,Spec(1,1),FixtureGun,4,_=>++calls<3,(_,_)=>{});
        partialSend.Launch(CenterNY,[2,3]);partialSend.Resolve(hit,1,rng);
        partialSend.Resolve(hit,2,rng);partialSend.Expire(5);
        Require(calls==3&&partialSend.Done&&!partialSend.Ready,"partial send was repeated");
        Console.WriteLine("Failed send, miss, unarmed hit, wrong location, quantity, indices, duplicate, expired response and no retries passed.");
    }

    internal static void RunMiningTests()
    {
        Replay();NegativeCases();
        string folder=Directory.CreateTempSubdirectory("flpilot-tests-").FullName;
        try{CreateField(folder);ControlTest(folder);CheckBinaryField(folder);}
        finally{Directory.Delete(folder,true);}
    }
    private static void CheckBinaryField(string root)
    {
        // Build binary data independently so a text-only loot parser cannot silently pass.
        var path=Path.Combine(root,"SOLAR/test.ini");
        var secs=MiningDestination.ReadIni(path);
        using var strings=new MemoryStream();
        using var body=new MemoryStream();
        using var w=new BinaryWriter(body,Encoding.UTF8,true);
        int Save(string text){
            int offset=(int)strings.Position;
            strings.Write(Encoding.ASCII.GetBytes(text));strings.WriteByte(0);return offset;
        }
        w.Write("BINI"u8);w.Write(1);w.Write(0);
        foreach(var sec in secs){
            w.Write(checked((ushort)Save(sec.Name)));w.Write((ushort)sec.Entries.Count);
            foreach(var (key,value) in sec.Entries){
                w.Write(checked((ushort)Save(key)));
                var parts=value.Split(',',StringSplitOptions.TrimEntries);w.Write((byte)parts.Length);
                foreach(var part in parts){
                    if(int.TryParse(part,out int number)){w.Write((byte)1);w.Write(number);}
                    else{w.Write((byte)3);w.Write(Save(part));}
                }
            }
        }
        int table=(int)body.Length;body.Position=8;w.Write(table);
        body.Position=table;w.Write(strings.ToArray());File.WriteAllBytes(path,body.ToArray());
        var settings=LocalAsteroidSettings.ReadDetroit(root);
        var spec=FieldLoot.Read(settings.FieldData);
        Require(spec==Spec(3,8)&&settings.Count==10&&settings.Radius==150,"binary field differs");
        var d=MiningDestination.ReadNewYork(root);
        Require(d.Center==CenterNY,"wrong field center");
        var bad=MiningDestination.ReadIni(path);
        var entries=bad.Single(s=>s.Name=="lootablezone").Entries;
        entries.RemoveAll(e=>e.Key=="dynamic_loot_count");entries.Add(new("dynamic_loot_count","9, 3"));
        try{FieldLoot.Read(bad);throw new Exception("reversed loot bounds accepted");}catch(InvalidDataException){}
        Console.WriteLine("BINI dynamic asteroid, crate, commodity, count range and invalid loot bounds passed.");
    }

    private static void CreateField(string root)
    {
        void Write(string path,string text){
            path=Path.Combine(root,path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path,text);
        }
        Write("UNIVERSE/universe.ini","[System]\nnickname = li01\nfile = test.ini");
        Write("UNIVERSE/test.ini",$"""
            [Object]
            nickname = Li01_01
            pos = 0,0,0
            atmosphere_range = 3000
            [Zone]
            nickname = {MiningDestination.Detroit}
            shape = ELLIPSOID
            size = 9000, 3000, 6000
            pos = -55238,0,-2532
            [Asteroids]
            zone = {MiningDestination.Detroit}
            file = SOLAR/test.ini
            """);
        Write("SOLAR/test.ini","""
            [DynamicAsteroids]
            asteroid = unit_test
            count = 10
            placement_radius = 150
            placement_offset = 50
            max_velocity = 8
            [LootableZone]
            dynamic_loot_count = 3, 8
            dynamic_loot_container = lootcrate_ast_loot_metal
            dynamic_loot_commodity = commodity_scrap_metal
            dynamic_loot_difficulty = 1
            """);
        Write("SOLAR/asteroidarch.ini","[DynamicAsteroid]\nnickname = unit_test\nda_archetype = SOLAR/cube.3db");
        Write("EQUIPMENT/test.ini","""
            [Power]
            nickname = generator
            capacity = 1000
            charge_rate = 200
            [Munition]
            nickname = shell
            lifetime = 0.8
            requires_ammo = false
            [Gun]
            nickname = test
            projectile_archetype = shell
            refire_delay = 0.25
            power_usage = 10
            muzzle_velocity = 750
            """);
        // An original synthetic SUR cube. Its size is deliberately smaller than the old diagnostic sphere.
        using var w=new BinaryWriter(File.Create(Path.Combine(root,"SOLAR/cube.sur")));
        const int pointOffset=16+16*12, treeOffset=48+pointOffset+8*16;
        w.Write("vers"u8);w.Write(2f);w.Write(0);w.Write(1);w.Write("surf"u8);w.Write(treeOffset);
        w.Write(new byte[32]);w.Write(treeOffset);w.Write(new byte[12]);
        w.Write(pointOffset);w.Write(0);w.Write(4);w.Write(12);
        foreach(var (a,b,c,d) in new[]{(0,1,3,2),(4,5,7,6),(0,4,6,2),(1,5,7,3),(0,1,5,4),(2,3,7,6)}){
            w.Write(0);w.Write(a);w.Write(b);w.Write(c);
            w.Write(0);w.Write(a);w.Write(c);w.Write(d);
        }
        for(int i=0;i<8;i++){
            foreach(var axis in new[]{1,2,4})w.Write((i&axis)==0?-1.5f:1.5f);
            w.Write(0);
        }
    }

    private static void ControlTest(string folder)
    {
        var clock=new TestClock();
        using var pilot=new Bot(1,new BotOptions(),clock){State=BotState.InSpace,ShipId=332,SystemId=NY,Position=CenterNY};
        var weapons=WeaponData.Load(folder);
        var entries=new EquipmentEntry[]{
            new(1,FLHash.CreateID("generator"),"",true),
            new(41,FLHash.CreateID("test"),"HpWeapon01",true),
            new(42,FLHash.CreateID("test"),"HpWeapon02",true),
            new(44,FLHash.CreateID("test"),"HpWeapon03",true),
            new(45,FLHash.CreateID("test"),"",false)
        };
        pilot.selected=new CharacterEntry("test","test",0,0,NY,0,0,1,entries);
        var sent=new List<byte[]>();
        var logs=new List<string>();
        pilot.Logged+=(_,_,s)=>logs.Add(s);
        void TickTest(){
            clock.Ticks+=100;
            pilot.CheckMiningState(pilot.Now);pilot.Move(pilot.Now);pilot.TickFiring(pilot.Now);
        }
        void StartTest(bool single=true,int reject=-1){
            logs.Clear();sent.Clear();pilot.Position=CenterNY;
            pilot.BeginNetworkMining(folder,weapons,300,single,p=>{sent.Add(p);return sent.Count!=reject;});
            TickTest();
            Require(pilot.inspectionSettings!=null&&pilot.miningRun!=null,"mining setup: "+string.Join(" ",logs));
            pilot.inspectionField=new LocalAsteroidField(pilot.inspectionSettings!,72);
        }
        void AdvanceUntil(Func<bool> condition){
            for(int k=0;k<350&&!condition();k++)TickTest();
            Require(condition(),"controller timeout: "+string.Join(" ",logs.TakeLast(8)));
        }
        void Answer(uint id){
            byte[] report=sent.Last(p=>p[0]==ClientOp.MineAsteroid);
            var reader=new PacketReader(report,2);
            Require(reader.U32()==NY,"wrong star system");
            var location=reader.Vec();
            Require(reader.U32()==Spec(1,1).Container&&reader.U32()==Spec(1,1).Commodity,"wrong cargo identifiers");
            var units=checked((ushort)reader.U32());
            Require(units is >=3 and <=8&&Vector3.Distance(location,pilot.Position)<151,"outside test field/count");
            foreach(var frame in sent.TakeLast(3)){
                var r=new PacketReader(frame,2);
                Require(r.U32()==FLHash.CreateID("shell")&&r.U32()==332&&r.U32()==0&&r.U16()==1,"wrong munition/target");
                Require(Vector3.Distance(r.Vec(),location) is >1.48f and <2.65f,"shell contact vs center");
            }
            var bytes=Reply(id,units,location+new Vector3(.2f,0,.1f));
            pilot.HandleNetEvent(new(NetEventKind.Data,bytes));
            pilot.HandleNetEvent(new(NetEventKind.Data,bytes));
        }
        StartTest(false);
        var initial=pilot.inspectionField!.Update(pilot.Position,pilot.Now).Select(r=>r.Id).ToArray();
        // A surrounding cluster blocks every shot, but not movement. Follow it with the ship.
        for(int i=0;i<900;i++){
            var before=pilot.Position;
            pilot.knownObjects[101]=before+Vector3.UnitX*30;
            pilot.knownObjects[102]=before-Vector3.UnitX*30;
            TickTest();
            Require(Vector3.Distance(before,pilot.Position)<1.82f&&Vector3.Distance(pilot.Position,CenterNY)<=500,"sweep bounds");
        }
        Require(sent.Count==0&&logs.Any(l=>l.Contains("FLMINE SEARCH"))&&Vector3.Distance(pilot.Position,CenterNY)>300,"blocked search stationary or fired");
        Require(pilot.Snapshot().RockField!.Rocks.All(r=>!initial.Contains(r.Id)),"rock set did not refresh");
        pilot.knownObjects.Clear();
        AdvanceUntil(()=>sent.Count>=3);
        Require(logs.Any(l=>l.Contains("REACQUIRE")),"no reacquisition");
        Answer(801);pilot.StopRockInspection();var stopped=pilot.Position;TickTest();
        Require(pilot.Position==stopped,"patrol survived stop");
        Console.WriteLine("Sweep: 90s blocked, 500m bound, moving view, target reacquired, shot, cargo match and stop passed.");
        StartTest();
        AdvanceUntil(()=>sent.Count>=2);
        Require(sent.Count==2&&pilot.modelRange!.Tracer.HasValue,"fire must precede collision");
        Require(sent[1].SequenceEqual(FieldVolley.Encode(332,new PacketReader(sent[1],7).Vec(),[41,42,44])),"mounted weapons");
        var dir=Vector3.Normalize(new PacketReader(sent[1],7).Vec()-pilot.Position);
        Require(Vector3.Dot(Vector3.Transform(-Vector3.UnitZ,pilot.orientation),dir)>.9999f,"ship pitch/yaw");
        AdvanceUntil(()=>sent.Count>=3);
        Require(sent.Select(p=>BitConverter.ToUInt16(p)).SequenceEqual(new ushort[]{0x101,0x102,0x320,0x303,0x303,0x303}),"RPC ordering");
        Require(pilot.Snapshot().RockField?.Mining is {Reports:1,Matched:0,Waiting:true},"premature match");
        Answer(923);
        TickTest();
        Require(pilot.miningRun==null&&logs.Count(l=>l.StartsWith("FLMINE LOOT_MATCH"))==1&&sent.Count==6,"single run never ended");
        StartTest(false);
        double seriesStart=pilot.Now;
        for(uint i=1;i<=150;i++){
            AdvanceUntil(()=>pilot.miningRun?.Progress.Waiting==true);Answer(1000+i);TickTest();
            Require(pilot.miningRun?.Progress.Matched==i,"series counter");
        }
        Require(sent.Count==900&&pilot.Now-seriesStart>120&&pilot.miningRun!.Ready,"series packet count or time");
        Console.WriteLine($"Continuous mining: 150 matched volleys in {pilot.Now-seriesStart:F1}s. Still active.");
        pilot.StopRockInspection();TickTest();
        Require(pilot.miningRun==null&&sent.Count==900,"series did not stop");
        StartTest(false);
        AdvanceUntil(()=>sent.Count>=2);
        pilot.SetDefensiveFire(false);pilot.StopLocalRockSearch();pilot.CancelMiningFlight();
        TickTest();Require(pilot.miningRun==null&&sent.Count==2,"global stop did not cancel pending shot");
        StartTest();AdvanceUntil(()=>sent.Count==2);pilot.StopRockInspection();TickTest();
        Require(sent.Count==2&&pilot.Snapshot().RockField==null,"pending shot survived stop");
        StartTest();AdvanceUntil(()=>sent.Count==2);pilot.ShipId++;TickTest();pilot.ShipId--;
        Require(sent.Count==2&&pilot.miningRun is null,"shot survived ship change");
        StartTest();AdvanceUntil(()=>sent.Count==2);pilot.HandleNetEvent(new(NetEventKind.Disconnected));TickTest();
        Require(sent.Count==2&&pilot.miningRun is null,"shot survived disconnect");pilot.State=BotState.InSpace;
        StartTest(true,2);AdvanceUntil(()=>pilot.miningRun==null);
        Require(sent.Count==2&&logs.Any(l=>l.Contains("FIRE_FAILED")),"rejected volley triggered a report");
        StartTest();AdvanceUntil(()=>pilot.miningRun==null);
        Require(sent.Count==6&&logs.Any(l=>l.Contains("TIMEOUT"))&&!logs.Any(l=>l.Contains("LOOT_MATCH")),"missing response");
        StartTest();pilot.power=new PowerInfo(1000,0);pilot.energy=0;
        for(int i=0;i<80;i++)TickTest();
        Require(sent.Count==0,"no energy");pilot.StopRockInspection();pilot.PrepareGuns();
        pilot.StartRockInspection(MiningDestination.ReadNewYork(folder),folder,300,true);AdvanceUntil(()=>pilot.inspectionField!=null);
        pilot.inspectionField=new LocalAsteroidField(pilot.inspectionSettings!,72);
        AdvanceUntil(()=>pilot.Snapshot().RockField?.LocalHits>0);
        Require(pilot.miningRun==null&&sent.Count==0&&logs.Any(l=>l.Contains("HIT_LOCAL")),"dry run sent data");
        pilot.StopRockInspection();
        sent.Clear();logs.Clear();pilot.State=BotState.InBase;pilot.ShipId=0;pilot.BaseId=77;
        pilot.BeginNetworkMining(folder,weapons,300,true,p=>{sent.Add(p);return true;});
        Require(pilot.State==BotState.Launching&&pilot.minerLaunchPending&&sent.Count==0,"base launch");
        pilot.Dispatch(new PacketWriter(Ch.Server,ServerOp.Launch).U32(332).U32(77).U32(0)
            .Vec(CenterNY+Vector3.UnitZ*1300).F32(1).F32(0).F32(0).F32(0).ToArray());
        AdvanceUntil(()=>pilot.inspectionField!=null);
        Require(pilot.Position==CenterNY&&sent.Count==0&&pilot.miningRun!=null,"shot outside field or missing launch");
        pilot.inspectionField=new LocalAsteroidField(pilot.inspectionSettings!,72);
        AdvanceUntil(()=>sent.Count>=3);
        Answer(3245);TickTest();
        Require(sent.Count==6&&pilot.miningRun is null&&logs.Any(s=>s.Contains("LOOT_MATCH")),"base-to-field delivery");
        Console.WriteLine("Base launch, ship response, approach and one confirmed cargo match via simulated network passed.");
        Console.WriteLine("Bot: synthetic DATA, SUR cube, mounted guns, aim, fire, first contact, loot dispatch, series, stop, ship change, disconnect, rejected shot, timeout, empty power and dry run passed.");
    }
}
