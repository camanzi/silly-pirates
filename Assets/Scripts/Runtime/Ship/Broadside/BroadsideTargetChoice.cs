/// <summary>Where a frozen broadside target comes from.</summary>
public enum BroadsideChoiceSource
{
    /// <summary>Nothing picked yet: the next plan rebuild picks it through the equipment's character.</summary>
    None,
    /// <summary>Picked automatically by the character on awakening, then frozen.</summary>
    Auto,
    /// <summary>Set by the player (override, hook for a later tranche).</summary>
    Manual
}

/// <summary>
/// The target an armed equipment committed to. Never changes on its own: when it dies in an earlier wave the
/// simulation retargets for that broadside only, and this choice stays as it is.
/// </summary>
public readonly struct BroadsideTargetChoice
{
    public readonly ITargettable Target;
    public readonly BroadsideChoiceSource Source;

    private BroadsideTargetChoice(ITargettable target, BroadsideChoiceSource source)
    {
        Target = target;
        Source = source;
    }

    public static BroadsideTargetChoice None => default;
    public static BroadsideTargetChoice Auto(ITargettable target) => new(target, BroadsideChoiceSource.Auto);
    public static BroadsideTargetChoice Manual(ITargettable target) => new(target, BroadsideChoiceSource.Manual);

    public bool HasChoice => Source != BroadsideChoiceSource.None;
}
