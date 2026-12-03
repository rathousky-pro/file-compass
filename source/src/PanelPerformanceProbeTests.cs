#if APP_TESTS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace FileCompass {
 internal static class PanelPerformanceProbeTests {
  internal static bool Active;
  static string output,operation="initialization";
  static readonly object gate=new object();
  static readonly List<Dictionary<string,object>> rows=new List<Dictionary<string,object>>();
  static void Note(string text){lock(gate)File.AppendAllText(Path.Combine(output,"progress.txt"),DateTime.UtcNow.ToString("O")+" "+text+Environment.NewLine);}
  static void Save(){lock(gate)File.WriteAllText(Path.Combine(output,"probe-runs.json"),new JavaScriptSerializer().Serialize(rows));}
  internal sealed class Phase:IDisposable {
   readonly string name,op;readonly long ticks,bytes;readonly int thread;
   internal Phase(string value){name=value;op=operation;ticks=Stopwatch.GetTimestamp();bytes=GC.GetAllocatedBytesForCurrentThread();thread=Environment.CurrentManagedThreadId;}
   public void Dispose(){var row=new Dictionary<string,object>{{"kind","phase"},{"operation",op},{"name",name},{"ms",Math.Round((Stopwatch.GetTimestamp()-ticks)*1000.0/Stopwatch.Frequency,2)},{"allocated_bytes",GC.GetAllocatedBytesForCurrentThread()-bytes},{"thread",thread}};lock(gate)rows.Add(row);}
  }
  internal static IDisposable Stage(string name){return Active?new Phase(name):null;}
  static void Wait(Task task){if(task==null)return;var timer=Stopwatch.StartNew();while(!task.IsCompleted){if(timer.Elapsed.TotalSeconds>90)throw new TimeoutException();Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background,new Action(delegate{}));Thread.Sleep(1);}task.GetAwaiter().GetResult();}
  static void Measure(string name,int run,Action action){operation=name+"/"+run;Note("begin "+operation);long bytes=GC.GetTotalAllocatedBytes(false);var timer=Stopwatch.StartNew();action();timer.Stop();lock(gate)rows.Add(new Dictionary<string,object>{{"kind","operation"},{"name",name},{"run",run},{"ms",Math.Round(timer.Elapsed.TotalMilliseconds,2)},{"allocated_bytes",GC.GetTotalAllocatedBytes(false)-bytes}});Save();Note("end "+operation+" ms="+timer.Elapsed.TotalMilliseconds);}
  sealed class Key {internal Entry Item;internal string Name;}
  // Diagnostic prototype only: same numeric and culture comparison as FileBehavior,
  // using ranges in the original strings instead of allocating Substring objects.
  static int CompareRanges(string left,string right){int a=0,b=0;while(a<left.Length&&b<right.Length){bool digitA=left[a]>='0'&&left[a]<='9',digitB=right[b]>='0'&&right[b]<='9';int endA=a,endB=b;while(endA<left.Length&&(left[endA]>='0'&&left[endA]<='9')==digitA)endA++;while(endB<right.Length&&(right[endB]>='0'&&right[endB]<='9')==digitB)endB++;int result;if(digitA&&digitB){int startA=a,startB=b;while(startA<endA&&left[startA]=='0')startA++;while(startB<endB&&right[startB]=='0')startB++;result=(endA-startA).CompareTo(endB-startB);if(result==0)result=String.CompareOrdinal(left,startA,right,startB,endA-startA);if(result==0)result=(endA-a).CompareTo(endB-b);}else result=CultureInfo.CurrentCulture.CompareInfo.Compare(left,a,endA-a,right,b,endB-b,CompareOptions.IgnoreCase);if(result!=0)return result;a=endA;b=endB;}return(left.Length-a).CompareTo(right.Length-b);}
  internal static int Run(string fixtureRoot,string resultRoot){
   output=resultRoot;Directory.CreateDirectory(output);MainWindow main=null;
   try{
    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));FluentTheme.Ensure();L.ChangeLanguage("cs");
    string folder=Path.Combine(fixtureRoot,"files-100000"),small=Path.Combine(fixtureRoot,"small");
    var paths=Directory.GetFiles(folder);if(paths.Length!=100000)throw new IOException("Original fixture is missing.");
    var source=paths.Select(path=>new Entry{Name=Path.GetFileNameWithoutExtension(path),Extension=Path.GetExtension(path).TrimStart('.'),FullPath=path}).ToArray();
    var actual=source.ToArray();FilePanel.ProbeSortActual(actual);var expected=actual.Select(x=>x.FullPath).ToArray();
    var strings=new[]{"","a","A","a0","a00","a01","a1","a10","a2","a0002","číslo2.txt","ČÍSLO10.txt","žluťoučký 01","é1","e\u03011",".git","a-1","a 2","a.2","a2b3","a2b03","😀2","😀10"};
    foreach(string culture in new[]{"cs-CZ","en-US","tr-TR"}){var saved=CultureInfo.CurrentCulture;try{CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo(culture);foreach(string a in strings)foreach(string b in strings)if(Math.Sign(FileBehavior.CompareNames(a,b,true))!=Math.Sign(CompareRanges(a,b)))throw new IOException("Comparator semantics differ.");}finally{CultureInfo.CurrentCulture=saved;}}
    var icon=DesktopIcons.FileIcon(paths[0],false);
    for(int run=0;run<=5;run++){
     Measure("icons.actual-warm-cache",run,()=>{foreach(string path in paths)if(DesktopIcons.FileIcon(path,false)==null)throw new IOException("Missing icon.");});
     Measure("icons.same-extension-reuse-reference",run,()=>{var cache=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);foreach(string path in paths){string extension=Path.GetExtension(path);ImageSource found;if(!cache.TryGetValue(extension,out found)){found=DesktopIcons.FileIcon(path,false);cache[extension]=found;}if(found==null)throw new IOException("Missing reused icon.");}});
     Measure("sort.actual-entry-comparer",run,()=>{var copy=source.ToArray();FilePanel.ProbeSortActual(copy);if(!copy.Select(x=>x.FullPath).SequenceEqual(expected))throw new IOException("Actual sort mismatch.");});
     Measure("sort.cached-fullname",run,()=>{var copy=source.Select(x=>new Key{Item=x,Name=x.FullName}).ToArray();Array.Sort(copy,(a,b)=>FileBehavior.CompareNames(a.Name,b.Name,true));if(!copy.Select(x=>x.Item.FullPath).SequenceEqual(expected))throw new IOException("Cached sort mismatch.");});
     Measure("sort.cached-fullname-and-ranges",run,()=>{var copy=source.Select(x=>new Key{Item=x,Name=x.FullName}).ToArray();Array.Sort(copy,(a,b)=>CompareRanges(a.Name,b.Name));if(!copy.Select(x=>x.Item.FullPath).SequenceEqual(expected))throw new IOException("Range sort mismatch.");});
    }
    var settings=new ProgramSettings{AutoRefresh=false,WatchNetworkFolders=false,ColorTheme="White",LeftFolder=small,RightFolder=small};
    main=new MainWindow(small,settings){Width=1380,Height=880,Left=-18000,Top=-18000,WindowStartupLocation=WindowStartupLocation.Manual,ShowActivated=false,ShowInTaskbar=false};main.Show();Wait(main.StartupRestoration);var panels=FluentUiTests.Children<FilePanel>(main).ToArray();foreach(var candidate in panels){Wait(candidate.NavigationTask);Wait(candidate.DriveDiscovery);}var panel=panels.First();main.UpdateLayout();Active=true;
    for(int run=0;run<=3;run++){
     Active=false;panel.SetQuickFilter("");panel.Navigate(small,false);Wait(panel.NavigationTask);main.UpdateLayout();Active=true;
     Measure("panel.navigate",run,()=>{panel.Navigate(folder,false);Wait(panel.NavigationTask);});if(panel.List.Items.Cast<Entry>().Count(x=>!x.IsParent)!=100000)throw new IOException("Navigation incomplete.");
     Measure("panel.refresh",run,()=>{panel.Refresh();Wait(panel.NavigationTask);});if(panel.List.Items.Cast<Entry>().Count(x=>!x.IsParent)!=100000)throw new IOException("Refresh incomplete.");
     Measure("panel.filter",run,()=>panel.SetQuickFilter("item-0001"));if(panel.List.Items.Cast<Entry>().Count(x=>!x.IsParent)!=100)throw new IOException("Filter mismatch.");
     Measure("panel.clear-filter",run,()=>panel.SetQuickFilter(""));if(panel.List.Items.Cast<Entry>().Count(x=>!x.IsParent)!=100000)throw new IOException("Clear filter mismatch.");
    }
    Save();File.WriteAllText(Path.Combine(output,"result.txt"),"PASS: icon references, 100000-item sorting equality, 1587 comparator sign checks across 3 cultures, and panel counts verified. Prototypes remain diagnostic only.");return 0;
   }catch(Exception ex){Note("FAIL "+ex);Save();File.WriteAllText(Path.Combine(output,"result.txt"),ex.ToString());return 1;}
   finally{Active=false;if(main!=null)main.Close();}
  }
 }
 public partial class FilePanel {internal static void ProbeSortActual(Entry[] entries){Array.Sort(entries,new EntryComparer("Name",false,true,false));}}
}
#endif
