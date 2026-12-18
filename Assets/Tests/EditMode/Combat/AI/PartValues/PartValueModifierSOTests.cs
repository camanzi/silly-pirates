using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Combat.AI.PartValues
{
    /// <summary>
    /// PartValueModifierSO.Apply, the shared Mode × Affects logic. Spec (its XML doc and the enums): Add adds the
    /// operand, Multiply multiplies by it; Affects picks Utility, Danger or Both; a modifier whose operand does not
    /// apply returns the values untouched whatever the mode. Defaults: Multiply, Both.
    ///
    /// The abstract class is driven through OwnerRoleMultiplierSO with a matching role, so the operand is simply
    /// its Value; the role gate itself is pinned in OwnerRoleMultiplierSOTests.
    /// </summary>
    public class PartValueModifierSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-5f;
        private static readonly PartValueContext BossContext = new(10f, 10f, 10f, 10f, EnemyRole.Boss);
        private static readonly global::PartValues Start = new(2f, 3f);

        private OwnerRoleMultiplierSO NewModifier(PartValueModifierMode mode, PartValueChannel affects, float operand)
        {
            OwnerRoleMultiplierSO modifier = NewSO<OwnerRoleMultiplierSO>();
            modifier.Role = EnemyRole.Boss;
            modifier.Value = operand;
            modifier.Mode = mode;
            modifier.Affects = affects;
            return modifier;
        }

        [TestCase(PartValueModifierMode.Multiply, PartValueChannel.Both, 8f, 12f)]
        [TestCase(PartValueModifierMode.Multiply, PartValueChannel.Utility, 8f, 3f)]
        [TestCase(PartValueModifierMode.Multiply, PartValueChannel.Danger, 2f, 12f)]
        [TestCase(PartValueModifierMode.Add, PartValueChannel.Both, 6f, 7f)]
        [TestCase(PartValueModifierMode.Add, PartValueChannel.Utility, 6f, 3f)]
        [TestCase(PartValueModifierMode.Add, PartValueChannel.Danger, 2f, 7f)]
        public void Apply_ModeAndChannel_ChangesOnlyTheSelectedValues(PartValueModifierMode mode, PartValueChannel affects,
                                                                     float expectedUtility, float expectedDanger)
        {
            OwnerRoleMultiplierSO modifier = NewModifier(mode, affects, operand: 4f);

            global::PartValues result = modifier.Apply(Start, BossContext);

            Assert.That(result.Utility, Is.EqualTo(expectedUtility).Within(Tolerance));
            Assert.That(result.Danger, Is.EqualTo(expectedDanger).Within(Tolerance));
        }

        [Test]
        public void Apply_NegativeOperand_IsNotClamped()
        {
            OwnerRoleMultiplierSO modifier = NewModifier(PartValueModifierMode.Add, PartValueChannel.Both, operand: -5f);

            global::PartValues result = modifier.Apply(Start, BossContext);

            Assert.That(result.Utility, Is.EqualTo(-3f).Within(Tolerance));
            Assert.That(result.Danger, Is.EqualTo(-2f).Within(Tolerance));
        }

        [Test]
        public void Defaults_FreshInstance_AreMultiplyOnBoth()
        {
            OwnerRoleMultiplierSO modifier = NewSO<OwnerRoleMultiplierSO>();

            Assert.That(modifier.Mode, Is.EqualTo(PartValueModifierMode.Multiply));
            Assert.That(modifier.Affects, Is.EqualTo(PartValueChannel.Both));
        }
    }
}
