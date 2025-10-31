namespace CleanSpace.Core.Validation.Validators;

using CleanSpace.Core.Models;

/// <summary>
/// Validator #4: Volume-constrained moves check
/// Ensures atomic operations stay within same volume; flags cross-volume as higher risk
/// </summary>
public class VolumeConstraintValidator : IValidator
{
    public string Name => "VolumeConstraintValidator";

    public ValidationResult Validate(Plan plan)
    {
        int crossVolumeCount = 0;
        var warnings = new List<ValidationWarning>();

        foreach (var file in plan.Files)
        {
            try
            {
                var sourceRoot = Path.GetPathRoot(file.SourcePath);
                var destRoot = Path.GetPathRoot(file.DestinationPath);

                if (!string.Equals(sourceRoot, destRoot, StringComparison.OrdinalIgnoreCase))
                {
                    crossVolumeCount++;
                    file.IsCrossVolume = true;

                    // Cross-volume operations cannot use atomic rename
                    warnings.Add(new ValidationWarning(
                        $"Cross-volume move detected: {file.SourcePath} ({sourceRoot}) → {file.DestinationPath} ({destRoot}). " +
                        "Will use copy-verify-delete instead of atomic rename.",
                        WarningSeverity.Medium
                    ));
                }
                else
                {
                    file.VolumeRoot = sourceRoot;
                }
            }
            catch (Exception ex)
            {
                return ValidationResult.Fail(
                    $"Error analyzing volume for file '{file.SourcePath}': {ex.Message}",
                    "Check that file paths are valid",
                    Name
                );
            }
        }

        // Calculate safety score impact
        int safetyScore = 100 - (crossVolumeCount * 5); // -5 points per cross-volume operation
        safetyScore = Math.Max(safetyScore, 60); // Minimum score of 60

        if (crossVolumeCount > 0)
        {
            return new ValidationResult
            {
                Passed = true,
                ValidatorName = Name,
                SafetyScore = safetyScore,
                Warnings = warnings
            };
        }

        return ValidationResult.OK(Name, 100);
    }
}
