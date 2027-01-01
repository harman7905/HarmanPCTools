using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using HarmanPCTools.Models;

namespace HarmanPCTools.Services;

public sealed record ProcessReading(string Name, int Id, double? CpuPercent, double MemoryMb)
{
    public string CpuDisplay => CpuPercent is double value ? $"{value:0.0}%" : "—";
    public string MemoryDisplay => $"{MemoryMb:0.0} MB";
}
public sealed record DriveReading(string Name, string Format, double FreeGb, double TotalGb)
{
    public double UsedPercent => TotalGb <= 0 ? 0 : Math.Clamp(100 * (1 - FreeGb / TotalGb), 0, 100);
    public string SpaceDisplay => $"{FreeGb:0.0} GB free of {TotalGb:0.0} GB";
}
public sealed record PerformanceReading(SystemSnapshot System, DateTimeOffset SampledAt,
    double? DownloadBytesPerSecond, double? UploadBytesPerSecond, string PowerStatus,
    IReadOnlyList<ProcessReading> Processes, IReadOnlyList<DriveReading> Drives);

/// <summary>Read-only Windows telemetry. One consumer must sample sequentially.</summary>
public sealed class PerformanceMonitorService
{
    private readonly SystemMetricsService _system = new();
    private Dictionary<int, (long Start, double CpuMs)> _previousProcesses = new();
    private Dictionary<string, (long Received, long Sent)> _previousAdapters = new();
    private long _lastProcessTimestamp;
    private long _lastNetworkTimestamp;

    public static double? Rate(long previous, long current, double seconds) =>
        previous < 0 || current < previous || seconds <= 0 || !double.IsFinite(seconds)
            ? null : (current - (double)previous) / seconds;

    public static double? ProcessCpu(double previousMs, double currentMs, double seconds, int cores)
    {
        if (!double.IsFinite(previousMs) || !double.IsFinite(currentMs) || !double.IsFinite(seconds) ||
            previousMs < 0 || currentMs < previousMs || seconds <= 0 || cores <= 0) return null;
        return Math.Clamp((currentMs - previousMs) / (seconds * 1000 * cores) * 100, 0, 100);
    }

    public PerformanceReading Sample()
    {
        var snapshot = _system.GetSnapshot();
        var processes = ReadProcesses();
        var network = ReadNetwork();
        return new(snapshot, DateTimeOffset.Now, network.Download, network.Upload, DescribePower(),
            processes, ReadDrives());
    }

    private IReadOnlyList<ProcessReading> ReadProcesses()
    {
        long timestamp = Stopwatch.GetTimestamp();
        double seconds = _lastProcessTimestamp == 0 ? 0 : Stopwatch.GetElapsedTime(_lastProcessTimestamp, timestamp).TotalSeconds;
        var previous = _previousProcesses;
        var current = new Dictionary<int, (long Start, double CpuMs)>();
        var result = new List<ProcessReading>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    int id = process.Id;
                    var name = process.ProcessName;
                    var memory = process.WorkingSet64 / 1048576d;
                    double? cpu = null;
                    try
                    {
                        var start = process.StartTime.ToUniversalTime().Ticks;
                        var total = process.TotalProcessorTime.TotalMilliseconds;
                        if (previous.TryGetValue(id, out var old) && old.Start == start)
                            cpu = ProcessCpu(old.CpuMs, total, seconds, Environment.ProcessorCount);
                        current[id] = (start, total);
                    }
                    catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException) { }
                    result.Add(new(name, id, cpu, memory));
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException) { }
            }
        }
        _lastProcessTimestamp = timestamp;
        _previousProcesses = current;
        return result;
    }

    private (double? Download, double? Upload) ReadNetwork()
    {
        long timestamp = Stopwatch.GetTimestamp();
        double seconds = _lastNetworkTimestamp == 0 ? 0 : Stopwatch.GetElapsedTime(_lastNetworkTimestamp, timestamp).TotalSeconds;
        var current = new Dictionary<string, (long Received, long Sent)>();
        double received = 0, sent = 0;
        int comparable = 0;
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            try
            {
                // Exclude loopback and tunnels. Virtual Ethernet adapters may still be counted.
                if (adapter.OperationalStatus != OperationalStatus.Up ||
                    adapter.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                var stats = adapter.GetIPStatistics();
                current[adapter.Id] = (stats.BytesReceived, stats.BytesSent);
                if (_previousAdapters.TryGetValue(adapter.Id, out var old) &&
                    Rate(old.Received, stats.BytesReceived, seconds) is double rx &&
                    Rate(old.Sent, stats.BytesSent, seconds) is double tx)
                {
                    received += rx;
                    sent += tx;
                    comparable++;
                }
            }
            catch (Exception ex) when (ex is NetworkInformationException or InvalidOperationException or NotSupportedException) { }
        }
        _previousAdapters = current;
        _lastNetworkTimestamp = timestamp;
        return comparable == 0 ? (null, null) : (received, sent);
    }

    private static IReadOnlyList<DriveReading> ReadDrives()
    {
        var drives = new List<DriveReading>();
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                drives.Add(new(drive.Name, drive.DriveFormat, drive.AvailableFreeSpace / 1073741824d, drive.TotalSize / 1073741824d));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return drives;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus
    {
        public byte AcLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public uint BatteryLifeTime, BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out PowerStatus status);

    private static string DescribePower()
    {
        if (!GetSystemPowerStatus(out var status)) return "Power status unavailable";
        if (status.BatteryFlag != 255 && (status.BatteryFlag & 128) != 0) return "AC powered • no battery detected";
        var percent = status.BatteryLifePercent <= 100 ? $"{status.BatteryLifePercent}%" : "Battery level unavailable";
        var ac = status.AcLineStatus switch { 0 => "On battery", 1 => "Plugged in", _ => "Power source unknown" };
        return $"{percent} • {ac}";
    }

    public static string FormatRate(double? bytesPerSecond) => bytesPerSecond switch
    {
        null => "—",
        >= 1048576 => $"{bytesPerSecond.Value / 1048576:0.00} MB/s",
        _ => $"{bytesPerSecond.Value / 1024:0.0} KB/s"
    };

    // Deliberately excludes username, hostname, IP/MAC addresses, process names and serial numbers.
    public static string CreateReport(PerformanceReading reading)
    {
        var s = reading.System;
        var lines = new List<string>
        {
            "Harman PC Toolkit — Performance report",
            $"Sample time: {reading.SampledAt:yyyy-MM-dd HH:mm:ss zzz}",
            $"Windows: {s.WindowsVersion}",
            $"Logical processors: {s.ProcessorCount}",
            $"CPU utilization: {s.CpuUsage:0}%",
            s.TotalMemoryGb > 0 ? $"Memory: {s.MemoryUsage:0}% used • {s.FreeMemoryGb:0.0} GB available of {s.TotalMemoryGb:0.0} GB" : "Memory: unavailable",
            $"Graphics: {s.GpuName}",
            $"Power: {reading.PowerStatus}",
            $"Network receive: {FormatRate(reading.DownloadBytesPerSecond)}",
            $"Network send: {FormatRate(reading.UploadBytesPerSecond)}",
            $"Accessible processes: {reading.Processes.Count}",
            $"Uptime: {s.Uptime}",
            "Fixed local volumes:"
        };
        if (reading.Drives.Count == 0) lines.Add("No accessible fixed local volumes.");
        foreach (var drive in reading.Drives) lines.Add($"{drive.Name} {drive.Format}: {drive.SpaceDisplay}");
        lines.Add("Point-in-time observations, not hardware health certification. No diagnostic data was uploaded.");
        return string.Join(Environment.NewLine, lines);
    }
}
