using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

[SupportedOSPlatform("windows")]
public static class DiskBenchmarks
{
    public const int DefaultFileMiB = 256;
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    private static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool WriteFile(SafeFileHandle file,IntPtr buffer,uint count,out uint done,IntPtr overlapped);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReadFile(SafeFileHandle file,IntPtr buffer,uint count,out uint done,IntPtr overlapped);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFilePointerEx(SafeFileHandle file,long offset,out long actual,uint origin);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool FlushFileBuffers(SafeFileHandle file);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDiskFreeSpaceExW(string path,out ulong available,out ulong total,out ulong free);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumePathNameW(string path,StringBuilder volume,int size);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeNameForVolumeMountPointW(string path,StringBuilder name,int size);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDiskFreeSpaceW(string path,out uint sectors,out uint bytes,out uint free,out uint total);
    private static void Check(bool success) { if (!success) throw new Win32Exception(Marshal.GetLastWin32Error()); }

    public static PerformanceRun Run(string folder,CancellationToken token,IProgress<PerformanceProgress>? progress = null,
        int fileMiB = DefaultFileMiB,int randomOperations = 4096,int secondsPerPhase = 5)
    {
        token.ThrowIfCancellationRequested();
        if (fileMiB is < 8 or > 512 || randomOperations is < 16 or > 4096 || secondsPerPhase is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(fileMiB));
        folder = Path.GetFullPath(folder);
        if (folder.Length > 1024 || folder.StartsWith(@"\\",StringComparison.Ordinal) || !Directory.Exists(folder))
            throw new ArgumentException("Choose an existing local folder.",nameof(folder));
        Check(GetDiskFreeSpaceExW(folder,out ulong available,out ulong total,out _));
        long length = fileMiB*1048576L;
        if (available < (ulong)length + Math.Max(64UL*1048576,total/50))
            throw new IOException("Insufficient free space: the test preserves at least 64 MiB or 2% of the volume.");
        var volume = new StringBuilder(1024); Check(GetVolumePathNameW(folder,volume,volume.Capacity));
        Check(GetDiskFreeSpaceW(volume.ToString(),out _,out uint sector,out _,out _));
        if (sector == 0 || sector > 4096 || 4096%sector != 0)
            throw new NotSupportedException("This volume does not support the aligned 4 KiB test.");
        var name = new StringBuilder(1024);
        string identity = GetVolumeNameForVolumeMountPointW(volume.ToString(),name,name.Capacity)
            ? name.ToString() : volume.ToString();
        string path = Path.Combine(folder,$"WinToolkit-benchmark-{Guid.NewGuid():N}.tmp");
        // CREATE_NEW, no sharing, FILE_FLAG_NO_BUFFERING | WRITE_THROUGH | DELETE_ON_CLOSE.
        using var handle = CreateFileW(path,0xC0000000,0,IntPtr.Zero,1,0xA4000100,IntPtr.Zero);
        if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        const int block = 1048576;
        IntPtr allocation = Marshal.AllocHGlobal(block+4095);
        IntPtr buffer = new((allocation.ToInt64()+4095)&~4095L);
        var random = RandomNumberGenerator.GetBytes(block);
        Marshal.Copy(random,0,buffer,block);
        var started = DateTimeOffset.UtcNow; var totalTime = Stopwatch.StartNew();
        var measurements = new List<Measurement>(); var points = new List<PerformancePoint>();
        try
        {
            for (long offset = 0; offset < length; offset += block)
            {
                token.ThrowIfCancellationRequested(); Write(block);
                progress?.Report(new("prepare",offset*20d/length));
            }
            Check(FlushFileBuffers(handle));
            Phase("sequential-write",true,block,length,20);
            Check(FlushFileBuffers(handle));
            Seek(0); Read(block);
            var verify = new byte[block]; Marshal.Copy(buffer,verify,0,block);
            if (!random.AsSpan().SequenceEqual(verify)) throw new InvalidDataException("Disk write verification failed.");
            Phase("sequential-read",false,block,Math.Min(length*4,1024L*1048576),40);
            Phase("random-read",false,4096,randomOperations*4096L,60);
            Marshal.Copy(random,0,buffer,block);
            Phase("random-write",true,4096,randomOperations*4096L,80);
            Check(FlushFileBuffers(handle));
            token.ThrowIfCancellationRequested();
            return new($"disk-v1/f{fileMiB}/r{randomOperations}/s{secondsPerPhase}/qd1/no-buffering/write-through",
                "Disk",identity+" | "+folder.TrimEnd(Path.DirectorySeparatorChar),started,totalTime.Elapsed.TotalSeconds,measurements.ToArray(),points.ToArray(),
                [$"{folder}; file {fileMiB} MiB; maximum writes {2L*fileMiB+randomOperations/256d:N0} MiB including preparation.",
                 "1 worker, queue depth 1; sequential 1 MiB, random 4 KiB. Windows software cache bypassed; device/controller caches may remain.",
                 "Write-through enabled; each write phase includes its final flush. Preparation excluded from per-phase rates. Existing user files are never opened.",
                 "Short bounded sample, not a sustained-write, health, SMART or data-recovery test."]);
        }
        finally { Marshal.FreeHGlobal(allocation); }

        void Seek(long offset) => Check(SetFilePointerEx(handle,offset,out _,0));
        void Write(int size)
        {
            Check(WriteFile(handle,buffer,(uint)size,out uint done,IntPtr.Zero));
            if (done != size) throw new IOException("Incomplete disk write.");
        }
        void Read(int size)
        {
            Check(ReadFile(handle,buffer,(uint)size,out uint done,IntPtr.Zero));
            if (done != size) throw new EndOfStreamException("Incomplete disk read.");
        }
        void Phase(string id,bool write,int size,long limit,double basePercent)
        {
            Seek(0); long count = 0, offset = 0, lastCount = 0; double lastTime = 0;
            var watch = Stopwatch.StartNew();
            var rng = new Random(1729);
            while (count < limit && watch.Elapsed.TotalSeconds < secondsPerPhase)
            {
                token.ThrowIfCancellationRequested();
                if (size == 4096) Seek(rng.NextInt64(length/size)*size);
                else if (offset >= length) { Seek(0); offset = 0; }
                if (write) Write(size); else Read(size);
                count += size; offset += size;
                double elapsed = watch.Elapsed.TotalSeconds;
                if (elapsed-lastTime >= .2)
                {
                    double rate = (count-lastCount)/1048576d/(elapsed-lastTime);
                    points.Add(new(totalTime.Elapsed.TotalSeconds,id,rate));
                    progress?.Report(new(id,basePercent+20*Math.Max(count/(double)limit,elapsed/secondsPerPhase),rate,"MiB/s"));
                    lastCount = count; lastTime = elapsed;
                }
            }
            if (write) Check(FlushFileBuffers(handle));
            double duration = watch.Elapsed.TotalSeconds;
            if (count == 0 || duration <= 0) throw new IOException("No disk operations completed.");
            measurements.Add(new(id,count/1048576d/duration,"MiB/s"));
            if (size == 4096)
            {
                measurements.Add(new(id+"-iops",count/(double)size/duration,"IOPS"));
                measurements.Add(new(id+"-latency",duration*1000/(count/(double)size),"ms",false));
            }
            points.Add(new(totalTime.Elapsed.TotalSeconds,id,count/1048576d/duration));
            progress?.Report(new(id,basePercent+20));
        }
    }
}
