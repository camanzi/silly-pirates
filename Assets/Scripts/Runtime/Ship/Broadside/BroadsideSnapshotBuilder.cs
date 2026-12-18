using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Turns the live scene (the armed roster and the living enemies) into the numbers the simulation works on:
/// a <see cref="BroadsideSimState"/>, the <see cref="BroadsideSimShooter"/>s and the <see cref="BroadsideIdMap"/>
/// linking them back. The only place where the broadside simulation touches Unity objects.
/// Plain C#, owns its buffers: one instance per owner, not thread-safe, not re-entrant.
/// </summary>
public sealed class BroadsideSnapshotBuilder
{
    /// <summary>Positional tie-break key of a target: distance from the ship centre, then X, then instance id.</summary>
    public readonly struct StableKey
    {
        public readonly float Distance;
        public readonly float X;
        public readonly int InstanceId;

        public StableKey(float distance, float x, int instanceId)
        {
            Distance = distance;
            X = x;
            InstanceId = instanceId;
        }
    }

    private readonly List<ITargettable> _enemies = new();
    private readonly List<BroadsidePartCandidate> _parts = new();
    private readonly List<StableKey> _keys = new();
    private readonly List<int> _sorted = new();

    /// <summary>
    /// Fills <paramref name="state"/>, <paramref name="shooters"/> and <paramref name="map"/> (all cleared first).
    /// <paramref name="logWarnings"/>: report the equipment skipped for configuration problems; off for the
    /// frequent rebuilds (hover), on when actually firing.
    /// </summary>
    public void Build(BroadsideRosterSO roster, Vector3 shipCenter, bool logWarnings,
                      BroadsideSimState state, List<BroadsideSimShooter> shooters, BroadsideIdMap map)
    {
        state.Targets.Clear();
        shooters.Clear();
        map.Clear();
        if (roster == null) return;

        BuildTargets(roster.TurnOrder, shipCenter, state, map);
        BuildShooters(roster, logWarnings, state, shooters, map);
    }

    private void BuildTargets(TurnOrderDataSO turnOrder, Vector3 shipCenter, BroadsideSimState state, BroadsideIdMap map)
    {
        BroadsideCandidateQuery.CollectLivingEnemies(turnOrder, _enemies);
        BroadsideCandidateQuery.CollectLivingParts(turnOrder, _parts);
        state.TurnQueueLength = turnOrder != null ? turnOrder.TurnQueue.Count : 0;

        _keys.Clear();

        // Bodies first, then parts: ids are list indices, the stable order below is positional across both.
        for (int i = 0; i < _enemies.Count; i++)
        {
            ITargettable enemy = _enemies[i];
            _keys.Add(KeyOf(enemy, shipCenter));

            var target = new BroadsideSimTarget
            {
                Id = map.AddTarget(enemy),
                Kind = BroadsideTargetKind.Body,
                TurnRank = TurnRankOf(turnOrder, enemy as ITurnAgent)
            };

            if (enemy is HostileCharacter hostile) target.Role = hostile.Role;

            HealthController health = enemy is IHealthOwner owner ? owner.Health : null;
            if (health != null)
            {
                target.CurrentHp = health.CurrentHp;
                target.MaxHp = health.MaxHp;
                health.AppendDamageRules(target.Rules);
            }

            state.Targets.Add(target);
        }

        for (int i = 0; i < _parts.Count; i++)
        {
            BroadsidePartCandidate part = _parts[i];
            int ownerId = map.IdOf(part.Owner);
            if (ownerId < 0) continue;   // owner not among the living bodies: never a candidate

            _keys.Add(KeyOf(part.Target, shipCenter));

            var target = new BroadsideSimTarget
            {
                Id = map.AddTarget(part.Target),
                Kind = BroadsideTargetKind.Part,
                OwnerId = ownerId,
                Role = part.Owner.Role,
                Part = part.Part,
                CurrentHp = part.Health.CurrentHp,
                MaxHp = part.Health.MaxHp
            };
            part.Health.AppendDamageRules(target.Rules);

            // Read now: what the break does depends on the part's current state (e.g. the shield's element).
            if (part.Health.TryGetComponent(out IBroadsideBreakEffectSource breakSource))
            {
                BroadsideBreakEffect effect = breakSource.DescribeBreak();
                if (effect != null && !effect.IsEmpty) target.BreakEffect = effect;
            }

            state.Targets.Add(target);
        }

        AssignStableOrder(_keys, _sorted);
        for (int rank = 0; rank < _sorted.Count; rank++) state.Targets[_sorted[rank]].StableOrder = rank;

        BroadsideSimulator.RefreshPartValues(state);
    }

    private static StableKey KeyOf(ITargettable target, Vector3 shipCenter)
    {
        Vector3 position = target.Transform.position;
        float distance = new Vector2(position.x - shipCenter.x, position.z - shipCenter.z).magnitude;
        int instanceId = target is Object unityObject ? unityObject.GetInstanceID() : 0;
        return new StableKey(distance, position.x, instanceId);
    }

    private static void BuildShooters(BroadsideRosterSO roster, bool logWarnings, BroadsideSimState state,
                                      List<BroadsideSimShooter> shooters, BroadsideIdMap map)
    {
        IReadOnlyList<BroadsideEntry> entries = roster.Entries;
        for (int i = 0; i < entries.Count; i++)
        {
            BroadsideEntry entry = entries[i];
            AutomaticOffensiveEquipment equipment = entry.Equipment;
            if (equipment == null || !equipment.isActiveAndEnabled || !equipment.IsAwake) continue;

            AbilityBase ability = equipment.BroadsideAbility;
            if (ability is not IBroadsideAbility broadsideAbility)
            {
                if (logWarnings)
                    Debug.LogWarning($"[{nameof(ShipBroadsideController)}] '{equipment.name}' is armed but its ability " +
                                     $"'{(ability != null ? ability.name : "none")}' does not implement {nameof(IBroadsideAbility)}: skipped.", equipment);
                continue;
            }

            if (!TryGetFiringPriority(equipment, logWarnings, out int priority)) continue;

            if (logWarnings && equipment.Character == null)
                Debug.LogWarning($"[{nameof(ShipBroadsideController)}] '{equipment.name}' has no broadside character: " +
                                 "it shoots the first living target in stable order.", equipment);

            var shooter = new BroadsideSimShooter
            {
                SlotIndex = map.AddShooter(equipment),
                Priority = priority,
                Character = equipment.Character,
                Profile = broadsideAbility.GetBroadsideShotProfile(equipment),
                ChoiceSource = entry.Choice.Source,
                ChoiceTargetId = entry.Choice.HasChoice ? map.IdOf(entry.Choice.Target) : -1,
                AllowedTargetIds = new List<int>(state.Targets.Count)
            };

            for (int t = 0; t < state.Targets.Count; t++)
            {
                int id = state.Targets[t].Id;
                if (BroadsideCandidateQuery.IsLegalTarget(equipment, ability, map.GetTarget(id)))
                    shooter.AllowedTargetIds.Add(id);
            }

            shooters.Add(shooter);
        }
    }

    /// <summary>
    /// The firing priority of the <see cref="BroadsideZoneTile"/> under the equipment's anchor cell
    /// (<see cref="GridElement.gridPosition"/>): for a multi-cell footprint only the anchor's zone tile counts,
    /// the other cells are ignored. False when the equipment has no floor tilemap or its anchor does not
    /// stand on a zone tile: it is left out and stays armed.
    /// </summary>
    public static bool TryGetFiringPriority(AutomaticOffensiveEquipment equipment, bool logWarning, out int priority)
    {
        priority = 0;
        var tilemap = equipment.activeTilemap;
        BroadsideZoneTile zone = tilemap != null ? tilemap.GetTile<BroadsideZoneTile>(equipment.gridPosition) : null;
        if (zone == null)
        {
            if (logWarning)
                Debug.LogWarning($"[{nameof(ShipBroadsideController)}] '{equipment.name}' at cell {equipment.gridPosition} " +
                                 $"does not stand on a {nameof(BroadsideZoneTile)}" +
                                 (tilemap == null ? " (no floor tilemap)" : "") + ": skipped, it stays armed.", equipment);
            return false;
        }

        priority = zone.FiringPriority;
        return true;
    }

    /// <summary>Index of the agent in the turn queue (0 = acting now), -1 when it is not in it.</summary>
    public static int TurnRankOf(TurnOrderDataSO turnOrder, ITurnAgent agent)
    {
        if (turnOrder == null || agent == null) return -1;
        var queue = turnOrder.TurnQueue;
        for (int i = 0; i < queue.Count; i++)
            if (ReferenceEquals(queue[i].Agent, agent)) return i;
        return -1;
    }

    /// <summary>Closest to the ship first, then lower X, then lower instance id: a total, position-based order.</summary>
    public static int CompareStableKeys(in StableKey a, in StableKey b)
    {
        int result = a.Distance.CompareTo(b.Distance);
        if (result != 0) return result;
        result = a.X.CompareTo(b.X);
        if (result != 0) return result;
        return a.InstanceId.CompareTo(b.InstanceId);
    }

    /// <summary>
    /// Fills <paramref name="sortedIndices"/> (cleared first) with the indices of <paramref name="keys"/> in
    /// stable order: sortedIndices[rank] = index of the key with that rank.
    /// </summary>
    public static void AssignStableOrder(IReadOnlyList<StableKey> keys, List<int> sortedIndices)
    {
        sortedIndices.Clear();
        for (int i = 0; i < keys.Count; i++) sortedIndices.Add(i);

        // Insertion sort: a handful of enemies, no comparer allocation, and stable on exact ties.
        for (int i = 1; i < sortedIndices.Count; i++)
        {
            int current = sortedIndices[i];
            int j = i - 1;
            while (j >= 0 && CompareStableKeys(keys[sortedIndices[j]], keys[current]) > 0)
            {
                sortedIndices[j + 1] = sortedIndices[j];
                j--;
            }
            sortedIndices[j + 1] = current;
        }
    }
}
