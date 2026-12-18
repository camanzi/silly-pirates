using UnityEngine;

/// <summary>
/// The agility booster's bonuses. The cooldown is not here: like every equipment's, it is configured per level in
/// the <see cref="EquipmentDefinitionSO"/>.
/// </summary>
[CreateAssetMenu(fileName = "Agility Booster Stats", menuName = "Equipment/Agility Booster Stats")]
public class AgilityBoosterStatsSO : EquipmentStatsSO
{
    [Tooltip("Agility added to the ship while the booster is awake. Several awake boosters add up")]
    [SerializeField] private int _flatAgilityBonus = 20;
    [Tooltip("Percentage agility bonus (20 = +20%) applied to the ship while the booster is awake, after the flat bonuses")]
    [SerializeField] private float _percentageAgilityBonus;

    public override EquipmentType EquipmentType => EquipmentType.Utility;

    public int FlatAgilityBonus => _flatAgilityBonus;
    public float PercentageAgilityBonus => _percentageAgilityBonus;
}
