using System.Numerics;
namespace FLTestClient;
public sealed partial class FlightCatalog
{
    private readonly Dictionary<(uint,string),Volume> volumes=new();
    internal sealed record Volume(string Kind,Vector3 Center,Vector3 Size,Quaternion Rotation)
    {
        internal readonly List<Volume> Holes=new();
        internal static Volume? Read(MiningDestination.Section zone){
            if(!Point(zone.Get("pos"),out var center))return null;
            var s=(zone.Get("size")??"").Split(',').Select(Parse).ToArray();
            if(s.Any(x=>!float.IsFinite(x)||x<=0))return null;
            var kind=zone.Get("shape")?.ToLowerInvariant();
            Vector3 size=kind switch{
                "sphere" when s.Length==1=>new(s[0]),
                "ellipsoid" when s.Length==3=>new(s[0],s[1],s[2]),
                "box" when s.Length==3=>new Vector3(s[0],s[1],s[2])/2,
                "cylinder" when s.Length==2=>new(s[0],s[1]/2,s[0]),
                "ring" when s.Length==3&&s[0]>s[1]=>new(s[0],s[2]/2,s[1]),
                _=>default
            };
            if(size==default)return null;
            if(!Point(zone.Get("rotate"),out var angles))angles=default;
            angles*=MathF.PI/180;
            var rot=Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateRotationX(angles.X)*Matrix4x4.CreateRotationY(angles.Y)*Matrix4x4.CreateRotationZ(angles.Z));
            return new(kind!,center,size,rot);
        }
        private float Edge(Vector3 pos){
            var p=Vector3.Abs(Vector3.Transform(pos-Center,Quaternion.Conjugate(Rotation)));
            float radial=MathF.Sqrt(p.X*p.X+p.Z*p.Z);
            return Kind switch{
                "box"=>Math.Min(Size.X-p.X,Math.Min(Size.Y-p.Y,Size.Z-p.Z)),
                "ring"=>Math.Min(Size.Y-p.Y,Math.Min(Size.X-radial,radial-Size.Z)),
                "cylinder"=>Math.Min(Size.Y-p.Y,Size.X-radial),
                _=>(1-(p/Size).Length())*Math.Min(Size.X,Math.Min(Size.Y,Size.Z))
            };
        }
        internal float Margin(Vector3 pos){
            float m=Edge(pos);
            foreach(var hole in Holes)m=Math.Min(m,-hole.Edge(pos));
            return m;
        }
        internal Vector3? Anchor(IReadOnlyList<FlightSphere> hazards){
            bool Good(Vector3 p)=>Margin(p)>=150&&hazards.All(h=>Vector3.Distance(h.Center,p)>h.Radius+150);
            if(Good(Center))return Center;
            for(int i=0;i<16;i++){
                float a=i*MathF.PI/8;
                foreach(float scale in new[]{.5f,.75f,.25f,.9f}){
                    var d=Kind=="ring"?new Vector3((Size.X+Size.Z)*.5f):Size*scale;
                    var p=Center+Vector3.Transform(new Vector3(MathF.Cos(a)*d.X,0,MathF.Sin(a)*d.Z),Rotation);
                    if(Good(p))return p;
                }
            }
            return null;
        }
    }
}
