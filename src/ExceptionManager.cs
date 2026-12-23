using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using F=Frontier.Files;
using D=Frontier.Design;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace Frontier {
internal sealed partial class Shell {
    internal Map exceptionFiles;
    internal Func<string> pickExceptionFile {get;set;}
    bool choosingException;
    string exceptionFocus,exceptionResult="",exceptionFilter="All",exceptionSearch="";
    void ReviewExceptions() {
        if(page!="Exceptions"){exceptionFocus=null;exceptionFilter="All";exceptionSearch="";}
        exceptionResult="";exceptionFiles=null;
        if(Locked){Navigate("Exceptions");return;}
        Work("Checking Online exceptions",()=>exceptionFiles=profile.ReadExceptionInventory(),()=>{
            changes=profile.Differences(exceptionFiles);
            Navigate("Exceptions");
        },error=>{
            if(profile.Data==null){Failure(error);return;}
            Navigate("Exceptions");
            Popup("Couldn’t complete the scan",error.Message+"\n\nSaved approvals are shown without a file check. Fix the problem and rescan before launching.","Close",null,null,"","warning");
        });
    }
    List<ReviewRow> ExceptionRows() {
        var rows=new List<ReviewRow>();
        var saved=new HashSet<string>(profile.ExceptionKeys,F.CI);
        var candidates=new HashSet<string>(saved,F.CI);
        candidates.UnionWith(profile.RequiredFiles());
        var diffs=new Dictionary<string,string>();
        if(exceptionFiles!=null)foreach(string change in profile.Differences(exceptionFiles)) {
            int i=change.IndexOf("    ",StringComparison.Ordinal);
            string key=change.Substring(i+4);
            diffs[key]=change.Substring(0,i);candidates.Add(key);
        }
        foreach(string key in candidates) {
            object[] item=exceptionFiles==null?null:F.Get(exceptionFiles,key) as object[];
            bool pin=saved.Contains(key),valid=profile.Approved(key);
            bool regular=item!=null && (string)item[0]=="file";
            bool folder=item!=null&&(string)item[0]=="dir";
            bool eligible=Profile.CanApprove(key);
            if(!pin&&folder&&candidates.Any(k=>k.StartsWith(key+"/",StringComparison.Ordinal)))continue;
            string state,detail,delta;
            diffs.TryGetValue(key,out delta);
            string recognized=Profile.Recognize(key);
            if(exceptionFiles==null){state=pin?"Saved":"Unchecked";detail="Rescan to check";}
            else if(valid&&key==Profile.Lobby&&(regular||item==null)){state="Flexible";detail="Lobby Manager";}
            else if(item==null){state="Missing";detail=pin?"Saved exception":"Review game files";}
            else if(folder && pin && valid && delta==null){state="Approved";detail="Legacy folder record";}
            else if(!regular||!eligible){state="Blocked";detail="Review game files";}
            else if(pin&&!valid){state="Review";detail="Invalid approval";}
            else if(pin&&delta!=null){state="Changed";detail="New hash detected";}
            else if(pin){state="Approved";detail="SHA-256  ·  "+((string)item[2]).Substring(0,12);}
            else {state=delta=="Added"?"New file":delta??"Review";detail=recognized==""?"No approval":recognized;}
            bool ok=state=="Approved"||state=="Flexible";
            rows.Add(new ReviewRow{Name=key,Note=detail,State=state,Picked=pin,Movable=eligible&&regular&&!ok,Attention=!ok&&exceptionFiles!=null,
                Color=ok?D.Green:exceptionFiles==null?D.Muted:D.Accent});
        }
        return rows.OrderByDescending(r=>r.Attention).ThenBy(r=>r.Name,F.CI).ToList();
    }
    void ExceptionsPage() {
        var rows=ExceptionRows();
        int saved=profile.ExceptionKeys.Length;
        bool locked=Locked;
        var back=D.Btn("Back",Back,"left","quiet");
        var add=D.Btn("Add exception",PickException,"plus","primary");
        var refresh=D.Btn("Rescan",ReviewExceptions,"refresh","quiet");
        add.IsEnabled=!locked;refresh.IsEnabled=!locked;
        var title=PageTitle("Online exceptions",locked?"Close RDR2, wait for any launch to finish and park Story mods to edit.":"Approvals apply to all players on this installation. Each file is checked at launch.",D.Row(back,D.Margin(add,8)));
        var list=FileList("Online exceptions and files to review");
        var search=D.Input("Search exceptions");
        search.Text=exceptionSearch;
        var filters=D.Row();
        var nothing=D.Text("",14,D.Muted);nothing.TextAlignment=TextAlignment.Center;
        var emptyTitle=D.Text("",small?17:20,D.Paper,true,true);emptyTitle.HorizontalAlignment=HorizontalAlignment.Center;
        var emptyIcon=D.Icon("shield",26,D.Accent);emptyIcon.HorizontalAlignment=HorizontalAlignment.Center;
        var empty=D.Stack(emptyIcon,D.Margin(emptyTitle,0,7,0,4),nothing);
        empty.VerticalAlignment=VerticalAlignment.Center;empty.HorizontalAlignment=HorizontalAlignment.Center;
        var middle=new Grid();middle.Children.Add(list);middle.Children.Add(empty);
        var count=D.Single("",14,D.Muted,true);
        var note=D.Single("",13,D.Muted);
        var approve=D.Btn("Approve file",()=>PreviewRule(((ReviewRow)list.SelectedItem).Name),"shield");
        var remove=D.Btn("Remove",()=>ConfirmRemove(((ReviewRow)list.SelectedItem).Name),"min");
        Action selection=()=>{
            var row=list.SelectedItem as ReviewRow;
            approve.IsEnabled=!locked&&row!=null&&row.Movable;
            remove.IsEnabled=!locked&&row!=null&&row.Picked;
            var name=row!=null&&row.Picked?"Reapprove":"Approve file";
            approve.Content=D.Row(D.Icon("shield",17,D.Paper),D.Margin(D.Text(name,14,D.Paper,true),8));
            AutomationProperties.SetName(approve,name);
            string message=exceptionFiles==null?"File status hasn’t been checked. Rescan before launching.":
                row==null?"Select a file to manage it. Only approve files you trust.":
                row.State=="Flexible"?"Lobby Manager may change, remove or recreate this file.":
                row.State=="Blocked"?"Check this path in Settings → Review files. You cannot approve a whole folder or a protected file.":
                row.State=="Missing"?"Restore this file or remove its approval. Missing game files still block launch.":
                row.State=="Approved"?"Approved for its current contents. Select Remove to revoke this approval.":
                row.Picked?"The file needs fresh approval before Online can use it.":"Check the file and its origin before approving it.";
            note.Text=exceptionResult!=""?exceptionResult:message;
            note.ToolTip=note.Text;
            note.Foreground=D.B(exceptionResult!=""?D.Green:D.Muted);
        };
        Action draw=()=>{
            var shown=rows.Where(r=>(exceptionFilter=="All"||exceptionFilter=="Saved"&&r.Picked||
                exceptionFilter=="Needs review"&&r.Attention)&&r.ToString().IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            list.ItemsSource=shown;
            empty.Visibility=shown.Length==0?Visibility.Visible:Visibility.Collapsed;
            bool clear=exceptionFilter=="Needs review"&&search.Text==""&&exceptionFiles!=null;
            emptyTitle.Text=clear?"No files need review":rows.Count==0?"No saved exceptions":"No matching files";
            nothing.Text=locked?"Return after parking Story mods and closing RDR2.":clear?"Frontier checks the files again before launch.":
                rows.Count==0?"Add an exception to approve a specific file in your game folder.":"Change your search or try a different filter.";
            count.Text=saved+" saved  ·  "+(exceptionFiles==null?"unchecked":rows.Count(r=>r.Attention)+" to review");
            count.ToolTip=count.Text;
            foreach(Button button in filters.Children)button.Background=D.B((string)button.Tag==exceptionFilter?"#503325":D.Clear);
            var focus=shown.FirstOrDefault(r=>r.Name==exceptionFocus);
            list.SelectedItem=focus;
            if(focus!=null)list.ScrollIntoView(focus);
            selection();
        };
        foreach(string filter in new[]{"All","Saved","Needs review"}) {
            string choice=filter;
            var b=D.Btn(choice,()=>{exceptionFilter=choice;exceptionResult="";draw();},null,"bare");
            b.Tag=choice;b.Padding=new Thickness(10,5,10,5);filters.Children.Add(b);
        }
        search.TextChanged+=(s,e)=>{exceptionSearch=search.Text;exceptionResult="";draw();};
        list.SelectionChanged+=(s,e)=>{
            var current=list.SelectedItem as ReviewRow;
            if(current!=null&&exceptionFocus!=current.Name) {
                exceptionFocus=current.Name;exceptionResult="";
            }
            selection();
        };
        draw();
        var controls=D.Between(D.Margin(count,0,0,8),D.Row(refresh,D.Margin(remove,8),D.Margin(approve,8)));
        var foot=D.Stack(D.Margin(controls,0,12),D.Margin(note,0,8));
        ListPage(D.Stack(title,SearchRow(search,filters)),FileTable(middle,"GAME FOLDER PATH","DETAILS","STATUS"),foot);
    }
    void PickException() {
        string filename=null;
        try {
            choosingException=true;
            if(pickExceptionFile!=null)filename=pickExceptionFile();
            else {
                var picker=new OpenFileDialog{Title="Choose one file in your RDR2 folder",InitialDirectory=profile.Game,
                    Filter="All files|*.*",CheckFileExists=true,CheckPathExists=true,DereferenceLinks=false,Multiselect=false,RestoreDirectory=true};
                if(picker.ShowDialog(this)==true)filename=picker.FileName;
            }
            if(String.IsNullOrEmpty(filename))return;
            PreviewRule(profile.RelativeGameFile(filename));
        } catch(Exception e){ExceptionError(e);}
        finally {choosingException=false;}
    }
    void ExceptionError(Exception error) {
        Popup("Couldn’t update this exception",error.Message+"\n\nRescan before trying again.","Close",null,null,"","warning");
    }
    void PreviewRule(string key) {
        ExceptionReview review=null;
        Work("Checking the selected file",()=>review=profile.PreviewException(key),()=>{
            bool replace=review.Replacing;
            string restriction=key==Profile.Lobby?"Lobby Manager may change, remove or recreate this exact file.":
                "If this file changes, you’ll need to approve it again.";
            string warning="Only approve files you trust. "+restriction+" This changes Frontier’s local checks and cannot guarantee account safety.";
            var path=D.Text(key,15,D.Paper,true);
            var hash=D.Text(review.Hash,13,D.Muted);
            hash.FontFamily=new System.Windows.Media.FontFamily("Consolas");
            var contents=D.Stack(path,D.Margin(D.Text("SHA-256  ·  "+Convert.ToInt64(review.Fingerprint[1]).ToString("N0")+" bytes",12,D.Accent,true),0,10,0,3),hash);
            var previous=profile.ExceptionValue(key) as object[];
            if(previous!=null&&previous.Length==3&&previous[2] is string) {
                contents.Children.Add(D.Margin(D.Text("Previously approved SHA-256",12,D.Muted,true),0,10,0,3));
                var old=D.Text((string)previous[2],13,D.Muted);old.FontFamily=hash.FontFamily;contents.Children.Add(old);
            }
            Popup(replace?"Reapprove this file?":"Approve this file?",warning,
                replace?"Confirm reapproval":"Confirm approval",
                ()=>Work("Saving this exception",()=>profile.ApproveFile(review),()=>RuleSaved(key,review.Fingerprint),ExceptionError),
                D.Box(contents,14,D.Ink),"Cancel","shield");
        },ExceptionError);
    }
    void ConfirmRemove(string key) {
        var revision=profile.Revision;
        Popup("Remove this exception?","The file stays in place. Frontier will check it against the original record. Other approvals stay the same.",
            "Remove exception",()=>Work("Removing this exception",()=>{
                F.Require(profile.Revision==revision,"The profile changed. Select the exception again.");
                profile.RemoveException(key);
            },()=>RuleSaved(key,null),ExceptionError),D.Box(D.Text(key,15,D.Paper,true),14,D.Ink),"Cancel","warning");
    }
    void RuleSaved(string key,object[] fp) {
        if(exceptionFiles!=null && fp!=null) {
            exceptionFiles[key]=fp;
            for(int i=key.IndexOf('/');i>=0;i=key.IndexOf('/',i+1))exceptionFiles[key.Substring(0,i)]=new object[]{"dir"};
        }
        changes=exceptionFiles==null?null:profile.Differences(exceptionFiles);
        exceptionResult=fp==null?"Exception removed. Other approvals are unchanged.":"Approval saved. Other approvals are unchanged.";
        exceptionFocus=fp==null?null:key;
        exceptionSearch="";exceptionFilter="All";
        Navigate("Exceptions");
    }
}
}
