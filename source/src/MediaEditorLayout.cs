using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace FileCompass {
 internal sealed partial class MediaEditorWindow {
  internal TabControl MetadataPages;
  internal Grid MetadataQuickFields;
  StackPanel filenamePage;
  TextBlock selectedSummary;
  bool metadataLayoutReady;
  static readonly string[] QuickImage={"[Image.Title]","[Image.Author]","[Image.Comment]"},QuickAudio={"[MP3.Title]","[MP3.Artist]","[MP3.Album]"};
  void InstallMetadataLayout(FrameworkElement originalMaskRow,Panel oldActions) {
   var actions=oldActions.Children.OfType<Button>().ToArray();foreach(var button in actions)ToolFormLayout.Detach(button);
   StackPanel footer;var root=SettingsUx.Frame(this,L.Text("mediaEditor.title"),out footer);
   var actionGrid=new Grid();actionGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});actionGrid.ColumnDefinitions.Add(new ColumnDefinition());actionGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});actionGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
   actionGrid.Children.Add(actions[1]);Grid.SetColumn(actions[2],2);actionGrid.Children.Add(actions[2]);Grid.SetColumn(SaveButton,3);actionGrid.Children.Add(SaveButton);FluentTheme.Primary(SaveButton);
   var footerBody=new StackPanel();ToolFormLayout.Detach(status);status.Margin=new Thickness(2,0,2,6);footerBody.Children.Add(status);footerBody.Children.Add(actionGrid);var footerFrame=(Border)footer.Parent;footerFrame.Child=footerBody;
   var modeRow=new DockPanel{Margin=new Thickness(16,6,16,8)};ToolFormLayout.Detach(category);modeRow.Children.Add(SegmentedChoices.Create(category));selectedSummary=new TextBlock{Foreground=FluentTheme.Muted,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(14,0,0,0),TextTrimming=TextTrimming.CharacterEllipsis};modeRow.Children.Add(selectedSummary);DockPanel.SetDock(modeRow,Dock.Top);root.Children.Add(modeRow);
   MetadataPages=new TabControl{Margin=new Thickness(16,0,16,8)};root.Children.Add(MetadataPages);
   var filesPage=new DockPanel();MetadataQuickFields=new Grid();for(int i=0;i<3;i++)MetadataQuickFields.ColumnDefinitions.Add(new ColumnDefinition());var quickScroll=ToolFormLayout.Scroll(MetadataQuickFields);var quickCard=ToolFormLayout.Card(quickScroll);DockPanel.SetDock(quickCard,Dock.Top);filesPage.Children.Add(quickCard);ToolFormLayout.Detach(List);filesPage.Children.Add(ToolFormLayout.Card(List));
   foreach(var cell in cells.Values)ToolFormLayout.Detach(cell);ToolFormLayout.Detach(EditorGrid);EditorGrid.ColumnDefinitions.Clear();EditorGrid.RowDefinitions.Clear();for(int i=0;i<2;i++)EditorGrid.ColumnDefinitions.Add(new ColumnDefinition());for(int i=0;i<6;i++)EditorGrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
   ToolFormLayout.Detach(coverPanel);ToolFormLayout.Detach(info);info.MaxHeight=Double.PositiveInfinity;info.TextTrimming=TextTrimming.None;var information=new StackPanel();information.Children.Add(coverPanel);information.Children.Add(info);
   var details=new Grid();details.ColumnDefinitions.Add(new ColumnDefinition());details.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(220)});details.Children.Add(EditorGrid);var informationCard=ToolFormLayout.Card(information);informationCard.Margin=new Thickness(12,0,0,0);Grid.SetColumn(informationCard,1);details.Children.Add(informationCard);
   filenamePage=new StackPanel{Margin=new Thickness(12)};filenamePage.Children.Add(new TextBlock{Text=L.Text("mediaEditor.maskHelp"),Foreground=FluentTheme.Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,14)});var maskPanel=(Panel)originalMaskRow;var maskButtons=maskPanel.Children.OfType<Button>().ToArray();foreach(var child in maskPanel.Children.OfType<FrameworkElement>().ToArray())ToolFormLayout.Detach(child);
   masks.Width=Double.NaN;masks.Margin=new Thickness(0,0,0,10);filenamePage.Children.Add(masks);var maskInput=new DockPanel();var insert=maskButtons.Single(x=>Convert.ToString(x.Content)==L.Text("rename.insertToken"));DockPanel.SetDock(insert,Dock.Right);maskInput.Children.Add(insert);maskInput.Children.Add(Mask);filenamePage.Children.Add(maskInput);
   filenamePage.Children.Add(TemplateTokenBar.Create(Mask,new[]{Tuple.Create(L.Text("details.title"),"[Image.Title]"),Tuple.Create(L.Text("details.author"),"[Image.Author]"),Tuple.Create(L.Text("details.taken"),"[EXIF.Date]"),Tuple.Create(L.Text("details.artist"),"[MP3.Artist]"),Tuple.Create(L.Text("details.album"),"[MP3.Album]"),Tuple.Create(L.Text("details.track"),"[MP3.Track]")}));filenamePage.Children.Add(overwrite);var parse=maskButtons.Single(x=>Convert.ToString(x.Content)==L.Text("mediaEditor.fromName"));parse.HorizontalAlignment=HorizontalAlignment.Right;parse.Margin=new Thickness(0,12,0,0);filenamePage.Children.Add(parse);
   MetadataPages.Items.Add(new TabItem{Header=L.Text("media.form.filesPage"),Content=filesPage});MetadataPages.Items.Add(new TabItem{Header=L.Text("media.form.detailsPage"),Content=ToolFormLayout.Scroll(ToolFormLayout.Card(details))});MetadataPages.Items.Add(new TabItem{Header=L.Text("mediaEditor.fromName"),Content=ToolFormLayout.Scroll(filenamePage)});MetadataPages.SelectedIndex=0;
   MetadataPages.SelectionChanged+=delegate(object sender,SelectionChangedEventArgs e){if(Object.ReferenceEquals(e.Source,MetadataPages))ArrangeMetadataFields();};CleanOptions.Tabs(this,MetadataPages,actionGrid);
   metadataLayoutReady=true;ArrangeMetadataFields();Width=1180;Height=850;MinWidth=900;MinHeight=600;ToolFormLayout.CompactChrome(this);
   MetadataQuickFields.SizeChanged+=delegate{int columns=MetadataQuickFields.ActualWidth<750?2:3;if(MetadataQuickFields.ColumnDefinitions.Count!=columns){MetadataQuickFields.ColumnDefinitions.Clear();for(int i=0;i<columns;i++)MetadataQuickFields.ColumnDefinitions.Add(new ColumnDefinition());ArrangeMetadataFields();}};SizeChanged+=delegate{quickScroll.MaxHeight=ActualHeight<700?130:210;};
  }
  internal void SelectMetadataPage(int index) {if(index>0)CleanOptions.Reveal(this);MetadataPages.SelectedIndex=index;}
  void ArrangeMetadataFields() {
   if(!metadataLayoutReady)return;bool basic=MetadataPages.SelectedIndex==0;
   foreach(var group in new[]{AudioFields,ImageFields})for(int i=0;i<group.Length;i++) {var key=group[i][0];var cell=cells[key];ToolFormLayout.Detach(cell);var quick=key.StartsWith("[MP3.",StringComparison.Ordinal)?QuickAudio:QuickImage;int index=Array.IndexOf(quick,key);bool inQuick=basic&&index>=0;var grid=inQuick?MetadataQuickFields:EditorGrid;int columns=inQuick?grid.ColumnDefinitions.Count:2;int position=inQuick?index:i;while(grid.RowDefinitions.Count<=position/columns)grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});Grid.SetColumn(cell,position%columns);Grid.SetRow(cell,position/columns);grid.Children.Add(cell);}
  }
  void UpdateMetadataLayout() {if(!metadataLayoutReady)return;MetadataQuickFields.IsEnabled=EditorGrid.IsEnabled=filenamePage.IsEnabled=category.IsEnabled=List.IsEnabled=!running;var selected=Selected();coverPanel.IsEnabled=!running&&selected.Length>0;selectedSummary.Text=selected.Length==1?selected[0].Name:L.Format("mediaEditor.selectionCount",selected.Length);selectedSummary.ToolTip=selectedSummary.Text;}
 }
}
