using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Characters
{
    /// <summary>Defensive: the value is the part's Danger, never its Utility (class doc).</summary>
    public class DefensiveBroadsideCharacterSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-4f;
        private static readonly BroadsideShotProfile Finisher = new(1, 100f, DamageType.Physical);

        [Test]
        public void Score_FullEffectiveness_PrimaryIsDanger()
        {
            var sim = new BroadsideSimBuilder();
            BroadsideSimTarget part = sim.AddPart(null, hp: 10f);
            part.Utility = 3f;
            part.Danger = 7f;

            BroadsideScore score = NewSO<DefensiveBroadsideCharacterSO>().Score(new BroadsideTargetView(part), sim.Context(Finisher));

            Assert.That(score.Primary, Is.EqualTo(7f).Within(Tolerance));
        }

        [Test]
        public void TryPickWith_UsefulVersusDangerous_PicksTheDangerousPart()
        {
            var sim = new BroadsideSimBuilder();
            BroadsideSimTarget useful = sim.AddPart(null, hp: 10f);
            useful.Utility = 5f;
            useful.Danger = 1f;
            BroadsideSimTarget dangerous = sim.AddPart(null, hp: 10f);
            dangerous.Utility = 1f;
            dangerous.Danger = 5f;

            BroadsideTargetPicker.TryPickWith(NewSO<DefensiveBroadsideCharacterSO>(), sim.State.Targets, sim.Context(Finisher), out int id);

            Assert.That(id, Is.EqualTo(dangerous.Id));
        }
    }
}
