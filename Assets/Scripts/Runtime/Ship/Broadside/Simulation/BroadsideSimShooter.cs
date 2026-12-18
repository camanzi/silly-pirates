using System.Collections.Generic;

/// <summary>One armed equipment as the simulation sees it.</summary>
public sealed class BroadsideSimShooter
{
    /// <summary>Identifies the equipment in the snapshot's <see cref="BroadsideIdMap"/> and in the plan.</summary>
    public int SlotIndex;

    /// <summary>Firing priority of the zone tile it stands on: lower fires first, equal fires together.</summary>
    public int Priority;

    public BroadsideCharacterSO Character;
    public BroadsideShotProfile Profile;

    /// <summary>The frozen choice. <see cref="BroadsideChoiceSource.None"/> = pick it now (initial pick).</summary>
    public BroadsideChoiceSource ChoiceSource;

    /// <summary>Id of the frozen target, -1 when none or when that target is no longer in the snapshot.</summary>
    public int ChoiceTargetId = -1;

    /// <summary>Targets the ability accepts (live <see cref="AbilityBase.IsValidTarget"/>). Null = every target.</summary>
    public List<int> AllowedTargetIds;

    public bool Allows(int targetId) => AllowedTargetIds == null || AllowedTargetIds.Contains(targetId);

    public override string ToString() => $"slot {SlotIndex} p{Priority} {Profile} choice {ChoiceSource}#{ChoiceTargetId}";
}
