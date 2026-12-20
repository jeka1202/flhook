using System.Numerics;

namespace FLTestClient;

// Compound shapes keep each convex part separate. Wraps and hardpoints are not solid.
internal sealed class AsteroidHull
{
    private readonly (Vector3 Normal,float Offset)[] planes;
    internal float Extent {get;}
    private AsteroidHull[]? parts;
    internal int Faces => parts?.Sum(p=>p.Faces)??planes.Length;
    internal int Parts => parts?.Length??1;
    internal Vector3 AimPoint {get;private init;}
    internal bool Approximate {get;private init;}
    private AsteroidHull((Vector3,float)[] planes,float extent) {this.planes=planes;Extent=extent;}
    // Used only to aim the visual simulation. No impact or loot report may be sent.
    internal static AsteroidHull AimMarker()=>new AsteroidHull(
        new[]{Vector3.UnitX,Vector3.UnitY,Vector3.UnitZ,-Vector3.UnitX,-Vector3.UnitY,-Vector3.UnitZ}.Select(n=>(n,4f)).ToArray(),7){Approximate=true};
    internal static AsteroidHull Load(string file)
    {
        using var r=new BinaryReader(File.OpenRead(file));
        var s=r.BaseStream;
        static uint Tag(string x)=>(uint)(x[0]|x[1]<<8|x[2]<<16|x[3]<<24);
        InvalidDataException Bad()=>new("Некорректный или неподдерживаемый SUR: "+Path.GetFileName(file));
        if(s.Length>16_777_216||r.ReadUInt32()!=Tag("vers")||r.ReadSingle()!=2)throw Bad();
        var models=new List<AsteroidHull>();
        int blocks=0;
        while(s.Position<s.Length){
            if(++blocks>256)throw Bad();
            uint part=r.ReadUInt32(),count=r.ReadUInt32();
            if(count is <1 or >64)throw Bad();
            var hardpoints=new HashSet<uint>();
            var meshes=new List<(uint Id,AsteroidHull Hull)>();
            for(int i=0;i<count;i++){
                uint tag=r.ReadUInt32();
                if(tag==Tag("exts")){s.Position+=24;continue;}
                if(tag==Tag("!fxd"))continue;
                if(tag==Tag("hpid")){
                    uint n=r.ReadUInt32();if(n>4096)throw Bad();
                    for(int j=0;j<n;j++)hardpoints.Add(r.ReadUInt32());
                    continue;
                }
                if(tag!=Tag("surf"))throw Bad();
                uint bytes=r.ReadUInt32();
                long start=s.Position,end=start+bytes;
                if(bytes<64||end>s.Length)throw Bad();
                s.Position=start+32;
                long tree=start+r.ReadUInt32();
                s.Position=start+48;
                long points=s.Position+r.ReadUInt32();
                if(points<start+64||tree>end||tree<=points||(tree-points)%16!=0||(tree-points)/16>65536)throw Bad();
                s.Position=points;
                var vertices=new Vector3[(tree-points)/16];
                for(int j=0;j<vertices.Length;j++){
                    var point=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    r.ReadUInt32();
                    if(!LocalAsteroidField.Finite(point)||point.LengthSquared()>100_000_000)throw Bad();
                    vertices[j]=point;
                }
                s.Position=start+48;
                int groups=0;
                while(s.Position<points){
                    if(++groups>512||s.Position+16>points)throw Bad();
                    long basePoint=s.Position+r.ReadUInt32();
                    uint id=r.ReadUInt32(),type=r.ReadUInt32()&255;
                    int triangles=r.ReadUInt16();r.ReadUInt16();
                    if(type is not (4 or 5)||triangles<4||triangles>8192||s.Position+16L*triangles>points||
                        basePoint<points||basePoint>=tree||(basePoint-points)%16!=0)throw Bad();
                    if(type==5){s.Position+=16L*triangles;continue;}
                    int offset=(int)((basePoint-points)/16);
                    var indices=new (int A,int B,int C)[triangles];
                    int Index(){
                        int v=offset+(int)(r.ReadUInt32()&65535);
                        if(v>=vertices.Length)throw Bad();
                        return v;
                    }
                    for(int t=0;t<triangles;t++){
                        r.ReadUInt32();indices[t]=(Index(),Index(),Index());
                    }
                    meshes.Add((id,Convex(vertices,indices)));
                }
                s.Position=end;
            }
            // Child blocks have separate transforms. Use only the main block's local-space surfaces.
            if(blocks==1)models.AddRange(meshes.Where(m=>!hardpoints.Contains(m.Id)&&(m.Id==part||m.Id==0||part==0)).Select(m=>m.Hull));
        }
        if(s.Position!=s.Length||models.Count==0)throw Bad();
        if(models.Count==1)return models[0];
        return new AsteroidHull([],models.Max(x=>x.Extent)){
            parts=models.ToArray(),AimPoint=models.MinBy(x=>x.AimPoint.LengthSquared())!.AimPoint};
        AsteroidHull Convex(Vector3[] cloud,(int A,int B,int C)[] indices){
            int triangles=indices.Length;
            var used=indices.SelectMany(f=>new[]{f.A,f.B,f.C}).Distinct().Select(j=>cloud[j]).ToArray();
            if(used.Length<4||used.Length*triangles>8000000)throw Bad();
            Vector3 center=used.Aggregate(Vector3.Zero,(a,b)=>a+b)/used.Length;
            var planes=new (Vector3,float)[triangles];
            var edges=new Dictionary<(int,int),int>();
            void Edge(int a,int b){var k=(Math.Min(a,b),Math.Max(a,b));edges[k]=edges.GetValueOrDefault(k)+1;}
            for(int t=0;t<triangles;t++){
                var (a,b,c)=indices[t];
                Edge(a,b); Edge(b,c); Edge(c,a);
                Vector3 pa=cloud[a], n=Vector3.Cross(cloud[b]-pa,cloud[c]-pa);
                if(n.LengthSquared()<1e-10f)throw Bad();
                n=Vector3.Normalize(n);
                if(Vector3.Dot(n,center-pa)>0)n=-n;
                float offset=Vector3.Dot(n,pa);
                if(offset-Vector3.Dot(n,center)<1e-5f||used.Any(p=>Vector3.Dot(n,p)-offset>.005f))throw Bad();
                planes[t]=(n,offset);
            }
            if(edges.Values.Any(n=>n!=2))throw Bad();
            return new AsteroidHull(planes,used.Max(v=>v.Length())){AimPoint=center};
        }
    }

    // Clip a segment against the closed convex hull in model coordinates.
    internal float Intersect(Vector3 from,Vector3 to)
    {
        if(!LocalAsteroidField.Finite(from)||!LocalAsteroidField.Finite(to))return float.PositiveInfinity;
        if(parts!=null){
            float first=float.PositiveInfinity;
            foreach(var part in parts)first=Math.Min(first,part.Intersect(from,to));
            return first;
        }
        float enter=0,exit=1;
        const float eps=1e-5f;
        foreach(var (normal,offset) in planes){
            float a=Vector3.Dot(normal,from)-offset-eps, b=Vector3.Dot(normal,to)-offset-eps;
            if(a>0&&b>0)return float.PositiveInfinity;
            if(a>0)enter=Math.Max(enter,a/(a-b));
            else if(b>0)exit=Math.Min(exit,a/(a-b));
            if(enter>exit)return float.PositiveInfinity;
        }
        return enter;
    }
}
