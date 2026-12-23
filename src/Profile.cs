using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using F=Frontier.Files;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace Frontier {
internal class Review {
    internal Map Scan, Previous;
    internal string Revision;
    internal HashSet<string> Selected=new HashSet<string>(F.CI);
    public string[] Changes { get { return Previous==null ? new string[0] : F.Differences(Previous,Scan).ToArray(); } }
    public string[] Flags { get { return Profile.Flags(F.Without(Scan,Selected)); } }
}
internal sealed partial class Profile {
    public readonly string Game,Vault,FilePath,SetupRecord;
    internal Action Guard=Launch.Closed;
    internal Action<string,string> Start=Launch.Start;
    internal Action<string> Progress;
    internal Map Data;
    internal string Revision;
    public string Uri { get { return F.Str(Data,"uri"); } }
    public Map Base { get { return (Map)Data["base"]; } }
    public string Player { get { return F.Str(Data,"frontierPlayer","Default"); } }
    public bool Active { get { return F.Str(Data,"mode")=="story"; } }
    public string[] Tracked { get { return F.Names(Data["active"]); } }
    public bool Pending { get { return F.Get(Data,"pending")!=null; } }
    public bool Verified { get { return true.Equals(F.Get(Data,"reviewed")) && Flags(Base).Length==0 && !Exceptions; } }
    public int Wait { get { return (int)Math.Min(Int32.MaxValue,Math.Max(0,Math.Ceiling(Convert.ToDouble(Data["launch"])+120-F.Now))); } }
    public bool Exists { get { return F.Exists(FilePath); } }
    public bool InterruptedSetup { get { return F.Exists(SetupRecord)||NativeSetup; } }

    public Profile(string path) {
        F.Require(!String.IsNullOrWhiteSpace(path),"Choose your RDR2 installation first.");
        Game=path.TrimEnd('\\');
        Vault=Game+".StoryVault";
        FilePath=F.Join(Vault,"profile.json");
        SetupRecord=F.Join(Vault,"frontier-setup-v3.json");
        ValidatePaths();
    }
    void ValidatePaths() {
        F.Local(Game);
        using(F.Read(F.Join(Game,"RDR2.exe"))) {}
        F.Length(F.Join(Vault,"Players\\Default\\Story Mods\\.write-00000000000000000000000000000000"));
        string home=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        F.Require(!F.Inside(home,Game) && !F.Inside(home,Vault),"Move Frontier outside the game folder and its vault.");
        if(F.Exists(Vault)) {
            F.Folder(Vault);
        }
    }
    public static string Suggest(string name) {
        string k=F.Key(name);
        if(k.EndsWith("/startup.meta")||k=="startup.meta") return "Lobby configuration";
        if(Eligible(k)||k.Contains("horsemenu")||k.Contains("horse menu")||k.Contains("horse_menu")||k.Contains("horse-menu")||k.Contains("lobbymanager")||k.Contains("lobby manager")) return "Multiplayer tool";
        if(k=="imgui.ini") return "Shared UI settings";
        if(k=="lml"||k=="vfs.asi"||k=="vfs.log"||k=="lml.ini"||k.StartsWith("modmanager.")) return "Lenny’s Mod Loader";
        if(k.StartsWith("scripthookrdr")) return "ScriptHook";
        if(k.Contains("rampage")) return "Rampage";
        if(k.StartsWith("reshade")) return "ReShade";
        if(k=="scripts/nemesismod.dll"||k=="scripts/nemesismod.ini"||k=="scripts/nemesismod.log"||k=="nemesismod.ini")return "enRAGE / Nemesis";
        if(k=="newtonsoft.json.dll")return "Json.NET dependency";
        if(k=="nlog.dll")return "NLog dependency";
        if(k=="harlots.asi"||k=="harlots.ini"||k=="harlots.txt")return "Harlots";
        if(k=="unstrip.asi"||k=="unstrip.ini"||k=="unstrip - full nude.asi"||k=="unstrip - full nude.ini")return "Unstrip";
        if(k=="scripts"||k=="mods"||k=="enrage"||k=="rampagefiles") return "Mod folder";
        if(k.EndsWith(".asi")) return "ASI plug-in";
        if(new[]{"dinput8.dll","version.dll","dxgi.dll","d3d11.dll","d3d12.dll","winmm.dll","dsound.dll","xinput1_3.dll","vulkan-1.dll.local","enrage.dll","nemesismod.dll","asiloader.log","commandline.txt","modmanager","lenny mod loader","lennys simple trainer","nativetrainer.ini","lst.ini"}.Contains(k)) return "Possible add-on";
        return "";
    }
    public static string[] Flags(Map inventory) {
        return inventory.Keys.Where(Flagged).OrderBy(x=>x,F.CI).ToArray();
    }
    public Profile Load() {
        ValidatePaths();
        F.Require(!InterruptedSetup,"Recover the interrupted setup before opening this profile.");
        var json=F.ReadText(FilePath);
        var d=F.Parse(json);
        string version=Convert.ToString(F.Get(d,"version"));
        F.Require((version=="1"||version=="2"&&F.Str(d,"tool")=="Frontier") && F.Same(F.Str(d,"game"),Game),"This vault belongs to a different installation or version. The existing files were preserved.");
        var b=F.Get(d,"base") as Map;
        F.Require(b!=null && b.ContainsKey("rdr2.exe"),"This profile has no valid game file list.");
        foreach(var pair in b) {
            var v=pair.Value as object[];
            string kind=v==null||v.Length==0?"":v[0] as string;
            F.Require(pair.Key==F.Key(pair.Key) && pair.Key.Split('/').All(n=>F.Name(n)==n) &&
              (kind=="dir" && v.Length==1 || v.Length==3 && Convert.ToInt64(v[1])>=0 && (kind=="file" && Regex.IsMatch(v[2] as string??"","^[a-f0-9]{64}$") || kind=="archive" && pair.Key.EndsWith(".rpf") && Convert.ToInt64(v[2])>0)),
              "Unknown file record in the profile. The original was preserved.");
        }
        F.Require(((object[])b["rdr2.exe"])[0].ToString()=="file","Invalid RDR2.exe record.");
        F.Require(F.Get(d,"launch")!=null && Convert.ToDouble(d["launch"])>=0,"Invalid launch record.");
        Launch.Validate(F.Str(d,"uri"));
        var names=F.Names(F.Get(d,"active"));
        F.Require(F.Str(d,"mode")==(names.Length>0?"story":"parked"),"This profile's state and file list disagree. Restore a known good profile.");
        ValidateItems(b,names);
        if(F.Get(d,"pending")!=null) {
            var pending=d["pending"] as Map;
            F.Require(pending!=null && new[]{"story","parked"}.Contains(F.Str(pending,"target")),"Unknown recovery record.");
            var items=F.Names(F.Get(pending,"names"));
            ValidateItems(b,items);
            F.Require(items.Length>0 && !names.Except(items,F.CI).Any(),"Recovery record is incomplete.");
        }
        string player=F.Str(d,"frontierPlayer","Default");
        F.Require(!d.ContainsKey("frontierPlayer")||d["frontierPlayer"] is string,"Invalid player record.");
        ValidateCollection(player);
        Data=d; Revision=json;
        return this;
    }
    void ValidateItems(Map b,IEnumerable<string> names) {
        var seen=new HashSet<string>(F.CI);
        foreach(var name in names) {
            F.Mod(name);
            F.Require(seen.Add(name) && !b.ContainsKey(F.Key(name)),"Duplicate or protected Story item.\n"+name);
        }
    }
    void Save() {
        F.Require(Revision==F.ReadText(FilePath),"Another copy changed this profile. Refresh and try again.");
        F.Save(FilePath,Data);
        Revision=F.ReadText(FilePath);
    }
    void BackupProfile() {
        F.Save(F.Join(Vault,"previous-"+F.Stamp+".json"),Data,false);
    }
    internal void Ready(bool parked=true) {
        F.Require(Wait==0,"A launch was requested recently. Wait "+Wait+" seconds and close the game before switching.");
        F.Require(!Pending,"Use Recover mods on the Play page first.");
        if(parked) F.Require(!Active,"Park Story mods on the Play page first.");
        Guard();
    }
    internal IDisposable Exclusive(bool checkRevision=true) {
        Guard(); ValidatePaths();
        var file=F.Lock(Vault);
        try {
            string before=Revision;var prior=Data;
            Load();
            if(checkRevision&&before!=null&&before!=Revision) {
                Data=prior;Revision=before;
                throw new InvalidOperationException("This profile changed in another window. Refresh and review it before trying again.");
            }
            return file;
        } catch { file.Dispose(); throw; }
    }
    public Review InspectSetup() {
        Guard(); ValidatePaths();
        F.Require(!InterruptedSetup,"Recover the interrupted setup first.");
        if(Exists) { Load(); Ready(); }
        else F.Require(!F.Exists(Vault),"A vault already exists without a usable profile. Back it up and recover its profile before setting up again.");
        var review=new Review { Revision=Revision, Previous=Data==null?null:Expected(), Scan=F.Scan(Game,Progress) };
        foreach(string root in review.Scan.Keys.Where(k=>!k.Contains("/") && !F.Protected(k))) {
            if(Suggest(root)!="" && !Eligible(root) && root!="imgui.ini" && root!="startup.meta" && root!="commandline.txt" &&
                !F.External(root) && (review.Previous==null || !review.Previous.ContainsKey(root)))
                review.Selected.Add(root);
        }
        return review;
    }
    public void Commit(Review review,string uri,bool verified) {
        Guard(); ValidatePaths(); Launch.Validate(uri);
        F.Require(!InterruptedSetup && review!=null,"Review your installation first.");
        bool fresh=review.Revision==null;
        F.Require(!verified || review.Flags.Length==0,"Flagged files remain. Restore the original files or save a Story-only profile.");
        F.Require(uri!=Launch.Rockstar || File.Exists(F.Join(Game,"PlayRDR2.exe")),"PlayRDR2.exe was not found. Use Prepare only.");
        string[] names=F.Children(Game).Select(F.Leaf).Where(n=>review.Selected.Contains(n)).ToArray();
        F.Require(names.Length==review.Selected.Count,"The selection changed. Scan again.");
        Map baseline=F.Without(review.Scan,names);
        ValidateItems(baseline,names);
        F.Match(review.Scan,F.Scan(Game,Progress));
        string txn=Guid.NewGuid().ToString("N");
        if(fresh) {
            F.Require(!F.Exists(Vault),"This installation already has a vault. Reconnect instead.");
            // Publish a recoverable setup in a single rename before moving game files.
            foreach(string name in names) F.Inspect(F.Join(Game,name),F.Join(F.Join(Vault,"Story Mods"),name));
            Guard();
            string stage=Vault+".partial-"+txn;
            F.NewFolder(stage);
            F.NewFolder(F.Join(stage,"Story Mods"));
            F.Save(F.Join(stage,F.Leaf(SetupRecord)),new {game=Game,player="Default",names=names,txn=txn,before="",source=review.Scan},false);
            F.Move(stage,Vault);
        }
        using(F.Lock(Vault)) {
            if(fresh) {
                F.Require(!Exists && F.Str(F.Load(SetupRecord),"txn")==txn,"Setup changed while saving.");
                Data=new Map{{"game",Game},{"version",2},{"tool","Frontier"},{"active",new string[0]},{"pending",null},{"mode","parked"},{"launch",0}};
            } else {
                Load(); Ready();
                F.Require(Revision==review.Revision,"The profile changed. Scan again.");
                BackupProfile();
            }
            ValidateItems(baseline,Entries(false).Concat(Entries(true)).Concat(names));
            foreach(string name in names) F.Inspect(F.Join(Game,name),F.Join(Mods,name));
            Guard();
            var next=new Map(Data);
            next["uri"]=uri; next["reviewed"]=verified; next["base"]=baseline;
            if(fresh)next["frontierOnlineExceptions"]=new Map();
            else PreserveExceptions(next,baseline,names);
            next["frontierReview"]=txn;
            if(!fresh)F.Save(SetupRecord,new {game=Game, player=Player, names=names, txn=txn, before=F.Digest(FilePath), source=review.Scan},false);
            try {
                foreach(string name in names) F.Move(F.Join(Game,name),F.Join(Mods,name));
                F.Match(baseline,F.Scan(Game,Progress));
                VerifyMoves(review.Scan,names,Mods);
                Guard();
                if(!fresh)F.Require(Revision==F.ReadText(FilePath),"Profile changed while saving. Restore it before retrying.");
                F.Save(FilePath,next,!fresh);
            } catch(IOException error) {
                // A file locked by another program can fail a rename after the
                // initial checks. Recover immediately if the originals still match.
                if(error is Mismatch)throw;
                Guard();
                VerifyMoves(review.Scan,names.Where(n=>F.Exists(F.Join(Mods,n))).ToArray(),Mods);
                foreach(string name in names.Reverse())if(F.Exists(F.Join(Mods,name)))F.Move(F.Join(Mods,name),F.Join(Game,name));
                F.Match(review.Scan,F.Scan(Game,Progress));
                if(!fresh) File.Delete(SetupRecord);
                throw new IOException("Setup stopped. Selected files are back in the game. "+(fresh?"Reconnect to finish recovery. ":"")+error.Message,error);
            }
            File.Delete(SetupRecord);
            Load();
        }
    }
    void VerifyMoves(Map original,string[] names,string mods) {
        if(names.Length==0)return;
        var moved=new HashSet<string>(names,F.CI);
        var expected=original.Where(p=>moved.Contains(F.Root(p.Key))).ToDictionary(p=>p.Key,p=>p.Value);
        var others=F.Children(mods).Select(F.Leaf).Where(n=>!moved.Contains(n));
        F.Match(expected,F.Scan(mods,Progress,others,false));
    }
    public void RecoverSetup() {
        Guard(); ValidatePaths();
        if(NativeSetup){RecoverNativeSetup();return;}
        using(F.Lock(Vault)) {
            var record=F.Load(SetupRecord);
            F.Require(F.Same(F.Str(record,"game"),Game) && F.Str(record,"txn").Length==32 && F.Get(record,"source") is Map,"Invalid setup recovery record.");
            if(Exists && F.Str(F.Load(FilePath),"frontierReview")==F.Str(record,"txn")) {
                File.Delete(SetupRecord); Load(); return;
            }
            F.Require((Exists?F.Digest(FilePath):"")==F.Str(record,"before"),"This profile changed after setup was interrupted. Both copies have been kept.");
            string player=F.Str(record,"player"); ValidateCollection(player);
            var names=F.Names(F.Get(record,"names"));
            var source=(Map)record["source"];
            ValidateItems(F.Without(source,names),names);
            string mods=F.Join(Collection(player),"Story Mods");
            foreach(string n in names) {
                string a=F.Join(mods,n), b=F.Join(Game,n);
                F.Require(source.ContainsKey(F.Key(n)) && F.Exists(a)!=F.Exists(b),"Missing or duplicate file during recovery.\n"+n);
                F.Inspect(F.Exists(a)?a:b,b);
            }
            VerifyMoves(source,names.Where(n=>F.Exists(F.Join(mods,n))).ToArray(),mods);
            Guard();
            foreach(string n in names) if(F.Exists(F.Join(mods,n))) F.Move(F.Join(mods,n),F.Join(Game,n));
            F.Match(source,F.Scan(Game,Progress));
            if(!Exists) {
                F.Require(F.Children(mods).Length==0 && F.Children(Vault).All(p=>new[]{"Story Mods","switch.lock","frontier-setup-v3.json"}.Contains(F.Leaf(p),F.CI)),"Files restored. The unfinished vault contains other files. Back it up and move it aside.");
            }
            if(Exists)File.Delete(SetupRecord);
        }
        if(!Exists) {
            // Retain the interrupted setup folder instead of deleting anything.
            Directory.Move(Vault,Vault+".recovered-"+F.Stamp);
        }
    }
    string[] Sidecars() {
        return F.Children(Game).Where(p=>!Base.ContainsKey(F.Key(F.Leaf(p))) && !HasException(F.Key(F.Leaf(p))) && !F.Same(F.Leaf(p),"imgui.ini") &&
            (new[]{".log",".ini"}.Contains(Path.GetExtension(p),F.CI)||MatchingText(F.Leaf(p),Tracked)) && !F.DirectoryAt(p)).Select(F.Leaf).Except(Tracked,F.CI).ToArray();
    }
    void Switch(bool story,string[] names,bool recovery=false) {
        ValidateItems(Base,names);
        string from=story?Mods:Game, to=story?Game:Mods;
        F.Folder(from); F.Folder(to);
        foreach(string name in names) {
            string a=F.Join(from,name),b=F.Join(to,name);
            F.Require(F.Exists(a)!=F.Exists(b) && (recovery || !F.Exists(b)),"An item is missing or exists in both locations. Back up both folders and resolve it first.\n"+name);
            F.Inspect(F.Exists(a)?a:b,b);
        }
        Guard();
        Data["pending"]=new Map{{"target",story?"story":"parked"},{"names",names}};
        Save();
        foreach(string n in names) {
            string src=F.Join(from,n),dst=F.Join(to,n);
            if(F.Exists(src)) F.Move(src,dst);
            F.Require(F.Exists(dst) && !F.Exists(src),"File changed during the switch. Recover mods before continuing.\n"+n);
        }
        Data["mode"]=story?"story":"parked";
        Data["active"]=story?names:new string[0]; Data["pending"]=null; Save();
    }
    // A legacy Story profile may contain an ImGui layout. Permit only the
    // narrow window-position format that the previous switcher recognized.
    static bool IsLayout(string file) {
        try {
            bool window=false, layout=false;
            foreach(string line in F.ReadText(file,65536).Split(new[]{"\r\n","\n","\r"},StringSplitOptions.RemoveEmptyEntries)) {
                if(String.IsNullOrWhiteSpace(line))continue;
                if(Regex.IsMatch(line,@"^\[Window\]\[[^\[\]\x00-\x1f]{1,256}\]$")) window=true;
                else if(window && Regex.IsMatch(line,@"^((Pos|Size)=-?[0-9]{1,6},-?[0-9]{1,6}|Collapsed=[01])$")) layout=true;
                else return false;
            }
            return window && layout;
        } catch {return false;}
    }
    void CompareForLaunch(bool story) {
        var scan=F.Scan(Game,Progress,Active?Tracked.Concat(Sidecars()):null);
        var expected=Expected();
        NormalizeSessionFiles(scan,expected,story);
        F.Match(expected,scan);
    }
    public string[] Check() {
        using(Exclusive()) {
            Ready(false);
            foreach(string n in Tracked) F.Inspect(F.Join(Game,n),F.Join(Mods,n));
            var scan=F.Scan(Game,Progress,Active?Tracked.Concat(Sidecars()):null);
            return Differences(scan,Active);
        }
    }
    public void Run(string action) {
        F.Require(new[]{"park","story","online"}.Contains(action),"Unknown launch option.");
        using(Exclusive()) {
            F.Require(Wait==0,"Wait for the last launch to finish and exit RDR2.");
            if(Pending) {
                F.Require(action=="park","Recover the interrupted switch before launching.");
                Switch(false,F.Names(((Map)Data["pending"])["names"]),true);
                return;
            }
            Ready(false);
            bool story=action=="story";
            if(action=="online") F.Require(OnlineAvailable,"Online is locked. Review your installation and exception list in Settings.");
            if(!story && Active) Switch(false,Tracked.Concat(Sidecars()).ToArray());
            if(action=="park") return;
            if(Uri==Launch.Rockstar) using(F.Read(F.Join(Game,"PlayRDR2.exe"))) {}
            if(story && !Active) {
                var names=Entries(false);
                if(names.Length>0) {
                    CompareForLaunch(true);
                    Switch(true,names);
                }
            }
            if(Active) {
                F.Require(Entries(false).Length==0,"New files in storage. Park your current collection first.");
                foreach(string n in Tracked) F.Inspect(F.Join(Game,n),F.Join(Mods,n));
            }
            CompareForLaunch(story);
            Guard();
            if(Uri==Launch.Manual) return;
            Data["launch"]=F.Now; Save();
            try { Start(Uri,Game); }
            catch(Exception e) {
                Data["launch"]=0; Save();
                throw new IOException("The store could not start. Review your store in Settings or select Prepare only. Check the current mod status.\n"+e.Message);
            }
        }
    }
    public void ChangeStore(string uri) {
        using(Exclusive()) {
            Ready(); Launch.Validate(uri);
            if(uri==Launch.Rockstar) using(F.Read(F.Join(Game,"PlayRDR2.exe"))) {}
            Data["uri"]=uri; Save();
        }
    }
}
}
