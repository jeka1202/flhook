using System.Numerics;
namespace FLTestClient;
public sealed partial class Bot
{
    internal static void MultiTests(){
        var dir=Directory.CreateTempSubdirectory();
        try{
            string folder=dir.FullName;
            CreateField(folder);CompoundTest(folder);
            void Save(string path,string value)=>File.WriteAllText(Path.Combine(folder,path),value);
            Save("constants.ini","[EngineEquipConsts]\ncruising_speed=300");
            Save("UNIVERSE/universe.ini","[system]\nnickname=LI09\nfile=LI09.ini");
            const string zone="Zone_LI09_wilkesbarreasteroidfield_01";
            Save("UNIVERSE/LI09.ini",$"""
                [Zone]
                nickname={zone}
                shape=ELLIPSOID
                rotate=0,30,0
                pos=12195,0,-94866
                size=8500,2000,6500
                [Asteroids]
                zone={zone}
                file=SOLAR/ore.ini
                [Zone]
                nickname=Stone
                shape=sphere
                pos=30000,0,0
                size=4500
                [Asteroids]
                zone=Stone
                file=SOLAR/static.ini
                [Zone]
                nickname=Belt
                shape=ring
                pos=60000,0,0
                size=5000,2000,1500
                [Asteroids]
                zone=Belt
                file=SOLAR/ore.ini
                """);
            Save("SOLAR/ore.ini",File.ReadAllText(Path.Combine(folder,"SOLAR/test.ini")).Replace("commodity_scrap_metal","ore_09").Replace("lootcrate_ast_loot_metal","box09"));
            Save("SOLAR/static.ini","[Field]\ncube_size=160\n[Cube]\nasteroid=stone,0.4,0,0,0,0,0");
            uint id=FLHash.CreateID("LI09");
            var chart=FlightCatalog.Load(folder);
            Require(chart.MiningField(id,new(60000,0,0),null)==null,"ring void");
            Require(chart.MiningField(id,new(63400,0,0),null)?.Zone=="Belt","ring band");
            Require(chart.MiningField(id,new(16195,0,-94866),null)?.Zone==zone,"inside far from center");
            var weapons=WeaponData.Load(folder);
            foreach(int index in new[]{1,2,3,4,5}){
                var clock=new TestClock();
                var start=index is 3 or 5?new Vector3(30000,0,0):new Vector3(index==1?12270:12120,0,-94866);
                var field=chart.MiningField(id,start,null)!;
                Require(field.Center==start,"anchor");
                if(index==4)Save("SOLAR/ore.ini",File.ReadAllText(Path.Combine(folder,"SOLAR/ore.ini")).Split("[LootableZone]")[0]);
                if(index==5){
                    File.AppendAllText(Path.Combine(folder,"SOLAR/asteroidarch.ini"),"\n[Asteroid]\nnickname=stone\nda_archetype=SOLAR/cube.3db");
                    File.AppendAllText(Path.Combine(folder,"UNIVERSE/LI09.ini"),"\n[Zone]\nnickname=pocket\nshape=sphere\nsize=500\npos=30000,0,0");
                    Save("SOLAR/static.ini","""
                        [Field]
                        cube_size=160
                        [Cube]
                        asteroid=stone,0.4,0,0,90,0,40
                        [LootableZone]
                        dynamic_loot_container=other_box
                        dynamic_loot_commodity=other_ore
                        dynamic_loot_count=10,11
                        [LootableZone]
                        zone=pocket
                        asteroid_loot_container=crate_fixed
                        asteroid_loot_commodity=ore_fixed
                        asteroid_loot_count=2,2
                        """);
                    var settings=LocalAsteroidSettings.ReadField(folder,"LI09","Stone");
                    Require(settings.Ores!.At(start,true).Name=="ore_fixed"&&settings.Ores.At(start+Vector3.UnitX*600,true).Max==0,"pocket boundary");
                    Require(settings.Ores.At(start+Vector3.UnitX*600,false).Name=="other_ore","separate loot");
                }
                using var p=new Bot(index,new BotOptions(),clock){State=BotState.InSpace,ShipId=(uint)(2483-index),SystemId=id,Position=start};
                p.selected=new CharacterEntry("t","t",0,0,id,0,0,1,new EquipmentEntry[]{new(1,FLHash.CreateID("generator"),"",true),new(41,FLHash.CreateID("test"),"HpWeapon01",true)});
                var sent=new List<byte[]>();var logs=new List<string>();
                p.Logged+=(_,_,line)=>logs.Add(line);
                p.BeginNetworkMining(folder,weapons,300,true,b=>{sent.Add(b);return true;},field);
                for(int j=0;j<550&&p.inspectionSettings!=null;j++){
                    clock.Ticks+=100;p.CheckMiningState(p.Now);p.Move(p.Now);p.TickFiring(p.Now);
                    if(j==0&&p.inspectionSettings!=null)p.inspectionField=new LocalAsteroidField(p.inspectionSettings,72);
                }
                Require(sent.Count>=2&&p.miningRun==null,"shot "+index+" "+string.Join(" ",logs.TakeLast(5)));
                var reports=sent.Where(b=>b[0]==ClientOp.MineAsteroid).ToArray();
                if(index==5){
                    var check=new PacketReader(reports.Single(),2);Require(check.U32()==id,"static system");check.Vec();
                    Require(check.U32()==FLHash.CreateID("crate_fixed")&&check.U32()==FLHash.CreateID("ore_fixed")&&check.U32()==2,"static loot");
                    Console.WriteLine("Static rotated SUR with separate dynamic loot and restricted static ore pocket passed.");
                    continue;
                }
                if(index>=3){Require(reports.Length==0&&sent.Count==(index==3?2:3),"no ore");continue;}
                var r=new PacketReader(reports.Single(),2);
                Require(r.U32()==id&&Vector3.Distance(r.Vec(),start)<700&&r.U32()==FLHash.CreateID("box09")&&r.U32()==FLHash.CreateID("ore_09"),"mod IDs");
            }
            File.AppendAllText(Path.Combine(folder,"SOLAR/static.ini"),"\n[DynamicAsteroids]\nasteroid=unit_test\ncount=6\nplacement_radius=200\nplacement_offset=50\nmax_velocity=8");
            var mixed=LocalAsteroidSettings.ReadField(folder,"LI09","Stone");
            var model=new LocalAsteroidField(mixed,42);
            var first=model.Update(new Vector3(30000,0,0),0);
            Require(first.Count(r=>r.Fixed==null)==6&&first.Any(r=>r.Fixed?.Hull.Approximate==false),"mixed field population");
            var fixedBody=first.First(r=>r.Fixed!=null);
            var second=model.Update(new Vector3(30000,0,0),.25);
            Require(second.Single(r=>r.Id==fixedBody.Id).Position==fixedBody.Position,"fixed position changed");
            Require(second.First(r=>r.Fixed==null).Position!=first.First(r=>r.Fixed==null).Position,"moving rock stuck");
            Console.WriteLine("Mixed field passed: static and dynamic rocks coexist, fixed position stable.");
            Console.WriteLine("LI09 synthetic DATA without LI01: two logged positions, rotated field, ring, mod ore, static aim-only, dynamic without ore passed.");
        }finally{dir.Delete(true);}
    }
}
