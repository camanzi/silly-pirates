using System;
using UnityEngine;

/// <summary>
/// Utility equipment that speeds the ship up. The crew only awakens it: from then on its agility bonus counts
/// towards <see cref="ShipTurnAgent.EffectiveAgility"/>, so the ship moves up the turn order at once. It then
/// stays awake and idle until the ship has acted, and only then goes on cooldown — which also removes the
/// bonus, so the ship's following round is back at its base pace.
/// </summary>
public class AgilityBoosterEquipment : UtilityEquipment, IShipTurnParticipant, IAutoActivatedEquipment, IAgilityModifier
{
    /// <summary>
    /// The ability of the current level, which carries the bonuses. Never fired: the booster is auto-activated.
    /// Null when the level has none or one of another class (validation reports both): the bonuses are then 0.
    /// </summary>
    public AgilityBoostAbility BoostAbility =>
        AbilityController != null ? AbilityController.DefaultAbility as AgilityBoostAbility : null;

    protected override Type RequiredAbilityType => typeof(AgilityBoostAbility);

    public int GetFlatAgilityBonus() => BoostAbility != null ? BoostAbility.FlatAgilityBonus : 0;
    public float GetPercentageAgilityBonus() => BoostAbility != null ? BoostAbility.PercentageAgilityBonus : 0f;

    public void OnShipTurnEnded()
    {
        if (!IsAwake) return;

        // Same closing as ShootCommand: the points are spent and the level's cooldown starts. Leaving the active
        // state takes the booster out of the ShipTurnRosterSO, and with it its bonus — which is why the cooldown
        // is at least one turn: with 0 the booster would stay awake, and boosting, forever.
        ConsumeAllAwakeningPoints();
        Cooldown = Mathf.Max(1, CooldownTurns);
    }
}
