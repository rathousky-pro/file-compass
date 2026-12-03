using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace FileCompass {
 public sealed partial class BatchRenameWindow {
  internal TabControl RenamePages;
  internal void SelectRenamePage(int index) {if(index>0)CleanOptions.Reveal(this);RenamePages.SelectedIndex=index;}
  void InstallRenameLayout(DockPanel body,Grid inputs,Grid masks,TextBox name,TextBox extension,ComboBox casing,Button tokenPicker,DockPanel shortcuts,ComboBox metadataPreset,WrapPanel mediaActions,StackPanel counterGroup,StackPanel replacements,WrapPanel presetActions,StackPanel secondary,StackPanel actions) {
   var preview=body.Children.OfType<Border>().Single(x=>Convert.ToString(x.Tag)=="rename-preview-card");ToolFormLayout.Detach(preview);ToolFormLayout.Detach(inputs);inputs.Children.Clear();inputs.ColumnDefinitions.Clear();inputs.RowDefinitions.Clear();inputs.ColumnDefinitions.Add(new ColumnDefinition());body.Children.Add(inputs);
   RenamePages=new TabControl();inputs.Children.Add(RenamePages);
   var basic=new DockPanel();var templates=new StackPanel();ToolFormLayout.Detach(masks);templates.Children.Add(masks);masks.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(12)});masks.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(170)});
   int caseIndex=replacements.Children.IndexOf(casing);if(caseIndex>0&&replacements.Children[caseIndex-1] is TextBlock)replacements.Children.RemoveAt(caseIndex-1);ToolFormLayout.Detach(casing);var caseCell=new StackPanel();caseCell.Children.Add(CopyUi.Label(L.Text("rename.letterCaseLabel")));casing.Margin=new Thickness(0,6,0,0);caseCell.Children.Add(casing);Grid.SetColumn(caseCell,4);masks.Children.Add(caseCell);
   var chips=TemplateTokenBar.Create(name,new[]{Tuple.Create(L.Text("column.name"),"[N]"),Tuple.Create(L.Text("rename.namePart"),"[N1-5]"),Tuple.Create(L.Text("column.extension"),"[E]"),Tuple.Create(L.Text("rename.chipCounter"),"[C]"),Tuple.Create(L.Text("details.taken"),"[EXIF.Date]"),Tuple.Create(L.Text("rename.chipModified"),"[File.Modified]"),Tuple.Create(L.Text("rename.folderToken"),"[File.Folder]"),Tuple.Create(L.Text("rename.chipImageTitle"),"[Image.Title]")});ToolFormLayout.Detach(tokenPicker);chips.Children.Add(tokenPicker);templates.Children.Add(chips);
   ToolFormLayout.Detach(metadataPreset);metadataPreset.HorizontalAlignment=HorizontalAlignment.Left;metadataPreset.MinWidth=260;metadataPreset.Width=Double.NaN;templates.Children.Add(metadataPreset);
   var quickScroll=ToolFormLayout.Scroll(templates);var quickCard=ToolFormLayout.Card(quickScroll);quickCard.Tag="rename-template-card";DockPanel.SetDock(quickCard,Dock.Top);basic.Children.Add(quickCard);basic.Children.Add(preview);
   ToolFormLayout.Detach(replacements);var replacePage=ToolFormLayout.Scroll(ToolFormLayout.Card(replacements));
   var rules=new StackPanel();rules.Children.Add(new TextBlock{Text=L.Text("rename.rulesPage"),FontSize=16,Margin=new Thickness(0,0,0,12)});ToolFormLayout.Detach(counterGroup);rules.Children.Add(counterGroup);ToolFormLayout.Detach(mediaActions);mediaActions.Margin=new Thickness(0,18,0,12);rules.Children.Add(mediaActions);ToolFormLayout.Detach(presetActions);rules.Children.Add(presetActions);
   RenamePages.Items.Add(new TabItem{Header=L.Text("rename.templatePage"),Content=basic});RenamePages.Items.Add(new TabItem{Header=L.Text("rename.findReplaceGroup"),Content=replacePage});RenamePages.Items.Add(new TabItem{Header=L.Text("rename.rulesPage"),Content=ToolFormLayout.Scroll(ToolFormLayout.Card(rules))});RenamePages.SelectedIndex=0;
   var footer=(Border)((DockPanel)actions.Parent).Parent;ToolFormLayout.Detach(actions);ToolFormLayout.Detach(secondary);var actionGrid=new Grid();actionGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});actionGrid.ColumnDefinitions.Add(new ColumnDefinition());actionGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});actionGrid.Children.Add(secondary);Grid.SetColumn(actions,2);actionGrid.Children.Add(actions);footer.Child=actionGrid;CleanOptions.Tabs(this,RenamePages,actionGrid);
   Width=1180;Height=840;MinWidth=900;MinHeight=600;ToolFormLayout.CompactChrome(this);SizeChanged+=delegate{quickScroll.MaxHeight=ActualHeight<700?160:260;};
  }
 }
}
