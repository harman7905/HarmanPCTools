using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using HarmanPCTools.Controls;
using System.Diagnostics;
using System.IO;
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

    private static void Render(FrameworkElement page, string path)
    {
        var surface = new Border { Width = 1120, Height = 800, Background = (Brush)Application.Current.Resources["WindowSurfaceBrush"], Child = page };
        surface.Measure(new Size(1120, 800));
        surface.Arrange(new Rect(0, 0, 1120, 800));
        surface.UpdateLayout();
        var bitmap = new RenderTargetBitmap(1120, 800, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(surface);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
        Console.WriteLine($"Rendered {Path.GetFileName(path)}");
    }

    private static void Pump(TimeSpan duration)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = duration };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static bool Until(Func<bool> condition, int milliseconds)
    {
        var watch = Stopwatch.StartNew();
        while (!condition() && watch.ElapsedMilliseconds < milliseconds) Pump(TimeSpan.FromMilliseconds(100));
        return condition();
    }

    private static T? Descendant<T>(DependencyObject? root) where T : DependencyObject
    {
        if (root is null) return null;
        if (root is T found) return found;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            if (Descendant<T>(VisualTreeHelper.GetChild(root, i)) is T child) return child;
        return null;
    }

    private static void Capture(FrameworkElement surface, string path)
    {
        surface.UpdateLayout();
        int width = Math.Max(1, (int)Math.Ceiling(surface.ActualWidth));
        int height = Math.Max(1, (int)Math.Ceiling(surface.ActualHeight));
        var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        image.Render(surface);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = File.Create(path);
        encoder.Save(stream);
        Console.WriteLine($"Rendered {Path.GetFileName(path)}");
    }

    [STAThread]
    public static void Main(string[] args)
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
        Check(StorageAnalyzerService.Category("test.MP4") == "Video", "Storage category classification");
        string temp = Directory.CreateTempSubdirectory("harman-check-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(temp, "one.txt"), "same");
            File.WriteAllText(Path.Combine(temp, "two.txt"), "same");
            File.WriteAllText(Path.Combine(temp, "different.txt"), "else");
            File.WriteAllText(Path.Combine(temp, "empty"), "");
            var scan = StorageAnalyzerService.Scan(temp, true, CancellationToken.None);
            Check(scan.FilesScanned == 4 && scan.TotalBytes == 12, "Storage totals reflect actual file sizes");
            Check(scan.Duplicates.Count == 1 && scan.Duplicates[0].Files.Count == 2, "Full hash matches; equal length alone does not match");
            Check(scan.Largest.Count == 4 && scan.Categories.Count == 2, "Storage ranking and category breakdown");
            Check(File.Exists(Path.Combine(temp, "one.txt")) && File.Exists(Path.Combine(temp, "two.txt")), "Duplicate scan never modifies files");
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            bool cancelled = false;
            try { StorageAnalyzerService.Scan(temp, true, cancellation.Token); } catch (OperationCanceledException) { cancelled = true; }
            Check(cancelled, "Storage cancellation");
            string executable = Path.Combine(temp, "fixture.exe");
            File.WriteAllText(executable, "fixture: never executed");
            string profilePath = Path.Combine(temp, "profiles.json");
            var profileService = new GameProfileService(profilePath);
            var id = Guid.NewGuid();
            Check(profileService.SaveProfile(new(id, "Test profile", executable, true, 0, 0)), "Game profile saves locally");
            var reloaded = new GameProfileService(profilePath);
            Check(reloaded.Profiles.Single().Name == "Test profile" && reloaded.Profiles.Single().OpenMonitor, "Game profile roundtrip");
            Check(!GameProfileService.ValidPath(Path.Combine(temp,"one.txt")), "Reject non-executable profiles");
            Check(reloaded.Remove(id) && File.Exists(executable) && reloaded.Profiles.Count == 0, "Removing profile never removes executable");
        }
        finally { Directory.Delete(temp, true); }
        var gpu = HardwareInventoryService.ParseNvidia("45, 67, 2048, 8192, 555.99, NVIDIA RTX Test").Single();
        Check(gpu.Usage == 45 && gpu.Celsius == 67 && gpu.MemoryBar == 25, "Parse supported NVIDIA readings");
        var missing = HardwareInventoryService.ParseNvidia("[N/A], [Not Supported], [N/A], [N/A], 555.99, NVIDIA RTX Test").Single();
        Check(missing.Usage is null && missing.Celsius is null && missing.TotalMiB is null, "Unavailable GPU readings not faked");
        Check(HardwareInventoryService.ParseNvidia("unexpected response").Count == 0, "Reject invalid driver output");
        var apps = new InstalledApp[] { new("Editor","1.0","Harman","Current user",100), new("Game","2","Vendor","All users",10000), new("Tool","1","Harman","All users",null) };
        Check(InstalledAppsService.Filter(apps,"harman editor",false).Single().Name == "Editor", "Application search across fields");
        Check(InstalledAppsService.Filter(apps,"",true)[0].Name == "Game", "Application size sort");
        var bench = BenchmarkService.Run(CancellationToken.None, duration: TimeSpan.FromMilliseconds(60));
        Check(bench.HashMiBPerSecond > 0 && bench.CopyMiBPerSecond > 0, "Bounded actual benchmark smoke");
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        { Source = new Uri("pack://application:,,,/HarmanPCTools;component/Styles.xaml", UriKind.Absolute) });
        ThemeService.ApplyTheme(ThemeService.Themes[0], save: false);
        Check(ThemeService.Current.Name == "Titanium", "New default theme");
        if (args.Contains("--store"))
        {
            Check(StoreEditionInfo.IsStoreBuild, "Store compilation flag");
            Check(AppSettingsService.DirectoryPath.EndsWith("HarmanPCTools.StorePreview", StringComparison.OrdinalIgnoreCase), "Unregistered Store tests use isolated data folder");
            var settingsPage = new SettingsPage();
            Check(((FrameworkElement)settingsPage.FindName("StartWithWindowsCheck")).Visibility == Visibility.Collapsed &&
                  ((FrameworkElement)settingsPage.FindName("StoreStartupButton")).Visibility == Visibility.Visible,
                  "Store startup is managed through Windows Settings");
            Check(((FrameworkElement)settingsPage.FindName("LatestReleaseButton")).Visibility == Visibility.Collapsed &&
                  ((TextBlock)settingsPage.FindName("ReleaseChannelText")).Text == "Microsoft Store",
                  "Store edition uses Store update channel");
        }

        var home = new HomePage();
        var performance = new PerformancePage();
        var search = new ToolSearchWindow();
        Check(home.FindName("CpuText") is not null, "Home XAML loads");
        Check(performance.FindName("CpuLine") is not null && performance.FindName("ProcessList") is not null, "Performance XAML loads");
        Check(search.FindName("QueryText") is not null, "Search XAML loads");
        var storage = new StorageLabPage();
        var hardware = new HardwarePage();
        var installedApps = new AppsPage();
        var profiles = new GameProfilesPage();
        var benchmark = new BenchmarkPage();
        var widget = new PerformanceWidget(() => {}, () => {});
        Check(storage.FindName("LargeList") is not null && storage.FindName("DuplicateList") is not null, "Storage Lab XAML loads");
        Check(hardware.FindName("GpuList") is not null, "Hardware Studio XAML loads");
        Check(installedApps.FindName("AppGrid") is not null, "App inventory XAML loads");
        Check(profiles.FindName("ProfilesList") is not null, "Profiles XAML loads");
        Check(benchmark.FindName("History") is not null, "Benchmark XAML loads");
        Check(widget.FindName("CpuBar") is not null, "Desktop widget XAML loads");
        // Realize populated templates; a constructor-only check missed the original crash.
        performance.ApplyReading(reading);
        Render(performance, Path.Combine(temp = Directory.CreateTempSubdirectory("harman-render-").FullName, "populated-performance.png"));
        var driveItems = (ItemsControl)performance.FindName("DriveList");
        Check(Descendant<ProgressBar>(driveItems.ItemContainerGenerator.ContainerFromIndex(0))?.Value == 75,
            "Populated drive utilization template renders read-only value");
        var processItems = (ItemsControl)performance.FindName("ProcessList");
        Check(processItems.Items.Count == 1, "Populated process template renders");
        Directory.Delete(temp, true);

        // Open the actual main window, enter Performance, wait for real samples,
        // pause/resume, and navigate away. Fail on a dispatcher exception or a closed window.
        var main = new MainWindow(false) { Width = 1360, Height = 900 };
        app.MainWindow = main;
        main.Show();
        main.NavigateTo("Performance");
        var live = (PerformancePage)((ContentControl)main.FindName("PageHost")).Content;
        Check(Until(() => live.SampleCount >= 2, 12000) && main.IsVisible, "Live Performance navigation and consecutive samples");
        ((Button)live.FindName("PauseButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(!live.SamplingActive, "Performance pause stops timer");
        ((Button)live.FindName("PauseButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(live.SamplingActive && Until(() => live.SampleCount >= 1, 8000), "Performance resumes sampling");
        main.NavigateTo("Home");
        Check(Until(() => !live.SamplingActive, 2000) && main.IsVisible, "Leaving Performance stops timer and app stays open");
        main.NavigateTo("Performance");
        var reopened = (PerformancePage)((ContentControl)main.FindName("PageHost")).Content;
        Check(Until(() => reopened.SampleCount >= 1, 8000) && main.IsVisible, "Performance reopens without crashing");
        main.NavigateTo("Home");
        var dashboard = (HomePage)((ContentControl)main.FindName("PageHost")).Content;
        Check(dashboard.FindName("CpuBar") is MetricRing, "New dashboard circular meters load");
        if (args.Length >= 2 && args[0] == "--screenshots")
        {
            Directory.CreateDirectory(args[1]);
            // Synthetic dashboard data; no machine identifiers captured.
            var preview = system with { MachineName = "WORKSTATION", WindowsVersion = "Windows 11", GpuName = "NVIDIA RTX — example adapter" };
            foreach (int cpu in new[] { 16,23,15,21,24,38,48,29,27,44,35,32,52,44,31,25,24,36,52,44,29,22,35,22,23,33,37,29,31,23 })
                dashboard.ApplySnapshot(preview with { CpuUsage = cpu });
            ((TextBlock)dashboard.FindName("TrendStatus")).Text = "Design preview • synthetic readings";
            Capture((FrameworkElement)main.FindName("ShellRoot"), Path.Combine(args[1], "titanium-dashboard.png"));
            // Use an offscreen Performance view with populated fixtures.
            var previewSample = reading with { System = preview, Processes = [new("Example application", 889, 18, 240),new("Example service", 90, 3, 128)] };
            var previewPerformance = new PerformancePage();
            for (int i = 0; i < 12; i++) previewPerformance.ApplyReading(previewSample with { System = preview with { CpuUsage = 12 + (i * 13 % 55), MemoryUsage = 46 + i % 6 } });
            ((TextBlock)previewPerformance.FindName("StatusText")).Text = "Design preview • synthetic readings";
            Render(previewPerformance, Path.Combine(args[1], "performance-preview.png"));

            // Preview fixtures are exclusively synthetic and explicitly identified.
            ((TextBlock)hardware.FindName("GpuStatus")).Text = "Design preview • synthetic sensor values";
            ((ItemsControl)hardware.FindName("GpuList")).ItemsSource = new[] {gpu with { Name = "NVIDIA RTX — example adapter" }};
            ((TextBlock)hardware.FindName("InventoryStatus")).Text = "Example component inventory";
            ((ItemsControl)hardware.FindName("InventoryList")).ItemsSource = new HardwareEntry[] {new("Processor","Example 8-core CPU • 16 logical processors"),new("Memory module","16 GB • 4800 MHz"),new("Display adapter","Example adapter"),new("Disk model","1 TB SSD")};
            ((TextBlock)benchmark.FindName("BenchmarkStatus")).Text = "Design preview • synthetic result";
            ((TextBlock)benchmark.FindName("HashText")).Text = "1,850 MiB/s";
            ((TextBlock)benchmark.FindName("CopyText")).Text = "12,400 MiB/s";
            ((TextBlock)storage.FindName("ScanStatus")).Text = "Design preview • synthetic file distribution";
            ((TextBlock)storage.FindName("TotalText")).Text = "36.8 GB";
            ((TextBlock)storage.FindName("CountText")).Text = "3,214";
            ((TextBlock)storage.FindName("DuplicateText")).Text = "12";
            ((ItemsControl)storage.FindName("CategoryList")).ItemsSource = new StorageCategory[] {new("Video",18000000000,46),new("Programs",11000000000,28),new("Archives",5500000000,14),new("Documents",4500000000,12)};
            Render(hardware, Path.Combine(args[1], "hardware-preview.png"));
            Render(storage, Path.Combine(args[1], "storage-preview.png"));
            Render(benchmark, Path.Combine(args[1], "benchmark-preview.png"));
        }
        main.Close();
        widget.Close();
        var monitor = new PerformanceMonitorService();
        var sample = monitor.Sample();
        Check(sample.System.ProcessorCount > 0 && sample.System.CpuUsage is >= 0 and <= 100, "Windows telemetry smoke test");
        app.Shutdown();
        Console.WriteLine($"All {_passed} checks passed.");
    }
}
