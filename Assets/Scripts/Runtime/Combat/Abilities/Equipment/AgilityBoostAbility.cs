using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// The bonuses the agility booster grants the ship while awake. It is never fired: the booster is an
/// <see cref="IAutoActivatedEquipment"/> (the crew only awakens it, and <c>ActivateAbilityActionSO</c> refuses it),
/// so this ability is pure data and produces no preview and no command.
/// </summary>
[CreateAssetMenu(fileName = "Agility Boost Ability", menuName = "Abilities/Equipment/Agility Boost Ability")]
public class AgilityBoostAbility : AbilityBase, IDescriptionTokenSource
{
    [Header("Agility Boost Configs")]
    // No cooldown here: it belongs to the equipment's level (IEquipmentCooldownSource.CooldownTurns).
    [Tooltip("Agility added to the ship while the booster is awake. Several awake boosters add up")]
    [SerializeField] private int _flatAgilityBonus = 20;
    [Tooltip("Percentage agility bonus (20 = +20%) applied to the ship while the booster is awake, after the flat bonuses")]
    [SerializeField] private float _percentageAgilityBonus;

    public int FlatAgilityBonus => _flatAgilityBonus;
    public float PercentageAgilityBonus => _percentageAgilityBonus;

    private static readonly string[] _tokenNames = { "flatAgility", "percentAgility" };
    public IReadOnlyList<string> TokenNames => _tokenNames;

    public bool TryAppendToken(string token, IInteractableElement caster, StringBuilder output)
    {
        switch (token)
        {
            case "flatAgility": output.Append(_flatAgilityBonus); return true;
            case "percentAgility": output.Append(_percentageAgilityBonus); return true;
            default: return false;
        }
    }

    public override bool RequiresTargeting => false;

    public override AbilityPreviewData GetPreviewData(IInteractableElement caster, TargetingData targetingData, ref object cache)
        => AbilityPreviewData.Empty;

    // Never fired: the booster's bonuses apply while it is awake, not through a command.
    public override bool CanExecute(IInteractableElement caster, TargetingData? targetingData, ref object cache) => false;

    public override ICommand CreateCommand(IInteractableElement caster, TargetingData? targetingData, ref object cache) => null;
}
