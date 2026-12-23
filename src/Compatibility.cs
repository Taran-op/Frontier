using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using F=Frontier.Files;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace Frontier {
internal sealed partial class Profile {
    internal const string Lobby="x64/data/startup.meta", Layout="imgui.ini";
    public bool Legacy {get{return Convert.ToString(Data["version"])=="1";}}
    public bool OnlineAvailable {get{return Verified||CustomOnline;}}
    public static bool Eligible(string key) {
        string k=F.Key(key);
        if(k==Lobby)return true;
        if(k=="startup.meta")return false;
        string root=F.Root(k);
        // Match named components, never a loose substring such as "myhorsemenu".
        if(k.Contains("/") && (root.Contains(".")||Regex.IsMatch(k,@"\.(asi|dll|exe|sys|com|cmd|bat|ps1|lnk|vbs|js|scr)$",RegexOptions.CultureInvariant)))return false;
        return Regex.IsMatch(root,@"^(horse[ _-]?menu|(?:(?:rdo|rdr2|red dead online)[ _-]?)?lobby[ _-]?manager)(?:\.(?:asi|dll|exe|ini|json|toml|log|xml|cfg|txt|pdb))?$",RegexOptions.CultureInvariant);
    }
    public static bool Flagged(string key) {
        string k=F.Key(key);
        if(k=="12on7/d3d12.dll"||k==Layout)return false;
        return Eligible(k)||Suggest(k)!=""||k.EndsWith("/d3d12.dll",StringComparison.Ordinal);
    }
    public static string Recognize(string path) {
        string k=F.Key(path);
        if(k=="12on7/d3d12.dll")return "Direct3D runtime";
        if(k=="newtonsoft.json.dll")return "Json.NET dependency";
        if(k=="scripts/nemesismod.dll"||k=="nemesismod.ini"||k=="enrage.dll"||k=="enrage"||k=="nemesismod.dll")return "enRAGE / Nemesis";
        if(k.StartsWith("scripthookrdrdotnet")||k.StartsWith("scripthookrdr2dotnet")||k=="scripthookrdrnetapi.dll")return "ScriptHook .NET";
        if(k.StartsWith("nativetrainer."))return "Native Trainer";
        if(k=="lst.ini"||k.StartsWith("lennystrainer.")||k.StartsWith("lennyssimpletrainer."))return "Lenny’s Simple Trainer";
        if(k=="dinput8.dll"||k=="version.dll"||k=="asiloader.log")return "ASI loader";
        if(k=="lml"||k.StartsWith("lml/"))return "Lenny’s Mod Loader";
        if(Eligible(k)&&k!="startup.meta"&&k!=Lobby)return k.StartsWith("horse")?"HorseMenu":"Lobby Manager";
        string match=Suggest(k);
        return match=="ASI plug-in"?"":match;
    }
    static bool IsFile(Map tree,string key) {
        object value;
        return tree.TryGetValue(key,out value) && value is object[] && ((object[])value).Length==3 &&
            "file".Equals(((object[])value)[0]);
    }
    // Normalize only explicitly supported per-session files. The recorded
    // baseline and every other entry are still checked byte for byte.
    void NormalizeSessionFiles(Map now,Map expected,bool story) {
        if((story||Approved(Lobby)) && (IsFile(expected,Lobby)||!expected.ContainsKey(Lobby)) &&
           (IsFile(now,Lobby)||!now.ContainsKey(Lobby))) {
            if(expected.ContainsKey(Lobby))now[Lobby]=expected[Lobby];
            else if(story)now.Remove(Lobby);
        }
        if(!HasException(Layout) && IsFile(now,Layout) && IsLayout(F.Join(Game,Layout))) {
            if(IsFile(Base,Layout))now[Layout]=Base[Layout];
            else if(!Base.ContainsKey(Layout))now.Remove(Layout);
        }
    }
    static bool MatchingText(string name,IEnumerable<string> sources) {
        if(!F.Same(Path.GetExtension(name),".txt")||F.Same(name,"commandline.txt"))return false;
        string stem=Path.GetFileNameWithoutExtension(name);
        return sources.Contains(stem+".asi",F.CI);
    }
    public string[] Leftovers() {
        if(Active||Pending)return new string[0];
        var stored=Entries(false).Concat(Entries(true)).ToArray();
        return F.Children(Game).Where(p=>!Base.ContainsKey(F.Key(F.Leaf(p))) && !HasException(F.Key(F.Leaf(p))) &&
            MatchingText(F.Leaf(p),stored) && !F.DirectoryAt(p) && !stored.Contains(F.Leaf(p),F.CI)).Select(F.Leaf).ToArray();
    }
    public void ParkLeftovers(string[] expected) {
        using(Exclusive()) {
            Ready();var current=Leftovers();
            F.Require(current.Length>0 && current.SequenceEqual(expected,F.CI),"The file list changed. Check files again.");
            Switch(false,current);
        }
    }

    string LegacyRecord { get { return F.Join(Vault,"setup-pending.json"); } }
    bool NativeSetup {get{return F.Exists(LegacyRecord);}}
    void RecoverNativeSetup() {
        F.Require(!Exists && !F.Exists(SetupRecord),"Conflicting setup records. Back up the vault and review it first.");
        using(F.Lock(Vault,"setup.lock")) {
            var record=F.Load(LegacyRecord);
            F.Require(F.Str(record,"tool")=="Frontier setup 2.1" && F.Same(F.Str(record,"game"),Game),"Unrecognized 2.1 setup record.");
            var names=F.Names(F.Get(record,"items"));
            var tree=F.Get(record,"tree") as Map;
            F.Require(tree!=null && names.Length>0 && names.All(n=>tree.ContainsKey(F.Key(n))) &&
                tree.Keys.All(k=>names.Contains(F.Root(k),F.CI)),"Incomplete 2.1 recovery list.");
            ValidateItems(new Map(),names);
            string mods=F.Join(Vault,"Story Mods");F.Folder(mods);
            F.Require(F.Children(mods).All(p=>names.Contains(F.Leaf(p),F.CI)),"There are unrelated files in the recovery folder.");
            F.Require(F.Children(Vault).All(p=>new[]{"Story Mods","setup.lock","switch.lock","setup-pending.json"}.Contains(F.Leaf(p),F.CI)),"The incomplete vault has other files. Back it up first.");
            foreach(string n in names) {
                string src=F.Join(mods,n),dst=F.Join(Game,n);
                F.Require(F.Exists(src)!=F.Exists(dst),"An item is missing or duplicated. Recovery stopped.\n"+n);
                F.Inspect(F.Exists(src)?src:dst,dst);
            }
            VerifyMoves(tree,names.Where(n=>F.Exists(F.Join(mods,n))).ToArray(),mods);
            VerifyMoves(tree,names.Where(n=>F.Exists(F.Join(Game,n))).ToArray(),Game);
            Guard();
            foreach(string n in names)if(F.Exists(F.Join(mods,n)))F.Move(F.Join(mods,n),F.Join(Game,n));
            VerifyMoves(tree,names,Game);
        }
        Directory.Move(Vault,Vault+".recovered-"+F.Stamp);
    }
}
}
