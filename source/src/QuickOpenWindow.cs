using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace FileCompass {
 internal sealed class QuickPlace {
  internal string Name,Path,Kind;internal FavoriteLocation Favorite;internal Workspace Workspace;internal bool Tag,ExactTag,Recent;
  public string Caption {get{return Name+"  ·  "+Kind;}}
  public string Detail {get{return Path??"";}}
 }
 internal sealed class QuickOpenWindow : Window {
  internal readonly TextBox Query=new TextBox{FontSize=18,MinHeight=42,Margin=new Thickness(16,12,16,6)};
  internal readonly ListBox Results=new ListBox{Margin=new Thickness(16,4,16,12),MinHeight=200,BorderThickness=new Thickness(1),BorderBrush=CompactTheme.Line};
  internal Task LoadingTask;internal QuickPlace Selected;
  readonly List<QuickPlace> candidates=new List<QuickPlace>();readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};readonly string folder;int request;bool closed;
  internal QuickOpenWindow(Window owner,IEnumerable<FavoriteLocation> favorites,string folder){
   this.folder=folder;CopyUi.Style(this,owner,L.Text("organize.quickOpen"),800);Height=570;MinHeight=400;SizeToContent=SizeToContent.Manual;var root=SettingsUx.Frame(this,L.Text("organize.quickOpen"),out var actions);var body=new DockPanel();DockPanel.SetDock(Query,Dock.Top);body.Children.Add(Query);var hint=new TextBlock{Text=L.Text("organize.quickHint"),Foreground=FluentTheme.Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(18,0,18,8)};DockPanel.SetDock(hint,Dock.Top);body.Children.Add(hint);body.Children.Add(Results);root.Children.Add(body);
   var template=new FrameworkElementFactory(typeof(StackPanel));var title=new FrameworkElementFactory(typeof(TextBlock));title.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Caption"));title.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);template.AppendChild(title);var path=new FrameworkElementFactory(typeof(TextBlock));path.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Detail"));path.SetValue(TextBlock.ForegroundProperty,FluentTheme.Muted);path.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);template.AppendChild(path);Results.ItemTemplate=new DataTemplate{VisualTree=template};
   System.Windows.Automation.AutomationProperties.SetName(Query,L.Text("organize.quickHint"));Query.ToolTip=L.Text("organize.quickHint");
   candidates.AddRange(favorites.OrderByDescending(x=>x.Pinned).Select(x=>new QuickPlace{Name=x.Name,Path=x.Left,Kind=L.Text("favorites.title"),Favorite=x}));
   var cancel=CopyUi.Button(L.Text("action.cancel"),()=>DialogResult=false);cancel.IsCancel=true;actions.Children.Add(cancel);var open=CopyUi.Button(L.Text("action.open"),Accept);FluentTheme.Primary(open);actions.Children.Add(open);
   Query.TextChanged+=delegate{request++;timer.Stop();timer.Start();};timer.Tick+=async delegate{timer.Stop();await Filter();};
   Query.PreviewKeyDown+=async delegate(object s,KeyEventArgs e){if(e.Key==Key.Down||e.Key==Key.Up){int d=e.Key==Key.Down?1:-1;Results.SelectedIndex=Math.Max(0,Math.Min(Results.Items.Count-1,Results.SelectedIndex+d));Results.ScrollIntoView(Results.SelectedItem);e.Handled=true;}else if(e.Key==Key.Enter){Accept();e.Handled=true;}else if(e.Key==Key.Tab&&Results.SelectedItem is QuickPlace choice&&choice.Path!=null&&!choice.Tag&&choice.Workspace==null){Query.Text=choice.Path.TrimEnd('\\')+"\\";Query.CaretIndex=Query.Text.Length;await Filter();e.Handled=true;}};
   Results.MouseDoubleClick+=delegate{Accept();};Results.KeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Enter){Accept();e.Handled=true;}};
   var forget=new MenuItem{Header=L.Text("organize.forget")};forget.Click+=async delegate{if(Results.SelectedItem is QuickPlace choice&&choice.Recent){await Task.Run(()=>RecentPlaces.Forget(choice.Path));candidates.RemoveAll(x=>x.Recent&&String.Equals(x.Path,choice.Path,StringComparison.OrdinalIgnoreCase));await Filter();}};Results.ContextMenu=new ContextMenu();Results.ContextMenu.Items.Add(forget);Results.ContextMenu.Opened+=delegate{forget.IsEnabled=(Results.SelectedItem as QuickPlace)?.Recent==true;};
   Loaded+=delegate{Query.Focus();LoadingTask=Load();};Closed+=delegate{closed=true;timer.Stop();request++;};
  }
  async Task Load(){try{
   var data=await Task.Run(()=>{var recent=RecentPlaces.Read();var work=WorkflowStore.Load<WorkspaceData>("workspaces.xml");var tags=FileTagStore.Current.Snapshot(out _,out var known);var drives=DriveInfo.GetDrives().Select(x=>new QuickPlace{Name=x.Name,Path=x.RootDirectory.FullName,Kind=L.Text("organize.drives")}).ToArray();return(Recent:recent,Work:work,Tags:known.Concat(tags.SelectMany(x=>x.Tags??Array.Empty<string>())).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),Drives:drives);});if(closed)return;
   candidates.AddRange(data.Recent.Items.OrderByDescending(x=>x.LastUsed).Take(100).Select(x=>new QuickPlace{Name=MainWindow.ShortPlace(x.Path),Path=x.Path,Kind=L.Text("organize.recent"),Recent=true}));
   candidates.AddRange(data.Work.Items.Select(x=>new QuickPlace{Name=x.Name,Kind=L.Text("workspace.title"),Workspace=x}));
   candidates.AddRange(data.Tags.Select(x=>new QuickPlace{Name=x,Path=x,Kind=L.Text("organize.tags"),Tag=true,ExactTag=true}));candidates.AddRange(data.Drives);
   candidates.AddRange(CommonLocations.Read().Select(x=>new QuickPlace{Name=L.Text(x.LocationKey),Path=x.Root,Kind=L.Text("organize.locations")}));await Filter();
  }catch(Exception ex){if(!closed)MessageBox.Show(this,ex.Message,L.Text("organize.quickOpen"));}}
  internal async Task Filter(){
   int version=++request;string query=Query.Text.Trim();bool tags=query.StartsWith("#")||query.StartsWith("tag:",StringComparison.OrdinalIgnoreCase);string text=tags?query.TrimStart('#').Replace("tag:","",StringComparison.OrdinalIgnoreCase):query;
   var matches=candidates.Where(x=>(!tags||x.Tag)&&(text.Length==0||x.Name.IndexOf(text,StringComparison.CurrentCultureIgnoreCase)>=0||(x.Path??"").IndexOf(text,StringComparison.CurrentCultureIgnoreCase)>=0)).Take(150).ToList();
   if(!tags&&query.Length>0){string expanded=Environment.ExpandEnvironmentVariables(query);try{
    string full=System.IO.Path.IsPathRooted(expanded)?System.IO.Path.GetFullPath(expanded):expanded.StartsWith(".")?System.IO.Path.GetFullPath(System.IO.Path.Combine(folder??Environment.CurrentDirectory,expanded)):null;
    if(full!=null){matches.Insert(0,new QuickPlace{Name=L.Text("organize.openPath"),Path=full,Kind=L.Text("organize.path")});string parent=full.EndsWith("\\")?full:System.IO.Path.GetDirectoryName(full);string prefix=full.EndsWith("\\")?"":System.IO.Path.GetFileName(full);
     var paths=await Task.Run(()=>{try{return Directory.EnumerateDirectories(parent).Where(x=>System.IO.Path.GetFileName(x).StartsWith(prefix,StringComparison.CurrentCultureIgnoreCase)).Take(40).ToArray();}catch(IOException){return Array.Empty<string>();}catch(UnauthorizedAccessException){return Array.Empty<string>();}});
     if(closed||version!=request)return;matches.AddRange(paths.Select(x=>new QuickPlace{Name=MainWindow.ShortPlace(x),Path=x,Kind=L.Text("organize.path")}));
    }
   }catch(ArgumentException){}catch(NotSupportedException){}catch(PathTooLongException){}}
   if(closed||version!=request)return;Results.ItemsSource=matches;Results.SelectedIndex=matches.Count>0?0:-1;
  }
  void Accept(){if(Results.SelectedItem is QuickPlace choice){Selected=choice;DialogResult=true;}}
 }
 public partial class MainWindow {
  internal async void ShowQuickOpen(){
   if(favorites==null)return;var dialog=new QuickOpenWindow(this,favorites,active.SavedLocalFolder??active.CurrentPath);if(dialog.ShowDialog()!=true)return;var choice=dialog.Selected;if(choice==null)return;
   try{if(choice.Favorite!=null)OpenFavorite(choice.Favorite);else if(choice.Workspace!=null)await ApplyWorkspace(choice.Workspace);else if(choice.Tag)OpenTagPlace(choice.Path,choice.ExactTag);else{var panel=active;if(File.Exists(choice.Path)){panel.Navigate(Path.GetDirectoryName(choice.Path),true);await panel.NavigationTask;await panel.RefreshAndSelect(choice.Path);}else panel.Navigate(choice.Path,true);}}catch(Exception ex){MessageBox.Show(this,ex.Message,L.Text("organize.quickOpen"));}
  }
 }
}
