namespace Chummer.Run.Contracts.Registry;

public sealed record RegistrySearchItem(
    string Id,
    string Name,
    string Kind,
    string Version,
    string Summary);

public sealed record RegistrySearchResponse(
    IReadOnlyList<RegistrySearchItem> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record RegistryPreviewResponse(
    string Id,
    string Name,
    string Kind,
    string Version,
    string Summary,
    IReadOnlyList<string> Tags);
