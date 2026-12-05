using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;
using System.Xml.Linq;
namespace FileCompass {
    internal static class EbookPreview {
        internal static bool Supports(string path){return new[]{".epub",".kepub",".fb2",".fbz",".mobi",".azw",".azw3",".prc",".cbz"}.Contains(Path.GetExtension(path).ToLowerInvariant());}
        static XDocument Read(Stream input){return XDocument.Load(XmlReader.Create(input,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=8000000}));}
        static string Text(XElement element){return String.Concat(element.DescendantNodes().Select(n=>n is XText?((XText)n).Value:n is XElement&&new[]{"p","div","br","section","title","h1","h2","h3"}.Contains(((XElement)n).Name.LocalName)?"\n":""));}
        internal static PreviewData Load(string path,CancellationToken token){
            var result=new StringBuilder();
            if(Path.GetExtension(path).Equals(".fb2",StringComparison.OrdinalIgnoreCase)){
                using(var stream=File.OpenRead(path)){var book=Read(stream);foreach(var body in book.Descendants().Where(x=>x.Name.LocalName=="body"))result.AppendLine(Text(body));}
            }else using(var zip=ZipFile.OpenRead(path)){
                var container=zip.GetEntry("META-INF/container.xml");if(container==null)throw new IOException("Invalid EPUB container.");
                string package;using(var stream=container.Open())package=(string)Read(stream).Descendants().First(x=>x.Name.LocalName=="rootfile").Attribute("full-path");
                var entry=zip.GetEntry(package);if(entry==null)throw new IOException("Missing EPUB package.");
                XDocument opf;using(var stream=entry.Open())opf=Read(stream);
                var items=opf.Descendants().Where(x=>x.Name.LocalName=="item").ToDictionary(x=>(string)x.Attribute("id"));
                var baseUri=new Uri("https://ebook.invalid/"+package);
                foreach(var reference in opf.Descendants().Where(x=>x.Name.LocalName=="itemref")){
                    token.ThrowIfCancellationRequested();XElement item;if(!items.TryGetValue((string)reference.Attribute("idref"),out item))continue;
                    var uri=new Uri(baseUri,(string)item.Attribute("href"));var chapter=zip.GetEntry(Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')));if(chapter==null)continue;
                    if(chapter.Length>8000000||result.Length>8000000)throw new IOException("Ebook preview exceeds size limit.");
                    using(var stream=chapter.Open()){var html=Read(stream);var body=html.Descendants().FirstOrDefault(x=>x.Name.LocalName=="body");if(body!=null)result.AppendLine(Text(body));}
                }
            }
            token.ThrowIfCancellationRequested();string text=result.ToString();return new PreviewData{Text=text,BinaryText="",HexText="",TotalLength=new FileInfo(path).Length,Status="Ebook · text preview",ReadBytes=0,IsBinary=false};
        }
    }
}
