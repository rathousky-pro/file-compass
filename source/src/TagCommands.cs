using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace FileCompass
{
    public partial class MainWindow
    {
        internal static string[] DefaultLabels()
        {
            return new[] { L.Text("tags.important"), L.Text("tags.todo"), L.Text("tags.done"), L.Text("tags.old"),
                L.Text("tags.inProgress"), L.Text("tags.review"), L.Text("tags.waiting"), L.Text("tags.project"),
                L.Text("tags.archive"), L.Text("tags.personal") };
        }

        async void ShowTaggedFiles()
        {
            var panel = active;
            var selected = panel.Selected().ToArray();
            bool valid = !panel.IsRemote && !panel.IsArchive && !panel.IsVirtualBrowser && selected.Length > 0 && selected.All(x => !x.IsLink && !x.IsParent);
            var window = new TagPickerWindow(this, selected, valid);
            if (window.ShowDialog() != true) return;
            if (!window.Assign)
            {
                panel.ShowProjection(new ProjectionSpec { Kind = "Tags", Query = window.Query, ExactLabel = window.Exact,
                    Root = panel.SavedLocalFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) });
                return;
            }
            fileToolsRunning++;
            try
            {
                await Task.Run(() => FileTagStore.Current.Change(window.Paths, window.Labels, window.ChangeMode, window.Colors));
                panel.Refresh();
                if (window.Colors.Count > 0)
                {
                    var other = panel == left ? right : left;
                    if (!other.IsRemote && !other.IsArchive && !other.IsVirtualBrowser && !other.LocalLoading) other.Refresh();
                }
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, L.Text("tags.saveFailed")); }
            finally { fileToolsRunning--; }
        }

        internal void EditTags() { ShowAnnotationEditor(); }
        internal static Border TagSwatch(System.Windows.Media.Brush color)
        {
            return new Border { Background = color, BorderBrush = CompactTheme.FieldLine, BorderThickness = new Thickness(1),
                Width = 13, Height = 13, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center };
        }

        void FilterTags()
        {
            string value = Ask(L.Text("tags.filter"), L.Text("tags.filterPrompt"), "");
            if (value != null) active.SetQuickFilter("#" + value.Trim().TrimStart('#'));
        }
    }
}

