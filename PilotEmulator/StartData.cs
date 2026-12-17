using System.Text;
using System.Diagnostics;

static class StartData {
    public static string? Detect(){
        try{
            var procs=Process.GetProcessesByName("FLServer");
            if(procs.Length!=1)return null;
            return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(procs[0].MainModule!.FileName)!,"..","DATA","CHARACTERS","newcharacter.ini"));
        }catch{return null;}
    }
    static string Read(byte[] data){
        if(!data.AsSpan().StartsWith("BINI"u8)){
            using var reader=new StreamReader(new MemoryStream(data));
            return reader.ReadToEnd();
        }
        using var b=new BinaryReader(new MemoryStream(data));
        b.ReadInt32();
        if(b.ReadInt32()!=1)throw new InvalidDataException("Версия BINI");
        int table=b.ReadInt32();
        if(table<12||table>data.Length)throw new InvalidDataException("Таблица BINI");
        string Str(int offset){
            if(offset<0||offset>=data.Length-table)throw new InvalidDataException("Смещение BINI");
            int p=table+offset,end=Array.IndexOf(data,(byte)0,p);
            if(end<0||end-p>8192)throw new InvalidDataException("Строка BINI");
            return Encoding.ASCII.GetString(data,p,end-p);
        }
        var text=new StringBuilder();
        while(b.BaseStream.Position<table){
            text.AppendLine("["+Str(b.ReadUInt16())+"]");
            int entries=b.ReadUInt16();
            for(int j=0;j<entries;j++){
                var key=Str(b.ReadUInt16()); int n=b.ReadByte();string val="";
                for(int i=0;i<n;i++){
                    byte kind=b.ReadByte();int v=b.ReadInt32();
                    if(i==0&&kind==3)val=Str(v);
                }
                text.AppendLine(key+"="+val);
                if(text.Length>8000000)throw new InvalidDataException("Размер BINI");
            }
        }
        if(b.BaseStream.Position!=table)throw new InvalidDataException("Структура BINI");
        return text.ToString();
    }
    public static string[] Parse(byte[] data){
        var sections=new List<Dictionary<string,string>>();
        foreach(var line in Read(data).Split('\n')){
            var s=line.Split(';')[0].Trim();
            if(s.StartsWith("[")&&s.EndsWith("]")){
                sections.Add(new(StringComparer.OrdinalIgnoreCase){{"#",s[1..^1].Trim().ToLowerInvariant()}});
            }else if(sections.Count>0&&s.IndexOf('=')>0){
                var kv=s.Split('=',2);sections.Last().TryAdd(kv[0].Trim(),kv[1].Split(',')[0].Trim());
            }
        }
        var choices=sections.Where(x=>x["#"]=="faction").OrderByDescending(x=>string.Equals(x.GetValueOrDefault("nickname"),"new_player",StringComparison.OrdinalIgnoreCase));
        foreach(var f in choices){
            var fields=new[]{"nickname","base","package","pilot"};
            if(!fields.All(k=>!string.IsNullOrWhiteSpace(f.GetValueOrDefault(k))))continue;
            if(!fields.Skip(2).All(k=>sections.Any(x=>x["#"]==k&&string.Equals(x.GetValueOrDefault("nickname"),f[k],StringComparison.OrdinalIgnoreCase))))continue;
            return fields.Select(k=>f[k]).ToArray();
        }
        throw new InvalidDataException("Нет совместимой связки Faction / Base / Package / Pilot.");
    }
    public static void CheckTemplate(string file){
        string path=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!,"..","..","EXE","MPNewCharacter.fl"));
        var bytes=File.ReadAllBytes(path);
        if(bytes.Length<=4||(!bytes.AsSpan().StartsWith("FLS1"u8)&&!Encoding.ASCII.GetString(bytes).Contains("[Player]",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Проверьте "+path);
    }
}
