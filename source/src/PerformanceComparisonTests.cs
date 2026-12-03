#if APP_TESTS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace FileCompass {
 internal static class PerformanceComparisonTests {
  static readonly List<Dictionary<string,object>> rows=new List<Dictionary<string,object>>();
  static string output;
  static void Save(){File.WriteAllText(Path.Combine(output,"fc-runs.json"),new JavaScriptSerializer().Serialize(rows));}
  static void Note(string text){File.AppendAllText(Path.Combine(output,"progress.txt"),DateTime.UtcNow.ToString("O")+" "+text+Environment.NewLine);}
  static void Wait(Task task){if(task==null)return;var clock=Stopwatch.StartNew();while(!task.IsCompleted){if(clock.Elapsed.TotalSeconds>90)throw new TimeoutException("Benchmark operation exceeded 90 seconds.");Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background,new Action(delegate{}));Thread.Sleep(1);}task.GetAwaiter().GetResult();}
  static Dictionary<string,object> Measure(string name,int files,int run,Action action){
   Note("begin "+name+" files="+files+" run="+run);
   using(var process=Process.GetCurrentProcess()){
    process.Refresh();double cpu=process.TotalProcessorTime.TotalMilliseconds;long allocated=GC.GetTotalAllocatedBytes(false);int gen0=GC.CollectionCount(0),gen2=GC.CollectionCount(2);
    var clock=Stopwatch.StartNew();string error=null;try{action();}catch(Exception ex){error=ex.ToString();}clock.Stop();process.Refresh();
    var row=new Dictionary<string,object>{{"case",name},{"files",files},{"run",run},{"kind",run==0?"first":"repeat"},{"elapsed_ms",Math.Round(clock.Elapsed.TotalMilliseconds,2)},{"cpu_ms",Math.Round(process.TotalProcessorTime.TotalMilliseconds-cpu,2)},{"allocated_bytes",GC.GetTotalAllocatedBytes(false)-allocated},{"private_bytes",process.PrivateMemorySize64},{"working_set_bytes",process.WorkingSet64},{"gc0",GC.CollectionCount(0)-gen0},{"gc2",GC.CollectionCount(2)-gen2},{"error",error}};
    rows.Add(row);Save();Note("end "+name+" ms="+row["elapsed_ms"]+" error="+(error??"none"));if(error!=null)throw new InvalidOperationException(error);return row;
   }
  }
  static void Scan(string folder,int count,bool index){
   DiskAnalysis result=null;var work=Task.Run(()=>{result=DiskAnalysis.ScanMany(new[]{folder},CancellationToken.None,new DiskScanOptions{StoreIndex=index},snapshot=>{},new DiskScanActivity());});
   try{Wait(work);if(result==null||result.Cancelled||result.IsPartial||result.Skipped!=0||result.Root.Files!=count||result.Root.Bytes!=64L*(count/100))throw new IOException("Scan returned incomplete or unexpected results.");}
   finally{if(result!=null)DiskFileIndex.Delete(result.IndexPath);}
  }
  internal static int Run(string fixtureRoot,string resultRoot){
   output=resultRoot;Directory.CreateDirectory(output);MainWindow main=null;
   try{
    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));FluentTheme.Ensure();L.ChangeLanguage("cs");
    File.WriteAllText(Path.Combine(output,"methodology.txt"),"Optimized development build; actual application methods; 1 first run + 5 repeats, no forced GC and no OS cache flush. The original Magnum fixtures are read, never modified.\nDisk scan includes production aggregates, top 100 files, diagnostic activity and snapshots, with/without on-disk index. Index cleanup is included in this internal measurement.\nNavigation ends when the actual NavigationTask completes; filter ends when SetQuickFilter returns. WPF layout is timed separately. No independent monitor/pixel completion measurement.\nMagnum navigation timings include a new mo.exe process and IPC; FC timings are in-process. Do not divide these numbers to claim an exact UI speed ratio.\n");
    using(var process=Process.GetCurrentProcess())File.WriteAllText(Path.Combine(output,"build.txt"),FileVersionInfo.GetVersionInfo(process.MainModule.FileName).ProductVersion??"unknown");
    foreach(int count in new[]{10000,100000}){
     string folder=Path.Combine(fixtureRoot,"files-"+count);if(Directory.GetFiles(folder).Length!=count)throw new IOException("Original fixture count differs.");
     for(int run=0;run<=5;run++){
      Measure("analyzer-with-index",count,run,()=>Scan(folder,count,true));
      Measure("analyzer-without-index",count,run,()=>Scan(folder,count,false));
      Measure("metadata-enumeration-reference",count,run,()=>{long bytes=0,files=0;foreach(var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos()){if((entry.Attributes&FileAttributes.Directory)!=0)continue;files++;bytes+=((FileInfo)entry).Length;var date=entry.LastWriteTimeUtc;}if(files!=count||bytes!=64L*(count/100))throw new IOException("Reference enumeration mismatch.");});
     }
    }
    string small=Path.Combine(fixtureRoot,"small");
    var settings=new ProgramSettings{AutoRefresh=false,WatchNetworkFolders=false,ColorTheme="White",LeftFolder=small,RightFolder=small};
    main=new MainWindow(small,settings){Width=1380,Height=880,Left=-18000,Top=-18000,WindowStartupLocation=WindowStartupLocation.Manual,ShowActivated=false,ShowInTaskbar=false};main.Show();Wait(main.StartupRestoration);
    var panels=FluentUiTests.Children<FilePanel>(main).ToArray();foreach(var candidate in panels){Wait(candidate.NavigationTask);Wait(candidate.DriveDiscovery);}var panel=panels.First();main.UpdateLayout();
    foreach(int count in new[]{10000,100000}){
     string folder=Path.Combine(fixtureRoot,"files-"+count);
     for(int run=0;run<=5;run++){
      panel.SetQuickFilter("");panel.Navigate(small,false);Wait(panel.NavigationTask);main.UpdateLayout();
      Measure("navigate-task-completion",count,run,()=>{panel.Navigate(folder,false);Wait(panel.NavigationTask);});
      if(panel.CurrentPath!=folder||panel.List.Items.Cast<Entry>().Count(x=>!x.IsParent)!=count)throw new IOException("Navigation failed or returned incomplete rows.");
      Measure("navigate-followup-layout",count,run,()=>main.UpdateLayout());
      Measure("refresh-task-completion",count,run,()=>{panel.Refresh();Wait(panel.NavigationTask);});
      if(panel.List.Items.Cast<Entry>().Count(x=>!x.IsParent)!=count)throw new IOException("Refresh returned incomplete rows.");
      Measure("refresh-followup-layout",count,run,()=>main.UpdateLayout());
      Measure("filter-method-completion",count,run,()=>panel.SetQuickFilter("item-0001"));
      if(panel.List.Items.Cast<Entry>().Count(x=>!x.IsParent)!=100)throw new IOException("Filter did not produce the expected 100 matches.");
      Measure("filter-followup-layout",count,run,()=>main.UpdateLayout());
      Measure("clear-filter-method-completion",count,run,()=>panel.SetQuickFilter(""));
      if(panel.List.Items.Cast<Entry>().Count(x=>!x.IsParent)!=count)throw new IOException("Clearing the filter did not restore all rows.");
      Measure("clear-filter-followup-layout",count,run,()=>main.UpdateLayout());
     }
    }
    File.WriteAllText(Path.Combine(output,"result.txt"),"PASS: "+rows.Count+" valid measurement samples; fixture counts, logical byte totals and filter matches verified.");return 0;
   }catch(Exception ex){Note("FAILED "+ex);File.WriteAllText(Path.Combine(output,"result.txt"),"FAIL: "+ex);return 1;}
   finally{if(main!=null)main.Close();}
  }
 }
}
#endif
