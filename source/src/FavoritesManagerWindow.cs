using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace FileCompass {
 internal sealed class FavoritesManagerWindow : Window {
  internal readonly TextBox Search=new TextBox(),NameInput=new TextBox(),GroupInput=new TextBox(),LeftInput=new TextBox(),RightInput=new TextBox();
  internal readonly CheckBox Pinned=new CheckBox{Content=L.Text("organize.pin"),Margin=new Thickness(0,8,0,8)};
  internal readonly ListBox List=new ListBox{MinHeight=180,DisplayMemberPath="Caption"};
  internal readonly List<FavoriteLocation> Favorites;readonly Action persist;readonly Action<FavoriteLocation> open;
  readonly Dictionary<FavoriteLocation,string> states=new Dictionary<FavoriteLocation,string>();FavoriteLocation dragging;
  internal sealed class Row {internal FavoriteLocation Value;internal string Status;public string Caption{get{return(Value.Pinned?"★ ":"")+Value+"\n"+Value.Left+(String.IsNullOrEmpty(Value.Right)?"":"  ↔  "+Value.Right)+(String.IsNullOrEmpty(Status)?"":"\n"+Status);}}}
  internal FavoritesManagerWindow(Window owner,List<FavoriteLocation> items,Action persist,Action<FavoriteLocation> open,Action add){
   Favorites=items;this.persist=persist;this.open=open;CopyUi.Style(this,owner,L.Text("favorites.manage"),960);Height=700;MinHeight=540;SizeToContent=SizeToContent.Manual;var root=SettingsUx.Frame(this,L.Text("favorites.manage"),out var actions);var body=new Grid{Margin=new Thickness(18)};body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});root.Children.Add(body);
   var listing=new DockPanel{Margin=new Thickness(0,0,16,0)};body.Children.Add(listing);Search.ToolTip=L.Text("organize.filterPlaces");Search.Margin=new Thickness(0,0,0,8);DockPanel.SetDock(Search,Dock.Top);listing.Children.Add(Search);listing.Children.Add(List);
   var editor=new StackPanel();Grid.SetColumn(editor,1);body.Children.Add(new ScrollViewer{Content=editor,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});Grid.SetColumn(body.Children[body.Children.Count-1],1);
   void field(string key,TextBox input){editor.Children.Add(new TextBlock{Text=L.Text(key),Margin=new Thickness(0,6,0,3)});editor.Children.Add(input);}
   field("common.nameLabel",NameInput);field("favorites.groupLabel",GroupInput);field("organize.leftPath",LeftInput);field("organize.rightPath",RightInput);editor.Children.Add(Pinned);
   editor.Children.Add(new TextBlock{Text=L.Text("organize.favoriteHelp"),Foreground=FluentTheme.Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,12)});
   var editActions=new WrapPanel();editor.Children.Add(editActions);editActions.Children.Add(CopyUi.Button(L.Text("action.save"),SaveSelected));editActions.Children.Add(CopyUi.Button(L.Text("action.remove"),delegate{if(Current!=null){Favorites.Remove(Current);persist();Reload();}}));
   editActions.Children.Add(CopyUi.Button("↑",()=>Move(-1)));editActions.Children.Add(CopyUi.Button("↓",()=>Move(1)));editActions.Children.Add(CopyUi.Button(L.Text("organize.checkPaths"),async delegate{await CheckPaths();}));
   actions.Children.Add(CopyUi.Button(L.Text("favorites.addCurrentFolder"),delegate{add();Reload();}));actions.Children.Add(CopyUi.Button(L.Text("action.open"),delegate{if(Current!=null){open(Current);Close();}}));var close=CopyUi.Button(L.Text("action.close"),Close);close.IsCancel=true;actions.Children.Add(close);
   Search.TextChanged+=delegate{Reload();};List.SelectionChanged+=delegate{var current=Current;NameInput.Text=current?.Name??"";GroupInput.Text=current?.Group??"";LeftInput.Text=current?.Left??"";RightInput.Text=current?.Right??"";Pinned.IsChecked=current?.Pinned==true;editor.IsEnabled=current!=null;};
   Point start=new Point();List.PreviewMouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){start=e.GetPosition(List);};List.PreviewMouseMove+=delegate(object s,MouseEventArgs e){if(e.LeftButton==MouseButtonState.Pressed&&(e.GetPosition(List)-start).Length>8&&Current!=null){dragging=Current;DragDrop.DoDragDrop(List,new DataObject("FileCompass.Favorite",dragging.Name),DragDropEffects.Move);dragging=null;}};
   List.AllowDrop=true;List.Drop+=delegate(object s,DragEventArgs e){if(dragging==null)return;var element=e.OriginalSource as DependencyObject;var container=ItemsControl.ContainerFromElement(List,element) as ListBoxItem;var target=(container?.Content as Row)?.Value;if(target!=null&&target!=dragging){Favorites.Remove(dragging);Favorites.Insert(Favorites.IndexOf(target),dragging);persist();Reload(dragging);}e.Handled=true;};Reload();
  }
  internal FavoriteLocation Current {get{return(List.SelectedItem as Row)?.Value;}}
  internal void Reload(FavoriteLocation selected=null){selected=selected??Current;string query=Search.Text;List.ItemsSource=Favorites.Where(x=>(x.Name+" "+x.Group+" "+x.Left+" "+x.Right).IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0).Select(x=>new Row{Value=x,Status=states.TryGetValue(x,out var state)?state:null}).ToArray();List.SelectedItem=List.Items.Cast<Row>().FirstOrDefault(x=>x.Value==selected)??List.Items.Cast<Row>().FirstOrDefault();}
  internal void SaveSelected(){var selected=Current;if(selected==null)return;try{string name=NameInput.Text.Trim(),left=LeftInput.Text.Trim(),right=RightInput.Text.Trim();if(name.Length==0||name.Length>120||left.Length==0)throw new IOException(L.Text("organize.invalidFavorite"));
   var leftLocation=selected.LeftLocation;var rightLocation=selected.RightLocation;
   if(left!=selected.Left){left=Path.GetFullPath(Environment.ExpandEnvironmentVariables(left));leftLocation=new SavedTab{Path=left};}
   if(right!=selected.Right){if(right.Length>0)right=Path.GetFullPath(Environment.ExpandEnvironmentVariables(right));rightLocation=right.Length==0?null:new SavedTab{Path=right};}
   selected.LeftLocation=leftLocation;selected.RightLocation=rightLocation;
   selected.Name=name;selected.Group=GroupInput.Text.Trim();selected.Left=left;selected.Right=right;selected.Pinned=Pinned.IsChecked==true;persist();Reload(selected);
  }catch(Exception ex){MessageBox.Show(this,ex.Message,L.Text("favorites.title"));}}
  internal void Move(int direction){var selected=Current;if(selected==null)return;int index=Favorites.IndexOf(selected),next=index+direction;if(next<0||next>=Favorites.Count)return;Favorites.RemoveAt(index);Favorites.Insert(next,selected);persist();Reload(selected);}
  internal async Task CheckPaths(){var snapshot=Favorites.Select(x=>(Item:x,Left:x.Left,Right:x.Right,Remote:x.LeftLocation?.ProfileId,RightRemote:x.RightLocation?.ProfileId,Archive:x.LeftLocation?.ArchiveFile,Ext:x.LeftLocation?.ExtSource)).ToArray();var results=await Task.Run(()=>snapshot.Select(x=>(x.Item,State:!String.IsNullOrEmpty(x.Remote)||!String.IsNullOrEmpty(x.RightRemote)||x.Ext!=null?L.Text("organize.connectOnOpen"):Directory.Exists(x.Left)&& (String.IsNullOrEmpty(x.Right)||Directory.Exists(x.Right))||!String.IsNullOrEmpty(x.Archive)&&File.Exists(x.Archive)?L.Text("organize.available"):L.Text("organize.unavailable"))).ToArray());foreach(var result in results)states[result.Item]=result.State;Reload();}
 }
 public partial class MainWindow {
  internal void ManageFavorites(){new FavoritesManagerWindow(this,favorites,SaveFavorites,OpenFavorite,()=>AddFavorite(false)).ShowDialog();}
 }
}
