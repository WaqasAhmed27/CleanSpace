namespace CleanSpace.Core.Storage;

using CleanSpace.Core.Models;
using Microsoft.Extensions.Logging;

/// <summary>
/// Manages rollback of completed operations
/// Provides one-click undo to any checkpoint
/// </summary>
public class RollbackManager
{
    private readonly IOperationLogRepository _repository;
    private readonly ILogger<RollbackManager>? _logger;

    public RollbackManager(IOperationLogRepository repository, ILogger<RollbackManager>? logger = null)
    {
        _repository = repository;
        _logger = logger;
    }

    /// <summary>
    /// Get all sessions that can be rolled back
    /// </summary>
    public async Task<List<SessionSummary>> GetRollbackableSessionsAsync()
    {
        var allSessions = await _repository.GetAllSessionsAsync();
        return allSessions.Where(s => s.CanRollback).ToList();
    }

    /// <summary>
    /// Rollback an entire session
    /// </summary>
    public async Task<RollbackResult> RollbackSessionAsync(string sessionId)
    {
        _logger?.LogInformation("Starting rollback for session {SessionId}", sessionId);

        var operations = await _repository.GetRollbackableOperationsAsync(sessionId);

        if (!operations.Any())
        {
            _logger?.LogWarning("No rollbackable operations found for session {SessionId}", sessionId);
            return new RollbackResult
            {
                Success = false,
                Message = "No operations to rollback",
                RolledBackCount = 0
            };
        }

        var rolledBackIds = new List<string>();
        var errors = new List<string>();

        // Rollback in reverse order (most recent first)
        foreach (var operation in operations.OrderByDescending(o => o.ExecutedAt))
        {
            try
            {
                await RollbackOperationAsync(operation);
                rolledBackIds.Add(operation.OperationId);

                _logger?.LogInformation("Rolled back: {Source} ← {Destination}",
                    operation.SourcePath, operation.DestinationPath);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Failed to rollback operation {OpId}", operation.OperationId);
                errors.Add($"Failed to rollback {Path.GetFileName(operation.SourcePath)}: {ex.Message}");
            }
        }

        // Update database
        if (rolledBackIds.Any())
        {
            await _repository.MarkAsRolledBackAsync(rolledBackIds);
        }

        var result = new RollbackResult
        {
            Success = !errors.Any(),
            Message = errors.Any()
                ? $"Rolled back {rolledBackIds.Count}/{operations.Count} operations with {errors.Count} errors"
                : $"Successfully rolled back {rolledBackIds.Count} operations",
            RolledBackCount = rolledBackIds.Count,
            Errors = errors
        };

        _logger?.LogInformation("Rollback completed. {RolledBack}/{Total} operations",
            rolledBackIds.Count, operations.Count);

        return result;
    }

    /// <summary>
    /// Rollback a single operation
    /// </summary>
    private async Task RollbackOperationAsync(OperationLog operation)
    {
        // Move file back from destination to source
        if (File.Exists(operation.DestinationPath))
        {
            // Ensure source directory exists
            var sourceDir = Path.GetDirectoryName(operation.SourcePath)!;
            Directory.CreateDirectory(sourceDir);

            // If source file already exists (conflict), add timestamp
            var targetPath = operation.SourcePath;
            if (File.Exists(targetPath))
            {
                var dir = Path.GetDirectoryName(targetPath)!;
                var fileName = Path.GetFileNameWithoutExtension(targetPath);
                var extension = Path.GetExtension(targetPath);
                var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                targetPath = Path.Combine(dir, $"{fileName}_restored_{timestamp}{extension}");

                _logger?.LogWarning("Source file exists, restoring to {NewPath}", targetPath);
            }

            // Move file back
            File.Move(operation.DestinationPath, targetPath);

            // Verify hash if available
            if (!string.IsNullOrEmpty(operation.HashBefore))
            {
                var currentHash = await ComputeFileHashAsync(targetPath);
                if (currentHash != operation.HashBefore)
                {
                    _logger?.LogWarning("Hash mismatch after rollback for {File}", targetPath);
                }
            }
        }
        else
        {
            _logger?.LogWarning("Destination file not found: {Path}", operation.DestinationPath);
            throw new FileNotFoundException($"Cannot rollback - destination file not found: {operation.DestinationPath}");
        }
    }

    private async Task<string> ComputeFileHashAsync(string filePath)
    {
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var hashBytes = await sha256.ComputeHashAsync(stream);
        return Convert.ToHexString(hashBytes);
    }
}

/// <summary>
/// Result of rollback operation
/// </summary>
public class RollbackResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public int RolledBackCount { get; init; }
    public List<string> Errors { get; init; } = new();
}
