using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Characters
{
    /// <summary>
    /// Spec (plan 1.3 + class doc): the terminal fallback, always valid with (0, 0) — even on targets the shot
    /// cannot hurt — so the picker's StableOrder decides.
    /// </summary>
    public class AnyTargetBroadsideCharacterSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-4f;
        private static readonly BroadsideShotProfile Cannon = new(1, 10f, DamageType.Fire);

        private BroadsideSimBuilder _sim;
        private AnyTargetBroadsideCharacterSO _character;

        [SetUp]
        public void SetUp()
        {
            _sim = new BroadsideSimBuilder();
            _character = NewSO<AnyTargetBroadsideCharacterSO>();
        }

        [Test]
        public void Score_ImmuneTarget_IsStillValidWithZeroScores()
        {
            BroadsideSimTarget target = _sim.AddTarget(hp: 10f);
            target.Rules.Add(DamageRule.Multiply(DamageType.Fire, 0f));

            BroadsideScore score = _character.Score(new BroadsideTargetView(target), _sim.Context(Cannon));

            Assert.That(score.IsValid, Is.True);
            Assert.That(score.Primary, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(score.Secondary, Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void TryPickWith_SeveralTargets_LowestStableOrderWins()
        {
            _sim.AddTarget(hp: 10f, stableOrder: 2);
            BroadsideSimTarget first = _sim.AddTarget(hp: 99f, stableOrder: 0);
            _sim.AddTarget(hp: 1f, stableOrder: 1);

            BroadsideTargetPicker.TryPickWith(_character, _sim.State.Targets, _sim.Context(Cannon), out int id);

            Assert.That(id, Is.EqualTo(first.Id));
        }
    }
}
