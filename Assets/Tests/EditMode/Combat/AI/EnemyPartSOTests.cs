using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Combat.AI
{
    /// <summary>
    /// EnemyPartSO.Evaluate. Spec (its XML doc + plan "Dati delle parti"): starts from BaseUtility/BaseDanger, runs
    /// the modifiers in list order (Add and Multiply do not commute, so the order is observable), skips null
    /// entries, does not clamp.
    /// </summary>
    public class EnemyPartSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-5f;
        private static readonly PartValueContext BossOwned = new(50f, 100f, 100f, 100f, EnemyRole.Boss);

        private EnemyPartSO NewPart(float utility, float danger)
        {
            EnemyPartSO part = NewSO<EnemyPartSO>();
            part.BaseUtility = utility;
            part.BaseDanger = danger;
            return part;
        }

        /// <summary>A modifier whose operand always applies here (the context owner is a Boss).</summary>
        private OwnerRoleMultiplierSO Op(PartValueModifierMode mode, float value, PartValueChannel affects = PartValueChannel.Both)
        {
            OwnerRoleMultiplierSO modifier = NewSO<OwnerRoleMultiplierSO>();
            modifier.Role = EnemyRole.Boss;
            modifier.Value = value;
            modifier.Mode = mode;
            modifier.Affects = affects;
            return modifier;
        }

        [Test]
        public void Evaluate_NoModifiers_ReturnsTheBaseValues()
        {
            EnemyPartSO part = NewPart(3f, 1f);

            global::PartValues values = part.Evaluate(BossOwned);

            Assert.That(values.Utility, Is.EqualTo(3f).Within(Tolerance));
            Assert.That(values.Danger, Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void Evaluate_AddThenMultiply_AppliesInListOrder()
        {
            EnemyPartSO part = NewPart(1f, 1f);
            part.Modifiers.Add(Op(PartValueModifierMode.Add, 2f));
            part.Modifiers.Add(Op(PartValueModifierMode.Multiply, 3f));

            global::PartValues values = part.Evaluate(BossOwned);

            Assert.That(values.Utility, Is.EqualTo(9f).Within(Tolerance)); // (1 + 2) × 3
        }

        [Test]
        public void Evaluate_MultiplyThenAdd_AppliesInListOrder()
        {
            EnemyPartSO part = NewPart(1f, 1f);
            part.Modifiers.Add(Op(PartValueModifierMode.Multiply, 3f));
            part.Modifiers.Add(Op(PartValueModifierMode.Add, 2f));

            global::PartValues values = part.Evaluate(BossOwned);

            Assert.That(values.Utility, Is.EqualTo(5f).Within(Tolerance)); // 1 × 3 + 2
        }

        [Test]
        public void Evaluate_NullModifierInTheList_IsSkipped()
        {
            EnemyPartSO part = NewPart(2f, 2f);
            part.Modifiers.Add(null);
            part.Modifiers.Add(Op(PartValueModifierMode.Multiply, 2f));

            global::PartValues values = part.Evaluate(BossOwned);

            Assert.That(values.Utility, Is.EqualTo(4f).Within(Tolerance));
            Assert.That(values.Danger, Is.EqualTo(4f).Within(Tolerance));
        }

        [Test]
        public void Evaluate_ChannelSpecificModifiers_ChangeTheirOwnValueOnly()
        {
            EnemyPartSO part = NewPart(3f, 3f);
            part.Modifiers.Add(Op(PartValueModifierMode.Multiply, 2f, PartValueChannel.Utility));
            part.Modifiers.Add(Op(PartValueModifierMode.Add, -1f, PartValueChannel.Danger));

            global::PartValues values = part.Evaluate(BossOwned);

            Assert.That(values.Utility, Is.EqualTo(6f).Within(Tolerance));
            Assert.That(values.Danger, Is.EqualTo(2f).Within(Tolerance));
        }

        [Test]
        public void Evaluate_ModifierOfAnotherRole_IsSkippedInTheChain()
        {
            EnemyPartSO part = NewPart(3f, 1f);
            OwnerRoleMultiplierSO healerOnly = Op(PartValueModifierMode.Multiply, 10f);
            healerOnly.Role = EnemyRole.Healer;
            part.Modifiers.Add(healerOnly);
            part.Modifiers.Add(Op(PartValueModifierMode.Add, 1f));

            global::PartValues values = part.Evaluate(BossOwned);

            Assert.That(values.Utility, Is.EqualTo(4f).Within(Tolerance));
            Assert.That(values.Danger, Is.EqualTo(2f).Within(Tolerance));
        }

        [Test]
        public void Evaluate_HpRatioModifier_ReadsTheContext()
        {
            EnemyPartSO part = NewPart(10f, 10f);
            PartHpRatioModifierSO byPartHp = NewSO<PartHpRatioModifierSO>();
            byPartHp.ValueAtZeroHp = 3f;
            byPartHp.ValueAtFullHp = 1f;
            part.Modifiers.Add(byPartHp);

            global::PartValues values = part.Evaluate(BossOwned); // part at 50% → ×2

            Assert.That(values.Utility, Is.EqualTo(20f).Within(Tolerance));
        }

        [Test]
        public void Evaluate_ResultBelowZero_IsNotClamped()
        {
            EnemyPartSO part = NewPart(1f, 1f);
            part.Modifiers.Add(Op(PartValueModifierMode.Add, -4f));

            global::PartValues values = part.Evaluate(BossOwned);

            Assert.That(values.Utility, Is.EqualTo(-3f).Within(Tolerance));
        }
    }
}
