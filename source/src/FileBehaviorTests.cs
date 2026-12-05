using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
namespace FileCompass
{
    internal static class FileBehaviorTests
    {
        // Original comparator retained as an independent compatibility oracle.
        static int LegacyCompare(string left, string right) {
            int a=0,b=0;
            while(a<left.Length && b<right.Length) {
                bool da=left[a]>='0'&&left[a]<='9', db=right[b]>='0'&&right[b]<='9'; int ea=a,eb=b;
                while(ea<left.Length&&(left[ea]>='0'&&left[ea]<='9')==da)ea++;
                while(eb<right.Length&&(right[eb]>='0'&&right[eb]<='9')==db)eb++;
                int result;
                if(da&&db) {
                    int sa=a,sb=b;while(sa<ea&&left[sa]=='0')sa++;while(sb<eb&&right[sb]=='0')sb++;
                    result=(ea-sa).CompareTo(eb-sb);
                    if(result==0)result=String.CompareOrdinal(left,sa,right,sb,ea-sa);
                    if(result==0)result=(ea-a).CompareTo(eb-b);
                }else result=CultureInfo.CurrentCulture.CompareInfo.Compare(left.Substring(a,ea-a),right.Substring(b,eb-b),CompareOptions.IgnoreCase);
                if(result!=0)return result;a=ea;b=eb;
            }
            return(left.Length-a).CompareTo(right.Length-b);
        }
        internal static int Run(string root)
        {
            Directory.CreateDirectory(root); var checks = new List<string>(); MainWindow main = null;string oldQueue=DurableQueue.TestDirectory;DurableQueue.TestDirectory=Directory.CreateDirectory(Path.Combine(root,"queue-state")).FullName;
            Action<bool,string> check = delegate(bool valid, string name) { if (!valid) throw new Exception(name); checks.Add(name); };
            try {
                var cultureBefore = CultureInfo.CurrentCulture;
                try {
                    var samples=new[]{"","a","A","a0","a00","a01","a1","a10","a2","a0002","číslo2.txt","ČÍSLO10.txt","žluťoučký 01","é1","e\u03011",".git","a-1","a 2","a.2","a2b3","a2b03","😀2","😀10"};
                    foreach(string culture in new[]{"cs-CZ","en-US","tr-TR"}) {
                        CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo(culture);
                        foreach(string a in samples)foreach(string b in samples)if(Math.Sign(LegacyCompare(a,b))!=Math.Sign(FileBehavior.CompareNames(a,b,true)))throw new Exception("Natural ordering changed: "+culture+" / "+a+" / "+b);
                    }
                    check(true,"1587 comparisons preserve original natural ordering across three cultures");
                }finally{CultureInfo.CurrentCulture=cultureBefore;}
                var renamed = new Entry { Name = "foto2", Extension = "txt" };
                check(renamed.FullName == "foto2.txt", "full name starts with the original extension");
                renamed.Name = "foto10"; renamed.Extension = "pdf";
                check(renamed.FullName == "foto10.pdf" && FilePanel.EntryName(renamed) == "foto10.pdf", "cached names follow name and extension changes");
                renamed.Name = "[folder]"; renamed.IsDirectory = true;
                check(renamed.FullName == "folder", "cached names follow a change from file to folder");
                check(FileBehavior.NameSelectionLength("photo.part.jpg") == 10 && FileBehavior.NameSelectionLength(".env") == 4 && FileBehavior.NameSelectionLength("README") == 6, "rename preserves final extension and selects dotfiles and extensionless names completely");
                check(FileBehavior.CompareNames("foto2", "foto10", true) < 0 && FileBehavior.CompareNames("foto2", "foto10", false) > 0, "natural and lexical sorting differ as expected");
                check(FileBehavior.CompareNames("x9999999999999999999999999999999", "x10000000000000000000000000000000", true) < 0, "numeric comparison cannot overflow");
                check(FileBehavior.CompareNames("x2", "x02", true) < 0, "equal numbers have stable leading-zero order");
                var previous = CultureInfo.CurrentCulture;
                try { System.Threading.Thread.CurrentThread.CurrentCulture = new CultureInfo("cs"); check(FileBehavior.CompareNames("číslo2", "dopis1", true) < 0, "text comparison respects Czech collation"); } finally { System.Threading.Thread.CurrentThread.CurrentCulture = previous; }
                var settings = new ProgramSettings { DefaultCopyVerify = true, DefaultCopyTimes = false, DefaultCopyAttributes = false, DefaultCopyPermissions = true, DefaultCopyEmptyFolders = false, DefaultCopySkipHidden = true, DeleteToRecycleBin = false };
                string config = Path.Combine(root, "preferences.xml"); settings.Save(config); var restored = ProgramSettings.Load(config);
                check(restored.DefaultCopyVerify && !restored.DefaultCopyTimes && !restored.DefaultCopyAttributes && restored.DefaultCopyPermissions && !restored.DefaultCopyEmptyFolders && restored.DefaultCopySkipHidden && !restored.DeleteToRecycleBin && restored.NaturalSorting && restored.RenameWithoutExtension, "operation defaults and behavior survive settings roundtrip");
                string folder = Directory.CreateDirectory(Path.Combine(root, "files")).FullName;
                Directory.CreateDirectory(Path.Combine(folder, "[brackets]")); File.WriteAllText(Path.Combine(folder, "foto10.txt"), "10"); File.WriteAllText(Path.Combine(folder, "foto2.txt"), "2");
                main = new MainWindow(folder, settings); main.Show(); NavigationTests.WaitPanels(main);
                var panel = FluentUiTests.Children<FilePanel>(main).First();
                var names = panel.List.Items.Cast<Entry>().Where(x => !x.IsDirectory).Select(x => x.FullName).ToArray();
                check(names.SequenceEqual(new[] { "foto2.txt", "foto10.txt" }), "real panel uses natural ordering");
                var directory = panel.List.Items.Cast<Entry>().Single(x => x.IsDirectory && !x.IsParent);
                check(directory.ListName == "[brackets]" && directory.FullName == "[brackets]", "display preference does not strip real brackets from directory names");
                check(panel.List.Items.Cast<Entry>().Single(x => x.FullName == "foto2.txt").NameToolTip == "foto2.txt", "tooltip includes complete filename and extension");
                var cursor = panel.List.Items.Cast<Entry>().Single(x => x.FullName == "foto2.txt"); panel.List.SelectedItem = cursor;
                panel.SetQuickFilter("*.txt;*.pdf");
                check(panel.List.Items.Cast<Entry>().Count(x => !x.IsDirectory) == 2, "multiple wildcard patterns retain both matching files");
                panel.SetQuickFilter("foto?.txt");
                check(panel.List.Items.Cast<Entry>().Where(x => !x.IsParent).Single() == cursor, "changing a wildcard query replaces its prepared patterns");
                cursor.TagNames = new[] { "Důležité" }; panel.SetQuickFilter("#důlež");
                check(panel.List.Items.Cast<Entry>().Where(x => !x.IsParent).Single() == cursor, "tag filtering replaces wildcard state and respects case-insensitive text");
                panel.SetQuickFilter("foto10");
                check(panel.List.Items.Cast<Entry>().Where(x => !x.IsParent).Single().FullName == "foto10.txt", "plain text filtering replaces tag state");
                panel.SetQuickFilter("");
                check(panel.List.Items.Cast<Entry>().Count(x => !x.IsParent) == 3, "clearing a filter restores files and folders");
                settings.FolderBrackets = true; settings.FullNameTooltips = false; settings.NaturalSorting = false; panel.ApplyDisplaySettings(settings);
                check(directory.ListName == "[[brackets]]" && directory.NameToolTip == null, "bracket and tooltip preferences update existing entries");
                check(panel.List.Items.Cast<Entry>().First(x => !x.IsDirectory).FullName == "foto10.txt", "sorting preference updates live");
                var selected = new List<Entry> { panel.List.Items.Cast<Entry>().First(x => !x.IsDirectory) };
                var copy = new CopySetupDialog(main, selected, root, new string[0], false, settings); var options = copy.CreateOptions(false);
                check(options.Verify && !options.Times && !options.Attributes && options.Permissions && !options.EmptyFolders && options.SkipHidden && options.Rule == CopyRule.Ask, "copy dialog starts with configured defaults and still asks before overwrite"); copy.Close();
                var editor = new ConfigurationDialog(main, L.Text("settings.fileOperations")); NetworkTests.Render(editor, Path.Combine(root, "settings.png")); editor.Close();
                NetworkTests.Render(main, Path.Combine(root, "main.png"));
                File.WriteAllLines(Path.Combine(root, "file-behavior-result.txt"), checks.Concat(new[] { "PASS: " + checks.Count })); return 0;
            } catch (Exception ex) { File.WriteAllText(Path.Combine(root, "file-behavior-result.txt"), String.Join("\n", checks) + "\nFAIL: " + ex); return 1; }
            finally { if (main != null) main.Close();DurableQueue.TestDirectory=oldQueue; }
        }
    }
}

