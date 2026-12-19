using Luna.Core.Monitoring;
using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Luna.Core.Models;
using Luna.Core.Process;
using Luna.Core.Review;

namespace Luna.Core.GitHub;

public sealed class RateLimitException() : IOException("GitHub rate limit reached. Automatic refresh paused for one hour.");

public sealed class GhCliClient : IGitHubClient, IRepositoryDirectory
{
    private readonly Func<string[], CancellationToken, Task<ProcessResult>> run;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private sealed record Author(string Login);
    private sealed record Metadata(string State, string HeadRefOid, string BaseRefName,
        string BaseRefOid, int ChangedFiles, Author? Author, string Body);

    public GhCliClient() : this((args, token) => new ProcessRunner().RunAsync(
        "gh", args, Path.GetTempPath(), "", TimeSpan.FromSeconds(45), token)) { }

    public GhCliClient(Func<string[], CancellationToken, Task<ProcessResult>> run) => this.run = run;

    private static string Target(string repository)
    {
        if (!Regex.IsMatch(repository, @"\A[a-zA-Z0-9][a-zA-Z0-9-]*/[a-zA-Z0-9_.-]+\z") ||
            repository.Split('/')[1] is "." or "..")
            throw new InvalidDataException("Enter a repository as owner/repo.");
        return "github.com/" + repository;
    }

    private async Task<string> ReadAsync(string[] args, CancellationToken token)
    {
        ProcessResult result;
        try { result = await run(args, token); }
        catch (Win32Exception ex)
        {
            throw new IOException("Cannot start GitHub CLI. Check that gh is on PATH.", ex);
        }
        token.ThrowIfCancellationRequested();
        if (result.ExitCode == 0) return result.Output;
        if (result.Error.Contains("rate limit", StringComparison.OrdinalIgnoreCase))
            throw new RateLimitException();
        throw new IOException(result.ExitCode == 4 ? "Sign in with gh auth login." :
            "GitHub request failed. Check connectivity, repository access and gh auth status.");
    }

    private static T Parse<T>(string text) =>
        JsonSerializer.Deserialize<T>(text, Json) ?? throw new InvalidDataException("Missing GitHub response.");

    public async Task<string[]> DiscoverAsync(CancellationToken token)
    {
        var data = await ReadAsync(["repo", "list", "--limit", "100", "--json", "nameWithOwner"], token);
        return Parse<JsonElement[]>(data).Select(r => r.GetProperty("nameWithOwner").GetString()!).ToArray();
    }

    public async Task<WatchIdentity> IdentifyAsync(string repository, CancellationToken token)
    {
        Target(repository);
        var parts = repository.Split('/');
        const string query = "query($owner:String!,$name:String!){viewer{login} repository(owner:$owner,name:$name){id}}";
        var response = await ReadAsync(["api", "graphql", "--hostname", "github.com", "-f", $"query={query}",
            "-f", $"owner={parts[0]}", "-f", $"name={parts[1]}"], token);
        var data = Parse<JsonElement>(response).GetProperty("data");
        return new(data.GetProperty("viewer").GetProperty("login").GetString()!,
            data.GetProperty("repository").GetProperty("id").GetString()!);
    }

    public async Task<PullRequestItem[]> ListAsync(string repository, CancellationToken token)
    {
        // gh follows pagination up to its limit. Never silently present a capped list as complete.
        var text = await ReadAsync(["pr", "list", "--repo", Target(repository), "--state", "open",
            "--limit", "10001", "--json", "number,title,headRefOid,updatedAt,isDraft"], token);
        var items = Parse<PullRequestItem[]>(text);
        if (items.Length > 10000) throw new InvalidDataException("Over 10,000 open PRs. List too large.");
        return items.OrderByDescending(item => item.UpdatedAt).ToArray();
    }

    public async Task<PullRequestSnapshot> FetchAsync(string repository, PullRequestItem item,
        CancellationToken token)
    {
        var target = Target(repository);
        var number = item.Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        async Task<Metadata> View() => Parse<Metadata>(await ReadAsync(["pr", "view", number,
            "--repo", target, "--json", "state,headRefOid,baseRefName,baseRefOid,changedFiles,author,body"], token));
        const string changed = "PR changed or closed. Refresh the list to inspect its latest revision.";
        var before = await View();
        if (before.State != "OPEN" || before.HeadRefOid != item.HeadRefOid)
            throw new InvalidDataException(changed);
        var diff = await ReadAsync(["pr", "diff", number, "--repo", target, "--color", "never"], token);
        var after = await View();
        if (before != after) throw new InvalidDataException(changed);
        return await Task.Run(() =>
        {
            var revision = new Revision(after.HeadRefOid, after.BaseRefName,
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(diff))));
            return new PullRequestSnapshot(after.Author?.Login ?? "deleted", after.Body, revision,
                DiffParser.Parse(diff), after.ChangedFiles);
        }, token);
    }
}
