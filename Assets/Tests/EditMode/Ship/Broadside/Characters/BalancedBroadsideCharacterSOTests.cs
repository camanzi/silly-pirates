using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Characters
{
    /// <summary>
    /// Balanced: value = UtilityWeight × Utility + DangerWeight × Danger (class doc), then × effectiveness like every
    /// satellite. Default weights 1 / 1.
    /// </summary>
    public class BalancedBroadsideCharacterSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-4f;
        private static readonly BroadsideShotProfile Finisher = new(1, 100f, DamageType.Physical);

        private BroadsideSimBuilder _sim;
        private BalancedBroadsideCharacterSO _balanced;
        private BroadsideSimTarget _useful;
        private BroadsideSimTarget _dangerous;

        [SetUp]
        public void SetUp()
        {
            _sim = new BroadsideSimBuilder();
            _balanced = NewSO<BalancedBroadsideCharacterSO>();
            _useful = _sim.AddPart(null, hp: 10f);
            _useful.Utility = 5f;
            _useful.Danger = 1f;
            _dangerous = _sim.AddPart(null, hp: 10f);
            _dangerous.Utility = 1f;
            _dangerous.Danger = 4f;
        }

        [Test]
        public void Weights_FreshInstance_AreOneAndOne()
        {
            Assert.That(_balanced.UtilityWeight, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(_balanced.DangerWeight, Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void Score_Weights_PrimaryIsTheWeightedSum()
        {
            _balanced.UtilityWeight = 2f;
            _balanced.DangerWeight = 3f;

            BroadsideScore score = _balanced.Score(new BroadsideTargetView(_useful), _sim.Context(Finisher));

            Assert.That(score.Primary, Is.EqualTo(2f * 5f + 3f * 1f).Within(Tolerance));
        }

        [Test]
        public void Score_PartialEffectiveness_ScalesTheWeightedSum()
        {
            BroadsideSimTarget part = _sim.AddPart(null, hp: 100f);
            part.Utility = 2f;
            part.Danger = 2f;

            BroadsideScore score = _balanced.Score(new BroadsideTargetView(part),
                _sim.Context(new BroadsideShotProfile(1, 25f, DamageType.Physical)));

            Assert.That(score.Primary, Is.EqualTo(4f * 0.25f).Within(Tolerance));
            Assert.That(score.Secondary, Is.EqualTo(0.25f).Within(Tolerance));
        }

        [Test]
        public void TryPickWith_DefaultWeights_HighestSumWins()
        {
            // useful: 5 + 1 = 6, dangerous: 1 + 4 = 5.
            BroadsideTargetPicker.TryPickWith(_balanced, _sim.State.Targets, _sim.Context(Finisher), out int id);

            Assert.That(id, Is.EqualTo(_useful.Id));
        }

        [Test]
        public void TryPickWith_DangerWeighsMore_FlipsTheChoice()
        {
            // useful: 5 + 2×1 = 7, dangerous: 1 + 2×4 = 9.
            _balanced.DangerWeight = 2f;

            BroadsideTargetPicker.TryPickWith(_balanced, _sim.State.Targets, _sim.Context(Finisher), out int id);

            Assert.That(id, Is.EqualTo(_dangerous.Id));
        }

        [Test]
        public void TryPickWith_UtilityWeightZero_BehavesLikeDefensive()
        {
            _balanced.UtilityWeight = 0f;

            BroadsideTargetPicker.TryPickWith(_balanced, _sim.State.Targets, _sim.Context(Finisher), out int id);

            Assert.That(id, Is.EqualTo(_dangerous.Id));
        }
    }
}
