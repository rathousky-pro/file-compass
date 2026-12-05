using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
namespace FileCompass {
 internal sealed class MediaBatchInput {internal string Path,RelativeDirectory;}
 internal sealed class MediaBatchScan {internal readonly List<MediaBatchInput> Files=new List<MediaBatchInput>();internal int Skipped;}
 // Keep selected roots distinct in the destination, without following junctions.
 internal sealed class MediaBatchSources {
  readonly Dictionary<string,string> roots=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  internal void Add(string path){path=System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(path));if(roots.ContainsKey(path))return;
   string name=System.IO.Path.GetFileName(path);if(String.IsNullOrEmpty(name))name=Char.IsLetter(path[0])?"Drive-"+path[0]:"Root";string alias=name;int suffix=2;
   var names=new HashSet<string>(roots.Values,StringComparer.OrdinalIgnoreCase);while(names.Contains(alias))alias=name+"_"+suffix++;roots.Add(path,alias);
  }
  static bool Within(string path,string parent){return path.StartsWith(System.IO.Path.EndsInDirectorySeparator(parent)?parent:parent+System.IO.Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);}
  internal MediaBatchScan Scan(CancellationToken token){var result=new MediaBatchScan();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var root in roots.Where(r=>!roots.Keys.Any(p=>Within(r.Key,p))).OrderBy(r=>r.Key,StringComparer.OrdinalIgnoreCase)){
    var pending=new Stack<string>();pending.Push(root.Key);
    while(pending.Count>0){OperationPause.Wait(token);string folder=pending.Pop();
     try{PathSafety.RejectLinks(folder);using(PathSafety.LockAncestors(folder))using(PathSafety.LockOrdinaryItem(folder,out var attributes)){
      foreach(string entry in Directory.EnumerateFileSystemEntries(folder)){token.ThrowIfCancellationRequested();try{
       var attr=File.GetAttributes(entry);if((attr&FileAttributes.ReparsePoint)!=0){result.Skipped++;continue;}
       if((attr&FileAttributes.Directory)!=0){pending.Push(entry);continue;}
       if((MediaCatalog.IsImage(entry)||MediaCatalog.IsAudio(entry))&&seen.Add(entry)){string relative=System.IO.Path.GetRelativePath(root.Key,System.IO.Path.GetDirectoryName(entry));result.Files.Add(new MediaBatchInput{Path=entry,RelativeDirectory=relative=="."?root.Value:System.IO.Path.Combine(root.Value,relative)});}
      }catch(IOException){result.Skipped++;}catch(UnauthorizedAccessException){result.Skipped++;}}
     }}catch(IOException){result.Skipped++;}catch(UnauthorizedAccessException){result.Skipped++;}catch(System.ComponentModel.Win32Exception){result.Skipped++;}
    }
   }return result;
  }
  internal static string OutputFolder(string destination,string relative){string root=System.IO.Path.GetFullPath(destination);if(String.IsNullOrEmpty(relative))return root;
   if(System.IO.Path.IsPathRooted(relative))throw new IOException(L.Text("media.invalidOptions"));string output=System.IO.Path.GetFullPath(System.IO.Path.Combine(root,relative));if(!Within(output,root))throw new IOException(L.Text("media.invalidOptions"));return output;
  }
 }
}
