using System;using System.Collections.Generic;using System.Linq;using System.Windows;using System.Windows.Controls;using System.Windows.Input;using System.Windows.Media;using System.Windows.Threading;
namespace FileCompass {
 public partial class FilePanel {
  bool contextPending;Entry contextPressedEntry;int contextPressTimestamp;
  readonly DispatcherTimer rightScrollTimer=new DispatcherTimer(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(30)};
#if APP_TESTS
  internal Func<bool> RightPressedForTests;
  internal Func<Point> RightPositionForTests;
  internal Action<bool,string[]> ContextMenuForTests;
#endif
  void InitializeRightScroll(){rightScrollTimer.Tick+=delegate{
   bool pressed=Mouse.RightButton==MouseButtonState.Pressed;Point point=Mouse.GetPosition(List);
#if APP_TESTS
   if(RightPressedForTests!=null)pressed=RightPressedForTests();if(RightPositionForTests!=null)point=RightPositionForTests();
#endif
   if(!contextPending){rightScrollTimer.Stop();return;}if(!pressed){FinishContextEntry(rightHoldClock.Elapsed);return;}ContinueRightGesture(point);if(rightDragging)RightAutoScroll(point);
  };}
  internal void RightAutoScroll(Point point){
   if(!rightDragging||rightDragLast==null)return;
   // Keep the scroll target tied to the marked item. ScrollIntoView handles both
   // virtualized logical scrolling and pixel-based panel layouts asynchronously.
   int direction=point.Y<45?-1:point.Y>List.ActualHeight-30?1:0;
   if(direction==0)return;
   double outside=direction<0?Math.Max(0,-point.Y):Math.Max(0,point.Y-List.ActualHeight);
   int speed=1+Math.Min(23,(int)(outside/12));
   int current=List.Items.IndexOf(rightDragLast),next=Math.Max(0,Math.Min(List.Items.Count-1,current+direction*speed*Math.Max(1,DisplayColumns)));
   if(current<0||next==current)return;
   var entry=List.Items[next] as Entry;if(entry==null)return;
   ContinueRightMark(entry);List.ScrollIntoView(entry);
  }

  internal static bool IsContextHold(TimeSpan elapsed,bool moved){return !moved && elapsed>=TimeSpan.FromMilliseconds(600);}
  internal bool CanShowWindowsMenu {get{return !IsRemote&&!IsArchive&&!IsVirtualBrowser && ShellFileMenu.Compatible(Selected().Where(x=>!x.IsParent).Select(x=>x.FullPath).ToArray());}}
  internal void SelectContextEntry(Entry entry){if(entry==null)return;activate(this);if(windowsSelection){if(!List.SelectedItems.Contains(entry))List.SelectedItem=entry;}else{if(!entry.IsMarked&&List.Items.Cast<Entry>().Any(x=>x.IsMarked))MarkAll(false);List.SelectedItem=entry;}}
  internal void FocusRightEntry(Entry entry){if(entry==null)return;bool previous=synchronizingSelection;synchronizingSelection=true;try{List.SelectedItem=entry;}finally{synchronizingSelection=previous;}SyncWindowsSelection();}
  internal void BeginContextEntry(Entry entry,Point point){contextPressedEntry=entry;activate(this);FocusRightEntry(entry);contextPressTimestamp=Environment.TickCount;rightStart=point;rightMoved=false;contextPending=true;StartRightHoldIndicator(point);rightScrollTimer.Start();}
  void BeginFileContextGesture(MouseButtonEventArgs e){var row=RowAt(e.GetPosition(List));if(row==null){if(IsRecycleBin){ShowRecycleMenu(List);e.Handled=true;}return;}BeginContextEntry((Entry)row.Content,e.GetPosition(List));contextPressTimestamp=e.Timestamp;bool previous=synchronizingSelection;synchronizingSelection=true;try{row.Focus();}finally{synchronizingSelection=previous;}SyncWindowsSelection();Mouse.Capture(List,CaptureMode.SubTree);e.Handled=true;}
  void ContinueFileContextGesture(MouseEventArgs e){if(e.RightButton==MouseButtonState.Pressed)ContinueRightGesture(e.GetPosition(List));}
  void ContinueRightGesture(Point point){if(!contextPending)return;var delta=point-rightStart;if(!rightMoved&&(Math.Abs(delta.X)>=SystemParameters.MinimumHorizontalDragDistance||Math.Abs(delta.Y)>=SystemParameters.MinimumVerticalDragDistance)){rightMoved=true;HideRightHoldIndicator();BeginRightMark(contextPressedEntry);}if(rightDragging&&point.Y>=0&&point.Y<List.ActualHeight){var row=RowAt(point);if(row!=null)ContinueRightMark((Entry)row.Content);}}

  internal void FinishContextEntry(TimeSpan elapsed){if(!contextPending)return;if(!rightMoved&&IsContextHold(elapsed,false)){CompleteProgramContextHold();return;}var entry=contextPressedEntry;bool moved=rightMoved;contextPending=false;HideRightHoldIndicator();EndRightMark();Mouse.Capture(null);if(!moved&&entry!=null)ToggleMark(entry);}
  void EndFileContextGesture(MouseButtonEventArgs e){if(!contextPending){if(holdMenuShown)e.Handled=true;return;}FinishContextEntry(TimeSpan.FromMilliseconds(unchecked((uint)(e.Timestamp-contextPressTimestamp))));e.Handled=true;}
  internal async void ShowFileContextMenu(bool native){if(LocalLoading||IsLoading)return;activate(this);
#if APP_TESTS
   if(ContextMenuForTests!=null){ContextMenuForTests(native,Selected().Where(x=>!x.IsParent).Select(x=>x.FullPath).ToArray());return;}
#endif
   if(IsRecycleBin){ShowRecycleMenu(List);return;}
   if(native&&CanShowWindowsMenu){try{await ShellMenuWorker.Show(Window.GetWindow(this),Selected().Where(x=>!x.IsParent).Select(x=>x.FullPath).ToArray());if(IsLoaded)Refresh();}catch(OperationCanceledException){}catch(Exception ex){if(IsLoaded)MessageBox.Show(Window.GetWindow(this),ex.Message,L.Text("context.windows"));}return;}if(List.ContextMenu!=null){List.ContextMenu.PlacementTarget=List;List.ContextMenu.IsOpen=true;}}
 }
 public partial class MainWindow {
  internal static FrameworkElement MenuCommandIcon(string icon)
  {
   string glyph;
   switch (icon)
   {
    case "label": glyph = "\uE8EC"; break;
    case "close": glyph = "\uE711"; break;
    case "history": glyph = "\uE81C"; break;
    case "unlock": glyph = "\uE785"; break;
    case "terminal": glyph = "\uE756"; break;
    default: return DesktopIcons.Toolbar(icon,16);
   }
   return new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"),
       FontSize = 15, Foreground = FluentTheme.Accent, HorizontalAlignment = HorizontalAlignment.Center };
  }

  internal void AddFileContextCommands(ContextMenu menu,FilePanel panel){
   menu.MinWidth=350;var previous=menu.Items.Cast<object>().ToArray();menu.Items.Clear();var extra=new MenuItem{Header=L.Text("context.more")};foreach(var old in previous){var item=old as MenuItem;if(item!=null&&new[]{L.Text("action.copyToClipboard"),L.Text("action.cut"),L.Text("action.paste"),L.Text("shell.propertiesShortcut"),L.Text("action.createChecksums"),L.Text("clipboard.copyFullPaths"),L.Text("tags.edit")}.Contains(Convert.ToString(item.Header)))continue;extra.Items.Add(old);}
   var commands=new List<Tuple<MenuItem,Func<bool>>>();int index=0;Func<Entry[]> selected=()=>panel.Selected().Where(x=>!x.IsParent).ToArray();Func<bool> any=()=>selected().Length>0;
   Func<bool> file=()=>selected().Length==1&&!selected()[0].IsDirectory;Func<bool> ready=()=>!busy&&!PanelsLoading&&fileToolsRunning==0;
   Action<string,string,string,Action,Func<bool>> add=(key,shortcut,icon,run,allowed)=>{var item=new MenuItem{Header=L.Text(key),InputGestureText=shortcut,Tag=key};if(icon!=null)item.Icon=MenuCommandIcon(icon);item.Click+=delegate{SetActive(panel);if(ready()&&allowed())run();};menu.Items.Insert(index++,item);commands.Add(Tuple.Create(item,allowed));};
   Func<bool> local = () => !panel.IsArchive && !panel.IsRemote && !panel.IsVirtualBrowser;
   Func<bool> localFolder = () => local() && selected().Length == 1 && selected()[0].IsDirectory;
   var shelvesMenu=new MenuItem{Header=L.Text("projection.addToBasket"),InputGestureText="Alt+A",Tag="shelf-add-menu"};menu.Items.Insert(index++,shelvesMenu);shelvesMenu.Items.Add(new MenuItem{Header=L.Text("shelf.choose"),IsEnabled=false});shelvesMenu.SubmenuOpened+=delegate{shelvesMenu.Items.Clear();foreach(var shelf in FileBasket.Data().Shelves){var choice=new MenuItem{Header=shelf.Name};choice.Click+=delegate{SetActive(panel);AddShelfReferences(selected().Select(x=>x.FullPath).ToArray(),shelf.Id);};shelvesMenu.Items.Add(choice);}if(shelvesMenu.Items.Count==0){var choice=new MenuItem{Header=L.Text("shelf.title")};choice.Click+=delegate{SetActive(panel);AddShelfReferences(selected().Select(x=>x.FullPath).ToArray(),"default");};shelvesMenu.Items.Add(choice);}};menu.Opened+=delegate{shelvesMenu.IsEnabled=ready()&&any()&&!panel.IsRemote&&!panel.IsArchive&&!panel.IsExt;};
   add("context.open","Enter","folder",()=>panel.OpenSelected(),()=>panel.List.SelectedItem is Entry);
   add("context.folderNewTab","","folder",async delegate
   {
    await panel.OpenLocationTab(new SavedTab { Path = selected()[0].FullPath });
   },localFolder);
   add("context.folderOtherPanel","","folder",delegate
   {
    var target = panel == left ? right : left;
    if (!target.IsLoading && !target.LocalLoading) target.Navigate(selected()[0].FullPath,true);
   },localFolder);
   add("action.findFiles","","search",()=>FindFilesInFolder(selected()[0].FullPath),localFolder);
   add("context.preview","F3","view",()=>panel.ViewSelected(),file);
   add("action.edit","F4","edit",EditSelected,()=>file()&&!panel.IsExt);add("codeEditor.external","Shift+F4","edit",EditExternalSelected,()=>file()&&!panel.IsExt);
   Func<bool> convertible=()=>!panel.IsRemote&&!panel.IsArchive&&!panel.IsVirtualBrowser&&any()&&selected().All(x=>x.IsDirectory&&!x.IsLink||!x.IsDirectory&&(MediaCatalog.IsImage(x.FullPath)||MediaCatalog.IsAudio(x.FullPath)));
   add("media.contextConvert","","sync",delegate{var cursor=panel.List.SelectedItem as Entry;var first=cursor!=null&&selected().Contains(cursor)?cursor:selected()[0];OpenMediaConverter(first.IsDirectory||MediaCatalog.IsImage(first.FullPath));},convertible);
   var convert=commands.Last().Item1;
   add("mediaEditor.title","","edit",delegate{OpenMediaEditor(selected().Select(x=>x.FullPath).ToArray(),this,false);},()=>local()&&any()&&selected().All(x=>!x.IsDirectory&&MediaNames.Supported(x.FullPath)));
   var contextualKeys=new HashSet<string>{"context.folderNewTab","context.folderOtherPanel","action.findFiles","action.batchRename","action.createChecksums","mediaEditor.title"};
   menu.Items.Insert(index++,new Separator());
   add("action.copy","F5","copy",()=>Transfer(false),any);add("action.move","F6","move",()=>Transfer(true),()=>any()&&!panel.IsArchive&&!panel.IsVirtualBrowser);
   add("action.copyToClipboard","Ctrl+C","copy",()=>CopyClipboard(false),any);add("action.cut","Ctrl+X","cut",()=>CopyClipboard(true),()=>any()&&!panel.IsArchive&&!panel.IsRemote&&!panel.IsExt);add("action.paste","Ctrl+V","paste",PasteClipboard,()=>!panel.IsVirtualBrowser&&!String.IsNullOrEmpty(panel.CurrentPath));
   add("tags.edit","","label",EditTags,()=>local()&&any()&&selected().All(item=>!item.IsLink));
   add("clipboard.copyFullPaths","Ctrl+Shift+C","copy",()=>CopyNames(true),any);
   add("action.batchRename","Ctrl+M","rename",MultiRename,()=>local()&&selected().Length>1);
   add("action.rename","Shift+F6","rename",Rename,()=>selected().Length==1&&!panel.IsVirtualBrowser);add("action.delete","F8","delete",DeleteSelected,()=>any()&&!panel.IsVirtualBrowser);
   menu.Items.Insert(index++,new Separator());
   add("action.compress","Alt+F5","pack",CreateArchive,()=>any()&&!panel.IsRemote&&!panel.IsArchive&&!panel.IsVirtualBrowser);
   add("action.extract","Alt+F9","unpack",ExtractArchives,()=>panel.IsArchive||any()&&!panel.IsRemote&&!panel.IsExt&&!panel.IsVirtualBrowser&&selected().All(x=>!x.IsDirectory));
   menu.Items.Insert(index++,new Separator());
   add("action.createChecksums","",null,CreateChecksumsDialog,()=>local()&&any()&&selected().All(x=>!x.IsDirectory));
   add("shell.propertiesShortcut","",null,ShowProperties,()=>any()&&!panel.IsRemote&&!panel.IsArchive&&!panel.IsExt);menu.Items.Add(extra);
   add("ownership.title","",null,()=>TakeFileOwnership(panel,selected()),()=>local()&&any()&&selected().All(x=>FileOwnership.IsCandidate(x.FullPath)&&!x.IsLink));
   contextualKeys.Add("ownership.title");
   var system=new MenuItem{Header=L.Text("context.windows"),Tag="context.windows",ToolTip=L.Text("context.windowsHint")};system.Click+=delegate{panel.ShowFileContextMenu(true);};menu.Items.Add(new Separator());menu.Items.Add(system);
   menu.Opened+=delegate{SetActive(panel);foreach(var command in commands){bool applicable=command.Item2();command.Item1.IsEnabled=ready()&&applicable;if(contextualKeys.Contains((string)command.Item1.Tag))command.Item1.Visibility=applicable?Visibility.Visible:Visibility.Collapsed;}convert.Visibility=convertible()?Visibility.Visible:Visibility.Collapsed;system.Visibility=panel.CanShowWindowsMenu?Visibility.Visible:Visibility.Collapsed;system.IsEnabled=ready();};
  }
 }
}
