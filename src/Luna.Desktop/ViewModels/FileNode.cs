using Luna.Core.Models;

namespace Luna.Desktop.ViewModels;

public sealed class FileNode(string name)
{
    public string Name { get; } = name;
    public DiffFile? File { get; private set; }
    public Dictionary<string, FileNode> Children { get; } = new(StringComparer.Ordinal);

    public static FileNode[] Build(IEnumerable<DiffFile> files)
    {
        var root = new FileNode("");
        foreach (var file in files)
        {
            var node = root;
            foreach (var segment in file.Path.Split('/'))
            {
                if (!node.Children.TryGetValue(segment, out var child))
                    node.Children.Add(segment, child = new FileNode(segment));
                node = child;
            }
            node.File = file;
        }
        return [.. root.Children.Values];
    }
}
