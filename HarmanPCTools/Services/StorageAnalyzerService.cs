using System.IO;
using System.Security.Cryptography;

namespace HarmanPCTools.Services;

public sealed record StorageFile(string Path, long Bytes, DateTime LastWriteUtc)
{
    public string Size => CleanupService.FormatBytes(Bytes);
    public string Name => System.IO.Path.GetFileName(Path);
}
public sealed record StorageCategory(string Name, long Bytes, double Percent)
{
    public string Size => CleanupService.FormatBytes(Bytes);
}
public sealed record DuplicateGroup(long BytesPerFile, IReadOnlyList<StorageFile> Files)
{
    public long LogicalDuplicateBytes => BytesPerFile * (Files.Count - 1);
    public IReadOnlyList<StorageFile> PreviewFiles => Files.Take(100).ToArray();
    public string Summary => $"{Files.Count} matching files • {CleanupService.FormatBytes(BytesPerFile)} each" + (Files.Count > 100 ? " • first 100 shown" : "");
}
public sealed record StorageScan(long TotalBytes, int FilesScanned, int Skipped, bool Limited,
    IReadOnlyList<StorageCategory> Categories, IReadOnlyList<StorageFile> Largest,
    IReadOnlyList<DuplicateGroup> Duplicates);

public static class StorageAnalyzerService
{
    public const int EntryLimit = 50000;
    public const long HashBudget = 8L * 1024 * 1024 * 1024;
    private static readonly FileAttributes Excluded = FileAttributes.ReparsePoint | FileAttributes.Offline;

    // Reject junctions, symlinks, offline placeholders and network paths at the root or its ancestors.
    public static bool IsLocalPlainPath(string path)
    {
        try
        {
            var full = Path.GetFullPath(path);
            if (full.StartsWith(@"\\", StringComparison.Ordinal)) return false;
            var root = Path.GetPathRoot(full);
            if (root is null || new DriveInfo(root).DriveType is not (DriveType.Fixed or DriveType.Removable)) return false;
            for (string? current = full; current is not null; current = Path.GetDirectoryName(current))
            {
                if ((File.GetAttributes(current) & Excluded) != 0) return false;
                if (string.Equals(current, root, StringComparison.OrdinalIgnoreCase)) break;
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return false; }
    }

    public static string Category(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" or ".png" or ".webp" or ".gif" or ".heic" or ".raw" or ".svg" or ".bmp" => "Images",
        ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" or ".wmv" => "Video",
        ".mp3" or ".wav" or ".flac" or ".aac" or ".m4a" or ".ogg" => "Audio",
        ".pdf" or ".docx" or ".doc" or ".xls" or ".xlsx" or ".pptx" or ".txt" or ".csv" => "Documents",
        ".zip" or ".7z" or ".rar" or ".gz" or ".iso" or ".tar" => "Archives",
        ".exe" or ".msi" or ".dll" or ".msix" => "Programs",
        _ => "Other"
    };

    public static StorageScan Scan(string root, bool findDuplicates, CancellationToken token, IProgress<string>? progress = null)
    {
        if (!IsLocalPlainPath(root) || !Directory.Exists(root))
            throw new IOException("Select an accessible local folder that is not a link or cloud placeholder.");
        var files = new List<StorageFile>();
        var dirs = new Stack<string>();
        dirs.Push(Path.GetFullPath(root));
        int skipped = 0, entries = 0;
        bool limited = false;
        while (dirs.Count > 0 && !limited)
        {
            token.ThrowIfCancellationRequested();
            var directory = dirs.Pop();
            if (!IsLocalPlainPath(directory)) { skipped++; continue; }
            try
            {
                foreach (var path in Directory.EnumerateFileSystemEntries(directory))
                {
                    token.ThrowIfCancellationRequested();
                    if (++entries > EntryLimit) { limited = true; break; }
                    try
                    {
                        var attributes = File.GetAttributes(path);
                        if ((attributes & Excluded) != 0) { skipped++; continue; }
                        if ((attributes & FileAttributes.Directory) != 0) dirs.Push(path);
                        else
                        {
                            var info = new FileInfo(path);
                            files.Add(new(path, info.Length, info.LastWriteTimeUtc));
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { skipped++; }
                    if (entries % 1000 == 0) progress?.Report($"Inspecting… {files.Count:N0} files");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { skipped++; }
        }
        var bytes = files.Sum(f => f.Bytes);
        var categories = files.GroupBy(f => Category(f.Path))
            .Select(g => new StorageCategory(g.Key, g.Sum(x => x.Bytes), bytes == 0 ? 0 : 100d * g.Sum(x => x.Bytes) / bytes))
            .OrderByDescending(c => c.Bytes).ToArray();
        var duplicates = new List<DuplicateGroup>();
        if (findDuplicates)
        {
            long hashedBytes = 0;
            long lastProgress = 0;
            foreach (var sameSize in files.Where(f => f.Bytes > 0).GroupBy(f => f.Bytes).Where(g => g.Count() > 1))
            {
                var hashes = new Dictionary<string, List<StorageFile>>(StringComparer.Ordinal);
                foreach (var file in sameSize)
                {
                    token.ThrowIfCancellationRequested();
                    if (file.Bytes > HashBudget - hashedBytes) { limited = true; continue; }
                    hashedBytes += file.Bytes;
                    try
                    {
                        string? hash = HashStableFile(file, token);
                        if (hash is null) { skipped++; continue; }
                        if (!hashes.TryGetValue(hash, out var group)) hashes.Add(hash, group = new());
                        group.Add(file);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { skipped++; }
                    long now = Environment.TickCount64;
                    if (now - lastProgress >= 250) { lastProgress = now; progress?.Report($"Comparing file contents… {CleanupService.FormatBytes(hashedBytes)} of up to 8 GB"); }
                }
                duplicates.AddRange(hashes.Values.Where(g => g.Count > 1).Select(g => new DuplicateGroup(sameSize.Key, g)));
            }
        }
        return new(bytes, files.Count, skipped, limited, categories, files.OrderByDescending(f => f.Bytes).Take(100).ToArray(),
            duplicates.OrderByDescending(g => g.LogicalDuplicateBytes).Take(100).ToArray());
    }

    private static string? HashStableFile(StorageFile file, CancellationToken token)
    {
        if (!IsLocalPlainPath(file.Path)) return null;
        var before = new FileInfo(file.Path);
        if (before.Length != file.Bytes || before.LastWriteTimeUtc != file.LastWriteUtc) return null;
        using var stream = new FileStream(file.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan);
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[65536];
        int count;
        while ((count = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            token.ThrowIfCancellationRequested();
            digest.AppendData(buffer, 0, count);
        }
        before.Refresh();
        return before.Length == file.Bytes && before.LastWriteTimeUtc == file.LastWriteUtc ? Convert.ToHexString(digest.GetHashAndReset()) : null;
    }
}
