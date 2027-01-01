using Microsoft.Win32;

namespace HarmanPCTools.Services;

public sealed record InstalledApp(string Name, string Version, string Publisher, string Scope, long? EstimatedBytes)
{
    public string Size => EstimatedBytes is long bytes ? CleanupService.FormatBytes(bytes) : "Unknown";
}

public static class InstalledAppsService
{
    private const string KeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    public static IReadOnlyList<InstalledApp> Read()
    {
        var result = new List<InstalledApp>();
        foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var uninstall = baseKey.OpenSubKey(KeyPath);
                if (uninstall is null) continue;
                foreach (var name in uninstall.GetSubKeyNames())
                {
                    try
                    {
                        using var app = uninstall.OpenSubKey(name);
                        if (app is null || app.GetValue("SystemComponent") is int flag && flag == 1) continue;
                        string displayName = ReadString(app, "DisplayName");
                        if (displayName.Length == 0) continue;
                        var kb = app.GetValue("EstimatedSize");
                        long? size = kb is int n && n > 0 ? (long)n * 1024 : kb is long l && l > 0 && l <= long.MaxValue / 1024 ? l * 1024 : null;
                        result.Add(new(displayName, ReadString(app, "DisplayVersion"), ReadString(app, "Publisher"),
                            hive == RegistryHive.LocalMachine ? "All users" : "Current user", size));
                    }
                    catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException) { }
                }
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException or ArgumentException) { }
        }
        return result.DistinctBy(x => (x.Name.ToUpperInvariant(), x.Version.ToUpperInvariant(), x.Publisher.ToUpperInvariant(), x.Scope))
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static string ReadString(RegistryKey key, string name) => key.GetValue(name, "", RegistryValueOptions.DoNotExpandEnvironmentNames) is string s ? s.Trim() : "";

    public static IReadOnlyList<InstalledApp> Filter(IEnumerable<InstalledApp> apps, string text, bool sortBySize)
    {
        var terms = text.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var matches = apps.Where(a => terms.All(term => (a.Name + " " + a.Publisher + " " + a.Version).Contains(term, StringComparison.OrdinalIgnoreCase)));
        return (sortBySize ? matches.OrderByDescending(a => a.EstimatedBytes ?? -1).ThenBy(a => a.Name) : matches.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase)).ToArray();
    }
}
