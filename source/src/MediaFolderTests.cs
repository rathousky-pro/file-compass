#if APP_TESTS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace FileCompass {
 internal static class MediaFolderTests {
  internal static int Run(string root){Directory.CreateDirectory(root);var log=new List<string>();MediaConverterWindow window=null;Action<bool,string> check=(ok,text)=>{if(!ok)throw new Exception(text);log.Add(text);};
   try{SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));FluentTheme.Ensure();L.ChangeLanguage("cs");
    string first=Directory.CreateDirectory(Path.Combine(root,"inputs","One","Album")).FullName,second=Directory.CreateDirectory(Path.Combine(root,"inputs","Two","Album")).FullName;
    var frame=BitmapFrame.Create(BitmapSource.Create(2,2,96,96,PixelFormats.Bgr24,null,new byte[12],6));
    foreach(string folder in new[]{first,Path.Combine(first,"deep"),Path.Combine(second,"deep")}){Directory.CreateDirectory(folder);var png=new PngBitmapEncoder();png.Frames.Add(frame);using(var file=File.Create(Path.Combine(folder,"photo.png")))png.Save(file);File.WriteAllText(Path.Combine(folder,"notes.txt"),"not media");}
    foreach(string folder in new[]{Path.Combine(first,"deep"),Path.Combine(second,"deep")})using(var writer=new BinaryWriter(File.Create(Path.Combine(folder,"sound.wav")))){writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(16036);writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(8000);writer.Write(16000);writer.Write((short)2);writer.Write((short)16);writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(16000);writer.Write(new byte[16000]);}
    // A junction cycle must be skipped, rather than recursed indefinitely.
    string link=Path.Combine(first,"cycle");using(var p=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe","/c mklink /J \""+link+"\" \""+first+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true})){p.WaitForExit();check(p.ExitCode==0,"Created junction-cycle fixture");}
    var sources=new MediaBatchSources();sources.Add(first);sources.Add(Path.Combine(first,"deep"));sources.Add(second);sources.Add(first);var discovered=sources.Scan(CancellationToken.None);
    check(discovered.Files.Count==5&&discovered.Files.Select(x=>x.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count()==5,"Multiple folders, nested selections and duplicate roots produce five unique media files");
    check(discovered.Skipped==1,"Junction cycle is skipped and reported");check(discovered.Files.Any(x=>x.RelativeDirectory==Path.Combine("Album_2","deep")),"Equal folder names from different parents get distinct destination roots");
    using(var cancelled=new CancellationTokenSource()){cancelled.Cancel();bool stopped=false;try{sources.Scan(cancelled.Token);}catch(OperationCanceledException){stopped=true;}check(stopped,"Recursive discovery respects cancellation");}
    string drive=Path.GetPathRoot(root);check(MediaBatchSources.OutputFolder(drive,"Album")==Path.Combine(drive,"Album"),"Drive-root output folders are supported");bool escaped=false;try{MediaBatchSources.OutputFolder(root,"..\\escape");}catch(IOException){escaped=true;}check(escaped,"Relative output cannot escape its destination");
    string output=Directory.CreateDirectory(Path.Combine(root,"output")).FullName,collision=Path.Combine(output,"Album","deep","photo_converted.jpg");Directory.CreateDirectory(Path.GetDirectoryName(collision));File.WriteAllText(collision,"existing output");int completed=0,receipts=0;bool errors=false;
    window=new MediaConverterWindow(null,new[]{first,second,Path.Combine(first,"deep"),Path.Combine(first,"deep","photo.png")},output,true,delegate{},delegate(string title,List<OperationItem> items,List<UndoReceipt> undo){completed+=items.Count(x=>x.State==L.Code("state.completed"));receipts+=undo.Count;errors|=items.Any(x=>x.State==L.Code("state.error"));}){Left=-18000,Top=-18000,ShowActivated=false,ShowInTaskbar=false};
    window.Parallelism.SelectedItem="2";window.Show();NavigationTests.Wait(window.AnalysisTask);check(window.Rows.Count==5&&window.Rows.All(x=>x.Info!=null),"Converter discovers and probes nested images and audio");check(window.AddFolders.IsVisible&&window.FolderNotice.Text.Contains("1"),"Folder picker and skipped-item information are visible");window.ImageFormat.SelectedItem="JPEG";
    check(window.Rows.All(x=>!String.IsNullOrEmpty(x.RelativeDirectory)),"Overlapping explicitly selected file keeps its folder-relative output");NextStageTests.Draw(window,Path.Combine(root,"folders.png"));NavigationTests.Wait(window.ConvertRows());check(completed==3&&!errors&&window.Rows.Where(x=>x.Image).All(x=>File.Exists(x.Target)),"Nested images convert and create their destination directories");
    check(File.ReadAllText(collision)=="existing output"&&File.Exists(Path.Combine(output,"Album","deep","photo_converted_2.jpg")),"Existing output remains intact and filename collision is suffixed");
    window.Mode.SelectedIndex=1;window.Profile.SelectedItem=MediaCatalog.Profile("flac");NavigationTests.Wait(window.ConvertRows());check(completed==5&&receipts==5&&!errors&&window.Rows.All(x=>File.Exists(x.Target)),"Nested audio converts and all five outputs receive undo receipts");
    check(discovered.Files.All(x=>File.Exists(x.Path)),"All source images and audio remain available");window.Close();window=null;
    var audioOnly=Path.Combine(root,"audio-only");Directory.CreateDirectory(audioOnly);File.Copy(Path.Combine(first,"deep","sound.wav"),Path.Combine(audioOnly,"sound.wav"));
    window=new MediaConverterWindow(null,new[]{audioOnly},output,true,delegate{},delegate{}){Left=-18000,Top=-18000,ShowActivated=false,ShowInTaskbar=false};window.Show();NavigationTests.Wait(window.AnalysisTask);check(window.Mode.SelectedIndex==1&&window.Rows.Count==1,"Audio-only folder automatically selects audio mode");window.Close();window=null;
    File.WriteAllLines(Path.Combine(root,"result.txt"),log.Concat(new[]{"PASS "+log.Count}));return 0;
   }catch(Exception ex){File.WriteAllLines(Path.Combine(root,"result.txt"),log.Concat(new[]{"FAIL "+ex}));return 1;}finally{window?.Close();}
  }
 }
}
#endif
