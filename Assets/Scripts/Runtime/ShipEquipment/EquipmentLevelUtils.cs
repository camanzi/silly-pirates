using System;
using System.Collections.Generic;
using UnityEngine;

public enum EquipmentLevelIssueSeverity { Warning, Error }

/// <summary>What a level puts under an equipment's visual root (see <see cref="EquipmentLevelUtils.ResolveVisual"/>).</summary>
public enum EquipmentVisualOutcome
{
    /// <summary>The resolved level's visual prefab.</summary>
    Visual,
    /// <summary>The requested level does not exist (the clamped level drives gameplay): placeholder.</summary>
    PlaceholderLevelMissing,
    /// <summary>The level exists but has no visual prefab: placeholder.</summary>
    PlaceholderNoVisual,
    /// <summary>No visual root, or it is the equipment's root (never cleared): nothing is swapped.</summary>
    NoVisualRoot,
    /// <summary>No levels at all: nothing is swapped.</summary>
    NoLevels
}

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
    /// <param name="requiredAbilityType">The ability class the equipment reads, or null when any ability does.</param>
    public static void ValidateLevels(IReadOnlyList<EquipmentLevel> levels, Type requiredAbilityType,
                                      List<EquipmentLevelIssue> issues)
    {
        if (levels == null || levels.Count == 0)
        {
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, 0,
                "The definition has no levels: the equipment runs with no cooldown and 1 awakening point."));
            return;
        }

        for (int i = 0; i < levels.Count; i++)
            ValidateLevel(levels[i], i + 1, requiredAbilityType, issues);
    }

    /// <summary>Validates a single level (<paramref name="levelNumber"/> is 1-based, used in the messages).</summary>
    public static void ValidateLevel(in EquipmentLevel level, int levelNumber, Type requiredAbilityType,
                                     List<EquipmentLevelIssue> issues)
    {
        if (level.Ability == null)
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, levelNumber,
                "No ability: the equipment keeps whatever ability its AbilityController was authored with."));

        ValidateAbilityType(level.Ability, levelNumber, requiredAbilityType, issues);

        if (level.AwakeningPoints < 1)
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, levelNumber,
                $"Awakening points must be at least 1 (is {level.AwakeningPoints})."));

        if (level.Cooldown < 0)
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, levelNumber,
                $"Cooldown cannot be negative (is {level.Cooldown})."));

        if (level.VisualPrefab == null)
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, levelNumber,
                "No visual prefab: every level must provide its look. A placeholder cube is shown under the " +
                "visual root instead."));
        else if (HasSolidColliders(level.VisualPrefab))
            issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, levelNumber,
                $"Visual prefab '{level.VisualPrefab.name}' has non-trigger colliders: they would change the grid " +
                "footprint, which must stay the same across levels (keep the collider on the equipment's root)."));
    }

    /// <summary>
    /// What goes under <paramref name="visualRoot"/> for <paramref name="requestedLevel"/>: the level's visual
    /// prefab, a placeholder (the requested level does not exist, or the resolved one has no visual prefab), or
    /// nothing at all (no levels, no usable visual root). The gameplay level is always the clamped one
    /// (<paramref name="resolvedLevel"/>, as <see cref="TryResolve"/>): only the visual reports the problem.
    /// The same rules <see cref="ShipEquipment"/> applies when it loads; the editor preview reads them from here.
    /// </summary>
    /// <param name="visualPrefab">The level's prefab, only for <see cref="EquipmentVisualOutcome.Visual"/>; else null.</param>
    /// <param name="resolvedLevel">The clamped 1-based level (0 when there are no levels).</param>
    public static EquipmentVisualOutcome ResolveVisual(IReadOnlyList<EquipmentLevel> levels, int requestedLevel,
                                                       Transform visualRoot, Transform equipmentRoot,
                                                       out GameObject visualPrefab, out int resolvedLevel)
    {
        visualPrefab = null;
        if (!TryResolve(levels, requestedLevel, out EquipmentLevel level, out resolvedLevel))
            return EquipmentVisualOutcome.NoLevels;
        // The equipment's own root is never cleared: without a dedicated root nothing is swapped, not even a placeholder.
        if (visualRoot == null || visualRoot == equipmentRoot) return EquipmentVisualOutcome.NoVisualRoot;
        if (resolvedLevel != requestedLevel) return EquipmentVisualOutcome.PlaceholderLevelMissing;
        if (level.VisualPrefab == null) return EquipmentVisualOutcome.PlaceholderNoVisual;

        visualPrefab = level.VisualPrefab;
        return EquipmentVisualOutcome.Visual;
    }

    /// <summary>True for the outcomes that put a placeholder under the visual root.</summary>
    public static bool IsPlaceholder(this EquipmentVisualOutcome outcome)
        => outcome == EquipmentVisualOutcome.PlaceholderLevelMissing
           || outcome == EquipmentVisualOutcome.PlaceholderNoVisual;

    /// <summary>
    /// Why a placeholder is shown, for the console (runtime and editor preview share the wording). Null for the
    /// outcomes that are not placeholders.
    /// </summary>
    public static string DescribePlaceholder(EquipmentVisualOutcome outcome, int requestedLevel, int resolvedLevel,
                                             int levelCount, string definitionName)
    {
        switch (outcome)
        {
            case EquipmentVisualOutcome.PlaceholderLevelMissing:
                return $"level {requestedLevel} is out of range for '{definitionName}' (1-{levelCount}). Level " +
                       $"{resolvedLevel} is used for gameplay; a placeholder cube replaces its visual.";
            case EquipmentVisualOutcome.PlaceholderNoVisual:
                return $"level {resolvedLevel} of '{definitionName}' has no visual prefab: a placeholder cube is " +
                       "shown instead.";
            default:
                return null;
        }
    }

    /// <summary>
    /// Reports an ability that is not the class the equipment reads (<paramref name="requiredAbilityType"/>), for
    /// equipment that takes its numbers from it. A missing ability is reported by <see cref="ValidateLevel"/>.
    /// </summary>
    public static void ValidateAbilityType(AbilityBase ability, int levelNumber, Type requiredAbilityType,
                                           List<EquipmentLevelIssue> issues)
    {
        if (ability == null || requiredAbilityType == null || requiredAbilityType.IsInstanceOfType(ability)) return;

        issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, levelNumber,
            $"Ability '{ability.name}' is a {ability.GetType().Name}, this equipment reads a " +
            $"{requiredAbilityType.Name}: its bonuses will be 0."));
    }

    /// <summary>
    /// Reports a starting level outside [1, <paramref name="levelCount"/>] as an error: at load it is clamped for
    /// gameplay and its visual becomes a placeholder.
    /// </summary>
    public static void ValidateStartingLevel(int startingLevel, int levelCount, List<EquipmentLevelIssue> issues)
    {
        if (levelCount <= 0 || IsInRange(startingLevel, levelCount)) return;

        issues.Add(new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Error, 0,
            $"Starting level {startingLevel} is out of range [1, {levelCount}]: level " +
            $"{ClampLevel(startingLevel, levelCount)} is used for gameplay and a placeholder cube is shown as its visual."));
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
