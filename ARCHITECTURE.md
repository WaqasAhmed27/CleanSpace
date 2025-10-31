# CleanSpace Architecture

## Design Principles

1. **Safety First**: Every design decision prioritizes preventing data loss
2. **Fail-Safe**: Systems fail safely, never destructively
3. **Transparency**: Users see exactly what will happen before it happens
4. **Auditability**: Every operation is logged and reversible
5. **Zero Trust**: AI-generated plans are treated as untrusted until validated

## Core Components

### 1. Validation Pipeline

**Purpose**: Mandatory gate between AI planning and file execution

**Design Pattern**: Chain of Responsibility + Fail-Fast

```csharp
public interface IValidator
{
    string Name { get; }
    ValidationResult Validate(Plan plan);
}

public class ValidationPipeline
{
    public ValidationResult RunPlanValidation(Plan plan)
    {
        foreach (var validator in _validators)
        {
            var result = validator.Validate(plan);
            if (!result.Passed)
                return result; // Short-circuit on failure
        }
        return ValidationResult.OK();
    }
}
```

**Validators Execution Order**:

1. **SchemaValidator**: Structure validation (fast, deterministic)
2. **TemplateWhitelistValidator**: Security gate (blocks novel attacks)
3. **PathCanonicalizationValidator**: Path safety (prevents traversal)
4. **VolumeConstraintValidator**: Performance implications
5. **SystemPathsValidator**: System protection (critical)
6. **SafetyScoreValidator**: Risk quantification
7. **OfflineSourceValidator**: Source trust validation
8. **ContentTypeValidator**: Content verification (slowest)

### 2. Template Registry

**Purpose**: Constrain AI creativity to pre-vetted safe operations

**Why Templates?**
- AI can generate infinite variations
- Not all variations are safe
- Templates provide a "safe sandbox" for AI planning
- Reduces attack surface dramatically

**Template Structure**:
```csharp
public class RuleTemplate
{
    public string Id { get; init; }
    public string[] AllowedPatterns { get; init; }
    public string RequiredDestinationPrefix { get; init; }
    public int MaxFileCount { get; init; }
    public bool AllowDelete { get; init; }
    public string[] BlockedExtensions { get; init; }
}
```

**Available Templates**:
- `organize_by_extension`: Basic file type sorting
- `organize_documents`: Document-specific organization
- `organize_media`: Photos/videos with size limits
- `archive_by_date`: Time-based archival (90+ days only)
- `cleanup_downloads`: Downloads folder cleanup
- `organize_desktop`: Desktop decluttering
- `archive_old_projects`: Project archival (180+ days)
- `deduplicate_files`: Duplicate detection (quarantine mode)

### 3. File Executor

**Purpose**: Safely execute validated plans with atomic guarantees

**Execution Strategy**: Per-Volume Staging

```
Same-Volume Operations (Fast, Atomic):
1. Move files to temp staging: _afs_temp/{sessionId}/
2. All moves succeed → atomic rename to final destination
3. Any move fails → rollback all from temp to original

Cross-Volume Operations (Slower, Copy-Verify-Delete):
1. Copy file to destination
2. Verify hash matches
3. Delete original only if verified
4. No atomic rollback possible
```

**Why Per-Volume Staging?**
- NTFS guarantees atomic rename within same volume
- Staging allows "all-or-nothing" transactionality
- Temp folder on same volume = fast operations
- Failures don't leave files in limbo

**Code Structure**:
```csharp
public async Task<ExecutionResult> ExecutePlanAsync(Plan plan, bool dryRun)
{
    // Group by volume
    var volumeGroups = plan.Files.GroupBy(f => GetVolumeRoot(f.SourcePath));

    foreach (var volGroup in volumeGroups)
    {
        // Stage 1: Move to temp (atomic on same volume)
        // Stage 2: Rename temp → final (atomic)
        // On failure: Rollback from temp → original
    }

    // Handle cross-volume separately
}
```

### 4. Storage Layer

**Purpose**: Persistent operation logging for history and rollback

**Technology**: SQLite (file-based, no server required)

**Schema**:
```sql
CREATE TABLE OperationLogs (
    Id INTEGER PRIMARY KEY,
    SessionId TEXT NOT NULL,
    OperationId TEXT UNIQUE NOT NULL,
    SourcePath TEXT NOT NULL,
    TempPath TEXT,
    DestinationPath TEXT NOT NULL,
    HashBefore TEXT,
    HashAfter TEXT,
    Status INTEGER NOT NULL,
    CanRollback INTEGER NOT NULL
);
```

**Rollback Logic**:
1. Query for completed operations in session
2. Filter for `CanRollback = 1`
3. Execute in reverse order (most recent first)
4. Move files: destination → original
5. Verify hash matches `HashBefore`
6. Update status to `RolledBack`

### 5. Gemini Integration

**Purpose**: Convert natural language → structured plans

**API Flow**:
```
User: "Organize my desktop by file type"
         ↓
System Prompt: (safety rules + template list)
         ↓
Gemini API: Generates JSON plan
         ↓
Parse JSON → Plan object
         ↓
Validation Pipeline: (blocks if unsafe)
```

**Safety Measures**:
- Low temperature (0.2) for consistent outputs
- System prompt includes safety rules
- Only template IDs in output
- All patterns must match template allowlist
- No file content sent (only metadata)

**Privacy Mode** (future):
```json
{
  "files": [
    {"hash": "a3f5b...", "type": "jpg", "size": 2048000}
  ]
}
```

### 6. Safety System

**Components**:
- **PermissionChecker**: Validates read/write access before operations
- **FileScanner**: Recursively scans directories with safety checks
- **SystemPathsValidator**: Dynamic system path detection

**System Path Detection**:
```csharp
private static readonly string[] BlockedPaths = new[]
{
    @"C:\Windows",
    @"C:\Program Files",
    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
    // ... dynamic detection
};
```

**Permission Checking**:
```csharp
public bool HasWriteAccess(string directoryPath)
{
    try
    {
        // Try to create test file
        var testFile = Path.Combine(directoryPath, $".afs_permission_test_{Guid.NewGuid():N}");
        File.WriteAllText(testFile, "test");
        File.Delete(testFile);
        return true;
    }
    catch (UnauthorizedAccessException)
    {
        return false;
    }
}
```

## Data Flow

### Plan Processing Pipeline

```
User Input
    ↓
Gemini API (or Manual)
    ↓
Raw Plan (JSON)
    ↓
Schema Validation ───► FAIL → Show Error
    ↓ PASS
Template Mapping ───► FAIL → Show Error
    ↓ PASS
File Scanner (populate Files list)
    ↓
Full Validation Pipeline ───► FAIL → Show Error
    ↓ PASS
Dry-Run Preview (UI)
    ↓ User Confirms
File Executor
    ↓
SQLite Logging
    ↓
Success/Rollback
```

### Error Handling

**Principle**: Fail loudly, recover gracefully

```
Validation Error → Stop immediately, show reason + remediation
Permission Error → Skip file, log warning, continue
Network Error → Fall back to manual mode
Corruption Error → Rollback entire session
```

## Security Considerations

### Threat Model

**Trusted**:
- User
- Local filesystem
- .NET runtime

**Untrusted**:
- AI output (Gemini or local LLM)
- Network (API responses)
- File extensions (can be forged)

### Mitigations

1. **Template Whitelist**: AI cannot suggest novel dangerous patterns
2. **Path Canonicalization**: Prevents `../../../` traversal
3. **Content-Type Verification**: Detects `.jpg.exe` disguises
4. **System Path Blocking**: Dynamic detection of protected folders
5. **Permission Checking**: Pre-flight checks before operations
6. **Hash Verification**: Detects corruption during operations
7. **Operation Logging**: Forensic audit trail

### Attack Scenarios & Defenses

| Attack | Defense |
|--------|---------|
| AI suggests organizing `C:\Windows` | SystemPathsValidator blocks |
| AI suggests pattern `*.exe` | TemplateWhitelistValidator rejects |
| User types malicious prompt | Template constraints prevent execution |
| Malware disguised as `.jpg.exe` | ContentTypeValidator detects |
| Path traversal `../../System32` | PathCanonicalizationValidator blocks |
| Corrupted file during move | Hash verification fails, rollback |

## Performance Considerations

### Optimization Strategies

1. **Lazy File Scanning**: Only scan when plan is validated
2. **Parallel Validation**: Independent validators can run concurrently (future)
3. **Incremental Hashing**: Only hash files during execution, not preview
4. **Database Indexing**: SQLite indexes on `SessionId` and `Status`
5. **Volume Grouping**: Process same-volume files together (faster)

### Bottlenecks

- **File Hashing**: O(n) in file size, mitigated by only hashing on execution
- **Cross-Volume Copy**: O(n) in file size, unavoidable
- **Directory Scanning**: O(n) in file count, mitigated by max file limits

## Testing Strategy

### Unit Tests

- Individual validators
- Template matching logic
- Path canonicalization
- Hash computation

### Integration Tests

- Full validation pipeline
- File executor with temp directories
- SQLite operations
- Rollback scenarios

### Chaos Tests

- Random process kills mid-operation
- Permission denied scenarios
- Disk full conditions
- Corrupt file handling

## Future Enhancements

### Planned

1. **Concurrent Validation**: Run independent validators in parallel
2. **Incremental Sync**: Only scan changed files
3. **Smart Conflict Resolution**: ML-based duplicate detection
4. **Background Worker**: Schedule operations during idle time
5. **Cloud Backup Integration**: OneDrive/Google Drive awareness

### Under Consideration

1. **Blockchain Logging**: Immutable audit trail
2. **Zero-Knowledge Proofs**: Prove operations without revealing paths
3. **Federated Learning**: Learn from user patterns privately

## Metrics & Monitoring

### Key Metrics

- Safety Score Distribution
- Validation Pass Rate
- Execution Success Rate
- Rollback Frequency
- Average Operation Time

### Logging Levels

- **Debug**: Validator decisions, file operations
- **Info**: Plan processing, execution start/end
- **Warning**: Permission issues, skipped files
- **Error**: Validation failures, execution errors

---

**Last Updated**: 2025-10-31
**Version**: Alpha 1.0
