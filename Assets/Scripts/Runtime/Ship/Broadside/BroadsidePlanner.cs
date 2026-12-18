using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keeps <see cref="BroadsidePlanSO"/> in step with the scene: snapshot → simulate → freeze the initial picks
/// → publish. Owned by <see cref="ShipBroadsideController"/>, which calls it on roster changes, at the start
/// of the ship's turn and before firing; <see cref="RequestRefresh"/> is also the hook for the hover preview.
///
/// While the broadside is firing it is <see cref="IsSuspended"/>: every shot puts its equipment on cooldown
/// (unregistering it), and replanning on each of those would be both wasteful and wrong.
/// </summary>
public sealed class BroadsidePlanner
{
    private readonly BroadsideRosterSO _roster;
    private readonly BroadsidePlanSO _planAsset;
    private readonly Func<Vector3> _shipCenter;
    private readonly BroadsideSnapshotBuilder _builder = new();

    public BroadsidePlanner(BroadsideRosterSO roster, BroadsidePlanSO planAsset, Func<Vector3> shipCenter)
    {
        _roster = roster;
        _planAsset = planAsset;
        _shipCenter = shipCenter;
    }

    public bool IsSuspended { get; set; }

    /// <summary>The plan of the last rebuild and the map its ids refer to.</summary>
    public BroadsidePlan LastPlan { get; private set; } = BroadsidePlan.Empty;
    public BroadsideIdMap LastMap { get; private set; } = new();

    /// <summary>Rebuilds unless suspended. For the automatic triggers (roster change, hover, turn start).</summary>
    public void RequestRefresh()
    {
        if (!IsSuspended) Rebuild();
    }

    /// <summary>
    /// Rebuilds now, suspended or not, freezes the initial picks in the roster and publishes the plan.
    /// </summary>
    public BroadsidePlan Rebuild(bool logWarnings = false)
    {
        var state = new BroadsideSimState();
        var shooters = new List<BroadsideSimShooter>();
        var map = new BroadsideIdMap();

        _builder.Build(_roster, CurrentShipCenter(), logWarnings, state, shooters, map);
        BroadsidePlan plan = BroadsideSimulator.Simulate(state, shooters);

        if (_roster != null)
        {
            for (int w = 0; w < plan.Waves.Count; w++)
            {
                IReadOnlyList<BroadsidePlannedShot> shots = plan.Waves[w].Shots;
                for (int s = 0; s < shots.Count; s++)
                {
                    if (!shots[s].IsInitialPick) continue;
                    _roster.FreezeAutoChoice(map.GetShooter(shots[s].SlotIndex), map.GetTarget(shots[s].TargetId));
                }
            }
        }

        LastPlan = plan;
        LastMap = map;
        if (_planAsset != null) _planAsset.Publish(plan, map);
        return plan;
    }

    /// <summary>
    /// Firing-time safety net: the planned target is gone (the live state drifted from the forecast), so the
    /// equipment's character picks again among the living, legal targets of a fresh snapshot.
    /// </summary>
    public bool TryRepickLive(AutomaticOffensiveEquipment equipment, out ITargettable target)
    {
        target = null;
        var state = new BroadsideSimState();
        var shooters = new List<BroadsideSimShooter>();
        var map = new BroadsideIdMap();
        _builder.Build(_roster, CurrentShipCenter(), false, state, shooters, map);

        int slot = map.SlotOf(equipment);
        for (int i = 0; i < shooters.Count; i++)
        {
            if (shooters[i].SlotIndex != slot) continue;

            var candidates = new List<BroadsideSimTarget>();
            BroadsideSimulator.CollectCandidates(state, shooters[i], candidates);
            var context = new BroadsideScoringContext(shooters[i].Profile, state);
            if (!BroadsideTargetPicker.TryPick(shooters[i].Character, candidates, context, out int id, out _)) return false;

            target = map.GetTarget(id);
            return target != null;
        }
        return false;
    }

    private Vector3 CurrentShipCenter() => _shipCenter != null ? _shipCenter() : Vector3.zero;
}
