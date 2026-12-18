using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Simulation
{
    /// <summary>
    /// BroadsideSimulator.Simulate against the design rules (plan 1.4 and "Regole di design"):
    /// - a frozen choice that is alive and allowed is kept (Auto or Override);
    /// - a frozen target killed in an earlier wave → the shooter retargets by its character (Retargeted), and the
    ///   frozen choice itself is not touched;
    /// - every target of a wave is settled before damage, so overkill inside a wave is allowed;
    /// - multi-shot: every projectile on the one target;
    /// - the initial pick is made on the state predicted at the start of the shooter's own wave;
    /// - AllowedTargetIds is respected; a damageless profile (net) never changes HP;
    /// - deterministic, input not modified; a shooter with no candidate is left out (UnplannedSlots);
    /// - impacts land in canonical order (projectile index, then position in the wave), which decides whether an
    ///   absorption heal lands before or after damage at the HP caps.
    /// Expected HPs are hand-computed from those rules and DamagePrediction.ApplyToHp.
    /// </summary>
    public class BroadsideSimulatorTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-4f;

        private BroadsideSimBuilder _sim;
        private LowestHpBroadsideCharacterSO _lowestHp;
        private AnyTargetBroadsideCharacterSO _any;
        private NextToActBroadsideCharacterSO _nextToAct;

        [SetUp]
        public void SetUp()
        {
            _sim = new BroadsideSimBuilder();
            _any = NewSO<AnyTargetBroadsideCharacterSO>();
            _lowestHp = NewSO<LowestHpBroadsideCharacterSO>();
            _lowestHp.Fallback = _any;
            _nextToAct = NewSO<NextToActBroadsideCharacterSO>();
            _nextToAct.Fallback = _any;
        }

        private static BroadsidePlannedShot ShotOf(BroadsidePlan plan, BroadsideSimShooter shooter)
        {
            Assert.That(plan.TryGetShot(shooter.SlotIndex, out BroadsidePlannedShot shot), Is.True,
                        $"slot {shooter.SlotIndex} should be in the plan");
            return shot;
        }

        private static float FinalHp(BroadsidePlan plan, BroadsideSimTarget target) => plan.FindForecast(target.Id).FinalHp;

        // ---------------------------------------------------------------- Frozen choice

        [TestCase(BroadsideChoiceSource.Auto)]
        [TestCase(BroadsideChoiceSource.Override)]
        public void Simulate_FrozenChoiceAliveAndAllowed_IsKept(BroadsideChoiceSource source)
        {
            _sim.AddTarget(hp: 10f);                       // what LowestHp would pick
            BroadsideSimTarget frozen = _sim.AddTarget(hp: 100f);
            BroadsideSimShooter shooter = _sim.AddShooter(0, _lowestHp).FrozenOn(frozen, source);

            BroadsidePlannedShot shot = ShotOf(_sim.Simulate(), shooter);

            Assert.That(shot.TargetId, Is.EqualTo(frozen.Id));
            Assert.That(shot.Retargeted, Is.False);
            Assert.That(shot.IsInitialPick, Is.False);
            Assert.That(shot.ChoiceSource, Is.EqualTo(source));
            Assert.That(shot.UsedCharacter, Is.Null);
        }

        [Test]
        public void Simulate_FrozenTargetKilledInEarlierWave_LaterShooterRetargetsByItsCharacter()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 10f);
            _sim.AddTarget(hp: 50f);
            BroadsideSimTarget c = _sim.AddTarget(hp: 30f);
            _sim.AddShooter(0, _any, shotCount: 1, damagePerShot: 20f).FrozenOn(a);
            BroadsideSimShooter late = _sim.AddShooter(1, _lowestHp, shotCount: 1, damagePerShot: 5f).FrozenOn(a);

            BroadsidePlannedShot shot = ShotOf(_sim.Simulate(), late);

            Assert.That(shot.WaveIndex, Is.EqualTo(1));
            Assert.That(shot.TargetId, Is.EqualTo(c.Id), "lowest HP among the survivors");
            Assert.That(shot.Retargeted, Is.True);
            Assert.That(shot.IsInitialPick, Is.False);
            Assert.That(shot.ChoiceSource, Is.EqualTo(BroadsideChoiceSource.Auto));
            Assert.That(shot.UsedCharacter, Is.SameAs(_lowestHp));
        }

        [Test]
        public void Simulate_Retarget_LeavesTheFrozenChoiceUnchanged()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 10f);
            _sim.AddTarget(hp: 50f);
            _sim.AddShooter(0, _any, shotCount: 1, damagePerShot: 20f).FrozenOn(a);
            BroadsideSimShooter late = _sim.AddShooter(1, _lowestHp).FrozenOn(a);

            _sim.Simulate();

            Assert.That(late.ChoiceSource, Is.EqualTo(BroadsideChoiceSource.Auto));
            Assert.That(late.ChoiceTargetId, Is.EqualTo(a.Id));
        }

        [Test]
        public void Simulate_FrozenTargetNoLongerAllowed_Retargets()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 10f);
            BroadsideSimTarget b = _sim.AddTarget(hp: 50f);
            BroadsideSimShooter shooter = _sim.AddShooter(0, _lowestHp).FrozenOn(a).Allowing(b);

            BroadsidePlannedShot shot = ShotOf(_sim.Simulate(), shooter);

            Assert.That(shot.TargetId, Is.EqualTo(b.Id));
            Assert.That(shot.Retargeted, Is.True);
        }

        [Test]
        public void Simulate_FrozenTargetMissingFromSnapshot_Retargets()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 10f);
            BroadsideSimShooter shooter = _sim.AddShooter(0, _lowestHp);
            shooter.ChoiceSource = BroadsideChoiceSource.Auto;
            shooter.ChoiceTargetId = -1; // the snapshot could not map the frozen target

            BroadsidePlannedShot shot = ShotOf(_sim.Simulate(), shooter);

            Assert.That(shot.TargetId, Is.EqualTo(a.Id));
            Assert.That(shot.Retargeted, Is.True);
            Assert.That(shot.IsInitialPick, Is.False);
        }

        // ---------------------------------------------------------------- Initial pick

        [Test]
        public void Simulate_NoChoice_IsInitialPickByTheCharacter()
        {
            _sim.AddTarget(hp: 50f);
            BroadsideSimTarget weakest = _sim.AddTarget(hp: 20f);
            BroadsideSimShooter shooter = _sim.AddShooter(0, _lowestHp);

            BroadsidePlannedShot shot = ShotOf(_sim.Simulate(), shooter);

            Assert.That(shot.TargetId, Is.EqualTo(weakest.Id));
            Assert.That(shot.IsInitialPick, Is.True);
            Assert.That(shot.Retargeted, Is.False);
            Assert.That(shot.ChoiceSource, Is.EqualTo(BroadsideChoiceSource.None));
            Assert.That(shot.UsedCharacter, Is.SameAs(_lowestHp));
        }

        [Test]
        public void Simulate_InitialPickInLaterWave_UsesStatePredictedAtStartOfThatWave()
        {
            _sim.AddTarget(hp: 10f);                     // lowest at the start of the broadside
            BroadsideSimTarget b = _sim.AddTarget(hp: 40f);
            _sim.AddTarget(hp: 60f);
            _sim.AddShooter(0, _any, shotCount: 1, damagePerShot: 35f).FrozenOn(b); // b: 40 → 5 in wave 0
            BroadsideSimShooter late = _sim.AddShooter(1, _lowestHp);

            BroadsidePlannedShot shot = ShotOf(_sim.Simulate(), late);

            Assert.That(shot.TargetId, Is.EqualTo(b.Id), "b has 5 HP at the start of wave 1");
            Assert.That(shot.IsInitialPick, Is.True);
        }

        [Test]
        public void Simulate_AllowedTargetIds_PickIsRestrictedToThem()
        {
            _sim.AddTarget(hp: 10f);
            BroadsideSimTarget allowed = _sim.AddTarget(hp: 50f);
            BroadsideSimShooter shooter = _sim.AddShooter(0, _lowestHp).Allowing(allowed);

            BroadsidePlannedShot shot = ShotOf(_sim.Simulate(), shooter);

            Assert.That(shot.TargetId, Is.EqualTo(allowed.Id));
        }

        // ---------------------------------------------------------------- Damage inside a wave

        [Test]
        public void Simulate_SameWaveFrozenOnSameTarget_OverkillIsAllowed()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 10f);
            BroadsideSimTarget b = _sim.AddTarget(hp: 100f);
            _sim.AddShooter(0, _any, shotCount: 1, damagePerShot: 20f).FrozenOn(a);
            BroadsideSimShooter second = _sim.AddShooter(0, _any, shotCount: 1, damagePerShot: 20f).FrozenOn(a);

            BroadsidePlan plan = _sim.Simulate();
            BroadsidePlannedShot shot = ShotOf(plan, second);

            Assert.That(shot.TargetId, Is.EqualTo(a.Id));
            Assert.That(shot.Retargeted, Is.False);
            Assert.That(FinalHp(plan, b), Is.EqualTo(100f).Within(Tolerance));
        }

        [Test]
        public void Simulate_SameWaveInitialPicks_TargetsAreDecidedBeforeAnyDamage()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 10f);
            _sim.AddTarget(hp: 100f);
            BroadsideSimShooter first = _sim.AddShooter(0, _lowestHp, shotCount: 1, damagePerShot: 20f);
            BroadsideSimShooter second = _sim.AddShooter(0, _lowestHp, shotCount: 1, damagePerShot: 20f);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(ShotOf(plan, first).TargetId, Is.EqualTo(a.Id));
            Assert.That(ShotOf(plan, second).TargetId, Is.EqualTo(a.Id));
        }

        [Test]
        public void Simulate_OverkillImpact_DoesNotCountAsASecondKill()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 10f);
            BroadsideSimShooter first = _sim.AddShooter(0, _any, shotCount: 1, damagePerShot: 20f).FrozenOn(a);
            BroadsideSimShooter second = _sim.AddShooter(0, _any, shotCount: 1, damagePerShot: 20f).FrozenOn(a);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(ShotOf(plan, first).Impacts[0].Kills, Is.True);
            Assert.That(ShotOf(plan, second).Impacts[0].Kills, Is.False);
            Assert.That(ShotOf(plan, second).Impacts[0].TargetHpAfter, Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void Simulate_MultiShot_EveryProjectileHitsTheSameTarget()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 100f);
            BroadsideSimTarget b = _sim.AddTarget(hp: 100f);
            BroadsideSimShooter shooter = _sim.AddShooter(0, _any, shotCount: 3, damagePerShot: 10f);

            BroadsidePlan plan = _sim.Simulate();
            BroadsidePlannedShot shot = ShotOf(plan, shooter);

            Assert.That(shot.TargetId, Is.EqualTo(a.Id));
            Assert.That(shot.Impacts, Has.Count.EqualTo(3));
            Assert.That(FinalHp(plan, a), Is.EqualTo(70f).Within(Tolerance));
            Assert.That(FinalHp(plan, b), Is.EqualTo(100f).Within(Tolerance));
        }

        [Test]
        public void Simulate_MultiShotFirstProjectileKills_RemainingProjectilesStayOnTheDeadTarget()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 5f);
            BroadsideSimTarget b = _sim.AddTarget(hp: 100f);
            BroadsideSimShooter shooter = _sim.AddShooter(0, _any, shotCount: 3, damagePerShot: 10f).FrozenOn(a);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(ShotOf(plan, shooter).Impacts, Has.Count.EqualTo(3));
            Assert.That(FinalHp(plan, b), Is.EqualTo(100f).Within(Tolerance));
        }

        [Test]
        public void Simulate_DamagelessNet_NeverChangesHpEvenWithASetAmountRule()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 10f, turnRank: 0);
            a.Rules.Add(DamageRule.SetAmount(DamageType.None, 50f));
            BroadsideSimShooter net = _sim.AddShooter(0, _nextToAct, shotCount: 1, damagePerShot: 0f);

            BroadsidePlan plan = _sim.Simulate();
            BroadsidePlannedShot shot = ShotOf(plan, net);

            Assert.That(shot.TargetId, Is.EqualTo(a.Id));
            Assert.That(shot.Impacts[0].Amount, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(FinalHp(plan, a), Is.EqualTo(10f).Within(Tolerance));
            Assert.That(plan.FindForecast(a.Id).IsPredictedToDie, Is.False);
        }

        // ---------------------------------------------------------------- Canonical impact order

        [Test]
        public void Simulate_HealAtFirstPositionThenDamage_HealIsCappedAndDamageLands()
        {
            // 100/100 absorbing Fire: heal first (capped, stays 100), then 30 damage → 70.
            BroadsideSimTarget a = _sim.AddTarget(hp: 100f, maxHp: 100f);
            a.Rules.Add(DamageRule.Multiply(DamageType.Fire, -1f));
            _sim.AddShooter(0, _any, 1, 30f, DamageType.Fire).FrozenOn(a);
            _sim.AddShooter(0, _any, 1, 30f, DamageType.Physical).FrozenOn(a);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(FinalHp(plan, a), Is.EqualTo(70f).Within(Tolerance));
        }

        [Test]
        public void Simulate_DamageAtFirstPositionThenHeal_HealRestoresTheDamage()
        {
            // Same hits, positions swapped: 30 damage → 70, then heal 30 → 100.
            BroadsideSimTarget a = _sim.AddTarget(hp: 100f, maxHp: 100f);
            a.Rules.Add(DamageRule.Multiply(DamageType.Fire, -1f));
            _sim.AddShooter(0, _any, 1, 30f, DamageType.Physical).FrozenOn(a);
            _sim.AddShooter(0, _any, 1, 30f, DamageType.Fire).FrozenOn(a);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(FinalHp(plan, a), Is.EqualTo(100f).Within(Tolerance));
        }

        [Test]
        public void Simulate_MultiShotVolleys_InterleaveByProjectileIndexThenPosition()
        {
            // Canonical: (pos0,shot0) heal → 100, (pos1,shot0) damage → 70, (pos0,shot1) heal → 100.
            // Position-major order would end at 70 instead.
            BroadsideSimTarget a = _sim.AddTarget(hp: 100f, maxHp: 100f);
            a.Rules.Add(DamageRule.Multiply(DamageType.Fire, -1f));
            BroadsideSimShooter healer = _sim.AddShooter(0, _any, 2, 30f, DamageType.Fire).FrozenOn(a);
            BroadsideSimShooter hitter = _sim.AddShooter(0, _any, 1, 30f, DamageType.Physical).FrozenOn(a);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(FinalHp(plan, a), Is.EqualTo(100f).Within(Tolerance));
            Assert.That(ShotOf(plan, healer).Impacts[0].CanonicalIndex, Is.EqualTo(0));
            Assert.That(ShotOf(plan, hitter).Impacts[0].CanonicalIndex, Is.EqualTo(1));
            Assert.That(ShotOf(plan, healer).Impacts[1].CanonicalIndex, Is.EqualTo(2));
        }

        [Test]
        public void Simulate_AbsorbedImpact_RecordsNegativeAmount()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 50f, maxHp: 100f);
            a.Rules.Add(DamageRule.Multiply(DamageType.Fire, -1f));
            BroadsideSimShooter shooter = _sim.AddShooter(0, _any, 1, 30f, DamageType.Fire).FrozenOn(a);

            BroadsidePlan plan = _sim.Simulate();
            BroadsidePlannedImpact impact = ShotOf(plan, shooter).Impacts[0];

            Assert.That(impact.Amount, Is.EqualTo(-30f).Within(Tolerance));
            Assert.That(impact.TargetHpBefore, Is.EqualTo(50f).Within(Tolerance));
            Assert.That(impact.TargetHpAfter, Is.EqualTo(80f).Within(Tolerance));
        }

        // ---------------------------------------------------------------- Waves and forecasts

        [Test]
        public void Simulate_TwoPriorities_ForecastTracksHpPerWaveAndDeathWave()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 10f);
            BroadsideSimTarget b = _sim.AddTarget(hp: 100f);
            _sim.AddShooter(0, _any, 1, 10f).FrozenOn(b);
            _sim.AddShooter(5, _any, 1, 20f).FrozenOn(a);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(plan.Waves, Has.Count.EqualTo(2));
            Assert.That(plan.Waves[0].Priority, Is.EqualTo(0));
            Assert.That(plan.Waves[1].Priority, Is.EqualTo(5));
            Assert.That(plan.FindForecast(a.Id).HpAfterWave, Is.EqualTo(new[] { 10f, 0f }).Within(Tolerance));
            Assert.That(plan.FindForecast(a.Id).PredictedDeathWave, Is.EqualTo(1));
            Assert.That(plan.FindForecast(b.Id).HpAfterWave, Is.EqualTo(new[] { 90f, 90f }).Within(Tolerance));
            Assert.That(plan.FindForecast(b.Id).PredictedDeathWave, Is.EqualTo(-1));
        }

        [Test]
        public void Simulate_NoShooters_ForecastsEveryTargetAtItsStartHp()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 40f, maxHp: 80f);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(plan.Waves, Is.Empty);
            Assert.That(plan.FindForecast(a.Id).FinalHp, Is.EqualTo(40f).Within(Tolerance));
            Assert.That(plan.FindForecast(a.Id).MaxHp, Is.EqualTo(80f).Within(Tolerance));
        }

        // ---------------------------------------------------------------- No candidates

        [Test]
        public void Simulate_EveryTargetDead_ShooterIsUnplanned()
        {
            _sim.AddTarget(hp: 0f, maxHp: 10f);
            BroadsideSimShooter shooter = _sim.AddShooter(0, _lowestHp);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(plan.UnplannedSlots, Is.EqualTo(new[] { shooter.SlotIndex }));
            Assert.That(plan.Waves, Is.Empty);
            Assert.That(plan.TryGetShot(shooter.SlotIndex, out _), Is.False);
        }

        [Test]
        public void Simulate_NoTargetAllowed_ShooterIsUnplanned()
        {
            _sim.AddTarget(hp: 10f);
            BroadsideSimShooter shooter = _sim.AddShooter(0, _lowestHp).Allowing();

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(plan.UnplannedSlots, Is.EqualTo(new[] { shooter.SlotIndex }));
        }

        [Test]
        public void Simulate_OnlyCandidateDiesInEarlierWave_LaterShooterIsUnplanned()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 10f);
            BroadsideSimShooter early = _sim.AddShooter(0, _any, 1, 20f).FrozenOn(a);
            BroadsideSimShooter late = _sim.AddShooter(1, _any).FrozenOn(a);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(plan.TryGetShot(early.SlotIndex, out _), Is.True);
            Assert.That(plan.UnplannedSlots, Is.EqualTo(new[] { late.SlotIndex }));
            Assert.That(plan.Waves, Has.Count.EqualTo(1));
        }

        // ---------------------------------------------------------------- Determinism / purity

        private BroadsideSimBuilder BuildBusyScenario()
        {
            var sim = new BroadsideSimBuilder();
            BroadsideSimTarget a = sim.AddTarget(hp: 15f, maxHp: 60f, turnRank: 2, stableOrder: 2);
            BroadsideSimTarget b = sim.AddTarget(hp: 40f, maxHp: 40f, turnRank: 0, stableOrder: 0);
            BroadsideSimTarget c = sim.AddTarget(hp: 25f, maxHp: 90f, turnRank: 1, stableOrder: 1);
            b.Rules.Add(DamageRule.Multiply(DamageType.Fire, -1f));
            c.Rules.Add(DamageRule.Multiply(DamageType.Ice, 0.5f));
            sim.AddShooter(1, _lowestHp, 2, 10f, DamageType.Fire);
            sim.AddShooter(0, _any, 1, 20f, DamageType.Physical).FrozenOn(a);
            sim.AddShooter(1, _nextToAct, 1, 0f);
            sim.AddShooter(2, _lowestHp, 3, 8f, DamageType.Ice).FrozenOn(a);
            sim.AddShooter(0, _lowestHp, 1, 12f, DamageType.Fire);
            return sim;
        }

        private static string Describe(BroadsidePlan plan)
        {
            var sb = new StringBuilder();
            CultureInfo inv = CultureInfo.InvariantCulture;
            foreach (BroadsidePlannedWave wave in plan.Waves)
            {
                sb.Append("W").Append(wave.Index).Append('p').Append(wave.Priority).Append(':');
                foreach (BroadsidePlannedShot shot in wave.Shots)
                {
                    sb.Append(" s").Append(shot.SlotIndex).Append("→").Append(shot.TargetId)
                      .Append(shot.Retargeted ? "R" : "").Append(shot.IsInitialPick ? "I" : "")
                      .Append('[').Append(shot.UsedCharacter != null ? shot.UsedCharacter.GetType().Name : "-").Append(']');
                    foreach (BroadsidePlannedImpact impact in shot.Impacts)
                        sb.Append(" (").Append(impact.CanonicalIndex).Append(',')
                          .Append(impact.Amount.ToString("R", inv)).Append(',')
                          .Append(impact.TargetHpAfter.ToString("R", inv)).Append(')');
                }
                sb.Append('\n');
            }
            foreach (BroadsideTargetForecast forecast in plan.Forecasts)
            {
                sb.Append('#').Append(forecast.TargetId).Append(" d").Append(forecast.PredictedDeathWave);
                foreach (float hp in forecast.HpAfterWave) sb.Append(' ').Append(hp.ToString("R", inv));
                sb.Append('\n');
            }
            sb.Append("unplanned:").Append(string.Join(",", plan.UnplannedSlots));
            return sb.ToString();
        }

        [Test]
        public void Simulate_SameInputTwice_ProducesTheSamePlan()
        {
            BroadsideSimBuilder sim = BuildBusyScenario();

            string first = Describe(sim.Simulate());
            string second = Describe(sim.Simulate());

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void Simulate_IndependentlyBuiltEqualInputs_ProduceTheSamePlan()
        {
            string first = Describe(BuildBusyScenario().Simulate());
            string second = Describe(BuildBusyScenario().Simulate());

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void Simulate_BusyScenario_DoesNotModifyTheInputState()
        {
            BroadsideSimBuilder sim = BuildBusyScenario();

            sim.Simulate();

            Assert.That(sim.State.Targets[0].CurrentHp, Is.EqualTo(15f).Within(Tolerance));
            Assert.That(sim.State.Targets[1].CurrentHp, Is.EqualTo(40f).Within(Tolerance));
            Assert.That(sim.State.Targets[2].CurrentHp, Is.EqualTo(25f).Within(Tolerance));
        }

        [Test]
        public void Simulate_NullInputs_ReturnsAnEmptyPlan()
        {
            BroadsidePlan plan = BroadsideSimulator.Simulate(null, null);

            Assert.That(plan.Waves, Is.Empty);
            Assert.That(plan.Forecasts, Is.Empty);
            Assert.That(plan.UnplannedSlots, Is.Empty);
        }

        // ---------------------------------------------------------------- CollectCandidates

        [Test]
        public void CollectCandidates_MixedState_ReturnsLivingAllowedTargetsInStateOrder()
        {
            BroadsideSimTarget a = _sim.AddTarget(hp: 10f);
            _sim.AddTarget(hp: 0f, maxHp: 10f);
            BroadsideSimTarget c = _sim.AddTarget(hp: 10f);
            BroadsideSimTarget d = _sim.AddTarget(hp: 10f);
            BroadsideSimShooter shooter = _sim.AddShooter(0, _any).Allowing(d, a, _sim.State.Targets[1]);
            var results = new System.Collections.Generic.List<BroadsideSimTarget> { c };

            BroadsideSimulator.CollectCandidates(_sim.State, shooter, results);

            Assert.That(results, Is.EqualTo(new[] { a, d }));
        }

        // ================================================================ T2: parts ("satellites")
        // Spec (plan "Rottura nella simulazione" + "Decisioni", class doc): a part is a candidate only while its
        // owner is alive; a part's BreakEffect is applied to its owner right after the impact that breaks it, so the
        // very next impact in canonical order already sees the new rules (Resistance/Absorption gone, Vulnerability
        // ×2 on all four elements) and the owner goes to the back of the queue; part Utility/Danger are re-evaluated
        // at the start of every wave from the predicted HP.
        //
        // The shielded body below mirrors ElementalShieldController with Ice as active element: Resistance ×0.5 on
        // Physical/Fire/Lightning, Absorption ×−1 on Ice (source ids 11-14), replaced on break by Vulnerability ×2.

        private const int ResFire = 11, AbsIce = 12, ResPhysical = 13, ResLightning = 14;

        private static void AddShieldUpRules(BroadsideSimTarget body)
        {
            body.Rules.Add(DamageRule.Multiply(DamageType.Physical, 0.5f, ResPhysical));
            body.Rules.Add(DamageRule.Multiply(DamageType.Fire, 0.5f, ResFire));
            body.Rules.Add(DamageRule.Multiply(DamageType.Ice, -1f, AbsIce));
            body.Rules.Add(DamageRule.Multiply(DamageType.Lightning, 0.5f, ResLightning));
        }

        private static BroadsideBreakEffect ShieldBreak(bool sendToBack) =>
            BroadsideSimBuilder.BreakEffect(new[] { ResPhysical, ResFire, AbsIce, ResLightning }, sendToBack,
                DamageRule.Multiply(DamageType.Physical, 2f, 21), DamageRule.Multiply(DamageType.Fire, 2f, 22),
                DamageRule.Multiply(DamageType.Ice, 2f, 23), DamageRule.Multiply(DamageType.Lightning, 2f, 24));

        /// <summary>Body (id 0, 100/100, rank 0) with the shield-up rules, and its 30-HP shield part (id 1).</summary>
        private (BroadsideSimTarget body, BroadsideSimTarget shield) ShieldedBody(float bodyHp = 100f, bool sendToBack = false)
        {
            BroadsideSimTarget body = _sim.AddTarget(hp: bodyHp, maxHp: 100f, turnRank: 0);
            AddShieldUpRules(body);
            BroadsideSimTarget shield = _sim.AddPart(body, hp: 30f, breakEffect: ShieldBreak(sendToBack));
            return (body, shield);
        }

        // ---------------------------------------------------------------- Break across waves

        [Test]
        public void Simulate_ShieldBrokenInWave0_BodyTakesDoubleFireInWave1()
        {
            (BroadsideSimTarget body, BroadsideSimTarget shield) = ShieldedBody();
            _sim.AddShooter(0, _any, 1, 30f, DamageType.Physical).FrozenOn(shield);
            BroadsideSimShooter late = _sim.AddShooter(1, _any, 1, 10f, DamageType.Fire).FrozenOn(body);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(plan.FindForecast(shield.Id).PredictedDeathWave, Is.EqualTo(0));
            Assert.That(ShotOf(plan, late).Impacts[0].Amount, Is.EqualTo(20f).Within(Tolerance));
            Assert.That(FinalHp(plan, body), Is.EqualTo(80f).Within(Tolerance));
        }

        [Test]
        public void Simulate_ShieldIntact_BodyStillResistsFireInWave1()
        {
            // Control for the test above: the same body shot without breaking the shield (30 HP, 20 damage).
            (BroadsideSimTarget body, BroadsideSimTarget shield) = ShieldedBody();
            _sim.AddShooter(0, _any, 1, 20f, DamageType.Physical).FrozenOn(shield);
            BroadsideSimShooter late = _sim.AddShooter(1, _any, 1, 10f, DamageType.Fire).FrozenOn(body);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(ShotOf(plan, late).Impacts[0].Amount, Is.EqualTo(5f).Within(Tolerance));
        }

        [Test]
        public void Simulate_ShieldBrokenInWave0_ActiveElementNoLongerHealsTheBody()
        {
            (BroadsideSimTarget body, BroadsideSimTarget shield) = ShieldedBody(bodyHp: 50f);
            _sim.AddShooter(0, _any, 1, 30f, DamageType.Physical).FrozenOn(shield);
            BroadsideSimShooter late = _sim.AddShooter(1, _any, 1, 10f, DamageType.Ice).FrozenOn(body);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(ShotOf(plan, late).Impacts[0].Amount, Is.EqualTo(20f).Within(Tolerance));
            Assert.That(FinalHp(plan, body), Is.EqualTo(30f).Within(Tolerance));
        }

        [Test]
        public void Simulate_ShieldBroken_OwnerRulesOfOtherSourcesSurvive()
        {
            (BroadsideSimTarget body, BroadsideSimTarget shield) = ShieldedBody();
            body.Rules.Insert(0, DamageRule.Multiply(DamageType.Lightning, 0f, 99)); // the character's own immunity
            _sim.AddShooter(0, _any, 1, 30f, DamageType.Physical).FrozenOn(shield);
            BroadsideSimShooter late = _sim.AddShooter(1, _any, 1, 10f, DamageType.Lightning).FrozenOn(body);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(ShotOf(plan, late).Impacts[0].Amount, Is.EqualTo(0f).Within(Tolerance), "immunity ×0, then ×2 = 0");
        }

        // ---------------------------------------------------------------- Break inside a wave, canonical order

        [Test]
        public void Simulate_BreakThenBodyShotInSameWave_ShotAfterTheBreakSeesDouble()
        {
            (BroadsideSimTarget body, BroadsideSimTarget shield) = ShieldedBody();
            _sim.AddShooter(0, _any, 1, 30f, DamageType.Physical).FrozenOn(shield);              // position 0
            BroadsideSimShooter hitter = _sim.AddShooter(0, _any, 1, 10f, DamageType.Fire).FrozenOn(body); // position 1

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(ShotOf(plan, hitter).Impacts[0].Amount, Is.EqualTo(20f).Within(Tolerance));
            Assert.That(FinalHp(plan, body), Is.EqualTo(80f).Within(Tolerance));
        }

        [Test]
        public void Simulate_BodyShotBeforeTheBreakInSameWave_ShotIsStillResisted()
        {
            (BroadsideSimTarget body, BroadsideSimTarget shield) = ShieldedBody();
            BroadsideSimShooter hitter = _sim.AddShooter(0, _any, 1, 10f, DamageType.Fire).FrozenOn(body); // position 0
            _sim.AddShooter(0, _any, 1, 30f, DamageType.Physical).FrozenOn(shield);                       // position 1

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(ShotOf(plan, hitter).Impacts[0].Amount, Is.EqualTo(5f).Within(Tolerance));
            Assert.That(FinalHp(plan, body), Is.EqualTo(95f).Within(Tolerance));
        }

        [Test]
        public void Simulate_MultiShotVolleys_BreakLandsBetweenTheBodyProjectiles()
        {
            // Canonical: (p0,s0) shield 30→15, (p1,s0) body Fire ×0.5 = 5, (p0,s1) shield 15→0 BREAK, (p1,s1) body ×2 = 20.
            (BroadsideSimTarget body, BroadsideSimTarget shield) = ShieldedBody();
            _sim.AddShooter(0, _any, 2, 15f, DamageType.Physical).FrozenOn(shield);
            BroadsideSimShooter hitter = _sim.AddShooter(0, _any, 2, 10f, DamageType.Fire).FrozenOn(body);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(ShotOf(plan, hitter).Impacts[0].Amount, Is.EqualTo(5f).Within(Tolerance));
            Assert.That(ShotOf(plan, hitter).Impacts[1].Amount, Is.EqualTo(20f).Within(Tolerance));
            Assert.That(FinalHp(plan, body), Is.EqualTo(75f).Within(Tolerance));
        }

        [Test]
        public void Simulate_OverkillOnBrokenShield_BreakIsAppliedOnce()
        {
            // A second ×2 stack would turn the later Fire hit into 40.
            (BroadsideSimTarget body, BroadsideSimTarget shield) = ShieldedBody();
            _sim.AddShooter(0, _any, 1, 30f, DamageType.Physical).FrozenOn(shield);
            _sim.AddShooter(0, _any, 1, 30f, DamageType.Physical).FrozenOn(shield);
            BroadsideSimShooter late = _sim.AddShooter(1, _any, 1, 10f, DamageType.Fire).FrozenOn(body);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(ShotOf(plan, late).Impacts[0].Amount, Is.EqualTo(20f).Within(Tolerance));
        }

        // ---------------------------------------------------------------- Parts of a dead owner

        [Test]
        public void Simulate_OwnerKilledInWave0_ItsPartIsNoLongerACandidate()
        {
            BroadsideSimTarget body = _sim.AddTarget(hp: 10f);
            _sim.AddPart(body, hp: 50f);
            FakeBroadsideCharacterSO anyPart = NewSO<FakeBroadsideCharacterSO>();
            anyPart.Kind = BroadsideTargetKind.Part;
            anyPart.ScoreFunc = (_, _) => BroadsideScore.Valid(0f);
            _sim.AddShooter(0, _any, 1, 20f).FrozenOn(body);
            BroadsideSimShooter late = _sim.AddShooter(1, anyPart);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(plan.UnplannedSlots, Is.EqualTo(new[] { late.SlotIndex }));
            Assert.That(anyPart.ScoreCalls, Is.EqualTo(0));
        }

        [Test]
        public void Simulate_FrozenOnAPartWhoseOwnerDied_Retargets()
        {
            BroadsideSimTarget body = _sim.AddTarget(hp: 10f);
            BroadsideSimTarget part = _sim.AddPart(body, hp: 50f);
            BroadsideSimTarget other = _sim.AddTarget(hp: 40f);
            _sim.AddShooter(0, _any, 1, 20f).FrozenOn(body);
            BroadsideSimShooter late = _sim.AddShooter(1, _lowestHp).FrozenOn(part);

            BroadsidePlannedShot shot = ShotOf(_sim.Simulate(), late);

            Assert.That(shot.TargetId, Is.EqualTo(other.Id));
            Assert.That(shot.Retargeted, Is.True);
        }

        [Test]
        public void CollectCandidates_Parts_OnlyThoseWithALivingOrNoOwner()
        {
            BroadsideSimTarget alive = _sim.AddTarget(hp: 10f);
            BroadsideSimTarget dead = _sim.AddTarget(hp: 0f, maxHp: 10f);
            BroadsideSimTarget ofAlive = _sim.AddPart(alive, hp: 5f);
            _sim.AddPart(dead, hp: 5f);
            BroadsideSimTarget ownerless = _sim.AddPart(null, hp: 5f);
            BroadsideSimTarget orphan = _sim.AddPart(null, hp: 5f);
            orphan.OwnerId = 42; // owner not in the snapshot
            BroadsideSimShooter shooter = _sim.AddShooter(0, _any);
            var results = new List<BroadsideSimTarget>();

            BroadsideSimulator.CollectCandidates(_sim.State, shooter, results);

            Assert.That(results, Is.EqualTo(new[] { alive, ofAlive, ownerless }));
        }

        // ---------------------------------------------------------------- Send to back

        /// <summary>
        /// Queue of 4 (one player somewhere): shielded A rank 0, B rank 1, C rank 2. Wave 0 breaks A's shield,
        /// wave 1 is a net aimed by NextToAct.
        /// </summary>
        private BroadsideSimShooter BreakThenNet(bool sendToBack, out BroadsideSimTarget a, out BroadsideSimTarget b)
        {
            _sim.State.TurnQueueLength = 4;
            (BroadsideSimTarget owner, BroadsideSimTarget shield) = ShieldedBody(sendToBack: sendToBack);
            a = owner;
            b = _sim.AddTarget(hp: 100f, turnRank: 1);
            _sim.AddTarget(hp: 100f, turnRank: 2);
            _sim.AddShooter(0, _any, 1, 30f, DamageType.Physical).FrozenOn(shield);
            return _sim.AddShooter(1, _nextToAct, 1, 0f);
        }

        [Test]
        public void Simulate_BreakSendsOwnerToBack_NextToActInALaterWaveSkipsIt()
        {
            BroadsideSimShooter net = BreakThenNet(sendToBack: true, out _, out BroadsideSimTarget b);

            BroadsidePlannedShot shot = ShotOf(_sim.Simulate(), net);

            Assert.That(shot.TargetId, Is.EqualTo(b.Id));
        }

        [Test]
        public void Simulate_BreakWithoutSendToBack_NextToActStillPicksTheOwner()
        {
            BroadsideSimShooter net = BreakThenNet(sendToBack: false, out BroadsideSimTarget a, out _);

            BroadsidePlannedShot shot = ShotOf(_sim.Simulate(), net);

            Assert.That(shot.TargetId, Is.EqualTo(a.Id));
        }

        [Test]
        public void Simulate_BreakAndNetInSameWave_NetTargetWasSettledBeforeTheBreak()
        {
            _sim.State.TurnQueueLength = 4;
            (BroadsideSimTarget a, BroadsideSimTarget shield) = ShieldedBody(sendToBack: true);
            _sim.AddTarget(hp: 100f, turnRank: 1);
            _sim.AddShooter(0, _any, 1, 30f, DamageType.Physical).FrozenOn(shield);
            BroadsideSimShooter net = _sim.AddShooter(0, _nextToAct, 1, 0f);

            BroadsidePlannedShot shot = ShotOf(_sim.Simulate(), net);

            Assert.That(shot.TargetId, Is.EqualTo(a.Id));
        }

        // ---------------------------------------------------------------- Part values per wave

        /// <summary>A Part-kind character that records the Utility it sees per part id, and is valid on everything.</summary>
        private FakeBroadsideCharacterSO UtilityRecorder(List<float> seen)
        {
            FakeBroadsideCharacterSO recorder = NewSO<FakeBroadsideCharacterSO>();
            recorder.Kind = BroadsideTargetKind.Part;
            recorder.ScoreFunc = (view, _) => { seen.Add(view.Utility); return BroadsideScore.Valid(0f); };
            return recorder;
        }

        [Test]
        public void Simulate_PartDamagedInWave0_ItsUtilityIsReEvaluatedFromThePredictedHpInWave1()
        {
            EnemyPartSO data = NewSO<EnemyPartSO>();
            data.BaseUtility = 10f;
            PartHpRatioModifierSO byPartHp = NewSO<PartHpRatioModifierSO>();
            byPartHp.ValueAtZeroHp = 3f;
            byPartHp.ValueAtFullHp = 1f;
            data.Modifiers.Add(byPartHp);
            BroadsideSimTarget body = _sim.AddTarget(hp: 100f);
            BroadsideSimTarget part = _sim.AddPart(body, hp: 100f, part: data);
            var seenInWave0 = new List<float>();
            var seenInWave1 = new List<float>();
            _sim.AddShooter(0, UtilityRecorder(seenInWave0), 1, 0f);  // damageless: only looks
            _sim.AddShooter(0, _any, 1, 50f).FrozenOn(part);         // 100 → 50
            _sim.AddShooter(1, UtilityRecorder(seenInWave1), 1, 0f);

            _sim.Simulate();

            Assert.That(seenInWave0, Is.EqualTo(new[] { 10f }).Within(Tolerance), "full HP: ×1");
            Assert.That(seenInWave1, Is.EqualTo(new[] { 20f }).Within(Tolerance), "50%: Lerp(3, 1, 0.5) = ×2");
        }

        [Test]
        public void Simulate_OwnerDamagedInWave0_PartValueFollowsTheOwnerHpInWave1()
        {
            EnemyPartSO data = NewSO<EnemyPartSO>();
            data.BaseUtility = 8f;
            OwnerHpRatioModifierSO byOwnerHp = NewSO<OwnerHpRatioModifierSO>();
            byOwnerHp.ValueAtZeroHp = 0f;
            byOwnerHp.ValueAtFullHp = 1f;
            data.Modifiers.Add(byOwnerHp);
            BroadsideSimTarget body = _sim.AddTarget(hp: 100f);
            _sim.AddPart(body, hp: 100f, part: data);
            var seen = new List<float>();
            _sim.AddShooter(0, _any, 1, 75f).FrozenOn(body);          // owner 100 → 25
            _sim.AddShooter(1, UtilityRecorder(seen), 1, 0f);

            _sim.Simulate();

            Assert.That(seen, Is.EqualTo(new[] { 2f }).Within(Tolerance)); // 8 × 0.25
        }

        [Test]
        public void RefreshPartValues_OwnedPart_UsesTheOwnerRoleAndHp()
        {
            EnemyPartSO data = NewSO<EnemyPartSO>();
            data.BaseUtility = 2f;
            data.BaseDanger = 3f;
            OwnerRoleMultiplierSO bossBonus = NewSO<OwnerRoleMultiplierSO>();
            bossBonus.Role = EnemyRole.Boss;
            bossBonus.Value = 2f;
            data.Modifiers.Add(bossBonus);
            BroadsideSimTarget body = _sim.AddTarget(hp: 100f);
            body.Role = EnemyRole.Boss;
            BroadsideSimTarget part = _sim.AddPart(body, hp: 10f, part: data);
            part.Role = EnemyRole.PartyMember; // must be ignored: the owner's role counts

            BroadsideSimulator.RefreshPartValues(_sim.State);

            Assert.That(part.Utility, Is.EqualTo(4f).Within(Tolerance));
            Assert.That(part.Danger, Is.EqualTo(6f).Within(Tolerance));
        }

        [Test]
        public void RefreshPartValues_OwnerlessPart_UsesItsOwnRoleAndOwnerHpZero()
        {
            EnemyPartSO data = NewSO<EnemyPartSO>();
            data.BaseUtility = 2f;
            OwnerRoleMultiplierSO bossBonus = NewSO<OwnerRoleMultiplierSO>();
            bossBonus.Role = EnemyRole.Boss;
            bossBonus.Value = 2f;
            data.Modifiers.Add(bossBonus);
            OwnerHpRatioModifierSO byOwnerHp = NewSO<OwnerHpRatioModifierSO>();
            byOwnerHp.Mode = PartValueModifierMode.Add;
            byOwnerHp.ValueAtZeroHp = 100f;
            byOwnerHp.ValueAtFullHp = 0f;
            data.Modifiers.Add(byOwnerHp);
            BroadsideSimTarget part = _sim.AddPart(null, hp: 10f, part: data);
            part.Role = EnemyRole.Boss;

            BroadsideSimulator.RefreshPartValues(_sim.State);

            Assert.That(part.Utility, Is.EqualTo(104f).Within(Tolerance)); // 2 × 2 + Lerp(100, 0, 0)
        }

        [Test]
        public void RefreshPartValues_TargetsWithoutPartData_AreLeftAlone()
        {
            BroadsideSimTarget body = _sim.AddTarget(hp: 100f);
            body.Utility = 7f;
            BroadsideSimTarget bare = _sim.AddPart(body, hp: 10f);
            bare.Danger = 5f;

            BroadsideSimulator.RefreshPartValues(_sim.State);
            BroadsideSimulator.RefreshPartValues(null);

            Assert.That(body.Utility, Is.EqualTo(7f));
            Assert.That(bare.Danger, Is.EqualTo(5f));
        }

        // ---------------------------------------------------------------- End to end with a satellite character

        [Test]
        public void Simulate_TacticalShooter_BreaksTheMostUsefulPartAndTheNextWaveSeesDouble()
        {
            EnemyPartSO shieldData = NewSO<EnemyPartSO>();
            shieldData.BaseUtility = 3f;
            EnemyPartSO hatData = NewSO<EnemyPartSO>();
            hatData.BaseUtility = 2f;
            (BroadsideSimTarget body, BroadsideSimTarget shield) = ShieldedBody();
            shield.Part = shieldData;
            _sim.AddPart(body, hp: 30f, part: hatData);
            TacticalBroadsideCharacterSO tactical = NewSO<TacticalBroadsideCharacterSO>();
            tactical.Fallback = _any;
            BroadsideSimShooter breaker = _sim.AddShooter(0, tactical, 1, 30f, DamageType.Physical);
            BroadsideSimShooter late = _sim.AddShooter(1, _any, 1, 10f, DamageType.Fire).FrozenOn(body);

            BroadsidePlan plan = _sim.Simulate();

            Assert.That(ShotOf(plan, breaker).TargetId, Is.EqualTo(shield.Id));
            Assert.That(ShotOf(plan, breaker).UsedCharacter, Is.SameAs(tactical));
            Assert.That(ShotOf(plan, late).Impacts[0].Amount, Is.EqualTo(20f).Within(Tolerance));
        }

        // ---------------------------------------------------------------- Determinism with parts

        private BroadsideSimBuilder BuildPartsScenario()
        {
            var sim = new BroadsideSimBuilder();
            sim.State.TurnQueueLength = 5;
            EnemyPartSO data = NewSO<EnemyPartSO>();
            data.BaseUtility = 3f;
            data.BaseDanger = 1f;
            PartHpRatioModifierSO byPartHp = NewSO<PartHpRatioModifierSO>();
            byPartHp.ValueAtZeroHp = 2f;
            data.Modifiers.Add(byPartHp);

            BroadsideSimTarget boss = sim.AddTarget(hp: 100f, maxHp: 100f, turnRank: 0, stableOrder: 0);
            boss.Role = EnemyRole.Boss;
            AddShieldUpRules(boss);
            BroadsideSimTarget minion = sim.AddTarget(hp: 40f, maxHp: 40f, turnRank: 1, stableOrder: 1);
            sim.AddPart(boss, hp: 30f, maxHp: 30f, part: data, breakEffect: ShieldBreak(sendToBack: true), stableOrder: 2);
            sim.AddPart(boss, hp: 20f, maxHp: 20f, part: data, stableOrder: 3);

            TacticalBroadsideCharacterSO tactical = NewSO<TacticalBroadsideCharacterSO>();
            tactical.Fallback = _lowestHp;
            sim.AddShooter(0, tactical, 2, 15f, DamageType.Physical);
            sim.AddShooter(0, _lowestHp, 1, 10f, DamageType.Fire).FrozenOn(boss);
            sim.AddShooter(1, _nextToAct, 1, 0f);
            sim.AddShooter(1, tactical, 1, 12f, DamageType.Ice);
            sim.AddShooter(2, _lowestHp, 2, 20f, DamageType.Lightning).FrozenOn(minion);
            return sim;
        }

        [Test]
        public void Simulate_PartsScenarioTwice_ProducesTheSamePlan()
        {
            BroadsideSimBuilder sim = BuildPartsScenario();

            string first = Describe(sim.Simulate());
            string second = Describe(sim.Simulate());

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void Simulate_PartsScenario_DoesNotModifyTheInputState()
        {
            BroadsideSimBuilder sim = BuildPartsScenario();

            sim.Simulate();

            BroadsideSimTarget boss = sim.State.Targets[0];
            Assert.That(boss.Rules, Has.Count.EqualTo(4), "the break must change the clone's rules only");
            Assert.That(boss.TurnRank, Is.EqualTo(0));
            Assert.That(sim.State.Targets[1].TurnRank, Is.EqualTo(1));
            Assert.That(sim.State.Targets[2].CurrentHp, Is.EqualTo(30f).Within(Tolerance));
            Assert.That(sim.State.Targets[2].Utility, Is.EqualTo(0f), "part values are refreshed on the clone only");
        }
    }
}
