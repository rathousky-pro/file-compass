using System;using System.Linq;using System.IO;using System.Windows;using System.Windows.Controls;
namespace FileCompass {
 internal sealed partial class DiskAnalyzerWindow {
  readonly TextBlock insights=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=FluentTheme.Muted,Margin=new Thickness(4,4,4,8)};
  void InitializeAnalyzerInsights(DockPanel body){var panel=new StackPanel();DockPanel.SetDock(panel,Dock.Top);body.Children.Add(panel);SizeChanged+=delegate{panel.Visibility=ActualHeight<650?Visibility.Collapsed:Visibility.Visible;};panel.Children.Add(new Expander{Header=L.Text("insight.details"),Content=insights,IsExpanded=false});insights.Text=L.Text("insight.help");var actions=new WrapPanel();panel.Children.Add(actions);actions.Children.Add(CopyUi.Button(L.Text("analyzer.largest"),()=>{tabs.SelectedIndex=1;AnalyzerPages.SelectedIndex=0;}));actions.Children.Add(CopyUi.Button(L.Text("duplicates.title"),()=>{if(Result!=null)new DuplicateWindow(this,InsightsRoot()).Show();}));actions.Children.Add(CopyUi.Button(L.Text("cleanup.title"),()=>new ProjectCleanupWindow(this,Result==null?path:InsightsRoot()).Show()));Folders.SelectedItemChanged+=delegate{UpdateAnalyzerInsights();};}
  string InsightsRoot(){var folder=selected??Result?.Root;return folder==null?path:folder.Virtual?String.Join("; ",Result.Roots):folder.Path;}
  internal string AnalysisExplanation(){if(Result==null)return L.Text("insight.help");var folder=selected??Result.Root;return L.Format("insight.summary",folder.Size,folder.Files.ToString("N0"),folder.Virtual?L.Text("analyzer.multiRoots"):folder.Path,Result.Skipped.ToString("N0"),L.Text(Result.IsPartial||Result.Cancelled?"insight.partial":"insight.complete"))+" "+L.Text("insight.meaning")+(String.IsNullOrEmpty(Result.FilterDescription)?"":" "+Result.FilterDescription);}
  void UpdateAnalyzerInsights(){insights.Text=AnalysisExplanation();status.ToolTip=insights.Text;}
 }
}
