using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using F=Frontier.Files;
using D=Frontier.Design;

namespace Frontier {
internal sealed partial class Shell {
    readonly List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
    volatile bool filesDirty;
    void StopWatching() {
        foreach(var watch in watchers)watch.Dispose();
        watchers.Clear();filesDirty=false;
    }
    void StartWatching() {
        foreach(var dir in new[]{profile.Game,profile.Vault}) {
            try {
                var watcher=new FileSystemWatcher(dir);
                watcher.IncludeSubdirectories=true;
                watcher.NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.DirectoryName|NotifyFilters.FileName|NotifyFilters.Size;
                watcher.Changed+=(s,e)=>{if(!F.Same(e.Name,"switch.lock"))filesDirty=true;};
                watcher.Created+=(s,e)=>filesDirty=true;
                watcher.Deleted+=(s,e)=>filesDirty=true;
                watcher.Renamed+=(s,e)=>filesDirty=true;
                watcher.Error+=(s,e)=>filesDirty=true;
                watchers.Add(watcher);watcher.EnableRaisingEvents=true;
            } catch(IOException) {StopWatching();return;}
              catch(UnauthorizedAccessException) {StopWatching();return;}
        }
    }
    void Details() {
        string info="Game folder\n"+profile.Game+"\n\nStory storage\n"+profile.Mods+"\n\n"+
            "Profile version "+profile.Data["version"]+"   ·   "+profile.Player+"   ·   "+Launch.Display(profile.Uri)+
            "\n"+profile.Base.Count+" recorded paths   ·   "+Profile.Flags(profile.Base).Length+" flagged"+
            (profile.Legacy?"\n\nFrontier reads your existing profile. External switcher scripts are never executed.":"")+
            "\n\nThe file check compares your installation with your own record. Large RPF archives use size and modification time. Other files use SHA-256. Epic metadata is skipped.";
        Popup("Profile details",info,"Done",null,null,"","info");
    }
    void ReviewLeftovers() {
        var files=profile.Leftovers();
        if(files.Length==0){Navigate("Play");return;}
        var list=new ListBox{ItemsSource=files,MaxHeight=150};
        Popup("Park leftover files?","These extra text files share a name with a parked ASI mod. Confirm they belong to your mods before moving them to Story Mods. This keeps the current baseline and Online approvals. No game will launch.",
            "Park files",()=>Work("Parking leftover files",()=>profile.ParkLeftovers(files),()=>{
                changes=null;Navigate("Play");Check();
            }),list,"Cancel","park");
    }

    static void ListPaths(string path,string prefix,Dictionary<string,string> found,int depth) {
        F.Require(depth<=48&&found.Count<100000,"File list is too large.");
        foreach(string p in F.Children(path)) {
            string name=F.Leaf(p);if(depth==0&&F.Same(name,".egstore"))continue;
            string rel=prefix+name;
            bool dir=F.DirectoryAt(p);
            F.Require(found.Count<100000,"File list is too large.");
            found.Add(F.Key(rel),rel);
            if(dir)ListPaths(p,rel+"/",found,depth+1);
        }
    }
    void LoadLibrary(List<ReviewRow> items,bool expand) {
        var labels=profile.Labels();
        items.Clear();
        var seen=new HashSet<string>(F.CI);
        foreach(string state in new[]{"Active","Enabled","Disabled"}) {
            string[] names=state=="Active"?profile.Tracked:profile.Entries(state=="Disabled");
            foreach(string name in names) {
                string key=F.Key(name);
                string label=F.Str(labels,key,Profile.Recognize(key));
                items.Add(new ReviewRow{Name=name,Note=label==""?"Unknown":label,State=state,Movable=true,Color=state=="Disabled"?D.Muted:state=="Active"?D.Accent:D.Green});
                if(state=="Active")seen.Add(key);
                if(!expand)continue;
                string root=state=="Active"?profile.Game:state=="Disabled"?profile.Disabled:profile.Mods;
                string start=F.Join(root,name);
                if(!F.Exists(start)||!F.DirectoryAt(start))continue;
                var contents=new Dictionary<string,string>();
                ListPaths(start,name+"/",contents,1);
                foreach(var child in contents) {
                    string text=F.Str(labels,child.Key,Profile.Recognize(child.Key));
                    items.Add(new ReviewRow{Name=child.Value,Note=text==""?"Unknown":text,State=state,Color=D.Muted});
                }
            }
        }
        var paths=new Dictionary<string,string>();
        ListPaths(profile.Game,"",paths,0);
        var differences=new Dictionary<string,string>();
        if(changes!=null)foreach(string diff in changes){
            int split=diff.IndexOf("    ",StringComparison.Ordinal);
            if(split>0)differences[diff.Substring(split+4)]=diff.Substring(0,split);
        }
        var expected=profile.Expected();
        foreach(string key in paths.Keys.Union(expected.Keys).OrderBy(k=>k,F.CI)) {
            if(seen.Contains(F.Root(key)))continue;
            string path; bool exists=paths.TryGetValue(key,out path);
            bool recorded=expected.ContainsKey(key);
            string state;
            if(!differences.TryGetValue(key,out state)){
                if(key==Profile.Lobby && profile.Approved(key))state="Optional";
                else if(!exists)state="Missing";
                else if(!recorded)state=changes==null?"Added":"Shared";
                else if(profile.Approved(key))state="Approved";
                else if(Profile.Flagged(key))state="Flagged";
                else state="Recorded";
            }
            bool changed=state=="Missing"||state=="Changed"||state=="Added";
            var label=F.Str(labels,key,Profile.Recognize(key));
            if(label=="")label=recorded&&!Profile.Flagged(key)&&F.Protected(F.Root(key))?"Game file":"Unknown";
            items.Add(new ReviewRow{Name=path??key,Note=label,State=state,Color=changed||state=="Flagged"?D.Accent:state=="Approved"?D.Green:D.Muted});
        }
    }
}
}
