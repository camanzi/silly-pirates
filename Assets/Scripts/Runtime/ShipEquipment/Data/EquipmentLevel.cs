using System;
using UnityEngine;

/// <summary>
/// Everything that changes when a ship equipment levels up: its ability, its type-specific stats, the points
/// needed to awaken it, its cooldown and its look. One entry of <see cref="EquipmentDefinitionSO.Levels"/>.
/// Read-only at runtime: the equipment copies the entry of its level once, when it loads.
/// </summary>
[Serializable]
public struct EquipmentLevel
{
    [Tooltip("The ability the equipment fires at this level. Assigned to the AbilityController as its default " +
             "ability when the equipment loads. Leave empty only for equipment without an ability (e.g. the agility booster).")]
    [SerializeField] private AbilityBase _ability;

    [Tooltip("Type-specific stats at this level (e.g. the agility booster's bonuses). Optional: its EquipmentType must " +
             "match the definition's.")]
    [SerializeField] private EquipmentStatsSO _stats;

    [Tooltip("Awakening points needed to awaken the equipment at this level")]
    [SerializeField, Min(1)] private int _awakeningPoints;

    [Tooltip("Crew turns the equipment stays on cooldown once it has acted. The single source of truth for the " +
             "cooldown: abilities and commands read it from the equipment.")]
    [SerializeField, Min(0)] private int _cooldown;

    [Tooltip("Optional. Instantiated under the equipment's visual root, replacing what is there. It should carry its " +
             "own MuzzleAnchor and no non-trigger collider (the footprint collider stays on the equipment's root). " +
             "Leave empty to keep the visual authored in the equipment prefab.")]
    [SerializeField] private GameObject _visualPrefab;

    public AbilityBase Ability => _ability;
    public EquipmentStatsSO Stats => _stats;
    public int AwakeningPoints => _awakeningPoints;
    public int Cooldown => _cooldown;
    public GameObject VisualPrefab => _visualPrefab;

    public EquipmentLevel(AbilityBase ability, EquipmentStatsSO stats, int awakeningPoints, int cooldown, GameObject visualPrefab = null)
    {
        _ability = ability;
        _stats = stats;
        _awakeningPoints = awakeningPoints;
        _cooldown = cooldown;
        _visualPrefab = visualPrefab;
    }
}
