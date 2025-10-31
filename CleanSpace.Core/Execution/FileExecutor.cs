namespace CleanSpace.Core.Execution;

using CleanSpace.Core.Models;
using CleanSpace.Core.Storage;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;

/// <summary>
/// Executes file operations safely using per-volume staging and atomic operations
/// Implements transactional file moves with rollback capability
/// </summary>
public class FileExecutor
{
    private readonly IOperationLogRepository _logRepository;
    private readonly ILogger<FileExecutor>? _logger;
    private const string TempFolderPrefix = "_afs_temp";

    public FileExecutor(IOperationLogRepository logRepository, ILogger<FileExecutor>? logger = null)
    {
        _logRepository = logRepository;
        _logger = logger;
    }

    /// <summary>
    /// Execute a validated plan with transactional guarantees
    /// </summary>
    public async Task<ExecutionResult> ExecutePlanAsync(Plan plan, bool dryRun = true)
    {
        if (!plan.IsValidated)
        {
            throw new InvalidOperationException("Plan must be validated before execution");
        }

        var sessionId = Guid.NewGuid().ToString("N");
        var startTime = DateTime.UtcNow;
        var operations = new List<OperationLog>();
        var errors = new List<string>();

        _logger?.LogInformation("Starting execution for plan {PlanId}, Session {SessionId}, DryRun: {DryRun}",
            plan.Id, sessionId, dryRun);

        try
        {
            // Group files by volume for atomic operations
            var volumeGroups = plan.Files
                .Where(f => !f.IsCrossVolume) // Handle same-volume first
                .GroupBy(f => GetVolumeRoot(f.SourcePath))
                .ToList();

            // Process each volume group transactionally
            foreach (var volGroup in volumeGroups)
            {
                _logger?.LogDebug("Processing volume {Volume} with {FileCount} files",
                    volGroup.Key, volGroup.Count());

                var volumeResult = await ProcessVolumeGroupAsync(
                    sessionId,
                    volGroup.Key,
                    volGroup.ToList(),
                    dryRun
                );

                operations.AddRange(volumeResult.operations);
                errors.AddRange(volumeResult.errors);
            }

            // Process cross-volume operations separately (copy-verify-delete)
            var crossVolumeFiles = plan.Files.Where(f => f.IsCrossVolume).ToList();
            if (crossVolumeFiles.Any())
            {
                _logger?.LogInformation("Processing {Count} cross-volume operations",
                    crossVolumeFiles.Count);

                var crossVolumeResult = await ProcessCrossVolumeOperationsAsync(
                    sessionId,
                    crossVolumeFiles,
                    dryRun
                );

                operations.AddRange(crossVolumeResult.operations);
                errors.AddRange(crossVolumeResult.errors);
            }

            // Persist all operation logs
            if (!dryRun)
            {
                await _logRepository.SaveOperationsAsync(operations);
            }

            var result = new ExecutionResult
            {
                SessionId = sessionId,
                Success = !errors.Any(),
                TotalFiles = plan.Files.Count,
                SuccessfulOperations = operations.Count(o => o.Status == OperationStatus.Completed),
                FailedOperations = operations.Count(o => o.Status == OperationStatus.Failed),
                SkippedOperations = operations.Count(o => o.Status == OperationStatus.Skipped),
                Operations = operations,
                Errors = errors,
                StartedAt = startTime,
                CompletedAt = DateTime.UtcNow,
                CanRollback = !dryRun && operations.Any(o => o.Status == OperationStatus.Completed)
            };

            _logger?.LogInformation("Execution completed. Success: {Success}, Operations: {Completed}/{Total}",
                result.Success, result.SuccessfulOperations, result.TotalFiles);

            return result;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Execution failed for session {SessionId}", sessionId);

            // Attempt rollback on failure
            if (!dryRun && operations.Any())
            {
                await RollbackOperationsAsync(sessionId, operations);
            }

            throw;
        }
    }

    /// <summary>
    /// Process files within same volume using atomic staging
    /// </summary>
    private async Task<(List<OperationLog> operations, List<string> errors)> ProcessVolumeGroupAsync(
        string sessionId,
        string volumeRoot,
        List<FileItem> files,
        bool dryRun)
    {
        var operations = new List<OperationLog>();
        var errors = new List<string>();

        // Create temp staging directory on same volume
        var tempRoot = Path.Combine(volumeRoot, TempFolderPrefix, sessionId);

        if (!dryRun)
        {
            Directory.CreateDirectory(tempRoot);
        }

        try
        {
            // Stage 1: Move files to temp (fast, atomic on same volume)
            foreach (var file in files)
            {
                try
                {
                    var tempPath = Path.Combine(tempRoot, Guid.NewGuid().ToString("N"), file.FileName);
                    var tempDir = Path.GetDirectoryName(tempPath)!;

                    var operation = new OperationLog
                    {
                        SessionId = sessionId,
                        OperationId = Guid.NewGuid().ToString("N"),
                        SourcePath = file.SourcePath,
                        TempPath = tempPath,
                        DestinationPath = file.DestinationPath,
                        FileSizeBytes = file.SizeBytes,
                        FileModifiedDate = file.ModifiedDate,
                        OperationType = file.OperationType,
                        Status = OperationStatus.Pending
                    };

                    if (!dryRun)
                    {
                        // Compute hash before move
                        operation.HashBefore = await ComputeFileHashAsync(file.SourcePath);

                        // Create temp directory
                        Directory.CreateDirectory(tempDir);

                        // Atomic move to temp (same volume = atomic)
                        File.Move(file.SourcePath, tempPath);

                        operation.Status = OperationStatus.Staged;
                        _logger?.LogDebug("Staged {File} to temp", file.FileName);
                    }
                    else
                    {
                        operation.Status = OperationStatus.Skipped;
                        _logger?.LogDebug("DRY RUN: Would stage {File}", file.FileName);
                    }

                    operations.Add(operation);
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Failed to stage file {File}", file.FileName);
                    errors.Add($"Failed to stage {file.FileName}: {ex.Message}");

                    operations.Add(new OperationLog
                    {
                        SessionId = sessionId,
                        OperationId = Guid.NewGuid().ToString("N"),
                        SourcePath = file.SourcePath,
                        DestinationPath = file.DestinationPath,
                        FileSizeBytes = file.SizeBytes,
                        FileModifiedDate = file.ModifiedDate,
                        OperationType = file.OperationType,
                        Status = OperationStatus.Failed,
                        ErrorMessage = ex.Message,
                        CanRollback = false
                    });
                }
            }

            // Stage 2: If all staging succeeded, atomically rename to final destinations
            if (!dryRun && !errors.Any())
            {
                foreach (var operation in operations.Where(o => o.Status == OperationStatus.Staged))
                {
                    try
                    {
                        // Ensure destination directory exists
                        var destDir = Path.GetDirectoryName(operation.DestinationPath)!;
                        Directory.CreateDirectory(destDir);

                        // Handle file conflicts
                        var finalPath = HandleFileConflict(operation.DestinationPath);

                        // Atomic rename from temp to final (same volume = atomic)
                        File.Move(operation.TempPath!, finalPath);

                        // Verify hash after move
                        operation.HashAfter = await ComputeFileHashAsync(finalPath);

                        if (operation.HashBefore != operation.HashAfter)
                        {
                            throw new InvalidOperationException("File hash mismatch after move - possible corruption");
                        }

                        operation.Status = OperationStatus.Completed;
                        operation.DestinationPath = finalPath; // Update if renamed due to conflict

                        _logger?.LogDebug("Completed move: {Source} → {Dest}",
                            operation.SourcePath, finalPath);
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogError(ex, "Failed to finalize file {Source}", operation.SourcePath);
                        errors.Add($"Failed to finalize {Path.GetFileName(operation.SourcePath)}: {ex.Message}");

                        operation.Status = OperationStatus.Failed;
                        operation.ErrorMessage = ex.Message;

                        // File is in temp - can rollback
                        operation.CanRollback = true;
                    }
                }
            }
        }
        finally
        {
            // Cleanup: Remove temp directory if all operations completed
            if (!dryRun && !errors.Any() && operations.All(o => o.Status == OperationStatus.Completed))
            {
                try
                {
                    if (Directory.Exists(tempRoot))
                    {
                        Directory.Delete(tempRoot, recursive: true);
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "Failed to cleanup temp directory {TempRoot}", tempRoot);
                }
            }
        }

        return (operations, errors);
    }

    /// <summary>
    /// Process cross-volume operations using copy-verify-delete
    /// </summary>
    private async Task<(List<OperationLog> operations, List<string> errors)> ProcessCrossVolumeOperationsAsync(
        string sessionId,
        List<FileItem> files,
        bool dryRun)
    {
        var operations = new List<OperationLog>();
        var errors = new List<string>();

        foreach (var file in files)
        {
            var operation = new OperationLog
            {
                SessionId = sessionId,
                OperationId = Guid.NewGuid().ToString("N"),
                SourcePath = file.SourcePath,
                DestinationPath = file.DestinationPath,
                FileSizeBytes = file.SizeBytes,
                FileModifiedDate = file.ModifiedDate,
                OperationType = file.OperationType,
                Status = OperationStatus.Pending
            };

            try
            {
                if (!dryRun)
                {
                    // 1. Compute source hash
                    operation.HashBefore = await ComputeFileHashAsync(file.SourcePath);

                    // 2. Copy to destination
                    var destDir = Path.GetDirectoryName(file.DestinationPath)!;
                    Directory.CreateDirectory(destDir);

                    var finalPath = HandleFileConflict(file.DestinationPath);
                    File.Copy(file.SourcePath, finalPath);

                    // 3. Verify copied file
                    operation.HashAfter = await ComputeFileHashAsync(finalPath);

                    if (operation.HashBefore != operation.HashAfter)
                    {
                        File.Delete(finalPath); // Remove bad copy
                        throw new InvalidOperationException("Cross-volume copy verification failed - hash mismatch");
                    }

                    // 4. Delete original (only if copy verified)
                    File.Delete(file.SourcePath);

                    operation.Status = OperationStatus.Completed;
                    operation.DestinationPath = finalPath;
                    operation.CanRollback = false; // Cross-volume = no atomic rollback

                    _logger?.LogInformation("Cross-volume move completed: {Source} → {Dest}",
                        file.SourcePath, finalPath);
                }
                else
                {
                    operation.Status = OperationStatus.Skipped;
                    _logger?.LogDebug("DRY RUN: Would cross-volume move {File}", file.FileName);
                }

                operations.Add(operation);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Cross-volume operation failed for {File}", file.FileName);
                errors.Add($"Cross-volume move failed for {file.FileName}: {ex.Message}");

                operation.Status = OperationStatus.Failed;
                operation.ErrorMessage = ex.Message;
                operation.CanRollback = false;

                operations.Add(operation);
            }

            // Add small delay for large cross-volume operations
            if (!dryRun && file.SizeBytes > 100 * 1024 * 1024) // > 100MB
            {
                await Task.Delay(100);
            }
        }

        return (operations, errors);
    }

    /// <summary>
    /// Rollback failed operations
    /// </summary>
    private async Task RollbackOperationsAsync(string sessionId, List<OperationLog> operations)
    {
        _logger?.LogWarning("Starting rollback for session {SessionId}", sessionId);

        var rollbackableOps = operations.Where(o => o.CanRollback && o.Status == OperationStatus.Staged).ToList();

        foreach (var operation in rollbackableOps)
        {
            try
            {
                // Move file back from temp to original location
                if (File.Exists(operation.TempPath))
                {
                    File.Move(operation.TempPath, operation.SourcePath);
                    operation.Status = OperationStatus.RolledBack;

                    _logger?.LogInformation("Rolled back {File}", Path.GetFileName(operation.SourcePath));
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Rollback failed for {Source}", operation.SourcePath);
            }
        }

        await _logRepository.SaveOperationsAsync(operations);
    }

    private string HandleFileConflict(string destinationPath)
    {
        if (!File.Exists(destinationPath))
        {
            return destinationPath;
        }

        // Add timestamp suffix to avoid conflicts
        var dir = Path.GetDirectoryName(destinationPath)!;
        var fileName = Path.GetFileNameWithoutExtension(destinationPath);
        var extension = Path.GetExtension(destinationPath);
        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");

        return Path.Combine(dir, $"{fileName}_{timestamp}{extension}");
    }

    private string GetVolumeRoot(string path)
    {
        return Path.GetPathRoot(path) ?? throw new InvalidOperationException($"Cannot determine volume root for {path}");
    }

    private async Task<string> ComputeFileHashAsync(string filePath)
    {
        using var sha256 = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var hashBytes = await sha256.ComputeHashAsync(stream);
        return Convert.ToHexString(hashBytes);
    }
}
