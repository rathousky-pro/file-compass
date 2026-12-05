using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
namespace FileCompass {
 internal sealed partial class DocumentPreview {
  internal static bool IsRtf(string path){return Path.GetExtension(path).Equals(".rtf",StringComparison.OrdinalIgnoreCase);}
  RichTextBox rtf;
  string rtfQuery;int rtfSearchOffset;
  async Task<bool> ShowRtfAsync(string path,CancellationToken token){
   try{
    if(new FileInfo(path).Length>16L*1024*1024){Error=L.Text("preview.rtfTooLarge");return false;}
    var bytes=await File.ReadAllBytesAsync(path,token);token.ThrowIfCancellationRequested();if(disposed)return false;
    rtf=new RichTextBox{IsReadOnly=true,IsDocumentEnabled=false,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,BorderThickness=new Thickness(0),Padding=new Thickness(12)};
    rtf.Document.PagePadding=new Thickness(16);
    using(var stream=new MemoryStream(bytes))new TextRange(rtf.Document.ContentStart,rtf.Document.ContentEnd).Load(stream,DataFormats.Rtf);
    var root=new DockPanel();var zoom=new Slider{Minimum=60,Maximum=200,Value=100,Width=130,Margin=new Thickness(8),ToolTip=L.Text("preview.zoom")};
    zoom.ValueChanged+=delegate{rtf.LayoutTransform=new System.Windows.Media.ScaleTransform(zoom.Value/100,zoom.Value/100);};
    var tools=new StackPanel{Orientation=Orientation.Horizontal};tools.Children.Add(new TextBlock{Text=L.Text("preview.zoom"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8)});tools.Children.Add(zoom);DockPanel.SetDock(tools,Dock.Top);root.Children.Add(tools);root.Children.Add(rtf);Children.Add(root);return true;
   }catch(OperationCanceledException){return false;}catch(Exception ex){Diagnostic=ex.ToString();Error=L.Text("preview.documentFailed");return false;}
  }
  internal async Task<bool> FindAsync(string query){
   if(rtf==null){if(view==null)return false;string value=System.Text.Json.JsonSerializer.Serialize(query);return await view.ExecuteScriptAsync("window.find("+value+",false,false,true)")=="true";}
   if(query!=rtfQuery){rtfSearchOffset=0;rtfQuery=query;}
   var text=new StringBuilder();var runs=new List<Tuple<int,TextPointer,string>>();
   for(var pointer=rtf.Document.ContentStart;pointer!=null&&pointer.CompareTo(rtf.Document.ContentEnd)<0;){
    if(pointer.GetPointerContext(LogicalDirection.Forward)==TextPointerContext.Text){string run=pointer.GetTextInRun(LogicalDirection.Forward);runs.Add(Tuple.Create(text.Length,pointer,run));text.Append(run);pointer=pointer.GetPositionAtOffset(run.Length);}
    else {if(pointer.GetPointerContext(LogicalDirection.Forward)==TextPointerContext.ElementEnd&&pointer.Parent is Paragraph)text.Append('\n');pointer=pointer.GetNextContextPosition(LogicalDirection.Forward);}
   }
   string content=text.ToString();int index=content.IndexOf(query,Math.Min(content.Length,rtfSearchOffset),StringComparison.CurrentCultureIgnoreCase);if(index<0)index=content.IndexOf(query,StringComparison.CurrentCultureIgnoreCase);if(index<0)return false;
   TextPointer begin=null,end=null;foreach(var run in runs){if(index>=run.Item1&&index<run.Item1+run.Item3.Length)begin=run.Item2.GetPositionAtOffset(index-run.Item1);int last=index+query.Length;if(last>run.Item1&&last<=run.Item1+run.Item3.Length)end=run.Item2.GetPositionAtOffset(last-run.Item1);}
   if(begin==null||end==null)return false;rtf.Selection.Select(begin,end);rtf.Focus();(begin.Parent as FrameworkContentElement)?.BringIntoView();rtfSearchOffset=index+query.Length;return true;
  }
 }
}
