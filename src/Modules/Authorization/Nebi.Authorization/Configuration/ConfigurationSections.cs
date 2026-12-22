namespace Nebi.Authorization.Configuration;

/// <summary>Configuration section names, in one place so startup wiring and tests agree.</summary>
public static class ConfigurationSections
{
    public const string Products = "Products";
    public const string PermissionManifests = "PermissionManifests";
    public const string ReverseProxy = "ReverseProxy";
    public const string Authentication = "Authentication";
    public const string OrganizationContext = "OrganizationContext";
    public const string Forwarding = "Forwarding";
    public const string Observability = "Observability";
}
