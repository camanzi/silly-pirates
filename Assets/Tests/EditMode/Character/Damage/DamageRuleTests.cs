using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;

namespace SillyPirates.Tests.EditMode.Character.Damage
{
    /// <summary>
    /// DamageRule as data (factories, Apply) and the parity contract it exists for: every element behavior's live
    /// ModifyIncomingDamage must equal DamagePrediction.Predict over the rules the same behavior appends, for every
    /// configured element and every incoming element.
    ///
    /// Spec values come from the behaviors' own docs: Resistance x0.5, Vulnerability x2, Immunity x0,
    /// Absorption x-1, element filter is an exact match (None included), SourceId = the behavior's instance id.
    /// </summary>
    public class DamageRuleTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-5f;

        private static readonly DamageType[] AllTypes = (DamageType[])Enum.GetValues(typeof(DamageType));

        // ---------------------------------------------------------------- Factories / Apply

        [Test]
        public void Multiply_Factory_StoresEveryField()
        {
            DamageRule rule = DamageRule.Multiply(DamageType.Fire, 0.5f, sourceId: 42);

            Assert.That(rule.Kind, Is.EqualTo(DamageRuleKind.Multiply));
            Assert.That(rule.Element, Is.EqualTo(DamageType.Fire));
            Assert.That(rule.Value, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(rule.SourceId, Is.EqualTo(42));
        }

        [Test]
        public void SetAmount_Factory_StoresEveryField()
        {
            DamageRule rule = DamageRule.SetAmount(DamageType.Ice, 34f, sourceId: 7);

            Assert.That(rule.Kind, Is.EqualTo(DamageRuleKind.SetAmount));
            Assert.That(rule.Element, Is.EqualTo(DamageType.Ice));
            Assert.That(rule.Value, Is.EqualTo(34f).Within(Tolerance));
            Assert.That(rule.SourceId, Is.EqualTo(7));
        }

        [TestCase(DamageType.Fire, 10f, 2f, 20f)]
        [TestCase(DamageType.Fire, 10f, 0.5f, 5f)]
        [TestCase(DamageType.Fire, 10f, -1f, -10f)]
        [TestCase(DamageType.None, 8f, 0f, 0f)]
        public void Apply_MultiplyOnMatchingElement_ScalesAmount(DamageType element, float amount, float multiplier, float expected)
        {
            DamageRule rule = DamageRule.Multiply(element, multiplier);

            DamagePayload result = rule.Apply(new DamagePayload(amount, element));

            Assert.That(result.Amount, Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void Apply_SetAmountOnMatchingElement_ReplacesAmount()
        {
            DamageRule rule = DamageRule.SetAmount(DamageType.Lightning, 34f);

            DamagePayload result = rule.Apply(new DamagePayload(3f, DamageType.Lightning));

            Assert.That(result.Amount, Is.EqualTo(34f).Within(Tolerance));
        }

        [TestCase(DamageType.Fire, DamageType.Ice)]
        [TestCase(DamageType.None, DamageType.Physical)]
        [TestCase(DamageType.Physical, DamageType.None)]
        public void Apply_OtherElement_LeavesAmountUntouched(DamageType ruleElement, DamageType payloadElement)
        {
            DamageRule multiply = DamageRule.Multiply(ruleElement, 2f);
            DamageRule set = DamageRule.SetAmount(ruleElement, 99f);

            float afterMultiply = multiply.Apply(new DamagePayload(10f, payloadElement)).Amount;
            float afterSet = set.Apply(new DamagePayload(10f, payloadElement)).Amount;

            Assert.That(afterMultiply, Is.EqualTo(10f).Within(Tolerance), "Multiply");
            Assert.That(afterSet, Is.EqualTo(10f).Within(Tolerance), "SetAmount");
        }

        [Test]
        public void Apply_MatchingElement_KeepsTypeAndCriticalFlag()
        {
            var payload = new DamagePayload(10f, DamageType.Fire) { IsCritical = true };

            DamagePayload result = DamageRule.Multiply(DamageType.Fire, 2f).Apply(payload);

            Assert.That(result.Type, Is.EqualTo(DamageType.Fire));
            Assert.That(result.IsCritical, Is.True);
        }

        // ---------------------------------------------------------------- Behaviors: spec values

        public enum BehaviorKind { Resistance, Vulnerability, Immunity, Absorption }

        private HealthBehaviorSO NewBehavior(BehaviorKind kind, DamageType element)
        {
            HealthBehaviorSO behavior;
            string field;
            switch (kind)
            {
                case BehaviorKind.Resistance:    behavior = NewSO<ResistanceBehaviorSO>();    field = "_resistantTo"; break;
                case BehaviorKind.Vulnerability: behavior = NewSO<VulnerabilityBehaviorSO>(); field = "_vulnerableTo"; break;
                case BehaviorKind.Immunity:      behavior = NewSO<ImmunityBehaviorSO>();      field = "_immuneTo"; break;
                default:                         behavior = NewSO<AbsorptionBehaviorSO>();    field = "_absorbs"; break;
            }

            var so = new SerializedObject(behavior);
            SerializedProperty prop = so.FindProperty(field);
            Assert.That(prop, Is.Not.Null, $"{behavior.GetType().Name}.{field} not found: was it renamed?");
            prop.enumValueIndex = (int)element;
            so.ApplyModifiedPropertiesWithoutUndo();
            return behavior;
        }

        [TestCase(BehaviorKind.Resistance, 5f)]
        [TestCase(BehaviorKind.Vulnerability, 20f)]
        [TestCase(BehaviorKind.Immunity, 0f)]
        [TestCase(BehaviorKind.Absorption, -10f)]
        public void ModifyIncomingDamage_MatchingElement_AppliesTheDocumentedMultiplier(BehaviorKind kind, float expected)
        {
            HealthBehaviorSO behavior = NewBehavior(kind, DamageType.Fire);

            DamagePayload result = behavior.ModifyIncomingDamage(new DamagePayload(10f, DamageType.Fire));

            Assert.That(result.Amount, Is.EqualTo(expected).Within(Tolerance));
        }

        [TestCase(BehaviorKind.Resistance)]
        [TestCase(BehaviorKind.Vulnerability)]
        [TestCase(BehaviorKind.Immunity)]
        [TestCase(BehaviorKind.Absorption)]
        public void AppendDamageRules_ElementBehavior_AddsOneRuleTaggedWithItsInstanceId(BehaviorKind kind)
        {
            HealthBehaviorSO behavior = NewBehavior(kind, DamageType.Ice);
            var rules = new List<DamageRule>();

            behavior.AppendDamageRules(rules, null);

            Assert.That(rules, Has.Count.EqualTo(1));
            Assert.That(rules[0].Element, Is.EqualTo(DamageType.Ice));
            Assert.That(rules[0].SourceId, Is.EqualTo(behavior.GetInstanceID()));
        }

        [Test]
        public void AppendDamageRules_ExistingList_AppendsWithoutClearing()
        {
            HealthBehaviorSO behavior = NewBehavior(BehaviorKind.Resistance, DamageType.Fire);
            var existing = DamageRule.SetAmount(DamageType.Ice, 1f, sourceId: 99);
            var rules = new List<DamageRule> { existing };

            behavior.AppendDamageRules(rules, null);

            Assert.That(rules, Has.Count.EqualTo(2));
            Assert.That(rules[0].SourceId, Is.EqualTo(99));
        }

        // ---------------------------------------------------------------- Parity live ↔ predicted

        private static IEnumerable<TestCaseData> ParityCases()
        {
            foreach (BehaviorKind kind in Enum.GetValues(typeof(BehaviorKind)))
            foreach (DamageType configured in AllTypes)
            foreach (DamageType incoming in AllTypes)
                yield return new TestCaseData(kind, configured, incoming)
                    .SetName($"Parity_{kind}On{configured}_Hit{incoming}_PredictEqualsModifyIncomingDamage");
        }

        [TestCaseSource(nameof(ParityCases))]
        public void Parity_PredictEqualsModifyIncomingDamage(BehaviorKind kind, DamageType configured, DamageType incoming)
        {
            HealthBehaviorSO behavior = NewBehavior(kind, configured);
            var payload = new DamagePayload(12f, incoming);
            var rules = new List<DamageRule>();
            behavior.AppendDamageRules(rules, null);

            float live = behavior.ModifyIncomingDamage(payload).Amount;
            float predicted = DamagePrediction.Predict(payload, rules).Amount;

            Assert.That(predicted, Is.EqualTo(live).Within(Tolerance));
        }
    }
}
