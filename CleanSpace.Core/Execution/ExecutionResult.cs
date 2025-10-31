namespace CleanSpace.Core.Execution;

using CleanSpace.Core.Models;

/// <summary>
/// Result of plan execution
/// </summary>
public class ExecutionResult
{
    public required string SessionId { get; init; }
    public bool Success { get; init; }
    public int TotalFiles { get; init; }
    public int SuccessfulOperations { get; init; }
    public int FailedOperations { get; init; }
    public int SkippedOperations { get; init; }
    public List<OperationLog> Operations { get; init; } = new();
    public List<string> Errors { get; init; } = new();
    public DateTime StartedAt { get; init; }
    public DateTime CompletedAt { get; init; }
    public bool CanRollback { get; init; }
}
