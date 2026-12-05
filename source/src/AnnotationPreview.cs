using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace FileCompass {
 internal sealed class AnnotationBadgeWidthConverter : System.Windows.Data.IValueConverter {
  public object Convert(object value,Type type,object parameter,System.Globalization.CultureInfo culture){double width=value is double n?n:0;return Double.IsNaN(width)||width<230?0:Math.Min(165,Math.Max(0,width-190));}
  public object ConvertBack(object value,Type type,object parameter,System.Globalization.CultureInfo culture){return System.Windows.Data.Binding.DoNothing;}
 }
 public partial class FilePanel {
  WrapPanel annotationPreview;TextBlock annotationText;Entry annotationEntry;
  void InstallAnnotationPreview(DockPanel body){
   var panel=new DockPanel{Margin=new Thickness(7,2,7,5)};annotationPreview=new WrapPanel();panel.Children.Add(annotationPreview);DockPanel.SetDock(panel,Dock.Top);body.Children.Add(panel);
   for(int i=0;i<=5;i++){int rating=i;var button=CopyUi.Button(i==0?"☆":new string('★',i),async delegate{await RatePreview(rating);});button.ToolTip=L.Text("organize.rating")+": "+i;button.MinWidth=25;button.Padding=new Thickness(4,2,4,2);button.Margin=new Thickness(0,0,3,0);annotationPreview.Children.Add(button);}
   var edit=CopyUi.Button(L.Text("organize.editAnnotations"),delegate{if(annotationEntry!=null&&(Window.GetWindow(this) as MainWindow) is MainWindow main)main.ShowAnnotationEditor(new[]{annotationEntry.FullPath});});annotationPreview.Children.Add(edit);
   annotationText=new TextBlock{Foreground=FluentTheme.Muted,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=220,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,0,0)};annotationPreview.Children.Add(annotationText);
  }
  void ShowAnnotationPreview(Entry entry){if(annotationPreview==null)return;annotationEntry=entry;annotationPreview.Visibility=!IsRemote&&!IsArchive&&!IsExt&&entry!=null&&!entry.IsLink&&FileViewers.Kind(entry.FullPath)!="image"?Visibility.Visible:Visibility.Collapsed;annotationText.Text=entry?.AnnotationSummary??"";annotationText.ToolTip=entry?.AnnotationSummary;}
  async Task RatePreview(int rating){var entry=annotationEntry;if(entry==null||IsRemote||IsArchive||IsExt)return;try{annotationPreview.IsEnabled=false;await Task.Run(()=>FileTagStore.Current.Annotate(new[]{entry.FullPath},null,rating,null,false));FileTagStore.Apply(new[]{entry});ShowAnnotationPreview(entry);if(Window.GetWindow(this) is MainWindow main)await main.RefreshOrganization();}catch(Exception ex){MessageBox.Show(Window.GetWindow(this),ex.Message,L.Text("tags.saveFailed"));}finally{annotationPreview.IsEnabled=true;}}
 }
 public partial class MainWindow {
  internal async void RateSelected(int rating){if(active.IsRemote||active.IsArchive||active.IsExt)return;string[] paths=active.Selected().Where(x=>!x.IsParent&&!x.IsLink).Select(x=>x.FullPath).ToArray();if(paths.Length==0)return;try{await Task.Run(()=>FileTagStore.Current.Annotate(paths,null,rating,null,false));await RefreshOrganization();}catch(Exception ex){MessageBox.Show(this,ex.Message,L.Text("tags.saveFailed"));}}
 }
}
