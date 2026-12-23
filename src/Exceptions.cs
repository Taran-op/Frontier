using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using F=Frontier.Files;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace Frontier {
internal sealed class ExceptionReview {
    public string Key,Revision;
    public object[] Fingerprint;
    public bool Replacing;
    public string Hash {get{return (string)Fingerprint[2];}}
}
internal sealed partial class Profile {
    // Leave 2.1.2's baseline-bound records readable by that version. Additional
    // rules have their own map so a new file never becomes a stock game file.
    const string NativeRules="frontierOnlineExceptions",FileRules="frontierFileExceptions";
    static readonly Map EmptyRules=new Map();
    Map Native {get{return F.Get(Data,NativeRules) as Map??EmptyRules;}}
    Map Personal {get{return F.Get(Data,FileRules) as Map??EmptyRules;}}
    bool ValidRuleMaps {
        get {return new[]{NativeRules,FileRules}.All(k=>F.Get(Data,k)==null||F.Get(Data,k) is Map);}
    }
    public bool Exceptions { get {return !ValidRuleMaps||Native.Count!=0||Personal.Count!=0;} }
    public string[] ExceptionKeys {
        get {return Native.Keys.Union(Personal.Keys).OrderBy(k=>k,F.CI).ToArray();}
    }
    public bool HasException(string key) {return Native.ContainsKey(key)||Personal.ContainsKey(key);}
    public object ExceptionValue(string key) {return Personal.ContainsKey(key)?Personal[key]:F.Get(Native,key);}
    static bool StandardKey(string key) {
        if(String.IsNullOrEmpty(key)||key.Length>=245||key!=F.Key(key))return false;
        try {return key.Split('/').All(n=>F.Name(n)==n);}
        catch(InvalidOperationException){return false;}
    }
    public static bool CanApprove(string key) {
        if(!StandardKey(key))return false;
        string root=F.Root(key),leaf=key.Split('/').Last();
        if(root==".egstore"||root=="12on7"||root=="redistributables"||
           root=="common"||root=="update"||F.External(leaf))return false;
        if(F.Protected(leaf)&&!(Eligible(key)&&!key.Contains("/")&&key.EndsWith(".exe")))return false;
        if(key.Contains("/")&&F.Protected(root)&&root!="x64")return false;
        return true;
    }
    static bool RegularPin(object value) {
        var fp=value as object[];
        long bytes;
        return fp!=null && fp.Length==3 && "file".Equals(fp[0]) &&
            Int64.TryParse(Convert.ToString(fp[1]),out bytes) && bytes>=0 &&
            Regex.IsMatch(fp[2] as string??"",@"\A[a-f0-9]{64}\z",RegexOptions.CultureInvariant);
    }
    static bool SamePin(object a,object b) {return F.Stringify(a)==F.Stringify(b);}
    public bool Approved(string key) {
        object pin;
        if(Personal.TryGetValue(key,out pin)) {
            if(Native.ContainsKey(key)||!CanApprove(key)||!RegularPin(pin))return false;
            if(Base.ContainsKey(key)&&!IsFile(Base,key))return false;
            foreach(string parent in Parents(key))if(Base.ContainsKey(parent)&&!IsDirectory(Base,parent))return false;
            return true;
        }
        return Native.TryGetValue(key,out pin)&&StandardKey(key)&&Eligible(key)&&Base.ContainsKey(key)&&
               (IsFile(Base,key)||key!=Lobby&&IsDirectory(Base,key))&&SamePin(pin,Base[key]);
    }
    static bool IsDirectory(Map tree,string key) {
        var entry=F.Get(tree,key) as object[];
        return entry!=null && entry.Length==1 && "dir".Equals(entry[0]);
    }
    static IEnumerable<string> Parents(string key) {
        for(int i=key.IndexOf('/');i>=0;i=key.IndexOf('/',i+1))yield return key.Substring(0,i);
    }
    // A directory is structural. Without an existing native directory approval,
    // every contained file in a flagged mod folder needs an individual decision.
    public string[] RequiredFiles() {
        var files=new HashSet<string>(F.CI);
        foreach(string key in Flags(Base)) {
            if(!IsDirectory(Base,key)||Approved(key)){files.Add(key);continue;}
            string prefix=key+"/";
            foreach(string child in Base.Keys.Where(k=>k.StartsWith(prefix,StringComparison.Ordinal)&&!IsDirectory(Base,k)))files.Add(child);
        }
        return files.OrderBy(k=>k,F.CI).ToArray();
    }
    public bool CustomOnline {
        get {
            return ValidRuleMaps&&Exceptions&&ExceptionKeys.All(Approved)&&RequiredFiles().All(Approved);
        }
    }
    // Overlay only the exact reviewed files and the directories needed to reach
    // them. A new sibling, changed hash or missing file still fails comparison.
    public Map Expected() {
        var expected=new Map(Base);
        foreach(var pair in Personal) {
            if(!Approved(pair.Key))continue;
            foreach(string parent in Parents(pair.Key))if(!expected.ContainsKey(parent))expected.Add(parent,new object[]{"dir"});
            expected[pair.Key]=pair.Value;
        }
        return expected;
    }
    public string[] Differences(Map inventory,bool story=false) {
        var now=new Map(inventory);
        var expected=Expected();
        if(!Legacy||Exceptions||story) NormalizeSessionFiles(now,expected,story);
        return F.Differences(expected,now).ToArray();
    }
    public Map ReadExceptionInventory() {
        using(Exclusive(false)) {
            Ready();
            return F.Scan(Game,Progress);
        }
    }
    public string RelativeGameFile(string file) {
        F.Require(!String.IsNullOrEmpty(file)&&file.StartsWith(Game+"\\",StringComparison.OrdinalIgnoreCase)&&
            F.Same(file,Path.GetFullPath(file)),"Choose a file inside this RDR2 installation.");
        var key=F.Key(file.Substring(Game.Length+1));
        F.Require(StandardKey(key),"Choose one regular game-folder file.");
        return key;
    }
    object[] InspectExceptionFile(string key) {
        F.Require(CanApprove(key),"Choose an add-on file inside this installation. Core game components, archives and external scripts cannot be approved.");
        F.Require(!Base.ContainsKey(key)||IsFile(Base,key),"A folder or archive cannot become a file exception.");
        foreach(string parent in Parents(key)) {
            F.Require(!Base.ContainsKey(parent)||IsDirectory(Base,parent),"An original file blocks this path.");
            F.Folder(F.Join(Game,parent.Replace('/','\\')));
        }
        string path=F.Join(Game,key.Replace('/','\\'));
        F.Require(F.Exists(path)&&!F.DirectoryAt(path),"Choose an existing file. Folder-wide exceptions are unavailable.");
        return F.Fingerprint(path,true);
    }
    public ExceptionReview PreviewException(string key) {
        using(Exclusive()) {
            Ready();
            F.Require(ValidRuleMaps,"The exception list is unreadable. Restore a valid profile first.");
            var fp=InspectExceptionFile(key);
            F.Require(!Approved(key)||key!=Lobby&&!SamePin(ExceptionValue(key),fp),"This file is already approved. Your other exceptions are unchanged.");
            return new ExceptionReview{Key=key,Revision=Revision,Fingerprint=fp,Replacing=HasException(key)};
        }
    }
    public void ApproveFile(ExceptionReview review) {
        using(Exclusive()) {
            Ready();
            F.Require(review!=null&&review.Revision==Revision&&review.Replacing==HasException(review.Key),
                "The profile changed. Review this exception again.");
            string key=review.Key;
            var fp=InspectExceptionFile(key);
            F.Require(SamePin(review.Fingerprint,fp),"The file changed since you reviewed it. Check it again before approving.");
            SaveException(key,fp);
        }
    }
    public void RemoveException(string key) {
        using(Exclusive()) {
            Ready();
            F.Require(HasException(key),"This exception is no longer saved. Refresh the list.");
            SaveException(key,null);
        }
    }
    void SaveException(string key,object[] fp) {
        F.Require(ValidRuleMaps,"The exception list is unreadable. Restore a valid profile first.");
        var native=new Map(Native);
        var personal=new Map(Personal);
        native.Remove(key);personal.Remove(key);
        if(fp!=null) {
            if(Eligible(key)&&IsFile(Base,key)&&(key==Lobby||SamePin(Base[key],fp)))native[key]=Base[key];
            else personal[key]=fp;
        }
        Guard();
        F.Save(F.Join(Vault,(fp==null?"before-revoke-":"before-allow-")+F.Stamp+".json"),Data,false);
        Guard();
        var previous=Data;
        Data=new Map(previous);
        if(previous.ContainsKey(NativeRules)||native.Count!=0)Data[NativeRules]=native;
        if(personal.Count!=0)Data[FileRules]=personal;else Data.Remove(FileRules);
        try {Save();} catch {Data=previous;throw;}
    }
    // An installation review must not bless a changed exception or fold an
    // added file into the baseline. Only deliberately parked items lose a rule.
    void PreserveExceptions(Map next,Map disk,string[] parked) {
        F.Require(ValidRuleMaps,"This profile has an unreadable exception list. Restore a valid profile before reviewing files.");
        var record=new Map(disk);
        var excluded=new HashSet<string>(parked,F.CI);
        foreach(string property in new[]{NativeRules,FileRules}) {
            var rules=F.Get(Data,property) as Map;
            if(rules==null)continue;
            var kept=new Map(rules);
            foreach(string key in rules.Keys) {
                if(excluded.Contains(F.Root(key))){kept.Remove(key);continue;}
                if(!StandardKey(key))continue;
                if(Base.ContainsKey(key))record[key]=Base[key];
                else record.Remove(key);
            }
            next[property]=kept;
        }
        foreach(string parent in Personal.Keys.SelectMany(Parents).Distinct().OrderByDescending(s=>s.Length)) {
            if(!Base.ContainsKey(parent)&&IsDirectory(record,parent)&&
                !record.Keys.Any(k=>k.StartsWith(parent+"/",StringComparison.Ordinal)))record.Remove(parent);
        }
        next["base"]=record;
    }
}
}
