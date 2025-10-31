namespace CleanSpace.Core.Validation;

using CleanSpace.Core.Models;

/// <summary>
/// Base interface for all validation pipeline stages
/// Each validator is a synchronous, deterministic gate
/// </summary>
public interface IValidator
{
    /// <summary>Validator name for diagnostics</summary>
    string Name { get; }

    /// <summary>
    /// Validate a plan. Return OK to pass, or Fail to block execution.
    /// </summary>
    ValidationResult Validate(Plan plan);
}
