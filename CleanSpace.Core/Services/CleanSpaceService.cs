namespace CleanSpace.Core.Services;

using CleanSpace.Core.Execution;
using CleanSpace.Core.Models;
using CleanSpace.Core.Safety;
using CleanSpace.Core.Storage;
using CleanSpace.Core.Validation;
using CleanSpace.Core.Validation.Validators;
using Microsoft.Extensions.Logging;

/// <summary>
/// Main orchestration service for CleanSpace application
/// Coordinates validation, scanning, and execution
/// </summary>
public class CleanSpaceService
{
    private readonly ValidationPipeline _validationPipeline;
    private readonly FileScanner _fileScanner;
    private readonly FileExecutor _fileExecutor;
    private readonly RollbackManager _rollbackManager;
    private readonly IOperationLogRepository _logRepository;
    private readonly ILogger<CleanSpaceService>? _logger;

    public CleanSpaceService(
        IOperationLogRepository logRepository,
        ILogger<CleanSpaceService>? logger = null)
    {
        _logRepository = logRepository;
        _logger = logger;

        // Initialize validation pipeline with all 8 validators
        var validators = new List<IValidator>
        {
            new SchemaValidator(),
            new TemplateWhitelistValidator(),
            new PathCanonicalizationValidator(),
            new VolumeConstraintValidator(),
            new SystemPathsValidator(),
            new SafetyScoreValidator(),
            new OfflineSourceValidator(),
            new ContentTypeValidator()
        };

        _validationPipeline = new ValidationPipeline(validators, logger as ILogger<ValidationPipeline>);

        var permissionChecker = new PermissionChecker(logger as ILogger<PermissionChecker>);
        _fileScanner = new FileScanner(permissionChecker, logger as ILogger<FileScanner>);
        _fileExecutor = new FileExecutor(logRepository, logger as ILogger<FileExecutor>);
        _rollbackManager = new RollbackManager(logRepository, logger as ILogger<RollbackManager>);
    }

    /// <summary>
    /// Process a plan through the complete pipeline:
    /// 1. Validate plan
    /// 2. Scan and populate files
    /// 3. Re-validate with file data
    /// 4. Return validated plan ready for preview or execution
    /// </summary>
    public async Task<PlanProcessingResult> ProcessPlanAsync(Plan plan)
    {
        _logger?.LogInformation("Processing plan {PlanId} from source {Source}", plan.Id, plan.Source);

        var result = new PlanProcessingResult { Plan = plan };

        try
        {
            // Stage 1: Initial validation (structure and safety)
            _logger?.LogDebug("Stage 1: Initial validation");
            var validationResult = _validationPipeline.RunPlanValidation(plan);

            if (!validationResult.Passed)
            {
                result.Success = false;
                result.ValidationResult = validationResult;
                result.Errors.Add($"Validation failed: {validationResult.Reason}");
                return result;
            }

            // Stage 2: Scan filesystem and populate file list
            _logger?.LogDebug("Stage 2: Scanning filesystem");
            var scanResult = await _fileScanner.ScanAndPopulatePlanAsync(plan);

            if (scanResult.Errors.Any())
            {
                result.Success = false;
                result.Errors.AddRange(scanResult.Errors);
                return result;
            }

            result.FilesFound = scanResult.TotalFilesFound;
            result.TotalSizeBytes = scanResult.TotalSizeBytes;

            // Stage 3: Re-validate with populated file data
            _logger?.LogDebug("Stage 3: Re-validation with file data");
            validationResult = _validationPipeline.RunPlanValidation(plan);

            result.ValidationResult = validationResult;

            if (!validationResult.Passed)
            {
                result.Success = false;
                result.Errors.Add($"Validation failed after file scan: {validationResult.Reason}");
                return result;
            }

            // Success - plan is ready for preview or execution
            result.Success = true;
            result.Plan = plan;

            _logger?.LogInformation("Plan processing completed successfully. Files: {Count}, Safety Score: {Score}",
                result.FilesFound, plan.SafetyScore);

            return result;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error processing plan {PlanId}", plan.Id);

            result.Success = false;
            result.Errors.Add($"Unexpected error: {ex.Message}");
            return result;
        }
    }

    /// <summary>
    /// Execute a validated plan (dry-run or active mode)
    /// </summary>
    public async Task<ExecutionResult> ExecutePlanAsync(Plan plan, bool dryRun = true)
    {
        if (!plan.IsValidated)
        {
            throw new InvalidOperationException("Plan must be validated before execution. Call ProcessPlanAsync first.");
        }

        if (plan.SafetyScore < 60 && !dryRun)
        {
            throw new InvalidOperationException($"Safety score {plan.SafetyScore} is too low for active execution");
        }

        _logger?.LogInformation("Executing plan {PlanId} in {Mode} mode", plan.Id, dryRun ? "dry-run" : "active");

        return await _fileExecutor.ExecutePlanAsync(plan, dryRun);
    }

    /// <summary>
    /// Get all execution sessions (for history view)
    /// </summary>
    public async Task<List<SessionSummary>> GetSessionHistoryAsync()
    {
        return await _logRepository.GetAllSessionsAsync();
    }

    /// <summary>
    /// Get detailed operations for a session
    /// </summary>
    public async Task<List<OperationLog>> GetSessionOperationsAsync(string sessionId)
    {
        return await _logRepository.GetSessionOperationsAsync(sessionId);
    }

    /// <summary>
    /// Rollback a completed session
    /// </summary>
    public async Task<RollbackResult> RollbackSessionAsync(string sessionId)
    {
        _logger?.LogInformation("Initiating rollback for session {SessionId}", sessionId);
        return await _rollbackManager.RollbackSessionAsync(sessionId);
    }

    /// <summary>
    /// Get all sessions that can be rolled back
    /// </summary>
    public async Task<List<SessionSummary>> GetRollbackableSessionsAsync()
    {
        return await _rollbackManager.GetRollbackableSessionsAsync();
    }
}

/// <summary>
/// Result of plan processing (validation + scanning)
/// </summary>
public class PlanProcessingResult
{
    public bool Success { get; set; }
    public required Plan Plan { get; set; }
    public ValidationResult? ValidationResult { get; set; }
    public int FilesFound { get; set; }
    public long TotalSizeBytes { get; set; }
    public List<string> Errors { get; init; } = new();
}
