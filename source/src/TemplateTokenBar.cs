using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FileCompass {
 internal static class TemplateTokenBar {
  internal static WrapPanel Create(TextBox input,IEnumerable<Tuple<string,string>> tokens) {
   var bar=new WrapPanel{Margin=new Thickness(0,6,0,8)};
   foreach(var token in tokens) {
    string value=token.Item2;
    var caption=new StackPanel{Orientation=Orientation.Horizontal};caption.Children.Add(new TextBlock{Text=token.Item1,VerticalAlignment=VerticalAlignment.Center});caption.Children.Add(new TextBlock{Text=value,FontFamily=new FontFamily("Consolas"),Foreground=FluentTheme.Muted,Margin=new Thickness(8,0,0,0),VerticalAlignment=VerticalAlignment.Center});
    var button=CopyUi.Button("",delegate{Insert(input,value);});button.Content=caption;button.Tag="template-token:"+value;button.ToolTip=value;button.Margin=new Thickness(0,0,6,6);button.Padding=new Thickness(10,4,10,4);button.SetBinding(UIElement.IsEnabledProperty,new System.Windows.Data.Binding("IsEnabled"){Source=input});bar.Children.Add(button);
   }
   return bar;
  }
  internal static void Insert(TextBox input,string token) {if(!input.IsEnabled||input.IsReadOnly)return;int position=input.SelectionStart;input.SelectedText=token;input.Focus();input.CaretIndex=position+token.Length;input.Select(input.CaretIndex,0);}
 }
 internal static class ToolFormLayout {
  internal static void Detach(FrameworkElement element) {var panel=element.Parent as Panel;if(panel!=null){panel.Children.Remove(element);return;}var decorator=element.Parent as Decorator;if(decorator!=null){decorator.Child=null;return;}var content=element.Parent as ContentControl;if(content!=null)content.Content=null;}
  internal static Border Card(UIElement content) {return new Border{Child=content,Background=CompactTheme.PanelSurface,BorderBrush=CompactTheme.Line,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Padding=new Thickness(12),Margin=new Thickness(0,0,0,10)};}
  internal static ScrollViewer Scroll(UIElement content) {return new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};}
  internal static void CompactChrome(Window window) {Action fit=delegate{bool compact=window.ActualHeight<700;var stage=window.Content as Grid;if(stage!=null&&Convert.ToString(stage.Tag)=="fluent-stage")stage.Margin=new Thickness(compact?8:30);};window.SizeChanged+=delegate{fit();};window.Loaded+=delegate{window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,fit);};}
 }
}
