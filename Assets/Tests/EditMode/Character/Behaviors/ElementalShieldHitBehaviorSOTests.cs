using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;

namespace SillyPirates.Tests.EditMode.Character.Behaviors
{
    /// <summary>
    /// The elemental shield's damage rule. Spec: a hit of the active element is worth Ceil(MaxHp / max(1, hitsToBreak))
    /// (Ceil so that hitsToBreak hits always reach MaxHp); other elements pass through; without a bound shield
    /// the behavior does nothing and appends no rule; prediction must equal the live hit.
    ///
    /// Rig: a real ElementalShieldController (+ its required HealthController) on an inactive GameObject. Its
    /// Awake/Start never run in EditMode, so ActiveElement stays at its initial None and _hitsToBreak at its
    /// field default (3). The first block walks the active-element branch with None as the active element;
    /// the last block pins a real element through the internal ActiveElement setter.
    /// </summary>
    public class ElementalShieldHitBehaviorSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-4f;

        // ---------------------------------------------------------------- ComputeHitAmount

        [TestCase(300f, 3, 100f)]
        [TestCase(100f, 3, 34f)]   // 33.33 → Ceil
        [TestCase(100f, 1, 100f)]
        [TestCase(100f, 0, 100f)]  // Max(1, 0)
        [TestCase(100f, -2, 100f)] // Max(1, -2)
        [TestCase(10f, 4, 3f)]     // 2.5 → Ceil
        public void ComputeHitAmount_Table_IsCeilOfMaxHpOverHits(float maxHp, int hitsToBreak, float expected)
        {
            float result = ElementalShieldHitBehaviorSO.ComputeHitAmount(maxHp, hitsToBreak);

            Assert.That(result, Is.EqualTo(expected).Within(Tolerance));
        }

        [TestCase(100f, 3)]
        [TestCase(101f, 3)]
        [TestCase(7f, 4)]
        public void ComputeHitAmount_HitsToBreakHits_AlwaysReachMaxHp(float maxHp, int hitsToBreak)
        {
            float hit = ElementalShieldHitBehaviorSO.ComputeHitAmount(maxHp, hitsToBreak);

            Assert.That(hit * hitsToBreak, Is.GreaterThanOrEqualTo(maxHp));
        }

        // ---------------------------------------------------------------- Without a shield

        [Test]
        public void ModifyIncomingDamage_NotEquipped_ReturnsPayloadUnchanged()
        {
            ElementalShieldHitBehaviorSO behavior = NewSO<ElementalShieldHitBehaviorSO>();

            DamagePayload result = behavior.ModifyIncomingDamage(new DamagePayload(12f, DamageType.Fire));

            Assert.That(result.Amount, Is.EqualTo(12f).Within(Tolerance));
        }

        [Test]
        public void AppendDamageRules_NotEquipped_AppendsNothing()
        {
            ElementalShieldHitBehaviorSO behavior = NewSO<ElementalShieldHitBehaviorSO>();
            var rules = new List<DamageRule>();

            behavior.AppendDamageRules(rules, null);

            Assert.That(rules, Is.Empty);
        }

        // ---------------------------------------------------------------- With a shield

        private (ElementalShieldHitBehaviorSO behavior, HealthController health) NewEquipped(float maxHp)
        {
            ElementalShieldController shield = NewInactiveGameObject("shield").AddComponent<ElementalShieldController>();
            HealthController health = shield.GetComponent<HealthController>();
            Assert.That(health, Is.Not.Null, "RequireComponent should have added the HealthController");

            var so = new SerializedObject(health);
            so.FindProperty("_standaloneMaxHp").floatValue = maxHp;
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(shield.ActiveElement, Is.EqualTo(DamageType.None), "Precondition: Start never ran");
            Assert.That(shield.HitsToBreak, Is.EqualTo(3), "Precondition: field default");

            ElementalShieldHitBehaviorSO behavior = NewSO<ElementalShieldHitBehaviorSO>();
            behavior.OnEquip(health);
            return (behavior, health);
        }

        [Test]
        public void ModifyIncomingDamage_ActiveElementHit_IsWorthCeilOfMaxHpOverHitsToBreak()
        {
            (ElementalShieldHitBehaviorSO behavior, _) = NewEquipped(maxHp: 100f);

            DamagePayload result = behavior.ModifyIncomingDamage(new DamagePayload(1f, DamageType.None));

            Assert.That(result.Amount, Is.EqualTo(34f).Within(Tolerance));
        }

        [Test]
        public void AppendDamageRules_Equipped_AddsOneSetAmountRuleTaggedWithItsInstanceId()
        {
            (ElementalShieldHitBehaviorSO behavior, HealthController health) = NewEquipped(maxHp: 100f);
            var rules = new List<DamageRule>();

            behavior.AppendDamageRules(rules, health);

            Assert.That(rules, Has.Count.EqualTo(1));
            Assert.That(rules[0].Kind, Is.EqualTo(DamageRuleKind.SetAmount));
            Assert.That(rules[0].Value, Is.EqualTo(34f).Within(Tolerance));
            Assert.That(rules[0].SourceId, Is.EqualTo(behavior.GetInstanceID()));
        }

        [TestCase(DamageType.None)]
        [TestCase(DamageType.Physical)]
        [TestCase(DamageType.Fire)]
        [TestCase(DamageType.Ice)]
        [TestCase(DamageType.Lightning)]
        public void Parity_EveryIncomingElement_PredictEqualsModifyIncomingDamage(DamageType incoming)
        {
            (ElementalShieldHitBehaviorSO behavior, HealthController health) = NewEquipped(maxHp: 100f);
            var payload = new DamagePayload(12f, incoming);
            var rules = new List<DamageRule>();
            behavior.AppendDamageRules(rules, health);

            float predicted = DamagePrediction.Predict(payload, rules).Amount;
            float live = behavior.ModifyIncomingDamage(payload).Amount;

            Assert.That(predicted, Is.EqualTo(live).Within(Tolerance));
        }

        // ---------------------------------------------------------------- With an active element pinned

        // Ceil(100 / 3) = 34, from the spec of ComputeHitAmount (hitsToBreak stays at its field default 3).
        private const float ActiveHitOn100 = 34f;
        private const float IncomingAmount = 12f;

        private (ElementalShieldHitBehaviorSO behavior, HealthController health) NewEquippedWithActive(DamageType active)
        {
            (ElementalShieldHitBehaviorSO behavior, HealthController health) = NewEquipped(maxHp: 100f);
            health.GetComponent<ElementalShieldController>().ActiveElement = active;
            return (behavior, health);
        }

        [Test]
        public void AppendDamageRules_ActiveElement_AddsOneSetAmountRuleForThatElementOnly(
            [Values(DamageType.Physical, DamageType.Fire, DamageType.Ice, DamageType.Lightning)] DamageType active)
        {
            (ElementalShieldHitBehaviorSO behavior, HealthController health) = NewEquippedWithActive(active);
            var rules = new List<DamageRule>();

            behavior.AppendDamageRules(rules, health);

            Assert.That(rules, Has.Count.EqualTo(1));
            Assert.That(rules[0].Kind, Is.EqualTo(DamageRuleKind.SetAmount));
            Assert.That(rules[0].Element, Is.EqualTo(active));
            Assert.That(rules[0].Value, Is.EqualTo(ActiveHitOn100).Within(Tolerance));
        }

        [Test]
        public void ModifyIncomingDamage_ActiveElement_MatchingIsFixedAmountOtherwiseUnchanged(
            [Values(DamageType.Physical, DamageType.Fire, DamageType.Ice, DamageType.Lightning)] DamageType active,
            [Values] DamageType incoming)
        {
            (ElementalShieldHitBehaviorSO behavior, _) = NewEquippedWithActive(active);
            float expected = incoming == active ? ActiveHitOn100 : IncomingAmount;

            DamagePayload result = behavior.ModifyIncomingDamage(new DamagePayload(IncomingAmount, incoming));

            Assert.That(result.Amount, Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void Parity_ActiveElement_PredictEqualsModifyIncomingDamage(
            [Values(DamageType.Physical, DamageType.Fire, DamageType.Ice, DamageType.Lightning)] DamageType active,
            [Values] DamageType incoming)
        {
            (ElementalShieldHitBehaviorSO behavior, HealthController health) = NewEquippedWithActive(active);
            var payload = new DamagePayload(IncomingAmount, incoming);
            var rules = new List<DamageRule>();
            behavior.AppendDamageRules(rules, health);

            float predicted = DamagePrediction.Predict(payload, rules).Amount;
            float live = behavior.ModifyIncomingDamage(payload).Amount;

            Assert.That(predicted, Is.EqualTo(live).Within(Tolerance));
        }
    }
}
