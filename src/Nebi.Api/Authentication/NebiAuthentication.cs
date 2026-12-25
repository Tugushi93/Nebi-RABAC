using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Nebi.Api.Authentication;

/// <summary>
/// JWT bearer settings for the Access Control application.
/// </summary>
/// <remarks>
/// The same shape as the proxy's, because both consume tokens from the same identity provider.
/// The final Nebi Identity integration is still to be confirmed.
/// </remarks>
public sealed class NebiAuthenticationOptions
{
    public const string SectionName = "Authentication";

    public string? Authority { get; set; }

    public string? MetadataAddress { get; set; }

    public List<string> ValidIssuers { get; set; } = [];

    public List<string> ValidAudiences { get; set; } = [];

    public bool RequireHttpsMetadata { get; set; } = true;

    public int ClockSkewSeconds { get; set; } = 30;

    /// <summary>
    /// Symmetric signing key used instead of an identity provider, for local development only.
    /// </summary>
    /// <remarks>
    /// Not an authentication bypass: a token signed with this key is validated exactly as
    /// strictly as any other. It is read only in the Development environment, and startup fails
    /// if it is configured anywhere else, so a development configuration file that reaches a
    /// deployed environment stops the process rather than quietly accepting minted tokens.
    /// </remarks>
    public string? DevelopmentSigningKey { get; set; }
}

public static class NebiAuthentication
{
    public static IServiceCollection AddNebiAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(environment);

        var settings = configuration
            .GetSection(NebiAuthenticationOptions.SectionName)
            .Get<NebiAuthenticationOptions>() ?? new NebiAuthenticationOptions();

        Validate(settings, environment);

        services.Configure<NebiAuthenticationOptions>(
            configuration.GetSection(NebiAuthenticationOptions.SectionName));

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                // Keep the original claim names so "sub" stays "sub" rather than being mapped to
                // the legacy WS-Federation URI.
                options.MapInboundClaims = false;
                options.RequireHttpsMetadata = settings.RequireHttpsMetadata;
                options.IncludeErrorDetails = false;

                var validation = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuers = settings.ValidIssuers,
                    ValidateAudience = true,
                    ValidAudiences = settings.ValidAudiences,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    RequireSignedTokens = true,
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.FromSeconds(settings.ClockSkewSeconds)
                };

                if (environment.IsDevelopment() && !string.IsNullOrWhiteSpace(settings.DevelopmentSigningKey))
                {
                    validation.IssuerSigningKey =
                        new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.DevelopmentSigningKey));
                }
                else
                {
                    options.Authority = settings.Authority;
                    options.MetadataAddress = settings.MetadataAddress!;
                }

                options.TokenValidationParameters = validation;
            });

        // Authenticated is not administrator. Every Access Management endpoint additionally
        // checks an access.* permission inside its use case. What is required here is an
        // identity, and that the session was opened for the administrative application: a token
        // issued for a business product identifies the same person but was issued for a gateway,
        // and presenting it to the administrative API is refused before any operation is looked at.
        services.AddAuthorization(options => options.AddPolicy(
            AccessManagementSession.PolicyName,
            policy => policy
                .RequireAuthenticatedUser()
                .RequireClaim(AccessManagementSession.ProductClaim, AccessManagementSession.ProductId)));

        return services;
    }

    /// <summary>
    /// Refuses to start with a configuration that could not validate a token, or that carries a
    /// development credential into an environment that is not Development.
    /// </summary>
    private static void Validate(NebiAuthenticationOptions settings, IHostEnvironment environment)
    {
        var errors = new List<string>();
        var hasDevelopmentKey = !string.IsNullOrWhiteSpace(settings.DevelopmentSigningKey);

        if (hasDevelopmentKey && !environment.IsDevelopment())
        {
            errors.Add(
                "Authentication: DevelopmentSigningKey is configured but the environment is " +
                $"'{environment.EnvironmentName}'. It is only permitted in Development.");
        }

        var usesDevelopmentKey = hasDevelopmentKey && environment.IsDevelopment();

        if (!usesDevelopmentKey &&
            string.IsNullOrWhiteSpace(settings.Authority) &&
            string.IsNullOrWhiteSpace(settings.MetadataAddress))
        {
            // Without a key source no token can be validated. Starting anyway would mean
            // rejecting every request, or worse, depending on how the handler was configured.
            errors.Add("Authentication: either Authority or MetadataAddress is required to discover signing keys.");
        }

        if (settings.ValidIssuers.Count == 0)
        {
            errors.Add("Authentication: at least one entry in ValidIssuers is required.");
        }

        if (settings.ValidAudiences.Count == 0)
        {
            errors.Add("Authentication: at least one entry in ValidAudiences is required.");
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                "Invalid Access Control authentication configuration:" + Environment.NewLine +
                string.Join(Environment.NewLine, errors.Select(error => "  - " + error)));
        }
    }
}
