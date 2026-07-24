using System.Diagnostics.CodeAnalysis;
using Application;
using Application.Ports;
using Domain;

namespace Application.Tests;

/// <summary>
/// In-memory port doubles for the Application lifecycle tests (QA-7). They record
/// just enough interaction (call counts, last argument, cache contents) to assert
/// the handler's ordering and side effects without any real GitHub, cache, or
/// config - the ports are the seam that makes the use case unit-testable.
/// </summary>
internal sealed class FakeGitHubProfileProvider(ProfileFetchOutcome outcome) : IGitHubProfileProvider
{
    public int FetchCount { get; private set; }

    public string? LastLogin { get; private set; }

    public Task<ProfileFetchOutcome> FetchAsync(string login, CancellationToken cancellationToken = default)
    {
        FetchCount++;
        LastLogin = login;
        return Task.FromResult(outcome);
    }
}

internal sealed class FakeCharacterCache : ICharacterCache
{
    private readonly Dictionary<string, CharacterSheetDto> _store = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CachedMiss> _misses = new(StringComparer.Ordinal);

    public int SetCount { get; private set; }

    public int MissSetCount { get; private set; }

    public IReadOnlyDictionary<string, CharacterSheetDto> Entries => _store;

    public bool TryGet(string normalizedLogin, [NotNullWhen(true)] out CharacterSheetDto? sheet)
    {
        if (_store.TryGetValue(normalizedLogin, out var found))
        {
            sheet = found;
            return true;
        }

        sheet = null;
        return false;
    }

    public void Set(string normalizedLogin, CharacterSheetDto sheet)
    {
        SetCount++;
        _store[normalizedLogin] = sheet;
    }

    public bool TryGetMiss(string normalizedLogin, [NotNullWhen(true)] out CachedMiss? miss)
    {
        if (_misses.TryGetValue(normalizedLogin, out var found))
        {
            miss = found;
            return true;
        }

        miss = null;
        return false;
    }

    public void SetMiss(string normalizedLogin, CachedMiss miss)
    {
        MissSetCount++;
        _misses[normalizedLogin] = miss;
    }

    /// <summary>Pre-populate a warm entry without counting it as a handler write.</summary>
    public void Seed(string normalizedLogin, CharacterSheetDto sheet) => _store[normalizedLogin] = sheet;
}

internal sealed class FakeBlocklist(params long[] blocked) : IBlocklist
{
    private readonly HashSet<long> _blocked = [.. blocked];

    public bool IsBlocked(long accountId) => _blocked.Contains(accountId);
}
