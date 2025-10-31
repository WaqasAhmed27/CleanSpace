namespace CleanSpace.Core.Models;

/// <summary>
/// File organization rule
/// </summary>
public class Rule
{
    /// <summary>File pattern (e.g., "*.jpg", "invoice_*.pdf")</summary>
    public required string Pattern { get; init; }

    /// <summary>Target destination folder</summary>
    public required string Target { get; init; }

    /// <summary>Operation type (move, copy, etc.)</summary>
    public OperationType Operation { get; init; } = OperationType.Move;

    /// <summary>Optional: minimum file age in days</summary>
    public int? MinFileAgeDays { get; init; }

    /// <summary>Optional: maximum file count to process</summary>
    public int? MaxFileCount { get; init; }

    /// <summary>Whether this rule can delete files</summary>
    public bool AllowDelete { get; init; }

    /// <summary>Custom metadata for rule tracking</summary>
    public Dictionary<string, string> Metadata { get; init; } = new();
}
