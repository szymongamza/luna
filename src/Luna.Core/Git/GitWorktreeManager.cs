using System.ComponentModel;
using System.Text.RegularExpressions;
using Luna.Core.Models;
using Luna.Core.Process;
using Luna.Core.Storage;

namespace Luna.Core.Git;

public sealed record ManagedTree(string ClonePath, string Repository, int Number, string Head, string Id)
{
    public string Label => $"{Repository} #{Number} · {Head[..Math.Min(8, Head.Length)]}";
}

public sealed class GitWorktreeManager(string? dataRoot = null)
{
    private readonly string root = Path.Combine(dataRoot ?? JsonStore.Root, "worktrees");
    private readonly ProcessRunner runner = new();

    public string DirectoryFor(ManagedTree tree) => Path.Combine(root, Guid.ParseExact(tree.Id, "N").ToString("N"));
    private string Manifest(ManagedTree tree) => DirectoryFor(tree) + ".json";

    public ManagedTree[] List()
    {
        if (!Directory.Exists(root)) return [];
        var result = new List<ManagedTree>();
        foreach (var file in Directory.EnumerateFiles(root, "*.json"))
        {
            var tree = JsonStore.Read<ManagedTree>(file);
            if (tree != null && Guid.TryParseExact(tree.Id, "N", out _) && file == Manifest(tree))
                result.Add(tree);
        }
        return [.. result];
    }

    private FileStream Acquire()
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(root);
        else Directory.CreateDirectory(root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Directory.CreateDirectory(Path.Combine(root, "hooks-disabled"));
        return new FileStream(Path.Combine(root, "operation.lock"), FileMode.OpenOrCreate,
            FileAccess.Write, FileShare.None);
    }

    private async Task<string> Git(string dir, CancellationToken token, params string[] args)
    {
        try
        {
            var result = await runner.RunAsync("git",
                ["-c", $"core.hooksPath={Path.Combine(root, "hooks-disabled")}",
                 "-c", "gc.worktreePruneExpire=never", "-c", "submodule.recurse=false", "-c", "core.fsmonitor=false", .. args],
                dir, "", TimeSpan.FromMinutes(2), token);
            if (result.ExitCode != 0)
                throw new IOException($"Git {args[0]} failed. Check the mapped clone and origin access.");
            return result.Output.TrimEnd('\r', '\n');
        }
        catch (Win32Exception ex) { throw new IOException("Cannot run Git in the mapped clone.", ex); }
    }

    public async Task<ManagedTree> PrepareAsync(RepoConfig config, int number, string head, CancellationToken token)
    {
        if (config.ClonePath is not { } clone || !Path.IsPathFullyQualified(clone) || !Directory.Exists(clone))
            throw new InvalidDataException("Map an absolute local clone path and refresh first.");
        if (number <= 0 || !Regex.IsMatch(head, @"\A(?:[a-f0-9]{40}|[a-f0-9]{64})\z"))
            throw new InvalidDataException("Invalid GitHub revision.");

        using var lease = Acquire();
        clone = Path.GetFullPath(clone);
        var url = await Git(clone, token, "config", "--get", "remote.origin.url");
        if (!Regex.IsMatch(url, @"\A(?:https://github\.com/|git@github\.com:|ssh://git@github\.com/)" +
            Regex.Escape(config.Name) + @"(?:\.git)?/?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new InvalidDataException("The clone's origin does not match the GitHub repository.");

        var id = Guid.NewGuid().ToString("N");
        var tempRef = $"refs/luna/{id}";
        try
        {
            await Git(clone, token, "fetch", "--no-tags", "--no-recurse-submodules", "--no-write-fetch-head",
                "--refmap=", "origin", $"refs/pull/{number}/head:{tempRef}");
            if (await Git(clone, token, "rev-parse", "--verify", tempRef) != head)
                throw new InvalidDataException("The PR head changed. Refresh before starting Deep Review.");
        }
        finally
        {
            await Git(clone, CancellationToken.None, "update-ref", "-d", tempRef);
        }

        var existing = List().FirstOrDefault(t => t.ClonePath == clone && t.Head == head &&
            t.Repository == config.Name && t.Number == number);
        if (existing != null)
        {
            await VerifyClean(existing, token);
            return existing;
        }

        var tree = new ManagedTree(clone, config.Name, number, head, id);
        // Persist ownership first so an interrupted checkout can be found on restart.
        JsonStore.Write(Manifest(tree), tree);
        await Git(clone, token, "worktree", "add", "--detach", DirectoryFor(tree), head);
        await VerifyClean(tree, token);
        return tree;
    }

    private async Task VerifyClean(ManagedTree tree, CancellationToken token)
    {
        var path = DirectoryFor(tree);
        if (!Directory.Exists(path) || new DirectoryInfo(path).LinkTarget != null ||
            !File.Exists(Path.Combine(path, ".git")) ||
            await Git(path, token, "rev-parse", "HEAD") != tree.Head ||
            await Git(path, token, "rev-parse", "--abbrev-ref", "HEAD") != "HEAD" ||
            await Git(path, token, "rev-parse", "--path-format=absolute", "--git-common-dir") !=
                await Git(tree.ClonePath, token, "rev-parse", "--path-format=absolute", "--git-common-dir"))
            throw new InvalidDataException("Worktree identity changed. Inspect it manually.");
        if ((await Git(path, token, "status", "--porcelain", "--untracked-files=all", "--ignored")).Length != 0)
            throw new InvalidDataException("Worktree contains local changes. Preserving it for inspection.");
    }

    public async Task RemoveAsync(ManagedTree tree, CancellationToken token)
    {
        using var lease = Acquire();
        if (JsonStore.Read<ManagedTree>(Manifest(tree)) != tree)
            throw new InvalidDataException("Cannot remove an unregistered worktree.");
        var path = DirectoryFor(tree);
        if (Directory.Exists(path))
        {
            await VerifyClean(tree, token);
            await Git(tree.ClonePath, token, "worktree", "remove", path);
        }
        File.Delete(Manifest(tree));
    }
}
