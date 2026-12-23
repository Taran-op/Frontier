using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using F=Frontier.Files;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace Frontier {
internal sealed partial class Profile {
    string PlayersPath { get { return F.Join(Vault,"Players"); } }
    string BackupPath { get { return F.Join(Vault,"Backups"); } }
    string LabelPath { get { return F.Join(Vault,"catalog-v2.json"); } }
    string OldLabels { get { return F.Join(Vault,"frontier-labels-v3.json"); } }
    public string Mods { get { return F.Join(Collection(Player),"Story Mods"); } }
    public string Disabled { get { return F.Join(Collection(Player),"Disabled"); } }
    static string PlayerName(string name) {
        F.Require(name!=null && name.Length<=32 && name==name.Trim() && !name.StartsWith(".") && !F.Same(name,"Default"),"Use a new name of 1–32 characters. Default is reserved.");
        return F.Name(name);
    }
    string Collection(string name) {
        return F.Same(name,"Default")?Vault:F.Join(PlayersPath,PlayerName(name));
    }
    void ValidateCollection(string name) {
        if(!F.Same(name,"Default")) F.Folder(PlayersPath);
        string folder=Collection(name);
        F.Folder(folder); F.Folder(F.Join(folder,"Story Mods"));
        if(F.Exists(F.Join(folder,"Disabled"))) F.Folder(F.Join(folder,"Disabled"));
    }
    public string[] Entries(bool disabled) {
        ValidateCollection(Player);
        if(disabled && !F.Exists(Disabled)) return new string[0];
        return F.Children(disabled?Disabled:Mods).Select(F.Leaf).ToArray();
    }
    public string[] Players() {
        var list=new List<string>{"Default"};
        if(F.Exists(PlayersPath)) foreach(string p in F.Children(PlayersPath)) {
            if(!F.Leaf(p).StartsWith(".") && F.DirectoryAt(p) && Directory.Exists(F.Join(p,"Story Mods"))) list.Add(F.Leaf(p));
        }
        return list.ToArray();
    }
    public string[] Backups() {
        if(!F.Exists(BackupPath)) return new string[0];
        return F.Children(BackupPath).Where(p=>(F.Leaf(p).StartsWith("Frontier-")||F.Leaf(p).StartsWith("Backup-")) && F.DirectoryAt(p) && File.Exists(F.Join(p,"manifest.json"))).Select(F.Leaf).OrderByDescending(n=>Directory.GetLastWriteTimeUtc(F.Join(BackupPath,n))).ToArray();
    }
    public void Toggle(string name,bool enable) {
        using(Exclusive()) {
            Ready(); ValidateItems(Base,new[]{name});
            string src=F.Join(enable?Disabled:Mods,name);
            string dst=F.Join(enable?Mods:Disabled,name);
            F.Require(!F.Exists(F.Join(Game,name)),"An item with this name is already in the game folder.");
            if(!F.Exists(Disabled)) F.NewFolder(Disabled);
            F.Inspect(src,dst); Guard();
            F.Move(src,dst);
        }
    }
    public Map Labels() {
        return F.Exists(LabelPath)?ReadLabels(LabelPath):F.Exists(OldLabels)?ReadLabels(OldLabels):new Map();
    }
    static Map ReadLabels(string path) {
        var map=F.Load(path);
        foreach(var pair in map) {
            var label=pair.Value as string;
            F.Require(pair.Key==F.Key(pair.Key)&&pair.Key.Split('/').All(n=>F.Name(n)==n)&&label!=null&&label.Length<=64&&!label.Any(Char.IsControl),
                "Invalid entry in the label catalog. The file was preserved.");
        }
        return map;
    }
    public void Label(string name,string label) {
        using(Exclusive()) {
            Ready();
            name=F.Key(name);
            F.Require(name.Split('/').All(n=>F.Name(n)==n),"Invalid label path.");
            var root=F.Root(name);
            F.Require(Base.ContainsKey(name)||Entries(false).Concat(Entries(true)).Contains(root,F.CI)||F.Exists(F.Join(Game,root)),"Refresh this collection first.");
            F.Require(label.Length<=64 && !label.Any(Char.IsControl),"Use a single line of up to 64 characters.");
            Map labels=Labels();
            if(String.IsNullOrWhiteSpace(label)) labels.Remove(F.Key(name));
            else labels[F.Key(name)]=label.Trim();
            F.Save(LabelPath,labels);
        }
    }
    public void SelectPlayer(string name) {
        using(Exclusive()) {
            Ready(); ValidateCollection(name);
            Data["frontierPlayer"]=name; Save();
        }
    }
    static void CopyTree(string src,string dst,int depth=0) {
        F.Require(depth<=48,"Backup contains too many nested folders.");
        F.Length(dst);
        if(F.DirectoryAt(src)) {
            F.NewFolder(dst);
            foreach(var p in F.Children(src)) CopyTree(p,F.Join(dst,F.Leaf(p)),depth+1);
        } else {
            using(var input=F.Read(src))
            using(var output=new FileStream(dst,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                input.CopyTo(output); output.Flush(true);
            }
        }
    }
    // The native manifest stores case-preserving relative names and SHA-256
    // values. Never use a manifest key as a destination path.
    Map Contents(string folder,string prefix="",int depth=0) {
        F.Require(depth<48,"Backup nested too deeply.");
        var result=new Map();
        foreach(string path in F.Children(folder)) {
            string rel=prefix+F.Leaf(path);
            if(depth==0 && F.Same(rel,"manifest.json"))continue;
            if(depth==0)F.Require(new[]{"Story Mods","Disabled","profile.json","catalog-v2.json"}.Contains(rel,F.CI),"Unexpected file in backup.\n"+rel);
            if(Progress!=null)Progress(rel);
            if(F.DirectoryAt(path)) {
                result.Add(rel,"dir");
                foreach(var entry in Contents(path,rel+"/",depth+1))result.Add(entry.Key,entry.Value);
            } else result.Add(rel,F.Digest(path));
        }
        return result;
    }
    public void Backup() {
        using(Exclusive()) {
            Ready(); ValidateItems(Base,Entries(false).Concat(Entries(true)));
            if(!F.Exists(BackupPath)) F.NewFolder(BackupPath);
            F.Folder(BackupPath);
            var stage=F.Join(BackupPath,".partial-"+F.Stamp);
            F.NewFolder(stage);
            var manifest=new Map{{"format",1},{"game",Game},{"player",Player},{"created",F.Now}};
            foreach(string folder in new[]{Mods,Disabled}) {
                var dst=F.Join(stage,F.Leaf(folder));
                var index=new Map();
                if(F.Exists(folder)) {
                    index=F.Scan(folder,Progress,null,false,true);
                    CopyTree(folder,dst);
                    F.Match(index,F.Scan(dst,Progress,null,false,true));
                    F.Match(index,F.Scan(folder,Progress,null,false,true));
                }
            }
            F.Save(F.Join(stage,"profile.json"),Data,false);
            if(F.Exists(LabelPath)||F.Exists(OldLabels))F.Save(F.Join(stage,"catalog-v2.json"),Labels(),false);
            manifest["contents"]=Contents(stage);
            F.Save(F.Join(stage,"manifest.json"),manifest,false);
            F.Match((Map)manifest["contents"],Contents(stage));
            Guard();
            string dest=F.Join(BackupPath,"Backup-"+manifest["created"]);
            if(F.Exists(dest))dest+="-"+Guid.NewGuid().ToString("N").Substring(0,8);
            F.Move(stage,dest);
        }
    }
    public void CreatePlayer(string name,string backup=null) {
        using(Exclusive()) {
            Ready(); PlayerName(name);
            if(!F.Exists(PlayersPath)) F.NewFolder(PlayersPath);
            F.Folder(PlayersPath);
            var dst=Collection(name);
            F.Require(!F.Exists(dst),"That player already exists. Choose a different name.");
            string stage=F.Join(PlayersPath,".partial-"+F.Stamp);
            F.NewFolder(stage);
            Map recoverLabels=null;
            if(backup==null) {
                F.NewFolder(F.Join(stage,"Story Mods")); F.NewFolder(F.Join(stage,"Disabled"));
            } else {
                F.Folder(BackupPath);
                var src=F.Join(BackupPath,F.Name(backup));
                F.Folder(src);
                var manifest=F.Load(F.Join(src,"manifest.json"));
                bool native=Convert.ToString(F.Get(manifest,"format"))=="1";
                F.Require((native||F.Str(manifest,"format")=="frontier-3") && F.Same(F.Str(manifest,"game"),Game),"This backup belongs to a different installation or version.");
                if(native) {
                    var contents=F.Get(manifest,"contents") as Map;
                    F.Require(contents!=null && contents.ContainsKey("Story Mods") && contents.ContainsKey("profile.json"),"Incomplete backup manifest.");
                    F.Match(contents,Contents(src));
                }
                foreach(string key in new[]{"Story Mods","Disabled"}) {
                    var original=F.Join(src,key);
                    var copy=F.Join(stage,key);
                    if(native&&key=="Disabled"&&!F.Exists(original)){F.NewFolder(copy);continue;}
                    var index=native?F.Scan(original,Progress,null,false,true):F.Get(manifest,key) as Map;
                    F.Require(index!=null,"Incomplete backup manifest.");
                    F.Match(index,F.Scan(original,Progress,null,false,true));
                    CopyTree(original,copy);
                    F.Match(index,F.Scan(copy,Progress,null,false,true));
                }
                if(native)F.Match((Map)manifest["contents"],Contents(src));
                string catalog=F.Join(src,native?"catalog-v2.json":"saved-labels.json");
                if(F.Exists(catalog)){
                    var saved=ReadLabels(catalog);
                    F.Save(F.Join(stage,"saved-catalog.json"),saved,false);
                    if(!F.Exists(LabelPath)&&!F.Exists(OldLabels))recoverLabels=saved;
                }
                string savedProfile=F.Join(src,native?"profile.json":"saved-profile.json");
                if(F.Exists(savedProfile))CopyTree(savedProfile,F.Join(stage,"saved-profile.json"));
                ValidateItems(Base,new[]{"Story Mods","Disabled"}.SelectMany(k=>F.Children(F.Join(stage,k))).Select(F.Leaf));
            }
            Guard();
            F.Move(stage,dst);
            if(recoverLabels!=null)F.Save(LabelPath,recoverLabels,false);
            Data["frontierPlayer"]=name; Save();
        }
    }
}
}
