using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.Tikito.Core.Domain.Catalog;

/// <summary>One permission key Tikito checks, and what it is evaluated over.</summary>
/// <param name="TargetDimension">
/// A key declaring anything other than <see cref="ScopeDimension.None"/> needs a scope row of
/// that dimension on an assignment that carries it before it can be used.
/// </param>
public sealed record TikitoPermissionDefinition(
    string PermissionKey,
    ScopeDimension TargetDimension,
    EntityStatus Status);

/// <summary>One Default Role Tikito ships, as a template an organization is provisioned a copy of.</summary>
public sealed record TikitoRoleTemplateDefinition(
    string TemplateRoleId,
    string Name,
    IReadOnlyList<string> PermissionKeys);
