using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;

namespace FileCompass
{
    public static partial class ArchiveEngine
    {
        // ZipArchive cannot remove an entry after writing its local header in Create mode.
        sealed class RestartZip : Exception { }

        static void StreamZip(string target, string[] sources, ArchivePackOptions pack,
            CancellationToken token, Action<string> progress)
        {
            using var previous = ProtectArchiveTarget(target);
            string stage = Path.Combine(Path.GetDirectoryName(target), ".FileCompass-" + Guid.NewGuid().ToString("N") + ".zip");
            bool useDate = pack.NewestFileDate ?? ProgramSettings.Load().ArchiveNewestFileDate;
            var level = pack.Level == 0 ? CompressionLevel.NoCompression : pack.Level <= 3 ? CompressionLevel.Fastest :
                pack.Level >= 8 ? CompressionLevel.SmallestSize : CompressionLevel.Optimal;
            var buffer = new byte[262144];
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var expected = new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
                var budget = new ArchiveBudget(ArchiveSettings.Load());
                DateTime? newest = null;
                long bytes = 0;
                var clock = Stopwatch.StartNew();
                bool reported = false;
                var directoryClock = Stopwatch.StartNew();
                bool firstDirectory = true;
                try
                {
                    budget.CheckFreeSpace(0,stage);
                    using (var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
                    using (var zip = new ZipArchive(output, ZipArchiveMode.Create))
                    {
                        void Visit(string path, string member)
                        {
                            token.ThrowIfCancellationRequested();
                            if (pack.Inputs?.Skipped.Contains(path) == true) return;
                            budget.Item();
                            FileAttributes attributes;
                            while (true)
                            {
                                try { attributes = File.GetAttributes(path); break; }
                                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                                {
                                    if (!ArchiveInputPolicy.Retry(path,pack,token,ex)) return;
                                }
                            }
                            if ((attributes & FileAttributes.ReparsePoint) != 0)
                                throw new IOException(L.Text("archive.addLinkRejectedPrefix") + path);
                            member = SafeMember(member);
                            if (expected.ContainsKey(member)) throw new IOException(L.Text("archive.duplicateInputNamesPrefix") + member);
                            if ((attributes & FileAttributes.Directory) != 0)
                            {
                                if (firstDirectory || directoryClock.ElapsedMilliseconds >= 150)
                                {
                                    progress?.Invoke(new ArchiveCompressionProgress { Streaming=true, Original=bytes,
                                        Processed=bytes, Packed=output.Position, CurrentFile=member + "/" }.Encode());
                                    directoryClock.Restart();
                                    firstDirectory=false;
                                }
                                expected.Add(member,-1);
                                zip.CreateEntry(member + "/");
                                using var children = EnumerateChildren(path,pack,token).GetEnumerator();
                                while (children.MoveNext()) Visit(children.Current, member + "/" + Path.GetFileName(children.Current));
                                return;
                            }
                            using var input = ArchiveInputPolicy.Open(path,pack,token);
                            if (input == null) return;
                            long size = input.Length, done = 0;
                            var date = File.GetLastWriteTimeUtc(input.SafeFileHandle);
                            if (useDate && (!newest.HasValue || date > newest.Value)) newest = date;
                            expected.Add(member,size);
                            var entry = zip.CreateEntry(member,level);
                            var local = date.ToLocalTime();
                            if (local.Year >= 1980 && local.Year <= 2107) entry.LastWriteTime = local;
                            void Report()
                            {
                                if (reported && clock.ElapsedMilliseconds < 100) return;
                                progress?.Invoke(new ArchiveCompressionProgress { Streaming=true, Original=bytes, Processed=bytes,
                                    Packed=output.Position, CurrentFile=member, FileDone=done, FileTotal=size }.Encode());
                                reported=true;
                                clock.Restart();
                            }
                            Report();
                            using var dest = entry.Open();
                            while (true)
                            {
                                token.ThrowIfCancellationRequested();
                                int count;
                                try { count = input.Read(buffer,0,buffer.Length); }
                                catch (IOException ex)
                                {
                                    input.Dispose();
                                    ArchiveInputPolicy.Retry(path,pack,token,ex);
                                    throw new RestartZip();
                                }
                                if (count == 0) break;
                                budget.Write(count,stage,false);
                                dest.Write(buffer,0,count);
                                bytes = checked(bytes + count);
                                done += count;
                                Report();
                            }
                            if (done != size) throw new IOException(L.Text("transfer.sourceChangedDuringTransfer"));
                        }
                        foreach (var source in sources)
                        {
                            PathSafety.RejectLinks(Path.GetDirectoryName(source));
                            Visit(source,Path.GetFileName(source));
                        }
                    }
                    if (expected.Count == 0) throw new ArchiveAllInputsSkippedException();
                    token.ThrowIfCancellationRequested();
                    var items = Open(stage,null,token).Items;
                    if (items.Count != expected.Count || items.Any(item => !expected.TryGetValue(item.Path,out long length) ||
                        (item.Directory ? length != -1 : length != item.Bytes)))
                        throw new IOException(L.Text("transfer.sourceChangedDuringTransfer"));
                    PublishArchive(stage,target,previous,newest,bytes,token,progress);
                    return;
                }
                catch (RestartZip) { }
                finally { if (File.Exists(stage)) File.Delete(stage); }
            }
        }

        static IEnumerable<string> EnumerateChildren(string path, ArchivePackOptions pack,CancellationToken token)
        {
            IEnumerator<string> iterator = null;
            try
            {
                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    bool more;
                    try
                    {
                        iterator ??= Directory.EnumerateFileSystemEntries(path).GetEnumerator();
                        more = iterator.MoveNext();
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        ArchiveInputPolicy.Retry(path,pack,token,ex);
                        throw new RestartZip();
                    }
                    if (!more) yield break;
                    yield return iterator.Current;
                }
            }
            finally { iterator?.Dispose(); }
        }
    }
}
