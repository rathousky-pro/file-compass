using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace FileCompass {
 internal sealed partial class MediaConverterWindow {
  internal ScrollViewer ConverterForm;
  internal TabControl ConverterPages;
  internal Grid ConverterFilesPage;
  StackPanel quickPicture,quickSound,quickSettings,detailBody;
  Grid imageFormatRow,imageQualityRow,audioFormatRow,audioBitrateRow,audioQualityRow,destinationRow;
  bool wasRunning;
  internal bool ConverterDetailsVisible {get{return ConverterPages.SelectedIndex==1;}}
  StackPanel pictureForm,soundForm;
  TextBlock dimensionSeparator;
  static void Unparent(FrameworkElement element) {
   var panel=element.Parent as Panel;if(panel!=null){panel.Children.Remove(element);return;}
   var decorator=element.Parent as Decorator;if(decorator!=null){decorator.Child=null;return;}
   var content=element.Parent as ContentControl;if(content!=null)content.Content=null;
  }
  FrameworkElement Segments(ComboBox source,string[] captions=null) {Unparent(source);return SegmentedChoices.Create(source,captions);}
  FrameworkElement QualityPresets() {
   Unparent(quality);quality.Width=64;quality.HorizontalAlignment=HorizontalAlignment.Left;quality.Margin=new Thickness(10,0,0,0);
   var host=new WrapPanel();var bar=new WrapPanel();bar.SetBinding(IsEnabledProperty,new Binding("IsEnabled"){Source=quality});string group="quality-"+Guid.NewGuid().ToString("N");bool syncing=false;
   foreach(string value in new[]{"50","70","80","85","90","95","100"}) {var button=SegmentedChoices.Button(value,group);button.Checked+=delegate{if(!syncing)quality.Text=value;};bar.Children.Add(button);}
   Action sync=delegate{syncing=true;try{foreach(RadioButton b in bar.Children)b.IsChecked=Convert.ToString(b.Content)==quality.Text;}finally{syncing=false;}};
   quality.TextChanged+=delegate{sync();};host.Children.Add(SegmentedChoices.Frame(bar));host.Children.Add(quality);sync();return host;
  }
  FrameworkElement Input(Control control,double width=Double.NaN) {Unparent(control);control.Visibility=Visibility.Visible;control.Height=32;control.Margin=new Thickness(0);if(!Double.IsNaN(width))control.Width=width;var cell=new StackPanel();cell.Children.Add(control);fieldCells[control]=cell;return cell;}
  Grid FormRow(Panel parent,string key,FrameworkElement input,Control source=null,TextBlock caption=null) {
   var row=new Grid{Margin=new Thickness(0,0,0,10)};row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(130)});row.ColumnDefinitions.Add(new ColumnDefinition());
   caption=caption??new TextBlock{Text=L.Text(key)};Unparent(caption);caption.FontSize=14;caption.Foreground=FluentTheme.Muted;caption.TextWrapping=TextWrapping.Wrap;caption.VerticalAlignment=VerticalAlignment.Center;caption.Margin=new Thickness(0,0,14,0);caption.Height=Double.NaN;
   row.Children.Add(caption);Grid.SetColumn(input,1);row.Children.Add(input);parent.Children.Add(row);if(source!=null)fieldLabels[source]=caption;return row;
  }
  static void FormHeading(Panel parent,string key) {parent.Children.Add(new TextBlock{Text=L.Text(key),Foreground=FluentTheme.Muted,FontSize=14,Margin=new Thickness(0,12,0,12)});}
  static FrameworkElement FormChecks(params CheckBox[] checks) {var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition());for(int i=0;i<checks.Length;i++){Unparent(checks[i]);while(grid.RowDefinitions.Count<=i/2)grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});Grid.SetColumn(checks[i],i%2);Grid.SetRow(checks[i],i/2);checks[i].FontSize=14;checks[i].Margin=new Thickness(0,7,12,7);grid.Children.Add(checks[i]);}return grid;}
  void InstallConverterForm(Grid columns,Grid oldOutput,Border queue,Grid actions) {
   columns.Children.Clear();columns.RowDefinitions.Clear();columns.RowDefinitions.Add(new RowDefinition());
   var body=detailBody=new StackPanel{Margin=new Thickness(8,0,8,12)};
   ConverterForm=new ScrollViewer{Tag="converter-form",VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=body};columns.Children.Add(ConverterForm);
   pictureForm=new StackPanel();soundForm=new StackPanel();body.Children.Add(pictureForm);body.Children.Add(soundForm);
   FormHeading(pictureForm,"media.form.format");imageFormatRow=FormRow(pictureForm,"media.targetFormat",Segments(ImageFormat),ImageFormat);imageQualityRow=FormRow(pictureForm,"media.quality",QualityPresets(),quality);
   FormHeading(pictureForm,"media.form.size");FormRow(pictureForm,"imageTools.resize",Segments(resize,Enumerable.Range(0,6).Select(i=>L.Text("media.form.resize"+i)).ToArray()),resize);
   var dimensions=new WrapPanel();dimensions.Children.Add(Input(width,120));dimensionSeparator=new TextBlock{Text=" × ",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,8,0)};dimensions.Children.Add(dimensionSeparator);dimensions.Children.Add(Input(height,120));
   FormRow(pictureForm,"imageBatch.width",dimensions,width,sizeLabel);FormRow(pictureForm,"media.form.rotation",Segments(rotation),rotation);
   FormHeading(pictureForm,"media.form.metadata");pictureForm.Children.Add(FormChecks(imageMetadata,firstFrame,lossless));
   FormHeading(soundForm,"media.form.format");audioFormatRow=FormRow(soundForm,"media.targetFormat",Segments(Profile),Profile);FormRow(soundForm,"media.rateControl",Segments(RateControl),RateControl);
   audioBitrateRow=FormRow(soundForm,"media.bitrate",Segments(bitrate),bitrate);audioQualityRow=FormRow(soundForm,"media.vbrQuality",Segments(AudioQuality),AudioQuality);
   audioHint.TextWrapping=TextWrapping.Wrap;audioHint.Foreground=FluentTheme.Muted;audioHint.Margin=new Thickness(130,0,0,8);soundForm.Children.Add(audioHint);
   FormHeading(soundForm,"media.form.audio");FormRow(soundForm,"media.channels",Segments(channels),channels);FormRow(soundForm,"media.rate",Segments(rate),rate);
   var advanced=new StackPanel();FormRow(advanced,"media.track",Input(track),track);FormRow(advanced,"media.depth",Segments(depth),depth);
   advanced.Children.Add(FormChecks(keepVideo,upmix));
   var speedBody=SpeedTab.Content as FrameworkElement;SpeedTab.Content=null;if(speedBody!=null)advanced.Children.Add(speedBody);
   soundForm.Children.Add(FormChecks(copy,normalize,metadata));
   soundForm.Children.Add(new Expander{Header=L.Text("media.advanced"),Content=advanced,Margin=new Thickness(0,8,0,8)});
   FormHeading(body,"media.form.output");var output=new DockPanel();Unparent(browse);DockPanel.SetDock(browse,Dock.Right);output.Children.Add(browse);output.Children.Add(Input(Folder));destinationRow=FormRow(body,"media.form.folder",output,Folder);
   FormRow(body,"media.parallelism",Input(Parallelism,80),Parallelism);
   Unparent(queue);queue.Padding=new Thickness(10);queue.Margin=new Thickness(0);queue.Height=Double.NaN;queue.VerticalAlignment=VerticalAlignment.Stretch;
   ConverterFilesPage=new Grid();ConverterFilesPage.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});ConverterFilesPage.RowDefinitions.Add(new RowDefinition());
   quickSettings=new StackPanel{Margin=new Thickness(12,10,12,2)};quickPicture=new StackPanel();quickSound=new StackPanel();quickSettings.Children.Add(quickPicture);quickSettings.Children.Add(quickSound);
   var quickScroll=new ScrollViewer{Content=quickSettings,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   var quickCard=Section(quickScroll);quickCard.Padding=new Thickness(0);quickCard.Margin=new Thickness(0,0,0,10);ConverterFilesPage.Children.Add(quickCard);
   Action fit=delegate{
    bool compact=ActualHeight<650;quickScroll.MaxHeight=Math.Max(110,Math.Min(240,ActualHeight*.5-140));
    var stage=Content as Grid;if(stage!=null&&Convert.ToString(stage.Tag)=="fluent-stage")stage.Margin=new Thickness(compact?8:30);
    var title=FluentUiTestsSafe.Children<Border>(this).FirstOrDefault(x=>Convert.ToString(x.Tag)=="fluent-title");if(title!=null)title.Padding=compact?new Thickness(16,7,16,7):new Thickness(24,14,22,14);
   };
   SizeChanged+=delegate{fit();};Loaded+=delegate{Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,fit);};
   var queueBody=new DockPanel();var queueActions=new WrapPanel{Margin=new Thickness(0,0,0,6)};Unparent(add);Unparent(remove);queueActions.Children.Add(add);queueActions.Children.Add(AddFolders);queueActions.Children.Add(remove);DockPanel.SetDock(queueActions,Dock.Top);queueBody.Children.Add(queueActions);FolderNotice.TextWrapping=TextWrapping.Wrap;FolderNotice.FontSize=12;FolderNotice.Margin=new Thickness(0,0,0,6);DockPanel.SetDock(FolderNotice,Dock.Top);queueBody.Children.Add(FolderNotice);queueBody.Children.Add(queue);Grid.SetRow(queueBody,1);ConverterFilesPage.Children.Add(queueBody);
   columns.Children.Remove(ConverterForm);ConverterPages=new TabControl();ConverterPages.Items.Add(new TabItem{Header=L.Text("media.form.filesPage"),Content=ConverterFilesPage});ConverterPages.Items.Add(new TabItem{Header=L.Text("media.form.detailsPage"),Content=ConverterForm});ConverterPages.SelectedIndex=0;columns.Children.Add(ConverterPages);
   ConverterPages.SelectionChanged+=delegate(object sender,SelectionChangedEventArgs e){if(Object.ReferenceEquals(e.Source,ConverterPages))MoveSharedOptions();};
   CleanOptions.Tabs(this,ConverterPages,actions);MoveSharedOptions();
   add.Click+=delegate{SetConverterDetails(false);};
   Width=1080;Height=900;MinWidth=780;MinHeight=540;
  }
  void UpdateConverterForm(bool image) {
   if(pictureForm==null)return;pictureForm.Visibility=image?Visibility.Visible:Visibility.Collapsed;soundForm.Visibility=image?Visibility.Collapsed:Visibility.Visible;pictureForm.IsEnabled=soundForm.IsEnabled=quickSettings.IsEnabled=!running;quickPicture.Visibility=image?Visibility.Visible:Visibility.Collapsed;quickSound.Visibility=image?Visibility.Collapsed:Visibility.Visible;
   Title=L.Text(image?"media.convertImages":"media.convertAudio").TrimEnd('.','…');Start.Content=Title;if(running&&!wasRunning)SetConverterDetails(false);wasRunning=running;
  }
  internal void SetConverterDetails(bool detailed) {if(detailed)CleanOptions.Reveal(this);ConverterPages.SelectedIndex=detailed?1:0;}
  void MoveSharedOptions() {
   if(quickSettings==null)return;
   foreach(var row in new[]{imageFormatRow,imageQualityRow,audioFormatRow,audioBitrateRow,audioQualityRow,destinationRow})Unparent(row);
   if(ConverterDetailsVisible) {
    foreach(var row in new[]{imageFormatRow,imageQualityRow,audioFormatRow,audioBitrateRow,audioQualityRow,destinationRow})row.ColumnDefinitions[0].Width=new GridLength(130);
    pictureForm.Children.Insert(1,imageFormatRow);pictureForm.Children.Insert(2,imageQualityRow);
    soundForm.Children.Insert(1,audioFormatRow);soundForm.Children.Insert(3,audioBitrateRow);soundForm.Children.Insert(4,audioQualityRow);
    detailBody.Children.Insert(detailBody.Children.Count-1,destinationRow);
   }else {
    foreach(var row in new[]{imageFormatRow,imageQualityRow,audioFormatRow,audioBitrateRow,audioQualityRow,destinationRow})row.ColumnDefinitions[0].Width=new GridLength(110);
    quickPicture.Children.Add(imageFormatRow);quickPicture.Children.Add(imageQualityRow);quickSound.Children.Add(audioFormatRow);quickSound.Children.Add(audioBitrateRow);quickSound.Children.Add(audioQualityRow);quickSettings.Children.Add(destinationRow);
   }
  }
  void UpdateFormDimensions(int mode) {if(dimensionSeparator==null)return;fieldCells[width].Visibility=mode==5?Visibility.Collapsed:Visibility.Visible;fieldCells[height].Visibility=mode==3||mode==5?Visibility.Visible:Visibility.Collapsed;dimensionSeparator.Visibility=mode==3?Visibility.Visible:Visibility.Collapsed;if(mode==5)sizeLabel.Text=L.Text("imageBatch.height");}
  void UpdateFormAudioRows() {if(soundForm==null||running)return;foreach(var source in new[]{RateControl,bitrate,AudioQuality}){var row=fieldLabels[source].Parent as Grid;if(row!=null)row.Visibility=source.IsEnabled?Visibility.Visible:Visibility.Collapsed;}}
 }
}
