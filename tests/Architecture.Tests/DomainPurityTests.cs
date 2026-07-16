using System.Text.RegularExpressions;

namespace Architecture.Tests;

/// <summary>
/// DOM-1 — the Domain is a pure, framework-free core (NFR-005, NFR-006, ADR-0006): no clock,
/// randomness, IO, JSON, HTTP, or third-party packages. Enforced two ways — a static source scan
/// for forbidden types (implicit usings would otherwise hide the namespaces), and a check that the
/// Domain project references no NuGet package.
/// </summary>
public sealed class DomainPurityTests
{
    private static readonly string DomainDir = Path.Combine(RepoRoot(), "src", "Domain");

    // Case-sensitive, word-boundary matches — catches nondeterminism/IO/HTTP/JSON usage.
    private static readonly Regex Forbidden = new(
        @"\b(DateTime|DateTimeOffset|DateOnly|TimeOnly|Stopwatch|Random|Guid|Environment|Console|HttpClient|JsonSerializer|StreamReader|StreamWriter|WebClient)\b",
        RegexOptions.Compiled);

    [Fact]
    [Trait("task", "DOM-1")]
    public void Domain_source_uses_no_clock_randomness_io_or_serialization()
    {
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(DomainDir, "*.cs", SearchOption.AllDirectories))
        {
            foreach (Match match in Forbidden.Matches(File.ReadAllText(file)))
            {
                offenders.Add($"{Path.GetFileName(file)}: '{match.Value}'");
            }
        }

        Assert.True(offenders.Count == 0,
            "Domain must stay pure (DOM-1). Forbidden usage found:\n  " + string.Join("\n  ", offenders));
    }

    [Fact]
    [Trait("task", "DOM-1")]
    public void Domain_project_references_no_nuget_package()
    {
        var csproj = File.ReadAllText(Path.Combine(DomainDir, "Domain.csproj"));
        Assert.DoesNotContain("PackageReference", csproj);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RollsAndRepos.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Could not locate the repo root (RollsAndRepos.slnx).");
    }
}
