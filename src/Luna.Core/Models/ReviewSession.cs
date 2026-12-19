namespace Luna.Core.Models;

public enum ReviewMode { Fast, Deep }
public enum ReviewPhase { Understanding, FirstPass, DeepReview, Verdict }
public enum Provider { Claude, Codex }
public enum Triage { Pending, Blocker, Suggestion, Noise }
public enum Publication { Draft, Submitting, Uncertain, Published }

public sealed record Repository(string Host, string Id);
public sealed record Revision(string HeadRefOid, string BaseBranch, string DiffDigest);
public sealed record SessionKey(Repository Repository, string Account, int Number,
    ReviewMode Mode, Revision Revision);
public sealed record Pin(string Path, int Line, bool IsLeft);
public sealed record ReviewFinding(string Title, string Evidence, Pin? Location, Triage Triage);
public sealed record Conversation(Provider Provider, string Model, string ThreadId);

public sealed record ReviewSession(SessionKey Key)
{
    public ReviewPhase Phase { get; init; }
    public string Notes { get; init; } = "";
    public string Draft { get; init; } = "";
    public string PromptVersion { get; init; } = "";
    public Pin[] Pins { get; init; } = [];
    public ReviewFinding[] Findings { get; init; } = [];
    public Conversation[] Conversations { get; init; } = [];
    public Publication Status { get; init; }
    public string? ReviewUrl { get; init; }

    public bool IsStale(Revision current) => Key.Revision != current;
}
