using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Characters
{
    /// <summary>
    /// Spec (plan 1.3 + class doc): valid only where the predicted damage is above 0; Primary = −CurrentHp
    /// (absolute HP at the start of the wave), Secondary = −MaxHp. Immune and absorbing targets, and every target
    /// for a damageless shot, are invalid. A resisted target still takes damage, so it stays valid.
    /// </summary>
    public class LowestHpBroadsideCharacterSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-4f;
        private static readonly BroadsideShotProfile IceCannon = new(1, 10f, DamageType.Ice);
        private static readonly BroadsideShotProfile Net = new(1, 0f, DamageType.None);

        private BroadsideSimBuilder _sim;
        private LowestHpBroadsideCharacterSO _character;

        [SetUp]
        public void SetUp()
        {
            _sim = new BroadsideSimBuilder();
            _character = NewSO<LowestHpBroadsideCharacterSO>();
        }

        private BroadsideScore ScoreOf(BroadsideSimTarget target, BroadsideShotProfile profile) =>
            _character.Score(new BroadsideTargetView(target), _sim.Context(profile));

        [Test]
        public void Score_DamageableTarget_IsValidWithNegativeHpThenNegativeMaxHp()
        {
            BroadsideSimTarget target = _sim.AddTarget(hp: 30f, maxHp: 120f);

            BroadsideScore score = ScoreOf(target, IceCannon);

            Assert.That(score.IsValid, Is.True);
            Assert.That(score.Primary, Is.EqualTo(-30f).Within(Tolerance));
            Assert.That(score.Secondary, Is.EqualTo(-120f).Within(Tolerance));
        }

        [Test]
        public void Score_ResistedTarget_StaysValid()
        {
            BroadsideSimTarget target = _sim.AddTarget(hp: 30f);
            target.Rules.Add(DamageRule.Multiply(DamageType.Ice, 0.5f));

            Assert.That(ScoreOf(target, IceCannon).IsValid, Is.True);
        }

        [TestCase(0f)]   // immune
        [TestCase(-1f)]  // absorbs
        public void Score_ShotWouldNotHurt_IsInvalid(float multiplier)
        {
            BroadsideSimTarget target = _sim.AddTarget(hp: 30f);
            target.Rules.Add(DamageRule.Multiply(DamageType.Ice, multiplier));

            Assert.That(ScoreOf(target, IceCannon).IsValid, Is.False);
        }

        [Test]
        public void Score_DamagelessShot_IsInvalid()
        {
            BroadsideSimTarget target = _sim.AddTarget(hp: 30f);

            Assert.That(ScoreOf(target, Net).IsValid, Is.False);
        }

        [Test]
        public void TryPickWith_SeveralTargets_PicksFewestAbsoluteHp()
        {
            _sim.AddTarget(hp: 50f, maxHp: 50f);
            BroadsideSimTarget weakest = _sim.AddTarget(hp: 20f, maxHp: 200f); // 10% but lowest absolute HP
            _sim.AddTarget(hp: 25f, maxHp: 25f);

            BroadsideTargetPicker.TryPickWith(_character, _sim.State.Targets, _sim.Context(IceCannon), out int id);

            Assert.That(id, Is.EqualTo(weakest.Id));
        }

        [Test]
        public void TryPickWith_EqualHp_LowerMaxHpWins()
        {
            _sim.AddTarget(hp: 20f, maxHp: 100f);
            BroadsideSimTarget smaller = _sim.AddTarget(hp: 20f, maxHp: 40f);

            BroadsideTargetPicker.TryPickWith(_character, _sim.State.Targets, _sim.Context(IceCannon), out int id);

            Assert.That(id, Is.EqualTo(smaller.Id));
        }

        [Test]
        public void TryPickWith_LowestHpIsImmune_SkipsIt()
        {
            BroadsideSimTarget immune = _sim.AddTarget(hp: 5f);
            immune.Rules.Add(DamageRule.Multiply(DamageType.Ice, 0f));
            BroadsideSimTarget other = _sim.AddTarget(hp: 60f);

            BroadsideTargetPicker.TryPickWith(_character, _sim.State.Targets, _sim.Context(IceCannon), out int id);

            Assert.That(id, Is.EqualTo(other.Id));
        }
    }
}
