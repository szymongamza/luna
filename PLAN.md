# Luna — Implementation Plan (.NET 11 + Avalonia UI)

## Goal Description

**Luna** is a GPU-accelerated, cross-platform desktop application (**Linux / Omarchy** and **Windows 11**) built with **C# / .NET 11 + Avalonia UI** (Skia GPU rendering). It monitors selected GitHub repositories for pull requests and guides you through a structured, human-in-the-loop AI code review process following Raj Kundalia's framework ([*"How I Review PRs with AI — Without Losing My Own Judgment"*](https://medium.com/@rajkundalia/how-i-review-prs-with-ai-without-losing-my-own-judgment-f930ad30dc60) / `rajkundalia/ai-code-review-prompts`).

### Locked-In Design Decisions

| Decision | Choice |
|---|---|
| **Stack** | **C# / .NET 11 + Avalonia UI** (Skia GPU-accelerated, MVVM via `CommunityToolkit.Mvvm`, MIT license) |
| **Target OS** | **Omarchy Linux & Windows 11** from a single codebase |
| **Diff / Context Modes** | Two buttons per PR: **Fast Review** (`gh pr diff` only, no checkout) and **Deep Review** (isolated git worktree at PR `headRefOid` so the AI CLI can inspect callers, types & tests) |
| **AI Providers** | Only **Claude CLI (`claude`)** and **Codex CLI (`codex`)** behind `IAiCliProvider` |
| **Publishing Reviews** | **One-click publish** to GitHub via `gh api` (Approve / Request Changes / Comment + summary/inline comments behind a confirmation dialog) + Markdown export/copy |
| **Theming** | Auto-detect OS: live-watch Omarchy `colors.toml` on Linux (`FileSystemWatcher`), follow Windows 11 dark/light theme (`PlatformThemeVariant`) on Windows |
| **Layout** | Three resizable columns for repositories and PRs, the diff viewer, and AI review |
| **Desktop notifications** | Independently configurable alerts for new PRs and updates to previously reviewed PRs |
| **Review prompts** | Editable phase templates, automatic C#, TypeScript and Python guidance, a generic fallback and repository-specific instructions |
| **Framework** | Strict per-PR **context isolation** + gated **4-phase workflow** (Build Understanding → AI First Pass → Deep Review → Verdict) |

---

## Architecture Overview

```mermaid
flowchart LR
    subgraph UI["Avalonia UI — Skia GPU (MVVM)"]
        Sidebar["Repo & PR Sidebar"]
        ModeBar["Fast Review / Deep Review Bar"]
        DiffView["Virtualized Diff Viewer (AvaloniaEdit)"]
        ReviewPane["4-Phase Review & Chat Pane"]
        VerdictView["Verdict Triage & Publish"]
    end

    subgraph Core["Luna.Core (.NET 11 Class Library)"]
        GH["GhCliClient (async gh CLI)"]
        WT["WorktreeManager (git worktree)"]
        Store["SessionStore (atomic per-PR JSON)"]
        Prompts["PromptRegistry (phase, languages, repository)"]
        Engine["ReviewEngine (Phase 1 → 4 state machine)"]
        Parser["DiffParser & FindingParser"]
    end

    subgraph Providers["IAiCliProvider"]
        Claude["ClaudeCliProvider (claude)"]
        Codex["CodexCliProvider (codex)"]
    end

    subgraph Theme["IThemeAdapter"]
        Omarchy["OmarchyThemeAdapter (colors.toml)"]
        Win["DefaultThemeAdapter (dark/light)"]
    end

    UI <--> Core
    Engine --> Claude
    Engine --> Codex
    Engine --> Store
    Engine --> Prompts
    ModeBar --> GH
    ModeBar --> WT
    UI --> Theme
```

### Solution Structure

```text
Luna/
├── Luna.slnx
├── Directory.Build.props
├── src/
│   ├── Luna.Core/
│   │   ├── Models/
│   │   │   ├── RepoConfig.cs
│   │   │   ├── PullRequestItem.cs
│   │   │   ├── ReviewSession.cs
│   │   │   ├── ReviewPhase.cs
│   │   │   ├── ReviewFinding.cs
│   │   │   └── DiffDocument.cs
│   │   ├── GitHub/
│   │   │   ├── IGitHubClient.cs
│   │   │   └── GhCliClient.cs
│   │   ├── Git/
│   │   │   ├── IWorktreeManager.cs
│   │   │   └── GitWorktreeManager.cs
│   │   ├── Ai/
│   │   │   ├── IAiCliProvider.cs
│   │   │   ├── ClaudeCliProvider.cs
│   │   │   └── CodexCliProvider.cs
│   │   ├── Review/
│   │   │   ├── PromptRegistry.cs
│   │   │   ├── DiffParser.cs
│   │   │   ├── FindingParser.cs
│   │   │   └── ReviewEngine.cs
│   │   ├── Storage/
│   │   │   ├── SessionStore.cs
│   │   │   └── SettingsStore.cs
│   │   └── Process/
│   │       └── ProcessRunner.cs
│   └── Luna.Desktop/
│       ├── Program.cs
│       ├── App.axaml(.cs)
│       ├── Theme/
│       │   ├── IThemeAdapter.cs
│       │   ├── OmarchyThemeAdapter.cs
│       │   └── DefaultThemeAdapter.cs
│       ├── ViewModels/
│       │   ├── MainWindowViewModel.cs
│       │   ├── RepoSidebarViewModel.cs
│       │   ├── DiffViewModel.cs
│       │   ├── ReviewPaneViewModel.cs
│       │   ├── VerdictViewModel.cs
│       │   └── SettingsViewModel.cs
│       └── Views/
│           ├── MainWindow.axaml
│           ├── RepoSidebarView.axaml
│           ├── DiffView.axaml
│           ├── ReviewPaneView.axaml
│           ├── VerdictView.axaml
│           ├── PublishConfirmDialog.axaml
│           └── SettingsDialog.axaml
├── tests/
│   ├── Luna.Core.Tests/
│   │   ├── DiffParserTests.cs
│   │   ├── SessionStoreTests.cs
│   │   ├── FindingParserTests.cs
│   │   ├── ReviewEngineTests.cs
│   │   └── GitHubReviewTests.cs
│   └── Luna.Desktop.Tests/
│       └── ThemeParserTests.cs
├── packaging/
│   ├── linux/luna.desktop
│   └── linux/luna.svg
└── README.md
```

---

## Key Technical Details

### Development baseline

Linux snapshot, 2026-12-19. Local version and help checks found .NET SDK 11.0.101, Git 2.56.1, gh 2.106.0, Claude Code 2.1.339 and Codex CLI 0.174.0. Resolve executables from PATH with optional user overrides. These checks do not establish authentication or Windows support.

### First usable workflow

1. On first launch, show dependency status and let the user add `owner/repo` directly. Verify access with gh. Reuse its signed-in account. Keep repository browsing and local drafts available when AI is unavailable.
2. Start with GitHub.com and all open PRs in selected repositories. Include drafts with a badge. Fetch paginated results, sort by latest update and preserve selection by repository and PR number.
3. Default to manual refresh plus a configurable five-minute interval while active. Coalesce concurrent refreshes, respect rate limits and retain last successful results with a stale indicator on failure. Refresh on return if overdue.
4. Opening a PR displays its author, description, revision and changed files. Only an explicit user action sends content to a provider. Show the provider, model, scope and any exclusions before starting.

### Workspace and notifications

- Place the repository and PR list on the left, the diff in the center and AI review, triage and verdict on the right. Provide two keyboard-accessible splitters. Save widths across restarts and clamp them to fit the current window.
- Offer separate Settings switches for new PRs and updates to reviewed PRs. While Luna is running, continue scheduled refreshes in the background when either alert is enabled. Otherwise pause polling while inactive.
- Use the first successful refresh per account and repository as a silent baseline. Alert once for each newly observed PR and once per new head SHA on a PR that reached Verdict or was published through Luna. Persist the last seen state across restarts. Ignore failed refreshes and avoid replaying events when alerts are re-enabled.

### Editable review prompts

- Bundle Markdown defaults under `src/Luna.Core/Prompts/Core/` for the four phases and `Prompts/Languages/` for C#, TypeScript, Python and generic guidance. Store user edits separately so upgrades preserve them.
- Compose the active phase template with each matching language guide once, based on changed paths in scope (`.cs`, `.ts`/`.tsx`, `.py`). Include generic guidance for unsupported or unknown languages. Append reviewer-authored instructions scoped to the selected repository ID and host.
- Let reviewers edit, preview and reset each layer in Settings. Show which guides apply before sending and record the composed prompt version with the turn. Never load instructions automatically from a PR. Enforce tool restrictions, phase gates and publishing confirmation in application code.

### Review snapshot and worktree lifecycle

- Read PR state, base branch, base SHA and head SHA before and after `gh pr diff <n> --repo <owner/repo> --color never`. Discard inconsistent results. Track a diff digest and flag missing files, oversized responses and binary content. Never silently truncate input or mark partial coverage complete.
- **Fast Review** uses the diff without checking out code. Run the provider in an empty working directory with repository tools disabled. Offer explicit file selection if the input exceeds the provider budget.
- **Deep Review** requires a mapped clone. Verify the selected remote matches the base repository, fetch `refs/pull/<n>/head` and compare the fetched commit with the snapshot. Use `git worktree add --detach <managed-path> <verified-sha>`. Support fork PRs through the base repository's pull ref. Offer Fast Review if setup fails.
- Track ownership in a local manifest. Serialize setup and cleanup per clone. Remove only registered, clean Luna worktrees after stopping their processes. On restart offer recovery or cleanup. Preserve dirty trees and never force removal or prune unrelated worktrees.
- Treat PR text, filenames and repository instructions as untrusted input. A worktree shares Git metadata and provides no security boundary. Disable checkout hooks, avoid submodule initialization and automatic builds, and use trusted clone configuration. Verify provider restrictions on writes, commands, external tools and project configuration before enabling a mode. If a provider cannot safely inspect files directly, let Luna supply user-selected, size-limited text from the verified commit via stdin with provider tools disabled. Reject symlinks, submodules and paths outside the snapshot. If tools cannot be disabled or confined, mark that mode unavailable. Never bypass permission prompts.

### Session persistence and revision changes

- Key sessions by host, account, repository ID, PR number, mode and revision. Bind each conversation to its provider and model. Switching providers starts a separate thread. Resume only by explicit saved ID, never by “most recent”. Ignore late events from a different session or cancelled turn.
- Save versioned JSON under `$XDG_DATA_HOME/luna` (fallback `~/.local/share/luna`) or `%LOCALAPPDATA%\Luna`. Use private permissions, a single writer and same-directory atomic replacement. Preserve unreadable files for recovery. Keep credentials, raw process logs and worktree contents out of session JSON.
- Persist phase, notes, pins, findings, triage, draft, prompt version and publication status. Explain that transcripts may contain source code. Provide local deletion and distinguish it from provider-side history.
- On changed head, retargeted base or changed diff, freeze the old draft and block publishing. Start a fresh review with previous notes available for reference. Revalidate anchors and require fresh triage. If only the base tip moved, compare the refreshed diff before invalidating work.

### Human-led review and provider contract

The context mode controls file access. Both modes use all four phases from the [review framework](https://github.com/rajkundalia/ai-code-review-prompts). Only the reviewer advances phases.

| Phase | Reviewer action and completion condition |
|---|---|
| 1. Build Understanding | Read the diff, ask clarifying questions and confirm an understanding of intent and risk before requesting findings. |
| 2. AI First Pass | Run the selected provider and inspect its completed findings or explicit empty result. Failed or cancelled runs remain retryable. |
| 3. Deep Review | Investigate findings against pinned lines or worktree context. Record evidence or unresolved questions and confirm the investigation is complete. |
| 4. Verdict | Classify every finding, edit the summary and explicitly select comments and verdict. Noise stays private. No automatic approval. |

Allow revisiting earlier phases. Invalidate the publication preview whenever evidence, findings or the draft changes. Preserve human notes across retries.

### CLI adapters

- Claude CLI (`claude`) uses print mode with `--verbose --output-format stream-json`. Resume with the saved session ID via `--resume`.
- Codex CLI (`codex`) uses `codex exec --json --sandbox read-only -` with the prompt on stdin. Add `--skip-git-repo-check` for the empty Fast Review directory and `--output-schema <file>` for structured findings. Capture the thread UUID for `codex exec resume <uuid> -`.
- Verify tool access and isolation on both fresh and resumed turns. Read-only sandboxing alone does not disable tools or limit file reads to the review scope. Test both providers in both modes before enabling them.

Normalize provider NDJSON into session-start, text delta, final result, error and cancellation events. Parse findings only from a complete validated result. Require a title, rationale and evidence, with optional path, side and line. Keep malformed results visible for correction or retry. Never publish raw model output. Use bounded input and output buffers and batch UI updates at most once per frame.

### GitHub publishing

Use [Create a review for a pull request](https://docs.github.com/en/rest/pulls/reviews#create-a-review-for-a-pull-request) for both summary-only and inline reviews. The installed `gh pr review` lacks inline comment and commit selection flags.

1. Preview the account, target PR, reviewed SHA, verdict, exact body and selected comments. Require a body for Comment and Request Changes. Prevent self-approval and self-requested changes.
2. Validate each anchor against the reviewed diff using the GitHub file path and original line on LEFT for deletions or new line on RIGHT for additions and context. Offer to move invalid anchors to the summary with user consent.
3. After confirmation, recheck account, open state and revision. Submit once via `gh api --method POST repos/{owner}/{repo}/pulls/{number}/reviews --input -`. Send JSON on stdin with `commit_id`, `event` (APPROVE, REQUEST_CHANGES or COMMENT), `body` and optional `comments`. Pinning the SHA cannot prevent a concurrent push. Flag a subsequently outdated review.
4. Disable duplicate submits and persist the returned review ID and URL. On uncertain delivery, reconcile with GitHub before offering a retry. Preserve drafts on errors and keep Markdown export available offline.

### Windows 11 & Linux Compatibility
- `ProcessRunner` sets `CreateNoWindow = true`, `UseShellExecute = false`, and prefers native executables. Detect unsupported Windows shims with actionable setup guidance. Pass arguments individually and prompts through stdin. Drain stdout and stderr concurrently, enforce timeouts, cancel the process tree and redact sensitive diagnostics.
- `OmarchyThemeAdapter` watches `~/.local/state/omarchy/current/theme/colors.toml` on Linux (handling symlink replacement on theme switch); `DefaultThemeAdapter` follows Windows 11 dark/light theme automatically.

---

## Phased Implementation Roadmap

### Milestone 1 — Solution Scaffold, Models & Theme Sync
1. Create `Luna.slnx`, `Luna.Core`, `Luna.Desktop` (Avalonia + `CommunityToolkit.Mvvm`), and xUnit projects for Core and Desktop.
   Restore the net11.0 solution with Avalonia, AvaloniaEdit, CommunityToolkit.Mvvm and xUnit immediately after scaffolding. NuGet DNS failed during planning and Avalonia was absent from the local cache. Pin compatible package versions and commit the SDK configuration.
2. Implement `ProcessRunner`, `SessionStore`, `SettingsStore`, and `PromptRegistry` with layered Markdown defaults and saved overrides.
3. Implement `OmarchyThemeAdapter` and `DefaultThemeAdapter`.
4. Run build and tests on Linux and Windows CI. Launch the three-column shell with fixture data and verify splitter positions and settings survive restart.
5. Verify GPU rendering on Omarchy Linux and Windows 11. Keep routine CI offline after dependency restore.

### Milestone 2 — GitHub Monitoring, Diff Viewer & Fast/Deep Modes
1. Add repository entry, clone mapping and refresh controls. Implement `GhCliClient` (`repo list`, `pr list`, `pr diff`, `pr view`).
2. Implement `GitWorktreeManager` with local clone mapping, isolated worktrees, SHA drift detection, and one-click cleanup.
3. Implement `DiffParser` and `DiffView.axaml` (virtualized diff list, file tree, line numbers, click-to-pin lines).
4. Add **Fast Review** and **Deep Review (Worktree)** buttons on every PR.
5. Implement both notification switches, background refresh and deduplicated native alerts on Linux and Windows.
6. Verify smooth scrolling, line selection and pinning on a large diff before finalizing the AvaloniaEdit viewer.
7. Use a disposable fork PR to verify head fetching and SHA drift detection after a new push.

### Milestone 3 — Isolated 4-Phase Review Engine (`claude` & `codex`)
1. Implement `ClaudeCliProvider` and `CodexCliProvider` (`IAsyncEnumerable<AiStreamEvent>`, cancellation, availability checks).
2. Implement `ReviewEngine` enforcing gated Phase 1 → 2 → 3 → 4 transitions and structured finding extraction.
3. Build `ReviewPaneView.axaml` with phase stepper, provider selector, 60 Hz throttled streaming output, and line-pinned Q&A.
4. Integrate prompt composition into each turn and add the Settings editor with repository selection, preview and reset.
5. Test Claude and Codex independently with a synthetic repository and non-sensitive prompts. Capture sanitized fixtures for streaming, structured results, explicit resume, cancellation, missing authentication and denied tool calls. Record tested versions and supported modes per OS in README.
6. The first end-to-end demo uses a recorded PR and a fake provider. It must run without GitHub credentials or AI subscriptions. Verify live integrations independently so an unavailable provider cannot block work on the rest of the app.

### Milestone 4 — Triage, One-Click GitHub Publishing & Polish
1. Build `VerdictView.axaml` with keyboard triage (`1` Blocker, `2` Suggestion, `3` Noise), human summary, Markdown export, and `PublishConfirmDialog.axaml` (one review with optional inline comments).
2. Extend settings with default provider/model and local session management.
3. Add Linux `.desktop` + `.svg` icon and cross-platform publish profiles (`linux-x64`, `win-x64`).
4. Verify inline anchors on added and deleted lines with a disposable PR. Confirm that a changed revision blocks submission and repeated clicks cannot create duplicate reviews. Require explicit human confirmation for every live submission.

---

## Verification Plan

### Automated Tests
```bash
dotnet restore
dotnet build
dotnet test --verbosity normal
```
- `DiffParserTests`: Unified diff parsing, renames, binary files, huge lines, line numbers.
- `SessionStoreTests`: Per-PR isolation, atomic persistence, `headRefOid` drift detection.
- `FindingParserTests`: Structured finding parsing from streamed output.
- `ReviewEngineTests`: Gated Phase 1 → 4 workflow, cancellation, triage transitions with fake `IAiCliProvider`.
- `ThemeParserTests`: Omarchy `colors.toml` parsing (quoted, bare, trailing comments, light/dark).

- `GitHubReviewTests`: Verify exact JSON, LEFT/RIGHT anchors, stale revisions, duplicate clicks, uncertain delivery and permission errors with a fake gh process.
- Integration tests: use disposable local Git repositories for fork refs, force pushes, dirty worktrees and unchanged user branches. Test process cancellation, split NDJSON records and simultaneous stderr output.
- `PromptRegistryTests`: Check mixed-language diffs, generic fallback, repository isolation, saved edits and reset.
- Notification tests: cover silent initial sync, independent switches, background polling, repeated SHAs, failed refreshes and restarts.
- Desktop tests: verify both splitters, restored widths on smaller windows, prompt preview, selection changes during streaming, keyboard triage outside text fields, theme fallback and confirmation invalidation.

### Manual Verification

Use a disposable test repository for publishing. Repeat the workflow with a push between preview and confirmation and verify Luna blocks submission. Check that the original draft is recoverable.

1. Launch Luna on Omarchy Linux; verify GPU rendering and live dark/light theme switch without restart.
2. Add a GitHub repo via `gh` and list open PRs.
3. Run **Fast Review** with **Claude CLI**, ask a line-pinned Phase 1 question, restart, and confirm session resumes.
4. Run **Deep Review (Worktree)** with **Codex CLI** (`codex`) and confirm isolated worktree inspection.
5. Complete Phase 2 → Phase 3 → Phase 4, triage findings (`1`/`2`/`3`), preview in confirm dialog, and publish via `gh api`.
6. Publish Windows 11 build (`dotnet publish src/Luna.Desktop -c Release -r win-x64`) and confirm zero flashing console windows + OS theme matching.
7. On both platforms, resize all three columns and restart. Test each alert independently while minimized, then refresh again and check for duplicates.
8. Preview a C# and TypeScript PR with custom repository instructions. Edit a phase prompt, verify the next turn uses it, then switch repositories and confirm the previous repository's instructions are absent.
