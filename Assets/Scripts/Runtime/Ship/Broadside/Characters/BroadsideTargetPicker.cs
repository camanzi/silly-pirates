using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pure target choice: walks a character's fallback chain and returns the best candidate of the first
/// character that finds a valid one. Deterministic: ties go Primary (higher) → Secondary (higher) →
/// StableOrder (lower). Shared by the simulator and by the live re-pick at firing time.
/// </summary>
public static class BroadsideTargetPicker
{
    /// <summary>Hard stop on the chain length, on top of the loop guard.</summary>
    public const int MaxChainDepth = 16;

    /// <summary>
    /// Picks among the living <paramref name="candidates"/> (dead ones are ignored). When the whole chain
    /// finds nothing valid — or <paramref name="character"/> is null — falls back on the living candidate
    /// with the lowest StableOrder, of the starting character's <see cref="BroadsideCharacterSO.TargetKind"/>
    /// first and then a body (Body when the character is null), logs a warning and returns
    /// <paramref name="usedCharacter"/> null. False when no candidate of those kinds is alive: a body
    /// character never falls back on a part.
    /// </summary>
    public static bool TryPick(BroadsideCharacterSO character, IReadOnlyList<BroadsideSimTarget> candidates,
                               in BroadsideScoringContext context, out int targetId, out BroadsideCharacterSO usedCharacter)
    {
        targetId = -1;
        usedCharacter = null;
        if (candidates == null || candidates.Count == 0) return false;

        BroadsideCharacterSO current = character;
        for (int depth = 0; current != null && depth < MaxChainDepth; depth++)
        {
            if (IsRevisit(character, current, depth)) break;

            if (TryPickWith(current, candidates, context, out targetId))
            {
                usedCharacter = current;
                return true;
            }
            current = current.Fallback;
        }

        // Chain exhausted (or missing): never leave an armed equipment idle while something can be shot.
        // The starting character's kind first, then bodies: a body character never ends up on a part.
        BroadsideTargetKind preferred = character != null ? character.TargetKind : BroadsideTargetKind.Body;
        BroadsideSimTarget first = FirstAliveInStableOrder(candidates, preferred);
        if (first == null && preferred != BroadsideTargetKind.Body)
            first = FirstAliveInStableOrder(candidates, BroadsideTargetKind.Body);
        if (first == null) return false;

        Debug.LogWarning($"[{nameof(BroadsideTargetPicker)}] The fallback chain of " +
                         $"'{(character != null ? character.name : "no character")}' found no valid target: " +
                         $"shooting the first living one in stable order (#{first.Id}). End the chain on an always-valid character.");
        targetId = first.Id;
        return true;
    }

    /// <summary>The best candidate for one character, ignoring its fallback. False when none is valid.</summary>
    public static bool TryPickWith(BroadsideCharacterSO character, IReadOnlyList<BroadsideSimTarget> candidates,
                                   in BroadsideScoringContext context, out int targetId)
    {
        targetId = -1;
        if (character == null || candidates == null) return false;

        BroadsideSimTarget best = null;
        BroadsideScore bestScore = BroadsideScore.Invalid;
        BroadsideTargetKind kind = character.TargetKind;

        for (int i = 0; i < candidates.Count; i++)
        {
            BroadsideSimTarget candidate = candidates[i];
            if (candidate == null || !candidate.IsAlive || candidate.Kind != kind) continue;

            BroadsideScore score = character.Score(new BroadsideTargetView(candidate), context);
            if (!score.IsValid) continue;

            if (best == null || IsBetter(score, candidate.StableOrder, bestScore, best.StableOrder))
            {
                best = candidate;
                bestScore = score;
            }
        }

        if (best == null) return false;
        targetId = best.Id;
        return true;
    }

    /// <summary>The living candidate of <paramref name="kind"/> with the lowest StableOrder, or null.</summary>
    public static BroadsideSimTarget FirstAliveInStableOrder(IReadOnlyList<BroadsideSimTarget> candidates, BroadsideTargetKind kind)
    {
        BroadsideSimTarget first = null;
        if (candidates == null) return null;

        for (int i = 0; i < candidates.Count; i++)
        {
            BroadsideSimTarget candidate = candidates[i];
            if (candidate == null || !candidate.IsAlive || candidate.Kind != kind) continue;
            if (first == null || candidate.StableOrder < first.StableOrder) first = candidate;
        }
        return first;
    }

    /// <summary>The tie-break order: Primary↓, Secondary↓, StableOrder↑.</summary>
    public static bool IsBetter(in BroadsideScore score, int stableOrder, in BroadsideScore other, int otherStableOrder)
    {
        if (score.Primary != other.Primary) return score.Primary > other.Primary;
        if (score.Secondary != other.Secondary) return score.Secondary > other.Secondary;
        return stableOrder < otherStableOrder;
    }

    // True when the character at position `depth` of the chain already appeared earlier in it. O(depth²)
    // with no allocation: the chain is a handful of links.
    private static bool IsRevisit(BroadsideCharacterSO start, BroadsideCharacterSO current, int depth)
    {
        BroadsideCharacterSO walker = start;
        for (int i = 0; i < depth && walker != null; i++)
        {
            if (walker == current) return true;
            walker = walker.Fallback;
        }
        return false;
    }
}
