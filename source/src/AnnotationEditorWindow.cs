using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace FileCompass {
 internal sealed class AnnotationEditorWindow : Window {
  internal readonly TextBox TagInput=new TextBox{MinWidth=200};
  internal readonly TextBox CommentInput=new TextBox{Tag="annotation-comment",AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=90,MaxLength=8192,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  internal readonly ComboBox RatingChoice=new ComboBox{MinWidth=200};
  internal readonly CheckBox ChangeComment=new CheckBox{Content=L.Text("organize.changeComment"),Margin=new Thickness(0,8,0,4)};
  internal readonly Dictionary<string,bool> Changes=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
  internal readonly Dictionary<string,CheckBox> Chips=new Dictionary<string,CheckBox>(StringComparer.OrdinalIgnoreCase);
  internal Task LoadingTask;
  internal int? SelectedRating {get{return !ratingChanged||RatingChoice.SelectedIndex<=0?(int?)null:RatingChoice.SelectedIndex-1;}}
  readonly string[] paths;readonly WrapPanel chips=new WrapPanel(),suggestions=new WrapPanel();readonly Button save;
  readonly Dictionary<string,string> initialStamps=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  FileTagRecord[] records=Array.Empty<FileTagRecord>();string[] known=Array.Empty<string>();bool ready,closed,ratingChanged;
  internal AnnotationEditorWindow(Window owner,string[] selected) {
   paths=selected;CopyUi.Style(this,owner,L.Text("organize.annotations"),760);MaxHeight=SystemParameters.WorkArea.Height;var frame=SettingsUx.Frame(this,L.Text("organize.annotations"),out var actions);
   var body=new StackPanel{Margin=new Thickness(22,12,22,18)};frame.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
   body.Children.Add(CopyUi.Label(L.Format("tags.selectionCount",paths.Length)));body.Children.Add(new TextBlock{Text=L.Text("organize.draftHelp"),Foreground=FluentTheme.Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,12)});
   body.Children.Add(CopyUi.Label(L.Text("organize.tags")));body.Children.Add(chips);
   var row=new DockPanel{Margin=new Thickness(0,6,0,3)};var add=CopyUi.Button(L.Text("organize.addTag"),AddTags);DockPanel.SetDock(add,Dock.Right);row.Children.Add(add);row.Children.Add(TagInput);body.Children.Add(row);body.Children.Add(suggestions);
   TagInput.TextChanged+=delegate{ShowSuggestions();};TagInput.PreviewKeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Enter||e.Key==Key.OemComma){AddTags();e.Handled=true;}};
   body.Children.Add(new TextBlock{Text=L.Text("organize.mixedTags"),Foreground=FluentTheme.Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,16)});
   body.Children.Add(CopyUi.Label(L.Text("organize.rating")));RatingChoice.Items.Add(L.Text("organize.unchanged"));RatingChoice.Items.Add(L.Text("organize.unrated"));for(int i=1;i<=5;i++)RatingChoice.Items.Add(new string('★',i));RatingChoice.SelectedIndex=0;RatingChoice.SelectionChanged+=delegate{if(ready)ratingChanged=true;};body.Children.Add(RatingChoice);
   body.Children.Add(ChangeComment);body.Children.Add(CommentInput);CommentInput.TextChanged+=delegate{if(ready)ChangeComment.IsChecked=true;};
   var cancel=CopyUi.Button(L.Text("action.cancel"),()=>DialogResult=false);cancel.IsCancel=true;actions.Children.Add(cancel);
   save=CopyUi.Button(L.Text("action.save"),async delegate{await Save();});save.IsEnabled=false;FluentTheme.Primary(save);actions.Children.Add(save);
   PreviewKeyDown+=async delegate(object s,KeyEventArgs e){if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;await Save();}};
   Loaded+=delegate{LoadingTask=Load();};Closed+=delegate{closed=true;};
  }
  async Task Load(){
   try{var data=await Task.Run(()=>{FileTagStore.Current.RepairLocations();foreach(string path in paths)initialStamps[path]=FileTagStore.Stamp(path);return FileTagStore.Current.Snapshot(out _,out known);});if(closed)return;if(FileTagStore.LastError!=null)throw new IOException(FileTagStore.LastError);
    records=paths.Select(path=>data.FirstOrDefault(x=>String.Equals(x.Path,path,StringComparison.OrdinalIgnoreCase)&&FileTagStore.MatchesCurrentItem(x))??new FileTagRecord{Path=path}).ToArray();
    foreach(string tag in records.SelectMany(x=>x.Tags??Array.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase))AddChip(tag);
    int[] ratings=records.Select(x=>x.Rating).Distinct().ToArray();if(ratings.Length==1)RatingChoice.SelectedIndex=ratings[0]+1;
    string[] comments=records.Select(x=>x.Comment??"").Distinct().ToArray();CommentInput.Text=comments.Length==1?comments[0]:"";CommentInput.ToolTip=comments.Length>1?L.Text("organize.mixedComment"):L.Text("organize.changeComment");
    ready=true;save.IsEnabled=true;ShowSuggestions();TagInput.Focus();
   }catch(Exception ex){if(!closed)MessageBox.Show(this,ex.Message,L.Text("tags.loadError"));}
  }
  void AddChip(string tag){if(Chips.ContainsKey(tag))return;int count=records.Count(x=>(x.Tags??Array.Empty<string>()).Contains(tag,StringComparer.OrdinalIgnoreCase));var chip=new CheckBox{Content=tag,IsThreeState=true,IsChecked=count==records.Length&&count>0?true:count==0?false:(bool?)null,ToolTip=L.Text("organize.mixedTags"),VerticalAlignment=VerticalAlignment.Center,Padding=new Thickness(4)};chip.Click+=delegate{bool enabled=chip.IsChecked!=false;chip.IsChecked=enabled;Changes[tag]=enabled;};Chips[tag]=chip;var caption=new DockPanel();var remove=CopyUi.Button("×",delegate{chip.IsChecked=false;Changes[tag]=false;});remove.MinWidth=22;remove.Padding=new Thickness(3,0,3,0);remove.ToolTip=L.Text("action.remove");DockPanel.SetDock(remove,Dock.Right);caption.Children.Add(remove);caption.Children.Add(chip);chips.Children.Add(new Border{Child=caption,Background=CompactTheme.WhiteSurface,BorderBrush=CompactTheme.ControlLine,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7),Padding=new Thickness(6,3,3,3),Margin=new Thickness(0,3,7,3)});}
  internal void AddTags(){try{foreach(string tag in FileTagStore.Normalize(TagInput.Text)){AddChip(tag);Chips[tag].IsChecked=true;Changes[tag]=true;}TagInput.Clear();}catch(IOException ex){MessageBox.Show(this,ex.Message,L.Text("tags.edit"));}}
  void ShowSuggestions(){suggestions.Children.Clear();if(!ready)return;foreach(string tag in known.Concat(MainWindow.DefaultLabels()).Distinct(StringComparer.OrdinalIgnoreCase).Where(x=>x.IndexOf(TagInput.Text,StringComparison.CurrentCultureIgnoreCase)>=0&&!Chips.ContainsKey(x)).Take(10)){var b=CopyUi.Button(tag,delegate{TagInput.Text=tag;AddTags();});b.Margin=new Thickness(0,2,5,2);suggestions.Children.Add(b);}}
  async Task Save(){if(!ready||!save.IsEnabled)return;try{if(!String.IsNullOrWhiteSpace(TagInput.Text)){FileTagStore.Normalize(TagInput.Text);AddTags();}int? rating=SelectedRating;bool comment=ChangeComment.IsChecked==true;string text=CommentInput.Text;save.IsEnabled=false;await Task.Run(()=>FileTagStore.Current.Annotate(paths,Changes,rating,text,comment,initialStamps));if(!closed)DialogResult=true;}catch(Exception ex){if(!closed){save.IsEnabled=true;MessageBox.Show(this,ex.Message,L.Text("tags.saveFailed"));}}}
 }
 public partial class MainWindow {
  internal async void ShowAnnotationEditor(string[] paths=null){
   if(paths==null){if(active.IsRemote||active.IsArchive||active.IsExt){MessageBox.Show(this,L.Text("tags.localSelectionRequired"));return;}paths=active.Selected().Where(x=>!x.IsParent&&!x.IsLink).Select(x=>x.FullPath).ToArray();}
   if(paths.Length==0)return;
   var dialog=new AnnotationEditorWindow(this,paths);if(dialog.ShowDialog()!=true)return;await RefreshOrganization();
  }
  internal async Task RefreshOrganization(){
   foreach(var panel in new[]{left,right})if(!panel.IsRemote&&!panel.IsArchive&&!panel.IsExt&&!panel.LocalLoading){FileTagStore.Apply(panel.List.Items.OfType<Entry>());panel.Refresh();}
   await RefreshPlaces();
  }
 }
}
