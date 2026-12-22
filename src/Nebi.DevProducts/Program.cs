using System.Text.Json;

// Nebi.DevProducts
//
// A stand-in for the destination product APIs, for interactive local testing only.
//
// It is not a product, and it implements no business logic: every request is echoed back with
// the method, path, body and the identity headers the proxy attached. That is enough to answer
// the only question this host exists to answer -- did the request actually arrive, and with what
// context -- without pointing the local environment at a real HR or CRM deployment.
//
// It performs no authorization of its own. In a real deployment a product sits behind a
// protected ingress and authenticates the proxy as a peer; see the trust boundary section of the
// README. Nothing here should be copied into a product.

var builder = WebApplication.CreateSlimBuilder(args);

var app = builder.Build();

app.MapGet("/health/live", () => Results.Ok("alive"));

app.Run(async context =>
{
    using var reader = new StreamReader(context.Request.Body);
    var body = await reader.ReadToEndAsync();

    var echo = new
    {
        service = "Nebi.DevProducts",
        method = context.Request.Method,
        path = context.Request.Path.Value,
        query = context.Request.QueryString.Value,
        body,
        identity = new
        {
            userId = Header(context, "X-Nebi-User-Id"),
            organizationId = Header(context, "X-Nebi-Organization-Id"),
            productId = Header(context, "X-Nebi-Product-Id"),
            permissionKey = Header(context, "X-Nebi-Permission-Key"),
            authorizationMode = Header(context, "X-Nebi-Authorization-Mode"),
            correlationId = Header(context, "X-Correlation-Id")
        }
    };

    context.Response.StatusCode = StatusCodes.Status200OK;
    context.Response.ContentType = "application/json";
    context.Response.Headers["X-Dev-Product-Handled"] = "true";

    await context.Response.WriteAsync(JsonSerializer.Serialize(
        echo,
        new JsonSerializerOptions { WriteIndented = true }));
});

app.Run();

static string? Header(HttpContext context, string name)
    => context.Request.Headers.TryGetValue(name, out var value) ? value.ToString() : null;
