using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace HarmanPCTools.Services;

public sealed record HardwareEntry(string Label, string Value);
public sealed record GpuReading(string Name, double? Usage, double? Celsius, double? UsedMiB, double? TotalMiB, string Driver)
{
    public string Utilization => Usage is double x ? $"{x:0}%" : "Unavailable";
    public string Temperature => Celsius is double x ? $"{x:0} °C" : "Unavailable";
    public string Memory => UsedMiB is double used && TotalMiB is double total ? $"{used:0} / {total:0} MiB" : "Unavailable";
    public double UsageBar => Usage ?? 0;
    public double MemoryBar => UsedMiB is double used && TotalMiB is double total && total > 0 ? Math.Clamp(100 * used / total, 0, 100) : 0;
}

public static class HardwareInventoryService
{
    // Fixed, read-only local CIM queries. No externally supplied script, arguments, or machine identifiers.
    private const string InventoryScript = """
        $ErrorActionPreference = 'SilentlyContinue'
        [Console]::OutputEncoding = [Text.UTF8Encoding]::new()
        $report = [ordered]@{
            Computer = @(Get-CimInstance Win32_ComputerSystem | Select-Object Manufacturer,Model)
            CPU = @(Get-CimInstance Win32_Processor | Select-Object Name,NumberOfCores,NumberOfLogicalProcessors,MaxClockSpeed)
            RAM = @(Get-CimInstance Win32_PhysicalMemory | Select-Object Capacity,ConfiguredClockSpeed)
            GPU = @(Get-CimInstance Win32_VideoController | Select-Object Name,DriverVersion)
            Disk = @(Get-CimInstance Win32_DiskDrive | Select-Object Model,Size,InterfaceType)
            BIOS = @(Get-CimInstance Win32_BIOS | Select-Object Manufacturer,SMBIOSBIOSVersion)
        }
        $report | ConvertTo-Json -Depth 4 -Compress
        """;

    public static async Task<IReadOnlyList<HardwareEntry>> ReadInventoryAsync(CancellationToken token)
    {
        string exe = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var output = await ReadCommandAsync(exe, ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", InventoryScript], TimeSpan.FromSeconds(20), token);
        if (string.IsNullOrWhiteSpace(output)) return [];
        using var doc = JsonDocument.Parse(output);
        var result = new List<HardwareEntry>();
        var data = doc.RootElement;
        foreach (var item in Array(data, "Computer")) result.Add(new("System model", Join(Text(item,"Manufacturer"), Text(item,"Model"))));
        foreach (var item in Array(data, "CPU")) result.Add(new("Processor", Join(Text(item,"Name"), $"{Text(item,"NumberOfCores")} cores / {Text(item,"NumberOfLogicalProcessors")} threads", $"{Text(item,"MaxClockSpeed")} MHz reported max")));
        foreach (var item in Array(data, "RAM")) result.Add(new("Memory module", Join(Bytes(item,"Capacity"), $"{Text(item,"ConfiguredClockSpeed")} MHz reported")));
        foreach (var item in Array(data, "GPU")) result.Add(new("Display adapter", Join(Text(item,"Name"), $"Driver {Text(item,"DriverVersion")}")));
        foreach (var item in Array(data, "Disk")) result.Add(new("Disk model", Join(Text(item,"Model"), Bytes(item,"Size"), Text(item,"InterfaceType"))));
        foreach (var item in Array(data, "BIOS")) result.Add(new("BIOS", Join(Text(item,"Manufacturer"), Text(item,"SMBIOSBIOSVersion"))));
        return result;
    }

    public static async Task<IReadOnlyList<GpuReading>> ReadNvidiaAsync(CancellationToken token)
    {
        // Do not search PATH or the working directory. Only known protected driver installation locations.
        string[] candidates =
        [
            Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NVIDIA Corporation", "NVSMI", "nvidia-smi.exe")
        ];
        string? exe = candidates.FirstOrDefault(File.Exists);
        if (exe is null) return [];
        var output = await ReadCommandAsync(exe, ["--query-gpu=utilization.gpu,temperature.gpu,memory.used,memory.total,driver_version,name", "--format=csv,noheader,nounits"], TimeSpan.FromSeconds(8), token);
        return ParseNvidia(output);
    }

    public static IReadOnlyList<GpuReading> ParseNvidia(string? output)
    {
        var result = new List<GpuReading>();
        foreach (var line in (output ?? "").Split(['\r','\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = line.Split(',');
            if (pieces.Length < 6) continue;
            string name = string.Join(",", pieces.Skip(5)).Trim().Trim('"');
            if (name.Length == 0 || !name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) && !name.Contains("GeForce", StringComparison.OrdinalIgnoreCase) && !name.Contains("Quadro", StringComparison.OrdinalIgnoreCase) && !name.Contains("Tesla", StringComparison.OrdinalIgnoreCase)) continue;
            result.Add(new(name, Number(pieces[0],0,100), Number(pieces[1],-30,150), Number(pieces[2],0,10000000), Number(pieces[3],1,10000000), pieces[4].Trim()));
        }
        return result;
    }
    private static double? Number(string input, double min, double max) => double.TryParse(input.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) && v >= min && v <= max ? v : null;
    private static IEnumerable<JsonElement> Array(JsonElement root, string key) => root.TryGetProperty(key, out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object) : [];
    private static string Text(JsonElement item, string key) => item.TryGetProperty(key, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString().Trim() : "Unknown";
    private static string Bytes(JsonElement item, string key) => long.TryParse(Text(item,key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= 0 ? CleanupService.FormatBytes(n) : "Unknown capacity";
    private static string Join(params string[] values) => string.Join(" • ", values.Where(x => !string.IsNullOrWhiteSpace(x)));

    private static async Task<string?> ReadCommandAsync(string exe, string[] arguments, TimeSpan timeout, CancellationToken token)
    {
        if (!File.Exists(exe)) return null;
        var info = new ProcessStartInfo(exe)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8,
            WorkingDirectory = Environment.SystemDirectory
        };
        foreach (var arg in arguments) info.ArgumentList.Add(arg);
        using var process = new Process { StartInfo = info };
        if (!process.Start()) return null;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        try
        {
            Task<string> stdout = process.StandardOutput.ReadToEndAsync(deadline.Token);
            Task<string> stderr = process.StandardError.ReadToEndAsync(deadline.Token);
            await process.WaitForExitAsync(deadline.Token);
            string value = await stdout;
            _ = await stderr;
            return process.ExitCode == 0 && value.Length <= 256000 ? value : null;
        }
        catch (OperationCanceledException)
        {
            // Only terminate the specific child started for this read, never user applications.
            try { if (!process.HasExited) process.Kill(); } catch { }
            token.ThrowIfCancellationRequested();
            return null;
        }
    }
}
