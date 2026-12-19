using System.Security.Cryptography;
using System.Text.Json;
using Luna.Core.Models;

namespace Luna.Core.Storage;

public sealed class SessionStore(string? root = null)
{
    private string FileFor(SessionKey key)
    {
        var id = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(key)));
        return Path.Combine(root ?? JsonStore.Root, "sessions", id + ".json");
    }

    public ReviewSession? Load(SessionKey key)
    {
        var session = JsonStore.Read<ReviewSession>(FileFor(key));
        if (session != null && session.Key != key)
            throw new InvalidDataException("Session identity mismatch.");
        return session;
    }

    public HashSet<int> ReviewedNumbers(Repository repository, string account)
    {
        var numbers = new HashSet<int>();
        var directory = Path.Combine(root ?? JsonStore.Root, "sessions");
        if (!Directory.Exists(directory)) return numbers;
        foreach (var path in Directory.EnumerateFiles(directory, "*.json"))
        {
            try
            {
                var session = JsonStore.Read<ReviewSession>(path);
                if (session?.Key.Repository == repository && session.Key.Account == account &&
                    (session.Phase == ReviewPhase.Verdict || session.Status == Publication.Published))
                    numbers.Add(session.Key.Number);
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException)
            {
                // A damaged record must not suppress alerts for unrelated reviews.
            }
        }
        return numbers;
    }

    public void Save(ReviewSession session) => JsonStore.Write(FileFor(session.Key), session);
    public void Delete(SessionKey key)
    {
        var path = FileFor(key);
        if (File.Exists(path)) File.Delete(path);
    }
}
