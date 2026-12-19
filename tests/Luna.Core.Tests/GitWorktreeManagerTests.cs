using Luna.Core.Git;
using Luna.Core.Models;
using Luna.Core.Process;

namespace Luna.Core.Tests;

public class GitWorktreeManagerTests
{
    [Fact]
    public async Task FetchesForkRefPreservesCheckoutAndRefusesDriftOrDirtyCleanup()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var clone = root.CreateSubdirectory("base clone").FullName;
            var remote = root.CreateSubdirectory("fork").FullName;
            async Task<string> Git(string path, params string[] args)
            {
                var result = await new ProcessRunner().RunAsync("git",
                    ["-c", "user.name=Tester", "-c", "user.email=test@example.com", "-c", "commit.gpgsign=false", .. args],
                    path, "", TimeSpan.FromSeconds(15));
                Assert.True(result.ExitCode == 0, result.Error);
                return result.Output.Trim();
            }

            foreach (var path in new[] { clone, remote })
            {
                await Git(path, "init", "-b", "main");
                await Git(path, "commit", "--allow-empty", "-m", "base");
            }
            const string url = "https://github.com/demo/luna.git";
            await Git(clone, "remote", "add", "origin", url);
            await Git(clone, "config", $"url.{new Uri(remote).AbsoluteUri}.insteadOf", url);
            var original = await Git(clone, "rev-parse", "HEAD");
            var manager = new GitWorktreeManager(root.FullName);
            var config = new RepoConfig("demo/luna", clone);
            await Git(remote, "commit", "--allow-empty", "-m", "fork");
            await Git(remote, "update-ref", "refs/pull/42/head", "HEAD");
            var head = await Git(remote, "rev-parse", "HEAD");
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                manager.PrepareAsync(config with { Name = "wrong/repo" }, 42, head, default));
            var tree = await manager.PrepareAsync(config, 42, head, default);
            Assert.Equal(head, await Git(manager.DirectoryFor(tree), "rev-parse", "HEAD"));
            Assert.Equal(original, await Git(clone, "rev-parse", "HEAD"));
            Assert.Equal("main", await Git(clone, "branch", "--show-current"));
            await Git(remote, "commit", "--allow-empty", "-m", "new push");
            await Git(remote, "update-ref", "refs/pull/42/head", "HEAD");
            await Assert.ThrowsAsync<InvalidDataException>(() => manager.PrepareAsync(config, 42, head, default));
            var recovered = Assert.Single(new GitWorktreeManager(root.FullName).List());
            var file = Path.Combine(manager.DirectoryFor(tree), "local");
            File.WriteAllText(file, "keep");
            await Assert.ThrowsAsync<InvalidDataException>(() => manager.RemoveAsync(recovered, default));
            Assert.True(File.Exists(file));
            File.Delete(file);
            await manager.RemoveAsync(recovered, default);
            Assert.Empty(manager.List());
            Assert.False(Directory.Exists(manager.DirectoryFor(tree)));
        }
        finally
        {
            // Git marks loose objects read-only. Windows refuses to delete those files.
            if (OperatingSystem.IsWindows())
            {
                foreach (var file in root.EnumerateFiles("*", SearchOption.AllDirectories))
                    if (file.IsReadOnly) file.IsReadOnly = false;
            }
            root.Delete(true);
        }
    }
}
