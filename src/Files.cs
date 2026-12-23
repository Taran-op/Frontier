using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

namespace Frontier {
internal sealed class Mismatch : IOException {
    internal readonly string[] Items;
    public Mismatch(string[] diff) : base("Files changed. Review them before continuing.\n"+String.Join("\n",diff.Take(12))+
            (diff.Length>12?"\nAnd "+(diff.Length-12)+" more.":"")) { Items=diff; }
}
internal static class Files {
    internal static readonly StringComparer CI = StringComparer.OrdinalIgnoreCase;
    internal static readonly Encoding Utf8 = new UTF8Encoding(false,true);
    public static void Require(bool ok,string message) { if(!ok) throw new InvalidOperationException(message); }
    public static bool Same(string a,string b) { return CI.Equals(a,b); }
    public static string Join(string root,string child) { return Path.Combine(root,child); }
    public static string Leaf(string path) { return Path.GetFileName(path); }
    public static string Root(string key) { return key.Split('/')[0]; }
    public static string Key(string path) { return path.Replace('\\','/').ToLowerInvariant(); }
    public static long Now { get { return (DateTime.UtcNow.Ticks-621355968000000000L)/10000000L; } }
    // A coarse Windows clock can return the same tick for successive writes.
    // Preserve legacy filenames and leave failed staging folders untouched.
    static readonly object stampLock=new object();
    static long lastStamp;
    public static string Stamp {
        get {
            lock(stampLock) {
                lastStamp=Math.Max(DateTime.UtcNow.Ticks,lastStamp+1);
                return new DateTime(lastStamp,DateTimeKind.Utc).ToString("yyyyMMdd-HHmmss-fffffff",System.Globalization.CultureInfo.InvariantCulture);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct FileInfoWin { public uint attributes,cl,ch,al,ah,wl,wh,serial,hi,lo,links,idHi,idLo; }
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle file,out FileInfoWin data);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateDirectoryW(string path,IntPtr security);
    public static void NewFolder(string folder) {
        Length(folder);
        Require(CreateDirectoryW(folder,IntPtr.Zero),"Could not create a new folder. Check for an existing copy and write access.\n"+folder);
        Folder(folder);
    }
    public static void Length(string path) {
        Require(path.Length<245,"This path is too long. Use a shorter folder name.\n"+path);
    }
    public static bool Exists(string path) {
        try { File.GetAttributes(path); return true; }
        catch(FileNotFoundException) { return false; }
        catch(DirectoryNotFoundException) { return false; }
    }
    public static bool DirectoryAt(string path) {
        Length(path);
        FileAttributes a=File.GetAttributes(path);
        Require((a & (FileAttributes.ReparsePoint|FileAttributes.Device))==0,"Links, junctions and devices are unsupported.\n"+path);
        return (a & FileAttributes.Directory)!=0;
    }
    public static void Folder(string path) { Require(DirectoryAt(path),"Expected a folder at "+path); }
    public static void Single(FileStream f) {
        FileInfoWin info;
        Require(GetFileInformationByHandle(f.SafeFileHandle,out info) && info.links==1,"Could not verify a single, unlinked file.\n"+f.Name);
    }
    public static FileStream Read(string path) {
        Require(!DirectoryAt(path),"Expected a file at "+path);
        var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
        try { Single(f); return f; } catch { f.Dispose(); throw; }
    }
    public static void Local(string path) {
        Length(path);
        Require(Regex.IsMatch(path,@"^[A-Za-z]:\\") && path.Length>3 && Same(path,Path.GetFullPath(path)) &&
            new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Fixed,"Choose a local folder on a fixed drive.");
        for(var d=new DirectoryInfo(path); d!=null; d=d.Parent) Folder(d.FullName);
    }
    public static bool Inside(string child,string parent) {
        return Same(child,parent)||child.StartsWith(parent+"\\",StringComparison.OrdinalIgnoreCase);
    }
    public static string Name(string name) {
        Require(!String.IsNullOrWhiteSpace(name) && name.IndexOfAny(Path.GetInvalidFileNameChars())<0 && name.TrimEnd('.',' ')==name &&
           !Regex.IsMatch(name,@"^(con|prn|aux|nul|com[0-9¹²³]|lpt[0-9¹²³]|conin\$|conout\$) *(\.|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),
           "Invalid file or player name. Avoid reserved names, trailing spaces and special characters.\n"+name);
        return name;
    }
    public static bool Protected(string name) {
        return Regex.IsMatch(name,@"^(\.egstore|rdr2\.exe|playrdr2\.exe|x64|redistributables|12on7|title\.rgl|common|update|.*\.rpf|.*\.exe|amd_ags_x64\.dll|bink2w64\.dll|dxilconv7\.dll|eossdk-win64-shipping\.dll|ffx_fsr2_api_.*\.dll|nvlowlatencyvk\.dll|nvngx_dlss\.dll|oo2core_.*\.dll|steam_api64\.dll)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    public static bool External(string name) {
        return Regex.IsMatch(name,@"\.(zip|rar|7z|cmd|bat|ps1|msi|lnk|url|vbs|js|scr|com)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    public static string Mod(string name) {
        Require(!Protected(Name(name)),"Frontier cannot move a protected game item.\n"+name);
        Require(!External(name),
            "Keep archives, shortcuts and external tools outside Story Mods.\n"+name);
        return name;
    }
    public static string[] Children(string path) {
        Folder(path);
        var names=new HashSet<string>(CI);
        string[] all=Directory.GetFileSystemEntries(path);
        foreach(string f in all) Require(names.Add(Name(Leaf(f))),"Conflicting names in "+path);
        Array.Sort(all,CI); return all;
    }
    public static void Inspect(string source,string destination,int depth=0) {
        Require(depth<=48,"This mod has too many nested folders.");
        Length(destination);
        if(DirectoryAt(source)) {
            foreach(string path in Children(source)) Inspect(path,Join(destination,Leaf(path)),depth+1);
        } else using(Read(source)) {}
    }
    public static void Move(string src,string dst) {
        Require(!Exists(dst),"Both locations contain "+Leaf(dst)+". Back up and resolve the duplicate first.");
        if(DirectoryAt(src)) Directory.Move(src,dst); else File.Move(src,dst);
    }
    public static FileStream Lock(string folder,string name="switch.lock") {
        Folder(folder);
        var path=Join(folder,name);
        if(Exists(path)) Require(!DirectoryAt(path),"Invalid profile lock.");
        FileStream f=null;
        try {
            f=new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            Single(f); f.Lock(0,1);
            if(f.Length==0) f.WriteByte(49);
            return f;
        } catch { if(f!=null) f.Dispose(); throw new IOException("This profile is busy or read-only. Close other switchers and check folder permissions."); }
    }
    public static string ReadText(string file,int limit=16777216) {
        using(var f=Read(file)) using(var reader=new StreamReader(f,Utf8,true)) {
            Require(f.Length<=limit,"File is too large to read safely.\n"+file);
            return reader.ReadToEnd();
        }
    }
    static JavaScriptSerializer Json { get { return new JavaScriptSerializer { MaxJsonLength=16777216, RecursionLimit=64 }; } }
    public static Map Parse(string data) {
        var result=Json.DeserializeObject(data) as Map;
        Require(result!=null,"Invalid settings file. The original was left in place.");
        return result;
    }
    public static Map Load(string path) { return Parse(ReadText(path)); }
    public static string Stringify(object obj) { return Json.Serialize(obj); }
    public static object Get(Map m,string key) { object v; return m.TryGetValue(key,out v)?v:null; }
    public static string Str(Map m,string key,string fallback="") { return Get(m,key) as string??fallback; }
    public static string[] Names(object value) {
        var list=value as object[];
        Require(list!=null && list.All(x=>x is string),"Invalid list in the profile. Keep a backup of your vault.");
        return list.Cast<string>().ToArray();
    }
    public static void Save(string path,object data,bool replace=true) {
        Folder(Path.GetDirectoryName(path));
        var bytes=Utf8.GetBytes(Stringify(data));
        Require(bytes.Length<=16777216,"This file list exceeds the supported size.");
        string temp=Join(Path.GetDirectoryName(path),".write-"+Guid.NewGuid().ToString("N"));
        Length(temp);
        bool made=false;
        try {
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                made=true; f.Write(bytes,0,bytes.Length); f.Flush(true);
            }
            if(replace && Exists(path)) {
                using(Read(path)) {}
                File.Replace(temp,path,null);
            } else File.Move(temp,path);
            made=false;
        } finally { if(made && File.Exists(temp)) File.Delete(temp); }
    }
    public static string Digest(string file) {
        using(var f=Read(file)) using(var hash=SHA256.Create()) {
            return BitConverter.ToString(hash.ComputeHash(f)).Replace("-","").ToLowerInvariant();
        }
    }
    public static object[] Fingerprint(string path,bool full=false) {
        if(DirectoryAt(path)) return new object[]{"dir"};
        var info=new FileInfo(path);
        long length=info.Length, ticks=info.LastWriteTimeUtc.Ticks;
        if(!full && length>67108864 && Same(Path.GetExtension(path),".rpf")) {
            using(Read(path)) {}
            return new object[]{"archive",length,checked((ticks-621355968000000000L)*100)};
        }
        var hash=Digest(path); info.Refresh();
        Require(info.Length==length && info.LastWriteTimeUtc.Ticks==ticks,"File changed while scanning. Wait for updates to finish.\n"+path);
        return new object[]{"file",length,hash};
    }
    public static Map Scan(string folder,Action<string> progress,IEnumerable<string> excluded=null,bool game=true,bool full=false) {
        var omit=new HashSet<string>(excluded??new string[0],CI);
        var result=new Map();
        foreach(var path in Children(folder)) {
            string name=Leaf(path);
            if((game && Same(name,".egstore")) || omit.Contains(name)) continue;
            Walk(path,name,result,progress,0,full);
        }
        if(game) Require(result.ContainsKey("rdr2.exe") && ((object[])result["rdr2.exe"])[0].ToString()=="file","RDR2.exe is missing.");
        return result;
    }
    static void Walk(string path,string key,Map result,Action<string> progress,int depth,bool full) {
        Require(depth<=48 && result.Count<100000,"The folder is too deep or contains too many items.");
        if(progress!=null && (depth==0||result.Count%40==0)) progress(key);
        var fp=Fingerprint(path,full);
        result.Add(Key(key),fp);
        if(fp.Length==1) foreach(var p in Children(path)) Walk(p,key+"/"+Leaf(p),result,progress,depth+1,full);
    }
    public static IEnumerable<string> Differences(Map before,Map after) {
        foreach(var key in before.Keys.Union(after.Keys).OrderBy(x=>x,CI)) {
            if(!before.ContainsKey(key)) yield return "Added    "+key;
            else if(!after.ContainsKey(key)) yield return "Missing    "+key;
            else if(Stringify(before[key])!=Stringify(after[key])) yield return "Changed    "+key;
        }
    }
    public static Map Without(Map scan,IEnumerable<string> roots) {
        var omit=new HashSet<string>(roots,CI);
        return scan.Where(pair=>!omit.Contains(Root(pair.Key))).ToDictionary(pair=>pair.Key,pair=>pair.Value);
    }
    public static void Match(Map before,Map after) {
        var diff=Differences(before,after).ToArray();
        if(diff.Length>0)throw new Mismatch(diff);
    }
}
}
