using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using D=Frontier.Design;
using F=Frontier.Files;

[assembly:AssemblyTitle("Frontier")]
[assembly:AssemblyProduct("Frontier for RDR2")]
[assembly:AssemblyDescription("Local Story mod manager and launcher for Red Dead Redemption 2")]
[assembly:AssemblyVersion("3.0.0.0")]
[assembly:AssemblyFileVersion("3.0.0.2")]
[assembly:AssemblyInformationalVersion("3.0.0+2")]
[assembly:AssemblyCopyright("Copyright (c) 2026 Taran-op and Frontier contributors")]

namespace Frontier {
internal static class Program {
    [STAThread]
    public static void Main() {
        try {
            var app=new Application();
            Theme(app);
            var window=new Shell();
            app.DispatcherUnhandledException+=(s,e)=>{
                e.Handled=true;
                if(window.IsLoaded) window.Failure(e.Exception);
                else { MessageBox.Show(e.Exception.Message,"Frontier"); app.Shutdown(1); }
            };
            app.Run(window);
        } catch(Exception e) { MessageBox.Show(e.Message,"Frontier could not start",MessageBoxButton.OK,MessageBoxImage.Error); }
    }
    internal static void Theme(Application app) {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml"))
            app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
    }
}

internal sealed partial class Shell : Window {
    internal const string Version="3.0";
    readonly Grid root=new Grid();
    readonly DockPanel main=new DockPanel();
    readonly Border overlay=new Border {Background=D.B("#B0090909"),Visibility=Visibility.Collapsed};
    readonly Border content=new Border();
    readonly Border bar=new Border();
    readonly Border bottom=new Border();
    internal Profile profile;
    internal List<Candidate> candidates=new List<Candidate>();
    internal string page="Welcome";
    internal bool busy;
    bool modal,loaded,small,verySmall,resizePending,playing;
    TextBlock waitText;
    internal Action<string> remember=Launch.Remember;
    internal const string SupportUrl="https://github.com/Taran-op/Frontier/blob/main/SUPPORT.md";
    internal Action<string> openSupport=url=>Process.Start(new ProcessStartInfo(url){UseShellExecute=true,Verb="open"});
    Action cancelModal;
    IInputElement previous;
    TextBlock progressText;
    DateTime lastProgress;
    internal readonly DispatcherTimer timer=new DispatcherTimer {Interval=TimeSpan.FromSeconds(1)};
    int lastWait;
    double Edge {get{return small?24:46;}}
    bool Short {get{return ViewHeight<610;}}
    double ViewHeight {get {return ActualHeight>0?ActualHeight:Height;}}
    double ViewWidth {get {return ActualWidth>0?ActualWidth:Width;}}
    string[] changes;
    string pickedStore;
    internal Review review;
    internal Profile setup;
    internal Shell(bool testing=false) {
        Title="Frontier  ·  Red Dead Redemption 2";
        Background=D.B(D.Ink); Foreground=D.B(D.Paper); FontFamily=D.Sans; FontSize=14;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var area=SystemParameters.WorkArea;
        Width=Math.Min(1100,area.Width-24); Height=Math.Min(756,area.Height-24);
        MinWidth=Math.Min(650,area.Width-12); MinHeight=Math.Min(465,area.Height-12);
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,CornerRadius=new CornerRadius(0),GlassFrameThickness=new Thickness(0),
            ResizeBorderThickness=new Thickness(6),UseAeroCaptionButtons=false});
        UseLayoutRounding=true; SnapsToDevicePixels=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this,TextRenderingMode.ClearType);
        root.Children.Add(main); root.Children.Add(overlay);
        Content=root;
        DockPanel.SetDock(bar,Dock.Top); DockPanel.SetDock(bottom,Dock.Bottom);
        main.Children.Add(bar); main.Children.Add(bottom); main.Children.Add(content);
        PreviewKeyDown+=Keys;
        Closing+=(s,e)=>{ if(busy) {e.Cancel=true;System.Media.SystemSounds.Beep.Play();} };
        Closed+=(s,e)=>{timer.Stop();StopWatching();};
        StateChanged+=(s,e)=>{root.Margin=WindowState==WindowState.Maximized?new Thickness(7):new Thickness(0);};
        SizeChanged+=(s,e)=>{
            bool compact=ViewWidth<880, tiny=ViewWidth<740;
            bool redraw=compact!=small||tiny!=verySmall;
            small=compact; verySmall=tiny;
            if(!loaded) return;
            if(busy||modal) {resizePending=true;return;}
            if(redraw) { HeaderBar();Footer(); }
            if(page=="Play"||page=="Welcome") Body();
        };
        timer.Tick+=(s,e)=>{
            if(profile==null||busy||modal)return;
            if(page=="Play"||page=="Mods"||page=="Players"||page=="Exceptions") {
                bool running=Launch.GameRunning();
                if(playing!=running) {playing=running;changes=null;Navigate(page);return;}
            }
            if(filesDirty) {
                filesDirty=false;changes=null;
                if(profile.Revision!=F.ReadText(profile.FilePath)){Refresh();return;}
                if(!playing && page=="Mods"&&reloadMods!=null)reloadMods();
                else if(!playing && page=="Play")Play();
            }
            if(page=="Play" && lastWait!=profile.Wait) {
                lastWait=profile.Wait;
                if(!playing && (lastWait==0||waitText==null))Play();
                else if(!playing)waitText.Text=Waiting();
            }
            else if((page=="Mods"||page=="Players"||page=="Exceptions")&&lastWait>0 && profile.Wait==0) Navigate(page);
        };
        Activated+=(s,e)=>{
            if(profile==null||!loaded||busy||modal||choosingException||page=="Setup"||page=="Welcome"||page=="Review")return;
            // Refresh after returning from Explorer or from a previous game session.
            if(profile.Revision!=F.ReadText(profile.FilePath)) {Refresh();return;}
            var wasPlaying=playing;
            if(!testing)playing=Launch.GameRunning();
            if(page=="Players"||(page=="Mods"||page=="Exceptions")&&wasPlaying!=playing){Navigate(page);return;}
            if(page=="Mods"&&reloadMods!=null)reloadMods();
            if(page=="Play") {changes=null;Play();}
        };
        if(!testing) Loaded+=(s,e)=>{
            loaded=true; HeaderBar(); Footer(); timer.Start();playing=Launch.GameRunning();
            Work("Finding your game",()=>{
                candidates=Launch.Find();
                var path=Launch.Remembered();
                if(path!="") profile=new Profile(path){Progress=Progress}.Load();
            },()=>Navigate(profile==null?"Welcome":"Play"));
        };
    }
    void Keys(object sender,KeyEventArgs e) {
        if(busy) return;
        if(e.Key==Key.Escape && modal) {Dismiss();e.Handled=true;return;}
        if(modal) return;
        if(e.Key==Key.F1) { Help(); e.Handled=true; }
        else if(e.Key==Key.F5 && profile!=null && page!="Review"&&page!="Setup") {Refresh(); e.Handled=true;}
        else if(e.Key==Key.Escape && page!="Play" && page!="Welcome") { Back(); e.Handled=true; }
        else if(Keyboard.Modifiers==ModifierKeys.Control && profile!=null && e.Key>=Key.D1 && e.Key<=Key.D4) {
            Navigate(new[]{"Play","Mods","Players","Settings"}[e.Key-Key.D1]);e.Handled=true;
        }
    }
    void Back() {
        if(page=="Exceptions")Navigate("Settings");
        else if(page=="Review") Navigate("Setup");
        else Navigate(profile==null?"Welcome":"Play");
    }
    void Maximize() {WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
    void HeaderBar() {
        var logo=D.Row(D.Mark(31),D.Margin(D.Text("Frontier",21,D.Paper,true,true),10));
        var left=D.Margin(logo,small?16:28,0,small?12:38);
        var header=D.Row(left);
        if(profile!=null && page!="Welcome" && page!="Setup" && page!="Review") {
            foreach(string tab in new[]{"Play","Mods","Players","Settings"}) {
                string selected=tab;
                bool current=page==tab||(page=="Exceptions"&&tab=="Settings");
                var b=D.Btn(tab,()=>Navigate(selected),null,current?"bare":"quiet");
                b.MinHeight=small?43:50; b.Padding=new Thickness(verySmall?8:small?12:19,2,verySmall?8:small?12:19,2);
                b.FontSize=small?14:15;
                header.Children.Add(new Border{Child=b,BorderBrush=D.B(current?D.Orange:D.Clear),BorderThickness=new Thickness(0,0,0,2),Height=small?54:64,VerticalAlignment=VerticalAlignment.Center});
            }
        }
        var help=D.Btn("",Help,"help","quiet","Help  •  F1");
        var controls=D.Row(help,D.Margin(new Border{Width=1,Height=20,Background=D.B(D.Line)},verySmall?0:10,0,verySmall?0:10),
            D.Btn("",()=>WindowState=WindowState.Minimized,"min","quiet","Minimize"),
            D.Btn("",Maximize,"max","quiet","Maximize or restore"),
            D.Btn("",Close,"close","quiet","Close"));
        foreach(var b in controls.Children.OfType<Button>()) {b.Width=verySmall?33:43;b.Height=38;b.Padding=new Thickness(0);}
        var support=D.Btn(small?"":"Support",Support,"heart","link","Support Frontier");
        AutomationProperties.SetName(support,"Support Frontier");
        support.Padding=new Thickness(small?5:10,5,small?5:10,5);
        support.MinWidth=small?32:0;
        controls.Children.Insert(0,support);
        var top=D.Between(header,D.Margin(controls,0,0,10));
        top.Background=D.B("#111110");top.Height=small?54:64;
        top.MouseLeftButtonDown+=(s,e)=>{
            if(e.ButtonState!=MouseButtonState.Pressed)return;
            if(e.ClickCount==2) Maximize(); else DragMove();
        };
        bar.Child=top;
    }
    void Footer() {
        var info=D.Row();
        if(profile!=null && page!="Welcome" && page!="Setup" && page!="Review") {
            var player=D.Btn(profile.Player,()=>Navigate("Players"),"user","quiet","Current player");
            if(profile.Player.Length>18)player.Content=D.Row(D.Icon("user",17,D.Muted),D.Margin(D.Text(profile.Player.Substring(0,15)+"…",14,D.Muted),8));
            info.Children.Add(player);
            info.Children.Add(D.Margin(new Border{Width=1,Height=15,Background=D.B(D.Line)},9,0,9));
            info.Children.Add(D.Btn(Launch.Display(profile.Uri),()=>Navigate("Settings"),"pc","quiet","Launch settings"));
        } else info.Children.Add(D.Row(D.Icon("shield",17,D.Faint),D.Margin(D.Text("Local files only",13,D.Muted),8)));
        var right=D.Row(D.Text("Frontier  "+Version,12,D.Faint));
        bottom.Child=new Border{BorderBrush=D.B(D.Line),BorderThickness=new Thickness(0,1,0,0),
            Padding=new Thickness(Edge-(profile==null?0:9),0,Edge,0),Height=small?43:50,Child=D.Between(info,right)};
    }
    internal void Navigate(string name) {
        if(busy)return;
        page=name; loaded=true; small=ViewWidth<880;verySmall=ViewWidth<740;
        StopWatching();reloadMods=null;
        if(profile!=null)lastWait=profile.Wait;
        HeaderBar(); Footer(); Body();
        if(profile!=null&&(page=="Mods"||page=="Play"))StartWatching();
    }
    void Body() {
        switch(page) {
            case "Play": Play();break;
            case "Mods": ModsPage();break;
            case "Players": PlayersPage();break;
            case "Settings": SettingsPage();break;
            case "Exceptions": ExceptionsPage();break;
            case "Setup": SetupPage();break;
            case "Review": ReviewPage();break;
            default: Welcome();break;
        }
    }
    void Refresh() {
        if(profile==null)return;
        if(page=="Exceptions"){ReviewExceptions();return;}
        Work("Refreshing your profile",()=>profile.Load(),()=>{changes=null;Navigate(page);});
    }
    void ShowOverlay(UIElement child) {
        if(!modal) previous=Keyboard.FocusedElement;
        modal=true;
        overlay.Child=child; overlay.Visibility=Visibility.Visible;
        main.IsEnabled=false;
        KeyboardNavigation.SetTabNavigation(overlay,KeyboardNavigationMode.Cycle);
    }
    void CloseOverlay() {
        main.IsEnabled=true;overlay.Visibility=Visibility.Collapsed;overlay.Child=null;modal=false;cancelModal=null;
        if(previous!=null)Keyboard.Focus(previous);
        if(resizePending) {
            resizePending=false;HeaderBar();Footer();
            if(page=="Play"||page=="Welcome")Body();
        }
    }
    void Dismiss() {
        if(busy)return;
        var cb=cancelModal;CloseOverlay(); if(cb!=null)cb();
    }
    void Popup(string title,string text,string ok="Got it",Action accept=null,UIElement extra=null,string cancel="Cancel",string icon="info",Action onCancel=null) {
        var heading=D.Between(D.Margin(D.Icon(icon,23,D.Accent),0,0,13),D.Text(title,24,D.Paper,true,true),true);
        var primary=D.Btn(ok,()=>{CloseOverlay();if(accept!=null)accept();},null,"primary");
        var secondary=accept==null?null:D.Btn(cancel,Dismiss);
        var actions=D.Wrap(secondary==null?null:D.Margin(secondary,0,0,10,4),D.Margin(primary,0,0,0,4));
        actions.HorizontalAlignment=HorizontalAlignment.Right;
        var stack=D.Stack(heading,D.Margin(D.Text(text,15,D.Muted),0,14,0,extra==null?0:16),extra,D.Margin(actions,0,23,0,0));
        var box=D.Box(D.Scroll(stack),26,D.Panel,"#625546",9);
        box.MaxWidth=560;box.VerticalAlignment=VerticalAlignment.Center;box.Margin=new Thickness(24);
        AutomationProperties.SetName(box,title);
        ShowOverlay(box); cancelModal=onCancel;
        (extra as TextBox??(Control)secondary??primary).Focus();
    }
    void Progress(string name) {
        if((DateTime.UtcNow-lastProgress).TotalMilliseconds<90)return;
        lastProgress=DateTime.UtcNow;
        Dispatcher.BeginInvoke(new Action(()=>{if(busy&&progressText!=null)progressText.Text=name;}));
    }
    internal async void Work(string title,Action action,Action done,Action<Exception> error=null) {
        if(busy)return;
        busy=true;
        progressText=D.Single("Keep RDR2 closed while Frontier works.",14,D.Muted);
        var indicator=new ProgressBar{IsIndeterminate=true,Height=4,Background=D.B(D.Line),Foreground=D.B(D.Orange),BorderThickness=new Thickness(0)};
        var box=D.Box(D.Stack(D.Text(title,24,D.Paper,true,true),D.Margin(indicator,0,21,0,15),progressText),28);
        box.MaxWidth=470;box.VerticalAlignment=VerticalAlignment.Center;
        ShowOverlay(box);
        try {
            await Task.Run(action);
            busy=false;CloseOverlay();
            done();
        } catch(Exception e) {
            busy=false;CloseOverlay();
            if(error!=null)error(e);else Failure(e);
        }
    }
    internal void Failure(Exception e) {
        busy=false;
        if(modal)CloseOverlay();
        string message=e.Message;
        if(profile!=null) {
            try {
                var mismatch=page=="Play"?e as Mismatch:null;
                profile.Load();changes=mismatch==null?null:mismatch.Items;Navigate("Play");
                if(changes!=null){ShowChanges();return;}
            }
            catch {profile=null;Navigate("Welcome");}
        } else Navigate("Welcome");
        Popup("Couldn’t finish",message,"Close",null,null,"","warning");
    }
    void Folder(string path) {
        F.Local(path);
        Process.Start(new ProcessStartInfo{FileName=path,UseShellExecute=true,Verb="open"});
    }
    void Support() {
        Popup("Support Frontier",
            "Frontier is free and open source. Report a bug, help test a release or check for donation options. Every feature is free.\n\n"+
            "Open the project’s support page on GitHub in your browser?",
            "Open support page",()=>{
                try { openSupport(SupportUrl); }
                catch(Exception) { Popup("Browser unavailable","Visit this page in your browser to support Frontier.",extra:new TextBox{Text=SupportUrl,IsReadOnly=true,TextWrapping=TextWrapping.Wrap}); }
            },null,"Cancel","heart");
    }
    void License() {
        using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("LICENSE"))) {
            Popup("MIT License",reader.ReadToEnd(),"Back to guide",Help,null,"Close");
        }
    }
    void Help() {
        Popup("Frontier field guide",
            "1. Close RDR2. Back up your files and verify the game in your store before setting up Online.\n\n"+
            "2. Open Mods and place extracted single-player add-ons in Story Mods. Keep each top-level file or folder separate from original game files.\n\n"+
            "3. Choose Story Mode, then Story in the game menu. Never join Online from a modded session. Quit the game fully and park mods before changing modes.\n\n"+
            "4. Online parks tracked items and compares your game with your local record. This cannot certify a clean game or guarantee account safety.\n\n"+
            "5. In Settings → Manage exceptions, approve one trusted file at a time. Choose Reapprove after an update. Remove revokes only the selected approval and leaves the file in place.\n\n"+
            "F5 refreshes the profile. Ctrl + 1–4 switches tabs. Esc goes back. All settings stay on this PC.\n\n"+
            "Independent utility. Unaffiliated with Rockstar Games or Take-Two Interactive.","Got it",
            extra:D.Btn("MIT License",License,null,"link"));
    }
}
}
