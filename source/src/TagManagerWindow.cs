using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace FileCompass {
 internal sealed class TagManagerWindow : Window {
  internal readonly ListBox Labels=new ListBox{MinHeight=180,DisplayMemberPath="Caption"};
  internal readonly TextBox Search=new TextBox(),NameInput=new TextBox();
  internal readonly ComboBox ColorChoice=new ComboBox();
  internal Task LoadingTask;readonly Action changed;bool closed;
  internal sealed class Row {internal string Name,Color;internal int Count;public string Caption{get{return Name+"  ("+Count+")";}}}
  internal TagManagerWindow(Window owner,Action changed){
   this.changed=changed;CopyUi.Style(this,owner,L.Text("organize.manageTags"),780);Height=600;SizeToContent=SizeToContent.Manual;var root=SettingsUx.Frame(this,L.Text("organize.manageTags"),out var actions);var body=new Grid{Margin=new Thickness(18)};body.ColumnDefinitions.Add(new ColumnDefinition());body.ColumnDefinitions.Add(new ColumnDefinition());root.Children.Add(body);
   var listing=new DockPanel{Margin=new Thickness(0,0,16,0)};body.Children.Add(listing);Search.Margin=new Thickness(0,0,0,8);Search.ToolTip=L.Text("organize.tags");DockPanel.SetDock(Search,Dock.Top);listing.Children.Add(Search);listing.Children.Add(Labels);
   var editor=new StackPanel();Grid.SetColumn(editor,1);body.Children.Add(editor);editor.Children.Add(CopyUi.Label(L.Text("common.nameLabel")));editor.Children.Add(NameInput);editor.Children.Add(CopyUi.Label(L.Text("tags.color")));editor.Children.Add(ColorChoice);
   foreach(var key in new[]{"Auto","Blue","Red","Orange","Green","Violet","Teal","Gray","Brown"})ColorChoice.Items.Add(new ComboBoxItem{Content=L.Text("tags.color"+key),Tag=key=="Auto"?null:new[]{"#326BB1","#A83252","#9F560E","#23744D","#754CAB","#287581","#57677E","#86602F"}[Array.IndexOf(new[]{"Blue","Red","Orange","Green","Violet","Teal","Gray","Brown"},key)]});
   editor.Children.Add(new TextBlock{Text=L.Text("organize.mergeHelp"),TextWrapping=TextWrapping.Wrap,Foreground=FluentTheme.Muted,Margin=new Thickness(0,12,0,12)});
   var row=new WrapPanel();editor.Children.Add(row);row.Children.Add(CopyUi.Button(L.Text("action.save"),async delegate{await SaveLabel(false);}));row.Children.Add(CopyUi.Button(L.Text("action.remove"),async delegate{await SaveLabel(true);}));
   editor.Children.Add(CopyUi.Button(L.Text("organize.removeUnused"),async delegate{try{foreach(var item in all.Where(x=>x.Count==0).ToArray())await Task.Run(()=>FileTagStore.Current.ManageLabel(item.Name,null,null,true));await Load();changed();}catch(Exception ex){MessageBox.Show(this,ex.Message);}}));
   actions.Children.Add(CopyUi.Button(L.Text("organize.export"),Export));actions.Children.Add(CopyUi.Button(L.Text("organize.import"),Import));actions.Children.Add(CopyUi.Button(L.Text("organize.repair"),async delegate{try{await Task.Run(()=>FileTagStore.Current.RepairLocations());await Load();changed();}catch(Exception ex){MessageBox.Show(this,ex.Message);}}));var close=CopyUi.Button(L.Text("action.close"),Close);close.IsCancel=true;actions.Children.Add(close);
   Search.TextChanged+=delegate{Filter();};Labels.SelectionChanged+=delegate{if(Labels.SelectedItem is Row selected){NameInput.Text=selected.Name;ColorChoice.SelectedItem=ColorChoice.Items.OfType<ComboBoxItem>().FirstOrDefault(x=>String.Equals(x.Tag as string,selected.Color,StringComparison.OrdinalIgnoreCase))??ColorChoice.Items[0];}};
   Loaded+=delegate{LoadingTask=Load();};Closed+=delegate{closed=true;};
  }
  Row[] all=Array.Empty<Row>();
  internal async Task Load(){var data=await Task.Run(()=>{var records=FileTagStore.Current.Snapshot(out var colors,out var known);if(FileTagStore.LastError!=null)throw new IOException(FileTagStore.LastError);return known.Concat(colors.Keys).Concat(records.SelectMany(x=>x.Tags??Array.Empty<string>())).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x).Select(name=>new Row{Name=name,Color=colors.TryGetValue(name,out var color)?color:null,Count=records.Count(x=>(x.Tags??Array.Empty<string>()).Contains(name,StringComparer.OrdinalIgnoreCase))}).ToArray();});if(closed)return;all=data;Filter();}
  void Filter(){string previous=(Labels.SelectedItem as Row)?.Name;Labels.ItemsSource=all.Where(x=>x.Name.IndexOf(Search.Text,StringComparison.CurrentCultureIgnoreCase)>=0).ToArray();Labels.SelectedItem=Labels.Items.OfType<Row>().FirstOrDefault(x=>x.Name==previous)??Labels.Items.OfType<Row>().FirstOrDefault();}
  async Task SaveLabel(bool remove){if(!(Labels.SelectedItem is Row selected))return;try{string name=remove?null:FileTagStore.Normalize(NameInput.Text).Single();string color=(ColorChoice.SelectedItem as ComboBoxItem)?.Tag as string;bool merge=!remove&&all.Any(x=>String.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase)&&!String.Equals(x.Name,selected.Name,StringComparison.OrdinalIgnoreCase));if((remove&&selected.Count>0||merge)&&MessageBox.Show(this,L.Text(remove?"organize.removeTagConfirm":"organize.mergeConfirm"),L.Text("organize.manageTags"),MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;await Task.Run(()=>FileTagStore.Current.ManageLabel(selected.Name,name,color,remove));await Load();changed();}catch(Exception ex){MessageBox.Show(this,ex.Message);}}
  void Export(){var dialog=new Microsoft.Win32.SaveFileDialog{Filter="XML (*.xml)|*.xml",FileName="FileCompass-tags-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".xml"};if(dialog.ShowDialog(this)!=true)return;try{FileTagStore.Current.Export(dialog.FileName);}catch(Exception ex){MessageBox.Show(this,ex.Message);}}
  async void Import(){var dialog=new Microsoft.Win32.OpenFileDialog{Filter="XML (*.xml)|*.xml"};if(dialog.ShowDialog(this)!=true)return;if(MessageBox.Show(this,L.Text("organize.importHelp"),L.Text("organize.import"),MessageBoxButton.OKCancel,MessageBoxImage.Information)!=MessageBoxResult.OK)return;try{string backup=Path.Combine(AppPaths.ConfigDirectory,"tags-backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".xml");await Task.Run(()=>{FileTagStore.Current.Export(backup);FileTagStore.Current.Import(dialog.FileName);});await Load();changed();}catch(Exception ex){MessageBox.Show(this,ex.Message);}}
 }
 public partial class MainWindow {internal void ShowTagManager(){new TagManagerWindow(this,()=>{_=RefreshOrganization();}).ShowDialog();}}
}
