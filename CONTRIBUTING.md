# Contributing to CleanSpace

Thank you for your interest in contributing! CleanSpace is built with safety as the top priority, so all contributions must adhere to our safety-first principles.

## Getting Started

1. Fork the repository
2. Clone your fork: `git clone https://github.com/yourusername/CleanSpace.git`
3. Create a feature branch: `git checkout -b feature/your-feature-name`
4. Make your changes
5. Test thoroughly
6. Submit a pull request

## Development Setup

### Prerequisites
- Windows 10/11
- .NET 8 SDK
- Visual Studio 2022 or VS Code with C# extension
- Git

### Building
```bash
dotnet restore
dotnet build
dotnet test
```

### Running
```bash
dotnet run --project CleanSpace.Desktop
```

## Contribution Guidelines

### Safety-Critical Code

Code in these areas requires extra scrutiny:

- **Validation Pipeline**: All validators must fail safely
- **File Executor**: File operations must be atomic and reversible
- **Template Registry**: New templates must be thoroughly reviewed
- **System Path Detection**: Must never miss a protected path

### Code Standards

1. **Follow existing patterns**: Use the established architecture
2. **Add tests**: All new features must have unit tests
3. **Document safety**: Explain why code is safe in comments
4. **Error handling**: Always fail safely, never destructively

### Adding a New Validator

```csharp
public class MyValidator : IValidator
{
    public string Name => "MyValidator";

    public ValidationResult Validate(Plan plan)
    {
        // 1. Check for unsafe condition
        if (/* unsafe */)
        {
            return ValidationResult.Fail(
                "Clear explanation of why it failed",
                "How to fix it",
                Name,
                safetyScore: 0
            );
        }

        // 2. Return success
        return ValidationResult.OK(Name, 100);
    }
}
```

Then register in `CleanSpaceService`:
```csharp
var validators = new List<IValidator>
{
    // ... existing validators
    new MyValidator(),
};
```

### Adding a New Template

1. Define the template in `TemplateRegistry.cs`:
```csharp
["my_template"] = new RuleTemplate
{
    Id = "my_template",
    Name = "My Template",
    Description = "What it does",
    AllowedPatterns = new[] { "*.txt" },
    RequiredDestinationPrefix = "{UserProfile}",
    MaxFileCount = 1000,
    AllowDelete = false,
    BlockedExtensions = SystemAndExecutableExtensions
}
```

2. Add tests to verify safety constraints
3. Document in README

### Testing Requirements

All pull requests must include:

1. **Unit tests** for new functionality
2. **Integration tests** if touching file operations
3. **Safety tests** verifying fail-safe behavior

### Example Test

```csharp
[Fact]
public void SystemPathsValidator_BlocksWindowsDirectory()
{
    var plan = new Plan
    {
        BasePath = @"C:\Windows",
        // ...
    };

    var validator = new SystemPathsValidator();
    var result = validator.Validate(plan);

    Assert.False(result.Passed);
    Assert.Contains("blocked", result.Reason.ToLower());
}
```

## Pull Request Process

1. **Update documentation**: If your PR changes behavior, update README
2. **Add changelog entry**: Document your change
3. **Ensure tests pass**: All tests must pass
4. **Request review**: Tag maintainers for review
5. **Address feedback**: Make requested changes
6. **Squash commits**: Keep history clean

## Code Review Checklist

Reviewers will check:

- [ ] Does this maintain safety guarantees?
- [ ] Are there tests?
- [ ] Is error handling appropriate?
- [ ] Are paths canonicalized?
- [ ] Are system directories protected?
- [ ] Is the validation pipeline intact?
- [ ] Are file operations atomic?
- [ ] Is there proper logging?

## Areas Needing Help

### High Priority
- Offline LLM integration (Phi-4 Mini)
- Enhanced conflict resolution
- Performance optimization for large directories
- Cross-drive operation improvements

### Medium Priority
- Additional templates
- UI enhancements
- Better dry-run visualization
- Scheduled cleanup

### Low Priority
- Cloud sync integration
- Voice commands
- Mobile app

## Security Issues

**Do not open public issues for security vulnerabilities.**

Email: security@cleanspace.app (or create private issue)

## Questions?

- Open a discussion on GitHub
- Check existing issues
- Read the ARCHITECTURE.md

## License

By contributing, you agree that your contributions will be licensed under the MIT License.

---

Thank you for helping make CleanSpace safer and better! 🚀
