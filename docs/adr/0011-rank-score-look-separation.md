# ADR-0011: Separate Score, Rank, and Look

**Status:** Accepted - 2026-07-15

## Context
We want a video-game-style rank/tier on stats (dull metals → vibrant, with
effects at the top). The explicit goal is that the presentation be freely
changeable and never coupled to the data - the first visual iteration will be
thrown away.

## Decision
Model rank as **three independent layers**:
1. **Score** - the 3–20 ability value (existing).
2. **Rank** - a pure function bucketing a score into a `tierIndex` (0…N-1) via a
   **versioned threshold table**; the Domain emits only `tierIndex` + `rankVersion`.
   Overall rank = the tier of the highest ability (the class-defining one).
3. **Look** - names, colors, gradients, and effects live entirely in the
   frontend as a single rank-theme map keyed by `tierIndex`, ideally via CSS
   custom properties.

The backend never emits a name, color, or effect.

## Consequences
- The entire rank aesthetic (names, palette, effects, visual tier count) changes
  with a one-file frontend edit - zero backend change (satisfies the decoupling
  goal directly).
- Tier count is data (threshold-table length), not logic (FR-056).
- Rank inherits determinism, fairness (lowest tier dignified), and monotonicity
  from the score it derives from; `rankVersion` makes threshold changes visible.

## Alternatives rejected
- Backend emits colors/names: couples data to presentation; every restyle is a
  backend change.
- Rank from raw metric/percentile: needs its own distribution + calibration and
  a second fairness surface; the score is already the single source of truth.
