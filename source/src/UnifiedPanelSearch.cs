using System;using System.Windows;using System.Windows.Controls;using System.Windows.Input;
namespace FileCompass {
 public partial class MainWindow {
  TextBox fluentSearchInput;bool synchronizingFluentSearch;
  readonly System.Windows.Threading.DispatcherTimer toolbarFilterTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};FilePanel pendingFilterPanel;string pendingFilterText,pendingFilterPath;bool filterTimerReady;
  void QueueToolbarFilter(string text){toolbarFilterTimer.Stop();if(active==null)return;if(text.Length==0||active.List.Items.Count<2000){active.SetQuickFilter(text);return;}pendingFilterPanel=active;pendingFilterText=text;pendingFilterPath=active.CurrentPath;if(!filterTimerReady){filterTimerReady=true;toolbarFilterTimer.Tick+=delegate{FlushToolbarFilter();};Closed+=delegate{toolbarFilterTimer.Stop();};}toolbarFilterTimer.Start();}
  void FlushToolbarFilter(){toolbarFilterTimer.Stop();var panel=pendingFilterPanel;pendingFilterPanel=null;if(panel!=null&&panel==active&&panel.CurrentPath==pendingFilterPath)panel.SetQuickFilter(pendingFilterText);}
  void InstallUnifiedSearch(){foreach(var panel in new[]{left,right}){panel.UnifiedQuickSearch=true;panel.QuickFilterChanged=delegate(FilePanel sender){if(sender==active)SyncFluentSearch();};panel.QuickFilterFocusRequested=delegate(FilePanel sender){SetActive(sender);SyncFluentSearch();fluentSearchInput.Focus();fluentSearchInput.SelectAll();};}SyncFluentSearch();}
  void SyncFluentSearch(){if(fluentSearchInput==null||active==null)return;string text=active.QuickFilterText;if(fluentSearchInput.Text==text)return;synchronizingFluentSearch=true;try{fluentSearchInput.Text=text;fluentSearchInput.CaretIndex=text.Length;}finally{synchronizingFluentSearch=false;}}
 }
 public partial class FilePanel {
  internal bool UnifiedQuickSearch;internal Action<FilePanel> QuickFilterChanged,QuickFilterFocusRequested;
  internal string QuickFilterText{get{return quickText.Text;}}
  internal bool HandleQuickSearchKey(KeyEventArgs e){if(Keyboard.Modifiers!=ModifierKeys.None||String.IsNullOrEmpty(quickText.Text))return false;if(e.Key==Key.Escape){SetQuickFilter("");e.Handled=true;return true;}if(e.Key==Key.Back){SetQuickFilter(quickText.Text.Substring(0,quickText.Text.Length-1));e.Handled=true;return true;}if(UnifiedQuickSearch&&e.Key==Key.Space){SetQuickFilter(quickText.Text+" ");e.Handled=true;return true;}return false;}
 }
}
