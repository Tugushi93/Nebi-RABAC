using Nebi.Api;
using Nebi.Authorization.Configuration;

var app = NebiApiHost.Create(new WebApplicationOptions { Args = args });

try
{
    // Fail fast and loudly. Serving traffic with inconsistent product, route or permission
    // configuration would mean answering requests with undefined authorization behaviour, which
    // is worse than not answering them at all.
    app.ValidateAndReport();
}
catch (ProxyConfigurationException exception)
{
    app.Logger.LogCritical("{Message}", exception.Message);
    return 1;
}

await app.RunAsync();
return 0;

/// <summary>Exposed so the integration tests can reference this assembly.</summary>
public partial class Program;
