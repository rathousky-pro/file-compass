using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;

namespace FileCompass {
 public partial class Entry {
  public int Rating {get;set;}
  public string Comment {get;set;} = "";
  public string RatingLabel {get{return new string('★',Math.Max(0,Math.Min(5,Rating)));}}
  public string AnnotationSummary {get{return String.Join(" · ",new[]{RatingLabel,TagsLabel,Comment}.Where(x=>!String.IsNullOrEmpty(x)));}}
 }
 internal sealed partial class FileTagStore {
  // Null fields are untouched. Per-tag deltas preserve differing tags in multi-selection.
  internal static string Stamp(string path){return(LocalFileIdentity.Read(path)??"")+"|"+File.GetCreationTimeUtc(path).Ticks;}
  internal void Annotate(string[] paths, IDictionary<string,bool> changes, int? rating, string comment, bool changeComment, IDictionary<string,string> expected=null) {
   if(rating.HasValue&&(rating<0||rating>5))throw new IOException(L.Text("organize.invalidRating"));
   if(changeComment&&(comment??"").Length>8192)throw new IOException(L.Text("organize.commentLimit"));
   Update(data=>{
    var known=new HashSet<string>(data.KnownLabels??Array.Empty<string>(),StringComparer.OrdinalIgnoreCase);
    foreach(var item in paths.Distinct(StringComparer.OrdinalIgnoreCase)) {
     string full=System.IO.Path.GetFullPath(item);var attributes=File.GetAttributes(full);
     if(expected!=null&&(!expected.TryGetValue(full,out var stamp)||stamp!=Stamp(full)))throw new IOException(L.Text("organize.changedFile")+" "+full);
     if((attributes&FileAttributes.ReparsePoint)!=0)throw new IOException(L.Text("tags.linksUnsupported"));
     var old=data.Items.FirstOrDefault(x=>String.Equals(x.Path,full,StringComparison.OrdinalIgnoreCase));
     var record=old!=null&&MatchesCurrentItem(old)?old:new FileTagRecord{Path=full,Identity=LocalFileIdentity.Read(full),CreatedUtc=File.GetCreationTimeUtc(full).Ticks};
     if(old!=null)data.Items.Remove(old);
     var tags=new HashSet<string>(record.Tags??Array.Empty<string>(),StringComparer.OrdinalIgnoreCase);
     if(changes!=null)foreach(var change in changes){string name=Normalize(change.Key).Single();if(change.Value){tags.Add(name);known.Add(name);}else tags.Remove(name);}
     if(tags.Count>24)throw new IOException(L.Text("tags.invalidTags"));
     record.Tags=tags.OrderBy(x=>x,StringComparer.CurrentCultureIgnoreCase).ToArray();
     if(rating.HasValue)record.Rating=rating.Value;
     if(changeComment)record.Comment=comment??"";
     if(record.Tags.Length>0||record.Rating>0||!String.IsNullOrEmpty(record.Comment))data.Items.Add(record);
    }
    data.KnownLabels=known.OrderBy(x=>x).ToArray();
   });
  }
  internal void ManageLabel(string oldName,string newName,string color,bool remove=false) {
   if(!remove)newName=Normalize(newName).Single();
   Update(data=>{
    foreach(var record in data.Items)record.Tags=(record.Tags??Array.Empty<string>()).Select(x=>String.Equals(x,oldName,StringComparison.OrdinalIgnoreCase)?remove?null:newName:x).Where(x=>x!=null).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    data.KnownLabels=(data.KnownLabels??Array.Empty<string>()).Where(x=>!String.Equals(x,oldName,StringComparison.OrdinalIgnoreCase)).Concat(remove?Array.Empty<string>():new[]{newName}).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    data.Colors.RemoveAll(x=>String.Equals(x.Name,oldName,StringComparison.OrdinalIgnoreCase)||!remove&&String.Equals(x.Name,newName,StringComparison.OrdinalIgnoreCase));
    if(!remove&&FileTagBadge.IsColorCode(color))data.Colors.Add(new FileTagColor{Name=newName,Color=color});
    data.Items.RemoveAll(x=>(x.Tags==null||x.Tags.Length==0)&&x.Rating==0&&String.IsNullOrEmpty(x.Comment));
   });
  }
  internal void Export(string destination) {
   // Use a serialized snapshot, never expose the live database to partial writes.
   lock(gate){var data=Read();using(var stream=new FileStream(destination,FileMode.CreateNew,FileAccess.Write)){new XmlSerializer(typeof(FileTagData)).Serialize(stream,data);stream.Flush(true);}}
  }
  internal void Import(string source) {
   if(new FileInfo(source).Length>4*1048576)throw new IOException(L.Text("tags.databaseLimit"));
   FileTagData incoming;using(var reader=XmlReader.Create(source,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=4*1048576}))incoming=(FileTagData)new XmlSerializer(typeof(FileTagData)).Deserialize(reader);
   if(incoming?.Items==null||incoming.Colors==null)throw new IOException(L.Text("organize.invalidBackup"));
   foreach(var row in incoming.Items){if(row==null||row.Rating<0||row.Rating>5||(row.Comment??"").Length>8192)throw new IOException(L.Text("organize.invalidBackup"));row.Tags=Normalize(String.Join(";",row.Tags??Array.Empty<string>()));}
   incoming.KnownLabels=(incoming.KnownLabels??Array.Empty<string>()).Select(x=>Normalize(x).Single()).ToArray();
   foreach(var color in incoming.Colors){if(color==null)throw new IOException(L.Text("organize.invalidBackup"));color.Name=Normalize(color.Name).Single();}
   // Merge only matching physical files; existing ratings/comments win over imported values.
   Update(data=>{
    foreach(var row in incoming.Items.Where(MatchesCurrentItem)){
     var old=data.Items.FirstOrDefault(x=>String.Equals(x.Path,row.Path,StringComparison.OrdinalIgnoreCase)&&MatchesCurrentItem(x));
     if(old==null){data.Items.RemoveAll(x=>String.Equals(x.Path,row.Path,StringComparison.OrdinalIgnoreCase));data.Items.Add(row);}
     else {var tags=(old.Tags??Array.Empty<string>()).Concat(row.Tags).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();if(tags.Length>24)throw new IOException(L.Text("tags.invalidTags"));old.Tags=tags;}
    }
    data.KnownLabels=(data.KnownLabels??Array.Empty<string>()).Concat(incoming.KnownLabels??Array.Empty<string>()).Concat(data.Items.SelectMany(x=>x.Tags)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    foreach(var color in incoming.Colors.Where(x=>FileTagBadge.IsColorCode(x.Color)))if(!data.Colors.Any(x=>String.Equals(x.Name,color.Name,StringComparison.OrdinalIgnoreCase)))data.Colors.Add(color);
   });
  }
  internal void RepairLocations() {
   var mappings=new List<KeyValuePair<string,string>>();
   foreach(var row in Snapshot())if(!MatchesCurrentItem(row)&&row.Identity!=null){string found=LocalFileIdentity.Resolve(row.Path,row.Identity,row.CreatedUtc);if(found!=null)mappings.Add(new KeyValuePair<string,string>(row.Path,found));}
   if(mappings.Count>0)Relocate(mappings);
  }
 }
}
