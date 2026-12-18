using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Characters
{
    /// <summary>
    /// The shared satellite score, driven through TacticalBroadsideCharacterSO (value = Utility). Spec (class doc +
    /// plan "Decisioni"): TargetKind is Part; effectiveness = min(1, ShotCount × predicted damage / current HP);
    /// invalid when effectiveness ≤ 0 or below MinEffectiveness (default 0.1); otherwise Primary = value ×
    /// effectiveness, Secondary = effectiveness. An invalid part sends the picker down the fallback chain — "a fire
    /// cannon never picks an ice shield".
    ///
    /// The elemental shield is modelled as the snapshot sees it: 100 000 HP and a single SetAmount rule on its
    /// active element worth Ceil(MaxHp / 3) (ElementalShieldHitBehaviorSO.ComputeHitAmount with 3 hits).
    /// </summary>
    public class SatelliteBroadsideCharacterSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-4f;
        private const float ShieldHp = 100000f;
        private const float ShieldHit = 33334f; // Ceil(100000 / 3)

        private BroadsideSimBuilder _sim;
        private TacticalBroadsideCharacterSO _tactical;

        [SetUp]
        public void SetUp()
        {
            _sim = new BroadsideSimBuilder();
            _tactical = NewSO<TacticalBroadsideCharacterSO>();
        }

        private BroadsideSimTarget Part(float hp, float utility, float danger = 0f)
        {
            BroadsideSimTarget part = _sim.AddPart(owner: null, hp);
            part.Utility = utility;
            part.Danger = danger;
            return part;
        }

        private BroadsideScore ScoreOf(BroadsideCharacterSO character, BroadsideSimTarget target, BroadsideShotProfile profile) =>
            character.Score(new BroadsideTargetView(target), _sim.Context(profile));

        // ---------------------------------------------------------------- Contract

        [Test]
        public void TargetKind_SatelliteCharacters_ArePart()
        {
            Assert.That(_tactical.TargetKind, Is.EqualTo(BroadsideTargetKind.Part));
            Assert.That(NewSO<DefensiveBroadsideCharacterSO>().TargetKind, Is.EqualTo(BroadsideTargetKind.Part));
            Assert.That(NewSO<BalancedBroadsideCharacterSO>().TargetKind, Is.EqualTo(BroadsideTargetKind.Part));
        }

        [Test]
        public void MinEffectiveness_FreshInstance_IsOneTenth()
        {
            Assert.That(_tactical.MinEffectiveness, Is.EqualTo(0.1f).Within(1e-6f));
        }

        // ---------------------------------------------------------------- Score

        [Test]
        public void Score_PartialEffectiveness_PrimaryIsValueTimesEffectivenessSecondaryIsEffectiveness()
        {
            BroadsideSimTarget part = Part(hp: 100f, utility: 5f);

            BroadsideScore score = ScoreOf(_tactical, part, new BroadsideShotProfile(2, 10f, DamageType.Physical)); // 20/100

            Assert.That(score.IsValid, Is.True);
            Assert.That(score.Primary, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(score.Secondary, Is.EqualTo(0.2f).Within(Tolerance));
        }

        [Test]
        public void Score_ShotExceedsPartHp_EffectivenessIsCappedAtOne()
        {
            BroadsideSimTarget part = Part(hp: 10f, utility: 5f);

            BroadsideScore score = ScoreOf(_tactical, part, new BroadsideShotProfile(1, 50f, DamageType.Physical));

            Assert.That(score.Primary, Is.EqualTo(5f).Within(Tolerance));
            Assert.That(score.Secondary, Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void Score_EffectivenessBelowThreshold_IsInvalid()
        {
            BroadsideSimTarget part = Part(hp: 1000f, utility: 5f);

            BroadsideScore score = ScoreOf(_tactical, part, new BroadsideShotProfile(1, 10f, DamageType.Physical)); // 0.01

            Assert.That(score.IsValid, Is.False);
        }

        [Test]
        public void Score_EffectivenessExactlyAtThreshold_IsValid()
        {
            BroadsideSimTarget part = Part(hp: 100f, utility: 5f);

            BroadsideScore score = ScoreOf(_tactical, part, new BroadsideShotProfile(1, 10f, DamageType.Physical)); // 0.1

            Assert.That(score.IsValid, Is.True);
        }

        [Test]
        public void Score_ThresholdZero_TinyEffectivenessIsValid()
        {
            _tactical.MinEffectiveness = 0f;
            BroadsideSimTarget part = Part(hp: 1000f, utility: 5f);

            BroadsideScore score = ScoreOf(_tactical, part, new BroadsideShotProfile(1, 10f, DamageType.Physical));

            Assert.That(score.IsValid, Is.True);
            Assert.That(score.Secondary, Is.EqualTo(0.01f).Within(Tolerance));
        }

        [TestCase(0f)]   // immune
        [TestCase(-1f)]  // absorbed
        public void Score_ShotWouldNotHurtEvenWithThresholdZero_IsInvalid(float multiplier)
        {
            _tactical.MinEffectiveness = 0f;
            BroadsideSimTarget part = Part(hp: 10f, utility: 5f);
            part.Rules.Add(DamageRule.Multiply(DamageType.Fire, multiplier));

            BroadsideScore score = ScoreOf(_tactical, part, new BroadsideShotProfile(1, 10f, DamageType.Fire));

            Assert.That(score.IsValid, Is.False);
        }

        [Test]
        public void Score_DamagelessShot_IsInvalid()
        {
            _tactical.MinEffectiveness = 0f;
            BroadsideSimTarget part = Part(hp: 10f, utility: 5f);

            BroadsideScore score = ScoreOf(_tactical, part, new BroadsideShotProfile(1, 0f, DamageType.None));

            Assert.That(score.IsValid, Is.False);
        }

        // ---------------------------------------------------------------- The elemental shield

        private BroadsideSimTarget IceShield()
        {
            BroadsideSimTarget shield = Part(hp: ShieldHp, utility: 3f);
            shield.Rules.Add(DamageRule.SetAmount(DamageType.Ice, ShieldHit));
            return shield;
        }

        [TestCase(DamageType.Fire)]
        [TestCase(DamageType.Physical)]
        [TestCase(DamageType.Lightning)]
        public void Score_ShieldOfAnotherElement_IsInvalid(DamageType cannon)
        {
            BroadsideSimTarget shield = IceShield();

            BroadsideScore score = ScoreOf(_tactical, shield, new BroadsideShotProfile(1, 10f, cannon));

            Assert.That(score.IsValid, Is.False);
        }

        [Test]
        public void Score_ShieldOfTheCannonElement_IsValidAtOneThirdPerProjectile()
        {
            BroadsideSimTarget shield = IceShield();

            BroadsideScore score = ScoreOf(_tactical, shield, new BroadsideShotProfile(1, 10f, DamageType.Ice));

            Assert.That(score.IsValid, Is.True);
            Assert.That(score.Secondary, Is.EqualTo(ShieldHit / ShieldHp).Within(Tolerance));
            Assert.That(score.Primary, Is.EqualTo(3f * ShieldHit / ShieldHp).Within(Tolerance));
        }

        [Test]
        public void TryPick_WrongElementShieldOnly_FallsBackToTheBodyCharacter()
        {
            BroadsideSimTarget body = _sim.AddTarget(hp: 80f);
            IceShield();
            LowestHpBroadsideCharacterSO bodies = NewSO<LowestHpBroadsideCharacterSO>();
            _tactical.Fallback = bodies;

            bool picked = BroadsideTargetPicker.TryPick(_tactical, _sim.State.Targets,
                _sim.Context(new BroadsideShotProfile(1, 10f, DamageType.Fire)), out int id, out BroadsideCharacterSO used);

            Assert.That(picked, Is.True);
            Assert.That(id, Is.EqualTo(body.Id));
            Assert.That(used, Is.SameAs(bodies));
        }

        [Test]
        public void TryPick_RightElementShield_SatelliteCharacterKeepsIt()
        {
            _sim.AddTarget(hp: 80f);
            BroadsideSimTarget shield = IceShield();
            _tactical.Fallback = NewSO<LowestHpBroadsideCharacterSO>();

            BroadsideTargetPicker.TryPick(_tactical, _sim.State.Targets,
                _sim.Context(new BroadsideShotProfile(1, 10f, DamageType.Ice)), out int id, out BroadsideCharacterSO used);

            Assert.That(id, Is.EqualTo(shield.Id));
            Assert.That(used, Is.SameAs(_tactical));
        }

        [Test]
        public void TryPick_PartBelowThresholdAndNoFallback_ChainExhaustedFallsOnThePartFirst()
        {
            // Exhausted chain: the starting character's kind (Part) comes first, even if its score was invalid.
            _sim.AddTarget(hp: 80f, stableOrder: 0);
            BroadsideSimTarget part = Part(hp: 1000f, utility: 5f);
            LogAssert.Expect(LogType.Warning, new Regex("found no valid target"));

            BroadsideTargetPicker.TryPick(_tactical, _sim.State.Targets,
                _sim.Context(new BroadsideShotProfile(1, 10f, DamageType.Physical)), out int id, out BroadsideCharacterSO used);

            Assert.That(id, Is.EqualTo(part.Id));
            Assert.That(used, Is.Null);
        }

        // ---------------------------------------------------------------- Ranking between parts

        [Test]
        public void TryPickWith_EqualEffectiveness_HigherValueWins()
        {
            Part(hp: 100f, utility: 2f);
            BroadsideSimTarget best = Part(hp: 100f, utility: 6f);
            Part(hp: 100f, utility: 4f);

            BroadsideTargetPicker.TryPickWith(_tactical, _sim.State.Targets,
                _sim.Context(new BroadsideShotProfile(1, 50f, DamageType.Physical)), out int id);

            Assert.That(id, Is.EqualTo(best.Id));
        }

        [Test]
        public void TryPickWith_EqualPrimary_HigherEffectivenessWins()
        {
            Part(hp: 100f, utility: 4f, danger: 0f);                    // 4 × 0.5 = 2
            BroadsideSimTarget finishable = Part(hp: 50f, utility: 2f); // 2 × 1   = 2

            BroadsideTargetPicker.TryPickWith(_tactical, _sim.State.Targets,
                _sim.Context(new BroadsideShotProfile(1, 50f, DamageType.Physical)), out int id);

            Assert.That(id, Is.EqualTo(finishable.Id));
        }

        [Test]
        public void TryPickWith_HighValueButBarelyScratched_LosesToLowerValueFinishable()
        {
            Part(hp: 400f, utility: 6f);                                // 6 × 0.125 = 0.75
            BroadsideSimTarget finishable = Part(hp: 50f, utility: 1f); // 1 × 1     = 1

            BroadsideTargetPicker.TryPickWith(_tactical, _sim.State.Targets,
                _sim.Context(new BroadsideShotProfile(1, 50f, DamageType.Physical)), out int id);

            Assert.That(id, Is.EqualTo(finishable.Id));
        }

        [Test]
        public void TryPickWith_BodiesOnly_FindsNothing()
        {
            _sim.AddTarget(hp: 10f);

            bool picked = BroadsideTargetPicker.TryPickWith(_tactical, _sim.State.Targets,
                _sim.Context(new BroadsideShotProfile(1, 50f, DamageType.Physical)), out _);

            Assert.That(picked, Is.False);
        }
    }
}
