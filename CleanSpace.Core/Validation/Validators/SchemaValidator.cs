namespace CleanSpace.Core.Validation.Validators;

using CleanSpace.Core.Models;

/// <summary>
/// Validator #1: Schema and version check
/// Ensures plan has valid structure and required fields
/// </summary>
public class SchemaValidator : IValidator
{
    public string Name => "SchemaValidator";

    public ValidationResult Validate(Plan plan)
    {
        // Check required fields
        if (string.IsNullOrWhiteSpace(plan.BasePath))
        {
            return ValidationResult.Fail(
                "Plan must have a valid BasePath",
                "Ensure the plan specifies a base directory",
                Name
            );
        }

        if (plan.Rules == null || !plan.Rules.Any())
        {
            return ValidationResult.Fail(
                "Plan must contain at least one rule",
                "Add organization rules to the plan",
                Name
            );
        }

        // Validate each rule
        foreach (var rule in plan.Rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Pattern))
            {
                return ValidationResult.Fail(
                    "All rules must have a valid Pattern",
                    "Specify file patterns (e.g., *.jpg, *.pdf)",
                    Name
                );
            }

            if (string.IsNullOrWhiteSpace(rule.Target))
            {
                return ValidationResult.Fail(
                    "All rules must have a valid Target destination",
                    "Specify target folder for organized files",
                    Name
                );
            }

            // Validate pattern safety
            if (rule.Pattern.Contains("..") || rule.Pattern.Contains(":\\"))
            {
                return ValidationResult.Fail(
                    $"Invalid pattern '{rule.Pattern}' contains path traversal or absolute path",
                    "Use simple patterns like *.jpg or invoice_*.pdf",
                    Name
                );
            }
        }

        // Check execution mode
        if (!Enum.IsDefined(typeof(ExecutionMode), plan.ExecutionMode))
        {
            return ValidationResult.Fail(
                "Invalid execution mode",
                "Use PreviewOnly, DryRun, or Active",
                Name
            );
        }

        return ValidationResult.OK(Name, 100);
    }
}
