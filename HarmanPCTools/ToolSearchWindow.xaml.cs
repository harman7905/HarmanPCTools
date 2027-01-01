using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace HarmanPCTools;

public partial class ToolSearchWindow : Window
{
    public sealed record ToolEntry(string Page, string Title, string Description);
    private static readonly ToolEntry[] Entries =
    [
        new("Home", "Overview", "Dashboard, activity and favorites"),
        new("Performance", "Performance monitor", "Live CPU, RAM, network, battery, disks and processes"),
        new("Hardware", "Hardware studio", "GPU temperature, NVIDIA VRAM, driver, CPU, memory, motherboard BIOS and disks"),
        new("Benchmarks", "Benchmark lab", "CPU SHA-256 and memory copy throughput"),
        new("GameProfiles", "Gaming profiles", "Custom game launcher, manual playtime, session history and widget"),
        new("StorageLab", "Storage lab", "Folder analysis, biggest files, exact duplicate content and file type breakdown"),
        new("Apps", "Application inventory", "Installed applications, vendor, version, app management"),
        new("Gaming", "Gaming center", "Game shortcuts, session timer, Steam, Epic, OBS"),
        new("System", "System information", "Windows, CPU, graphics, machine specs and system report"),
        new("Cleanup", "Cleanup center", "Temporary files, recycle bin and storage shortcuts"),
        new("Organizer", "Downloads organizer", "Organize downloads and discover large files"),
        new("Tools", "Windows tools", "Task Manager, Device Manager, PowerShell, ping, DNS and updates"),
        new("Startup", "Startup manager", "Inspect applications that launch with Windows"),
        new("Customize", "Personalization", "Themes and appearance"),
        new("Fun", "Fun zone", "Entertainment and small utilities"),
        new("Settings", "Settings", "App preferences, startup and official updates"),
        new("About", "About Harman PC Toolkit", "Version, design and project information")
    ];

    public string? SelectedPage { get; private set; }

    public ToolSearchWindow()
    {
        InitializeComponent();
        RefreshResults();
        Loaded += (_, _) => QueryText.Focus();
    }

    private void Query_Changed(object sender, TextChangedEventArgs e)
    {
        if (Results is not null && ResultHint is not null) RefreshResults();
    }

    private void RefreshResults()
    {
        var terms = QueryText.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var matches = Entries.Where(entry => terms.All(term =>
            (entry.Title + " " + entry.Description + " " + entry.Page).Contains(term, StringComparison.OrdinalIgnoreCase))).ToArray();
        Results.ItemsSource = matches;
        Results.SelectedIndex = matches.Length > 0 ? 0 : -1;
        ResultHint.Text = matches.Length == 0 ? "No matching pages. Try another search." : "Enter to open • Esc to close";
    }

    private void OpenSelected()
    {
        if (Results.SelectedItem is not ToolEntry entry) return;
        SelectedPage = entry.Page;
        DialogResult = true;
    }

    private void Open_Click(object sender, RoutedEventArgs e) => OpenSelected();
    private void Result_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(Results, e.OriginalSource as DependencyObject) is ListBoxItem)
            OpenSelected();
    }

    private void Search_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Close(); }
        else if (e.Key == Key.Enter) { e.Handled = true; OpenSelected(); }
        else if (QueryText.IsKeyboardFocusWithin && (e.Key == Key.Down || e.Key == Key.Up) && Results.Items.Count > 0)
        {
            Results.SelectedIndex = Math.Clamp(Results.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, Results.Items.Count - 1);
            Results.ScrollIntoView(Results.SelectedItem);
            e.Handled = true;
        }
    }
}
