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
 public sealed class RecentPlace {public string Path;public int Visits;public DateTime LastUsed;}
 public sealed class RecentPlaceData {public List<RecentPlace> Items=new List<RecentPlace>();}
 internal static class RecentPlaces {
  internal static RecentPlaceData Read(){return WorkflowStore.Load<RecentPlaceData>("recent-places.xml");}
  internal static void Record(string path){if(String.IsNullOrEmpty(path)||!Path.IsPathRooted(path))return;WorkflowStore.Edit<RecentPlaceData>("recent-places.xml",data=>{var old=data.Items.FirstOrDefault(x=>String.Equals(x.Path,path,StringComparison.OrdinalIgnoreCase));if(old==null){old=new RecentPlace{Path=path};data.Items.Add(old);}if((DateTime.UtcNow-old.LastUsed).TotalMinutes>30)old.Visits++;old.LastUsed=DateTime.UtcNow;data.Items=data.Items.OrderByDescending(x=>x.LastUsed).Take(500).ToList();});}
  internal static void Forget(string path){WorkflowStore.Edit<RecentPlaceData>("recent-places.xml",data=>data.Items.RemoveAll(x=>String.Equals(x.Path,path,StringComparison.OrdinalIgnoreCase)));}
 }
 public partial class MainWindow {
  internal TreeView placesTree;
  Border placesHost;TextBox placesSearch;bool placesLoading,placesAgain;FavoriteLocation draggingFavorite;
  readonly Dictionary<string,bool> placesExpanded=new Dictionary<string,bool>();
  DateTime lastTagRepair=DateTime.MinValue;
  Task placesTask=Task.CompletedTask;
  internal void InstallPlacesHost(Grid content){
   var body=new DockPanel{Margin=new Thickness(8)};
   var top=new DockPanel();var close=CopyUi.Button("\u00D7",TogglePlaces);close.ToolTip=L.Text("organize.places");DockPanel.SetDock(close,Dock.Right);top.Children.Add(close);top.Children.Add(new TextBlock{Text=L.Text("organize.places"),FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center});DockPanel.SetDock(top,Dock.Top);body.Children.Add(top);
   placesSearch=new TextBox{Margin=new Thickness(0,6,0,8),ToolTip=L.Text("organize.filterPlaces")};System.Windows.Automation.AutomationProperties.SetName(placesSearch,L.Text("organize.filterPlaces"));DockPanel.SetDock(placesSearch,Dock.Top);body.Children.Add(placesSearch);
   var buttons=new WrapPanel();buttons.Children.Add(CopyUi.Button(L.Text("organize.quickOpen"),ShowQuickOpen));buttons.Children.Add(CopyUi.Button(L.Text("favorites.manage"),ManageFavorites));buttons.Children.Add(CopyUi.Button(L.Text("organize.manageTags"),ShowTagManager));DockPanel.SetDock(buttons,Dock.Bottom);body.Children.Add(buttons);
   placesTree=new TreeView{BorderThickness=new Thickness(0),Background=System.Windows.Media.Brushes.Transparent,AllowDrop=true};System.Windows.Automation.AutomationProperties.SetAutomationId(placesTree,"PlacesTree");body.Children.Add(placesTree);placesSearch.TextChanged+=delegate{_=RefreshPlaces();};
   placesHost=new Border{Width=218,Background=CompactTheme.Chrome,BorderBrush=CompactTheme.Line,BorderThickness=new Thickness(0,0,1,0),Child=body};content.Children.Add(placesHost);
  }
  internal void InitializePlaces(ProgramSettings settings){
   // Places is opened explicitly for the current session, even with older saved settings.
   placesHost.Visibility=Visibility.Collapsed;
   Closed+=delegate{if(Application.Current.Windows.OfType<MainWindow>().Count()==0)try{FileBasket.CloseSession();}catch(Exception ex){FileTagStore.LastError=ex.Message;}};
   var timers=new List<DispatcherTimer>();
   foreach(var panel in new[]{left,right}){
    string pending=null,recorded=null;var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};timers.Add(timer);
    timer.Tick+=async delegate{timer.Stop();if(windowClosed||panel.CurrentPath!=pending||pending==recorded||panel.IsRemote||panel.IsArchive||panel.IsExt||panel.IsProjection||panel.LocalLoading)return;string path=pending;try{await Task.Run(()=>RecentPlaces.Record(path));recorded=path;await RefreshPlaces();}catch(Exception ex){placesHost.ToolTip=ex.Message;}};
    panel.LocalNavigationCompleted+=delegate{pending=panel.CurrentPath;timer.Stop();timer.Start();};
   }
   Action annotationsChanged=delegate{if(!windowClosed&&!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(delegate{if(!windowClosed)_=RefreshOrganization();}));};FileTagStore.Changed+=annotationsChanged;
   Activated+=delegate{_=RefreshPlaces();};Loaded+=delegate{_=RefreshPlaces();};Closed+=delegate{FileTagStore.Changed-=annotationsChanged;foreach(var timer in timers)timer.Stop();};
  }
  internal void TogglePlaces(){if(placesHost==null)return;placesHost.Visibility=placesHost.IsVisible?Visibility.Collapsed:Visibility.Visible;var settings=ProgramSettings.Load();settings.PlacesVisible=placesHost.Visibility==Visibility.Visible;settings.Save();if(settings.PlacesVisible)_=RefreshPlaces();}
  TreeViewItem PlacesSection(string key,string title){var section=new TreeViewItem{Header=title,IsExpanded=placesExpanded.TryGetValue(key,out var expanded)?expanded:true,Tag="section:"+key,Margin=new Thickness(0,4,0,2)};section.Expanded+=delegate(object s,RoutedEventArgs e){if(e.OriginalSource==section)placesExpanded[key]=true;};section.Collapsed+=delegate(object s,RoutedEventArgs e){if(e.OriginalSource==section)placesExpanded[key]=false;};placesTree.Items.Add(section);return section;}
  TreeViewItem PlaceItem(ItemsControl parent,string name,string path,Action open){var row=new TreeViewItem{Header=new TextBlock{Text=name,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=170},ToolTip=path,Tag=path};row.MouseDoubleClick+=delegate(object s,MouseButtonEventArgs e){if(busy||PanelsLoading)return;open();e.Handled=true;};row.KeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Enter){open();e.Handled=true;}};parent.Items.Add(row);return row;}
  internal Task RefreshPlaces(){if(placesLoading){placesAgain=true;return placesTask;}return placesTask=RefreshPlacesCore();}
  async Task RefreshPlacesCore(){
   if(placesTree==null||favorites==null||windowClosed)return;placesLoading=true;
   try {
    string query=placesSearch.Text;bool repair=(DateTime.UtcNow-lastTagRepair).TotalSeconds>30;if(repair)lastTagRepair=DateTime.UtcNow;var snapshot=await Task.Run(()=>{if(repair)FileTagStore.Current.RepairLocations();var tags=FileTagStore.Current.Snapshot(out var colors,out var known);if(FileTagStore.LastError!=null)throw new IOException(FileTagStore.LastError);return(Tags:tags,Colors:colors,Known:known,Recent:RecentPlaces.Read(),Work:WorkflowStore.Load<WorkspaceData>("workspaces.xml"));});if(windowClosed)return;
    placesTree.Items.Clear();bool match(string value){return String.IsNullOrEmpty(query)||(value??"").IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0;}
    var pinned=PlacesSection("pinned",L.Text("organize.pinned"));foreach(var favorite in favorites.Where(x=>x.Pinned&&match(x.Name+" "+x.Left)))FavoritePlace(pinned,favorite);
    var saved=PlacesSection("favorites",L.Text("favorites.title"));foreach(var group in favorites.Where(x=>match(x.Name+" "+x.Group+" "+x.Left)).GroupBy(x=>x.Group??"")){
     var target=String.IsNullOrEmpty(group.Key)?saved:new TreeViewItem{Header=group.Key,IsExpanded=true,Tag="group:"+group.Key};if(target!=saved)saved.Items.Add(target);FavoriteDrop(target,group.Key);foreach(var favorite in group)FavoritePlace(target,favorite);
    }FavoriteDrop(saved,"");saved.ContextMenu=new ContextMenu();var addCurrent=new MenuItem{Header=L.Text("favorites.addCurrentFolder")};addCurrent.Click+=delegate{AddFavorite(false);};saved.ContextMenu.Items.Add(addCurrent);var addPair=new MenuItem{Header=L.Text("favorites.savePanelPair")};addPair.Click+=delegate{AddFavorite(true);};saved.ContextMenu.Items.Add(addPair);
    var recent=PlacesSection("recent",L.Text("organize.recent"));foreach(var place in snapshot.Recent.Items.Where(x=>match(x.Path)).OrderByDescending(x=>x.LastUsed).Take(10)){
     var row=PlaceItem(recent,ShortPlace(place.Path),place.Path,()=>active.Navigate(place.Path,true));var menu=new ContextMenu();var forget=new MenuItem{Header=L.Text("organize.forget")};forget.Click+=async delegate{await Task.Run(()=>RecentPlaces.Forget(place.Path));await RefreshPlaces();};menu.Items.Add(forget);row.ContextMenu=menu;
    }
    var frequent=PlacesSection("frequent",L.Text("organize.frequent"));foreach(var place in snapshot.Recent.Items.Where(x=>match(x.Path)).OrderByDescending(x=>x.Visits).ThenByDescending(x=>x.LastUsed).Take(6))PlaceItem(frequent,ShortPlace(place.Path),place.Path,()=>active.Navigate(place.Path,true));
    var work=PlacesSection("workspaces",L.Text("workspace.title"));foreach(var workspace in snapshot.Work.Items.Where(x=>match(x.Name)))PlaceItem(work,workspace.Name,workspace.Name,async ()=>{try{await ApplyWorkspace(workspace);}catch(Exception ex){MessageBox.Show(this,ex.Message);}});var manageWork=new MenuItem{Header=L.Text("organize.manageWorkspaces")};manageWork.Click+=delegate{ShowWorkspaces();_=RefreshPlaces();};work.ContextMenu=new ContextMenu();work.ContextMenu.Items.Add(manageWork);
    var labels=PlacesSection("tags",L.Text("organize.tags"));
    PlaceItem(labels,L.Text("organize.bestRated"),"rating:4",()=>OpenTagPlace("rating:4",false));PlaceItem(labels,L.Text("organize.withComment"),"comment:",()=>OpenTagPlace("comment:",false));
    foreach(var tag in snapshot.Known.Concat(snapshot.Tags.SelectMany(x=>x.Tags??Array.Empty<string>())).Distinct(StringComparer.OrdinalIgnoreCase).Where(match).OrderBy(x=>x,StringComparer.CurrentCultureIgnoreCase)){
     int count=snapshot.Tags.Count(x=>(x.Tags??Array.Empty<string>()).Contains(tag,StringComparer.OrdinalIgnoreCase));var row=PlaceItem(labels,tag+" ("+count+")",tag,()=>OpenTagPlace(tag,true));
     var text=(TextBlock)row.Header;row.Header=null;var caption=new StackPanel{Orientation=Orientation.Horizontal};caption.Children.Add(TagSwatch(new FileTagBadge(tag,snapshot.Colors.TryGetValue(tag,out var color)?color:null).Color));caption.Children.Add(text);row.Header=caption;
    }
    var locations=PlacesSection("locations",L.Text("organize.locations"));foreach(var location in CommonLocations.Read().Where(x=>match(L.Text(x.LocationKey))))PlaceItem(locations,L.Text(location.LocationKey),location.Root,()=>active.Navigate(location.Root,true));
   }catch(Exception ex){if(!windowClosed){placesTree.Items.Clear();placesTree.Items.Add(new TextBlock{Text=L.Text("tags.loadError")+" "+ex.Message,TextWrapping=TextWrapping.Wrap,MaxWidth=180});}}
   finally{placesLoading=false;}
   if(placesAgain){placesAgain=false;await RefreshPlaces();}
  }
  internal void OpenTagPlace(string query,bool exact){active.ShowProjection(new ProjectionSpec{Kind="Tags",Query=query,ExactLabel=exact,Root=active.SavedLocalFolder??Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)});}
  internal static string ShortPlace(string path){string name=Path.GetFileName((path??"").TrimEnd('\\'));return String.IsNullOrEmpty(name)?path:name;}
  void FavoritePlace(ItemsControl parent,FavoriteLocation favorite){
   var row=PlaceItem(parent,favorite.Name,favorite.Left,()=>OpenFavorite(favorite));row.PreviewMouseMove+=delegate(object s,MouseEventArgs e){if(e.LeftButton==MouseButtonState.Pressed){draggingFavorite=favorite;DragDrop.DoDragDrop(row,new DataObject("FileCompass.Favorite",favorite.Name),DragDropEffects.Move);draggingFavorite=null;}};
   var menu=new ContextMenu();void command(string title,Action action){var item=new MenuItem{Header=title};item.Click+=delegate{action();};menu.Items.Add(item);}
   command(L.Text("favorites.openInNewTab"),async ()=>await OpenBookmarkTab(favorite));command(L.Text("panel.openSameFolderInOtherPanel"),async ()=>{var other=active==left?right:left;await OpenFavoriteLocation(other,favorite.LeftLocation,favorite.Left);});command(L.Text("organize.pin"),()=>{favorite.Pinned=!favorite.Pinned;SaveFavorites();});command(L.Text("favorites.manage"),ManageFavorites);command(L.Text("action.remove"),()=>{favorites.Remove(favorite);SaveFavorites();});row.ContextMenu=menu;FavoriteDrop(row,favorite.Group,favorite);
  }
  void FavoriteDrop(TreeViewItem row,string group,FavoriteLocation before=null){row.AllowDrop=true;row.DragOver+=delegate(object s,DragEventArgs e){e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)||draggingFavorite!=null?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;};row.Drop+=delegate(object s,DragEventArgs e){try{if(draggingFavorite!=null){var value=draggingFavorite;favorites.Remove(value);value.Group=group;int at=before==null?-1:favorites.IndexOf(before);if(at<0)favorites.Add(value);else favorites.Insert(at,value);}else if(e.Data.GetData(DataFormats.FileDrop) is string[] paths){foreach(string path in paths.Where(Directory.Exists))favorites.Add(new FavoriteLocation{Name=ShortPlace(path),Group=group,Left=Path.GetFullPath(path),LeftLocation=new SavedTab{Path=Path.GetFullPath(path)}});}SaveFavorites();}catch(Exception ex){MessageBox.Show(this,ex.Message);}e.Handled=true;};}
 }
}
