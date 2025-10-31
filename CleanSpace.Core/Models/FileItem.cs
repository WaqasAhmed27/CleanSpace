namespace CleanSpace.Core.Models;

/// <summary>
/// Represents a file to be organized
/// </summary>
public class FileItem
{
    public required string SourcePath { get; init; }
    public required string DestinationPath { get; init; }
    public required string FileName { get; init; }
    public required string Extension { get; init; }
    public long SizeBytes { get; init; }
    public DateTime ModifiedDate { get; init; }
    public OperationType OperationType { get; init; }
    public RiskLevel RiskLevel { get; init; } = RiskLevel.Safe;
    public string? VolumeRoot { get; init; }
    public bool IsCrossVolume { get; init; }

    /// <summary>SHA256 hash of file (for verification)</summary>
    public string? Hash { get; set; }
}
