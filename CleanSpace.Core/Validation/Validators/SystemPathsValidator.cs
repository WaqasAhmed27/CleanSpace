namespace CleanSpace.Core.Validation.Validators;

using CleanSpace.Core.Models;

/// <summary>
/// Validator #5: System paths blocklist
/// Blocks operations on system directories, protected paths, and critical user folders
/// </summary>
public class SystemPathsValidator : IValidator
{
    public string Name => "SystemPathsValidator";

    private static readonly string[] BlockedPaths = new[]
    {
        @"C:\Windows",
        @"C:\Program Files",
        @"C:\Program Files (x86)",
        @"C:\ProgramData",
        @"C:\System Volume Information",
        @"C:\$Recycle.Bin",
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), // AppData\Roaming
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), // AppData\Local
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".aws"),
    };

    private static readonly string[] ProtectedFolderNames = new[]
    {
        ".git", ".svn", ".hg", "node_modules", ".vscode", ".idea",
        "bin", "obj", ".vs", "packages", "__pycache__"
    };

    public ValidationResult Validate(Plan plan)
    {
        // Check base path
        if (IsPathBlocked(plan.BasePath, out string? blockedReason))
        {
            return ValidationResult.Fail(
                $"Base path '{plan.BasePath}' is blocked: {blockedReason}",
                "Choose a non-system directory for organization",
                Name,
                safetyScore: 0
            );
        }

        // Check all rule targets
        foreach (var rule in plan.Rules)
        {
            var expandedTarget = rule.Target.Replace("{UserProfile}",
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

            if (IsPathBlocked(expandedTarget, out blockedReason))
            {
                return ValidationResult.Fail(
                    $"Target path '{rule.Target}' is blocked: {blockedReason}",
                    "Avoid system directories and protected folders",
                    Name,
                    safetyScore: 0
                );
            }
        }

        // Check file paths
        var warnings = new List<ValidationWarning>();
        int proximityScore = 100;

        foreach (var file in plan.Files)
        {
            if (IsPathBlocked(file.SourcePath, out blockedReason))
            {
                return ValidationResult.Fail(
                    $"Source file '{file.SourcePath}' is in blocked location: {blockedReason}",
                    "Remove protected files from the plan",
                    Name,
                    safetyScore: 0
                );
            }

            if (IsPathBlocked(file.DestinationPath, out blockedReason))
            {
                return ValidationResult.Fail(
                    $"Destination '{file.DestinationPath}' is in blocked location: {blockedReason}",
                    "Choose destinations outside system directories",
                    Name,
                    safetyScore: 0
                );
            }

            // Check system proximity (warning, not failure)
            var proximity = CalculateSystemProximity(file.DestinationPath);
            if (proximity > 0)
            {
                proximityScore -= proximity;
                warnings.Add(new ValidationWarning(
                    $"File '{file.FileName}' destination is near system paths",
                    WarningSeverity.Low
                ));
            }
        }

        proximityScore = Math.Max(proximityScore, 70);

        if (warnings.Any())
        {
            return new ValidationResult
            {
                Passed = true,
                ValidatorName = Name,
                SafetyScore = proximityScore,
                Warnings = warnings
            };
        }

        return ValidationResult.OK(Name, 100);
    }

    private bool IsPathBlocked(string path, out string? reason)
    {
        reason = null;
        var fullPath = Path.GetFullPath(path);

        // Check against blocked paths
        foreach (var blockedPath in BlockedPaths)
        {
            var normalizedBlocked = Path.GetFullPath(blockedPath);
            if (fullPath.StartsWith(normalizedBlocked, StringComparison.OrdinalIgnoreCase))
            {
                reason = $"Path is within system directory '{blockedPath}'";
                return true;
            }
        }

        // Check for protected folder names in path
        var pathParts = fullPath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        foreach (var part in pathParts)
        {
            if (ProtectedFolderNames.Contains(part, StringComparer.OrdinalIgnoreCase))
            {
                reason = $"Path contains protected folder '{part}'";
                return true;
            }
        }

        return false;
    }

    private int CalculateSystemProximity(string path)
    {
        // Calculate distance from system paths (lower score = closer to system)
        var fullPath = Path.GetFullPath(path);

        // C:\ root = high proximity
        if (Path.GetPathRoot(fullPath)?.Length == fullPath.Length - 1)
        {
            return 20;
        }

        // Within 2 levels of C:\ = moderate proximity
        var depth = fullPath.Split(Path.DirectorySeparatorChar).Length - 1;
        if (depth <= 2)
        {
            return 10;
        }

        return 0;
    }
}
