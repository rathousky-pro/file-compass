using System;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;

namespace FileCompass {
 internal static class SegmentedChoices {
  static readonly ControlTemplate template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='RadioButton'><Border x:Name='Segment' CornerRadius='4' Margin='1' Padding='10,5' Background='Transparent' BorderThickness='1' BorderBrush='Transparent'><ContentPresenter x:Name='Caption' ContentSource='Content' TextElement.Foreground='{StaticResource CompassText}' VerticalAlignment='Center' HorizontalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Segment' Property='Background' Value='{StaticResource CompassHover}'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter TargetName='Segment' Property='Background' Value='{StaticResource CompassChoiceFill}'/><Setter TargetName='Caption' Property='TextElement.Foreground' Value='{StaticResource CompassChoiceText}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Segment' Property='BorderBrush' Value='{StaticResource CompassAccent}'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
  static readonly DataTemplate captionTemplate=(DataTemplate)XamlReader.Parse(@"<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><TextBlock Text='{Binding}' FontSize='14'/></DataTemplate>");
  internal static RadioButton Button(string caption,string group) {return new RadioButton{Content=caption,ContentTemplate=captionTemplate,GroupName=group,Template=template,MinHeight=30,MinWidth=0,Margin=new Thickness(0),FontSize=14,Cursor=System.Windows.Input.Cursors.Hand};}
  internal static Border Frame(WrapPanel bar) {return new Border{Child=bar,Background=CompactTheme.ThemeBrush("#ECF3FA"),BorderBrush=CompactTheme.ControlLine,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),HorizontalAlignment=HorizontalAlignment.Left};}
  // Keep the existing selector as the source of truth for validation and dependent options.
  internal static FrameworkElement Create(ComboBox source,string[] captions=null) {
   source.Visibility=Visibility.Collapsed;
   var host=new StackPanel();var bar=new WrapPanel();bar.SetBinding(UIElement.IsEnabledProperty,new Binding("IsEnabled"){Source=source});host.Children.Add(Frame(bar));host.Children.Add(source);
   string group="segments-"+Guid.NewGuid().ToString("N");bool synchronizing=false;
   Action sync=delegate{if(synchronizing)return;synchronizing=true;try{for(int i=0;i<bar.Children.Count;i++)((RadioButton)bar.Children[i]).IsChecked=i==source.SelectedIndex;}finally{synchronizing=false;}};
   Action rebuild=delegate{bar.Children.Clear();for(int i=0;i<source.Items.Count;i++){int index=i;string full=Convert.ToString(source.Items[i]);var button=Button(captions!=null&&i<captions.Length?captions[i]:full,group);button.ToolTip=full;button.Checked+=delegate{if(!synchronizing)source.SelectedIndex=index;};bar.Children.Add(button);}sync();};
   source.SelectionChanged+=delegate{sync();};((INotifyCollectionChanged)source.Items).CollectionChanged+=delegate{rebuild();};rebuild();return host;
  }
 }
}
