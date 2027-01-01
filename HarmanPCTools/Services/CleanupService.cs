using System;
using System.IO;

namespace HarmanPCTools.Services;

public sealed class CleanupService
{
    public string UserTempPath => Path.GetTempPath();

    public long CalculateTempSize() => EligibleFiles().Sum(f => f.Length);

    private static bool SafeTempRoot(string path)
    {
        try
        {
            string expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp");
            return string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(expected)), StringComparison.OrdinalIgnoreCase)
                && StorageAnalyzerService.IsLocalPlainPath(path);
        }
        catch { return false; }
    }

    public bool CanClean => SafeTempRoot(UserTempPath);

    private IEnumerable<FileInfo> EligibleFiles()
    {
        if (!CanClean) yield break;
        var cutoff = DateTime.UtcNow.AddDays(-1);
        var pending = new Stack<string>();
        pending.Push(UserTempPath);
        int inspected = 0;
        while (pending.Count > 0 && inspected < 50000)
        {
            var dir = pending.Pop();
            if (!StorageAnalyzerService.IsLocalPlainPath(dir)) continue;
            string[] paths;
            try { paths = Directory.GetFileSystemEntries(dir); } catch { continue; }
            foreach (var path in paths)
            {
                if (++inspected > 50000) yield break;
                FileInfo? eligible = null;
                try
                {
                    var attr = File.GetAttributes(path);
                    if ((attr & (FileAttributes.ReparsePoint | FileAttributes.Offline | FileAttributes.System)) != 0) continue;
                    if ((attr & FileAttributes.Directory) != 0) { pending.Push(path); continue; }
                    var f = new FileInfo(path);
                    if (f.LastWriteTimeUtc < cutoff) eligible = f;
                }
                catch { }
                if (eligible is not null) yield return eligible;
            }
        }
    }

    public int DeleteUserTempFiles(out long freedBytes)
    {
        freedBytes = 0;
        int deleted = 0;

        // Files only, never recursive directory deletion or linked/system entries.
        foreach (FileInfo file in EligibleFiles())
        {
            try
            {
                file.Refresh();
                if (!file.Exists || !StorageAnalyzerService.IsLocalPlainPath(file.FullName) || file.LastWriteTimeUtc >= DateTime.UtcNow.AddDays(-1)) continue;
                long size = file.Length;
                // Use the recycle bin where Windows supports it. Do not fall back to permanent deletion.
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(file.FullName,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,
                    Microsoft.VisualBasic.FileIO.UICancelOption.DoNothing);
                if (!File.Exists(file.FullName)) { freedBytes += size; deleted++; }
            }
            catch { }
        }

        return deleted;
    }

    public static string FormatBytes(long bytes)
    {
        const double kb = 1024;
        const double mb = kb * 1024;
        const double gb = mb * 1024;

        return bytes switch
        {
            < 1024 => $"{bytes} B",
            < 1024 * 1024 => $"{bytes / kb:0.0} KB",
            < 1024L * 1024L * 1024L => $"{bytes / mb:0.0} MB",
            _ => $"{bytes / gb:0.00} GB"
        };
    }

}
