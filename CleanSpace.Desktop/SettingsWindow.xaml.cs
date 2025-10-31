using System.Windows;
using CleanSpace.Core.Services;

namespace CleanSpace.Desktop;

public partial class SettingsWindow : Window
{
    private readonly ConfigurationService _configService;

    public SettingsWindow(ConfigurationService configService)
    {
        InitializeComponent();

        _configService = configService;
        LoadSettings();
    }

    private void LoadSettings()
    {
        ApiKeyBox.Text = _configService.GetGeminiApiKey();

        var dbPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CleanSpace",
            "operations.db"
        );
        DbPathText.Text = dbPath;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _configService.SetGeminiApiKey(ApiKeyBox.Text);

        MessageBox.Show("Settings saved successfully!", "Success",
            MessageBoxButton.OK, MessageBoxImage.Information);

        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
