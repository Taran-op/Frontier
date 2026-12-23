using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using Microsoft.Win32;
using D=Frontier.Design;
using F=Frontier.Files;

namespace Frontier {
internal sealed partial class Shell {
    Grid Hero(bool play,double height) {
        var hero=D.Art();
        hero.Height=height;
        double width=verySmall?268:small?312:Short?324:Math.Min(420,ViewWidth*.356);
        var kicker=D.Row(new Border{Height=1,Width=31,Background=D.B(D.Accent)},D.Margin(D.Icon("star",12,D.Accent),4,0,9),
            D.Text("R E D   D E A D   R E D E M P T I O N   2",verySmall?11:12,"#FFCA96",true));
        var title=D.Margin(D.Wordmark(width),0,Short?8:14,0,Short?8:14);
        var lead=D.Text(play?(profile.Uri==Launch.Manual?"Prepare files, then start the game yourself.":"Choose the same mode in the game menu."):"Manage Story mods and switch between modes.",small?14:16,"#F0E7D9");
        lead.MaxWidth=width+30; lead.HorizontalAlignment=HorizontalAlignment.Left;
        var stack=D.Stack(kicker,title,lead);
        if(play) {
            var story=D.Btn("Story Mode",()=>RunMode("story"),"play","primary",profile.Uri==Launch.Manual?"Activate Story mods":"Activate Story mods and launch RDR2");
            var online=D.Btn(profile.CustomOnline?"Online (custom)":"Online",()=>RunMode("online"),profile.OnlineAvailable?"globe":"lock","","Park mods and compare files before Online");
            story.Height=online.Height=small||Short?47:54;
            story.Width=small?153:188;online.Width=small?131:158;
            story.FontSize=online.FontSize=small?15:17;
            if(profile.CustomOnline){online.Width=small?168:196;online.Padding=new Thickness(9,6,9,6);}
            online.Background=D.B("#E31C1B19");online.BorderBrush=D.B("#8F8576");
            if(playing || profile.Pending || profile.Wait>0) {story.IsEnabled=false;online.IsEnabled=false;}
            stack.Children.Add(D.Margin(D.Row(story,D.Margin(online,12)),0,Short?13:small?20:28));
        } else if(!Short) {
            var more=D.Btn("How it works",Help,"help","bare");
            more.Background=D.B("#94151411"); more.BorderBrush=D.B("#776656");more.Padding=new Thickness(14,8,14,8);
            stack.Children.Add(D.Margin(D.Row(more),0,23));
        }
        stack.VerticalAlignment=VerticalAlignment.Center;stack.HorizontalAlignment=HorizontalAlignment.Left;
        hero.Children.Add(D.Margin(stack,Edge,0,0,3));
        return hero;
    }
    void Landing(bool play,FrameworkElement below,double nominal) {
        double h=Math.Max(Short?(play?202:154):small?270:292,ViewHeight-(small?97:114)-nominal);
        // Limit cropping on tall displays and keep controls in reach on short ones.
        h=Math.Min(h,Math.Max(310,ViewWidth*.52));
        var hero=Hero(play,h);
        var grid=D.Stack(hero,below);
        content.Child=D.Scroll(grid);
    }
    internal void Welcome() {
        var browse=D.Btn("Browse",Browse,"folder");
        var title=D.Text(candidates.Count==0?"Find your installation":"Choose your installation",small?22:25,D.Paper,true,true);
        var below=D.Stack(candidates.Count==0?(UIElement)title:D.Between(title,browse));
        below.Children.Add(D.Margin(D.Text("Select RDR2.exe or an existing switcher’s installation.json. Close the game first.",14,D.Muted),0,4,0,16));
        if(candidates.Count==0) {
            var choose=D.Btn("Select RDR2.exe",Browse,"folder","primary");
            below.Children.Add(D.Box(D.Between(D.Text("No installation found automatically.",15,D.Muted),choose),16));
        }
        foreach(var c in candidates) {
            var item=c;
            bool found=System.IO.File.Exists(c.Folder+".StoryVault\\profile.json");
            var icon=D.Box(D.Icon(found?"park":"pc",23,D.Accent),10,"#352920","#4C392C");
            var details=D.Stack(D.Text(found?"Existing Story vault":"Red Dead Redemption 2",16,D.Paper,true),
                D.Margin(D.Single(c.Folder,14,D.Muted),0,3));
            var action=D.Btn(found?"Connect profile":"Set up game",()=>Connect(item),"right","primary");
            var folderRow=D.Between(D.Margin(icon,0,0,16),D.Margin(details,0,0,12),true);
            folderRow.VerticalAlignment=VerticalAlignment.Center;
            below.Children.Add(D.Margin(D.Box(D.Between(folderRow,action),17),0,0,0,9));
        }
        if(profile!=null)below.Children.Add(D.Btn("Back to my profile",()=>Navigate("Play"),"left","quiet"));
        Landing(false,D.Margin(below,Edge,13,Edge,18),candidates.Count>1?284:200);
    }
    void Browse() {
        var file=new OpenFileDialog{Title="Select RDR2.exe or installation.json",Filter="RDR2 or saved setup|RDR2.exe;installation.json|Applications|*.exe|Switcher setup|*.json",CheckFileExists=true};
        if(file.ShowDialog(this)!=true)return;
        string path=Launch.Resolve(file.FileName);
        string hint=path.IndexOf(@"\steamapps\common\",StringComparison.OrdinalIgnoreCase)>=0?Launch.Steam:Launch.Manual;
        Connect(new Candidate(path,hint));
    }
    void Connect(Candidate candidate) {
        var p=new Profile(candidate.Folder){Progress=Progress};
        if(p.InterruptedSetup) {
            Popup("Finish interrupted setup","Frontier will check the recovery record and return any uncommitted Story files to their original locations. Keep the game closed.","Recover",()=>Work("Recovering setup",p.RecoverSetup,()=>Connect(candidate)));
            return;
        }
        if(p.Exists) {
            Work("Connecting your profile",()=>{p.Load();remember(p.Game);},()=>{
                profile=p; changes=null;Navigate("Play");
            }); return;
        }
        setup=p; pickedStore=candidate.Uri; review=null;
        Navigate("Setup");
    }
    string Waiting() {return "Launch requested  ·  Switching locked for "+lastWait+" s";}
    void Play() {
        lastWait=profile.Wait;
        bool pending=profile.Pending, active=profile.Active;
        string state=pending?"Interrupted switch":active?"Story mods active":"Story mods parked";
        int enabled=active?profile.Tracked.Length:profile.Entries(false).Length;
        int disabled=profile.Entries(true).Length;
        string detail=playing?"RDR2 is running. Close it before switching.":lastWait>0?Waiting():pending?"Recover your files before launching.":enabled+(active?" active":" enabled")+"   ·   "+disabled+" disabled";
        var icon=D.Box(D.Icon(pending?"warning":active?"box":"park",26,pending||active?D.Accent:D.Green),12,pending||active?"#382A21":"#1B3028",pending||active?"#5B4030":"#2D473C",8);
        waitText=D.Text(detail,14,D.Muted);
        var text=D.Stack(D.Text(state,small?18:21,D.Paper,true),D.Margin(waitText,0,4));
        var status=D.Between(D.Margin(icon,0,0,16),text,true);
        var manage=D.Btn(pending?"Recover mods":active?"Park mods":"Manage mods",()=>{
            if(active||pending) RunMode("park");else Navigate("Mods");
        },pending?"refresh":active?"park":"box",pending?"primary":"");
        var check=D.Btn("Check files",Check,"shield");
        check.IsEnabled=!playing&&!pending && lastWait==0;
        manage.IsEnabled=(!playing&&lastWait==0)||(!pending&&!active);
        var actions=D.Row(check,D.Margin(manage,10));
        var upper=D.Between(D.Margin(status,0,0,10),actions);
        UIElement strip=null;
        if(pending) strip=Notice("Keep RDR2 closed. Recovery returns tracked items to storage.",null,null,"warning");
        else if(active) strip=Notice("Never join Online from Story. Exit RDR2 fully before parking mods.",null,null,"warning");
        else if(!playing&&lastWait==0&&profile.Leftovers().Length>0) strip=Notice("A parked mod has files left in the game folder.","Review leftovers",ReviewLeftovers,"warning");
        else if(changes!=null&&changes.Length>0) strip=Notice(changes.Length+" file changes found. Launch is blocked.","View changes",ShowChanges,"warning");
        else if(profile.CustomOnline) strip=Notice("Custom Online exceptions are active for this installation.","Review exceptions",ReviewExceptions,"warning");
        else if(profile.Exceptions) strip=Notice("Online is locked. Some files still need review.","Review exceptions",ReviewExceptions,"warning");
        else if(!profile.Verified) strip=Notice("Online is locked until you review a verified installation.","Review setup",()=>Navigate("Settings"),"lock");
        else strip=Notice(changes==null?"Online checks your local file list before launching.":"Checked files match your saved record.","Learn more",Help,"shield",true);
        var below=D.Stack(upper,D.Margin(D.Rule(),0,Short?10:20,0,Short?6:13),strip);
        Landing(true,D.Margin(below,Edge,Short?9:small?14:24,Edge,Short?6:16),Short?127:small?157:167);
    }
    FrameworkElement Notice(string caption,string link,Action click,string icon="info",bool neutral=false) {
        var left=D.Between(D.Margin(D.Icon(icon,18,neutral?D.Muted:D.Accent),0,0,10),D.Text(caption,14,D.Muted),true);
        left.VerticalAlignment=VerticalAlignment.Center;
        if(link==null){left.MinHeight=34;return left;}
        return D.Between(D.Margin(left,0,0,10),D.Btn(link,click,null,"link"));
    }
    void Check() {
        Work("Checking game files",()=>changes=profile.Check(),()=>{
            Navigate("Play");
            if(changes.Length!=0)ShowChanges();
            else Popup("File check complete","Files match the current profile."+(profile.CustomOnline?" Custom exceptions are active."+(profile.Approved(Profile.Lobby)?" Lobby configuration may vary.":""):profile.Verified?" A match cannot certify an unmodified game.":" Online stays locked until you review your installation."),"Done",null,null,"","shield");
        });
    }
    void ShowChanges() {
        var list=new ListBox{ItemsSource=changes,MaxHeight=230,FontSize=14};
        if(!Locked&&changes.Any(change=>profile.HasException(change.Substring(change.IndexOf("    ",StringComparison.Ordinal)+4)))) {
            Popup("An approved file changed","Check the changed or missing file before launching. Reapprove only a version you trust, or remove its exception.","Manage exceptions",ReviewExceptions,list,"Close","warning");
            return;
        }
        bool canPark=profile.Leftovers().Length>0;
        Popup("Changes since setup","Review the listed paths before launching. Verify the game through your store before saving a new record.",canPark?"Review leftovers":"Open settings",()=>{if(canPark)ReviewLeftovers();else Navigate("Settings");},list,"Close","warning");
    }
    void RunMode(string action) {
        if(action=="online"&&!profile.OnlineAvailable) {
            Popup("Online is locked","Park Story mods, inspect flagged items and verify the game through your store. Review the file list and any custom exceptions in Settings.","Open settings",()=>Navigate("Settings"),null,"Back","lock"); return;
        }
        if(action!="park"&&profile.Leftovers().Length>0){ReviewLeftovers();return;}
        bool park=action=="park", recovering=profile.Pending,story=action=="story",manual=profile.Uri==Launch.Manual;
        Action run=()=>Work(park?"Parking Story mods":story?"Preparing Story Mode":"Preparing Online",()=>profile.Run(action),()=>{
            changes=null;Navigate("Play");
            if(park) Popup(recovering?"Recovery complete":"Story mods parked","Tracked files are back in storage. No game was launched.","Done",null,null,"","check");
            else Popup(manual?"Files prepared":"Launch requested",(manual?"Open the game yourself. ":"")+(story?"Select Story in the menu. Never enter Online from this session. Exit the game fully before parking mods.":"Select Online in the menu. Tracked mods are parked. A local file check cannot guarantee account safety."),"Done",null,null,"","check");
        });
        if(park) {run();return;}
        string mode=story?"Story Mode":profile.CustomOnline?"Online (custom)":"Online";
        Popup((manual?"Prepare ":"Launch ")+mode+"?",story?
            (profile.Legacy?"Legacy profile. Frontier uses the saved file list without running older scripts.\n\n":"")+"Frontier activates enabled Story mods. Only use trusted files. Choose Story in the game menu and exit RDR2 fully before switching.":
            (profile.CustomOnline?"Approved files stay in the game. This does not guarantee a private lobby or account safety.\n\n":"")+
            "Frontier parks tracked Story items and checks game files against your local record. Close external mod tools. A match cannot guarantee account safety.",
            manual?"Prepare files":"Launch "+mode,run,null,"Cancel",story?"play":"shield");
    }
}
}
