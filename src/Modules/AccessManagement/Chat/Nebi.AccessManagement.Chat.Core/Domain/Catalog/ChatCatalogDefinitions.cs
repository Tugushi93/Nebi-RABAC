using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.Chat.Core.Domain.Catalog;

/// <summary>One permission key Chat checks, and what it is evaluated over.</summary>
/// <param name="TargetDimension">
/// A key declaring anything other than <see cref="ScopeDimension.None"/> needs a scope row of
/// that dimension on an assignment that carries it before it can be used.
/// </param>
public sealed record ChatPermissionDefinition(
    string PermissionKey,
    ScopeDimension TargetDimension,
    EntityStatus Status);

/// <summary>One Default Role Chat ships, as a template an organization is provisioned a copy of.</summary>
public sealed record ChatRoleTemplateDefinition(
    string TemplateRoleId,
    string Name,
    IReadOnlyList<string> PermissionKeys);
