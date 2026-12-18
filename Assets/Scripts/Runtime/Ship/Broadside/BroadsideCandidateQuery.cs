using System.Collections.Generic;

/// <summary>
/// Builds the list of legal broadside targets: living enemies in the turn queue that the ability accepts
/// through <see cref="AbilityBase.IsValidTarget"/>. Keeping that last check means the per-ability rules
/// already written (the net only catches turn agents) apply to the broadside too, with no duplication.
/// </summary>
public static class BroadsideCandidateQuery
{
    public static void Collect(TurnOrderDataSO turnOrder, IInteractableElement caster, AbilityBase ability,
                               List<ITargettable> results)
    {
        results.Clear();
        if (turnOrder == null || ability == null) return;

        foreach (EntityTurnState state in turnOrder.TurnQueue)
        {
            if (state.Agent is not HostileCharacter) continue;
            if (state.Agent is not ITargettable target) continue;
            if (!IsLegalTarget(caster, ability, target)) continue;
            if (!results.Contains(target)) results.Add(target);
        }
    }

    /// <summary>
    /// Every living enemy body in the turn queue, in queue order (cleared first), whatever any ability
    /// thinks of it: the roster of the broadside simulation, and the camera's frame.
    /// </summary>
    public static void CollectLivingEnemies(TurnOrderDataSO turnOrder, List<ITargettable> results)
    {
        results.Clear();
        if (turnOrder == null) return;

        foreach (EntityTurnState state in turnOrder.TurnQueue)
        {
            if (state.Agent is not HostileCharacter) continue;
            if (state.Agent is not ITargettable target) continue;
            if (!IsAlive(target)) continue;
            if (!results.Contains(target)) results.Add(target);
        }
    }

    /// <summary>
    /// Every living part of every living enemy body in the turn queue (cleared first): bodies in queue order,
    /// parts in their <see cref="EnemyPartController.Parts"/> order. A part is collected only when its binding
    /// has a PartHealth, its object carries an <see cref="ITargettable"/>, it is alive and active in the
    /// hierarchy. Parts of a dead owner are never collected (they keep their HP after the owner dies).
    /// </summary>
    public static void CollectLivingParts(TurnOrderDataSO turnOrder, List<BroadsidePartCandidate> results)
    {
        results.Clear();
        if (turnOrder == null) return;

        foreach (EntityTurnState state in turnOrder.TurnQueue)
        {
            if (state.Agent is not HostileCharacter owner) continue;
            if (!IsAlive(owner)) continue;

            EnemyPartController controller = owner.GetComponent<EnemyPartController>();
            if (controller == null) continue;

            IReadOnlyList<PartBinding> bindings = controller.Parts;
            for (int i = 0; i < bindings.Count; i++)
            {
                HealthController health = bindings[i].PartHealth;
                if (health == null || !health.gameObject.activeInHierarchy || !health.IsAlive) continue;
                if (!health.TryGetComponent(out ITargettable target) || !IsAlive(target)) continue;
                if (ContainsPart(results, target)) continue;

                results.Add(new BroadsidePartCandidate(target, bindings[i].Part, health, owner));
            }
        }
    }

    private static bool ContainsPart(List<BroadsidePartCandidate> parts, ITargettable target)
    {
        for (int i = 0; i < parts.Count; i++)
            if (ReferenceEquals(parts[i].Target, target)) return true;
        return false;
    }

    /// <summary>
    /// Whether a target (picked earlier, e.g. at awakening) can still be shot now: it still exists, is
    /// alive when it has health at all, and the ability still accepts it.
    /// </summary>
    public static bool IsLegalTarget(IInteractableElement caster, AbilityBase ability, ITargettable target)
    {
        if (!IsAlive(target)) return false;
        if (ability == null) return true;

        object cache = null;
        var td = new TargetingData { selectedTarget = target };
        return ability.IsValidTarget(caster, td, ref cache);
    }

    /// <summary>Destroyed Unity objects compare equal to null only through UnityEngine.Object.</summary>
    public static bool IsAlive(ITargettable target)
    {
        if (target == null) return false;
        if (target is UnityEngine.Object unityObject && unityObject == null) return false;
        if (target is IHealthOwner ho && (ho.Health == null || !ho.Health.IsAlive)) return false;
        return true;
    }
}
