namespace CleanSpace.Core.Templates;

using CleanSpace.Core.Models;

/// <summary>
/// Registry of safe, pre-vetted templates for file organization
/// All AI-generated plans must map to one of these templates
/// </summary>
public static class TemplateRegistry
{
    // Dangerous extensions that should never be organized automatically
    private static readonly string[] SystemAndExecutableExtensions = new[]
    {
        ".exe", ".dll", ".sys", ".bat", ".cmd", ".ps1", ".vbs", ".reg",
        ".msi", ".scr", ".com", ".pif", ".cpl", ".drv"
    };

    public static readonly Dictionary<string, RuleTemplate> SafeTemplates = new()
    {
        ["organize_by_extension"] = new RuleTemplate
        {
            Id = "organize_by_extension",
            Name = "Organize by File Type",
            Description = "Groups files by extension into type-specific folders",
            AllowedPatterns = new[] { "*.jpg", "*.jpeg", "*.png", "*.gif", "*.bmp", "*.svg",
                                      "*.pdf", "*.doc", "*.docx", "*.xls", "*.xlsx", "*.ppt", "*.pptx",
                                      "*.txt", "*.md", "*.csv", "*.json", "*.xml",
                                      "*.mp3", "*.mp4", "*.avi", "*.mkv", "*.wav", "*.flac",
                                      "*.zip", "*.rar", "*.7z", "*.tar", "*.gz" },
            RequiredDestinationPrefix = "{UserProfile}",
            MaxFileCount = 5000,
            AllowDelete = false,
            BlockedExtensions = SystemAndExecutableExtensions,
            RiskLevel = RiskLevel.Safe
        },

        ["organize_documents"] = new RuleTemplate
        {
            Id = "organize_documents",
            Name = "Organize Documents",
            Description = "Sorts documents into organized folder structure",
            AllowedPatterns = new[] { "*.pdf", "*.doc", "*.docx", "*.txt", "*.rtf",
                                      "*.xls", "*.xlsx", "*.ppt", "*.pptx", "*.odt" },
            RequiredDestinationPrefix = "{UserProfile}\\Documents",
            MaxFileCount = 3000,
            AllowDelete = false,
            BlockedExtensions = SystemAndExecutableExtensions,
            RiskLevel = RiskLevel.Safe
        },

        ["organize_media"] = new RuleTemplate
        {
            Id = "organize_media",
            Name = "Organize Media Files",
            Description = "Sorts photos, videos, and audio into media folders",
            AllowedPatterns = new[] { "*.jpg", "*.jpeg", "*.png", "*.gif", "*.bmp", "*.svg", "*.heic",
                                      "*.mp4", "*.avi", "*.mkv", "*.mov", "*.wmv", "*.flv",
                                      "*.mp3", "*.wav", "*.flac", "*.aac", "*.m4a", "*.ogg" },
            RequiredDestinationPrefix = "{UserProfile}",
            MaxFileCount = 10000,
            AllowDelete = false,
            BlockedExtensions = SystemAndExecutableExtensions,
            MaxTotalSizeBytes = 100L * 1024 * 1024 * 1024, // 100 GB limit
            RiskLevel = RiskLevel.Safe
        },

        ["archive_by_date"] = new RuleTemplate
        {
            Id = "archive_by_date",
            Name = "Archive Old Files by Date",
            Description = "Archives files older than specified date into year/month folders",
            AllowedPatterns = new[] { "*.*" }, // All non-blocked files
            RequiredDestinationPrefix = "{UserProfile}\\Archives",
            MaxFileCount = 10000,
            AllowDelete = false,
            MinFileAgeDays = 90, // Only files older than 3 months
            BlockedExtensions = SystemAndExecutableExtensions,
            RiskLevel = RiskLevel.Safe
        },

        ["cleanup_downloads"] = new RuleTemplate
        {
            Id = "cleanup_downloads",
            Name = "Clean Downloads Folder",
            Description = "Organizes downloads into categorized folders",
            AllowedPatterns = new[] { "*.*" },
            RequiredDestinationPrefix = "{UserProfile}\\Downloads",
            MaxFileCount = 2000,
            AllowDelete = false,
            BlockedExtensions = SystemAndExecutableExtensions,
            RiskLevel = RiskLevel.Safe
        },

        ["organize_desktop"] = new RuleTemplate
        {
            Id = "organize_desktop",
            Name = "Organize Desktop",
            Description = "Cleans desktop by organizing files into folders",
            AllowedPatterns = new[] { "*.*" },
            RequiredDestinationPrefix = "{UserProfile}\\Desktop",
            MaxFileCount = 1000,
            AllowDelete = false,
            BlockedExtensions = SystemAndExecutableExtensions,
            RiskLevel = RiskLevel.Moderate // Desktop is visible, slightly higher risk
        },

        ["archive_old_projects"] = new RuleTemplate
        {
            Id = "archive_old_projects",
            Name = "Archive Old Project Files",
            Description = "Archives old project folders to reduce clutter",
            AllowedPatterns = new[] { "*.*" },
            RequiredDestinationPrefix = "{UserProfile}\\Archives\\Projects",
            MaxFileCount = 5000,
            AllowDelete = false,
            MinFileAgeDays = 180, // Only projects older than 6 months
            BlockedExtensions = SystemAndExecutableExtensions,
            AllowCrossVolume = false,
            RiskLevel = RiskLevel.Moderate
        },

        ["deduplicate_files"] = new RuleTemplate
        {
            Id = "deduplicate_files",
            Name = "Remove Duplicate Files",
            Description = "Identifies and removes duplicate files (moves to quarantine)",
            AllowedPatterns = new[] { "*.jpg", "*.jpeg", "*.png", "*.pdf", "*.doc", "*.docx" },
            RequiredDestinationPrefix = "{UserProfile}\\CleanSpace\\Quarantine",
            MaxFileCount = 1000,
            AllowDelete = false, // Move to quarantine instead
            BlockedExtensions = SystemAndExecutableExtensions,
            RiskLevel = RiskLevel.Moderate
        }
    };

    /// <summary>
    /// Find a template that matches the given criteria
    /// </summary>
    public static RuleTemplate? FindMatchingTemplate(string templateId)
    {
        return SafeTemplates.TryGetValue(templateId, out var template) ? template : null;
    }

    /// <summary>
    /// Get all available safe templates
    /// </summary>
    public static IEnumerable<RuleTemplate> GetAllTemplates() => SafeTemplates.Values;

    /// <summary>
    /// Check if a file extension is allowed for organization
    /// </summary>
    public static bool IsExtensionSafe(string extension)
    {
        return !SystemAndExecutableExtensions.Contains(extension.ToLowerInvariant());
    }
}
