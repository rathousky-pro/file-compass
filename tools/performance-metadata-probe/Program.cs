using System.Diagnostics;
using System.Text.Json;

if(args.Length!=2)throw new ArgumentException("Supply the existing fixture root and output JSON path.");
var rows=new List<object>();
foreach(int count in new[]{10000,100000}) {
    string folder=Path.Combine(args[0],"files-"+count);
    foreach(string mode in new[]{"enumerated-metadata","separate-attributes-and-fileinfo","fileinfo-only"}) {
        for(int run=0;run<=5;run++) {
            long files=0,bytes=0,ticks=0;
            long allocated=GC.GetTotalAllocatedBytes(false);
            using var process=Process.GetCurrentProcess();double cpu=process.TotalProcessorTime.TotalMilliseconds;
            var watch=Stopwatch.StartNew();
            if(mode=="enumerated-metadata") {
                foreach(var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos()) {
                    if((entry.Attributes&FileAttributes.Directory)!=0)continue;
                    files++;bytes+=((FileInfo)entry).Length;ticks^=entry.LastWriteTimeUtc.Ticks;
                }
            } else {
                foreach(string path in Directory.EnumerateFileSystemEntries(folder)) {
                    FileInfo info;
                    if(mode=="separate-attributes-and-fileinfo") {
                        if((File.GetAttributes(path)&FileAttributes.Directory)!=0)continue;
                        info=new FileInfo(path);
                    } else {
                        info=new FileInfo(path);
                        if((info.Attributes&FileAttributes.Directory)!=0)continue;
                    }
                    files++;bytes+=info.Length;ticks^=info.LastWriteTimeUtc.Ticks;
                }
            }
            watch.Stop();process.Refresh();
            if(files!=count||bytes!=64L*(count/100))throw new IOException("Fixture validation failed.");
            var row=new { mode, files, run, elapsed_ms=Math.Round(watch.Elapsed.TotalMilliseconds,2), cpu_ms=Math.Round(process.TotalProcessorTime.TotalMilliseconds-cpu,2), allocated_bytes=GC.GetTotalAllocatedBytes(false)-allocated, metadata_checksum=ticks };
            rows.Add(row);File.WriteAllText(args[1],JsonSerializer.Serialize(new{runtime=Environment.Version.ToString(),rows},new JsonSerializerOptions{WriteIndented=true}));
            Console.WriteLine(JsonSerializer.Serialize(row));
        }
    }
}
