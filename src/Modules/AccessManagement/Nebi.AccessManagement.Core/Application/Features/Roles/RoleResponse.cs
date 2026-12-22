namespace Nebi.AccessManagement.Core.Application.Features.Roles;

/// <summary>
/// A role as the Access Management API presents it: a flat list of permission keys, owned by one
/// product. There is no nesting, by design.
/// </summary>
public sealed record RoleResponse(
    string RoleId,
    string Name,
    string ProductId,
    IReadOnlyList<string> PermissionKeys);
