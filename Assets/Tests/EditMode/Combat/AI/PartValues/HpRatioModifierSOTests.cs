using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Combat.AI.PartValues
{
    /// <summary>
    /// HpRatioModifierSO, the shared lerp. Spec (its XML doc): operand = Lerp(ValueAtZeroHp, ValueAtFullHp, ratio),
    /// always applied; defaults 1 → 1 (neutral for Multiply). Driven through PartHpRatioModifierSO, whose ratio is
    /// the part's (pinned separately in PartHpRatioModifierSOTests).
    /// </summary>
    public class HpRatioModifierSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-5f;
        private static readonly global::PartValues One = new(1f, 1f);

        private static PartValueContext PartAt(float hp, float maxHp) => new(hp, maxHp, 50f, 50f, EnemyRole.PartyMember);

        [TestCase(0f, 3f)]      // ratio 0 → ValueAtZeroHp
        [TestCase(100f, 1f)]    // ratio 1 → ValueAtFullHp
        [TestCase(50f, 2f)]     // halfway
        [TestCase(25f, 2.5f)]
        public void Apply_Multiply_OperandIsLerpFromZeroToFull(float partHp, float expected)
        {
            PartHpRatioModifierSO modifier = NewSO<PartHpRatioModifierSO>();
            modifier.ValueAtZeroHp = 3f;
            modifier.ValueAtFullHp = 1f;

            global::PartValues result = modifier.Apply(One, PartAt(partHp, 100f));

            Assert.That(result.Utility, Is.EqualTo(expected).Within(Tolerance));
            Assert.That(result.Danger, Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void Apply_AddMode_AddsTheLerpedOperand()
        {
            PartHpRatioModifierSO modifier = NewSO<PartHpRatioModifierSO>();
            modifier.Mode = PartValueModifierMode.Add;
            modifier.ValueAtZeroHp = 10f;
            modifier.ValueAtFullHp = 0f;

            global::PartValues result = modifier.Apply(One, PartAt(20f, 100f)); // Lerp(10, 0, 0.2) = 8

            Assert.That(result.Utility, Is.EqualTo(9f).Within(Tolerance));
        }

        [Test]
        public void Apply_Defaults_AreNeutral()
        {
            PartHpRatioModifierSO modifier = NewSO<PartHpRatioModifierSO>();
            var values = new global::PartValues(7f, 5f);

            global::PartValues result = modifier.Apply(values, PartAt(30f, 100f));

            Assert.That(result.Utility, Is.EqualTo(7f).Within(Tolerance));
            Assert.That(result.Danger, Is.EqualTo(5f).Within(Tolerance));
        }
    }
}
