namespace CleanSpace.Core.Validation;

using CleanSpace.Core.Models;
using Microsoft.Extensions.Logging;

/// <summary>
/// Synchronous validation pipeline - mandatory gate before plan execution
/// All validators must pass for a plan to be executed
/// </summary>
public class ValidationPipeline
{
    private readonly List<IValidator> _validators;
    private readonly ILogger<ValidationPipeline>? _logger;

    public ValidationPipeline(IEnumerable<IValidator> validators, ILogger<ValidationPipeline>? logger = null)
    {
        _validators = validators.ToList();
        _logger = logger;
    }

    /// <summary>
    /// Run all validators in sequence. Short-circuit on first failure (fail-safe).
    /// </summary>
    public ValidationResult RunPlanValidation(Plan plan)
    {
        _logger?.LogInformation("Starting validation pipeline for plan {PlanId} with {ValidatorCount} validators",
            plan.Id, _validators.Count);

        var allWarnings = new List<ValidationWarning>();
        int lowestSafetyScore = 100;

        foreach (var validator in _validators)
        {
            _logger?.LogDebug("Running validator: {ValidatorName}", validator.Name);

            var result = validator.Validate(plan);

            // Collect warnings
            if (result.Warnings.Any())
            {
                allWarnings.AddRange(result.Warnings);
            }

            // Track lowest safety score
            if (result.SafetyScore < lowestSafetyScore)
            {
                lowestSafetyScore = result.SafetyScore;
            }

            // Short-circuit on failure - fail safe
            if (!result.Passed)
            {
                _logger?.LogWarning("Validation failed at {ValidatorName}: {Reason}",
                    validator.Name, result.Reason);

                return new ValidationResult
                {
                    Passed = false,
                    Reason = result.Reason,
                    RemediationHint = result.RemediationHint,
                    ValidatorName = validator.Name,
                    SafetyScore = result.SafetyScore,
                    Warnings = allWarnings
                };
            }

            _logger?.LogDebug("Validator {ValidatorName} passed with score {Score}",
                validator.Name, result.SafetyScore);
        }

        // All validators passed
        plan.IsValidated = true;
        plan.SafetyScore = lowestSafetyScore;

        _logger?.LogInformation("Validation pipeline passed for plan {PlanId} with final safety score {Score}",
            plan.Id, lowestSafetyScore);

        return new ValidationResult
        {
            Passed = true,
            ValidatorName = "ValidationPipeline",
            SafetyScore = lowestSafetyScore,
            Warnings = allWarnings
        };
    }
}
