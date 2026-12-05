using System;
using System.IO;
using System.Reflection;
using System.Linq;
namespace FileCompass {
 internal static class PreviewAssets {
  static readonly Lazy<Assembly> library=new Lazy<Assembly>(delegate{
   string path=Path.GetFullPath(Path.Combine(DocumentPreview.Assets,"preview.dll"));
   PathSafety.RejectLinks(path);return Assembly.LoadFile(path);
  });
  internal static Stream Open(string name){
   if(new[]{"b2xtranslator.dll","b2xtranslator.doc.dll"}.Contains(name))return library.Value.GetManifestResourceStream("FileCompass.Preview.legacy-doc/"+name);
   if(name=="exceljs.min.js"||name=="spreadsheet.js")return library.Value.GetManifestResourceStream("FileCompass.Preview."+name);
   if(name.StartsWith("ebooks/",StringComparison.Ordinal)&&!name.Contains("..")&&!name.Contains("\\")&&new[]{".js",".html"}.Contains(System.IO.Path.GetExtension(name)))return library.Value.GetManifestResourceStream("FileCompass.Preview."+name);
   if(Array.IndexOf(new[]{"index.html","viewer.js","docx-preview.min.js","jszip.min.js","xlsx.full.min.js"},name)<0)return null;
   var stream=library.Value.GetManifestResourceStream("FileCompass.Preview."+name);
   if(stream==null)throw new IOException("Missing embedded preview resource: "+name);return stream;
  }
 }
}
