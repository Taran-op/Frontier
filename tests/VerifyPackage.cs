// Exercise the actual published assembly on an isolated dummy installation.
// The test never shows a window, opens a store or reads a real game profile.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

internal static class VerifyPackage {
    const BindingFlags Members=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    static Type profile;
    static Window shell;
    static int passed;
    static void Require(bool ok,string label) {
        if(!ok)throw new Exception("Package test failed: "+label);
        passed++;Console.WriteLine("  Package pass  "+label);
    }
    static object Invoke(object target,string name,params object[] args) {
        return target.GetType().GetMethod(name,Members).Invoke(target,args);
    }
    static object Read(object target,string name) {
        return target.GetType().GetProperty(name,Members).GetValue(target,null);
    }
    static object NewProfile(string folder){return Activator.CreateInstance(profile,new object[]{folder});}
    static object Load(string folder){return Invoke(NewProfile(folder),"Load");}
    static IEnumerable<T> All<T>(DependencyObject node) where T:FrameworkElement {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++) {
            var child=VisualTreeHelper.GetChild(node,i);
            if(child is T)yield return (T)child;
            foreach(var item in All<T>(child))yield return item;
        }
    }
    static void Layout(){
        var content=(FrameworkElement)shell.Content;
        content.Measure(new Size(750,530));content.Arrange(new Rect(0,0,750,530));content.UpdateLayout();
    }
    static void Click(string name) {
        Layout();
        var button=All<Button>((DependencyObject)shell.Content).Single(c=>c.IsEnabled&&AutomationProperties.GetName(c)==name);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var end=DateTime.UtcNow.AddSeconds(20);
        while((bool)shell.GetType().GetField("busy",Members).GetValue(shell)) {
            if(DateTime.UtcNow>end)throw new Exception("Package action timed out");
            Dispatcher.CurrentDispatcher.Invoke(()=>{},DispatcherPriority.ContextIdle);
            System.Threading.Thread.Sleep(5);
        }
        Layout();
    }
    static void Select(string key) {
        var list=All<ListBox>((DependencyObject)shell.Content).Single();
        list.SelectedItem=list.Items.Cast<object>().Single(o=>(string)Read(o,"Name")==key);
        Layout();
    }
    [STAThread]
    static int Main(string[] args) {
        var parent=Path.GetFullPath("build");
        string folder=Path.Combine(parent,"package-"+Guid.NewGuid().ToString("N").Substring(0,8));
        Directory.CreateDirectory(folder);
        try {
            var asm=Assembly.LoadFrom(Path.GetFullPath(args[0]));
            profile=asm.GetType("Frontier.Profile",true);
            var shellType=asm.GetType("Frontier.Shell",true);
            Require(asm.GetName().ProcessorArchitecture==ProcessorArchitecture.Amd64&&asm.EntryPoint!=null,"Windows x64 executable");
            Require(asm.GetManifestResourceNames().Contains("Theme.xaml")&&asm.GetManifestResourceNames().Contains("sunset.png"),"theme and artwork embedded");
            string game=Path.Combine(folder,"Dummy game");
            Directory.CreateDirectory(game);File.WriteAllText(Path.Combine(game,"RDR2.exe"),"text only");
            var p=NewProfile(game);
            Invoke(p,"Commit",Invoke(p,"InspectSetup"),"manual",true);
            Require((string)Read(p,"Uri")=="manual","isolated profile has no store handoff");
            var app=new Application();
            asm.GetType("Frontier.Program").GetMethod("Theme",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{app});
            System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            shell=(Window)Activator.CreateInstance(shellType,Members,null,new object[]{true},null);
            shell.Width=750;shell.Height=530;shellType.GetField("profile",Members).SetValue(shell,p);
            File.WriteAllText(Path.Combine(game,"First.asi"),"test only");
            File.WriteAllText(Path.Combine(game,"Second.ini"),"test only");
            Invoke(shell,"Navigate","Settings");
            Click("Help  •  F1");Click("MIT License");
            Require(All<TextBlock>((DependencyObject)shell.Content).Any(t=>t.Text==File.ReadAllText("LICENSE")),"license matches the source distribution");
            Click("Back to guide");Click("Got it");
            var opened=new List<string>();
            shellType.GetField("openSupport",Members).SetValue(shell,new Action<string>(opened.Add));
            Click("Support Frontier");Click("Cancel");
            Require(opened.Count==0,"support cancellation stays local");
            Click("Support Frontier");Click("Open support page");
            Require(opened.Single()=="https://github.com/Taran-op/Frontier/blob/main/SUPPORT.md","support opens only the official page after confirmation");
            Click("Manage exceptions");
            Select("first.asi");Click("Approve file");Click("Confirm approval");
            Select("second.ini");Click("Approve file");Click("Confirm approval");
            var saved=Load(game);
            Require(((string[])Read(saved,"ExceptionKeys")).Length==2&&((string[])Invoke(saved,"Check")).Length==0,"two individual approvals persist after reopening");
            File.WriteAllText(Path.Combine(game,"First.asi"),"file edit");
            Require(((string[])Invoke(saved,"Check")).Single()=="Changed    first.asi","same-size changes fail file comparison");
            Click("Rescan");Select("first.asi");Click("Reapprove");Click("Confirm reapproval");
            Require(((string[])Invoke(Load(game),"Check")).Length==0,"updated file accepted only after confirmation");
            Select("second.ini");Click("Remove");Click("Remove exception");
            saved=Load(game);
            Require(((string[])Read(saved,"ExceptionKeys")).Single()=="first.asi"&&((string[])Invoke(saved,"Check")).Single()=="Added    second.ini","revocation stays selective after restart");
            Require(File.Exists(Path.Combine(game,"Second.ini"))&&Directory.GetFiles(game+".StoryVault","before-*.json").Length==4,"game files retained with a backup for each edit");
            Invoke(shell,"Navigate","Settings");
            app.Shutdown();
            Console.WriteLine(passed+" packaged executable checks passed.");
            return 0;
        } catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally {
            if(Path.GetDirectoryName(Path.GetFullPath(folder))==parent && Path.GetFileName(folder).StartsWith("package-"))Directory.Delete(folder,true);
        }
    }
}
