/// <summary>When an equipment's ability fires.</summary>
public enum EquipmentActivation
{
    /// <summary>The crew activates it and the player aims it (e.g. the net thrower).</summary>
    Manual,
    /// <summary>It acts by itself during the ship's turn (automatic cannons, the agility booster).</summary>
    Broadside
}

/// <summary>What an equipment's ability acts on.</summary>
public enum EquipmentTargeting
{
    /// <summary>Enemy bodies, i.e. turn agents.</summary>
    Enemies,
    /// <summary>Enemy parts ("satellites").</summary>
    Satellites,
    /// <summary>The player's own ship: every non-offensive equipment (utility, healing).</summary>
    Ship
}

/// <summary>Classifies an equipment for the ability card. The overloads on plain values are the pure, testable core.</summary>
public static class EquipmentTooltipUtils
{
    public static EquipmentActivation GetActivation(bool isAutoActivated)
        => isAutoActivated ? EquipmentActivation.Broadside : EquipmentActivation.Manual;

    /// <param name="isOffensive">An <see cref="OffensiveEquipment"/>, manual or automatic.</param>
    /// <param name="automaticMode">The target mode of an <see cref="AutomaticOffensiveEquipment"/>; null for a manual one.</param>
    public static EquipmentTargeting GetTargeting(bool isOffensive, BroadsideTargetMode? automaticMode)
    {
        if (!isOffensive) return EquipmentTargeting.Ship;
        // A manual offensive equipment is aimed by the player, but only ever at turn agents, never at parts.
        if (!automaticMode.HasValue) return EquipmentTargeting.Enemies;
        return automaticMode.Value == BroadsideTargetMode.Satellite
            ? EquipmentTargeting.Satellites
            : EquipmentTargeting.Enemies;
    }

    public static EquipmentActivation GetActivation(ShipEquipment equipment)
        => GetActivation(equipment is IAutoActivatedEquipment);

    public static EquipmentTargeting GetTargeting(ShipEquipment equipment) => equipment switch
    {
        AutomaticOffensiveEquipment automatic => GetTargeting(true, automatic.TargetMode),
        OffensiveEquipment => GetTargeting(true, null),
        _ => GetTargeting(false, null)
    };
}
