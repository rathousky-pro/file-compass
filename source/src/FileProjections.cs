using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace FileCompass
{
    public sealed class ProjectionSpec { public string Kind, Root, Query; public string[] Paths; public bool ExactLabel; }
    public sealed class Shelf { public string Id=Guid.NewGuid().ToString("N"); public string Name {get;set;}=""; public bool Persistent=true; public List<string> Paths=new List<string>(); }
    public sealed class BasketData { public List<string> Paths=new List<string>(); public List<Shelf> Shelves=new List<Shelf>(); public bool Initialized; }
    internal static class FileBasket {
        static string active="default";
        internal static BasketData Data(){var data=WorkflowStore.Load<BasketData>("basket.xml");if(!data.Initialized&&data.Shelves.Count==0)data.Shelves.Add(new Shelf{Id="default",Name=L.Text("shelf.title"),Paths=data.Paths.ToList()});return data;}
        internal static string Active {get{return active;}set{active=value;}}
        internal static Shelf Current(string id=null){var data=Data();return data.Shelves.FirstOrDefault(x=>x.Id==(id??active))??(id==null?data.Shelves.FirstOrDefault():null)??new Shelf{Id="default",Name=L.Text("shelf.title")};}
        internal static BasketData Load(){return new BasketData{Paths=Current().Paths};}
        internal static void Edit(Action<BasketData> action){WorkflowStore.Edit<BasketData>("basket.xml",data=>{if(!data.Initialized&&data.Shelves.Count==0)data.Shelves.Add(new Shelf{Id="default",Name=L.Text("shelf.title"),Paths=data.Paths.ToList()});data.Initialized=true;action(data);data.Paths=data.Shelves.FirstOrDefault()?.Paths.ToList()??new List<string>();});}
        internal static void Add(IEnumerable<string> paths,string targetId=null){string id=targetId??active;var added=paths.Select(Path.GetFullPath).ToArray();Edit(data=>{if(data.Shelves.Count==0)data.Shelves.Add(new Shelf{Id="default",Name=L.Text("shelf.title")});var shelf=data.Shelves.FirstOrDefault(x=>x.Id==id)??(id=="default"?data.Shelves.FirstOrDefault():null);if(shelf==null)throw new IOException(L.Text("shelf.choose"));shelf.Paths=shelf.Paths.Concat(added).Distinct(StringComparer.OrdinalIgnoreCase).ToList();if(shelf.Paths.Count>20000)throw new IOException(L.Text("projection.itemLimit"));});}
        internal static void Remove(IEnumerable<string> paths,string id=null){var removed=new HashSet<string>(paths,StringComparer.OrdinalIgnoreCase);Edit(data=>{var shelf=data.Shelves.FirstOrDefault(x=>x.Id==(id??active))??data.Shelves.FirstOrDefault();if(shelf!=null)shelf.Paths.RemoveAll(removed.Contains);});}
        internal static void Moved(IEnumerable<KeyValuePair<string,string>> moves){var mappings=moves.OrderByDescending(x=>x.Key.Length).ToArray();if(!Data().Shelves.Any(x=>x.Paths.Count>0))return;Edit(data=>{foreach(var shelf in data.Shelves)shelf.Paths=shelf.Paths.Select(path=>{foreach(var pair in mappings)if(path.Equals(pair.Key,StringComparison.OrdinalIgnoreCase)||path.StartsWith(pair.Key.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))return pair.Value.TrimEnd('\\')+path.Substring(pair.Key.TrimEnd('\\').Length);return path;}).Distinct(StringComparer.OrdinalIgnoreCase).ToList();});}
        internal static void CloseSession(){Edit(data=>{foreach(var shelf in data.Shelves.Where(x=>!x.Persistent))shelf.Paths.Clear();});}
    }
    internal static class FileAssociations
    {
        internal static void Moved(string from, string to) { Moved(new[] { new KeyValuePair<string,string>(from, to) }); }
        internal static void Moved(IEnumerable<KeyValuePair<string,string>> moves)
        {
            var snapshot = moves.ToArray(); FileTagStore.Moved(snapshot);
            try { FileBasket.Moved(snapshot); } catch (Exception ex) { if (!(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException)) throw; FileTagStore.LastError = ex.Message; }
        }
    }
    internal static class ProjectionFiles
    {
        internal static string Title(ProjectionSpec spec) { return spec.Kind == "Flat" ? L.Text("projection.flat") : spec.Kind == "Everything" ? L.Text("everything.title") : spec.Kind == "Tags" ? L.Text("tags.results") : spec.Kind == "Search" ? L.Text("search.resultsPanelTitle") : L.Text("projection.basket"); }
        internal static bool LabelMatches(string label, string query, bool exact)
        {
            return exact ? String.Equals(FileTagStore.DisplayName(label), query, StringComparison.OrdinalIgnoreCase)
                : label.IndexOf(query ?? "", StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        internal static string[] Tagged(string query, bool exact = false)
        {
            var rows = FileTagStore.Current.Snapshot(); if (FileTagStore.LastError != null) throw new IOException(L.Text("tags.loadError") + " " + FileTagStore.LastError);
            return rows.Where(x => AnnotationQuery.Matches(x.Tags,x.Rating,x.Comment,query,exact)).Select(x => x.Path).ToArray();
        }
        internal static string[] Scan(string root, CancellationToken token)
        {
            return Enumerate(root, token).ToArray();
        }

        internal static IEnumerable<string> Enumerate(string root, CancellationToken token)
        {
            int count = 0;
            var stack = new Stack<string>(); stack.Push(Path.GetFullPath(root));
            while (stack.Count > 0)
            {
                token.ThrowIfCancellationRequested(); string folder = stack.Pop();
                if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) continue;
                foreach (string path in Directory.EnumerateFileSystemEntries(folder))
                {
                    token.ThrowIfCancellationRequested(); var attributes = File.GetAttributes(path); if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if ((attributes & FileAttributes.Directory) != 0) stack.Push(path);
                    else
                    {
                        if (++count > 100000) throw new IOException(L.Text("projection.itemLimit"));
                        yield return path;
                    }
                    if (stack.Count > 100000) throw new IOException(L.Text("projection.itemLimit"));
                }
            }
        }
        internal static List<Entry> Rows(IEnumerable<string> paths, string root, CancellationToken token, bool flat = false)
        {
            var rows = new List<Entry> { new Entry { Name = "[..]", FullPath = root, IsDirectory = true, IsParent = true, Icon = DesktopIcons.FileIcon(root, true) } };
            foreach (string path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    FileSystemInfo info = Directory.Exists(path) ? (FileSystemInfo)new DirectoryInfo(path) : new FileInfo(path); if (!info.Exists) continue;
                    bool directory = (info.Attributes & FileAttributes.Directory) != 0; string extension = directory ? "" : Path.GetExtension(path).TrimStart('.'); string folder = Path.GetDirectoryName(path);
                    string location = folder.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) ? folder.Substring(root.TrimEnd('\\').Length + 1) : folder.Equals(root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) ? "" : folder;
                    string name = directory ? "[" + info.Name + "]" : extension.Length == 0 ? info.Name : Path.GetFileNameWithoutExtension(path);
                    rows.Add(new Entry { FullPath = info.FullName, Name = name, Extension = extension, IsDirectory = directory, IsLink = (info.Attributes & FileAttributes.ReparsePoint) != 0, IsHidden = (info.Attributes & FileAttributes.Hidden) != 0, IsSystem = (info.Attributes & FileAttributes.System) != 0, Bytes = directory ? 0 : ((FileInfo)info).Length, ModifiedTime = info.LastWriteTime, Modified = info.LastWriteTime.ToString("dd.MM.yyyy HH:mm"), Attributes = info.Attributes.ToString(), Icon = DesktopIcons.FileIcon(path, directory), LocationName = flat ? null : String.IsNullOrEmpty(location) ? info.Name : location + "  \u203A  " + info.Name, FlatLocation = flat ? String.IsNullOrEmpty(location) ? "." : location : null });
                }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            FileTagStore.Apply(rows); return rows;
        }
    }
    public partial class FilePanel
    {
        ProjectionSpec projection;
        internal bool IsProjection { get { return projection != null; } }
        internal ProjectionSpec Projection { get { return projection; } }
        internal void ShowProjection(ProjectionSpec spec, bool newTab = true)
        {
            if (LocalLoading || IsLoading) return;
            if (newTab) NewTab(); NavigationTask = LoadProjection(spec);
        }
        async Task LoadProjection(ProjectionSpec spec)
        {
            if (spec != null && spec.Kind == "Flat")
            {
                await LoadFlatView(spec);
                return;
            }
            ExitFlatLocationColumn();
            CancelNavigation(); var cancel = new CancellationTokenSource(); navigationCancellation = cancel; var token = cancel.Token; int request = ++navigationVersion;
            LocalLoading = true; List.IsEnabled = false; status.Text = L.Text("panel.loadingFolder");
            string root = null; Exception failure = null;
            try
            {
                if (spec == null || (spec.Kind != "Flat" && spec.Kind != "Basket" && spec.Kind != "Everything" && spec.Kind != "Tags" && spec.Kind != "Search")) throw new IOException(L.Text("projection.invalid"));
                root = String.IsNullOrEmpty(spec.Root) ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : Path.GetFullPath(spec.Root);
                string[] paths = spec.Kind == "Search" ? (spec.Paths ?? new string[0]) : spec.Kind == "Everything" ? await EverythingSearch.Search(spec.Query, token).ConfigureAwait(false) : await Task.Run(() => spec.Kind == "Tags" ? ProjectionFiles.Tagged(spec.Query, spec.ExactLabel) : FileBasket.Current(spec.Query ?? "default").Paths.ToArray(), token).ConfigureAwait(false);
                var rows = await Task.Run(() => ProjectionFiles.Rows(paths, root, token), token).ConfigureAwait(false);
                if (spec.Kind == "Tags") rows = rows.Where(x => x.IsParent || AnnotationQuery.Matches(x.TagNames,x.Rating,x.Comment,spec.Query,spec.ExactLabel)).ToList();
                await Dispatcher.InvokeAsync(delegate
                {
                    if (request != navigationVersion || token.IsCancellationRequested) return;
                    if (IsArchive) CloseArchiveContext(); if (IsRemote) { RememberRemote(); Remote = null; }
                    projection = spec; CurrentPath = root; List.ItemsSource = rows; Sort(); if (rows.Count > 0) List.SelectedIndex = 0; ShowPath(); UpdateStatus();
                    capacity.Text = ProjectionFiles.Title(spec) + " \u00B7 " + (rows.Count - 1) + L.Text("common.itemCountSuffix"); capacity.ToolTip = spec.Kind == "Basket" ? L.Text("projection.basketHelp") : spec.Query ?? root;
                    UpdateConnectionButtons(); if (PathChanged != null) PathChanged(this, EventArgs.Empty);
                });
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { failure = ex; }
            try
            {
                if (!Dispatcher.HasShutdownStarted) await Dispatcher.InvokeAsync(delegate { if (request == navigationVersion) { LocalLoading = false; List.IsEnabled = true; navigationCancellation = null; if (failure != null) { status.Text = failure.Message; status.ToolTip = failure.Message; } } });
            }
            finally { cancel.Dispose(); }
        }
    }
    public partial class MainWindow
    {
        void ShowFlatView()
        {
            if (!active.ToggleFlatView())
                MessageBox.Show(this, L.Text("projection.localRequired"), ApplicationBrand.Name);
        }
        void ShowBasket() { if(bottomShelves!=null){bottomShelves.Visibility=Visibility.Visible;bottomShelves.IsExpanded=true;RefreshBottomShelves(true);bottomShelves.Focus();} }
        void ShowShelfManager(){var window=new ShelfWindow(this);window.Closed+=delegate{RefreshBottomShelves(true);};window.Show();}
        void AddToBasket(){if(active.IsArchive||active.IsRemote){MessageBox.Show(this,L.Text("projection.localRequired"));return;}AddShelfReferences(active.Selected().Where(x=>!x.IsParent).Select(x=>x.FullPath).ToArray());}
        async void RemoveFromBasket()
        {
            var panel = active; var paths = panel.Selected().Select(x => x.FullPath).ToArray();
            try { await Task.Run(() => FileBasket.Remove(paths,panel.Projection?.Query)); panel.Refresh(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, L.Text("projection.basket")); }
        }
        void SearchEverything()
        {
            string query = Ask(L.Text("everything.title"), L.Text("everything.prompt"), ""); if (query == null) return;
            try { query = EverythingSearch.Validate(query); active.ShowProjection(new ProjectionSpec { Kind = "Everything", Query = query, Root = active.SavedLocalFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) }); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, L.Text("everything.title")); }
        }
    }
}
