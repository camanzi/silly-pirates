using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pure replica of <see cref="HealthController.TakeDamage"/> and its HP bookkeeping, driven by
/// <see cref="DamageRule"/>s instead of live behaviors. Used by the broadside simulation to know what a hit
/// will do before it lands. No side effects: hit trackers, events and death callbacks are not simulated.
/// </summary>
public static class DamagePrediction
{
    /// <summary>
    /// Applies the rules in sequence, exactly as TakeDamage runs the behaviors, and fills
    /// <see cref="DamagePayload.ResistanceMultiplier"/> the same way. A negative Amount means healing.
    /// </summary>
    public static DamagePayload Predict(DamagePayload payload, IReadOnlyList<DamageRule> rules)
    {
        float originalAmount = payload.Amount;
        if (rules != null)
            for (int i = 0; i < rules.Count; i++) payload = rules[i].Apply(payload);

        payload.ResistanceMultiplier = originalAmount > 0f ? payload.Amount / originalAmount : 1f;
        return payload;
    }

    /// <summary>
    /// The HP left after an already-modified <paramref name="amount"/> lands, as ApplyDamage/ApplyHeal do:
    /// nothing happens to a dead target, damage floors at 0, a negative amount heals up to
    /// <paramref name="maxHp"/>.
    /// </summary>
    public static float ApplyToHp(float hp, float maxHp, float amount)
    {
        if (hp <= 0f) return hp;
        if (amount < 0f) return Mathf.Min(maxHp, hp - amount);
        return Mathf.Max(0f, hp - amount);
    }
}
