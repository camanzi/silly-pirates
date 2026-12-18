using System;
using System.Collections.Generic;

/// <summary>
/// Plays a whole broadside on numbers alone and returns what will happen, wave by wave. Pure and
/// deterministic: no Unity objects, no randomness, lists only. The input state is never modified.
///
/// Per wave, on the state predicted at the start of that wave:
/// 1. every shooter settles its target first — a frozen choice that is alive and still legal is kept;
///    otherwise the character chain picks (initial pick when there was no choice, retarget when the choice
///    died earlier or became illegal). A shooter with no candidate is left out and stays armed;
/// 2. only then the damage lands, so overkill inside a wave is allowed;
/// 3. impacts land in <see cref="BroadsideImpactOrder"/>, the order the live sequencer enforces too.
///
/// Parts ("satellites"): their Utility/Danger are re-evaluated at the start of every wave, they stop being
/// candidates once their owner is predicted dead, and a part's <see cref="BroadsideBreakEffect"/> is applied
/// to its owner right after the impact that breaks it. Shield regeneration is never simulated: it happens on
/// the enemy's own turn.
/// </summary>
public static class BroadsideSimulator
{
    private static readonly Func<BroadsideSimShooter, int> PriorityOf = shooter => shooter.Priority;

    public static BroadsidePlan Simulate(BroadsideSimState initial, IReadOnlyList<BroadsideSimShooter> shooters)
    {
        var plan = new BroadsidePlan();
        BroadsideSimState state = initial != null ? initial.Clone() : new BroadsideSimState();

        for (int i = 0; i < state.Targets.Count; i++)
        {
            BroadsideSimTarget target = state.Targets[i];
            plan.ForecastList.Add(new BroadsideTargetForecast(target.Id, target.CurrentHp, target.MaxHp));
        }

        if (shooters == null || shooters.Count == 0) return plan;

        var waves = new List<List<BroadsideSimShooter>>();
        BroadsideFiringOrder.BuildWaves(shooters, PriorityOf, waves);

        var candidates = new List<BroadsideSimTarget>();
        var shotCounts = new List<int>();
        var impactOrder = new List<BroadsideImpactKey>();

        for (int w = 0; w < waves.Count; w++)
        {
            List<BroadsideSimShooter> wave = waves[w];
            var plannedWave = new BroadsidePlannedWave(plan.WaveList.Count, wave[0].Priority);

            // Part worth follows the HP predicted for the start of this wave.
            RefreshPartValues(state);

            // 1. Every target of the wave is settled before any damage.
            for (int s = 0; s < wave.Count; s++)
            {
                BroadsidePlannedShot shot = PlanShot(wave[s], state, plannedWave, candidates);
                if (shot != null) plannedWave.ShotList.Add(shot);
                else plan.UnplannedSlotList.Add(wave[s].SlotIndex);
            }

            if (plannedWave.ShotList.Count == 0) continue;

            // 2-3. Damage, in canonical order.
            shotCounts.Clear();
            for (int s = 0; s < plannedWave.ShotList.Count; s++) shotCounts.Add(plannedWave.ShotList[s].ShotCount);
            BroadsideImpactOrder.Build(shotCounts, impactOrder);

            for (int c = 0; c < impactOrder.Count; c++)
            {
                BroadsideImpactKey key = impactOrder[c];
                BroadsidePlannedShot shot = plannedWave.ShotList[key.Position];
                BroadsideSimTarget target = state.Find(shot.TargetId);
                if (target == null) continue;

                float before = target.CurrentHp;
                float amount = 0f;
                float after = before;
                if (shot.Profile.DealsDamage)
                {
                    amount = DamagePrediction.Predict(shot.Profile.ToPayload(), target.Rules).Amount;
                    after = DamagePrediction.ApplyToHp(before, target.MaxHp, amount);
                    target.CurrentHp = after;
                }

                var impact = new BroadsidePlannedImpact(key.ShotIndex, c, amount, before, after);
                shot.ImpactList.Add(impact);

                if (impact.Kills)
                {
                    BroadsideTargetForecast forecast = plan.FindForecast(target.Id);
                    if (forecast != null && forecast.PredictedDeathWave < 0) forecast.PredictedDeathWave = plannedWave.Index;

                    // A broken part changes its owner at once, like the live synchronous break handler: the
                    // very next impact in canonical order already sees the new rules.
                    if (target.BreakEffect != null) target.BreakEffect.ApplyTo(state.FindOwner(target), state);
                }
            }

            plan.WaveList.Add(plannedWave);
            for (int f = 0; f < plan.ForecastList.Count; f++)
            {
                BroadsideTargetForecast forecast = plan.ForecastList[f];
                BroadsideSimTarget target = state.Find(forecast.TargetId);
                forecast.HpAfterWaveList.Add(target != null ? target.CurrentHp : forecast.StartHp);
            }
        }

        return plan;
    }

    /// <summary>
    /// The candidates a shooter may aim at now: living, of any kind, accepted by its ability. A part is a
    /// candidate only while its owner is alive (a part with OwnerId -1 has no owner to check).
    /// </summary>
    public static void CollectCandidates(BroadsideSimState state, BroadsideSimShooter shooter, List<BroadsideSimTarget> results)
    {
        results.Clear();
        if (state == null || shooter == null) return;

        for (int i = 0; i < state.Targets.Count; i++)
        {
            BroadsideSimTarget target = state.Targets[i];
            if (!target.IsAlive || !shooter.Allows(target.Id)) continue;
            if (target.OwnerId >= 0)
            {
                BroadsideSimTarget owner = state.Find(target.OwnerId);
                if (owner == null || !owner.IsAlive) continue;
            }
            results.Add(target);
        }
    }

    /// <summary>
    /// Re-evaluates <see cref="BroadsideSimTarget.Utility"/>/<see cref="BroadsideSimTarget.Danger"/> of every
    /// part with an <see cref="EnemyPartSO"/>, from the part's and its owner's current simulated numbers. A
    /// part without an owner in the state is evaluated with owner HP 0/0 and the part's own role.
    /// </summary>
    public static void RefreshPartValues(BroadsideSimState state)
    {
        if (state == null) return;

        for (int i = 0; i < state.Targets.Count; i++)
        {
            BroadsideSimTarget target = state.Targets[i];
            if (target.Part == null) continue;

            BroadsideSimTarget owner = state.FindOwner(target);
            var context = owner != null
                ? new PartValueContext(target.CurrentHp, target.MaxHp, owner.CurrentHp, owner.MaxHp, owner.Role, owner.TurnRank)
                : new PartValueContext(target.CurrentHp, target.MaxHp, 0f, 0f, target.Role);

            PartValues values = target.Part.Evaluate(context);
            target.Utility = values.Utility;
            target.Danger = values.Danger;
        }
    }

    private static BroadsidePlannedShot PlanShot(BroadsideSimShooter shooter, BroadsideSimState state,
                                                 BroadsidePlannedWave wave, List<BroadsideSimTarget> candidates)
    {
        CollectCandidates(state, shooter, candidates);
        if (candidates.Count == 0) return null;

        bool hadChoice = shooter.ChoiceSource != BroadsideChoiceSource.None;
        int position = wave.ShotList.Count;

        if (hadChoice && Contains(candidates, shooter.ChoiceTargetId))
            return new BroadsidePlannedShot(shooter.SlotIndex, wave.Index, position, shooter.ChoiceTargetId, shooter.Profile,
                                            retargeted: false, isInitialPick: false, shooter.ChoiceSource, usedCharacter: null);

        var context = new BroadsideScoringContext(shooter.Profile, state);
        if (!BroadsideTargetPicker.TryPick(shooter.Character, candidates, context, out int targetId, out BroadsideCharacterSO used))
            return null;

        return new BroadsidePlannedShot(shooter.SlotIndex, wave.Index, position, targetId, shooter.Profile,
                                        retargeted: hadChoice, isInitialPick: !hadChoice, shooter.ChoiceSource, used);
    }

    private static bool Contains(List<BroadsideSimTarget> candidates, int id)
    {
        if (id < 0) return false;
        for (int i = 0; i < candidates.Count; i++)
            if (candidates[i].Id == id) return true;
        return false;
    }
}
