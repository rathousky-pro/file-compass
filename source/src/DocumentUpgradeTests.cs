using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace FileCompass {
 internal static class DocumentUpgradeTests {
  static void Wait(Task task){var end=DateTime.UtcNow.AddSeconds(50);while(!task.IsCompleted&&DateTime.UtcNow<end){Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));Thread.Sleep(10);}if(!task.IsCompleted)throw new Exception("Preview test timeout");task.GetAwaiter().GetResult();}
  internal static int Run(string root,string fixtures,string legacy){
   Directory.CreateDirectory(root);var results=new List<string>();Window window=null;DocumentPreview preview=null;
   Action<bool,string> check=(ok,message)=>{if(!ok)throw new Exception(message+" / "+DocumentPreview.Diagnostic);results.Add(message);};
   try{
    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
    foreach(string name in new[]{"b2xtranslator.dll","b2xtranslator.doc.dll","exceljs.min.js","spreadsheet.js"})using(var stream=PreviewAssets.Open(name))check(stream!=null&&stream.Length>0,"Embedded resource: "+name);
    check(!File.Exists(Path.Combine(DocumentPreview.Assets,"legacy-doc","b2xtranslator.dll")),"No loose DOC libraries");
    string rtf=Path.Combine(root,"sample.rtf");File.WriteAllText(rtf,@"{\rtf1\ansi\ansicpg1250\deff0{\fonttbl{\f0 Arial;}}\f0\fs24 \b Al\b0 bert\par \u268?e\u353?tina\par {\i Italic} normal}");
    window=new Window{Width=1000,Height=700,ShowActivated=false,ShowInTaskbar=false,Left=-10000,Top=-10000};window.Show();
    preview=new DocumentPreview();window.Content=preview;DocumentPreview.ForceUnavailable=true;var task=preview.ShowAsync(rtf,CancellationToken.None);Wait(task);check(task.Result,"RTF renders without WebView2 runtime");DocumentPreview.ForceUnavailable=false;
    var rich=AdvancedToolsTests.Visual<RichTextBox>(preview).Single();check(new System.Windows.Documents.TextRange(rich.Document.ContentStart,rich.Document.ContentEnd).Text.Contains("Čeština"),"RTF Unicode text");var search=preview.FindAsync("Albert");Wait(search);check(search.Result&&rich.Selection.Text=="Albert","RTF search crosses formatting runs");
    preview.Dispose();preview=null;
    foreach(var file in new[]{Path.Combine(fixtures,"styled.xlsx"),Path.Combine(fixtures,"legacy.xls"),Path.Combine(fixtures,"legacy.xlsb"),Path.Combine(fixtures,"styled.ods"),legacy}){
     preview=new DocumentPreview();window.Content=preview;task=preview.ShowAsync(file,CancellationToken.None);Wait(task);check(task.Result,"Rendered: "+Path.GetExtension(file));
     var text=preview.view.ExecuteScriptAsync("document.querySelector('#output').textContent");Wait(text);check(text.Result.Length>4,"Content present: "+Path.GetExtension(file));
     if(file.EndsWith("styled.xlsx")){var css=preview.view.ExecuteScriptAsync("getComputedStyle(document.querySelector('[data-address=\"A1\"]')).fontWeight");Wait(css);check(css.Result.Contains("700"),"XLSX bold rendered in real browser");var span=preview.view.ExecuteScriptAsync("document.querySelector('[data-address=\"A1\"]').colSpan");Wait(span);check(span.Result=="3","XLSX merged cells rendered in real browser");}
     if(file==legacy)check(text.Result.Contains("test document"),"Converted DOC text displayed");
     using(var image=File.Create(Path.Combine(root,Path.GetFileName(file)+".png"))){var capture=preview.view.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,image);Wait(capture);}
     using(File.Open(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}check(true,"Source released: "+Path.GetExtension(file));preview.Dispose();preview=null;
    }
    using(var cancelled=new CancellationTokenSource()){cancelled.Cancel();var conversion=LegacyDocumentPreview.ConvertAsync(legacy,cancelled.Token);try{Wait(conversion);throw new Exception("Cancellation ignored");}catch(OperationCanceledException){results.Add("DOC cancellation respected");}}
    string broken=Path.Combine(root,"broken.doc");File.WriteAllText(broken,"not a DOC");preview=new DocumentPreview();window.Content=preview;task=preview.ShowAsync(broken,CancellationToken.None);Wait(task);check(!task.Result,"Broken DOC produces fallback notice");
    File.WriteAllLines(Path.Combine(root,"result.txt"),results.Concat(new[]{"PASS "+results.Count}));return 0;
   }catch(Exception ex){File.WriteAllLines(Path.Combine(root,"result.txt"),results.Concat(new[]{"FAIL "+ex}));return 1;}
   finally{DocumentPreview.ForceUnavailable=false;preview?.Dispose();window?.Close();}
  }
 }
}
