namespace CleanSpace.Core.Models;

/// <summary>
/// Source of the organization plan
/// </summary>
public enum PlanSource
{
    /// <summary>Cloud AI (Gemini 2.5 Flash)</summary>
    GeminiCloud,

    /// <summary>Local LLM (Phi-4/Gemma-2B) - offline mode</summary>
    LocalLLM,

    /// <summary>Manual rule creation by user</summary>
    Manual
}

/// <summary>
/// Execution mode for file operations
/// </summary>
public enum ExecutionMode
{
    /// <summary>Preview only - no actual file operations</summary>
    PreviewOnly,

    /// <summary>Dry run - simulate operations without moving files</summary>
    DryRun,

    /// <summary>Active execution - perform actual file operations</summary>
    Active
}

/// <summary>
/// Result status of a file operation
/// </summary>
public enum OperationStatus
{
    Pending,
    Staged,
    Completed,
    Failed,
    RolledBack,
    Skipped
}

/// <summary>
/// Type of file operation
/// </summary>
public enum OperationType
{
    Move,
    Copy,
    Rename,
    Delete,
    Archive
}

/// <summary>
/// Risk level for operations
/// </summary>
public enum RiskLevel
{
    Safe,       // Green - normal move within user folders
    Moderate,   // Yellow - cross-volume or large operation
    High,       // Orange - near system paths or deletions
    Critical    // Red - blocked operation
}
