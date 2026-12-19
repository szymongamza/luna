namespace Luna.Core.Models;

public sealed record DiffLine(int? OldLine, int? NewLine, string Text)
{
    public bool Added => OldLine == null && NewLine != null;
    public bool Removed => OldLine != null && NewLine == null;
    public Pin? Anchor(string path) => (NewLine ?? OldLine) is int line
        ? new(path, line, NewLine == null) : null;
}

public sealed record DiffFile(string Path, string? PreviousPath, DiffLine[] Lines,
    bool Binary, bool Incomplete)
{
    public string Label => Path + (Binary ? " · Binary" : Incomplete ? " · Incomplete" : "");
}
