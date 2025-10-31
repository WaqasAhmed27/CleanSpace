namespace CleanSpace.Core.Validation.Validators;

using CleanSpace.Core.Models;

/// <summary>
/// Validator #8: Content-type verification
/// Prevents type-confusion attacks (e.g., malware.jpg.exe)
/// Verifies file magic bytes match declared extensions for image/document patterns
/// </summary>
public class ContentTypeValidator : IValidator
{
    public string Name => "ContentTypeValidator";

    // File type magic bytes (first few bytes of file)
    private static readonly Dictionary<string, byte[][]> MagicBytes = new()
    {
        [".jpg"] = new[] { new byte[] { 0xFF, 0xD8, 0xFF } },
        [".jpeg"] = new[] { new byte[] { 0xFF, 0xD8, 0xFF } },
        [".png"] = new[] { new byte[] { 0x89, 0x50, 0x4E, 0x47 } },
        [".gif"] = new[] { new byte[] { 0x47, 0x49, 0x46, 0x38 } },
        [".pdf"] = new[] { new byte[] { 0x25, 0x50, 0x44, 0x46 } },
        [".zip"] = new[] { new byte[] { 0x50, 0x4B, 0x03, 0x04 }, new byte[] { 0x50, 0x4B, 0x05, 0x06 } },
        [".exe"] = new[] { new byte[] { 0x4D, 0x5A } }, // MZ header
        [".dll"] = new[] { new byte[] { 0x4D, 0x5A } },
    };

    private static readonly string[] ExtensionsToVerify = new[]
    {
        ".jpg", ".jpeg", ".png", ".gif", ".pdf", ".zip"
    };

    public ValidationResult Validate(Plan plan)
    {
        var warnings = new List<ValidationWarning>();
        int suspiciousCount = 0;

        foreach (var file in plan.Files)
        {
            // Check for double extensions (e.g., .jpg.exe)
            var fileName = file.FileName.ToLowerInvariant();
            if (HasDoubleExtension(fileName))
            {
                return ValidationResult.Fail(
                    $"File '{file.FileName}' has suspicious double extension",
                    "Remove files with double extensions (possible malware disguise)",
                    Name,
                    safetyScore: 0
                );
            }

            // If file extension is in verification list, check magic bytes
            var extension = file.Extension.ToLowerInvariant();
            if (ExtensionsToVerify.Contains(extension))
            {
                // Only verify if file exists and is accessible
                if (File.Exists(file.SourcePath))
                {
                    try
                    {
                        if (!VerifyFileMagicBytes(file.SourcePath, extension))
                        {
                            suspiciousCount++;
                            warnings.Add(new ValidationWarning(
                                $"File '{file.FileName}' extension '{extension}' does not match file content (magic bytes mismatch)",
                                WarningSeverity.High
                            ));

                            // If it's actually an executable, block
                            if (IsExecutable(file.SourcePath))
                            {
                                return ValidationResult.Fail(
                                    $"File '{file.FileName}' is an executable disguised with extension '{extension}'",
                                    "Remove disguised executables from the plan",
                                    Name,
                                    safetyScore: 0
                                );
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        warnings.Add(new ValidationWarning(
                            $"Could not verify file type for '{file.FileName}': {ex.Message}",
                            WarningSeverity.Low
                        ));
                    }
                }
            }
        }

        int safetyScore = 100 - (suspiciousCount * 10);
        safetyScore = Math.Max(safetyScore, 70);

        if (warnings.Any())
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

    private bool HasDoubleExtension(string fileName)
    {
        // Check for patterns like .jpg.exe, .pdf.bat, etc.
        var dangerousExtensions = new[] { ".exe", ".bat", ".cmd", ".com", ".scr", ".vbs", ".ps1" };

        foreach (var ext in dangerousExtensions)
        {
            if (fileName.EndsWith(ext) && fileName.Count(c => c == '.') > 1)
            {
                return true;
            }
        }

        return false;
    }

    private bool VerifyFileMagicBytes(string filePath, string extension)
    {
        if (!MagicBytes.TryGetValue(extension, out var expectedMagicBytes))
        {
            return true; // No verification data available
        }

        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var maxLength = expectedMagicBytes.Max(b => b.Length);
            var buffer = new byte[maxLength];
            var bytesRead = fs.Read(buffer, 0, maxLength);

            // Check if any of the expected magic byte patterns match
            foreach (var magic in expectedMagicBytes)
            {
                if (bytesRead >= magic.Length)
                {
                    bool matches = true;
                    for (int i = 0; i < magic.Length; i++)
                    {
                        if (buffer[i] != magic[i])
                        {
                            matches = false;
                            break;
                        }
                    }
                    if (matches) return true;
                }
            }

            return false;
        }
        catch
        {
            return true; // If we can't read, don't fail validation
        }
    }

    private bool IsExecutable(string filePath)
    {
        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var buffer = new byte[2];
            fs.Read(buffer, 0, 2);

            // Check for MZ header (Windows executable)
            return buffer[0] == 0x4D && buffer[1] == 0x5A;
        }
        catch
        {
            return false;
        }
    }
}
