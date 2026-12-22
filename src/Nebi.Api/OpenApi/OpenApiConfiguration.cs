using Microsoft.OpenApi;

namespace Nebi.Api.OpenApi;

/// <summary>
/// One OpenAPI document and one Swagger UI for the whole application.
/// </summary>
/// <remarks>
/// <para>
/// The Access Management endpoints are minimal APIs and describe themselves. The proxy routes do
/// not: they are YARP configuration, not endpoints with metadata, so nothing about them appears
/// in a generated document. They are merged in from the product catalog and the endpoint
/// permission manifests, which is what already defines which method and path of which product is
/// protected and by which key. The description therefore cannot drift from the routes the
/// application actually serves.
/// </para>
/// <para>
/// Each surface keeps its own tags, so the UI shows Access Management split by resource, the
/// internal decision API on its own, and one group per routed product.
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

    /// <summary>The document the Swagger UI loads: generated endpoints plus the proxy routes.</summary>
    public const string DocumentPath = "/openapi/v1.json";

    public static IServiceCollection AddNebiOpenApi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOpenApi(DocumentName, options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "Nebi Access Control",
                    Version = "v1",
                    Description =
                        "One application, three modules.\n\n" +
                        "**Access Management** is the control plane: groups, roles, permission " +
                        "assignments, group membership and scope configuration, per product and " +
                        "organization. Every call needs a bearer token and an `access.*` permission in " +
                        "the organization it targets; being authenticated grants nothing on its own.\n\n" +
                        "**Authorization** is the data plane: it evaluates that configuration. The proxy " +
                        "reaches it by an in-process call, not over HTTP.\n\n" +
                        "**Proxy** groups are the protected product routes served through YARP. They need " +
                        "a bearer token and, for callers in more than one organization, the " +
                        "`X-Nebi-Active-Organization` header. A request reaches the product only when the " +
                        "decision allows it."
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
                if (string.Equals(context.Description.RelativePath, "authz/decide", StringComparison.OrdinalIgnoreCase))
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

            // The proxy routes are merged in here, during generation, so the UI loads one
            // document describing the whole application.
            options.AddDocumentTransformer<ProxyRouteDocumentTransformer>();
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

}
