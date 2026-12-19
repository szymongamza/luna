# Luna

Luna is a .NET 11 and Avalonia desktop app for reviewing GitHub pull requests. It opens with three offline samples. You can also browse real GitHub.com pull requests through the GitHub CLI. This version does not invoke AI providers or publish reviews.

## Run locally

Install the SDK specified in `global.json`. The first restore needs NuGet access.

```sh
dotnet restore Luna.slnx
dotnet build Luna.slnx --no-restore
dotnet test Luna.slnx --no-build
dotnet run --project src/Luna.Desktop --no-build
```

## Browse a repository

1. Install GitHub CLI and sign in using `gh auth login`. Luna uses the active GitHub.com account.
2. Enter `owner/repo`, optionally record a local clone path, and choose **Load / Refresh**. A successful load saves the mapping when the window closes. This version does not access the clone.
3. Pick an open PR, choose a changed file, then select a line to pin it in the review pane. Deletions use the old line number. Additions and context use the new number. Switching files or PRs clears the pin.
4. Refresh manually to check for changes. If a revision changes during download, refresh again. Choose **Samples** to return to offline data.

The list accepts up to 10,000 open PRs. Each CLI output stream is limited to 8,388,608 characters. Luna reports oversized responses and marks incomplete diffs.

## Desktop checks

Drag either divider or focus it and use the arrow keys. Close and reopen Luna to check the saved widths. Narrow windows clamp both panes to leave room for the diff.

On Linux, switch Omarchy themes while Luna is open to check live updates. With no valid palette Luna follows the platform theme. On Windows 11 switch the OS color mode. Headless tests cannot establish GPU acceleration. Check the active Skia rendering backend on both target desktops before signing off Milestone 1.

## Local data

Luna stores settings under `$XDG_DATA_HOME/luna` (default `~/.local/share/luna`) or `%LOCALAPPDATA%\Luna`. Treat review data as private because drafts and findings may contain code. Back up unreadable settings before moving them aside to reset defaults.

See [PLAN.md](PLAN.md) for the remaining GitHub, Claude CLI, Codex CLI and publishing milestones.
