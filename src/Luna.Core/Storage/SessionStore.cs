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

    public void Save(ReviewSession session) => JsonStore.Write(FileFor(session.Key), session);
    public void Delete(SessionKey key)
    {
        var path = FileFor(key);
        if (File.Exists(path)) File.Delete(path);
    }
}
