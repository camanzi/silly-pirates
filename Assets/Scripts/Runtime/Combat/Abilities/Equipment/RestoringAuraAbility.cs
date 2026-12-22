using System.Text;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

[CreateAssetMenu(fileName = "Restoring Aura Ability", menuName = "Abilities/Equipment/Restoring Aura Ability")]
public class RestoringAuraAbility : AbilityBase, IDefensiveAbility, IDescriptionTokenSource
{
    [Header("Restoring Aura Configs")]
    [SerializeField] private int _range = 10;
    // No cooldown here: it belongs to the equipment's level (IEquipmentCooldownSource.CooldownTurns).
    [Tooltip("Percentage of the target's max HP restored by the revive")]
    [SerializeField] [Range(0f, 100f)] private float _reviveHpPercentage = 50f;

    private static readonly string[] _tokenNames = { "range", "reviveHp" };
    public IReadOnlyList<string> TokenNames => _tokenNames;

    // reviveHp is a percentage of the target's max HP, without the % sign.
    public bool TryAppendToken(string token, IInteractableElement caster, StringBuilder output)
    {
        switch (token)
        {
            case "range": output.Append(_range); return true;
            case "reviveHp": output.Append(_reviveHpPercentage); return true;
            default: return false;
        }
    }

    private class RestoringAuraCache
    {
        public HashSet<Vector3Int> ValidCells;
    }

    public override AbilityPreviewData GetPreviewData(IInteractableElement caster, TargetingData targetingData, ref object cache)
    {
        if (caster is not GridElement gridElement)
            return AbilityPreviewData.Empty;

        EnsureCache(gridElement, ref cache);
        var auraCache = (RestoringAuraCache)cache;

        var interactionArea = new List<Vector3>();
        foreach (Vector3Int cell in auraCache.ValidCells)
            interactionArea.Add((Vector3)cell);

        Vector3Int hoveredCell = targetingData.cellPosition;
        var affectedCells = new List<Vector3>();
        if (auraCache.ValidCells.Contains(hoveredCell) && HasDeadAllyAt(hoveredCell))
            affectedCells.Add((Vector3)hoveredCell);

        return new AbilityPreviewData(affectedCells: affectedCells, interactionArea: interactionArea);
    }

    public override bool CanExecute(IInteractableElement caster, TargetingData? targetingData, ref object cache)
    {
        if (caster is not GridElement) return false;
        if (!targetingData.HasValue) return false;

        return true;
    }

    public override bool IsValidTarget(IInteractableElement caster, TargetingData? targetingData, ref object cache)
    {
        if (caster is not GridElement gridElement) return false;
        if (!targetingData.HasValue) return false;

        EnsureCache(gridElement, ref cache);
        var auraCache = (RestoringAuraCache)cache;

        Vector3Int targetCell = targetingData.Value.cellPosition;
        if (!auraCache.ValidCells.Contains(targetCell)) return false;

        ITargettable selected = targetingData.Value.selectedTarget;
        if (selected is not GridCharacter gc || gc.Health == null || gc.Health.IsAlive) return false;

        return true;
    }

    public override ICommand CreateCommand(IInteractableElement caster, TargetingData? targetingData, ref object cache)
    {
        if (caster is not GridElement) return null;
        if (!targetingData.HasValue) return null;

        if (targetingData.Value.selectedTarget is not GridCharacter target) return null;

        return new RestoringAuraCommand(caster, target, _reviveHpPercentage / 100f);
    }

    private bool HasDeadAllyAt(Vector3Int cell)
    {
        var entities = _gridStateData?.GetEntityAt(cell);
        if (entities == null) return false;
        foreach (var entity in entities)
            if (entity is GridCharacter gc && gc.Health != null && !gc.Health.IsAlive)
                return true;
        return false;
    }

    private void EnsureCache(GridElement caster, ref object cache)
    {
        if (cache is RestoringAuraCache) return;

        Tilemap tilemap = caster.activeTilemap;

        // The range is measured from every cell of the caster's footprint (the union of the circles around
        // each cell). For a Single footprint this is exactly the circle around gridPosition.
        IReadOnlyList<Vector3Int> sources = caster.OccupiedCells.Count > 0
            ? caster.OccupiedCells
            : new[] { caster.gridPosition };
        var cellsInRange = new HashSet<Vector3Int>();
        HexFootprint.CollectCellsInRange(sources, _range, cellsInRange);

        var validCells = new HashSet<Vector3Int>();
        foreach (Vector3Int cell in cellsInRange)
        {
            if (tilemap != null)
            {
                TerrainTile tile = tilemap.GetTile<TerrainTile>(cell);
                if (tile == null || !tile.isWalkable) continue;
            }

            validCells.Add(cell);
        }

        cache = new RestoringAuraCache { ValidCells = validCells };
    }
}
