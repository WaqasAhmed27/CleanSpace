namespace CleanSpace.Core.Models;

/// <summary>
/// Result of validation pipeline execution
/// </summary>
public class ValidationResult
{
    public bool Passed { get; init; }
    public string? Reason { get; init; }
    public string? RemediationHint { get; init; }
    public string ValidatorName { get; init; } = string.Empty;
    public int SafetyScore { get; init; } = 100;
    public List<ValidationWarning> Warnings { get; init; } = new();

    public static ValidationResult OK(string validatorName = "", int safetyScore = 100) => new()
    {
        Passed = true,
        ValidatorName = validatorName,
        SafetyScore = safetyScore
    };

    public static ValidationResult Fail(string reason, string? remediationHint = null, string validatorName = "", int safetyScore = 0) => new()
    {
        Passed = false,
        Reason = reason,
        RemediationHint = remediationHint,
        ValidatorName = validatorName,
        SafetyScore = safetyScore
    };

    public static ValidationResult Warn(string message, string validatorName = "", int safetyScore = 70) => new()
    {
        Passed = true,
        ValidatorName = validatorName,
        SafetyScore = safetyScore,
        Warnings = new List<ValidationWarning> { new(message, WarningSeverity.Medium) }
    };
}

public record ValidationWarning(string Message, WarningSeverity Severity);

public enum WarningSeverity
{
    Low,
    Medium,
    High
}
