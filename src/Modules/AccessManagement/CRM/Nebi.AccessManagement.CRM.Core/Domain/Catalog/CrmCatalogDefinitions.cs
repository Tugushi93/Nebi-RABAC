using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.CRM.Core.Domain.Catalog;

/// <summary>One permission key CRM checks, and what it is evaluated over.</summary>
/// <param name="TargetDimension">
/// A key declaring anything other than <see cref="ScopeDimension.None"/> needs a scope row of
/// that dimension on an assignment that carries it before it can be used.
/// </param>
public sealed record CrmPermissionDefinition(
    string PermissionKey,
    ScopeDimension TargetDimension,
    EntityStatus Status);

/// <summary>One Default Role CRM ships, as a template an organization is provisioned a copy of.</summary>
public sealed record CrmRoleTemplateDefinition(
    string TemplateRoleId,
    string Name,
    IReadOnlyList<string> PermissionKeys);
