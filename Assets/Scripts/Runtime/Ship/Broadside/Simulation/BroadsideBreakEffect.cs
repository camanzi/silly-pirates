using System.Collections.Generic;

/// <summary>
/// What breaking a part does to its owner, as data the simulation can replay: which damage rules disappear
/// from the owner (by <see cref="DamageRule.SourceId"/>), which are appended, and whether the owner is sent
/// to the back of the turn queue. Built by an <see cref="IBroadsideBreakEffectSource"/> at snapshot time and
/// read-only afterwards (simulated targets share it across clones).
/// </summary>
public sealed class BroadsideBreakEffect
{
    /// <summary>Source ids of the owner's rules removed on break (the behaviors the part had granted).</summary>
    public readonly List<int> RemovedSourceIds = new();

    /// <summary>Rules appended to the end of the owner's pipeline on break, in order.</summary>
    public readonly List<DamageRule> AddedRules = new();

    /// <summary>Whether the break sends the owner behind every other agent in the turn queue.</summary>
    public bool SendOwnerToBack;

    public bool IsEmpty => RemovedSourceIds.Count == 0 && AddedRules.Count == 0 && !SendOwnerToBack;

    /// <summary>
    /// Applies the effect to <paramref name="owner"/> inside <paramref name="state"/>: strips the removed
    /// sources, appends the added rules, and moves the owner to the back of the queue when required (only
    /// a living turn agent: a dead one has already left the queue).
    /// </summary>
    public void ApplyTo(BroadsideSimTarget owner, BroadsideSimState state)
    {
        if (owner == null) return;

        List<DamageRule> rules = owner.Rules;
        for (int i = rules.Count - 1; i >= 0; i--)
            if (RemovedSourceIds.Contains(rules[i].SourceId)) rules.RemoveAt(i);

        rules.AddRange(AddedRules);

        if (SendOwnerToBack && owner.IsAlive && state != null) state.SendToBack(owner);
    }

    public override string ToString()
        => $"-{RemovedSourceIds.Count} rules, +{AddedRules.Count} rules{(SendOwnerToBack ? ", to back" : "")}";
}
