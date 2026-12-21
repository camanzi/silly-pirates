/// <summary>
/// The common closing of an equipment's action: every awakening point is spent and the cooldown of the
/// equipment's current level starts. The cooldown is read from the caster (<see cref="IEquipmentCooldownSource.CooldownTurns"/>),
/// never from the ability: abilities are shared assets, the level belongs to the equipment.
/// </summary>
public static class EquipmentCooldownUtils
{
    /// <summary>No-op when <paramref name="caster"/> is not an <see cref="IAwakable"/>. A caster that is not an <see cref="IEquipmentCooldownSource"/> gets no cooldown.</summary>
    public static void ConsumeAndStartCooldown(object caster)
    {
        if (caster is not IAwakable awakable) return;

        awakable.ConsumeAllAwakeningPoints();
        awakable.Cooldown = caster is IEquipmentCooldownSource source ? source.CooldownTurns : 0;
    }
}
