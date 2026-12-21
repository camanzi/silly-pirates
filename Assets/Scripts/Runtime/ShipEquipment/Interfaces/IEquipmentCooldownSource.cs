/// <summary>The equipment whose current level sets the cooldown it goes on once it has acted.</summary>
public interface IEquipmentCooldownSource
{
    /// <summary>
    /// Crew turns the equipment stays on cooldown once it has acted, as set by its current level. The single
    /// source of truth for the cooldown: abilities and commands read it from here.
    /// </summary>
    int CooldownTurns { get; }
}
