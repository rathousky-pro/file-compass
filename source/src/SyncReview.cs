using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace FileCompass {
 internal sealed partial class SyncRow {
  public bool IsProtected {get;set;}
  public string ReviewCategory {get;set;}
 }
 internal static class SyncReview {
  internal static string Normal(string value){return value.Replace('/','\\').Trim('\\');}
  internal static void Protect(SyncPlan plan,string text){
   var prefixes=text.Split(new[]{';','\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>Normal(x.Trim())).ToArray();
   foreach(string prefix in prefixes)if(prefix.Length==0||prefix.Contains(':')||prefix.Split('\\').Any(x=>x==".."||x=="."))throw new IOException(L.Text("review.invalidPath"));
   foreach(var row in plan.Rows){string relative=Normal(row.Relative);row.IsProtected=prefixes.Any(p=>String.Equals(relative,p,StringComparison.OrdinalIgnoreCase)||relative.StartsWith(p+"\\",StringComparison.OrdinalIgnoreCase)||row.Action==L.Text("action.remove")&&p.StartsWith(relative+"\\",StringComparison.OrdinalIgnoreCase));if(row.IsProtected)row.ChosenAction=L.Text("sync.skipAction");}
  }
  internal static void Validate(SyncPlan plan){if(plan.Rows.Any(x=>x.IsProtected&&x.Action!=L.Text("action.keep")))throw new IOException(L.Text("review.protected"));}
  internal static int Category(SyncRow row,bool sourceOnLeft){if(row.IsProtected)return 5;if(row.Action==L.Text("state.conflict"))return 4;if(row.Source==null)return sourceOnLeft?2:1;if(row.Target==null)return sourceOnLeft?1:2;if(row.Difference==L.Text("compare.equalFolders")||row.Difference==L.Text("compare.equalFiles"))return 6;return 3;}
  internal static string Summary(SyncPlan plan){return L.Format("review.summary",plan.Rows.Count(x=>x.Action==L.Text("action.copy")),plan.Rows.Count(x=>x.Action==L.Code("action.overwrite")),plan.Rows.Count(x=>x.Action==L.Text("action.remove")),plan.Rows.Count(x=>x.Action==L.Text("state.conflict")),plan.Rows.Count(x=>x.IsProtected));}
 }
 internal sealed partial class DirectorySyncWindow {
  readonly TextBox protectedPaths=new TextBox{Text=".git",MinWidth=200};readonly WrapPanel reviewFilters=new WrapPanel();int reviewFilter;bool reviewRefreshPending;readonly string[] reviewKeys={"review.all","review.left","review.right","review.changed","review.conflicts","review.protected","review.equal"};
  void InitializeSyncReview(StackPanel top){var row=new DockPanel{Margin=new Thickness(0,6,0,6)};var label=CopyUi.Label(L.Text("review.paths"));DockPanel.SetDock(label,Dock.Left);row.Children.Add(label);row.Children.Add(protectedPaths);top.Children.Add(row);protectedPaths.ToolTip=L.Text("review.pathsHelp");protectedPaths.TextChanged+=delegate{Invalidate();};top.Children.Add(reviewFilters);}
  void DisplayReview(bool refresh){if(plan==null)return;bool sourceOnLeft=direction.SelectedIndex!=1;foreach(var row in plan.Rows)row.ReviewCategory=L.Text(reviewKeys[SyncReview.Category(row,sourceOnLeft)]);reviewFilters.Children.Clear();for(int i=0;i<reviewKeys.Length;i++){int index=i;int count=i==0?plan.Rows.Count:plan.Rows.Count(x=>SyncReview.Category(x,sourceOnLeft)==index);var button=CopyUi.Button(L.Text(reviewKeys[i])+" ("+count+")",()=>{reviewFilter=index;DisplayReview(true);});if(i==reviewFilter)FluentTheme.Primary(button);reviewFilters.Children.Add(button);}if(refresh)list.ItemsSource=plan.Rows.Where(x=>reviewFilter==0?(same.IsChecked==true||SyncReview.Category(x,sourceOnLeft)!=6):SyncReview.Category(x,sourceOnLeft)==reviewFilter).ToArray();if(!refresh&&reviewFilter!=0&&!reviewRefreshPending&&list.Items.Cast<SyncRow>().Any(x=>SyncReview.Category(x,sourceOnLeft)!=reviewFilter)){reviewRefreshPending=true;Dispatcher.BeginInvoke(new Action(()=>{reviewRefreshPending=false;DisplayReview(true);}));}var columns=(GridView)list.View;columns.Columns[2].Header=L.Text("review.leftSide");columns.Columns[3].Header=L.Text("review.rightSide");columns.Columns[2].DisplayMemberBinding=L.Binding(sourceOnLeft?"SourceInfo":"TargetInfo");columns.Columns[3].DisplayMemberBinding=L.Binding(sourceOnLeft?"TargetInfo":"SourceInfo");columns.Columns[4].DisplayMemberBinding=L.Binding("ReviewCategory");status.Text=SyncReview.Summary(plan)+" · "+L.Text("review.all")+": "+plan.Rows.Count;status.TextWrapping=TextWrapping.Wrap;apply.IsEnabled=!running&&!plan.Rows.Any(x=>x.Action==L.Text("state.conflict"))&&plan.Rows.Any(x=>!x.IsProtected&&x.Action!=L.Text("action.keep"));}
 }
}
