using System;using System.Collections.Generic;using System.Linq;using System.Threading.Tasks;using System.Windows.Media;
namespace FileCompass {
 public partial class FilePanel {
  internal double FirstUsableRowsMilliseconds {get;private set;}
  readonly HashSet<Entry> visibleIconRequests=new HashSet<Entry>();bool iconBatchPending;
  static Entry PreviewRow(Entry entry){return new Entry{Name=entry.Name,Extension=entry.Extension,FullPath=entry.FullPath,IsDirectory=entry.IsDirectory,IsParent=entry.IsParent,IsHidden=entry.IsHidden,IsSystem=entry.IsSystem,IsLink=entry.IsLink,IsMarked=entry.IsMarked,Bytes=entry.Bytes,Modified=entry.Modified,ModifiedTime=entry.ModifiedTime,Attributes=entry.Attributes,Icon=entry.Icon};}
  static ImageSource AssociationIcon(Dictionary<string,ImageSource> cache,string extension){if(!cache.TryGetValue(extension,out var icon)){icon=DesktopIcons.FileIcon("file"+extension,false,false);cache[extension]=icon;}return icon;}
  async void ScheduleVisibleIcons(){if(iconBatchPending||!List.IsVisible||IsRemote||IsArchive||IsExt)return;int epoch=navigationVersion;var entries=RealizedRows(List).Select(x=>x.Content as Entry).Where(x=>x!=null&&!x.IsDirectory&&!x.IsParent&&!visibleIconRequests.Contains(x)&&new[]{"exe","dll","lnk","ico","url"}.Contains(x.Extension,StringComparer.OrdinalIgnoreCase)).Take(40).ToArray();if(entries.Length==0)return;foreach(var entry in entries)visibleIconRequests.Add(entry);iconBatchPending=true;try{var icons=await Task.Run(()=>entries.Select(entry=>epoch==navigationVersion?DesktopIcons.FileIcon(entry.FullPath,false):null).ToArray());if(epoch!=navigationVersion)return;for(int i=0;i<entries.Length;i++)if(icons[i]!=null)entries[i].Icon=icons[i];}catch(Exception){foreach(var entry in entries)visibleIconRequests.Remove(entry);}finally{iconBatchPending=false;if(epoch!=navigationVersion)ScheduleVisibleIcons();}}
 }
}
