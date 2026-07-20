using System.Reflection;
using NetArchTest.Rules;

namespace Architecture.Tests;

/// <summary>
/// QA-9 - the Dependency Rule made executable (ADR-0001, ADR-0009, NFR-013).
///
/// Clean Architecture's one rule: source-code dependencies point only inward.
///     Domain  ◂──  Application  ◂──  Infrastructure  ◂──  Api
/// An inner layer must never name an outer one. These tests fail the build the
/// moment a stray <c>using</c> points the wrong way.
///
/// Dependencies are matched by namespace, so asserting "must not depend on Api"
/// needs only the inner assembly under test - the ASP.NET Api assembly is never
/// loaded here, which keeps this a plain, framework-free test project.
/// </summary>
public sealed class DependencyRuleTests
{
    private static readonly Assembly DomainAssembly = Assembly.Load("Domain");
    private static readonly Assembly ApplicationAssembly = Assembly.Load("Application");
    private static readonly Assembly InfrastructureAssembly = Assembly.Load("Infrastructure");

    private const string DomainNs = "Domain";
    private const string ApplicationNs = "Application";
    private const string InfrastructureNs = "Infrastructure";
    private const string ApiNs = "Api";

    [Fact]
    [Trait("task", "QA-9")]
    public void Domain_has_no_dependency_on_any_outer_layer()
    {
        var result = Types.InAssembly(DomainAssembly)
            .Should()
            .NotHaveDependencyOnAny(ApplicationNs, InfrastructureNs, ApiNs)
            .GetResult();

        Assert.True(result.IsSuccessful, Explain("Domain", result));
    }

    [Fact]
    [Trait("task", "QA-9")]
    public void Application_depends_on_nothing_but_Domain()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .Should()
            .NotHaveDependencyOnAny(InfrastructureNs, ApiNs)
            .GetResult();

        Assert.True(result.IsSuccessful, Explain("Application", result));
    }

    [Fact]
    [Trait("task", "QA-9")]
    public void Infrastructure_does_not_leak_into_Api()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .Should()
            .NotHaveDependencyOn(ApiNs)
            .GetResult();

        Assert.True(result.IsSuccessful, Explain("Infrastructure", result));
    }

    private static string Explain(string layer, TestResult result) =>
        $"{layer} violates the Dependency Rule. Offending types: " +
        string.Join(", ", result.FailingTypeNames ?? Enumerable.Empty<string>());
}
