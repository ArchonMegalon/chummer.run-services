namespace Chummer.Run.Contracts.Identity;

public sealed record IdentitySessionIssueRequest(
    string SubjectId,
    string? DisplayName,
    string? Email,
    IReadOnlyList<string>? RequestedRoles = null,
    TimeSpan? RequestedTtl = null);

public sealed record IdentitySessionIssueResponse(
    string SessionId,
    string SubjectId,
    string DisplayName,
    string? Email,
    IReadOnlyList<string> Roles,
    string AccessToken,
    string RefreshToken,
    DateTimeOffset IssuedAtUtc,
    DateTimeOffset ExpiresAtUtc);

public sealed record IdentityRoleSetRequest(
    IReadOnlyList<string> Roles,
    string? AssignedBy = null);

public sealed record IdentitySubjectResponse(
    string SubjectId,
    string DisplayName,
    string? Email,
    IReadOnlyList<string> Roles,
    DateTimeOffset UpdatedAtUtc);

public sealed record IdentityIntrospectionRequest(
    string AccessToken);

public sealed record IdentityIntrospectionResponse(
    bool Active,
    string? SessionId,
    string? SubjectId,
    IReadOnlyList<string>? Roles,
    DateTimeOffset? ExpiresAtUtc);
