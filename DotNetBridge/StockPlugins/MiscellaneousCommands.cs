// C# port of MiscellaneousCommands (original contributors, see repository).
// FLS1 transform from flcodec.c: credits to Sherlog <sherlog@t-online.de>
// for finding out the algorithm. (c) 2003 by Jor <flcodec@jors.net>.
// This is free software. Permission to copy, store and use granted as long
// as this copyright note remains intact. Edited by mc_horst for use in FLHook.
using FLHook.NET;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
public sealed class MiscellaneousCommands : Plugin {
    private sealed class RefreshJob {
        public string Account,Character,Folder;
        public DateTime NotBefore,Deadline;
    }
    private sealed class SaveChange {
        public string Path,Backup,Temp;
        public byte[] Before,After;
    }
    private readonly Dictionary<string,RefreshJob> pending=new Dictionary<string,RefreshJob>(StringComparer.OrdinalIgnoreCase);
    private static readonly Encoding Latin1=Encoding.GetEncoding(28591);
    private static bool Same(byte[] a,byte[] b){
        if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;return true;
    }
    private static bool Encoded(byte[] b){return b.Length>=4&&b[0]==70&&b[1]==76&&b[2]==83&&b[3]==49;}
    private static byte[] Decode(byte[] b,bool encoded){
        if(!encoded)return (byte[])b.Clone();
        var result=new byte[b.Length-4];string key="Gene";
        for(int i=0;i<result.Length;i++)result[i]=(byte)(b[i+4]^(((key[i%4]+i)&255)|128));
        return result;
    }
    private static byte[] Encode(byte[] plain,bool encoded){
        if(!encoded)return plain;
        var result=new byte[plain.Length+4];result[0]=70;result[1]=76;result[2]=83;result[3]=49;string key="Gene";
        for(int i=0;i<plain.Length;i++)result[i+4]=(byte)(plain[i]^(((key[i%4]+i)&255)|128));
        return result;
    }
    private static string Timestamp(){
        // Original uses GetLocalTime followed by SystemTimeToFileTime.
        ulong t=(ulong)DateTime.SpecifyKind(DateTime.Now,DateTimeKind.Utc).ToFileTimeUtc();
        return (t>>32).ToString(CultureInfo.InvariantCulture)+","+(t&0xffffffff).ToString(CultureInfo.InvariantCulture);
    }
    private static byte[] RefreshBytes(byte[] input,string stamp){
        bool encoded=Encoded(input);byte[] plain=Decode(input,encoded);
        string text=Latin1.GetString(plain);
        string[] lines=Regex.Split(text,"(\r\n|\n|\r)");
        bool player=false,foundPlayer=false,foundName=false;int timestampLine=-1;
        for(int i=0;i<lines.Length;i+=2){
            string trimmed=lines[i].Trim();
            if(i==0&&trimmed.StartsWith("\u00ef\u00bb\u00bf",StringComparison.Ordinal))trimmed=trimmed.Substring(3).Trim();
            if(trimmed.StartsWith("[",StringComparison.Ordinal)&&trimmed.EndsWith("]",StringComparison.Ordinal)){
                player=trimmed.Equals("[Player]",StringComparison.OrdinalIgnoreCase);
                if(player){if(foundPlayer)throw new InvalidDataException("Duplicate Player section");foundPlayer=true;}
                continue;
            }
            if(!player||trimmed.StartsWith(";",StringComparison.Ordinal))continue;
            int eq=lines[i].IndexOf('=');if(eq<0)continue;
            string key=lines[i].Substring(0,eq).Trim();
            if(key.Equals("name",StringComparison.OrdinalIgnoreCase)&&lines[i].Substring(eq+1).Trim().Length>0)foundName=true;
            if(key.Equals("tstamp",StringComparison.OrdinalIgnoreCase)){
                if(timestampLine>=0)throw new InvalidDataException("Duplicate character timestamp");
                timestampLine=i;
            }
        }
        // Only recognized player saves, not arbitrary .fl files or restart templates.
        if(!foundPlayer||!foundName)return null;
        if(timestampLine<0)throw new InvalidDataException("Missing character timestamp; no files changed");
        int separator=lines[timestampLine].IndexOf('=');
        lines[timestampLine]=lines[timestampLine].Substring(0,separator+1)+" "+stamp;
        byte[] result=Encode(Latin1.GetBytes(String.Concat(lines)),encoded);
        if(encoded&&!Same(Decode(result,true),Latin1.GetBytes(String.Concat(lines))))throw new InvalidDataException("FLS1 round-trip failed");
        return result;
    }
    private static bool Reparse(string path){return (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;}
    private bool Docked(Player p){
        if(p.Location.BaseId!=0)return true;
        p.Reply("You must be in a base to use this command.");return false;
    }
    [Command("freelancer")]
    public void Freelancer(Player p){
        if(!Docked(p))return;
        p.SetReputation("fc_freelancer",1.0f);
        p.Reply("Freelancer IFF granted. You may need to /droprep if your old IFF exists after logging out/in and undocking.");
    }
    [Command("refresh"),Command("refresh*")]
    public void Refresh(Player p){
        if(!Docked(p))return;
        string character=p.Name,id=Accounts.Id(character);
        if(pending.ContainsKey(id)){p.Reply("A refresh is already pending.");return;}
        string folder=Path.GetFullPath(Accounts.SaveDirectory(character));
        if(!Directory.Exists(folder)||Reparse(folder)){p.Reply("ERR Character save directory unavailable.");return;}
        p.Save();
        var job=new RefreshJob{Account=id,Character=character,Folder=folder,NotBefore=DateTime.UtcNow.AddSeconds(1),Deadline=DateTime.UtcNow.AddSeconds(30)};
        pending.Add(id,job);
        p.Reply("Refreshing all characters. Reconnect after 10 seconds.");
        try{p.Kick("Updating Character File, please wait 10 seconds before reconnecting.");}
        catch{pending.Remove(id);throw;}
    }
    public override bool OnAccountLogin(uint client,string account){
        RefreshJob job;return pending.TryGetValue(account,out job)&&job.Deadline>DateTime.UtcNow;
    }
    [Every(1000)]public void Process(){
        var jobs=new List<RefreshJob>(pending.Values);
        foreach(var job in jobs){
            if(DateTime.UtcNow<job.NotBefore)continue;
            if(DateTime.UtcNow>=job.Deadline){pending.Remove(job.Account);Log("Refresh timed out for "+job.Character+"; no pending write");continue;}
            try{
                if(Accounts.OnlineClient(job.Character)!=UInt32.MaxValue)continue;
                if(!String.Equals(Accounts.Id(job.Character),job.Account,StringComparison.OrdinalIgnoreCase)||
                   !String.Equals(Path.GetFullPath(Accounts.SaveDirectory(job.Character)),job.Folder,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Account identity changed");
                int n=RefreshAccount(job);
                Log("Successfully refreshed "+n+" characters for "+job.Character);
                pending.Remove(job.Account);
            }catch(Exception e){pending.Remove(job.Account);Log("Refresh aborted for "+job.Character+": "+e.Message);}
        }
    }
    private int RefreshAccount(RefreshJob job){
        if(!Directory.Exists(job.Folder)||Reparse(job.Folder))throw new IOException("Unsafe save directory");
        var changes=new List<SaveChange>();string stamp=Timestamp();
        string[] files=Directory.GetFiles(job.Folder,"*.fl",SearchOption.TopDirectoryOnly);
        if(files.Length==0||files.Length>64)throw new IOException("Unexpected account file count");
        foreach(string path in files){
            if(Reparse(path)||new FileInfo(path).Length>16L*1024*1024)throw new IOException("Unsafe save file");
            byte[] before=File.ReadAllBytes(path),after=RefreshBytes(before,stamp);
            if(after!=null)changes.Add(new SaveChange{Path=path,Before=before,After=after});
        }
        if(changes.Count==0)throw new IOException("No recognized character saves");
        string backupFolder=Path.Combine(DataDirectory,"refresh-backups",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(backupFolder);
        var applied=new List<SaveChange>();
        try{
            // Back up all originals and stage all output before touching any live save.
            foreach(var c in changes){
                c.Backup=Path.Combine(backupFolder,Path.GetFileName(c.Path));
                File.WriteAllBytes(c.Backup,c.Before);
                c.Temp=c.Path+".flnet-"+Guid.NewGuid().ToString("N")+".tmp";
                File.WriteAllBytes(c.Temp,c.After);
            }
            foreach(var c in changes)
                if(!Same(File.ReadAllBytes(c.Path),c.Before))throw new IOException("Save changed while refresh was staged");
            if(Accounts.OnlineClient(job.Character)!=UInt32.MaxValue)throw new IOException("Account came online");
            foreach(var c in changes){
                File.Replace(c.Temp,c.Path,null);applied.Add(c);
            }
            return applied.Count;
        }catch{
            for(int i=applied.Count-1;i>=0;i--){
                var c=applied[i];
                try{
                    string rollback=c.Path+".flnet-rollback-"+Guid.NewGuid().ToString("N");
                    File.Copy(c.Backup,rollback);File.Replace(rollback,c.Path,null);
                }catch(Exception e){Log("ROLLBACK FAILED; original backup retained at "+c.Backup+": "+e.Message);}
            }
            throw;
        }finally{
            foreach(var c in changes)try{if(c.Temp!=null&&File.Exists(c.Temp))File.Delete(c.Temp);}catch{}
        }
    }
    public override void OnUnload(){
        if(pending.Count>0)Log("Pending refresh jobs cancelled before unload; files not modified");
        pending.Clear();
    }
}
