using Domain.Ranking;

namespace Domain.Services;

/// <summary>
/// DOM-12 - buckets a 3–20 ability score into a <c>tierIndex</c> via the versioned
/// <see cref="RankThresholdTable"/> (FR-050). The result is monotonic non-decreasing
/// in the score - a higher score never yields a lower tier (FR-053) - and the Domain
/// emits only the numeric index; names/colors/effects live in the frontend (FR-052,
/// ADR-0011). Overall rank is the tier of the highest ability score, i.e. the
/// class-defining ability (FR-051), computed by the caller via <see cref="TierOf"/>.
/// </summary>
public static class RankCalculator
{
    public static int TierOf(int score, RankThresholdTable table)
    {
        var tier = 0;
        for (var i = 0; i < table.LowerBounds.Count; i++)
        {
            if (score >= table.LowerBounds[i])
            {
                tier = i;
            }
            else
            {
                break; // ascending table: once below a bound, every higher bound is above too.
            }
        }

        return tier;
    }
}
