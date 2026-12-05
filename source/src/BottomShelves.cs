using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace FileCompass {
 public partial class MainWindow {
  internal Expander bottomShelves;
  readonly WrapPanel shelfTabs=new WrapPanel(),shelfItems=new WrapPanel();
  DateTime shelfWritten=DateTime.MinValue;
  string shownShelf;
  readonly ListView shelfFileList=new ListView{Height=132,SelectionMode=SelectionMode.Extended,BorderThickness=new Thickness(0),Background=CompactTheme.WhiteSurface};
  readonly TextBlock shelfSelection=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Foreground=FluentTheme.Muted};
  internal sealed class ShelfFileRow {
   public string Path {get;set;}
   public System.Windows.Media.ImageSource Icon {get{return DesktopIcons.FileIcon(Path,Directory.Exists(Path));}}
   public string Name {get{return System.IO.Path.GetFileName(Path.TrimEnd('\\'));}}
   public string Folder {get{return System.IO.Path.GetDirectoryName(Path.TrimEnd('\\'));}}
   public string Status {get{return File.Exists(Path)||Directory.Exists(Path)?"":L.Text("organize.unavailable");}}
  }
  internal void InstallBottomShelves(Panel bottom){
   var body=new DockPanel();
   var heading=new DockPanel{LastChildFill=true};var hide=CopyUi.Button("\u00D7",()=>bottomShelves.Visibility=Visibility.Collapsed);hide.ToolTip=L.Text("action.close");DockPanel.SetDock(hide,Dock.Right);heading.Children.Add(hide);heading.Children.Add(new TextBlock{Text=L.Text("shelf.title")+"  ·  Ctrl+Shift+B",VerticalAlignment=VerticalAlignment.Center});
   var top=new DockPanel{Margin=new Thickness(0,0,0,6)};var add=CopyUi.Button("+",NewBottomShelf);add.ToolTip=L.Text("shelf.new");DockPanel.SetDock(add,Dock.Right);top.Children.Add(add);top.Children.Add(new ScrollViewer{Content=shelfTabs,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled});DockPanel.SetDock(top,Dock.Top);body.Children.Add(top);
   var footer=new DockPanel{Margin=new Thickness(0,7,0,0)};var actions=new WrapPanel();void action(string key,Action run){actions.Children.Add(CopyUi.Button(L.Text(key),run));}action("action.copy",()=>TransferShelf(BottomShelfPaths(),false));action("action.move",()=>TransferShelf(BottomShelfPaths(),true));action("action.compressArchive",()=>PackShelf(BottomShelfPaths()));DockPanel.SetDock(actions,Dock.Right);footer.Children.Add(actions);var manage=CopyUi.Button(L.Text("shelf.manage"),ShowShelfManager);DockPanel.SetDock(manage,Dock.Left);footer.Children.Add(manage);var remove=CopyUi.Button(L.Text("shelf.remove"),RemoveBottomShelfSelection);DockPanel.SetDock(remove,Dock.Left);footer.Children.Add(remove);footer.Children.Add(shelfSelection);DockPanel.SetDock(footer,Dock.Bottom);body.Children.Add(footer);
   var view=new GridView();view.Columns.Add(new GridViewColumn{Header=L.Text("common.nameLabel"),Width=260,DisplayMemberBinding=new System.Windows.Data.Binding("Name")});view.Columns.Add(new GridViewColumn{Header=L.Text("shelf.origin"),Width=550,DisplayMemberBinding=new System.Windows.Data.Binding("Folder")});view.Columns.Add(new GridViewColumn{Header=L.Text("checksum.columnStatus"),Width=180,DisplayMemberBinding=new System.Windows.Data.Binding("Status")});var nameRow=new FrameworkElementFactory(typeof(DockPanel));var icon=new FrameworkElementFactory(typeof(Image));icon.SetValue(FrameworkElement.WidthProperty,16.0);icon.SetValue(FrameworkElement.HeightProperty,16.0);icon.SetValue(FrameworkElement.MarginProperty,new Thickness(3,0,8,0));icon.SetBinding(Image.SourceProperty,new System.Windows.Data.Binding("Icon"));nameRow.AppendChild(icon);var nameText=new FrameworkElementFactory(typeof(TextBlock));nameText.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Name"));nameText.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);nameRow.AppendChild(nameText);view.Columns[0].DisplayMemberBinding=null;view.Columns[0].CellTemplate=new DataTemplate{VisualTree=nameRow};shelfFileList.View=view;body.Children.Add(new Border{Child=shelfFileList,BorderBrush=CompactTheme.Line,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(4)});
   shelfFileList.SelectionChanged+=delegate{UpdateShelfSelection();};shelfFileList.MouseDoubleClick+=delegate{if(shelfFileList.SelectedItem is ShelfFileRow row){if(Directory.Exists(row.Path))active.Navigate(row.Path,true);else if(File.Exists(row.Path))try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(row.Path){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(this,ex.Message);}}};shelfFileList.PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e){if(e.Key==System.Windows.Input.Key.Delete){RemoveBottomShelfSelection();e.Handled=true;}};
   bottomShelves=new Expander{Header=heading,HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=body,Margin=new Thickness(8,0,8,6),Padding=new Thickness(8),Background=CompactTheme.WhiteSurface,BorderBrush=CompactTheme.Line,BorderThickness=new Thickness(1),Tag="bottom-shelves",IsExpanded=true,Visibility=Visibility.Collapsed};bottom.Children.Add(bottomShelves);bottomShelves.Expanded+=delegate{RefreshBottomShelves(true);};AttachShelfDrop(bottomShelves);
  }
  void UpdateShelfSelection(){shelfSelection.Text=L.Format("shelf.selection",shelfFileList.SelectedItems.Count,shelfFileList.Items.Count);}
  void RemoveBottomShelfSelection(){FileBasket.Remove(shelfFileList.SelectedItems.Cast<ShelfFileRow>().Select(x=>x.Path));RefreshBottomShelves(true);}
  string[] BottomShelfPaths(){var selected=shelfFileList.SelectedItems.Cast<ShelfFileRow>().Select(x=>x.Path).ToArray();return(selected.Length>0?selected:FileBasket.Load().Paths.ToArray()).Where(x=>File.Exists(x)||Directory.Exists(x)).ToArray();}
  void NewBottomShelf(){string name=ShelfName("");if(String.IsNullOrWhiteSpace(name))return;try{var shelf=new Shelf{Name=name.Trim()};FileBasket.Edit(data=>{if(data.Shelves.Count>=32)throw new IOException(L.Text("shelf.limit"));data.Shelves.Add(shelf);});FileBasket.Active=shelf.Id;RefreshBottomShelves(true);}catch(Exception ex){MessageBox.Show(this,ex.Message);}}
  internal void CloseBottomShelf(string id){FileBasket.Edit(data=>{var shelf=data.Shelves.FirstOrDefault(x=>x.Id==id);if(shelf==null)return;data.Shelves.Remove(shelf);});if(FileBasket.Active==id)FileBasket.Active=FileBasket.Data().Shelves.FirstOrDefault()?.Id??"default";RefreshBottomShelves(true);foreach(var panel in new[]{left,right})if(panel.Projection?.Kind=="Basket")panel.Refresh();}
  internal void RefreshBottomShelves(bool force=false){
   if(bottomShelves==null)return;try{DateTime written=File.GetLastWriteTimeUtc(Path.Combine(WorkflowStore.Root,"basket.xml"));if(!force&&written==shelfWritten&&shownShelf==FileBasket.Active)return;shelfWritten=written;shownShelf=FileBasket.Active;var data=FileBasket.Data();shelfTabs.Children.Clear();shelfItems.Children.Clear();foreach(var shelf in data.Shelves){var row=new StackPanel{Orientation=Orientation.Horizontal};var select=CopyUi.Button(shelf.Name+" ("+shelf.Paths.Count+")",()=>{FileBasket.Active=shelf.Id;RefreshBottomShelves(true);});if(shelf.Id==FileBasket.Active)FluentTheme.Primary(select);AttachShelfDrop(select,shelf.Id);row.Children.Add(select);var close=CopyUi.Button("×",()=>CloseBottomShelf(shelf.Id));close.ToolTip=L.Text("shelf.close");row.Children.Add(close);shelfTabs.Children.Add(row);}shelfFileList.ItemsSource=FileBasket.Current().Paths.Select(path=>new ShelfFileRow{Path=path}).ToArray();UpdateShelfSelection();}catch(Exception ex){bottomShelves.ToolTip=ex.Message;}
  }
 }
}
