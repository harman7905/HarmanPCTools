using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HarmanPCTools.Services;
using HarmanPCTools.Pages;

namespace HarmanPCTools;

public partial class MainWindow : Window
{
    private Button? _activeButton;

    public MainWindow()
    {
        InitializeComponent();
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        var startPage = AppSettingsService.Current.OpenLastPageOnStartup
            ? AppSettingsService.Current.LastOpenedPage
            : "Home";
        var button = FindNavButton(startPage);
        NavigateTo(startPage, button);
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string tag)
            NavigateTo(tag, button);
    }

    public void NavigateTo(string tag)
    {
        Button? button = FindNavButton(tag);
        NavigateTo(tag, button);
    }

    public void NavigateTo(string tag, Button? button)
    {
        button ??= FindNavButton(tag);
        if (button is null) { tag = "Home"; button = HomeNav; }
        SetActive(button);
        PageNameText.Text = tag == "Home" ? "Overview" : tag;

        AppSettingsService.SetLastOpenedPage(tag);

        PageHost.Content = tag switch
        {
            "Home" => new HomePage(),
            "Performance" => new PerformancePage(),
            "Gaming" => new GamingPage(),
            "System" => new SystemPage(),
            "Cleanup" => new CleanupPage(),
            "Organizer" => new OrganizerPage(),
            "Tools" => new ToolsPage(),
            "Startup" => new StartupPage(),
            "Customize" => new CustomizePage(),
            "Fun" => new FunPage(),
            "Settings" => new SettingsPage(),
            "About" => new AboutPage(),
            _ => new HomePage()
        };
    }

    private Button? FindNavButton(string tag) => tag switch
    {
        "Home" => HomeNav,
        "Performance" => PerformanceNav,
        "Gaming" => GamingNav,
        "System" => SystemNav,
        "Cleanup" => CleanupNav,
        "Organizer" => OrganizerNav,
        "Tools" => ToolsNav,
        "Startup" => StartupNav,
        "Customize" => CustomizeNav,
        "Fun" => FunNav,
        "Settings" => SettingsNav,
        "About" => AboutNav,
        _ => null
    };

    private void Search_Click(object sender, RoutedEventArgs e) => OpenSearch();

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            OpenSearch();
        }
    }

    private void OpenSearch()
    {
        var search = new ToolSearchWindow { Owner = this };
        if (search.ShowDialog() == true && search.SelectedPage is { } page)
            NavigateTo(page);
    }

    private void SetActive(Button button)
    {
        if (_activeButton is not null)
            _activeButton.Style = (Style)FindResource("NavButton");

        button.Style = (Style)FindResource("NavButtonActive");
        _activeButton = button;
    }
}
