using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Combat.AI.PartValues
{
    /// <summary>
    /// OwnerRoleMultiplierSO. Spec (its XML doc): Value is applied only when the owner has Role; otherwise the
    /// values pass through untouched, whatever the mode. Defaults: Boss, ×1.5.
    /// </summary>
    public class OwnerRoleMultiplierSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-5f;
        private static readonly global::PartValues Start = new(2f, 4f);

        private static PartValueContext OwnedBy(EnemyRole role) => new(10f, 10f, 10f, 10f, role);

        private OwnerRoleMultiplierSO NewModifier(EnemyRole role, float value, PartValueModifierMode mode)
        {
            OwnerRoleMultiplierSO modifier = NewSO<OwnerRoleMultiplierSO>();
            modifier.Role = role;
            modifier.Value = value;
            modifier.Mode = mode;
            return modifier;
        }

        [Test]
        public void Apply_OwnerHasTheRole_AppliesValue()
        {
            OwnerRoleMultiplierSO modifier = NewModifier(EnemyRole.Boss, 1.5f, PartValueModifierMode.Multiply);

            global::PartValues result = modifier.Apply(Start, OwnedBy(EnemyRole.Boss));

            Assert.That(result.Utility, Is.EqualTo(3f).Within(Tolerance));
            Assert.That(result.Danger, Is.EqualTo(6f).Within(Tolerance));
        }

        [TestCase(EnemyRole.PartyMember, PartValueModifierMode.Multiply)]
        [TestCase(EnemyRole.Healer, PartValueModifierMode.Multiply)]
        [TestCase(EnemyRole.PartyMember, PartValueModifierMode.Add)]
        public void Apply_OwnerHasAnotherRole_PassesThroughWhateverTheMode(EnemyRole ownerRole, PartValueModifierMode mode)
        {
            OwnerRoleMultiplierSO modifier = NewModifier(EnemyRole.Boss, 10f, mode);

            global::PartValues result = modifier.Apply(Start, OwnedBy(ownerRole));

            Assert.That(result.Utility, Is.EqualTo(2f).Within(Tolerance));
            Assert.That(result.Danger, Is.EqualTo(4f).Within(Tolerance));
        }

        [Test]
        public void Apply_AddModeOnMatchingRole_AddsValue()
        {
            OwnerRoleMultiplierSO modifier = NewModifier(EnemyRole.Healer, 1f, PartValueModifierMode.Add);

            global::PartValues result = modifier.Apply(Start, OwnedBy(EnemyRole.Healer));

            Assert.That(result.Utility, Is.EqualTo(3f).Within(Tolerance));
            Assert.That(result.Danger, Is.EqualTo(5f).Within(Tolerance));
        }

        [Test]
        public void Defaults_FreshInstance_AreBossTimesOnePointFive()
        {
            OwnerRoleMultiplierSO modifier = NewSO<OwnerRoleMultiplierSO>();

            Assert.That(modifier.Role, Is.EqualTo(EnemyRole.Boss));
            Assert.That(modifier.Value, Is.EqualTo(1.5f).Within(Tolerance));
        }
    }
}
