# CleanSpace - Automatic File Sorter (AFS)

**Version:** 1.2 (Hybrid AI Implementation)
**Platform:** Windows (.NET 8)
**Status:** Alpha - MVP Implementation Complete

## 🎯 Overview

CleanSpace is an AI-powered Windows desktop application that automatically organizes, declutters, and maintains your file system with safety and transparency as top priorities. It combines the intelligence of Google Gemini 2.5 Flash with robust local execution safeguards to provide smart file organization without compromising user control.

### Key Features

- ✅ **AI-Powered Planning**: Natural language chat interface powered by Gemini 2.5 Flash
- ✅ **8-Stage Validation Pipeline**: Comprehensive safety checks before any file operation
- ✅ **Template-Based Safety**: All AI plans constrained to pre-vetted safe templates
- ✅ **Dry-Run Mode**: Preview operations before execution
- ✅ **Atomic Transactions**: Per-volume staging with rollback capability
- ✅ **Operation Logging**: SQLite-based history with one-click undo
- ✅ **Safety Scoring**: Quantified risk assessment (0-100) for every operation
- ✅ **System Protection**: Automatic blocking of system directories and protected files

## 🏗️ Architecture

### Hybrid AI Model: Cloud Planner + Local Executor

```
┌─────────────────────────────┐
│   User Intent (Chat)        │
└──────────┬──────────────────┘
           │
           ▼
┌─────────────────────────────┐
│  Gemini 2.5 Flash (Cloud)   │◄─── Only metadata sent
│  - Analyzes user intent     │     (paths, sizes, types)
│  - Generates organization   │     NO file content!
│    plan (JSON)              │
└──────────┬──────────────────┘
           │ Unvalidated Plan
           ▼
┌─────────────────────────────┐
│  VALIDATION PIPELINE        │◄─── Mandatory Gate
│  ✓ Schema Check             │
│  ✓ Template Whitelist       │
│  ✓ Path Canonicalization    │
│  ✓ Volume Constraints       │
│  ✓ System Paths Block       │
│  ✓ Safety Score             │
│  ✓ Offline Source Lock      │
│  ✓ Content-Type Verify      │
└──────────┬──────────────────┘
           │ Validated Plan
           ▼
┌─────────────────────────────┐
│  File Scanner               │
│  - Scans directories        │
│  - Matches patterns         │
│  - Populates file list      │
└──────────┬──────────────────┘
           │
           ▼
┌─────────────────────────────┐
│  Dry-Run Preview (UI)       │
│  - Before/After view        │
│  - Risk badges              │
│  - Safety score             │
└──────────┬──────────────────┘
           │ User Confirms
           ▼
┌─────────────────────────────┐
│  File Executor (Local)      │
│  - Per-volume staging       │
│  - Atomic operations        │
│  - Hash verification        │
└──────────┬──────────────────┘
           │
           ▼
┌─────────────────────────────┐
│  SQLite Operation Log       │
│  - Full history             │
│  - Rollback capability      │
└─────────────────────────────┘
```

## 🚀 Getting Started

### Prerequisites

- Windows 10/11
- .NET 8 SDK
- Google Gemini API key ([Get one here](https://makersuite.google.com/app/apikey))

### Building the Project

```bash
# Clone the repository
git clone https://github.com/yourusername/CleanSpace.git
cd CleanSpace

# Build the solution
dotnet build

# Run the application
dotnet run --project CleanSpace.Desktop
```

### First Run Setup

1. Launch CleanSpace
2. Click **Settings** (⚙️)
3. Enter your Gemini API key
4. Click **Save**

## 📖 Usage

### Quick Actions

Use the sidebar buttons for common tasks:
- **📁 Organize Desktop**: Sort desktop files by type
- **📥 Organize Downloads**: Clean up downloads folder
- **📄 Organize Documents**: Organize documents by date

### Chat Interface

Talk naturally to the AI assistant:

```
"Organize my desktop by file type"
"Sort my downloads folder and archive files older than 6 months"
"Group my photos by year"
"Clean up my documents"
```

### Execution Flow

1. **Ask**: Describe what you want to organize
2. **Review**: AI generates a plan, system validates it
3. **Preview**: See exactly what will happen (safety score, file list)
4. **Execute**:
   - **Dry Run**: Simulate operations (no files touched)
   - **Execute Now**: Perform actual file moves

## 🔒 Safety Features

### 8-Stage Validation Pipeline

Every plan passes through these validators:

1. **SchemaValidator**: Ensures valid structure and required fields
2. **TemplateWhitelistValidator**: Maps to pre-approved safe templates only
3. **PathCanonicalizationValidator**: Validates paths within user directories
4. **VolumeConstraintValidator**: Checks for cross-volume operations
5. **SystemPathsValidator**: Blocks system directories and protected folders
6. **SafetyScoreValidator**: Calculates quantified risk (0-100)
7. **OfflineSourceValidator**: Blocks execution from offline LLM plans
8. **ContentTypeValidator**: Verifies file types match extensions

### Protected Locations

CleanSpace **NEVER** accesses:
- `C:\Windows`
- `C:\Program Files`
- `C:\ProgramData`
- `AppData` folders
- `.git`, `node_modules`, system folders
- Hidden or protected system files

### Blocked File Types

Never organizes:
- `.exe`, `.dll`, `.sys` (executables)
- `.bat`, `.cmd`, `.ps1` (scripts)
- `.vbs`, `.reg` (system scripts)
- Any file with double extensions (`.jpg.exe`)

### Safety Score Thresholds

- **80-100**: Auto-approved for execution ✅
- **60-79**: Requires explicit confirmation ⚠️
- **Below 60**: Blocked ❌

## 📂 Project Structure

```
CleanSpace/
├── CleanSpace.Core/              # Core business logic
│   ├── Models/                   # Domain models
│   │   ├── Plan.cs
│   │   ├── Rule.cs
│   │   ├── FileItem.cs
│   │   └── ValidationResult.cs
│   ├── Validation/               # 8-stage validation pipeline
│   │   ├── ValidationPipeline.cs
│   │   └── Validators/           # Individual validators
│   ├── Templates/                # Safe template registry
│   │   └── TemplateRegistry.cs
│   ├── Execution/                # File operation engine
│   │   └── FileExecutor.cs
│   ├── Storage/                  # SQLite persistence
│   │   ├── SqliteOperationLogRepository.cs
│   │   └── RollbackManager.cs
│   ├── Safety/                   # Safety systems
│   │   ├── PermissionChecker.cs
│   │   └── FileScanner.cs
│   └── Services/                 # Orchestration
│       ├── CleanSpaceService.cs
│       ├── GeminiPlannerService.cs
│       └── ConfigurationService.cs
├── CleanSpace.Desktop/           # WPF UI
│   ├── MainWindow.xaml
│   └── SettingsWindow.xaml
├── CleanSpace.Tests/             # Unit tests
└── README.md
```

## 🧪 Testing

```bash
# Run all tests
dotnet test

# Run with coverage
dotnet test /p:CollectCoverage=true
```

## 🛠️ Technology Stack

- **Framework**: .NET 8 (Windows)
- **UI**: WPF (Windows Presentation Foundation)
- **AI**: Google Gemini 2.5 Flash API
- **Database**: SQLite (operation logging)
- **Logging**: Microsoft.Extensions.Logging

## 📊 Safety Metrics

### Safety Score Calculation

```
Score = 100
  - (10 × deletionCount)
  - (5 × crossVolumeCount)
  - (3 × systemProximityScore)
  - (2 × fileCountOver1000)
  + (5 × dryRunBonus)
```

### Risk Levels

- 🟢 **Safe**: Normal moves within user folders
- 🟡 **Moderate**: Cross-volume or large operations
- 🟠 **High**: Near system paths or deletions
- 🔴 **Critical**: Blocked operation

## 🔄 Rollback

All executed operations are logged and can be rolled back:

1. View **History** in sidebar
2. Select a session
3. Click **Rollback**
4. Files are restored to original locations

⚠️ **Note**: Cross-volume operations cannot be atomically rolled back.

## 📝 Configuration

Configuration stored in:
```
%LOCALAPPDATA%\CleanSpace\config.json
```

Database location:
```
%LOCALAPPDATA%\CleanSpace\operations.db
```

## 🚧 Roadmap

### Alpha (Current)
- [x] Core validation pipeline
- [x] Template-based safety
- [x] Gemini integration
- [x] Basic WPF UI
- [x] SQLite logging

### Beta
- [ ] Offline LLM support (Phi-4 Mini)
- [ ] Enhanced UI with visualizations
- [ ] Scheduled cleanups
- [ ] Custom template creation

### v1.0
- [ ] Full rollback recovery
- [ ] Advanced conflict resolution
- [ ] Multi-folder operations
- [ ] Comprehensive testing

### v1.1+
- [ ] Voice command support
- [ ] Cloud sync (OneDrive, Google Drive)
- [ ] Adaptive learning
- [ ] Mobile companion app

## 🤝 Contributing

Contributions welcome! Please:
1. Fork the repository
2. Create a feature branch
3. Add tests for new functionality
4. Submit a pull request

## 📄 License

MIT License - see LICENSE file

## ⚠️ Disclaimer

CleanSpace is designed with safety as the top priority, but:
- Always test with dry-run first
- Keep backups of important files
- Review the preview before executing
- Use at your own risk

## 🙏 Acknowledgments

- Google Gemini API for AI planning
- Multi-AI collaborative design (Claude, GPT, Gemini)
- .NET and WPF communities

## 📞 Support

- **Issues**: [GitHub Issues](https://github.com/yourusername/CleanSpace/issues)
- **Discussions**: [GitHub Discussions](https://github.com/yourusername/CleanSpace/discussions)

---

**Built with safety, powered by AI, controlled by you.** 🚀
