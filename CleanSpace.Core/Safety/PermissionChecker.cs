namespace CleanSpace.Core.Safety;

using Microsoft.Extensions.Logging;
using System.Security.AccessControl;
using System.Security.Principal;

/// <summary>
/// Checks file and directory permissions before operations
/// Prevents attempting operations that will fail due to access restrictions
/// </summary>
public class PermissionChecker
{
    private readonly ILogger<PermissionChecker>? _logger;

    public PermissionChecker(ILogger<PermissionChecker>? logger = null)
    {
        _logger = logger;
    }

    /// <summary>
    /// Check if current user has read access to a file or directory
    /// </summary>
    public bool HasReadAccess(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                using var fs = File.OpenRead(path);
                return true;
            }
            else if (Directory.Exists(path))
            {
                Directory.GetFiles(path);
                return true;
            }

            return false;
        }
        catch (UnauthorizedAccessException)
        {
            _logger?.LogWarning("No read access to {Path}", path);
            return false;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error checking read access for {Path}", path);
            return false;
        }
    }

    /// <summary>
    /// Check if current user has write access to a directory
    /// </summary>
    public bool HasWriteAccess(string directoryPath)
    {
        try
        {
            if (!Directory.Exists(directoryPath))
            {
                // Try to create the directory
                Directory.CreateDirectory(directoryPath);
                return true;
            }

            // Try to create a temp file
            var testFile = Path.Combine(directoryPath, $".afs_permission_test_{Guid.NewGuid():N}");
            File.WriteAllText(testFile, "test");
            File.Delete(testFile);

            return true;
        }
        catch (UnauthorizedAccessException)
        {
            _logger?.LogWarning("No write access to {Path}", directoryPath);
            return false;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error checking write access for {Path}", directoryPath);
            return false;
        }
    }

    /// <summary>
    /// Check if a file can be moved (requires read on source, write on destination)
    /// </summary>
    public PermissionCheckResult CanMoveFile(string sourcePath, string destinationPath)
    {
        var result = new PermissionCheckResult { Path = sourcePath };

        // Check source file exists
        if (!File.Exists(sourcePath))
        {
            result.HasAccess = false;
            result.Reason = "Source file does not exist";
            return result;
        }

        // Check read access to source
        if (!HasReadAccess(sourcePath))
        {
            result.HasAccess = false;
            result.Reason = "No read access to source file";
            return result;
        }

        // Check write access to source directory (needed for delete)
        var sourceDir = Path.GetDirectoryName(sourcePath);
        if (sourceDir != null && !HasWriteAccess(sourceDir))
        {
            result.HasAccess = false;
            result.Reason = "No write access to source directory";
            return result;
        }

        // Check write access to destination directory
        var destDir = Path.GetDirectoryName(destinationPath);
        if (destDir != null && !HasWriteAccess(destDir))
        {
            result.HasAccess = false;
            result.Reason = "No write access to destination directory";
            return result;
        }

        result.HasAccess = true;
        return result;
    }

    /// <summary>
    /// Check if current process is running with elevated privileges
    /// </summary>
    public bool IsRunningAsAdministrator()
    {
        try
        {
            var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }
}

public class PermissionCheckResult
{
    public required string Path { get; init; }
    public bool HasAccess { get; set; }
    public string? Reason { get; set; }
}
