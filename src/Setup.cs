using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
using D=Frontier.Design;
using F=Frontier.Files;
namespace Frontier {
internal sealed partial class Shell {
    StackPanel PageTitle(string name,string description,UIElement action=null) {
        var h=D.Text(name,small?27:32,D.Paper,true,true);
        var head=D.Stack(action==null?(UIElement)h:D.Between(h,action),D.Margin(D.Text(description,15,D.Muted),0,7));
        return D.Margin(head,0,0,0,small?17:24);
    }
    void Page(UIElement body) {
        content.Child=D.Scroll(D.Margin((FrameworkElement)body,Edge,small?19:32,Edge,25));
    }
    void ListPage(UIElement top,FrameworkElement center,UIElement foot) {
        var dock=new DockPanel();
        DockPanel.SetDock(top,Dock.Top);DockPanel.SetDock(foot,Dock.Bottom);
        dock.Children.Add(top);dock.Children.Add(foot);dock.Children.Add(center);
        // Keep the file list as the only scroll region. Actions stay reachable.
        content.Child=D.Margin(dock,Edge,small||Short?12:26,Edge,small||Short?10:16);
    }
    FrameworkElement Section(string title,string text,UIElement action,string icon) {
        var words=D.Stack(D.Text(title,16,D.Paper,true),D.Margin(D.Text(text,14,D.Muted),0,4));
        var desc=D.Between(D.Margin(D.Icon(icon,22,D.Accent),0,0,15),D.Margin(words,0,0,18),true);
        return D.Margin(D.Box(action==null?desc:D.Between(desc,action),small?14:21),0,0,0,12);
    }
    void SettingsPage() {
        var title=PageTitle("Settings","Game files, launch preferences and Online checks.",D.Btn("Refresh",Refresh,"refresh"));
        var store=Section(Launch.Display(profile.Uri),profile.Uri==Launch.Manual?"Frontier prepares files. You launch RDR2 yourself.":"Frontier requests a launch through this store.",D.Btn("Change store",()=>StorePicker(true)),"pc");
        var flags=Profile.Flags(profile.Base);
        string warning=profile.Verified?"Frontier checks files before each Online launch.":"Verify files in your store before enabling Online.";
        if(profile.CustomOnline)warning="Approved paths stay in the game. This custom configuration cannot guarantee account safety.";
        if(flags.Length>0)warning+=" Flagged paths include "+String.Join(", ",flags.Take(3))+".";
        var record=Section(profile.CustomOnline?"Custom Online":profile.Verified?"Online checks enabled":"Story only",warning,
            D.Btn("Review files",()=>{setup=profile;pickedStore=profile.Uri;review=null;ScanReview();},"shield"),profile.OnlineAvailable?"shield":"lock");
        int saved=profile.ExceptionKeys.Length;
        var exceptions=Section("Online exceptions",saved==0?"Approve individual add-on files for this installation.":saved+(saved==1?" file saved":" files saved")+"  ·  Add, reapprove or remove individual files.",D.Btn("Manage exceptions",ReviewExceptions,"shield"),"tag");
        var folder=Section("Game folder",profile.Game,D.Btn("Open folder",()=>Folder(profile.Game),"folder"),"folder");
        var change=Section("Switch installation","Connect another game folder. Your current vault stays in place.",
            D.Btn("Switch",()=>{profile.Ready();Navigate("Welcome");},"right"),"refresh");
        var note=Notice("Profile, vault, store and file check details","Details",Details);
        Page(D.Stack(title,folder,exceptions,record,store,change,D.Margin(note,0,5)));
    }
    void SetupPage() {
        bool known=setup.Exists;
        var title=PageTitle(known?"Review installation":"Set up Frontier","Close RDR2 and let any store updates finish before continuing.",D.Btn("Back",()=>Navigate(known?"Settings":"Welcome"),"left","quiet"));
        var where=Section("Game folder",setup.Game,known?null:D.Btn("Browse",Browse,"folder"),"folder");
        string desc="Prepare only lets you start the game yourself.";
        if(pickedStore=="epic")desc="Choose the RDR2 desktop shortcut created by Epic Games.";
        else if(Launch.IsEpic(pickedStore))desc="Your Epic desktop shortcut is connected.";
        else if(pickedStore==Launch.Steam)desc="Launch using the RDR2 entry in your Steam library.";
        else if(pickedStore==Launch.Rockstar)desc="Launch using PlayRDR2.exe in this installation.";
        var store=Section(pickedStore=="epic"?"Epic Games":Launch.Display(pickedStore),desc,D.Btn(pickedStore=="epic"?"Select store":"Change store",()=>StorePicker(false),"down"),"pc");
        var info=Section("Before scanning","Back up your mods and saves. Frontier suggests Story items by name. You’ll review the list before any files move.",null,"info");
        var scan=D.Btn("Scan and review",()=>{if(pickedStore=="epic")StorePicker(false);else ScanReview();},"right","primary");
        scan.HorizontalAlignment=HorizontalAlignment.Right;
        Page(D.Stack(title,where,store,info,D.Margin(scan,0,8)));
    }
    void StorePicker(bool change) {
        string current=change?profile.Uri:pickedStore;
        var list=D.Stack();
        foreach(string uri in new[]{Launch.Steam,"epic",Launch.Rockstar,Launch.Manual}) {
            string choice=uri;
            string label=choice=="epic"?"Epic Games  ·  Choose shortcut":Launch.Display(choice);
            var b=D.Btn(label,()=>{
                string next=choice;
                if(choice=="epic") {
                    var file=new OpenFileDialog{Title="Select the RDR2 desktop shortcut created by Epic",InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Filter="Epic Games desktop shortcut|*.url"};
                    if(file.ShowDialog(this)!=true)return;
                    try {next=Launch.Shortcut(file.FileName);}catch(Exception e){MessageBox.Show(this,e.Message,"Epic shortcut");return;}
                }
                CloseOverlay();
                if(change)Work("Updating store",()=>profile.ChangeStore(next),()=>Navigate("Settings"));
                else {pickedStore=next;Navigate("Setup");}
            },current==choice||choice=="epic"&&Launch.IsEpic(current)?"check":"pc");
            b.HorizontalContentAlignment=HorizontalAlignment.Left;
            list.Children.Add(D.Margin(b,0,0,0,8));
        }
        Popup("Choose a store","Select the store that owns this installation. For Epic, create an RDR2 desktop shortcut from your library first.","Cancel",null,list);
    }
    void ScanReview() {
        Work("Scanning your installation",()=>review=setup.InspectSetup(),()=>Navigate("Review"));
    }
    internal sealed class ReviewRow {
        public string Name {get;set;}
        public string Note {get;set;}
        public string State {get;set;}
        public bool Movable {get;set;}
        public bool Picked {get;set;}
        public bool Attention {get;set;}
        public string Color {get;set;}
        public override string ToString() {return Name+" "+State+" "+Note;}
    }
    const string rowTemplate=@"<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
      <Grid>
        <Grid.ColumnDefinitions><ColumnDefinition Width='1.55*'/><ColumnDefinition Width='*'/><ColumnDefinition Width='96'/></Grid.ColumnDefinitions>
        <TextBlock Grid.Column='0' Text='{Binding Name}' TextTrimming='CharacterEllipsis' ToolTip='{Binding Name}' Margin='0,0,12,0'/>
        <TextBlock Grid.Column='1' Text='{Binding Note}' Foreground='#C9C0B2' TextTrimming='CharacterEllipsis' ToolTip='{Binding Note}' Margin='0,0,12,0'/>
        <TextBlock Grid.Column='2' Text='{Binding State}' HorizontalAlignment='Right' Foreground='{Binding Color}' FontWeight='SemiBold'/>
      </Grid></DataTemplate>";
    ListBox FileList(string label) {
        var list=new ListBox{FontSize=14,ItemTemplate=(DataTemplate)XamlReader.Parse(rowTemplate)};
        AutomationProperties.SetName(list,label);
        return list;
    }
    FrameworkElement FileTable(UIElement content,string what,string detail,string status) {
        var head=new Grid{Margin=new Thickness(14,8,14,8)};
        head.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.55,GridUnitType.Star)});
        head.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        head.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(96)});
        foreach(string label in new[]{what,detail,status}) {
            var text=D.Text(label,12,"#D9C2A7",true);
            Grid.SetColumn(text,head.Children.Count);head.Children.Add(text);
            if(label==status)text.HorizontalAlignment=HorizontalAlignment.Right;
        }
        var header=new Border{Child=head,Background=D.B("#2A2622"),CornerRadius=new CornerRadius(6,6,0,0),BorderThickness=new Thickness(0,0,0,1),BorderBrush=D.B(D.Line)};
        var frame=new DockPanel();
        DockPanel.SetDock(header,Dock.Top);frame.Children.Add(header);frame.Children.Add(content);
        return D.Box(frame,0);
    }
    Grid SearchRow(TextBox search,FrameworkElement buttons) {
        var label=D.Text("Search",14,D.Muted,true);
        return D.Margin(D.Between(D.Margin(D.Between(D.Margin(label,0,0,10),search,true),0,0,12),buttons),0,0,0,14);
    }
    void ReviewPage() {
        var head=PageTitle("Review game files","Select an item and choose Park or Keep. Entire folders move when you save.",D.Btn("Back",Back,"left","quiet"));
        var search=D.Input("Filter game files");
        var list=FileList("Game files and proposed moves");
        var empty=D.Text("No files in this view.",15,D.Muted);empty.HorizontalAlignment=HorizontalAlignment.Center;
        var table=new Grid();table.Children.Add(list);table.Children.Add(empty);
        var summary=D.Text("",14,D.Muted);
        var count=D.Text("",14,D.Accent,true);
        var flags=D.Text("",14,D.Muted);
        var toggle=D.Btn("Park / Keep",null,"park");
        var next=D.Btn("Continue",ConfirmReview,"right","primary");
        string filter="Top level";
        var filters=D.Row();
        var all=new List<ReviewRow>();
        var differences=new Dictionary<string,string>();
        foreach(string diff in review.Changes) {
            int idx=diff.IndexOf("    ",StringComparison.Ordinal);differences[diff.Substring(idx+4)]=diff.Substring(0,idx);
        }
        foreach(string key in review.Scan.Keys.Union(differences.Keys).OrderBy(k=>k.Contains("/")?2:Profile.Suggest(k)!=""?0:1).ThenBy(k=>k,F.CI)) {
            string reason=Profile.Recognize(key),change;
            bool changed=differences.TryGetValue(key,out change);
            bool allowed=review.Scan.ContainsKey(key) && !key.Contains("/") && !F.Protected(key);
            if(allowed)try{F.Mod(key);}catch{allowed=false;}
            all.Add(new ReviewRow{Name=key,Note=changed?change+(reason==""?"":" · "+reason):reason!=""?reason:!allowed?"Game file":((object[])review.Scan[key]).Length==1?"Folder":"File",Movable=allowed});
        }
        Action refresh=()=>{
            var flagged=review.Flags;
            foreach(var row in all) {
                bool picked=review.Selected.Contains(F.Root(row.Name));
                row.Picked=picked;
                row.State=!review.Scan.ContainsKey(row.Name)?"Missing":picked?"Park":Profile.Flagged(row.Name)?"Flagged":"Keep";
                row.Color=picked?D.Green:row.State=="Keep"?D.Muted:D.Accent;
            }
            var rows=all.Where(r=>filter=="All files"||filter=="Top level"&&!r.Name.Contains("/")||filter=="Changes"&&differences.ContainsKey(r.Name)||filter=="Flagged"&&flagged.Contains(r.Name,F.CI))
                .Where(r=>r.ToString().IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            var current=list.SelectedItem;
            list.ItemsSource=rows;
            empty.Visibility=rows.Length==0?Visibility.Visible:Visibility.Collapsed;
            if(current!=null && rows.Contains(current))list.SelectedItem=current;
            count.Text=review.Selected.Count+" to park";
            summary.Text=rows.Length+" shown   ·   "+differences.Count+" changes";
            flags.Text=flagged.Length==0?"Review unknown files before saving.":flagged.Length+" flagged  ·  Review exceptions";
            foreach(Button b in filters.Children)b.Background=D.B((string)b.Tag==filter?"#503325":D.Clear);
        };
        foreach(string choice in new[]{"Top level","Changes","Flagged","All files"}) {
            string selected=choice;
            var btn=D.Btn(choice,()=>{filter=selected;refresh();},null,"bare");btn.Tag=choice;
            if(verySmall)btn.Padding=new Thickness(6,6,6,6);filters.Children.Add(btn);
        }
        toggle.IsEnabled=false;
        list.SelectionChanged+=(s,e)=>toggle.IsEnabled=list.SelectedItem!=null&&((ReviewRow)list.SelectedItem).Movable;
        Action pick=()=>{
            var item=list.SelectedItem as ReviewRow;
            if(item==null||!item.Movable)return;
            if(!review.Selected.Remove(item.Name))review.Selected.Add(item.Name);
            refresh();
        };
        toggle.Click+=(s,e)=>pick();
        list.MouseDoubleClick+=(s,e)=>pick();
        search.TextChanged+=(s,e)=>refresh();
        refresh();
        var foot=D.Stack(D.Margin(D.Between(summary,count),0,10,0,12),D.Between(D.Margin(flags,0,0,10),D.Row(toggle,D.Margin(next,10))));
        ListPage(D.Stack(head,SearchRow(search,filters)),FileTable(table,"RELATIVE PATH","IDENTIFICATION","ACTION"),foot);
    }
    void ConfirmReview() {
        var flagged=review.Flags;
        var consent=D.Text("I verified the game in my store and removed all add-ons. Enable Online checks.",14,D.Paper,true);
        consent.MaxWidth=414;
        var confirm=new CheckBox{Content=consent,
            Foreground=D.B(D.Paper),VerticalContentAlignment=VerticalAlignment.Center,IsChecked=false};
        AutomationProperties.SetName(confirm,consent.Text);
        var names=review.Selected.OrderBy(x=>x,F.CI).ToArray();
        var moveList=names.Length==0?null:new ListBox{ItemsSource=names,MaxHeight=125,Margin=new Thickness(0,0,0,14)};
        var panel=D.Stack(moveList,flagged.Length==0?(UIElement)confirm:D.Text("Online requires approvals for flagged files. Found "+String.Join(", ",flagged.Take(4))+".",14,D.Accent));
        var removed=review.Previous==null?0:setup.ExceptionKeys.Count(k=>review.Selected.Contains(F.Root(k)));
        string description=(names.Length==0?"No Story files will move.":"These "+names.Length+" top-level items will move to Story Mods. Folders move with all their contents.")+
            " The remaining files become your local record."+(review.Previous!=null?" Frontier backs up your profile and keeps existing approvals for files left in place.":"")+
            (removed>0?" Parking these items will remove "+removed+(removed==1?" exception.":" exceptions."):"")+" A local scan cannot certify a clean game.";
        Popup("Save this file list?",description,"Save profile",()=>{
            bool verified=flagged.Length==0&&confirm.IsChecked==true;
            Work("Saving your profile",()=>{
                setup.Commit(review,pickedStore,verified);
                remember(setup.Game);
            },()=>{
                profile=setup;review=null;changes=null;
                if(!candidates.Any(c=>F.Same(c.Folder,profile.Game)))candidates.Add(new Candidate(profile.Game,profile.Uri));
                Navigate("Play");
                Popup("Profile saved",names.Length+" Story items parked. "+(profile.CustomOnline?"Custom exceptions are saved. Frontier checks every approved file at launch.":profile.Verified?"Online will check your local record before launch.":"Online is locked. You can review files and exceptions in Settings."),"Done",null,null,"","check");
            });
        },panel,"Go back","shield");
    }
}
}
