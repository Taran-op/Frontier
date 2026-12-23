using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using F=Frontier.Files;
namespace Frontier {
internal sealed class Candidate {
    public string Folder, Uri;
    public Candidate(string folder,string uri) {Folder=folder;Uri=uri;}
}
internal static class Launch {
    internal const string Steam="steam://run/1174180", Manual="manual", Rockstar="rockstar", Epic="com.epicgames.launcher://apps/";
    public static string Display(string uri) {
        if(uri==Steam) return "Steam";
        if(uri==Rockstar) return "Rockstar Games";
        if(uri==Manual) return "Prepare only";
        if(IsEpic(uri)) return "Epic Games";
        return "Choose a store";
    }
    public static bool IsEpic(string uri) {
        return uri!=null && Regex.IsMatch(uri,@"\Acom\.epicgames\.launcher://apps/[A-Za-z0-9_:%.\-]+/?\?(?:(?:silent=(?:true|false)&)?action=launch(?:&silent=(?:true|false))?)\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)
            && !Regex.IsMatch(uri,@"%(?!3[aA])");
    }
    public static string Shortcut(string path) {
        F.Require(F.Same(Path.GetExtension(path),".url"),"Choose an Epic desktop shortcut ending in .url.");
        var urls=F.ReadText(path,65536).Split('\n').Where(l=>l.StartsWith("URL=",StringComparison.OrdinalIgnoreCase)).Select(l=>l.Substring(4).Trim()).ToArray();
        F.Require(urls.Length==1 && IsEpic(urls[0]),"Choose the RDR2 desktop shortcut created by Epic Games. You can also use Prepare only.");
        return urls[0];
    }
    public static void Validate(string uri) {
        F.Require(uri==Steam || uri==Rockstar || uri==Manual || IsEpic(uri),"Select a supported store or use Prepare only.");
    }
    static readonly HashSet<string> GameProcesses=new HashSet<string>(new[]{"RDR2","PlayRDR2","RDR2_BE","RDR2Launcher"},F.CI);
    public static bool GameRunning() {
        var processes=Process.GetProcesses();
        try {
            F.Require(processes.Length>0,"Could not check for a running game. Try again.");
            foreach(var p in processes) {
                try { if(GameProcesses.Contains(p.ProcessName))return true; }
                catch(InvalidOperationException) { /* The process already exited. */ }
            }
            return false;
        } finally {foreach(var p in processes)p.Dispose();}
    }
    public static void Closed() {
        F.Require(!GameRunning(),"Close Red Dead Redemption 2 completely and wait for the store to finish before switching.");
    }
    public static void Start(string uri,string game) {
        Validate(uri);
        if(uri==Manual) return;
        string target=uri;
        if(uri==Rockstar) {
            target=F.Join(game,"PlayRDR2.exe");
            using(F.Read(target)) {}
        }
        Process.Start(new ProcessStartInfo(target) { UseShellExecute=uri!=Rockstar,WorkingDirectory=game });
    }
    public static string SettingsFolder { get { return F.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FrontierRDR2"); } }
    public static string SettingsFile { get { return F.Join(SettingsFolder,"frontier-v3.json"); } }
    public static void Remember(string game) {
        Directory.CreateDirectory(SettingsFolder);
        F.Local(SettingsFolder);
        F.Save(SettingsFile,new {game=game});
    }
    public static string Remembered() {
        return File.Exists(SettingsFile)?F.Str(F.Load(SettingsFile),"game"):"";
    }
    public static string Resolve(string path) {
        if(F.Same(F.Leaf(path),"installation.json")) return F.Str(F.Load(path),"game");
        F.Require(F.Same(F.Leaf(path),"RDR2.exe"),"Choose RDR2.exe or your switcher's installation.json.");
        return Path.GetDirectoryName(path);
    }
    static void Attempt(Action work) { try { work(); } catch(Exception) { /* An optional store or manifest may be unavailable. */ } }
    public static List<Candidate> Find() {
        var options=new List<Candidate>();
        Action<string,string> add=(folder,uri)=>Attempt(()=>{
            if(String.IsNullOrWhiteSpace(folder)) return;
            folder=folder.TrimEnd('\\','/');
            if(!Regex.IsMatch(folder,@"^[a-zA-Z]:\\") || options.Any(c=>F.Same(c.Folder,folder))) return;
            F.Local(folder);
            if(!File.Exists(F.Join(folder,"RDR2.exe"))) return;
            string file=folder+".StoryVault\\profile.json";
            if(Directory.Exists(folder+".StoryVault")) {
                F.Folder(folder+".StoryVault");
                if(File.Exists(file)) Attempt(()=>uri=F.Str(F.Load(file),"uri",uri));
            }
            options.Add(new Candidate(folder,uri));
        });
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        foreach(string file in new[]{SettingsFile,F.Join(SettingsFolder,"native.json"),F.Join(SettingsFolder,"location.json"),F.Join(local,@"RDR2-Switch\installation.json"),F.Join(local,@"RDR2-Switch\RDR2-Switch\installation.json")})
            Attempt(()=>{if(File.Exists(file)){var m=F.Load(file);add(F.Str(m,"game",F.Str(m,"builtin")),Manual);}});
        Attempt(()=>{
            var dir=F.Join(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),@"Epic\EpicGamesLauncher\Data\Manifests");
            foreach(var path in Directory.GetFiles(dir,"*.item")) Attempt(()=>{
                var m=F.Load(path);
                if(!true.Equals(F.Get(m,"bIsIncompleteInstall")) && (F.Str(m,"LaunchExecutable")==""||F.Str(m,"LaunchExecutable").IndexOf("rdr2",StringComparison.OrdinalIgnoreCase)>=0))
                    add(F.Str(m,"InstallLocation"),"epic");
            });
        });
        Attempt(()=>{
            var steam=(string)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null);
            if(String.IsNullOrEmpty(steam)) return;
            var libs=new HashSet<string>(F.CI){steam.Replace('/','\\')};
            Attempt(()=>{
                foreach(Match m in Regex.Matches(F.ReadText(F.Join(steam,@"steamapps\libraryfolders.vdf")),"\"path\"\\s+\"([^\"]+)\""))
                    libs.Add(m.Groups[1].Value.Replace(@"\\",@"\"));
            });
            foreach(var lib in libs) Attempt(()=>{
                string app=F.Join(lib,"steamapps");
                string folder="Red Dead Redemption 2";
                Attempt(()=>{
                    var m=Regex.Match(F.ReadText(F.Join(app,"appmanifest_1174180.acf")),"\"installdir\"\\s+\"([^\"]+)\"");
                    if(m.Success) folder=F.Name(m.Groups[1].Value);
                });
                add(F.Join(app,@"common\"+folder),Steam);
            });
        });
        foreach(var key in new[]{@"SOFTWARE\Rockstar Games\Red Dead Redemption 2",@"SOFTWARE\WOW6432Node\Rockstar Games\Red Dead Redemption 2"}) {
            Attempt(()=>add(Registry.GetValue(@"HKEY_LOCAL_MACHINE\"+key,"InstallFolderEpic",null) as string,"epic"));
            Attempt(()=>add(Registry.GetValue(@"HKEY_LOCAL_MACHINE\"+key,"InstallFolderSteam",null) as string,Steam));
            Attempt(()=>add(Registry.GetValue(@"HKEY_LOCAL_MACHINE\"+key,"InstallFolder",null) as string,Rockstar));
        }
        foreach(string root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)}) {
            add(F.Join(root,@"Rockstar Games\Red Dead Redemption 2"),Rockstar);
            add(F.Join(root,@"Epic Games\RedDeadRedemption2"),"epic");
            add(F.Join(root,@"Epic Games\Red Dead Redemption 2"),"epic");
        }
        return options;
    }
}
}
