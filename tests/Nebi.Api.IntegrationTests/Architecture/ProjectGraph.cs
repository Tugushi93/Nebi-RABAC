using System.Xml.Linq;

namespace Nebi.Api.IntegrationTests.Architecture;

/// <summary>
/// The solution's project references, read from the .csproj files on disk.
/// </summary>
/// <remarks>
/// <para>
/// Reflection over a built assembly is not enough on its own. The C# compiler emits a reference
/// only for an assembly whose types are actually used, so a project reference added today and
/// used tomorrow is invisible to <see cref="System.Reflection.Assembly.GetReferencedAssemblies"/>
/// until the day it is used — which is the day it is too late. The declared reference is the
/// thing the rules are about, so the rules are checked against the declaration.
/// </para>
/// <para>
/// This is deliberately a few lines of XML reading rather than an architecture-testing package.
/// The question being asked — which project names which — is answered exactly by the file that
/// states it, and a dependency added to assert the absence of dependencies would be a poor trade.
/// </para>
/// </remarks>
internal sealed class ProjectGraph
{
    private readonly Dictionary<string, string> _paths;
    private readonly Dictionary<string, IReadOnlyList<string>> _references;

    private ProjectGraph(
        Dictionary<string, string> paths,
        Dictionary<string, IReadOnlyList<string>> references)
    {
        _paths = paths;
        _references = references;
    }

    /// <summary>The working tree the solution lives in.</summary>
    public static string Root { get; } = RepositoryRoot();

    public static ProjectGraph Load()
    {
        var root = Root;

        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        var references = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        foreach (var file in Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories))
        {
            // bin and obj carry generated copies of project files. Reading one would count a
            // reference twice, or count a stale one that the real project no longer declares.
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            var name = Path.GetFileNameWithoutExtension(file);
            paths[name] = Path.GetRelativePath(root, file).Replace('\\', '/');

            references[name] = XDocument.Load(file)
                .Descendants("ProjectReference")
                .Select(element => element.Attribute("Include")?.Value)
                .Where(include => !string.IsNullOrWhiteSpace(include))
                .Select(include => Path.GetFileNameWithoutExtension(include!.Replace('\\', '/')))
                .ToArray();
        }

        return new ProjectGraph(paths, references);
    }

    public IReadOnlyCollection<string> ProjectNames => _paths.Keys;

    /// <summary>The project's path relative to the repository root, with forward slashes.</summary>
    public string PathOf(string project) => _paths[project];

    /// <summary>The projects this one names directly.</summary>
    public IReadOnlyList<string> ReferencesOf(string project)
        => _references.TryGetValue(project, out var found) ? found : [];

    /// <summary>
    /// Every project reachable from this one, which is what actually has to be present to build it.
    /// </summary>
    public IReadOnlySet<string> TransitiveClosureOf(string project)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>([project]);

        while (pending.Count > 0)
        {
            var current = pending.Pop();

            foreach (var reference in ReferencesOf(current))
            {
                if (seen.Add(reference))
                {
                    pending.Push(reference);
                }
            }
        }

        return seen;
    }

    /// <summary>
    /// True when the project lives in the products directory.
    /// </summary>
    /// <remarks>
    /// A name this graph does not know is not a product. The reflection checks pass framework
    /// assembly names through here, and a missing key would be an exception rather than an answer.
    /// </remarks>
    public bool IsProductModule(string project)
        => _paths.TryGetValue(project, out var path)
           && (path.StartsWith("src/Modules/AccessManagement/HR/", StringComparison.Ordinal)
               || path.StartsWith("src/Modules/AccessManagement/CRM/", StringComparison.Ordinal)
               || path.StartsWith("src/Modules/AccessManagement/Chat/", StringComparison.Ordinal)
               || path.StartsWith("src/Modules/AccessManagement/Tikito/", StringComparison.Ordinal));

    public IReadOnlyList<string> ProductModules()
        => [.. ProjectNames.Where(IsProductModule).OrderBy(name => name, StringComparer.Ordinal)];

    /// <summary>
    /// The first reference cycle found, as the path that closes it, or null when the graph is
    /// acyclic.
    /// </summary>
    public IReadOnlyList<string>? FindCycle()
    {
        var finished = new HashSet<string>(StringComparer.Ordinal);
        var onPath = new List<string>();

        foreach (var project in ProjectNames.OrderBy(name => name, StringComparer.Ordinal))
        {
            var cycle = Walk(project);

            if (cycle is not null)
            {
                return cycle;
            }
        }

        return null;

        IReadOnlyList<string>? Walk(string project)
        {
            var alreadyOnPath = onPath.IndexOf(project);

            if (alreadyOnPath >= 0)
            {
                return [.. onPath.Skip(alreadyOnPath), project];
            }

            if (!finished.Add(project))
            {
                return null;
            }

            onPath.Add(project);

            foreach (var reference in ReferencesOf(project))
            {
                var cycle = Walk(reference);

                if (cycle is not null)
                {
                    return cycle;
                }
            }

            onPath.RemoveAt(onPath.Count - 1);
            return null;
        }
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Nebi.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException(
                $"No Nebi.sln above '{AppContext.BaseDirectory}'. The architecture tests read the " +
                "project files from the working tree and cannot run outside it.");
    }
}
