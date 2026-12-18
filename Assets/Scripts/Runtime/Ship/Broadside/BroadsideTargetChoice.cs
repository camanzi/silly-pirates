/// <summary>Where a frozen broadside target comes from.</summary>
public enum BroadsideChoiceSource
{
    /// <summary>Nothing picked yet: the next plan rebuild picks it through the equipment's character.</summary>
    None = 0,
    /// <summary>Picked automatically by the character on awakening, then frozen.</summary>
    Auto = 1,
    /// <summary>
    /// Set by a mechanic that overwrites the automatic aim (hook for a later tranche). Not to be confused with a
    /// manual equipment (<see cref="OffensiveEquipment"/>), which the player activates and aims and which never
    /// enters the broadside.
    /// </summary>
    Override = 2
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
    public static BroadsideTargetChoice Override(ITargettable target) => new(target, BroadsideChoiceSource.Override);

    public bool HasChoice => Source != BroadsideChoiceSource.None;
}
