using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace FileCompass {
 internal sealed class ShelfWindow:Window {
  internal readonly ComboBox Choice=new ComboBox{DisplayMemberPath="Name",MinWidth=200};
  internal readonly ListBox Files=new ListBox{SelectionMode=SelectionMode.Extended,AllowDrop=true};
  readonly CheckBox persistent=new CheckBox{Content=L.Text("shelf.persist")};readonly TextBlock summary=new TextBlock{Margin=new Thickness(0,8,0,8)};
  string shelfId=FileBasket.Active;readonly MainWindow main;readonly Stack<string[]> undo=new Stack<string[]>();bool updating;
  internal sealed class Item {internal string Path;public string Caption{get{return(File.Exists(Path)||Directory.Exists(Path)?"":"Ă˘ĹˇÂ  ")+Path;}}}
  internal ShelfWindow(MainWindow owner){main=owner;CopyUi.Style(this,owner,L.Text("shelf.title"),1000);Height=650;SizeToContent=SizeToContent.Manual;var root=SettingsUx.Frame(this,L.Text("shelf.title"),out var actions);var body=new DockPanel{Margin=new Thickness(18)};root.Children.Add(body);var top=new WrapPanel();top.Children.Add(Choice);
   void button(Panel panel,string key,Action action){panel.Children.Add(CopyUi.Button(L.Text(key),()=>{try{FileBasket.Active=shelfId;action();shelfId=FileBasket.Active;}catch(Exception ex){MessageBox.Show(this,ex.Message,L.Text("shelf.title"));}}));}
   button(top,"shelf.new",()=>{string name=main.ShelfName("");if(String.IsNullOrWhiteSpace(name))return;var shelf=new Shelf{Name=name.Trim()};FileBasket.Edit(data=>{if(data.Shelves.Count>=32)throw new IOException(L.Text("shelf.limit"));data.Shelves.Add(shelf);});FileBasket.Active=shelf.Id;Refresh();});
   button(top,"shelf.rename",()=>{var selected=FileBasket.Current();string name=main.ShelfName(selected.Name);if(String.IsNullOrWhiteSpace(name))return;FileBasket.Edit(data=>data.Shelves.Single(x=>x.Id==selected.Id).Name=name.Trim());Refresh();});
   button(top,"shelf.delete",()=>{var selected=FileBasket.Current();if(selected.Id=="default")return;if(MessageBox.Show(this,L.Text("shelf.deleteConfirm"),L.Text("shelf.title"),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;FileBasket.Edit(data=>data.Shelves.RemoveAll(x=>x.Id==selected.Id));FileBasket.Active="default";undo.Clear();Refresh();});
   DockPanel.SetDock(top,Dock.Top);body.Children.Add(top);var help=new TextBlock{Text=L.Text("shelf.help"),TextWrapping=TextWrapping.Wrap,Foreground=FluentTheme.Muted,Margin=new Thickness(0,10,0,8)};DockPanel.SetDock(help,Dock.Top);body.Children.Add(help);
   DockPanel.SetDock(persistent,Dock.Bottom);body.Children.Add(persistent);DockPanel.SetDock(summary,Dock.Bottom);body.Children.Add(summary);body.Children.Add(Files);Files.DisplayMemberPath="Caption";
   Choice.SelectionChanged+=delegate{if(updating)return;if(Choice.SelectedItem is Shelf selected){FileBasket.Active=selected.Id;shelfId=selected.Id;undo.Clear();Refresh();}};
   persistent.Click+=delegate{FileBasket.Edit(data=>data.Shelves.Single(x=>x.Id==FileBasket.Active).Persistent=persistent.IsChecked==true);};
   Files.DragOver+=delegate(object sender,DragEventArgs e){e.Effects=ShelfDrop.Effect(e.Data,e.AllowedEffects);e.Handled=true;};Files.Drop+=delegate(object sender,DragEventArgs e){e.Handled=true;if(ShelfDrop.Effect(e.Data,e.AllowedEffects)==DragDropEffects.None)return;if(e.Data.GetData(DataFormats.FileDrop) is string[] paths){main.AddShelfReferences(paths,shelfId);FileBasket.Active=shelfId;Refresh();e.Effects=ShelfDrop.Effect(e.Data,e.AllowedEffects);}};

   Files.PreviewKeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Delete){Remove();e.Handled=true;}else if(e.Key==Key.Z&&Keyboard.Modifiers==ModifierKeys.Control){Undo();e.Handled=true;}else if(e.Key==Key.V&&Keyboard.Modifiers==ModifierKeys.Control){Paste();e.Handled=true;}};
   button(actions,"shelf.paste",Paste);button(actions,"shelf.remove",Remove);button(actions,"shelf.clear",()=>{Remember();FileBasket.Remove(FileBasket.Load().Paths);Refresh();});button(actions,"shelf.undo",Undo);
   var more=new WrapPanel();DockPanel.SetDock(more,Dock.Bottom);body.Children.Insert(0,more);
   button(more,"shelf.panel",()=>main.OpenShelfPanel(FileBasket.Active));button(more,"shelf.clipboard",()=>{var paths=Existing();var data=new System.Collections.Specialized.StringCollection();data.AddRange(paths);Clipboard.SetFileDropList(data);});button(more,"shelf.missing",()=>{Remember();FileBasket.Remove(FileBasket.Load().Paths.Where(x=>!File.Exists(x)&&!Directory.Exists(x)));Refresh();});
   button(actions,"action.copy",()=>main.TransferShelf(Existing(),false));button(actions,"action.move",()=>main.TransferShelf(Existing(),true));button(actions,"action.compressArchive",()=>main.PackShelf(Existing()));button(actions,"action.close",Close);Refresh();
  }
  internal void Refresh(){if(FileBasket.Data().Shelves.Count==0)FileBasket.Add(Array.Empty<string>());updating=true;try{var data=FileBasket.Data();Choice.ItemsSource=data.Shelves;Choice.SelectedItem=data.Shelves.FirstOrDefault(x=>x.Id==FileBasket.Active)??data.Shelves[0];var current=(Shelf)Choice.SelectedItem;FileBasket.Active=current.Id;shelfId=current.Id;persistent.IsChecked=current.Persistent;Files.ItemsSource=current.Paths.Select(x=>new Item{Path=x}).ToArray();summary.Text=L.Format("shelf.count",current.Paths.Count,current.Paths.Count(x=>!File.Exists(x)&&!Directory.Exists(x)));}finally{updating=false;}}
  string[] Existing(){var selected=Files.SelectedItems.Cast<Item>().Select(x=>x.Path).ToArray();var paths=selected.Length>0?selected:FileBasket.Load().Paths.ToArray();var existing=paths.Where(x=>File.Exists(x)||Directory.Exists(x)).ToArray();if(existing.Length!=paths.Length)MessageBox.Show(this,L.Text("shelf.skipped"));return existing;}
  void Remember(){undo.Push(FileBasket.Load().Paths.ToArray());}
  void Remove(){FileBasket.Active=shelfId;Remember();FileBasket.Remove(Files.SelectedItems.Cast<Item>().Select(x=>x.Path));Refresh();}
  void Undo(){FileBasket.Active=shelfId;if(undo.Count==0)return;string[] paths=undo.Pop();FileBasket.Edit(data=>data.Shelves.Single(x=>x.Id==FileBasket.Active).Paths=paths.ToList());Refresh();}
  void Paste(){FileBasket.Active=shelfId;if(Clipboard.ContainsFileDropList()){FileBasket.Add(Clipboard.GetFileDropList().Cast<string>());Refresh();}}
 }
 public partial class MainWindow {
  internal string ShelfName(string previous){return Ask(L.Text("shelf.title"),L.Text("common.nameLabel"),previous);}
  internal void OpenShelfPanel(string id){active.ShowProjection(new ProjectionSpec{Kind="Basket",Query=id,Root=active.SavedLocalFolder??Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)});}
  internal void TransferShelf(string[] paths,bool move){var target=active;if(target.IsProjection)target=active==left?right:left;if(paths.Length>0)QueueDroppedFiles(target,paths,move);}
  internal void PackShelf(string[] paths){CreateArchiveFrom(paths);}

 }
}
