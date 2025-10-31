namespace CleanSpace.Core.Templates;

using CleanSpace.Core.Models;

/// <summary>
/// Pre-vetted safe template for file organization rules
/// Constrains AI-generated plans to safe operations only
/// </summary>
public class RuleTemplate
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }

    /// <summary>Allowed file patterns (no executables, DLLs, or system files)</summary>
    public required string[] AllowedPatterns { get; init; }

    /// <summary>Required prefix for destination (e.g., {UserProfile}\)</summary>
    public required string RequiredDestinationPrefix { get; init; }

    /// <summary>Maximum number of files this template can process</summary>
    public int MaxFileCount { get; init; } = 5000;

    /// <summary>Whether this template allows file deletion</summary>
    public bool AllowDelete { get; init; } = false;

    /// <summary>Minimum file age in days (prevents accidental organization of recent work)</summary>
    public int? MinFileAgeDays { get; init; }

    /// <summary>Blocked extensions that this template cannot process</summary>
    public string[] BlockedExtensions { get; init; } = Array.Empty<string>();

    /// <summary>Maximum total size in bytes for operations</summary>
    public long? MaxTotalSizeBytes { get; init; }

    /// <summary>Whether cross-volume operations are allowed</summary>
    public bool AllowCrossVolume { get; init; } = false;

    /// <summary>Risk level of this template</summary>
    public RiskLevel RiskLevel { get; init; } = RiskLevel.Safe;
}
