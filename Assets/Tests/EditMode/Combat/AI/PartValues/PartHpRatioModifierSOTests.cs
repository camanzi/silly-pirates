using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Combat.AI.PartValues
{
    /// <summary>PartHpRatioModifierSO reads the PART's HP ratio, never the owner's.</summary>
    public class PartHpRatioModifierSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-5f;

        [Test]
        public void Apply_PartAtZeroOwnerAtFull_UsesValueAtZeroHp()
        {
            PartHpRatioModifierSO modifier = NewSO<PartHpRatioModifierSO>();
            modifier.ValueAtZeroHp = 4f;
            modifier.ValueAtFullHp = 1f;
            var context = new PartValueContext(0f, 100f, 100f, 100f, EnemyRole.PartyMember);

            global::PartValues result = modifier.Apply(new global::PartValues(1f, 1f), context);

            Assert.That(result.Utility, Is.EqualTo(4f).Within(Tolerance));
        }

        [Test]
        public void Apply_PartAtFullOwnerAtZero_UsesValueAtFullHp()
        {
            PartHpRatioModifierSO modifier = NewSO<PartHpRatioModifierSO>();
            modifier.ValueAtZeroHp = 4f;
            modifier.ValueAtFullHp = 1f;
            var context = new PartValueContext(100f, 100f, 0f, 100f, EnemyRole.PartyMember);

            global::PartValues result = modifier.Apply(new global::PartValues(1f, 1f), context);

            Assert.That(result.Utility, Is.EqualTo(1f).Within(Tolerance));
        }
    }
}
