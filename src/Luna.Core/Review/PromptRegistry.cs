using System.Security.Cryptography;
using System.Text;
using Luna.Core.Models;

namespace Luna.Core.Review;

public sealed record ComposedPrompt(string Text, string Version, string[] Layers);

public sealed class PromptRegistry
{
    public static string RepositoryKey(Repository repository) =>
        $"Repositories/{Uri.EscapeDataString(repository.Host)}/{Uri.EscapeDataString(repository.Id)}";

    public string Default(string layer)
    {
        var name = "Luna.Core.Prompts." + layer.Replace('/', '.') + ".md";
        using var stream = typeof(PromptRegistry).Assembly.GetManifestResourceStream(name)
            ?? throw new ArgumentException("Unknown prompt layer.", nameof(layer));
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Trim();
    }

    public ComposedPrompt Compose(ReviewPhase phase, IEnumerable<string> paths,
        Repository repository, Settings settings)
    {
        var languages = paths.Select(path => Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".cs" => "CSharp",
            ".ts" or ".tsx" => "TypeScript",
            ".py" => "Python",
            _ => "Generic"
        }).DefaultIfEmpty("Generic").Distinct().Order(StringComparer.Ordinal);

        var layers = new List<string> { $"Core/{phase}" };
        layers.AddRange(languages.Select(name => $"Languages/{name}"));
        var repo = RepositoryKey(repository);
        if (settings.PromptOverrides.ContainsKey(repo)) layers.Add(repo);
        var text = string.Join("\n\n", layers.Select(layer =>
            settings.PromptOverrides.TryGetValue(layer, out var value) ? value : Default(layer)));
        return new(text, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))), [.. layers]);
    }
}
