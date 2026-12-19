using System.Text.Json;

namespace Luna.Core.Storage;

internal static class JsonStore
{
    private sealed record Document<T>(int Version, T Data);
    private static readonly Lock Gate = new();

    internal static string Root => Path.Combine(
        OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("XDG_DATA_HOME") is string dir
            && Path.IsPathFullyQualified(dir) ? dir :
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        OperatingSystem.IsWindows() ? "Luna" : "luna");

    public static T? Read<T>(string path) where T : class
    {
        lock (Gate)
        {
            try
            {
                var document = JsonSerializer.Deserialize<Document<T>>(File.ReadAllBytes(path));
                if (document is not { Version: 1, Data: not null })
                    throw new InvalidDataException("Unsupported or empty Luna data file.");
                return document.Data;
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }
    }

    public static void Write<T>(string path, T data) where T : class
    {
        lock (Gate)
        {
            var directory = Path.GetDirectoryName(path)!;
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (OperatingSystem.IsWindows())
                Directory.CreateDirectory(directory);
            else
            {
                Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            // Serialize writers across app instances. Refuse to replace an unreadable document.
            using var lease = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
            Read<T>(path);
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, options))
                {
                    JsonSerializer.Serialize(stream, new Document<T>(1, data));
                    stream.Flush(true);
                }
                File.Move(temp, path, true);
            }
            finally { File.Delete(temp); }
        }
    }
}
