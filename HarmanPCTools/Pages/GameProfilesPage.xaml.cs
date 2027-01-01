using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using HarmanPCTools.Services;

namespace HarmanPCTools.Pages;

public partial class GameProfilesPage : UserControl
{
    // Retain the manually tracked session when navigating to another page.
    internal static GameProfileService Profiles { get; } = new();
    private readonly DispatcherTimer _timer;
    private Guid _editingId = Guid.NewGuid();
    public GameProfilesPage()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => UpdateTimer();
        Loaded += (_, _) => { Refresh(); _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();
    }
    private void Refresh()
    {
        ProfilesList.ItemsSource = Profiles.Profiles.OrderBy(p => p.Name).ToArray();
        if (Profiles.LoadFailed) ProfileStatus.Text = "Saved profile data could not be read; it will not be overwritten.";
        UpdateTimer();
    }
    private void UpdateTimer()
    {
        var elapsed = Profiles.Elapsed;
        TimerText.Text = $"{(long)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        ActiveName.Text = Profiles.ActiveId is Guid id ? Profiles.Profiles.FirstOrDefault(p => p.Id == id)?.Name ?? "Active session" : "No active session";
        StopButton.IsEnabled = Profiles.ActiveId is not null;
    }
    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Select a game executable you trust", Filter = "Applications (*.exe)|*.exe", CheckFileExists = true, Multiselect = false };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        if (!GameProfileService.ValidPath(dialog.FileName)) { ProfileStatus.Text = "Choose an accessible local .exe file, not a link."; return; }
        PathText.Text = dialog.FileName;
        if (string.IsNullOrWhiteSpace(NameText.Text)) NameText.Text = System.IO.Path.GetFileNameWithoutExtension(dialog.FileName);
    }
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        bool saved = Profiles.SaveProfile(new(_editingId, NameText.Text, PathText.Text, WidgetCheck.IsChecked == true, 0, 0));
        ProfileStatus.Text = saved ? "Profile saved." : "Could not save. Check the name, executable and active session.";
        if (saved) Refresh();
    }
    private void New_Click(object sender, RoutedEventArgs e) { _editingId = Guid.NewGuid(); NameText.Clear(); PathText.Clear(); WidgetCheck.IsChecked = false; ProfileStatus.Text = ""; }
    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (ProfilesList.SelectedItem is not GameProfile profile) return;
        _editingId = profile.Id; NameText.Text = profile.Name; PathText.Text = profile.Path; WidgetCheck.IsChecked = profile.OpenMonitor;
    }
    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (ProfilesList.SelectedItem is not GameProfile profile) return;
        if (MessageBox.Show($"Remove the local launch profile for {profile.Name}? The game itself is not changed.", "Harman PC Toolkit", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        ProfileStatus.Text = Profiles.Remove(profile.Id) ? "Profile removed." : "Could not remove an active profile or save the change.";
        Refresh();
    }
    private void Launch_Click(object sender, RoutedEventArgs e)
    {
        if (ProfilesList.SelectedItem is not GameProfile profile) return;
        if (!Profiles.Start(profile.Id)) { ProfileStatus.Text = "Could not launch. Check the executable or end the existing session."; return; }
        ProfileStatus.Text = "Game launched; manual timer started.";
        if (profile.OpenMonitor && Application.Current.MainWindow is MainWindow main) main.ShowPerformanceWidget();
        UpdateTimer();
    }
    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        ProfileStatus.Text = Profiles.Stop() ? "Session saved. Your game remains running." : "Could not save the session; try ending it again.";
        Refresh();
    }
}
