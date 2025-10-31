namespace CleanSpace.Core.Validation.Validators;

using CleanSpace.Core.Models;
using CleanSpace.Core.Templates;

/// <summary>
/// Validator #2: Template whitelist mapping
/// Maps AI-generated plans to pre-vetted safe templates
/// CRITICAL: This prevents novel attack vectors by constraining AI output
/// </summary>
public class TemplateWhitelistValidator : IValidator
{
    public string Name => "TemplateWhitelistValidator";

    public ValidationResult Validate(Plan plan)
    {
        // If plan has a template ID, validate it exists
        if (!string.IsNullOrEmpty(plan.TemplateId))
        {
            var template = TemplateRegistry.FindMatchingTemplate(plan.TemplateId);
            if (template == null)
            {
                return ValidationResult.Fail(
                    $"Template '{plan.TemplateId}' not found in safe template registry",
                    "Use a recognized template ID from the template registry",
                    Name
                );
            }

            // Validate plan adheres to template constraints
            var templateValidation = ValidateAgainstTemplate(plan, template);
            if (!templateValidation.Passed)
            {
                return templateValidation;
            }
        }
        else
        {
            // No template ID - try to map to a template
            var matchedTemplate = TryMapToTemplate(plan);
            if (matchedTemplate == null)
            {
                return ValidationResult.Fail(
                    "Plan does not map to any safe template",
                    "Modify the plan to match one of the pre-approved templates",
                    Name,
                    safetyScore: 0
                );
            }

            plan.TemplateId = matchedTemplate.Id;
        }

        return ValidationResult.OK(Name, 95);
    }

    private ValidationResult ValidateAgainstTemplate(Plan plan, RuleTemplate template)
    {
        foreach (var rule in plan.Rules)
        {
            // Check pattern is in allowed list
            bool patternAllowed = template.AllowedPatterns.Contains("*.*") ||
                                  template.AllowedPatterns.Any(p => PatternMatches(rule.Pattern, p));

            if (!patternAllowed)
            {
                return ValidationResult.Fail(
                    $"Pattern '{rule.Pattern}' not allowed by template '{template.Name}'",
                    $"Use only allowed patterns: {string.Join(", ", template.AllowedPatterns)}",
                    Name
                );
            }

            // Check blocked extensions
            var extension = Path.GetExtension(rule.Pattern).ToLowerInvariant();
            if (!string.IsNullOrEmpty(extension) && template.BlockedExtensions.Contains(extension))
            {
                return ValidationResult.Fail(
                    $"Extension '{extension}' is blocked by template '{template.Name}'",
                    "Remove blocked extensions from the plan",
                    Name
                );
            }

            // Check destination prefix
            if (!rule.Target.Contains(template.RequiredDestinationPrefix.Replace("{UserProfile}", "")))
            {
                return ValidationResult.Fail(
                    $"Target '{rule.Target}' does not match required prefix '{template.RequiredDestinationPrefix}'",
                    "Ensure targets are within allowed user folders",
                    Name
                );
            }

            // Check delete permission
            if (rule.AllowDelete && !template.AllowDelete)
            {
                return ValidationResult.Fail(
                    $"Template '{template.Name}' does not allow file deletion",
                    "Remove delete permission from rules",
                    Name
                );
            }
        }

        // Check file count
        if (plan.Files.Count > template.MaxFileCount)
        {
            return ValidationResult.Fail(
                $"File count {plan.Files.Count} exceeds template maximum {template.MaxFileCount}",
                "Reduce the number of files or use a different template",
                Name
            );
        }

        return ValidationResult.OK(Name);
    }

    private RuleTemplate? TryMapToTemplate(Plan plan)
    {
        // Try to find best matching template based on rules
        foreach (var template in TemplateRegistry.GetAllTemplates())
        {
            var validation = ValidateAgainstTemplate(plan, template);
            if (validation.Passed)
            {
                return template;
            }
        }
        return null;
    }

    private bool PatternMatches(string pattern, string allowedPattern)
    {
        // Simple pattern matching - can be enhanced
        return pattern == allowedPattern ||
               (allowedPattern == "*.*" && !pattern.Contains(".."));
    }
}
