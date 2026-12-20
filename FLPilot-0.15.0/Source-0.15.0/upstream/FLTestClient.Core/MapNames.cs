using System.Runtime.InteropServices;
using System.Text;

namespace FLTestClient;

public sealed partial class FlightCatalog
{
    private readonly Dictionary<string,string> titles=new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Localized game label with the unmodified nickname in parentheses.</summary>
    public string Display(string code){
        if(string.IsNullOrWhiteSpace(code)||code=="—")return code;
        string? title=titles.GetValueOrDefault(code);
        if(title==null)title=code.ToLowerInvariant() switch{
            "li01"=>"Нью-Йорк","li02"=>"Калифорния","li03"=>"Колорадо","li04"=>"Техас",
            "br01"=>"Новый Лондон","br02"=>"Манчестер","br03"=>"Кембридж","br04"=>"Лидс",
            "rh01"=>"Новый Берлин","rh02"=>"Гамбург","rh03"=>"Штутгарт","rh04"=>"Франкфурт",
            "ku01"=>"Новый Токио","ku02"=>"Сикоку","ku03"=>"Кюсю","ku04"=>"Хонсю",
            "li01_01_base" or "dock_ring_li01_01"=>"Манхэттен",
            "li01_02_base" or "li01_02_dock_ring"=>"Питтсбург",
            _=>null
        };
        if(title==null&&Eq(code,MiningDestination.Detroit))title="Детройт";
        if(title==null){
            var parts=code.Split('_',StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length<=1)return code;
            title=string.Join(" ",parts.Where(x=>!Eq(x,"zone")&&!Eq(x,"base")).Select(x=>x switch{
                "field"=>"поле","asteroid"=>"астероидное","debris"=>"обломки",_=>x}));
        }
        return string.IsNullOrWhiteSpace(title)||Eq(code,title)?code:$"{title} ({code})";
    }

    /// <summary>Navigation label including gate destination or ring number.</summary>
    public string Describe(FlightStop stop){
        if(stop.JumpTo is string to)return $"Ворота → {Display(to)} ({stop.Nickname})";
        if(stop.Label.StartsWith("Торговое кольцо")){
            var number=stop.Nickname.Split('_').Last();
            return $"Торговое кольцо {number} ({stop.Nickname})";
        }
        return Display(stop.Nickname);
    }

    private sealed class GameStrings:IDisposable
    {
        private readonly List<IntPtr> modules=new();
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        private static extern IntPtr LoadLibraryExW(string file,IntPtr reserved,uint flags);
        [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        private static extern int LoadStringW(IntPtr module,uint id,StringBuilder buffer,int size);
        [DllImport("kernel32.dll")]
        private static extern bool FreeLibrary(IntPtr module);
        internal GameStrings(string data){
            if(!OperatingSystem.IsWindows())return;
            try{
                var exe=Path.GetFullPath(Path.Combine(data,"..","EXE"));
                var config=Path.Combine(exe,"freelancer.ini");
                if(!File.Exists(config))return;
                var libs=MiningDestination.ReadIni(config).Where(x=>x.Name=="resources")
                    .SelectMany(x=>x.Entries).Where(e=>e.Key=="dll").Select(e=>e.Value.Trim().Trim('"')).Prepend("resources.dll");
                foreach(string lib in libs.Take(256)){
                    // Map resource data only. Never execute game DLL code.
                    modules.Add(Path.GetFileName(lib)==lib&&!lib.Contains(':')&&lib.EndsWith(".dll",StringComparison.OrdinalIgnoreCase)
                        ?LoadLibraryExW(Path.Combine(exe,lib),IntPtr.Zero,0x22):IntPtr.Zero);
                }
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException){}
        }
        internal void Read(FlightCatalog chart,IEnumerable<MiningDestination.Section> rows){
            foreach(var row in rows){
                if(row.Get("nickname") is not string nick||!uint.TryParse(row.Get("ids_name")??row.Get("strid_name"),out var id))continue;
                int index=(int)(id>>16);
                if(index>=modules.Count||modules[index]==IntPtr.Zero)continue;
                var text=new StringBuilder(512);
                if(LoadStringW(modules[index],id&65535,text,text.Capacity)>0&&text.ToString().Trim() is {Length:>0} name)
                    chart.titles[nick]=name;
            }
        }
        public void Dispose(){foreach(var module in modules)if(module!=IntPtr.Zero)FreeLibrary(module);}
    }
}
