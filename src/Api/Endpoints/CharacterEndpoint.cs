using System.Text.RegularExpressions;
using Api.Configuration;
using Api.Observability;
using Application;

namespace Api.Endpoints;

/// <summary>
/// BE-10/BE-11 - the one endpoint and the <em>only</em> place that knows HTTP status
/// codes exist (ADR-0004). It validates the username at the edge against GitHub's
/// grammar and rejects a non-match with 400 <em>before</em> any upstream call
/// (FR-004, SEC-012), then maps the handler's closed <see cref="GenerateResult"/>
/// union to a status code with an RFC-7807 ProblemDetails body (SEC-007):
/// Success→200, NotFound/Blocked/NotAPerson→404, Unavailable→503.
///
/// <para>Blocked returns the <em>same</em> generic 404 as NotFound on purpose: an
/// opt-out subject must be indistinguishable from a nonexistent one, so the endpoint
/// cannot be used to confirm that a specific account exists and has opted out
/// (SEC-025, and the profile-enumeration concern in the threat model).</para>
///
/// <para>BE-16 - the endpoint does not log per request. Cloud Run already reports
/// request count, status codes and latency as metrics, so per-request logs add cost
/// (unbounded under a bot flood - the SEC-003 log-amplification vector) for no gain.
/// The only request-driven log is a throttled degraded-state Warning emitted via
/// <see cref="ServiceHealthLog"/> when a lookup falls back to 503; the login never
/// appears in it (SEC-010).</para>
/// </summary>
public static partial class CharacterEndpoint
{
    /// <summary>GitHub's username grammar (FR-004): 1–39 chars of letters, digits and hyphens.</summary>
    private const int MaxUsernameLength = 39;

    // Anchored, culture-invariant, source-generated (compiled at build, not runtime),
    // with a hard match timeout - ReDoS-safe by construction (SEC-012). The pattern is
    // linear, but the length pre-check below means the engine never even sees an
    // over-long input.
    [GeneratedRegex("^[a-zA-Z0-9-]{1,39}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex UsernameGrammar();

    public static IEndpointRouteBuilder MapCharacterEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/character/{username}", GetCharacterAsync)
            .WithName("GetCharacter")
            .WithTags("Character")
            .RequireRateLimiting(RateLimitOptions.PerIpPolicy)
            .Produces<CharacterSheetDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return app;
    }

    private static async Task<IResult> GetCharacterAsync(
        string username,
        GenerateCharacterSheetHandler handler,
        ServiceHealthLog health,
        CancellationToken cancellationToken)
    {
        // Length cap first, then the regex - a 40+ char username is rejected in O(1)
        // and never reaches the GitHub call (SEC-012, SEC-T-3). Not logged: an invalid
        // username is bot noise, and Cloud Run counts the 400 for us.
        if (!IsValidUsername(username))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid username",
                detail: "Username must be 1–39 characters of letters, digits, or hyphens (GitHub's grammar).");
        }

        var result = await handler.HandleAsync(username, cancellationToken).ConfigureAwait(false);
        var (response, statusCode) = Map(result);

        // The one request-driven signal: a lookup that degraded to 503. Throttled inside
        // ServiceHealthLog so a flood can't turn this into per-request logging.
        if (statusCode == StatusCodes.Status503ServiceUnavailable)
        {
            health.RecordDegraded();
        }

        return response;
    }

    private static (IResult Response, int StatusCode) Map(GenerateResult result) => result switch
    {
        GenerateResult.Success success => (Results.Ok(success.Sheet), StatusCodes.Status200OK),

        // NotFound and Blocked are deliberately identical: an opt-out must not be
        // distinguishable from a nonexistent user (SEC-025).
        GenerateResult.NotFound => (NoSuchUser(), StatusCodes.Status404NotFound),
        GenerateResult.Blocked => (NoSuchUser(), StatusCodes.Status404NotFound),

        GenerateResult.NotAPerson => (Results.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Personal profiles only",
            detail: "Rolls & Repos builds character sheets for personal GitHub profiles, "
                + "not organizations or bots."), StatusCodes.Status404NotFound),

        GenerateResult.Unavailable => (Results.Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "GitHub is unavailable",
            detail: "GitHub could not be reached just now. Please try again shortly."),
            StatusCodes.Status503ServiceUnavailable),

        _ => throw new InvalidOperationException(
            $"Unhandled use-case outcome: {result.GetType().Name}."),
    };

    private static bool IsValidUsername(string username) =>
        username.Length is > 0 and <= MaxUsernameLength && UsernameGrammar().IsMatch(username);

    private static IResult NoSuchUser() => Results.Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "No such user",
        detail: "No public GitHub user with that username was found.");
}
