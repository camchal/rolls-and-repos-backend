using System.Reflection;
using NetArchTest.Rules;

namespace Architecture.Tests;

/// <summary>
/// DOM-1 — the Domain's framework-freedom made executable (ADR-0006, NFR-005,
/// NFR-006). The pure core must not touch the clock, randomness, IO, HTTP, JSON,
/// DI, or ASP.NET — reading any of them would break byte-for-byte determinism or
/// rot the golden fixtures as time passes. (Zero third-party <i>packages</i> is
/// enforced structurally by Domain.csproj carrying no PackageReference.)
/// </summary>
public sealed class DomainPurityTests
{
    private static readonly Assembly DomainAssembly = Assembly.Load("Domain");

    private static readonly string[] ForbiddenDependencies =
    [
        "System.Net.Http",        // no HttpClient / network
        "System.IO",              // no file or stream IO
        "System.Text.Json",       // no serialization in the core
        "Microsoft",              // no ASP.NET, DI, logging, or other framework types
        "System.Random",          // no unseeded randomness (NFR-005)
        "System.DateTime",        // no clock — covers DateTime and DateTimeOffset (ADR-0006)
        "System.DateOnly",
        "System.TimeOnly",
        "System.TimeProvider",
    ];

    [Fact]
    [Trait("task", "DOM-1")]
    public void Domain_is_pure_and_framework_free()
    {
        var result = Types.InAssembly(DomainAssembly)
            .Should()
            .NotHaveDependencyOnAny(ForbiddenDependencies)
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            "Domain must stay pure. Offending types: "
            + string.Join(", ", result.FailingTypeNames ?? Enumerable.Empty<string>()));
    }
}
