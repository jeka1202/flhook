namespace FLTestClient;

/// <summary>
/// Resolves FL hashes of bases and systems to nicknames, read from <c>DATA\UNIVERSE\universe.ini</c>, and
/// knows where the jump gates and jump holes of every system lead (<c>goto</c> in the system files).
/// </summary>
public sealed class UniverseNames
{
    private readonly Dictionary<uint, string> names = new();
    private readonly Dictionary<uint, uint> systemOfBase = new();
    private readonly Dictionary<uint, uint> jumpDestination = new();
    private readonly List<string> baseNicknames = new();

    /// <summary>All base nicknames in file order.</summary>
    public IReadOnlyList<string> Bases => baseNicknames;

    /// <summary>Reads <c>universe.ini</c> and the system files it names from a DATA folder.</summary>
    /// <param name="dataDirectory">Path of the DATA folder, e.g. <c>C:\Freelancer\EXE_SERVER\DATA</c>.</param>
    /// <returns>The loaded names.</returns>
    /// <exception cref="FileNotFoundException">If <c>UNIVERSE\universe.ini</c> is missing.</exception>
    public static UniverseNames Load(string dataDirectory)
    {
        var result = new UniverseNames();
        var entries = MiningDestination.ReadIni(MiningDestination.Resolve(dataDirectory,"UNIVERSE/universe.ini"));
        foreach(var row in entries)
        {
            if(row.Get("nickname") is not string nickname)continue;
            uint id=FLHash.CreateID(nickname);
            result.names[id]=nickname;
            if(row.Name=="base"){
                result.baseNicknames.Add(nickname);
                if(row.Get("system") is string system)result.systemOfBase[id]=FLHash.CreateID(system);
            }
            else if(row.Name=="system"&&row.Get("file") is string path){
                List<MiningDestination.Section> objects;
                try{objects=MiningDestination.ReadIni(MiningDestination.Resolve(dataDirectory,"UNIVERSE/"+path));}
                catch(FileNotFoundException){continue;}
                foreach(var obj in objects){
                    if(obj.Name!="object"||obj.Get("nickname") is not string n||obj.Get("goto") is not string go)continue;
                    var dest=go.Split(',')[0].Trim();
                    if(dest.Length==0)continue;
                    var objId=FLHash.CreateID(n);
                    result.names[objId]=n;
                    result.jumpDestination[objId]=FLHash.CreateID(dest);
                }
            }
        }
        return result;
    }

    /// <summary>Returns the nickname for a hash.</summary>
    /// <param name="id">Hash of a base, a system or a jump object.</param>
    /// <returns>Nickname, or null if unknown or 0.</returns>
    public string? Name(uint id) => id != 0 && names.TryGetValue(id, out var n) ? n : null;

    /// <summary>Returns the system of a base.</summary>
    /// <param name="baseId">Hash of the base.</param>
    /// <returns>Hash of the system or 0.</returns>
    public uint SystemOfBase(uint baseId) => systemOfBase.TryGetValue(baseId, out var s) ? s : 0;

    /// <summary>Returns the system a jump gate or jump hole leads to (first value of its <c>goto</c>).</summary>
    /// <param name="objectId">Object ID of the jump gate or jump hole (hash of its nickname).</param>
    /// <returns>Hash of the destination system, or 0 if the object is unknown.</returns>
    public uint JumpDestination(uint objectId) => jumpDestination.TryGetValue(objectId, out var s) ? s : 0;
}
