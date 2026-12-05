using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using b2xtranslator.StructuredStorage.Reader;
using b2xtranslator.DocFileFormat;
using b2xtranslator.OpenXmlLib;
using b2xtranslator.OpenXmlLib.WordprocessingML;
using b2xtranslator.WordprocessingMLMapping;
namespace FileCompass {
 internal static class LegacyDocumentPreview {
  internal static async Task<byte[]> ConvertAsync(string path,CancellationToken token){
   if(new FileInfo(path).Length>64L*1024*1024)throw new IOException(L.Text("preview.documentTooLarge"));
   using(var temp=new ArchiveTemp())using(var job=new ArchiveProcessJob(512)){
    string output=Path.Combine(temp.Path,"document.docx");
    using(var process=new Process{StartInfo=new ProcessStartInfo(Environment.ProcessPath){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden}}){
     process.StartInfo.ArgumentList.Add("--preview-doc-worker");process.StartInfo.ArgumentList.Add(Path.GetFullPath(path));process.StartInfo.ArgumentList.Add(output);
     token.ThrowIfCancellationRequested();process.Start();
     try{
      job.Assign(process);
      using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token)){
       timeout.CancelAfter(TimeSpan.FromSeconds(20));
       try{await process.WaitForExitAsync(timeout.Token);}catch(OperationCanceledException){token.ThrowIfCancellationRequested();throw new IOException(L.Text("tools1.documentTimeout"));}
      }
      token.ThrowIfCancellationRequested();
      if(process.ExitCode!=0||!File.Exists(output)||new FileInfo(output).Length>64L*1024*1024)throw new IOException(L.Text("preview.documentFailed"));
      return await File.ReadAllBytesAsync(output,token);
     }finally{if(!process.HasExited){try{process.Kill(true);process.WaitForExit(2000);}catch(InvalidOperationException){}}}
    }
   }
  }
  [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
  internal static int Worker(string input,string output){
   try{
    if(!Path.GetExtension(input).Equals(".doc",StringComparison.OrdinalIgnoreCase)||new FileInfo(input).Length>64L*1024*1024||File.Exists(output))return 2;
    using(var reader=new StructuredStorageReader(input)){
     var source=new WordDocument(reader);
     // Always use a non-macro package. Nothing from the source is executed.
     var destination=WordprocessingDocument.Create(output,OpenXmlPackage.DocumentType.Document);
     Converter.Convert(source,destination);
    }
    return 0;
   }catch(Exception){return 1;}
  }
 }
}
