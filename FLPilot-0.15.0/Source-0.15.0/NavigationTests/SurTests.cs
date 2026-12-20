using System.Numerics;
namespace FLTestClient;
public sealed partial class Bot
{
    private static void CompoundTest(string folder){
        var cube=File.ReadAllBytes(Path.Combine(folder,"SOLAR/cube.sur"));
        var path=Path.Combine(folder,"SOLAR/testcompound.sur");
        const int group=208, start=72;
        using(var w=new BinaryWriter(File.Create(path))){
            w.Write(cube,0,start);
            for(int i=0;i<3;i++){
                w.Write((3-i)*group);w.Write(0);w.Write(i==2?5:4);w.Write(12);
                for(int t=0;t<12;t++){
                    w.Write(0);
                    for(int j=0;j<3;j++)w.Write(BitConverter.ToInt32(cube,start+20+16*t+4*j)+8*i);
                }
            }
            for(int i=0;i<3;i++)for(int j=0;j<8;j++){
                w.Write(((j&1)==0?-1.5f:1.5f)*(i==2?5:1)+(i==0?-5:i==1?5:0));
                w.Write((j&2)==0?-1.5f:1.5f);w.Write((j&4)==0?-1.5f:1.5f);w.Write(0);
            }
            int size=(int)w.BaseStream.Position-24;
            w.BaseStream.Position=20;w.Write(size);w.BaseStream.Position=56;w.Write(size);
        }
        var hull=AsteroidHull.Load(path);
        Require(hull.Parts==2&&hull.Faces==24,"solid groups");
        Require(float.IsPositiveInfinity(hull.Intersect(new(0,0,-20),new(0,0,20))),"false impact on wrapping hull");
        Require(Math.Abs(hull.Intersect(new(20,0,0),new(-20,0,0))-.3375f)<.001f,"first contact order");
        Require(float.IsFinite(hull.Intersect(new(-5,0,-10),new(-5,0,10))),"second volume");
        var bytes=File.ReadAllBytes(path);bytes[start+20]=255;File.WriteAllBytes(path,bytes);
        try{AsteroidHull.Load(path);throw new Exception("invalid vertex accepted");}catch(InvalidDataException){}
        Console.WriteLine("Compound SUR: two solid hulls, ignored wrap, gap, first contact and broken index passed.");
    }
}
