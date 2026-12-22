namespace Nebi.Authorization.Configuration;

/// <summary>
/// Thrown when deployment configuration is invalid. Always fatal: the proxy refuses to start
/// rather than run with a configuration whose authorization behaviour is undefined.
/// </summary>
public sealed class ProxyConfigurationException : Exception
{
    public ProxyConfigurationException(string summary, IReadOnlyList<string> errors)
        : base(BuildMessage(summary, errors))
    {
        Errors = errors;
    }

    public IReadOnlyList<string> Errors { get; }

    private static string BuildMessage(string summary, IReadOnlyList<string> errors)
    {
        var lines = errors.Select(error => "  - " + error);
        return summary + Environment.NewLine + string.Join(Environment.NewLine, lines);
    }
}
