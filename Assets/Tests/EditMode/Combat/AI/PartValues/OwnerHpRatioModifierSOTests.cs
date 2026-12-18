using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Combat.AI.PartValues
{
    /// <summary>OwnerHpRatioModifierSO reads the OWNER's HP ratio, never the part's.</summary>
    public class OwnerHpRatioModifierSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-5f;

        [Test]
        public void Apply_OwnerAtZeroPartAtFull_UsesValueAtZeroHp()
        {
            OwnerHpRatioModifierSO modifier = NewSO<OwnerHpRatioModifierSO>();
            modifier.ValueAtZeroHp = 0.25f;
            modifier.ValueAtFullHp = 1f;
            var context = new PartValueContext(100f, 100f, 0f, 100f, EnemyRole.PartyMember);

            global::PartValues result = modifier.Apply(new global::PartValues(8f, 8f), context);

            Assert.That(result.Utility, Is.EqualTo(2f).Within(Tolerance));
        }

        [Test]
        public void Apply_OwnerAtFullPartAtZero_UsesValueAtFullHp()
        {
            OwnerHpRatioModifierSO modifier = NewSO<OwnerHpRatioModifierSO>();
            modifier.ValueAtZeroHp = 0.25f;
            modifier.ValueAtFullHp = 1f;
            var context = new PartValueContext(0f, 100f, 100f, 100f, EnemyRole.PartyMember);

            global::PartValues result = modifier.Apply(new global::PartValues(8f, 8f), context);

            Assert.That(result.Utility, Is.EqualTo(8f).Within(Tolerance));
        }

        [Test]
        public void Apply_OwnerMaxHpUnknown_RatioIsZero()
        {
            OwnerHpRatioModifierSO modifier = NewSO<OwnerHpRatioModifierSO>();
            modifier.ValueAtZeroHp = 0.25f;
            modifier.ValueAtFullHp = 1f;
            var context = new PartValueContext(50f, 100f, 0f, 0f, EnemyRole.PartyMember); // ownerless part

            global::PartValues result = modifier.Apply(new global::PartValues(8f, 8f), context);

            Assert.That(result.Utility, Is.EqualTo(2f).Within(Tolerance));
        }
    }
}
