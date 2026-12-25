using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Nebi.Api.OpenApi;

/// <summary>
/// One OpenAPI document and one Swagger UI for the whole application.
/// </summary>
/// <remarks>
/// <para>
/// Every endpoint is a minimal API and describes itself. Each surface keeps its own tags, so the
/// UI shows Access Management split by resource and the internal decision API on its own.
/// </para>
/// <para>
/// Development only. A published description of every administrative endpoint is not something a
/// deployed environment should hand to anyone who can reach it. Nothing here bypasses
/// authorization: a request issued from the UI goes through the same pipeline as any other.
/// </para>
/// </remarks>
public static class OpenApiConfiguration
{
    public const string DocumentName = "v1";

    public const string BearerScheme = "Bearer";

    /// <summary>The document the Swagger UI loads.</summary>
    public const string DocumentPath = "/openapi/v1.json";

    public static IServiceCollection AddNebiOpenApi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOpenApi(DocumentName, options =>
        {
            // HR, CRM, Chat and Tikito each own a CreateGroupCommand and a GroupResponse. They are
            // genuinely different types in different assemblies, and the default reference id is
            // the short type name, so three distinct schemas would collide on one name and two of
            // them would silently be dropped. Qualifying by the owning module keeps them apart
            // and makes a generated client name them the way the code does.
            options.CreateSchemaReferenceId = type => ModuleQualifiedSchemaId(type);

            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "Nebi Access Control",
                    Version = "v1",
                    Description =
                        "One application, two modules.\n\n" +
                        "**Access Management** is the control plane: groups, roles, permission " +
                        "assignments, group membership and scope configuration, per product and " +
                        "organization. Every call needs a bearer token issued for the `access-management` " +
                        "application context (see POST /dev/token) and an `access.*` permission in the " +
                        "organization it targets; being authenticated grants nothing on its own. One " +
                        "session administers every enabled product of its organization: HR, Tikito, Chat " +
                        "and CRM.\n\n" +
                        "**Authorization** is the data plane: it evaluates that configuration and answers " +
                        "`POST /authz/decide` for one target and `POST /authz/resolve-scope` for a " +
                        "collection. Each Nebi product runs its own gateway, calls those endpoints and " +
                        "enforces the answer itself. This application forwards no product traffic."
                };

                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[BearerScheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description =
                        "Paste a development token from POST /dev/token, or a token from the identity " +
                        "provider. The value is sent as: Authorization: Bearer {token}."
                };

                return Task.CompletedTask;
            });

            // Applied per operation rather than as a document-wide requirement, so the endpoints
            // that are not user-authenticated do not claim to be.
            options.AddOperationTransformer((operation, context, _) =>
            {
                var isAnonymous = context.Description.ActionDescriptor.EndpointMetadata
                    .OfType<Microsoft.AspNetCore.Authorization.IAllowAnonymous>()
                    .Any();

                // An empty list is not the same as no list. Absent means "whatever the document
                // requires"; empty says this operation requires nothing, which is what an
                // anonymous endpoint means and what stops the UI attaching a token to it.
                operation.Security = isAnonymous ? [] : [BearerRequirement(context.Document)];

                // The decision endpoint is restricted by a service credential rather than by a
                // user identity. Documenting it as a header keeps the restriction visible in the
                // UI instead of implied by prose, and it lives here rather than on the endpoint
                // so the Authorization module needs no OpenAPI dependency.
                if (string.Equals(context.Description.RelativePath, "authz/decide", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(context.Description.RelativePath, "authz/resolve-scope", StringComparison.OrdinalIgnoreCase))
                {
                    operation.Parameters ??= [];
                    operation.Parameters.Add(new OpenApiParameter
                    {
                        Name = "X-Nebi-Service-Token",
                        In = ParameterLocation.Header,
                        Required = false,
                        Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                        Description =
                            "The service credential, required when AuthorizationApi:RequiredServiceToken " +
                            "is configured. Unset by default in development so the application runs " +
                            "without setup; a deployed environment must set it and additionally restrict " +
                            "this endpoint to the gateway at the network level."
                    });
                }

                return Task.CompletedTask;
            });
        });

        return services;
    }

    /// <summary>
    /// "This operation needs the bearer token", as a requirement that survives serialization.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The host document is not optional decoration. A security requirement is written as the
    /// <i>name</i> of a scheme declared in components, and the reference finds that name by
    /// resolving against the document it belongs to. Constructed without one it resolves to
    /// nothing and the requirement serializes as an empty object: <c>"security": [ { } ]</c>.
    /// </para>
    /// <para>
    /// That is valid JSON and a valid OpenAPI document, so nothing fails — it simply means "this
    /// operation requires no scheme", and the Swagger UI dutifully sends the request without an
    /// Authorization header however many times the token is pasted into the Authorize dialog.
    /// Every requirement in this document is built here so there is one place for that to be
    /// right.
    /// </para>
    /// </remarks>
    internal static OpenApiSecurityRequirement BearerRequirement(OpenApiDocument? document) => new()
    {
        [new OpenApiSecuritySchemeReference(BearerScheme, document)] = []
    };

    /// <summary>Serves the document.</summary>
    public static WebApplication MapNebiOpenApi(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (!app.Environment.IsDevelopment())
        {
            return app;
        }

        app.MapOpenApi(DocumentPath).AllowAnonymous();

        return app;
    }

    public static WebApplication UseNebiSwaggerUi(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseSwaggerUI(swagger =>
        {
            swagger.SwaggerEndpoint(DocumentPath, "Nebi Access Control v1");
            swagger.RoutePrefix = "swagger";
            swagger.DocumentTitle = "Nebi Access Control";
        });

        return app;
    }

    /// <summary>
    /// A schema reference id that is unique across the product modules.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The default is the short type name, which is exactly what three product modules holding a
    /// type of the same name cannot have. The module segment of the namespace is prefixed
    /// instead, so <c>Nebi.AccessManagement.HR...GroupResponse</c> becomes <c>HrGroupResponse</c>
    /// and the CRM one becomes <c>CrmGroupResponse</c>.
    /// </para>
    /// <para>
    /// Types outside Access Management, and the shared contracts in the kernel, keep their plain
    /// name: there is only one of each, and renaming them would churn every generated client for
    /// no benefit.
    /// </para>
    /// </remarks>
    internal static string? ModuleQualifiedSchemaId(JsonTypeInfo type)
    {
        var name = OpenApiOptions.CreateDefaultSchemaReferenceId(type);

        if (name is null)
        {
            return null;
        }

        var module = ModuleOf(type.Type.Namespace);

        return module is null ? name : module + name;
    }

    /// <summary>The owning product module of a namespace, or null when it is not a product one.</summary>
    private static string? ModuleOf(string? ns) => ns switch
    {
        null => null,
        _ when ns.StartsWith("Nebi.AccessManagement.HR", StringComparison.Ordinal) => "Hr",
        _ when ns.StartsWith("Nebi.AccessManagement.CRM", StringComparison.Ordinal) => "Crm",
        _ when ns.StartsWith("Nebi.AccessManagement.Chat", StringComparison.Ordinal) => "Chat",
        _ when ns.StartsWith("Nebi.AccessManagement.Tikito", StringComparison.Ordinal) => "Tikito",
        _ => null
    };

}
