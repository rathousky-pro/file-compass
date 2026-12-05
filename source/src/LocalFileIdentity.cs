using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace FileCompass
{
    internal static class LocalFileIdentity
    {
        [StructLayout(LayoutKind.Sequential)] struct Info { internal uint Attributes, CreatedLow, CreatedHigh, AccessLow, AccessHigh, WrittenLow, WrittenHigh, Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint mode, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetFileInformationByHandle(SafeFileHandle handle, out Info info);
        [StructLayout(LayoutKind.Explicit,Size=24)] struct FileId { [FieldOffset(0)] internal uint Size; [FieldOffset(4)] internal uint Type; [FieldOffset(8)] internal long Id; }
        [DllImport("kernel32.dll",SetLastError=true)] static extern SafeFileHandle OpenFileById(SafeFileHandle volume,ref FileId id,uint access,uint share,IntPtr security,uint flags);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern uint GetFinalPathNameByHandle(SafeFileHandle handle,System.Text.StringBuilder path,uint size,uint flags);
        internal static string Resolve(string previous,string identity,long created) {
            try {
                string root=System.IO.Path.GetPathRoot(previous);if(root==null||root.Length!=3||root[1]!=':')return null;
                string[] parts=identity.Split(':');if(parts.Length!=2)return null;
                var descriptor=new FileId{Size=24,Id=unchecked((long)Convert.ToUInt64(parts[1],16))};
                using(var volume=CreateFile(@"\\.\"+root.Substring(0,2),0,7,IntPtr.Zero,3,0,IntPtr.Zero)) {
                    if(volume.IsInvalid)return null;
                    using(var file=OpenFileById(volume,ref descriptor,0x80,7,IntPtr.Zero,0x02000000)) {
                        if(file.IsInvalid)return null;var text=new System.Text.StringBuilder(32768);uint size=GetFinalPathNameByHandle(file,text,(uint)text.Capacity,0);
                        if(size==0||size>=text.Capacity)return null;string path=text.ToString();if(path.StartsWith(@"\\?\"))path=path.Substring(4);
                        return String.Equals(Read(path),identity,StringComparison.Ordinal)&&System.IO.File.GetCreationTimeUtc(path).Ticks==created?path:null;
                    }
                }
            }catch(System.IO.IOException){return null;}catch(UnauthorizedAccessException){return null;}catch(ArgumentException){return null;}catch(FormatException){return null;}catch(OverflowException){return null;}
        }
        internal static string Read(string path)
        {
            using (var handle = CreateFile(path, 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero))
            {
                Info info; if (handle.IsInvalid || !GetFileInformationByHandle(handle, out info) || (info.IndexHigh == 0 && info.IndexLow == 0)) return null;
                return info.Volume.ToString("X8") + ":" + info.IndexHigh.ToString("X8") + info.IndexLow.ToString("X8");
            }
        }
    }
}

