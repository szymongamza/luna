# Repository Guidelines

## Project Structure and Module Organization

Luna is a planned C# desktop application for reviewing GitHub pull requests on Omarchy Linux and Windows 11. Read `PLAN.md` before contributing. It defines the architecture, implementation phases, and verification steps. The solution and projects have yet to be created.

Follow the planned layout under `Luna.slnx`:

- Keep GitHub integration, worktree management, session storage, parsing, and review logic in `src/Luna.Core/`.
- Put Avalonia views, view models, and theme integration in `src/Luna.Desktop/`. Use `CommunityToolkit.Mvvm` for bindings and commands.
- Place xUnit tests in `tests/Luna.Core.Tests/`.

## Build, Test, and Development Commands

Once the projects exist, install the .NET 11 SDK and run these commands from the repository root.

- `dotnet build` builds the solution.
- `dotnet test --verbosity normal` runs the test suite with detailed progress.
- `dotnet run --project src/Luna.Desktop` launches the desktop app.

## Coding Style and Naming Conventions

Use four spaces for C# indentation, PascalCase for types and public members, and camelCase for parameters and local variables. Match filenames to types, such as `ReviewEngine.cs`. Prefix interfaces with `I` and implement AI integrations through `IAiCliProvider`.

## Testing Guidelines

Name test classes and files after the component, such as `DiffParserTests.cs`. Cover renamed files, binary diffs, and unusually long lines. Use a fake AI provider to test phase transitions and cancellation without invoking a live CLI.

Verify that switching pull requests never mixes sessions and that a changed `headRefOid` triggers drift detection. Check that publishing requires explicit confirmation.

## Commits and Pull Requests

No Git history is available in this checkout. As a starting convention, use short imperative subjects such as `Handle renamed files in DiffParser`.

Describe the behavior change, link any relevant issue or roadmap phase, and list checks performed. For UI changes, include screenshots and identify which operating systems you tested.
