using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One kind of ship equipment (e.g. the fire cannon) and its levels. A read-only template: an equipment picks its
/// level once, when it loads (<see cref="ShipEquipment"/>), and nothing here changes at runtime, so the asset
/// needs no reset between combats.
/// Levels are 1-based: level 1 is <c>Levels[0]</c>. Pure level logic lives in <see cref="EquipmentLevelUtils"/>.
/// </summary>
[CreateAssetMenu(fileName = "Def_Equipment", menuName = "Equipment/Equipment Definition")]
public class EquipmentDefinitionSO : ScriptableObject
{
    [Tooltip("The category of this equipment. The stats of every level must be of the same type.")]
    [SerializeField] private EquipmentType _equipmentType;

    [Tooltip("Level 1 first. Every level must be complete: nothing is inherited from the previous one.")]
    [SerializeField] private List<EquipmentLevel> _levels = new List<EquipmentLevel>();

    public EquipmentType EquipmentType => _equipmentType;
    public IReadOnlyList<EquipmentLevel> Levels => _levels;
    public int MaxLevel => _levels.Count;

    /// <summary>The data of <paramref name="level"/>, clamped to [1, <see cref="MaxLevel"/>]. False when there are no levels.</summary>
    public bool TryGetLevel(int level, out EquipmentLevel data, out int resolvedLevel)
        => EquipmentLevelUtils.TryResolve(_levels, level, out data, out resolvedLevel);

    /// <summary>Test seam: definitions are authored in the Inspector.</summary>
    internal void Configure(EquipmentType equipmentType, IEnumerable<EquipmentLevel> levels)
    {
        _equipmentType = equipmentType;
        _levels.Clear();
        if (levels != null) _levels.AddRange(levels);
    }
}
