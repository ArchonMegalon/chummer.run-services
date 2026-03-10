namespace Chummer.Run.Contracts.AI;

[Obsolete("Use Chummer.Run.Contracts.Docs.RuntimeDocQuery.")]
public sealed record RuntimeDocQuery(
    string Query,
    string Context,
    int MaxResults = 5);

[Obsolete("Use Chummer.Run.Contracts.Docs.RuntimeDocResult.")]
public sealed record RuntimeDocResult(
    string Query,
    IReadOnlyList<string> Matches,
    string? Evidence);
