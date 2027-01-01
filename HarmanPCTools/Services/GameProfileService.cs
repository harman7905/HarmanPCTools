using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace HarmanPCTools.Services;
public sealed record GameProfile(Guid Id, string Name, string Path, bool OpenMonitor, int Sessions, long SecondsPlayed)
{
    public string Playtime => $"{Math.Max(0, SecondsPlayed) / 3600}h {Math.Max(0, SecondsPlayed) % 3600 / 60}m";
}

public sealed class GameProfileService
{
    private readonly string _file;
    public IReadOnlyList<GameProfile> Profiles { get; private set; } = [];
    public bool LoadFailed { get; private set; }
    public Guid? ActiveId { get; private set; }
    private readonly Stopwatch _session = new();
    public TimeSpan Elapsed => _session.Elapsed;
    public GameProfileService(string? file = null)
    {
        _file = file ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HarmanPCTools", "gaming-profiles.json");
        try
        {
            if (File.Exists(_file))
            {
                if (new FileInfo(_file).Length > 1_000_000) throw new IOException("Profile file too large.");
                Profiles = (JsonSerializer.Deserialize<List<GameProfile>>(File.ReadAllText(_file)) ?? []).Where(p => p is not null && p.Id != Guid.Empty && !string.IsNullOrWhiteSpace(p.Name) && !string.IsNullOrWhiteSpace(p.Path)).DistinctBy(p => p.Id).Take(100).ToArray();
            }
        }
        catch { LoadFailed = true; }
    }

    public bool SaveProfile(GameProfile profile)
    {
        if (LoadFailed || ActiveId == profile.Id || string.IsNullOrWhiteSpace(profile.Name) || profile.Name.Trim().Length > 80 || !ValidPath(profile.Path)) return false;
        var prior = Profiles.FirstOrDefault(p => p.Id == profile.Id);
        var candidate = profile with { Name = profile.Name.Trim(), Sessions = prior?.Sessions ?? 0, SecondsPlayed = prior?.SecondsPlayed ?? 0 };
        var list = Profiles.Where(p => p.Id != profile.Id).Append(candidate).Take(101).ToArray();
        return list.Length <= 100 && Store(list);
    }
    public bool Remove(Guid id) => !LoadFailed && ActiveId != id && Store(Profiles.Where(p => p.Id != id).ToArray());
    public bool Start(Guid id)
    {
        if (LoadFailed || ActiveId is not null || Profiles.FirstOrDefault(p => p.Id == id) is not { } profile || !ValidPath(profile.Path)) return false;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(profile.Path) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(profile.Path)! });
            if (process is null) return false;
            ActiveId = id;
            _session.Restart();
            return true;
        }
        catch { return false; }
    }
    public bool Stop()
    {
        if (ActiveId is not Guid id) return true;
        _session.Stop();
        long seconds = (long)_session.Elapsed.TotalSeconds;
        var list = Profiles.Select(p => p.Id == id ? p with { Sessions = Math.Min(int.MaxValue - 1, Math.Max(0,p.Sessions)) + 1, SecondsPlayed = Math.Min(long.MaxValue - seconds, Math.Max(0,p.SecondsPlayed)) + seconds } : p).ToArray();
        // Preserve unsaved session until the user can retry; no game process is closed.
        if (!Store(list)) return false;
        ActiveId = null;
        _session.Reset();
        return true;
    }
    public static bool ValidPath(string path) => !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path) && string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(path) && StorageAnalyzerService.IsLocalPlainPath(path);
    private bool Store(GameProfile[] profiles)
    {
        string? temp = null;
        try
        {
            var directory = Path.GetDirectoryName(_file)!;
            Directory.CreateDirectory(directory);
            temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            File.WriteAllText(temp, JsonSerializer.Serialize(profiles, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, _file, true);
            Profiles = profiles;
            return true;
        }
        catch { return false; }
        finally { if (temp is not null) try { if (File.Exists(temp)) File.Delete(temp); } catch { } }
    }
}
