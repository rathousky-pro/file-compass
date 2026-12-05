#if APP_TESTS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace FileCompass {
 internal static class OrganizationTests {
  internal static int Run(string root){
   Directory.CreateDirectory(root);var checks=new List<string>();var windows=new List<Window>();string oldTags=FileTagStore.TestPath,oldWorkflow=WorkflowStore.TestRoot;
   void check(bool valid,string label){if(!valid)throw new Exception(label);checks.Add(label);}
   void show(Window window){window.Left=-18000;window.Top=-18000;window.ShowInTaskbar=false;window.ShowActivated=false;window.WindowStartupLocation=WindowStartupLocation.Manual;windows.Add(window);window.Show();window.UpdateLayout();}
   try {
    System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));FluentTheme.Ensure();L.ChangeLanguage("cs");AppearanceTheme.Apply("White");
    WorkflowStore.TestRoot=Directory.CreateDirectory(Path.Combine(root,"store")).FullName;FileTagStore.TestPath=Path.Combine(WorkflowStore.TestRoot,"tags.xml");
    string files=Directory.CreateDirectory(Path.Combine(root,"Soubory")).FullName;string first=Path.Combine(files,"Návrh.txt"),second=Path.Combine(files,"Faktura.txt");File.WriteAllText(first,"unchanged first");File.WriteAllText(second,"unchanged second");var store=FileTagStore.Current;
    store.Change(new[]{first},new[]{"Projekt","Jen první"},0);store.Change(new[]{second},new[]{"Projekt","Jen druhý"},0);
    store.Annotate(new[]{first},null,5,"Připraveno k odeslání",true);store.Annotate(new[]{second},null,2,"Ověřit částku",true);
    store.Annotate(new[]{first,second},new Dictionary<string,bool>{{"Nový",true},{"Projekt",false}},null,null,false);
    var rows=store.Snapshot();check(rows.Length==2&&rows.All(x=>x.Tags.Contains("Nový")&&!x.Tags.Contains("Projekt")),"batch tag deltas add and remove across the selection");
    check(rows.Single(x=>x.Path==first).Tags.Contains("Jen první")&&rows.Single(x=>x.Path==second).Tags.Contains("Jen druhý"),"batch edits retain differing tags");
    check(rows.Single(x=>x.Path==first).Rating==5&&rows.Single(x=>x.Path==second).Rating==2&&rows.Single(x=>x.Path==second).Comment=="Ověřit částku","untouched ratings and comments are preserved");
    string stale=Path.Combine(files,"Stale.txt");File.WriteAllText(stale,"old");var expected=new Dictionary<string,string>{{stale,FileTagStore.Stamp(stale)}};File.Delete(stale);File.WriteAllText(stale,"replacement");bool blocked=false;try{store.Annotate(new[]{stale},null,5,null,false,expected);}catch(IOException){blocked=true;}check(blocked&&!store.Snapshot().Any(x=>x.Path==stale),"draft save rejects a replaced file before writing annotations");File.Delete(stale);
    store.Change(new[]{first},Array.Empty<string>(),1);check(store.Snapshot().Single(x=>x.Path==first).Rating==5,"legacy tag replacement retains annotations");
    var entry=new Entry{FullPath=first,Name="Návrh",Extension="txt"};FileTagStore.Apply(new[]{entry});check(entry.Rating==5&&entry.Comment.Contains("odeslání")&&entry.TagBadges.Length==1,"panel model exposes ratings and comments without tags");
    check(ProjectionFiles.Tagged("rating:4").SequenceEqual(new[]{first}),"rating projection selects matching files");check(ProjectionFiles.Tagged("comment:částku").SequenceEqual(new[]{second}),"comment projection searches text");
    store.ManageLabel("Jen druhý","Nový","#23744D");check(store.Snapshot().Single(x=>x.Path==second).Tags.SequenceEqual(new[]{"Nový"}),"renaming to an existing label merges without duplicate tags");
    store.ManageLabel("Nový",null,null,true);check(store.Snapshot().Single(x=>x.Path==second).Rating==2,"removing the final label retains rating and comment");
    string backup=Path.Combine(root,"backup.xml");store.Export(backup);store.Annotate(new[]{first},new Dictionary<string,bool>{{"Po záloze",true}},1,"Novější komentář",true);store.Import(backup);
    check(store.Snapshot().Single(x=>x.Path==first).Rating==1&&store.Snapshot().Single(x=>x.Path==first).Comment=="Novější komentář","import preserves newer annotations already stored locally");
    string bad=Path.Combine(root,"bad.xml");File.WriteAllText(bad,"<!DOCTYPE x [<!ENTITY leak SYSTEM 'file:///C:/Windows/win.ini'>]><FileTagData>&leak;</FileTagData>");bool rejected=false;try{store.Import(bad);}catch(System.Xml.XmlException){rejected=true;}catch(InvalidOperationException){rejected=true;}check(rejected,"import refuses XML external entities");
    string moved=Path.Combine(files,"Přejmenováno.txt");File.Move(first,moved);store.RepairLocations();check(store.Snapshot().Any(x=>x.Path==moved&&x.Comment=="Novější komentář"),"file identity resolves external rename on the same volume");File.WriteAllText(first,"new occupant");var replacement=new Entry{FullPath=first};FileTagStore.Apply(new[]{replacement});check(replacement.Rating==0&&replacement.TagNames.Length==0,"new occupant of the old path does not inherit annotations");
    string folder=Directory.CreateDirectory(Path.Combine(files,"Složka")).FullName;store.Annotate(new[]{folder},null,4,"Složka projektu",true);check(store.Snapshot().Any(x=>x.Path==folder&&x.Rating==4),"folders support ratings and comments");
    store.Annotate(new[]{second},new Dictionary<string,bool>{{"Společný",true},{"Jen druhý",true}},4,null,false);store.Annotate(new[]{moved},new Dictionary<string,bool>{{"Společný",true},{"Jen první",true}},1,null,false);
    var settings=new ProgramSettings{AutoRefresh=false,ColorTheme="White",PlacesVisible=true};settings.Favorites.Add(new FavoriteLocation{Name="Práce",Group="Projekty",Left=files,LeftLocation=new SavedTab{Path=files},Pinned=true});settings.Favorites.Add(new FavoriteLocation{Name="Dvojice",Group="Projekty",Left=files,Right=folder});settings.Save();
    var main=new MainWindow(files,settings){Width=1440,Height=900};show(main);NavigationTests.WaitPanels(main);NavigationTests.Wait(main.RefreshPlaces());check(main.placesTree.Items.Count>=7,"sidebar contains favorites tags recent places workspaces and locations: "+String.Join(";",main.placesTree.Items.OfType<TextBlock>().Select(x=>x.Text)));
    var editor=new AnnotationEditorWindow(main,new[]{moved,second});show(editor);NavigationTests.Wait(editor.LoadingTask);editor.UpdateLayout();check(editor.Chips["Společný"].IsChecked==true&&editor.Chips["Jen první"].IsChecked==null,"editor shows shared and partially assigned tags distinctly");
    check(editor.SelectedRating==null&&editor.ChangeComment.IsChecked!=true,"mixed values remain untouched when opening the editor");editor.TagInput.Text="Nový tag";editor.AddTags();check(editor.Changes["Nový tag"]&&editor.Chips.ContainsKey("Nový tag"),"new tag becomes an explicit chip delta");editor.CommentInput.Text="Společný komentář";check(editor.ChangeComment.IsChecked==true,"typing a comment explicitly marks it for update");check(store.Snapshot().All(x=>x.Comment!="Společný komentář"),"draft changes do not write before Save");NextStageTests.Draw(editor,Path.Combine(root,"annotations.png"));editor.Close();windows.Remove(editor);
    var favorites=settings.Favorites;int saves=0;var manager=new FavoritesManagerWindow(main,favorites,()=>saves++,x=>{},()=>{});show(manager);manager.List.SelectedIndex=1;manager.NameInput.Text="Dva panely";manager.GroupInput.Text="Zálohy";manager.Pinned.IsChecked=true;manager.SaveSelected();check(favorites[1].Name=="Dva panely"&&favorites[1].Group=="Zálohy"&&favorites[1].Pinned&&favorites[1].Right==folder,"favorite editor preserves panel pairs while editing metadata");manager.Move(-1);check(favorites[0].Name=="Dva panely"&&saves==2,"favorite ordering persists through its save callback");manager.Search.Text="Práce";check(manager.List.Items.Count==1,"favorites can be searched");manager.Search.Clear();NavigationTests.Wait(manager.CheckPaths());NextStageTests.Draw(manager,Path.Combine(root,"favorites.png"));manager.Close();windows.Remove(manager);
    RecentPlaces.Record(files);RecentPlaces.Record(files);check(RecentPlaces.Read().Items.Single().Visits==1,"recent places avoid inflating frequency during one session");RecentPlaces.Forget(files);check(RecentPlaces.Read().Items.Count==0,"forget removes a recent location");
    var workspace=main.CaptureWorkspace("Fotografie");WorkflowStore.Save("workspaces.xml",new WorkspaceData{Items=new List<Workspace>{workspace}});RecentPlaces.Record(files);
    var quick=new QuickOpenWindow(main,favorites,files);show(quick);NavigationTests.Wait(quick.LoadingTask);quick.Query.Text="#Společný";NavigationTests.Wait(quick.Filter());check(quick.Results.Items.OfType<QuickPlace>().Any(x=>x.Tag&&x.Name=="Společný"),"quick open finds exact tag collections");quick.Query.Text="Fotografie";NavigationTests.Wait(quick.Filter());check(quick.Results.Items.OfType<QuickPlace>().Any(x=>x.Workspace!=null),"quick open includes saved workspaces");quick.Query.Text=files+"\\";NavigationTests.Wait(quick.Filter());check(quick.Results.Items.OfType<QuickPlace>().Any(x=>x.Path==folder),"path completion lists child folders");NextStageTests.Draw(quick,Path.Combine(root,"quick-open.png"));quick.Close();windows.Remove(quick);
    var tags=new TagManagerWindow(main,()=>{});show(tags);NavigationTests.Wait(tags.LoadingTask);check(tags.Labels.Items.Count>0,"tag manager lists known labels with usage counts");NextStageTests.Draw(tags,Path.Combine(root,"tag-manager.png"));tags.Close();windows.Remove(tags);
    main.LeftPanelForOrganizationTest().SetMetadataColumns(new[]{"fcRating","fcTags","fcComment"});NavigationTests.Wait(main.RefreshPlaces());main.UpdateLayout();NextStageTests.Draw(main,Path.Combine(root,"places.png"));
    check(File.ReadAllText(moved)=="unchanged first"&&File.ReadAllText(second)=="unchanged second","annotation operations never modify file contents");
    File.WriteAllLines(Path.Combine(root,"result.txt"),checks.Concat(new[]{"PASS: "+checks.Count}));return 0;
   }catch(Exception ex){File.WriteAllLines(Path.Combine(root,"result.txt"),checks.Concat(new[]{"FAIL: "+ex}));return 1;}
   finally{foreach(var window in windows.AsEnumerable().Reverse().ToArray())window.Close();FileTagStore.TestPath=oldTags;WorkflowStore.TestRoot=oldWorkflow;}
  }
 }
 public partial class MainWindow {internal FilePanel LeftPanelForOrganizationTest(){return left;}}
}
#endif
