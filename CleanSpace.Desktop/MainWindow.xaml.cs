using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CleanSpace.Core.Models;
using CleanSpace.Core.Services;
using Microsoft.Extensions.Logging;

namespace CleanSpace.Desktop;

public partial class MainWindow : Window
{
    private readonly CleanSpaceService _cleanSpaceService;
    private readonly ConfigurationService _configService;
    private readonly ILogger<MainWindow>? _logger;
    private Plan? _currentPlan;
    private GeminiPlannerService? _geminiService;

    public MainWindow(
        CleanSpaceService cleanSpaceService,
        ConfigurationService configService,
        ILogger<MainWindow>? logger = null)
    {
        InitializeComponent();

        _cleanSpaceService = cleanSpaceService;
        _configService = configService;
        _logger = logger;

        LoadSessionHistory();
        InitializeGeminiService();
    }

    private void InitializeGeminiService()
    {
        var apiKey = _configService.GetGeminiApiKey();
        if (!string.IsNullOrEmpty(apiKey))
        {
            _geminiService = new GeminiPlannerService(apiKey, _logger as ILogger<GeminiPlannerService>);
            UpdateStatus("Connected to Gemini AI", Colors.Green);
        }
        else
        {
            UpdateStatus("Gemini API key not configured", Colors.Orange);
        }
    }

    private async void LoadSessionHistory()
    {
        try
        {
            var sessions = await _cleanSpaceService.GetSessionHistoryAsync();
            SessionHistoryList.ItemsSource = sessions.Take(10).Select(s => new
            {
                Display = $"{s.ExecutedAt:yyyy-MM-dd HH:mm} - {s.SuccessfulOperations} files",
                Session = s
            });
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Failed to load session history");
        }
    }

    private async void SendMessage_Click(object sender, RoutedEventArgs e)
    {
        await ProcessUserInput();
    }

    private async void UserInputBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            await ProcessUserInput();
        }
    }

    private async Task ProcessUserInput()
    {
        var userInput = UserInputBox.Text.Trim();
        if (string.IsNullOrEmpty(userInput)) return;

        // Add user message to chat
        AddChatMessage(userInput, isUser: true);
        UserInputBox.Clear();

        UpdateStatus("Processing...", Colors.Orange);

        try
        {
            // Determine base path from user input or default
            var basePath = DetermineBasePath(userInput);

            if (_geminiService == null)
            {
                AddChatMessage("⚠️ Gemini API not configured. Please add your API key in Settings.", isUser: false);
                UpdateStatus("Configuration required", Colors.Red);
                return;
            }

            // Generate plan using Gemini
            var geminiResult = await _geminiService.GeneratePlanAsync(
                userInput,
                basePath,
                new PlanningContext()
            );

            if (!geminiResult.Success || geminiResult.Plan == null)
            {
                AddChatMessage($"❌ Failed to generate plan: {geminiResult.ErrorMessage}", isUser: false);
                UpdateStatus("Error", Colors.Red);
                return;
            }

            // Process plan (validate and scan)
            var processingResult = await _cleanSpaceService.ProcessPlanAsync(geminiResult.Plan);

            if (!processingResult.Success)
            {
                var errorMsg = string.Join("\n", processingResult.Errors);
                AddChatMessage($"❌ Plan validation failed:\n{errorMsg}", isUser: false);
                UpdateStatus("Validation failed", Colors.Red);
                return;
            }

            // Show success and preview
            _currentPlan = processingResult.Plan;
            AddChatMessage($"✅ Plan ready! Found {processingResult.FilesFound} files to organize " +
                          $"({FormatBytes(processingResult.TotalSizeBytes)}). " +
                          $"Safety Score: {processingResult.Plan.SafetyScore}/100", isUser: false);

            ShowPreview(processingResult);
            UpdateStatus("Ready to execute", Colors.Green);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error processing user input");
            AddChatMessage($"❌ Error: {ex.Message}", isUser: false);
            UpdateStatus("Error", Colors.Red);
        }
    }

    private string DetermineBasePath(string userInput)
    {
        var input = userInput.ToLowerInvariant();

        if (input.Contains("desktop"))
            return Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

        if (input.Contains("download"))
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

        if (input.Contains("document"))
            return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

        if (input.Contains("picture") || input.Contains("photo"))
            return Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

        // Default to Desktop
        return Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
    }

    private void AddChatMessage(string message, bool isUser)
    {
        var border = new Border
        {
            Background = isUser
                ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E3F2FD"))
                : new SolidColorBrush(Colors.White),
            Padding = new Thickness(15),
            CornerRadius = new CornerRadius(8),
            Margin = new Thickness(0, 0, 0, 15),
            HorizontalAlignment = isUser ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            MaxWidth = 600
        };

        var textBlock = new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 14,
            Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#212121"))
        };

        border.Child = textBlock;
        ChatPanel.Children.Add(border);

        ChatScrollViewer.ScrollToBottom();
    }

    private void ShowPreview(PlanProcessingResult result)
    {
        PreviewContent.Children.Clear();

        // Safety Score
        var scoreColor = result.Plan.SafetyScore >= 80 ? Colors.Green :
                        result.Plan.SafetyScore >= 60 ? Colors.Orange : Colors.Red;

        var scorePanel = new StackPanel { Margin = new Thickness(0, 0, 0, 20) };
        scorePanel.Children.Add(new TextBlock
        {
            Text = $"Safety Score: {result.Plan.SafetyScore}/100",
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(scoreColor)
        });

        PreviewContent.Children.Add(scorePanel);

        // File List Summary
        PreviewContent.Children.Add(new TextBlock
        {
            Text = $"Files to organize: {result.FilesFound}",
            FontSize = 14,
            Margin = new Thickness(0, 0, 0, 10)
        });

        PreviewContent.Children.Add(new TextBlock
        {
            Text = $"Total size: {FormatBytes(result.TotalSizeBytes)}",
            FontSize = 14,
            Margin = new Thickness(0, 0, 0, 20)
        });

        // Show first 20 files
        var fileList = new ListView
        {
            ItemsSource = result.Plan.Files.Take(20).Select(f => new
            {
                Icon = GetFileIcon(f.Extension),
                FileName = f.FileName,
                Size = FormatBytes(f.SizeBytes),
                Destination = Path.GetDirectoryName(f.DestinationPath)
            }),
            Height = 300
        };

        PreviewContent.Children.Add(fileList);

        PreviewPanel.Visibility = Visibility.Visible;
    }

    private void ClosePreview_Click(object sender, RoutedEventArgs e)
    {
        PreviewPanel.Visibility = Visibility.Collapsed;
    }

    private async void ExecuteDryRun_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPlan == null) return;

        try
        {
            UpdateStatus("Running dry-run...", Colors.Orange);

            var result = await _cleanSpaceService.ExecutePlanAsync(_currentPlan, dryRun: true);

            AddChatMessage($"✅ Dry-run completed! {result.SuccessfulOperations}/{result.TotalFiles} operations would succeed.", isUser: false);

            if (result.Errors.Any())
            {
                AddChatMessage($"⚠️ {result.Errors.Count} potential issues:\n{string.Join("\n", result.Errors.Take(5))}", isUser: false);
            }

            UpdateStatus("Dry-run completed", Colors.Green);
            ClosePreview_Click(sender, e);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Dry-run failed");
            AddChatMessage($"❌ Dry-run failed: {ex.Message}", isUser: false);
            UpdateStatus("Error", Colors.Red);
        }
    }

    private async void ExecuteActive_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPlan == null) return;

        var confirmation = MessageBox.Show(
            $"Are you sure you want to organize {_currentPlan.Files.Count} files?\n\nThis will move files to their new locations.",
            "Confirm Execution",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning
        );

        if (confirmation != MessageBoxResult.Yes) return;

        try
        {
            UpdateStatus("Executing...", Colors.Orange);

            var result = await _cleanSpaceService.ExecutePlanAsync(_currentPlan, dryRun: false);

            AddChatMessage($"✅ Execution completed! {result.SuccessfulOperations}/{result.TotalFiles} files organized successfully.", isUser: false);

            if (result.FailedOperations > 0)
            {
                AddChatMessage($"⚠️ {result.FailedOperations} operations failed.", isUser: false);
            }

            UpdateStatus("Execution completed", Colors.Green);
            ClosePreview_Click(sender, e);
            LoadSessionHistory();
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Execution failed");
            AddChatMessage($"❌ Execution failed: {ex.Message}", isUser: false);
            UpdateStatus("Error", Colors.Red);
        }
    }

    private void OrganizeDesktop_Click(object sender, RoutedEventArgs e)
    {
        UserInputBox.Text = "Organize my Desktop by file type";
        SendMessage_Click(sender, e);
    }

    private void OrganizeDownloads_Click(object sender, RoutedEventArgs e)
    {
        UserInputBox.Text = "Organize my Downloads folder";
        SendMessage_Click(sender, e);
    }

    private void OrganizeDocuments_Click(object sender, RoutedEventArgs e)
    {
        UserInputBox.Text = "Organize my Documents by date";
        SendMessage_Click(sender, e);
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var settingsWindow = new SettingsWindow(_configService);
        if (settingsWindow.ShowDialog() == true)
        {
            InitializeGeminiService();
        }
    }

    private void SessionHistoryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Handle session selection for rollback
    }

    private void UpdateStatus(string message, Color color)
    {
        StatusText.Text = message;
        StatusIndicator.Fill = new SolidColorBrush(color);
    }

    private string FormatBytes(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len = len / 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }

    private string GetFileIcon(string extension)
    {
        return extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" or ".png" or ".gif" => "🖼️",
            ".pdf" => "📄",
            ".doc" or ".docx" => "📝",
            ".xls" or ".xlsx" => "📊",
            ".mp4" or ".avi" or ".mkv" => "🎬",
            ".mp3" or ".wav" => "🎵",
            ".zip" or ".rar" => "📦",
            _ => "📄"
        };
    }
}
