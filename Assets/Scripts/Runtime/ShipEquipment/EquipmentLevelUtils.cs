using System;
using System.Collections.Generic;
using UnityEngine;

public enum EquipmentLevelIssueSeverity { Warning, Error }

/// <summary>One problem found by <see cref="EquipmentLevelUtils"/> validation. <see cref="Level"/> is 0 when it concerns the whole setup.</summary>
public readonly struct EquipmentLevelIssue
{
    public readonly EquipmentLevelIssueSeverity Severity;
    public readonly int Level;
    public readonly string Message;

    public EquipmentLevelIssue(EquipmentLevelIssueSeverity severity, int level, string message)
    {
        Severity = severity;
        Level = level;
        Message = message;
    }

    public bool IsError => Severity == EquipmentLevelIssueSeverity.Error;

    public override string ToString() => Level > 0 ? $"[{Severity}] Level {Level}: {Message}" : $"[{Severity}] {Message}";
}

/// <summary>
/// The pure logic of equipment levels: 1-based level resolution and validation of a definition. Shared by
/// <see cref="ShipEquipment"/> (runtime) and its custom Inspector (which only displays the results).
/// </summary>
public static class EquipmentLevelUtils
{
    public const int FirstLevel = 1;

    /// <summary>
    /// Clamps a 1-based <paramref name="level"/> into [1, <paramref name="levelCount"/>].
    /// Returns 0 when there are no levels at all.
    /// </summary>
    public static int ClampLevel(int level, int levelCount)
    {
        if (levelCount <= 0) return 0;
        if (level < FirstLevel) return FirstLevel;
        return level > levelCount ? levelCount : level;
    }

    /// <summary>True when <paramref name="level"/> is a valid 1-based level for <paramref name="levelCount"/> levels.</summary>
    public static bool IsInRange(int level, int levelCount) => level >= FirstLevel && level <= levelCount;

    /// <summary>
    /// The entry for <paramref name="requestedLevel"/>, clamped to the available levels.
    /// <paramref name="resolvedLevel"/> is the 1-based level actually used (0 on failure).
    /// </summary>
    /// <returns>False when <paramref name="levels"/> is null or empty.</returns>
    public static bool TryResolve(IReadOnlyList<EquipmentLevel> levels, int requestedLevel,
                                  out EquipmentLevel level, out int resolvedLevel)
    {
        int count = levels?.Count ?? 0;
        resolvedLevel = ClampLevel(requestedLevel, count);
        if (resolvedLevel == 0)
        {
            level = default;
            return false;
        }

        level = levels[resolvedLevel - 1];
        return true;
    }

    /// <summary>
    /// Validates every level of a definition. Appends to <paramref name="issues"/> without clearing it.
    /// </summary>
    /// <param name="requiresAbility">False for equipment that acts without an ability (e.g. the agility booster).</param>
    /// <param name="requiredStatsType">The stats class the equipment reads, or null when any stats of the right category do.</param>
    public static void ValidateLevels(EquipmentType equipmentType, IReadOnlyList<EquipmentLevel> levels,
                                      bool requiresAbility, Type requiredStatsType, List<EquipmentLevelIssue> issues)
    {
        if (levels == null || levels.Count == 0)
        {
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, 0,
                "The definition has no levels: the equipment runs with no stats, no cooldown and 1 awakening point."));
            return;
        }

        for (int i = 0; i < levels.Count; i++)
            ValidateLevel(levels[i], i + 1, equipmentType, requiresAbility, requiredStatsType, issues);
    }

    /// <summary>Validates a single level (<paramref name="levelNumber"/> is 1-based, used in the messages).</summary>
    public static void ValidateLevel(in EquipmentLevel level, int levelNumber, EquipmentType equipmentType,
                                     bool requiresAbility, Type requiredStatsType, List<EquipmentLevelIssue> issues)
    {
        if (requiresAbility && level.Ability == null)
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, levelNumber,
                "No ability: the equipment keeps whatever ability its AbilityController was authored with."));

        ValidateStats(level.Stats, levelNumber, equipmentType, requiredStatsType, issues);

        if (level.AwakeningPoints < 1)
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, levelNumber,
                $"Awakening points must be at least 1 (is {level.AwakeningPoints})."));

        if (level.Cooldown < 0)
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, levelNumber,
                $"Cooldown cannot be negative (is {level.Cooldown})."));

        if (level.VisualPrefab != null && HasSolidColliders(level.VisualPrefab))
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Warning, levelNumber,
                $"Visual prefab '{level.VisualPrefab.name}' has non-trigger colliders: they would change the grid " +
                "footprint, which must stay the same across levels (keep the collider on the equipment's root)."));
    }

    /// <summary>
    /// Checks the stats against the category (<paramref name="equipmentType"/>) and, when given, the class the
    /// equipment reads. Missing stats are only reported when a specific class is required.
    /// </summary>
    public static void ValidateStats(EquipmentStatsSO stats, int levelNumber, EquipmentType equipmentType,
                                     Type requiredStatsType, List<EquipmentLevelIssue> issues)
    {
        if (stats == null)
        {
            if (requiredStatsType != null)
                issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Warning, levelNumber,
                    $"No stats: this equipment reads a {requiredStatsType.Name}, its stat bonuses will be 0."));
            return;
        }

        if (stats.EquipmentType != equipmentType)
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, levelNumber,
                $"Stats '{stats.name}' are {stats.EquipmentType} stats, but the equipment is {equipmentType}."));

        if (requiredStatsType != null && !requiredStatsType.IsInstanceOfType(stats))
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, levelNumber,
                $"Stats '{stats.name}' are a {stats.GetType().Name}, this equipment reads a {requiredStatsType.Name}."));
    }

    /// <summary>Reports a starting level outside [1, <paramref name="levelCount"/>] (it would be clamped at load).</summary>
    public static void ValidateStartingLevel(int startingLevel, int levelCount, List<EquipmentLevelIssue> issues)
    {
        if (levelCount <= 0 || IsInRange(startingLevel, levelCount)) return;

        issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Warning, 0,
            $"Starting level {startingLevel} is out of range [1, {levelCount}]: level " +
            $"{ClampLevel(startingLevel, levelCount)} is used."));
    }

    /// <summary>True when <paramref name="visual"/> (or any child, active or not) has a non-trigger collider.</summary>
    public static bool HasSolidColliders(GameObject visual)
    {
        if (visual == null) return false;

        Collider[] colliders = visual.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
            if (!colliders[i].isTrigger) return true;
        return false;
    }
}
