namespace CleanSpace.Core.Safety;

using CleanSpace.Core.Models;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;

/// <summary>
/// Scans directories and matches files against rules
/// Populates Plan with FileItem objects
/// </summary>
public class FileScanner
{
    private readonly PermissionChecker _permissionChecker;
    private readonly ILogger<FileScanner>? _logger;

    public FileScanner(PermissionChecker permissionChecker, ILogger<FileScanner>? logger = null)
    {
        _permissionChecker = permissionChecker;
        _logger = logger;
    }

    /// <summary>
    /// Scan base path and populate plan with matching files
    /// </summary>
    public async Task<FileScanResult> ScanAndPopulatePlanAsync(Plan plan)
    {
        _logger?.LogInformation("Scanning {BasePath} with {RuleCount} rules", plan.BasePath, plan.Rules.Count);

        var result = new FileScanResult();

        if (!Directory.Exists(plan.BasePath))
        {
            result.Errors.Add($"Base path does not exist: {plan.BasePath}");
            return result;
        }

        if (!_permissionChecker.HasReadAccess(plan.BasePath))
        {
            result.Errors.Add($"No read access to base path: {plan.BasePath}");
            return result;
        }

        var allFiles = new List<FileItem>();

        // Scan for each rule
        foreach (var rule in plan.Rules)
        {
            try
            {
                var matchedFiles = await ScanForRuleAsync(plan.BasePath, rule);
                allFiles.AddRange(matchedFiles);

                _logger?.LogDebug("Rule '{Pattern}' matched {Count} files", rule.Pattern, matchedFiles.Count);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error scanning for rule pattern {Pattern}", rule.Pattern);
                result.Errors.Add($"Failed to scan pattern '{rule.Pattern}': {ex.Message}");
            }
        }

        // Remove duplicates (same source file matched by multiple rules)
        plan.Files = allFiles
            .GroupBy(f => f.SourcePath)
            .Select(g => g.First())
            .ToList();

        result.TotalFilesFound = plan.Files.Count;
        result.TotalSizeBytes = plan.Files.Sum(f => f.SizeBytes);

        _logger?.LogInformation("Scan completed: {FileCount} files, {SizeGB:F2} GB",
            result.TotalFilesFound, result.TotalSizeBytes / (1024.0 * 1024 * 1024));

        return result;
    }

    private async Task<List<FileItem>> ScanForRuleAsync(string basePath, Rule rule)
    {
        var files = new List<FileItem>();

        // Convert glob pattern to regex
        var regex = GlobToRegex(rule.Pattern);

        // Expand destination path
        var expandedTarget = rule.Target.Replace("{UserProfile}",
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

        // Search recursively
        await Task.Run(() =>
        {
            try
            {
                var searchPattern = rule.Pattern.Contains("*") ? "*.*" : rule.Pattern;

                foreach (var filePath in Directory.EnumerateFiles(basePath, searchPattern, SearchOption.AllDirectories))
                {
                    try
                    {
                        var fileName = Path.GetFileName(filePath);

                        // Match against pattern
                        if (!regex.IsMatch(fileName))
                        {
                            continue;
                        }

                        // Get file info
                        var fileInfo = new FileInfo(filePath);

                        // Check minimum age requirement
                        if (rule.MinFileAgeDays.HasValue)
                        {
                            var fileAge = DateTime.Now - fileInfo.LastWriteTime;
                            if (fileAge.TotalDays < rule.MinFileAgeDays.Value)
                            {
                                continue;
                            }
                        }

                        // Check permission
                        if (!_permissionChecker.HasReadAccess(filePath))
                        {
                            _logger?.LogWarning("Skipping file without read access: {File}", filePath);
                            continue;
                        }

                        // Build destination path
                        var destinationPath = BuildDestinationPath(filePath, basePath, expandedTarget, fileInfo);

                        // Determine if cross-volume
                        var sourceRoot = Path.GetPathRoot(filePath);
                        var destRoot = Path.GetPathRoot(destinationPath);
                        var isCrossVolume = !string.Equals(sourceRoot, destRoot, StringComparison.OrdinalIgnoreCase);

                        files.Add(new FileItem
                        {
                            SourcePath = filePath,
                            DestinationPath = destinationPath,
                            FileName = fileName,
                            Extension = fileInfo.Extension,
                            SizeBytes = fileInfo.Length,
                            ModifiedDate = fileInfo.LastWriteTime,
                            OperationType = rule.Operation,
                            VolumeRoot = sourceRoot,
                            IsCrossVolume = isCrossVolume
                        });

                        // Check max file count
                        if (rule.MaxFileCount.HasValue && files.Count >= rule.MaxFileCount.Value)
                        {
                            break;
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogWarning(ex, "Error processing file {File}", filePath);
                    }
                }
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger?.LogWarning(ex, "Access denied to directory in {BasePath}", basePath);
            }
        });

        return files;
    }

    private string BuildDestinationPath(string sourcePath, string basePath, string targetBase, FileInfo fileInfo)
    {
        // Simple implementation - can be enhanced with more sophisticated logic
        var fileName = Path.GetFileName(sourcePath);

        // If target contains placeholders for date organization
        if (targetBase.Contains("{Year}") || targetBase.Contains("{Month}"))
        {
            var date = fileInfo.LastWriteTime;
            targetBase = targetBase
                .Replace("{Year}", date.Year.ToString())
                .Replace("{Month}", date.ToString("MM"))
                .Replace("{MonthName}", date.ToString("MMMM"));
        }

        return Path.Combine(targetBase, fileName);
    }

    private Regex GlobToRegex(string pattern)
    {
        // Simple glob to regex conversion
        // *.txt -> ^.*\.txt$
        // file_*.pdf -> ^file_.*\.pdf$

        var regexPattern = "^" + Regex.Escape(pattern)
            .Replace("\\*", ".*")
            .Replace("\\?", ".") + "$";

        return new Regex(regexPattern, RegexOptions.IgnoreCase);
    }
}

public class FileScanResult
{
    public int TotalFilesFound { get; set; }
    public long TotalSizeBytes { get; set; }
    public List<string> Errors { get; init; } = new();
}
