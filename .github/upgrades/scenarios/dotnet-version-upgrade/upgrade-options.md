# Upgrade Options — vr

Assessment: 1 WPF project (net48 → net10.0-windows), 19 issues (12 mandatory), no NuGet packages, legacy configuration detected.

## Strategy

### Upgrade Strategy
Single .NET Framework project — All-at-Once is the correct strategy; there is no dependency graph to manage.

| Value | Description |
|-------|-------------|
| **All-at-Once** (selected) | Upgrade the single project in one pass. Fastest approach with no multi-targeting overhead. |

## Project Structure

### Project Approach
WPF desktop application targeting .NET Framework — in-place migration replaces the target framework directly in the existing project.

| Value | Description |
|-------|-------------|
| **In-place** (selected) | Replace net48 with net10.0-windows and fix breaking changes directly. Clean migration in one pass. |

## Compatibility

### Unsupported API Handling
10 binary-incompatible and 2 source-incompatible APIs detected in the assessment — inline fixes keep the project in a clean state with no deferred work.

| Value | Description |
|-------|-------------|
| **Fix Inline** (selected) | Resolve every API change in the same task, including complex ones. No stubs or deferred work. |
| Defer Complex Changes | Apply simple replacements now; generate stub comments for complex changes and resolve them in a follow-up subtask. |

## Modernization

### Configuration Migration
`App.config` exists and the assessment flags Legacy Configuration System issues — auto-migration converts it to `appsettings.json` and `IConfiguration`.

| Value | Description |
|-------|-------------|
| **Auto-migrate to .NET Core Configuration** (selected) | Automatically converts App.config to appsettings.json and updates code to IConfiguration. |
| Manual Migration with Mapping Document | Generates a detailed settings mapping before migrating. Useful for complex or encrypted configs. |

### Nullable Reference Types
Single small project (7 files) targeting net10.0 — leaving disabled is the safe default given the existing 12 mandatory breaking changes already requiring attention.

| Value | Description |
|-------|-------------|
| **Leave Disabled** (selected) | Does not enable nullable. Maintain existing null handling; enable as a separate effort after migration. |
| Enable Nullable Reference Types | Adds `<Nullable>enable</Nullable>` to the project. Enables compile-time null safety but will surface warnings requiring code updates. |
