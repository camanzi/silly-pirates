using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Characters
{
    /// <summary>
    /// Spec (plan 1.3 + class doc): valid only on turn agents (TurnRank ≥ 0); Primary = −TurnRank, so the agent
    /// acting soonest wins. Meant for the net: it must work with a damageless profile.
    /// </summary>
    public class NextToActBroadsideCharacterSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-4f;
        private static readonly BroadsideShotProfile Net = new(1, 0f, DamageType.None);

        private BroadsideSimBuilder _sim;
        private NextToActBroadsideCharacterSO _character;

        [SetUp]
        public void SetUp()
        {
            _sim = new BroadsideSimBuilder();
            _character = NewSO<NextToActBroadsideCharacterSO>();
        }

        private BroadsideScore ScoreOf(BroadsideSimTarget target) =>
            _character.Score(new BroadsideTargetView(target), _sim.Context(Net));

        [TestCase(0, 0f)]
        [TestCase(3, -3f)]
        public void Score_TurnAgent_IsValidWithNegativeRank(int rank, float expectedPrimary)
        {
            BroadsideSimTarget target = _sim.AddTarget(hp: 10f, turnRank: rank);

            BroadsideScore score = ScoreOf(target);

            Assert.That(score.IsValid, Is.True);
            Assert.That(score.Primary, Is.EqualTo(expectedPrimary).Within(Tolerance));
        }

        [Test]
        public void Score_NotATurnAgent_IsInvalid()
        {
            BroadsideSimTarget target = _sim.AddTarget(hp: 10f, turnRank: -1);

            Assert.That(ScoreOf(target).IsValid, Is.False);
        }

        [Test]
        public void TryPickWith_SeveralAgents_PicksTheLowestRank()
        {
            _sim.AddTarget(hp: 10f, turnRank: 4);
            BroadsideSimTarget next = _sim.AddTarget(hp: 10f, turnRank: 1);
            _sim.AddTarget(hp: 10f, turnRank: -1);
            _sim.AddTarget(hp: 10f, turnRank: 2);

            BroadsideTargetPicker.TryPickWith(_character, _sim.State.Targets, _sim.Context(Net), out int id);

            Assert.That(id, Is.EqualTo(next.Id));
        }
    }
}
