namespace CleanSpace.Core.Validation.Validators;

using CleanSpace.Core.Models;

/// <summary>
/// Validator #3: Path canonicalization and ownership check
/// Ensures all paths are absolute, canonical, and within user-owned directories
/// </summary>
public class PathCanonicalizationValidator : IValidator
{
    public string Name => "PathCanonicalizationValidator";

    private static readonly string UserProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static readonly string[] AllowedUserPaths = new[]
    {
        Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
        Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
        Path.Combine(UserProfile, "Downloads"),
        UserProfile
    };

    public ValidationResult Validate(Plan plan)
    {
        // Canonicalize base path
        try
        {
            var canonicalBasePath = Path.GetFullPath(plan.BasePath);

            // Check if base path is within user profile
            if (!IsPathWithinAllowedLocations(canonicalBasePath))
            {
                return ValidationResult.Fail(
                    $"Base path '{plan.BasePath}' is outside allowed user directories",
                    "Choose a path within your user profile (Desktop, Documents, Downloads, etc.)",
                    Name,
                    safetyScore: 0
                );
            }

            // Check if path exists
            if (!Directory.Exists(canonicalBasePath))
            {
                return ValidationResult.Warn(
                    $"Base path '{canonicalBasePath}' does not exist",
                    Name,
                    safetyScore: 85
                );
            }
        }
        catch (Exception ex)
        {
            return ValidationResult.Fail(
                $"Invalid base path '{plan.BasePath}': {ex.Message}",
                "Provide a valid absolute path",
                Name
            );
        }

        // Validate all rule targets
        foreach (var rule in plan.Rules)
        {
            try
            {
                // Expand user profile placeholders
                var expandedTarget = rule.Target.Replace("{UserProfile}", UserProfile);
                var canonicalTarget = Path.GetFullPath(expandedTarget);

                if (!IsPathWithinAllowedLocations(canonicalTarget))
                {
                    return ValidationResult.Fail(
                        $"Target path '{rule.Target}' is outside allowed user directories",
                        "Ensure all targets are within your user profile",
                        Name,
                        safetyScore: 0
                    );
                }

                // Check for path traversal attempts
                if (rule.Target.Contains(".."))
                {
                    return ValidationResult.Fail(
                        $"Target path '{rule.Target}' contains path traversal (..)  ",
                        "Remove '..' from paths",
                        Name,
                        safetyScore: 0
                    );
                }
            }
            catch (Exception ex)
            {
                return ValidationResult.Fail(
                    $"Invalid target path '{rule.Target}': {ex.Message}",
                    "Provide valid target paths",
                    Name
                );
            }
        }

        // Validate file paths if populated
        foreach (var file in plan.Files)
        {
            try
            {
                var canonicalSource = Path.GetFullPath(file.SourcePath);
                var canonicalDest = Path.GetFullPath(file.DestinationPath);

                if (!IsPathWithinAllowedLocations(canonicalSource) ||
                    !IsPathWithinAllowedLocations(canonicalDest))
                {
                    return ValidationResult.Fail(
                        $"File operation from '{file.SourcePath}' to '{file.DestinationPath}' is outside allowed directories",
                        "Ensure all file operations are within user directories",
                        Name,
                        safetyScore: 0
                    );
                }
            }
            catch (Exception ex)
            {
                return ValidationResult.Fail(
                    $"Invalid file path: {ex.Message}",
                    "Check file paths are valid",
                    Name
                );
            }
        }

        return ValidationResult.OK(Name, 100);
    }

    private bool IsPathWithinAllowedLocations(string path)
    {
        var normalizedPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        return AllowedUserPaths.Any(allowedPath =>
        {
            var normalizedAllowed = Path.GetFullPath(allowedPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return normalizedPath.StartsWith(normalizedAllowed, StringComparison.OrdinalIgnoreCase);
        });
    }
}
