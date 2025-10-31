namespace CleanSpace.Core.Validation.Validators;

using CleanSpace.Core.Models;

/// <summary>
/// Validator #6: Operation safety score calculation
/// Quantifies overall plan risk and enforces thresholds
/// Score = 100 - (penalties for risky operations)
/// </summary>
public class SafetyScoreValidator : IValidator
{
    public string Name => "SafetyScoreValidator";

    private const int ScoreThreshold_AutoApprove = 80;
    private const int ScoreThreshold_RequireConfirmation = 60;
    private const int ScoreThreshold_Block = 40;

    public ValidationResult Validate(Plan plan)
    {
        int score = 100;
        var warnings = new List<ValidationWarning>();

        // Count operations by type
        int deletionCount = plan.Files.Count(f => f.OperationType == OperationType.Delete);
        int crossVolumeCount = plan.Files.Count(f => f.IsCrossVolume);
        int fileCount = plan.Files.Count;

        // Apply penalties
        score -= deletionCount * 10; // -10 per deletion
        score -= crossVolumeCount * 5; // -5 per cross-volume operation

        // Large operation penalty
        if (fileCount > 1000)
        {
            score -= 2 * ((fileCount - 1000) / 1000); // -2 per 1000 files over limit
            warnings.Add(new ValidationWarning(
                $"Large operation: {fileCount} files. Consider breaking into smaller batches.",
                WarningSeverity.Medium
            ));
        }

        // System proximity penalty (calculated by SystemPathsValidator)
        int systemProximityPenalty = plan.Files.Count(f => f.RiskLevel >= RiskLevel.Moderate) * 3;
        score -= systemProximityPenalty;

        // Dry run bonus
        if (plan.ExecutionMode == ExecutionMode.DryRun || plan.ExecutionMode == ExecutionMode.PreviewOnly)
        {
            score += 5;
        }

        // Ensure score stays within bounds
        score = Math.Clamp(score, 0, 100);

        // Update plan safety score
        plan.SafetyScore = score;

        // Apply thresholds
        if (score < ScoreThreshold_Block)
        {
            return ValidationResult.Fail(
                $"Safety score {score} is below blocking threshold {ScoreThreshold_Block}",
                "Reduce the number of deletions, cross-volume operations, or files in this plan",
                Name,
                safetyScore: score
            );
        }

        if (score < ScoreThreshold_RequireConfirmation)
        {
            warnings.Add(new ValidationWarning(
                $"Safety score {score} requires explicit user confirmation before execution",
                WarningSeverity.High
            ));
        }

        // Categorize risk level for UI display
        foreach (var file in plan.Files)
        {
            if (file.RiskLevel == RiskLevel.Safe) // Not yet set
            {
                file.RiskLevel = deletionCount > 0 ? RiskLevel.High :
                                crossVolumeCount > 0 ? RiskLevel.Moderate :
                                RiskLevel.Safe;
            }
        }

        return new ValidationResult
        {
            Passed = true,
            ValidatorName = Name,
            SafetyScore = score,
            Warnings = warnings
        };
    }
}
