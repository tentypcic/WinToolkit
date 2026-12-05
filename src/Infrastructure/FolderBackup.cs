using System.IO.Compression;

namespace WinToolkit.Infrastructure;

public sealed record BackupSummary(int Files, int SkippedLinks);

public static class FolderBackup
{
    // Write beside the destination so the completed archive can be published by a single move.
    public static async Task<BackupSummary> CreateAsync(string source, string destination, CancellationToken token)
    {
        var root = new DirectoryInfo(source);
        var target = new FileInfo(destination);
        var parent = target.Directory ?? throw new ArgumentException(nameof(destination));
        for (var dir = parent; dir != null; dir = dir.Parent)
        {
            if (string.Equals(Path.TrimEndingDirectorySeparator(dir.FullName),
                Path.TrimEndingDirectorySeparator(root.FullName), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("ZIP must be outside the source folder.");
            RejectLink(dir);
        }
        for (var dir = root; dir != null; dir = dir.Parent) RejectLink(dir);
        if (target.Exists) throw new IOException("Destination already exists.");
        var temp = Path.Combine(parent.FullName, Guid.NewGuid().ToString("N") + ".partial");
        int files = 0, skipped = 0;
        var pending = new Stack<DirectoryInfo>();
        pending.Push(root);
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                while (pending.TryPop(out var dir))
                {
                    token.ThrowIfCancellationRequested();
                    foreach (var item in dir.EnumerateFileSystemInfos())
                    {
                        token.ThrowIfCancellationRequested();
                        if (item.Attributes.HasFlag(FileAttributes.ReparsePoint)) { skipped++; continue; }
                        var name = Path.GetRelativePath(root.FullName, item.FullName).Replace(Path.DirectorySeparatorChar, '/');
                        if (item is DirectoryInfo child)
                        {
                            archive.CreateEntry(name + "/");
                            pending.Push(child);
                            continue;
                        }
                        using var input = File.OpenRead(item.FullName);
                        var entry = archive.CreateEntry(name, CompressionLevel.Fastest);
                        var modified = item.LastWriteTime;
                        if (modified.Year is >= 1980 and <= 2107) entry.LastWriteTime = modified;
                        using var output = entry.Open();
                        await input.CopyToAsync(output, token).ConfigureAwait(false);
                        files++;
                    }
                }
            }
            token.ThrowIfCancellationRequested();
            File.Move(temp, target.FullName);
            return new(files, skipped);
        }
        finally { File.Delete(temp); }
    }

    private static void RejectLink(DirectoryInfo dir)
    {
        if (dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Select a folder outside symbolic links and junctions.");
    }
}
