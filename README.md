# Luna

Luna is a .NET 11 desktop app built with Avalonia and AtomUI for reviewing GitHub pull requests. It opens with three offline samples. You can also browse real GitHub.com pull requests through the GitHub CLI. This version does not invoke AI providers or publish reviews.

![Luna showing a sample diff and a saved pin](docs/review.png)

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
2. Enter `owner/repo`, optionally record a local clone path, and choose **Load / Refresh**. A successful load saves the mapping when the window closes. Use **Settings → Find my repositories** to choose from up to 100 owned repositories.
3. Pick an open PR, choose a changed file, then select a line to pin it in the review pane. The green and red totals count additions and deletions in the selected file. Deletions use the old line number. Additions and context use the new number. Switching files or PRs clears the selection. Expand **File tree** to browse folders or toggle **Text** for selectable patch text.
4. Refresh manually to check for changes. If a revision changes during download, refresh again. Choose **Samples** to return to example data. Saved repositories continue to be monitored.

The list accepts up to 10,000 open PRs. Each CLI output stream is limited to 8,388,608 characters. Luna reports oversized responses and marks incomplete diffs.

## Prepare a review

- **Fast Review** opens a session for the downloaded diff without touching a clone.
- **Deep Review** requires Git and an absolute path to a trusted local clone with a matching GitHub `origin`. Luna verifies the fetched PR head and creates a detached worktree. The worktree shares Git metadata and clone configuration. Avoid untrusted clones.
- Select a changed line and choose **Save pin** to keep its location in the current review. Real sessions are scoped to the signed-in account, repository, PR, mode and revision. Samples stay in memory.
- Use **Settings → Managed worktrees** to inspect paths or remove a clean checkout. Luna preserves modified, untracked and ignored files. A new push requires a fresh review.

## Monitoring

Luna checks saved repositories every five minutes by default. Change the interval in **Settings** or forget a repository to stop monitoring it. Turn off both alert types to pause automatic refresh while the window is inactive. Close the app to stop polling entirely.

The first refresh establishes a silent baseline. New PRs and new commits on reviewed PRs have independent switches. Updates require a session that reached Verdict or was published. The verdict workflow is planned for a later milestone. Linux notifications use `notify-send`, and Windows uses Windows PowerShell with a notification area icon.

[View monitoring and repository settings in dark mode](docs/settings-dark.png)

## Desktop checks

Drag either divider or focus it and use the arrow keys. Close and reopen Luna to check the saved widths. Narrow windows clamp both panes to leave room for the diff.

On Linux, switch Omarchy themes while Luna is open to check live updates. With no valid palette Luna follows the platform theme. On Windows 11 switch the OS color mode. Headless tests cannot establish GPU acceleration. Check the active Skia rendering backend on both target desktops before signing off Milestone 1.

## Local data

Luna stores settings under `$XDG_DATA_HOME/luna` (default `~/.local/share/luna`) or `%LOCALAPPDATA%\Luna`. Treat review data as private because drafts and findings may contain code. Back up unreadable settings before moving them aside to reset defaults.

See [PLAN.md](PLAN.md) for the remaining GitHub, Claude CLI, Codex CLI and publishing milestones.
