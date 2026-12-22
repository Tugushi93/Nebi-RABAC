using Nebi.Api;

var app = NebiApiHost.Create(new WebApplicationOptions { Args = args });

await app.RunAsync();

/// <summary>Exposed so the integration tests can reference this assembly.</summary>
public partial class Program;
