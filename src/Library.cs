using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using D=Frontier.Design;
using F=Frontier.Files;
namespace Frontier {
internal sealed partial class Shell {
    Action reloadMods;
    bool Locked {get{return playing||profile.Active||profile.Pending||profile.Wait>0;}}
    void ModsPage() {
        var folder=D.Btn("Open mods folder",()=>{profile.Ready();Folder(profile.Mods);},"folder","primary");
        folder.IsEnabled=!Locked;
        var head=PageTitle("Mods & files",Locked?"Park your mods and wait for any pending launch before editing.":"Add extracted mods to the Story folder. Keep shared loaders enabled together.",folder);
        var search=D.Input("Search names and labels");
        var list=FileList("Story mods and game files");
        string filter="Story mods";
        var items=new List<ReviewRow>();
        var filters=D.Row();
        var count=D.Text("",14,D.Muted);
        var nothing=D.Text("No matching items.",16,D.Muted);nothing.HorizontalAlignment=HorizontalAlignment.Center;
        var center=new Grid();center.Children.Add(list);center.Children.Add(nothing);
        Action draw=()=>{
            var rows=items.Where(x=>(filter=="All files"||filter=="Story mods"&&x.Movable||
                filter=="Unknown"&&x.Note=="Unknown"||x.Movable&&(filter==x.State||filter=="Enabled"&&x.State=="Active")||
                filter=="Changes"&&(x.State=="Added"||x.State=="Missing"||x.State=="Changed"))&&
                x.ToString().IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            list.ItemsSource=rows;
            count.Text=rows.Length+(rows.Length==1?" item":" items");
            nothing.Visibility=rows.Length==0?Visibility.Visible:Visibility.Collapsed;
            nothing.Text=filter=="Story mods"&&!items.Any(x=>x.Movable)?"Open the mods folder to add your first Story mod.":
                filter=="Changes"&&changes==null?"Choose Check files to compare file contents.":"No matching items.";
            foreach(Button b in filters.Children)b.Background=D.B((string)b.Tag==filter?"#503325":D.Clear);
        };
        reloadMods=()=>{
            var selected=list.SelectedItem as ReviewRow;
            LoadLibrary(items,filter=="All files"||filter=="Unknown");
            draw();
            if(selected!=null)list.SelectedItem=items.FirstOrDefault(r=>r.Name==selected.Name&&r.State==selected.State);
        };
        foreach(string choice in new[]{"Story mods","Enabled","Disabled","All files","Unknown","Changes"}) {
            string selected=choice;
            var b=D.Btn(choice,()=>{filter=selected;reloadMods();},null,"bare");b.Tag=choice;
            b.FontSize=13;b.Padding=new Thickness(8,4,8,4);filters.Children.Add(b);
        }
        search.TextChanged+=(s,e)=>draw();
        var labelButton=D.Btn("Edit label",()=>{
            var item=(ReviewRow)list.SelectedItem;
            var edit=D.Input("Custom label",64);edit.Text=F.Str(profile.Labels(),F.Key(item.Name));
            Popup("Edit label","Display name for "+item.Name+" across all players. Leave blank to restore automatic recognition.","Save label",
                ()=>{string value=edit.Text;Work("Saving label",()=>profile.Label(item.Name,value),reloadMods);},edit);
        },"tag");
        var toggle=D.Btn("Disable",()=>{
            var item=(ReviewRow)list.SelectedItem;
            bool enable=item.State=="Disabled";
            Popup((enable?"Enable":"Disable")+" this item?",item.Name+"\n\nThis moves the whole item to the "+(enable?"enabled":"disabled")+" folder for "+profile.Player+". Check any dependencies before launching.",
                enable?"Enable":"Disable",()=>Work("Moving Story item",()=>profile.Toggle(item.Name,enable),reloadMods),null,"Cancel","box");
        });
        labelButton.IsEnabled=toggle.IsEnabled=false;
        list.SelectionChanged+=(s,e)=>{
            var item=list.SelectedItem as ReviewRow;
            labelButton.IsEnabled=item!=null&&!Locked;
            toggle.IsEnabled=labelButton.IsEnabled&&item.Movable;
            string action=item!=null&&item.State=="Disabled"?"Enable":"Disable";
            toggle.Content=action;System.Windows.Automation.AutomationProperties.SetName(toggle,action);
        };
        reloadMods();
        var refresh=D.Btn("Refresh",Refresh,"refresh","quiet");
        var check=D.Btn("Check files",()=>Work("Checking game files",()=>changes=profile.Check(),()=>{
            filter="Changes";search.Clear();reloadMods();
            if(changes.Length==0)Popup("File check complete","The game files match your saved record. Any approved exceptions still apply.","Done",null,null,"","shield");
        }),"shield");
        check.IsEnabled=!playing&&!profile.Pending&&profile.Wait==0;
        var bottomRow=D.Between(D.Row(count,D.Margin(refresh,10)),D.Row(check,D.Margin(labelButton,10),D.Margin(toggle,10)));
        var foot=D.Stack(D.Margin(bottomRow,0,14),D.Margin(D.Text("Toggle top-level Story items only. Check files compares the game with your saved record.",13,D.Faint),0,10));
        ListPage(D.Stack(head,SearchRow(search,filters)),FileTable(center,"FILE OR FOLDER","LABEL","STATUS"),foot);
    }
    void PlayersPage() {
        var title=PageTitle("Players & backups",Locked?"Park Story mods and wait for any pending launch to manage collections.":"Each player has a separate Story collection. Game files and launch settings are shared.");
        var active=D.Text("Current player",14,D.Muted,true);
        var choose=D.Btn("Switch player",()=>{
            var names=profile.Players();
            var list=new ListBox{ItemsSource=names,SelectedItem=profile.Player,MaxHeight=220};
            Popup("Switch player","Select a collection for your next Story session.","Select player",()=>{
                string player=list.SelectedItem as string;
                if(player!=null)Work("Switching player",()=>profile.SelectPlayer(player),()=>Navigate("Players"));
            },list,"Cancel","user");
        },"down");
        var create=D.Btn("New player",()=>NewPlayer(null),"plus","primary");
        var card=D.Box(D.Between(D.Stack(active,D.Margin(D.Single(profile.Player,22,D.Paper,true),0,3)),D.Row(choose,D.Margin(create,10))),18);
        var backup=D.Btn("Back up now",()=>{
            Popup("Back up this collection?","Frontier copies "+profile.Player+"’s enabled and disabled Story files to the local vault and verifies the copy. Make sure there’s enough free space. Game saves are separate.","Back up",()=>Work("Copying and verifying files",profile.Backup,()=>{
                Navigate("Players");Popup("Backup verified","Your local copy is listed under Backups. Keep a separate copy on another drive for protection against drive failure.");
            }),null,"Cancel","park");
        },"park");
        var backups=profile.Backups();
        var listBox=new ListBox{ItemsSource=backups.Select(BackupTitle).ToArray(),MaxHeight=155,MinHeight=66};
        var restore=D.Btn("Restore as new player",()=>NewPlayer(backups[listBox.SelectedIndex]),"refresh");
        restore.IsEnabled=false;
        listBox.SelectionChanged+=(s,e)=>restore.IsEnabled=!Locked&&listBox.SelectedItem!=null;
        var backupTitle=D.Between(D.Text("Backups",22,D.Paper,true,true),backup);
        var note=D.Text("Verified copies include enabled and disabled Story files. Restoring keeps existing players intact.",14,D.Muted);
        var empty=D.Box(D.Text("No backups yet.",15,D.Muted),22);
        var actions=D.Between(D.Row(D.Btn("Open vault",()=>Folder(profile.Vault),"folder","quiet")),restore);
        create.IsEnabled=backup.IsEnabled=!Locked;choose.IsEnabled=!Locked&&profile.Players().Length>1;
        Page(D.Stack(title,card,D.Margin(backupTitle,0,25,0,6),note,D.Margin(backups.Length==0?empty:D.Box(listBox,0),0,14,0,14),actions));
    }
    string BackupTitle(string file) {
        if(file.StartsWith("Backup-",StringComparison.OrdinalIgnoreCase)) {
            try {
                var path=F.Join(F.Join(profile.Vault,"Backups"),F.Name(file));
                F.Folder(path);
                var manifest=F.Load(F.Join(path,"manifest.json"));
                var when=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Convert.ToInt64(F.Get(manifest,"created")));
                return F.Str(manifest,"player","Default")+"     ·     "+when.ToLocalTime().ToString("f");
            } catch { return file+"     ·     Cannot read manifest"; }
        }
        const string format="yyyyMMdd-HHmmss-fffffff";
        DateTime utc;
        if(file.Length>10+format.Length && DateTime.TryParseExact(file.Substring(9,format.Length),format,System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal,out utc))
            return file.Substring(10+format.Length)+"     ·     "+utc.ToLocalTime().ToString("f");
        return file;
    }
    void NewPlayer(string backup) {
        var name=D.Input("New player name",32);
        Popup(backup==null?"New player":"Restore backup",backup==null?"Name the new, empty collection. This will become your active player.":"Name the new player for this copy. Existing collections and game saves stay in place.",
            backup==null?"Create player":"Restore",()=>{
                string player=name.Text.Trim();
                Work(backup==null?"Creating player":"Restoring and verifying files",()=>profile.CreatePlayer(player,backup),()=>Navigate("Players"));
            },name,"Cancel","user");
    }
}
}
