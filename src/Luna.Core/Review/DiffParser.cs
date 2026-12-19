using System.Text;
using System.Text.RegularExpressions;
using Luna.Core.Models;

namespace Luna.Core.Review;

public static class DiffParser
{
    private static readonly Regex Hunk = new(@"^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@");

    public static DiffFile[] Parse(string diff)
    {
        var files = new List<DiffFile>();
        var lines = new List<DiffLine>();
        string? path = null, previous = null;
        bool incomplete = false, binary = false, inHunk = false;
        int left = 0, right = 0, oldCount = 0, newCount = 0;
        void Finish()
        {
            if (path == null) return;
            files.Add(new(path, previous, [.. lines], binary,
                incomplete || oldCount != 0 || newCount != 0));
            lines.Clear();
        }

        using var reader = new StringReader(diff);
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith("diff --git ", StringComparison.Ordinal))
            {
                Finish();
                var split = line.LastIndexOf(" b/", StringComparison.Ordinal);
                path = split >= 0 ? line[(split + 3)..] : line[11..];
                previous = null;
                incomplete = binary = inHunk = false;
                oldCount = newCount = 0;
                continue;
            }
            if (path == null) continue;
            if (line.StartsWith("@@", StringComparison.Ordinal))
            {
                var match = Hunk.Match(line);
                if (!match.Success) throw new InvalidDataException("Unsupported diff hunk.");
                incomplete |= oldCount != 0 || newCount != 0;
                int Read(int index) => !match.Groups[index].Success ? 1 :
                    int.TryParse(match.Groups[index].Value, out var n) ? n :
                    throw new InvalidDataException("Invalid diff line number.");
                (left, oldCount, right, newCount) = (Read(1), Read(2), Read(3), Read(4));
                inHunk = true;
            }
            else if (!inHunk)
            {
                if (line.StartsWith("--- a/") || line.StartsWith("--- \"a/"))
                    path = Decode(line[4..])[2..];
                if (line.StartsWith("+++ b/") || line.StartsWith("+++ \"b/"))
                    path = Decode(line[4..])[2..];
                if (line.StartsWith("rename from ")) previous = Decode(line[12..]);
                if (line.StartsWith("rename to ")) path = Decode(line[10..]);
                binary |= line.StartsWith("Binary files ") || line == "GIT binary patch";
                if (!binary && !line.StartsWith("rename ") && !line.StartsWith("old mode ") &&
                    !line.StartsWith("new mode ")) continue;
            }
            else if (line.Length > 0 && line[0] is '+' or '-' or ' ')
            {
                int? oldNumber = null, newNumber = null;
                if (line[0] != '+') { oldNumber = left++; oldCount--; }
                if (line[0] != '-') { newNumber = right++; newCount--; }
                lines.Add(new(oldNumber, newNumber, line));
                continue;
            }
            lines.Add(new(null, null, line));
        }
        Finish();
        return [.. files];
    }

    // Git quotes unusual paths and encodes non-ASCII UTF-8 bytes as octal escapes.
    private static string Decode(string name)
    {
        name = name.TrimEnd('\t');
        if (!name.StartsWith('"') || !name.EndsWith('"')) return name;
        return Regex.Replace(name[1..^1], @"(?:\\[0-7]{3})+|\\.", match =>
        {
            var value = match.Value;
            if (value.Length == 2) return Regex.Unescape(value);
            var bytes = new byte[value.Length / 4];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = Convert.ToByte(value.Substring(i * 4 + 1, 3), 8);
            return Encoding.UTF8.GetString(bytes);
        });
    }
}
