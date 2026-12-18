using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Characters
{
    /// <summary>
    /// Spec (plan 1.3 + class doc): valid only where the predicted multiplier is above 1; Primary = multiplier,
    /// Secondary = −CurrentHp. Neutral, resisted, immune and absorbing targets are invalid (left to the
    /// fallback), and so is every target for a damageless shot (multiplier 1 by definition).
    /// </summary>
    public class ElementalWeaknessBroadsideCharacterSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-4f;
        private static readonly BroadsideShotProfile FireCannon = new(1, 10f, DamageType.Fire);
        private static readonly BroadsideShotProfile Net = new(1, 0f, DamageType.None);

        private BroadsideSimBuilder _sim;
        private ElementalWeaknessBroadsideCharacterSO _character;

        [SetUp]
        public void SetUp()
        {
            _sim = new BroadsideSimBuilder();
            _character = NewSO<ElementalWeaknessBroadsideCharacterSO>();
        }

        private BroadsideScore ScoreOf(BroadsideSimTarget target, BroadsideShotProfile profile) =>
            _character.Score(new BroadsideTargetView(target), _sim.Context(profile));

        [Test]
        public void Score_VulnerableToTheShotElement_IsValidWithMultiplierAndNegativeHp()
        {
            BroadsideSimTarget target = _sim.AddTarget(hp: 40f, maxHp: 100f);
            target.Rules.Add(DamageRule.Multiply(DamageType.Fire, 2f));

            BroadsideScore score = ScoreOf(target, FireCannon);

            Assert.That(score.IsValid, Is.True);
            Assert.That(score.Primary, Is.EqualTo(2f).Within(Tolerance));
            Assert.That(score.Secondary, Is.EqualTo(-40f).Within(Tolerance));
        }

        [TestCase(1f)]     // neutral (rule present but x1)
        [TestCase(0.5f)]   // resisted
        [TestCase(0f)]     // immune
        [TestCase(-1f)]    // absorbs
        public void Score_MultiplierNotAboveOne_IsInvalid(float multiplier)
        {
            BroadsideSimTarget target = _sim.AddTarget(hp: 40f);
            target.Rules.Add(DamageRule.Multiply(DamageType.Fire, multiplier));

            Assert.That(ScoreOf(target, FireCannon).IsValid, Is.False);
        }

        [Test]
        public void Score_NoRules_IsInvalid()
        {
            BroadsideSimTarget target = _sim.AddTarget(hp: 40f);

            Assert.That(ScoreOf(target, FireCannon).IsValid, Is.False);
        }

        [Test]
        public void Score_WeaknessToAnotherElement_IsInvalid()
        {
            BroadsideSimTarget target = _sim.AddTarget(hp: 40f);
            target.Rules.Add(DamageRule.Multiply(DamageType.Ice, 2f));

            Assert.That(ScoreOf(target, FireCannon).IsValid, Is.False);
        }

        [Test]
        public void Score_DamagelessShot_IsInvalidEvenOnAVulnerableTarget()
        {
            BroadsideSimTarget target = _sim.AddTarget(hp: 40f);
            target.Rules.Add(DamageRule.Multiply(DamageType.None, 2f));

            Assert.That(ScoreOf(target, Net).IsValid, Is.False);
        }

        [Test]
        public void TryPickWith_TwoWeakTargets_HigherMultiplierWinsOverLowerHp()
        {
            BroadsideSimTarget weak = _sim.AddTarget(hp: 5f);
            weak.Rules.Add(DamageRule.Multiply(DamageType.Fire, 1.5f));
            BroadsideSimTarget weaker = _sim.AddTarget(hp: 90f);
            weaker.Rules.Add(DamageRule.Multiply(DamageType.Fire, 2f));

            BroadsideTargetPicker.TryPickWith(_character, _sim.State.Targets, _sim.Context(FireCannon), out int id);

            Assert.That(id, Is.EqualTo(weaker.Id));
        }

        [Test]
        public void TryPickWith_EqualMultiplier_LowerHpWins()
        {
            BroadsideSimTarget healthy = _sim.AddTarget(hp: 90f);
            healthy.Rules.Add(DamageRule.Multiply(DamageType.Fire, 2f));
            BroadsideSimTarget wounded = _sim.AddTarget(hp: 20f);
            wounded.Rules.Add(DamageRule.Multiply(DamageType.Fire, 2f));

            BroadsideTargetPicker.TryPickWith(_character, _sim.State.Targets, _sim.Context(FireCannon), out int id);

            Assert.That(id, Is.EqualTo(wounded.Id));
        }
    }
}
