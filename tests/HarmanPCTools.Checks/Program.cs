using System.Windows;
using HarmanPCTools;
using HarmanPCTools.Models;
using HarmanPCTools.Pages;
using HarmanPCTools.Services;

internal static class Program
{
    private static int _passed;
    private static void Check(bool result, string name)
    {
        if (!result) throw new InvalidOperationException($"FAIL {name}");
        Console.WriteLine($"PASS {name}");
        _passed++;
    }

    [STAThread]
    public static void Main()
    {
        Check(PerformanceMonitorService.Rate(100, 300, 2) == 100, "Network counter rate");
        Check(PerformanceMonitorService.Rate(300, 100, 2) is null, "Counter reset unavailable");
        Check(PerformanceMonitorService.Rate(100, 300, 0) is null, "Initial interval unavailable");
        Check(PerformanceMonitorService.ProcessCpu(0, 1000, 1, 4) == 25, "CPU normalized by cores");
        Check(PerformanceMonitorService.ProcessCpu(100, 1, 1, 4) is null, "Process counter reset unavailable");
        Check(PerformanceMonitorService.ProcessCpu(0, 10000, 1, 4) == 100, "CPU bounded");
        Check(PerformanceMonitorService.FormatRate(null) == "—", "Unavailable rate distinguished from zero");
        Check(new DriveReading("C:", "NTFS", 25, 100).UsedPercent == 75, "Capacity ratio");
        var system = new SystemSnapshot(23, 50, 75, 8, 16, 25, 100, "SECRET-HOST", "Windows", 8, "1h", true, "GPU");
        var reading = new PerformanceReading(system, DateTimeOffset.Now, 1024, 0, "Plugged in",
            [new("SECRET_PROCESS", 888, 5, 100)], [new("C:", "NTFS", 25, 100)]);
        var report = PerformanceMonitorService.CreateReport(reading);
        Check(!report.Contains("SECRET-HOST") && !report.Contains("SECRET_PROCESS"), "Private identifiers omitted from report");
        Check(report.Contains("25.0 GB free") || report.Contains("25,0 GB free"), "Report includes drive capacity");
        var app = new Application();
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        { Source = new Uri("pack://application:,,,/HarmanPCTools;component/Styles.xaml", UriKind.Absolute) });
        ThemeService.ApplyTheme(ThemeService.Themes[0], save: false);
        Check(ThemeService.Current.Name == "Titanium", "New default theme");
        var home = new HomePage();
        var performance = new PerformancePage();
        var search = new ToolSearchWindow();
        Check(home.FindName("CpuText") is not null, "Home XAML loads");
        Check(performance.FindName("CpuLine") is not null && performance.FindName("ProcessList") is not null, "Performance XAML loads");
        Check(search.FindName("QueryText") is not null, "Search XAML loads");
        var monitor = new PerformanceMonitorService();
        var sample = monitor.Sample();
        Check(sample.System.ProcessorCount > 0 && sample.System.CpuUsage is >= 0 and <= 100, "Windows telemetry smoke test");
        app.Shutdown();
        Console.WriteLine($"All {_passed} checks passed.");
    }
}
