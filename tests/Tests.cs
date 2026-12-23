using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Frontier;
using F=Frontier.Files;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal static partial class Tests {
    static string root;
    static int checks;
    static void Assert(bool ok,string label) {
        if(!ok)throw new Exception("Failed: "+label);
        Console.WriteLine("  Pass  "+label);checks++;
    }
    static void Block(Action work,string label,string fragment=null) {
        try {work();}catch(Exception e) {
            Assert(fragment==null||e.Message.IndexOf(fragment,StringComparison.OrdinalIgnoreCase)>=0,label+" ("+e.GetType().Name+") "+(fragment==null?"":fragment));return;
        }
        throw new Exception("Unexpected success: "+label);
    }
    static void Put(string parent,string name,string content="fake") {
        string path=F.Join(parent,name);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path,content);
    }
    static Profile Game(string name) {
        string dir=F.Join(root,name);
        Put(dir,"RDR2.exe");Put(dir,"PlayRDR2.exe");Put(dir,"x64/data/game.dat");Put(dir,".egstore/ignored.txt");
        var profile=new Profile(dir){Guard=()=>{},Start=(uri,folder)=>{throw new Exception("Unexpected launch");}};
        return profile;
    }
    static Profile Init(string name="Test",bool verified=true) {
        var p=Game(name);
        p.Commit(p.InspectSetup(),Launch.Manual,verified);
        return p;
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateHardLink(string target,string existing,IntPtr ignored);
    static void Exercise() {
        var stamps=Enumerable.Range(0,2048).Select(i=>F.Stamp).ToArray();
        Assert(stamps.Distinct().Count()==stamps.Length && stamps.All(s=>s.Length==23),
            "rapid backup and staging names stay unique in the legacy format");
        // Tests use an isolated store double and never inspect or start a live game.
        var p=Init("西部 · Jeux");
        Assert(p.Verified && p.Check().Length==0,"clean Unicode installation and file check");
        Put(p.Game,".egstore/ignored.txt","update");
        Assert(p.Check().Length==0,"store metadata excluded");
        p.Run("story"); Assert(!p.Active,"unmodded Story works");
        Put(p.Mods,"lml/test/data.txt"); Put(p.Mods,"demo.asi");
        p.Run("story");
        Assert(p.Active && p.Tracked.Length==2 && p.Entries(false).Length==0,"activate a file and folder");
        p.Run("story");
        Assert(p.Check().Length==0,"reopen active Story");
        Put(p.Game,"demo.ini"); Put(p.Game,"demo.log");
        p.Run("online");
        Assert(!p.Active && p.Entries(false).Length==4 && p.Check().Length==0,"park sidecars before Online");
        Put(p.Mods,"RDR2.exe");
        Block(()=>p.Run("story"),"protect original game file","protected");
        File.Delete(F.Join(p.Mods,"RDR2.exe"));
        Put(p.Mods,"tool.zip");Block(()=>p.Run("story"),"reject archive","archives");
        File.Delete(F.Join(p.Mods,"tool.zip"));
        Put(p.Game,"additional.ini");Block(()=>p.Run("online"),"untracked file blocks Online","added");File.Delete(F.Join(p.Game,"additional.ini"));
        Put(p.Game,"x64/data/game.dat","edit");
        Block(()=>p.Run("story"),"same-size edit blocks Story","changed");Put(p.Game,"x64/data/game.dat");
        File.Delete(F.Join(p.Game,"x64/data/game.dat"));Block(()=>p.Run("online"),"missing file","missing");Put(p.Game,"x64/data/game.dat");
        p.Run("story");Put(p.Mods,"demo.asi","other");
        Block(()=>p.Run("park"),"no replacement on collision","both");
        Assert(File.ReadAllText(F.Join(p.Game,"demo.asi"))=="fake" && File.ReadAllText(F.Join(p.Mods,"demo.asi"))=="other","both copies kept");
        File.Delete(F.Join(p.Mods,"demo.asi"));p.Run("park");
        p.Toggle("demo.asi",false);
        Assert(p.Entries(true).Contains("demo.asi"),"disable one item");
        p.Label("demo.asi","A label"); Assert(F.Str(p.Labels(),"demo.asi")=="A label","custom label");
        p.Backup();string backup=p.Backups().Single();
        p.CreatePlayer("Morgan",backup);
        Assert(p.Player=="Morgan" && p.Entries(false).Length==3 && p.Entries(true).Length==1,"backup restores into separate profile");
        p.Toggle("demo.asi",true);p.SelectPlayer("Default");
        Assert(p.Entries(true).Length==1,"original unaffected");
        Block(()=>p.CreatePlayer("Morgan"),"reject duplicate collection","exists");
        Block(()=>p.CreatePlayer(".."),"reject traversal");
        Block(()=>p.CreatePlayer("NUL"),"reject device name");
        Put(F.Join(p.Vault,"Backups"),backup+"/Disabled/demo.asi","changed");
        Block(()=>p.CreatePlayer("Invalid",backup),"reject corrupt backup","changed");
        Assert(!p.Players().Contains("Invalid"),"no partial player published");
        using(var l=F.Lock(p.Vault))Block(()=>p.Run("park"),"cross-instance lock","busy");
        p.Guard=()=>{throw new Exception("running");};Block(()=>p.Run("story"),"running game guard","running");
        p.Guard=()=>{};
        p.Toggle("demo.asi",true);
        Assert(CreateHardLink(F.Join(p.Mods,"link.dat"),F.Join(p.Game,"RDR2.exe"),IntPtr.Zero),"hardlink fixture");
        Block(()=>p.Run("story"),"block hardlinks","unlinked");
        File.Delete(F.Join(p.Mods,"link.dat"));
        p.ChangeStore(Launch.Steam);
        bool launched=false;p.Start=(uri,path)=>launched=uri==Launch.Steam && path==p.Game;
        p.Run("online");
        Assert(launched&&p.Wait>0,"Steam handoff through test double and delay");
        Block(()=>p.Run("park"),"cooldown","wait");
        var d=F.Load(p.FilePath); d["launch"]=0;F.Save(p.FilePath,d);p.Load();
        p.Start=(uri,path)=>{throw new IOException("test");};
        Block(()=>p.Run("online"),"store failure","store could not");
        Assert(p.Load().Wait==0,"failed request clears hold");
        var original=F.ReadText(p.FilePath);
        d=F.Load(p.FilePath);d["pending"]=new{target="story",names=new[]{"demo.asi","lml"}};
        F.Save(p.FilePath,d);F.Move(F.Join(p.Mods,"demo.asi"),F.Join(p.Game,"demo.asi"));
        p.Load();Block(()=>p.Run("online"),"pending blocks launch","recover");
        p.Run("park");Assert(!p.Pending && !p.Active && p.Entries(false).Length==4,"recover interrupted activation");
        p.ChangeStore(Launch.Manual);p.Run("story");
        d=F.Load(p.FilePath);d["pending"]=new{target="parked",names=p.Tracked}; F.Save(p.FilePath,d);
        F.Move(F.Join(p.Game,"demo.asi"),F.Join(p.Mods,"demo.asi"));p.Load();p.Run("park");
        Assert(!p.Pending&&!p.Active&&p.Entries(false).Length==4,"recover interrupted parking");
        d=F.Load(p.FilePath);d["active"]=new[]{@"..\x"};d["mode"]="story";F.Save(p.FilePath,d);
        Block(()=>p.Load(),"invalid manifest");
        File.WriteAllText(p.FilePath,original);p.Load();
        var q=Game("Setup test"); Put(q.Game,"lml/test.cfg");Put(q.Game,"plugin.asi");Put(q.Game,"x64/data/startup.meta");
        var r=q.InspectSetup();
        Assert(r.Selected.Count==2 && r.Flags.Contains("x64/data/startup.meta"),"suggestions and nested flag");
        Block(()=>q.Commit(r,Launch.Manual,true),"cannot verify flagged baseline","flagged");
        Assert(!Directory.Exists(q.Vault),"no writes before validation");
        q.Commit(r,Launch.Manual,false);
        Assert(q.Entries(false).Length==2 && !q.Verified,"park selected items during setup");
        Block(()=>q.Run("online"),"custom profile locked","locked");
        q.Run("story");q.Run("park");
        r=q.InspectSetup();Put(q.Game,"change.txt");
        Block(()=>q.Commit(r,Launch.Manual,false),"stale review","added");
        File.Delete(F.Join(q.Game,"change.txt"));File.Delete(F.Join(q.Game,"x64/data/startup.meta"));
        q.Commit(q.InspectSetup(),Launch.Rockstar,true);
        Assert(q.Verified && Directory.GetFiles(q.Vault,"previous-*.json").Length==1,"verified update and profile backup");
        var record=F.Load(q.FilePath);record["frontierOnlineExceptions"]=new Map{{"x64/data/startup.meta",true}};
        F.Save(q.FilePath,record);q.Load();
        Assert(!q.Verified,"legacy custom exceptions never authorize Online");
        var g=Game("Interrupted setup"); Put(g.Game,"sample.asi");var inspect=g.InspectSetup();
        F.NewFolder(g.Vault);var mods=F.Join(g.Vault,"Story Mods"); F.NewFolder(mods);
        F.Save(g.SetupRecord,new {game=g.Game,player="Default",names=new[]{"sample.asi"},txn=Guid.NewGuid().ToString("N"),before="",source=inspect.Scan});
        F.Move(F.Join(g.Game,"sample.asi"),F.Join(mods,"sample.asi"));g.RecoverSetup();
        Assert(File.Exists(F.Join(g.Game,"sample.asi"))&&!Directory.Exists(g.Vault),"recover setup without overwriting");
        const string url=Launch.Epic+"abc%3Adef%3Aghi?action=launch&silent=true";
        Put(root,"Epic.url","[InternetShortcut]\r\nURL="+url);
        Assert(Launch.Shortcut(F.Join(root,"Epic.url"))==url,"Epic shortcut");
        foreach(string bad in new[]{"https://example.com","file:///Windows","steam://run/1",url+"&extra=1",url+"%20cmd",url+"\nfoo"})
            Block(()=>Launch.Validate(bad),"reject invalid launch target");
        Put(root,"Epic.url","URL="+url+"\nURL="+url);Block(()=>Launch.Shortcut(F.Join(root,"Epic.url")),"duplicate URL");
        var archive=F.Join(root,"Large.rpf");
        using(var file=File.Create(archive)) file.SetLength(67108865);
        var fp=F.Fingerprint(archive);
        Assert(fp[0].ToString()=="archive" && (long)fp[2]%100==0,"large RPF archive fingerprint");
        var older=Game("Older");
        Put(older.Game,"imgui.ini","[Window][Debug]\nPos=1,2\nSize=3,4\nCollapsed=0");
        F.NewFolder(older.Vault);F.NewFolder(F.Join(older.Vault,"Story Mods"));
        F.Save(older.FilePath,new {version=1,game=older.Game,uri=url,mode="parked",active=new string[0],
             launch=0,pending=(object)null,extraProperty="retained",@base=F.Scan(older.Game,null)});
        older.Load();
        Assert(!older.Verified && older.Uri==url,"older Epic profile stays Story only");
        older.ChangeStore(Launch.Manual);
        Put(older.Mods,"Legacy.asi");
        Put(older.Game,"imgui.ini","[Window][Debug]\r\nPos=-22,35\r\nSize=6,100\r\nCollapsed=0");
        older.Run("story");older.Run("park");
        Assert(older.Check().Length==1 && F.Str(older.Data,"extraProperty")=="retained","Story layout allowance preserves the original strict record and fields");
        Put(older.Game,"imgui.ini","[Window][Debug]\nPos=1,2\nother=1");
        Block(()=>older.Run("story"),"non-layout data blocks activation","changed");
        var rollback=Game("Rollback");
        Put(rollback.Game,"Sample.asi");
        var pending=rollback.InspectSetup();
        rollback.Guard=()=>{if(!File.Exists(F.Join(rollback.Game,"Sample.asi")))throw new IOException("interruption");};
        Block(()=>rollback.Commit(pending,Launch.Manual,false),"stop between setup moves and final commit","interruption");
        Assert(rollback.InterruptedSetup && !rollback.Exists,"incomplete setup is recoverable");
        rollback.Guard=()=>{};
        Put(rollback.Vault,"Story Mods/Sample.asi","edited");
        Block(()=>rollback.RecoverSetup(),"changed recovery file preserved","changed");
        Assert(!File.Exists(F.Join(rollback.Game,"Sample.asi")) && rollback.InterruptedSetup,"modified file stays put for review");
        Put(rollback.Vault,"Story Mods/Sample.asi");
        rollback.RecoverSetup();
        Assert(File.Exists(F.Join(rollback.Game,"Sample.asi"))&&!rollback.InterruptedSetup,"retry recovery after conflict resolution");
        var other=Init("Stale");
        var second=new Profile(other.Game){Guard=()=>{}}.Load();
        other.ChangeStore(Launch.Rockstar);
        Block(()=>second.ChangeStore(Launch.Manual),"stale instance cannot overwrite profile","another window");
        string request=null;
        other.Start=(store,dir)=>request=store;
        other.Run("story");Assert(request==Launch.Rockstar,"Rockstar launch handoff through test double");
        var epic=Init("Epic");
        epic.ChangeStore(url);epic.Start=(store,dir)=>request=store;
        epic.Run("online");Assert(request==url,"Epic launch handoff through test double");
        var unsafeGame=Game("Changes");
        Put(unsafeGame.Game,"Scripts/tool.ini");Put(unsafeGame.Game,"Reshade.ini");
        var scan=unsafeGame.InspectSetup();
        scan.Selected.Add("x64");
        Block(()=>unsafeGame.Commit(scan,Launch.Manual,false),"cannot select protected game folder","protected");
        var moved=Init("External changes");
        Put(moved.Mods,"demo.asi");
        int guards=0;
        moved.Guard=()=>{if(++guards>=3) throw new IOException("late start");};
        Block(()=>moved.Run("story"),"game starts during verification","late start");
        Assert(!File.Exists(F.Join(moved.Game,"demo.asi")),"late start leaves mods parked");
        moved.Guard=()=>{};moved.Run("story");
        Put(moved.Game,"untracked.asi");
        Block(()=>moved.Run("online"),"unexpected mod after Story blocks Online","added");
        Assert(!moved.Active && moved.Entries(false).Contains("demo.asi"),"tracked files parked before mismatch");
        var blocked=Init("Blocked store");
        Put(blocked.Mods,"Bad.cmd");
        Block(()=>blocked.Run("story"),"block external tools","archives");
        var names=new[]{"CON","..","x:y","name.","Folder\\Child","LPT1.txt","*.ini"};
        foreach(var n in names)Block(()=>F.Name(n),"blocked Windows name "+n);
    }
    static void Shot(Shell w,string page,string name,int width=1100,int height=756,double scale=1) {
        w.Width=width;w.Height=height;
        if(page!=null)w.Navigate(page);
        var view=(FrameworkElement)w.Content;
        view.Measure(new Size(width,height));view.Arrange(new Rect(0,0,width,height));view.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(()=>{},DispatcherPriority.ContextIdle);
        view.UpdateLayout();
        var img=new RenderTargetBitmap((int)(width*scale),(int)(height*scale),96*scale,96*scale,PixelFormats.Pbgra32);
        var bg=new DrawingVisual(); using(var ctx=bg.RenderOpen())ctx.DrawRectangle(w.Background,null,new Rect(0,0,width,height));
        img.Render(bg);img.Render(view);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));
        using(var f=File.Create("previews/"+name+".png"))png.Save(f);
        Console.WriteLine("  Rendered "+name);
    }
    static IEnumerable<T> Controls<T>(DependencyObject node) where T:FrameworkElement {
        if(node is Shell)node=(DependencyObject)((Shell)node).Content;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++) {
            var c=VisualTreeHelper.GetChild(node,i);
            if(c is T)yield return (T)c;
            foreach(var item in Controls<T>(c))yield return item;
        }
    }
    static void Layout(Shell w) {
        var view=(FrameworkElement)w.Content;
        view.Measure(new Size(w.Width,w.Height));view.Arrange(new Rect(0,0,w.Width,w.Height));view.UpdateLayout();
    }
    static void Click(Shell w,string name) {
        Layout(w);
        var target=Controls<Button>(w).FirstOrDefault(c=>c.IsEnabled && AutomationProperties.GetName(c)==name);
        if(target==null)throw new Exception("No enabled button "+name+" in "+w.page+". Found "+
            String.Join(", ",Controls<Button>(w).Where(b=>b.IsEnabled).Select(b=>AutomationProperties.GetName(b))));
        target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var until=DateTime.UtcNow.AddSeconds(15);
        while(w.busy && DateTime.UtcNow<until) {
            Dispatcher.CurrentDispatcher.Invoke(()=>{},DispatcherPriority.ContextIdle);
            System.Threading.Thread.Sleep(5);
        }
        if(w.busy)throw new Exception("Operation timed out");
        Layout(w);
    }
    static void Interaction() {
        var w=new Shell(true){Width=760,Height=535};
        string remembered="";
        w.remember=folder=>remembered=folder;
        var g=Game("Interactive");
        Put(g.Game,"First.asi");Put(g.Game,"Second.asi");
        w.candidates.Add(new Candidate(g.Game,Launch.Manual));
        w.Navigate("Welcome");
        w.openSupport=url=>{throw new InvalidOperationException("No browser");};
        Click(w,"Support Frontier");Click(w,"Open support page");
        Assert(Controls<TextBox>(w).Any(t=>t.IsReadOnly && t.Text==Shell.SupportUrl),"UI provides a copyable link if the browser fails");
        Click(w,"Got it");
        Click(w,"Set up game");Click(w,"Scan and review");
        Assert(w.page=="Review" && w.review.Selected.Count==2,"UI setup scans local dummy files");
        var list=Controls<ListBox>(w).First();
        list.SelectedIndex=0;
        Click(w,"Park / Keep");Assert(w.review.Selected.Count==1,"UI selection excludes one item");
        Click(w,"Park / Keep");Click(w,"Continue");
        var check=Controls<CheckBox>(w).First();check.IsChecked=true;
        Click(w,"Save profile");Click(w,"Done");
        Assert(w.page=="Play" && g.Game==remembered && w.profile.Verified,"UI setup confirmation and preference handoff");
        Click(w,"Check files");Click(w,"Done");Click(w,"Story Mode");Click(w,"Prepare files");Click(w,"Done");
        Assert(w.profile.Active && w.profile.Tracked.Length==2,"UI manual Story activation");
        Click(w,"Park mods");Click(w,"Done");Click(w,"Mods");
        var search=Controls<TextBox>(w).First();
        search.Text="Second";
        list=Controls<ListBox>(w).First();Assert(list.Items.Count==1,"UI search filters results");
        list.SelectedIndex=0;
        Click(w,"Edit label");Controls<TextBox>(w).Last().Text="Western";
        Click(w,"Save label");Assert(F.Str(w.profile.Labels(),"second.asi")=="Western","UI saves label");
        Controls<ListBox>(w).First().SelectedIndex=0;
        Click(w,"Disable");Click(w,"Disable");
        Assert(w.profile.Entries(true).Length==1,"UI disables selected mod");
        Click(w,"Players");Click(w,"Back up now");Click(w,"Back up");Click(w,"Got it");
        Controls<ListBox>(w).First().SelectedIndex=0;
        Click(w,"Restore as new player");Controls<TextBox>(w).Single().Text="New collection";Click(w,"Restore");
        Assert(w.profile.Player=="New collection" && w.profile.Entries(true).Length==1,"UI backup and restore");
        Click(w,"Play");Click(w,"Online");Click(w,"Prepare files");Click(w,"Done");
        Assert(!w.profile.Active,"UI prepares unmodified files without launching a store");
        Put(g.Game,"Untracked.asi");
        Click(w,"Story Mode");Click(w,"Prepare files");Click(w,"Open settings");
        Assert(w.page=="Settings"&&!w.profile.Active,"UI launch mismatch opens actionable review");
        Click(w,"Review files");Click(w,"Continue");Click(w,"Save profile");Click(w,"Done");
        Assert(!w.profile.Verified,"UI requires fresh confirmation after update");
        Click(w,"Online");Click(w,"Open settings");
        Assert(w.page=="Settings","UI Online lock opens settings");
    }
    static void Shots() {
        var p=Init("Red Dead Redemption 2");
        foreach(string n in new[]{"lml/High Country/terrain.xml","scripts/TrailCamera.dll","TrailCamera.asi","TrailCamera.ini","FrontierWeather.asi","FrontierWeather.ini","ScriptHookRDR2.dll","dinput8.dll","QuickCamp.asi","QuickCamp.ini","BetterSkies.asi"})Put(p.Mods,n);
        p.Toggle("QuickCamp.asi",false);p.Toggle("QuickCamp.ini",false);
        p.CreatePlayer("Rowan");p.SelectPlayer("Default");p.Backup();
        p.ChangeStore(Launch.Steam);
        var w=new Shell(true);
        w.candidates.Add(new Candidate(@"D:\SteamLibrary\steamapps\common\Red Dead Redemption 2",Launch.Steam));
        Shot(w,"Welcome","Welcome");Shot(w,"Welcome","Small-Welcome",660,480);
        w.profile=p;
        Shot(w,"Play","Play");
        Click(w,"Support Frontier");Shot(w,null,"Support");Click(w,"Cancel");
        Shot(w,"Play","Small",660,480);
        Click(w,"Support Frontier");Shot(w,null,"Small-Support",660,480);Click(w,"Cancel");
        Shot(w,"Play","Laptop",1000,650);
        Shot(w,"Play","Large",1600,900);
        Shot(w,"Play","DPI",800,585,1.5);
        Shot(w,"Mods","Mods");Shot(w,"Players","Players");Shot(w,"Settings","Settings");
        Shot(w,"Mods","Small-Mods",660,480);
        p.ChangeStore(Launch.Manual);p.Run("story");Shot(w,"Play","Active");p.Run("park");
        var demo=Game("Other");Put(demo.Game,"vfs.asi");Put(demo.Game,"lml/terrain.xml");Put(demo.Game,"dinput8.dll");Put(demo.Game,"RDR2.rpf");
        w.setup=demo; w.review=demo.InspectSetup();
        Shot(w,"Review","Review");Shot(w,"Review","Small-Review",660,480);
        w.profile=Init("Legacy",false);Shot(w,"Play","Locked");
        ExceptionShots();
    }
    [STAThread]
    public static int Main(string[] args) {
        string parent=Path.GetFullPath("build");
        root=F.Join(parent,"test-"+Guid.NewGuid().ToString("N").Substring(0,8));
        Directory.CreateDirectory(root);
        try {
            Exercise(); Port(); ExceptionTests();
            var app=new Application();Program.Theme(app);
            System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            Interaction(); PortUI(); ExceptionUI();
            if(args.Contains("preview"))Shots();
            app.Shutdown();
            Console.WriteLine(checks+" checks passed.");return 0;
        } catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally {
            if(F.Same(Path.GetDirectoryName(Path.GetFullPath(root)),parent) && F.Leaf(root).StartsWith("test-"))Directory.Delete(root,true);
        }
    }
}
