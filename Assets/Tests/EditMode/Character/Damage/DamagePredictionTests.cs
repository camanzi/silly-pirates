using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SillyPirates.Tests.EditMode.Character.Damage
{
    /// <summary>
    /// DamagePrediction is a pure replica of HealthController.TakeDamage + ApplyDamage/ApplyHeal. Spec (its XML
    /// doc): rules apply in sequence; ResistanceMultiplier = final/original when original > 0, else 1; ApplyToHp
    /// does nothing to a dead target, floors damage at 0, heals a negative amount up to MaxHp.
    ///
    /// The last block is the end-to-end parity: a real HealthController (no Awake: standalone max HP + Revive)
    /// with behaviors mounted through AddBehavior, hit through TakeDamage, against ApplyToHp(Predict(...)) over
    /// the rules the controller itself appends.
    /// </summary>
    public class DamagePredictionTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-4f;

        // ---------------------------------------------------------------- Predict

        [Test]
        public void Predict_NullRules_ReturnsAmountUnchangedAndNeutralMultiplier()
        {
            DamagePayload result = DamagePrediction.Predict(new DamagePayload(10f, DamageType.Fire), null);

            Assert.That(result.Amount, Is.EqualTo(10f).Within(Tolerance));
            Assert.That(result.ResistanceMultiplier, Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void Predict_RulesInSequence_MultiplyThenSetAmountEndsOnTheSetAmount()
        {
            var rules = new List<DamageRule> { DamageRule.Multiply(DamageType.Fire, 2f), DamageRule.SetAmount(DamageType.Fire, 7f) };

            DamagePayload result = DamagePrediction.Predict(new DamagePayload(10f, DamageType.Fire), rules);

            Assert.That(result.Amount, Is.EqualTo(7f).Within(Tolerance));
        }

        [Test]
        public void Predict_RulesInSequence_SetAmountThenMultiplyScalesTheSetAmount()
        {
            var rules = new List<DamageRule> { DamageRule.SetAmount(DamageType.Fire, 7f), DamageRule.Multiply(DamageType.Fire, 2f) };

            DamagePayload result = DamagePrediction.Predict(new DamagePayload(10f, DamageType.Fire), rules);

            Assert.That(result.Amount, Is.EqualTo(14f).Within(Tolerance));
        }

        [Test]
        public void Predict_ResistanceThenAbsorption_YieldsHalvedHeal()
        {
            var rules = new List<DamageRule> { DamageRule.Multiply(DamageType.Fire, 0.5f), DamageRule.Multiply(DamageType.Fire, -1f) };

            DamagePayload result = DamagePrediction.Predict(new DamagePayload(20f, DamageType.Fire), rules);

            Assert.That(result.Amount, Is.EqualTo(-10f).Within(Tolerance));
        }

        [TestCase(10f, 0.5f, 0.5f)]
        [TestCase(10f, 2f, 2f)]
        [TestCase(10f, -1f, -1f)]
        [TestCase(0f, 2f, 1f)]   // original 0: neutral
        [TestCase(-4f, 2f, 1f)]  // original negative: neutral
        public void Predict_ResistanceMultiplier_IsFinalOverOriginalOnlyForPositiveOriginal(float amount, float multiplier, float expected)
        {
            var rules = new List<DamageRule> { DamageRule.Multiply(DamageType.Ice, multiplier) };

            DamagePayload result = DamagePrediction.Predict(new DamagePayload(amount, DamageType.Ice), rules);

            Assert.That(result.ResistanceMultiplier, Is.EqualTo(expected).Within(Tolerance));
        }

        // ---------------------------------------------------------------- ApplyToHp

        [TestCase(50f, 100f, 20f, 30f)]    // plain damage
        [TestCase(10f, 100f, 20f, 0f)]     // floors at 0
        [TestCase(50f, 100f, 0f, 50f)]     // zero hit
        [TestCase(50f, 100f, -20f, 70f)]   // negative = heal
        [TestCase(90f, 100f, -20f, 100f)]  // heal capped at MaxHp
        [TestCase(0f, 100f, -20f, 0f)]     // dead: no heal
        [TestCase(0f, 100f, 20f, 0f)]      // dead: no damage
        [TestCase(-5f, 100f, 20f, -5f)]    // already below zero: untouched
        public void ApplyToHp_Table_MatchesApplyDamageAndApplyHeal(float hp, float maxHp, float amount, float expected)
        {
            float result = DamagePrediction.ApplyToHp(hp, maxHp, amount);

            Assert.That(result, Is.EqualTo(expected).Within(Tolerance));
        }

        // ---------------------------------------------------------------- End-to-end parity with HealthController

        private HealthController NewHealth(float maxHp, float startHp)
        {
            HealthController health = NewInactiveGameObject("health").AddComponent<HealthController>();
            var so = new SerializedObject(health);
            so.FindProperty("_standaloneMaxHp").floatValue = maxHp;
            so.ApplyModifiedPropertiesWithoutUndo();
            health.Revive(startHp);
            Assert.That(health.CurrentHp, Is.EqualTo(startHp).Within(Tolerance), "Precondition: start HP");
            return health;
        }

        private T NewElementBehavior<T>(string field, DamageType element) where T : HealthBehaviorSO
        {
            T behavior = NewSO<T>();
            var so = new SerializedObject(behavior);
            SerializedProperty prop = so.FindProperty(field);
            Assert.That(prop, Is.Not.Null, $"{typeof(T).Name}.{field} not found: was it renamed?");
            prop.enumValueIndex = (int)element;
            so.ApplyModifiedPropertiesWithoutUndo();
            return behavior;
        }

        private static float PredictHp(HealthController health, DamagePayload payload)
        {
            var rules = new List<DamageRule>();
            health.AppendDamageRules(rules);
            float amount = DamagePrediction.Predict(payload, rules).Amount;
            return DamagePrediction.ApplyToHp(health.CurrentHp, health.MaxHp, amount);
        }

        [TestCase(DamageType.Fire, 20f)]
        [TestCase(DamageType.Ice, 20f)]
        [TestCase(DamageType.Physical, 80f)]
        [TestCase(DamageType.None, 5f)]
        public void HealthControllerParity_ResistanceThenAbsorptionOnFire_PredictedHpEqualsLiveHp(DamageType element, float amount)
        {
            HealthController health = NewHealth(maxHp: 100f, startHp: 50f);
            health.AddBehavior(NewElementBehavior<ResistanceBehaviorSO>("_resistantTo", DamageType.Fire));
            health.AddBehavior(NewElementBehavior<AbsorptionBehaviorSO>("_absorbs", DamageType.Fire));
            var payload = new DamagePayload(amount, element);

            float predicted = PredictHp(health, payload);
            health.TakeDamage(payload);

            Assert.That(predicted, Is.EqualTo(health.CurrentHp).Within(Tolerance));
        }

        [Test]
        public void HealthControllerParity_ResistanceThenAbsorptionOnFire_FireHitHealsHalf()
        {
            HealthController health = NewHealth(maxHp: 100f, startHp: 50f);
            health.AddBehavior(NewElementBehavior<ResistanceBehaviorSO>("_resistantTo", DamageType.Fire));
            health.AddBehavior(NewElementBehavior<AbsorptionBehaviorSO>("_absorbs", DamageType.Fire));

            health.TakeDamage(new DamagePayload(20f, DamageType.Fire));

            Assert.That(health.CurrentHp, Is.EqualTo(60f).Within(Tolerance));
        }

        [TestCase(DamageType.Lightning, 30f)]
        [TestCase(DamageType.Physical, 30f)]
        public void HealthControllerParity_VulnerabilityAndImmunity_PredictedHpEqualsLiveHp(DamageType element, float amount)
        {
            HealthController health = NewHealth(maxHp: 100f, startHp: 100f);
            health.AddBehavior(NewElementBehavior<VulnerabilityBehaviorSO>("_vulnerableTo", DamageType.Lightning));
            health.AddBehavior(NewElementBehavior<ImmunityBehaviorSO>("_immuneTo", DamageType.Physical));
            var payload = new DamagePayload(amount, element);

            float predicted = PredictHp(health, payload);
            health.TakeDamage(payload);

            Assert.That(predicted, Is.EqualTo(health.CurrentHp).Within(Tolerance));
        }

        [Test]
        public void HealthControllerParity_AbsorptionAtFullHp_HealIsCappedOnBothSides()
        {
            HealthController health = NewHealth(maxHp: 100f, startHp: 100f);
            health.AddBehavior(NewElementBehavior<AbsorptionBehaviorSO>("_absorbs", DamageType.Ice));
            var payload = new DamagePayload(40f, DamageType.Ice);

            float predicted = PredictHp(health, payload);
            health.TakeDamage(payload);

            Assert.That(predicted, Is.EqualTo(100f).Within(Tolerance), "predicted");
            Assert.That(health.CurrentHp, Is.EqualTo(100f).Within(Tolerance), "live");
        }
    }
}
