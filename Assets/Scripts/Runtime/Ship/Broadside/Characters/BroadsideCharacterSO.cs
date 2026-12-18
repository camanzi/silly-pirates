using UnityEngine;

/// <summary>
/// The "character" of an offensive equipment: the criterion it aims its broadside with. Assigned per
/// equipment from the Inspector.
///
/// Stateless template shared by every equipment referencing it: never keep per-combat data in a subclass.
/// When no target satisfies the criterion (<see cref="Score"/> invalid for all of them), the picker walks to
/// <see cref="Fallback"/>, and so on down the chain; the chain should end on a character that is always
/// valid (<see cref="AnyTargetBroadsideCharacterSO"/>). Chains may cross target kinds (part ↔ body).
/// </summary>
public abstract class BroadsideCharacterSO : ScriptableObject
{
    [Tooltip("Character used when no target satisfies this one. Chain it down to an always-valid character (Any Target)")]
    [SerializeField] private BroadsideCharacterSO _fallback;

    /// <summary>Internal setter: test seam, the field is authored in the Inspector.</summary>
    public BroadsideCharacterSO Fallback { get => _fallback; internal set => _fallback = value; }

    /// <summary>Which kind of target this character considers. Base characters aim at bodies.</summary>
    public virtual BroadsideTargetKind TargetKind => BroadsideTargetKind.Body;

    /// <summary>False for a terminal character that is valid on any target and needs no fallback.</summary>
    protected virtual bool RequiresFallback => true;

    /// <summary>
    /// Scores one living candidate of <see cref="TargetKind"/>. Pure: no side effects, no randomness.
    /// Healing/immunity handling is up to each character.
    /// </summary>
    public abstract BroadsideScore Score(in BroadsideTargetView target, in BroadsideScoringContext context);

    protected virtual void OnValidate()
    {
        if (RequiresFallback && _fallback == null)
            Debug.LogWarning($"[{nameof(BroadsideCharacterSO)}] '{name}' has no fallback: when no target satisfies it " +
                             "the broadside falls back on the first living target in stable order.", this);

        if (HasCycle(this))
            Debug.LogWarning($"[{nameof(BroadsideCharacterSO)}] '{name}': its fallback chain loops back on itself. " +
                             "The picker stops at the loop, end the chain on an always-valid character.", this);
    }

    /// <summary>True when following <see cref="Fallback"/> from <paramref name="start"/> revisits a character.</summary>
    internal static bool HasCycle(BroadsideCharacterSO start)
    {
        // Floyd: no allocation, works on any chain length.
        BroadsideCharacterSO slow = start, fast = start;
        while (fast != null && fast.Fallback != null)
        {
            slow = slow.Fallback;
            fast = fast.Fallback.Fallback;
            if (slow == fast) return true;
        }
        return false;
    }
}
