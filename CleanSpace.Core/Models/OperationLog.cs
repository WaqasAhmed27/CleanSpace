namespace CleanSpace.Core.Models;

/// <summary>
/// Log entry for file operation (persisted to SQLite)
/// </summary>
public class OperationLog
{
    public int Id { get; set; }
    public required string SessionId { get; init; }
    public required string OperationId { get; init; }
    public required string SourcePath { get; init; }
    public string? TempPath { get; init; }
    public required string DestinationPath { get; init; }
    public long FileSizeBytes { get; init; }
    public DateTime FileModifiedDate { get; init; }
    public string? HashBefore { get; init; }
    public string? HashAfter { get; init; }
    public OperationType OperationType { get; init; }
    public OperationStatus Status { get; init; }
    public DateTime ExecutedAt { get; init; } = DateTime.UtcNow;
    public string? ErrorMessage { get; init; }
    public bool CanRollback { get; init; } = true;
}
