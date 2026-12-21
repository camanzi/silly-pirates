using System;
using UnityEngine;

/// <summary>
/// Everything that changes when a ship equipment levels up: its ability (which carries the type-specific
/// numbers, e.g. the agility booster's bonuses), the points needed to awaken it, its cooldown and its look. One entry of <see cref="EquipmentDefinitionSO.Levels"/>.
/// Read-only at runtime: the equipment copies the entry of its level once, when it loads.
/// </summary>
[Serializable]
public struct EquipmentLevel
{
    [Tooltip("The ability the equipment fires at this level. Assigned to the AbilityController as its default " +
             "ability when the equipment loads. Equipment that is never fired still reads its numbers from it " +
             "(e.g. the agility booster's AgilityBoostAbility).")]
    [SerializeField] private AbilityBase _ability;

    [Tooltip("Awakening points needed to awaken the equipment at this level")]
    [SerializeField, Min(1)] private int _awakeningPoints;

    [Tooltip("Crew turns the equipment stays on cooldown once it has acted. The single source of truth for the " +
             "cooldown: abilities and commands read it from the equipment.")]
    [SerializeField, Min(0)] private int _cooldown;

    [Tooltip("Required. Instantiated under the equipment's visual root when the equipment loads, replacing what is " +
             "there (in edit mode it is previewed there, never saved). It should carry its own MuzzleAnchor and must " +
             "have no non-trigger collider (the footprint collider stays on the equipment's root).")]
    [SerializeField] private GameObject _visualPrefab;

    public AbilityBase Ability => _ability;
    public int AwakeningPoints => _awakeningPoints;
    public int Cooldown => _cooldown;
    public GameObject VisualPrefab => _visualPrefab;

    public EquipmentLevel(AbilityBase ability, int awakeningPoints, int cooldown, GameObject visualPrefab = null)
    {
        _ability = ability;
        _awakeningPoints = awakeningPoints;
        _cooldown = cooldown;
        _visualPrefab = visualPrefab;
    }
}
