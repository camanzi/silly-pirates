using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Character
{
    /// <summary>
    /// The contract stated on HealthBehaviorSO.AppendDamageRules and NoDamagePredictionAttribute: every
    /// HealthBehaviorSO subclass whose ModifyIncomingDamage differs from the base one must also override
    /// AppendDamageRules, or carry [NoDamagePrediction] on the class itself (the attribute is not inherited).
    /// Otherwise the broadside simulation silently predicts the wrong damage for that behavior.
    ///
    /// Scans the runtime assembly by reflection, so a behavior added tomorrow is covered without touching this file.
    /// </summary>
    public class HealthBehaviorSOPredictionContractTests
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static IEnumerable<Type> HealthBehaviorTypes() =>
            typeof(HealthBehaviorSO).Assembly.GetTypes()
                .Where(t => t.IsClass && t != typeof(HealthBehaviorSO) && typeof(HealthBehaviorSO).IsAssignableFrom(t));

        private static bool Overrides(Type type, string methodName) =>
            type.GetMethods(Instance).Any(m => m.Name == methodName && m.GetBaseDefinition().DeclaringType == typeof(HealthBehaviorSO)
                                               && m.DeclaringType != typeof(HealthBehaviorSO));

        private static List<Type> TypesOverridingModifyIncomingDamage() =>
            HealthBehaviorTypes().Where(t => Overrides(t, nameof(HealthBehaviorSO.ModifyIncomingDamage))).ToList();

        [Test]
        public void Scan_KnownElementBehaviors_AreDetectedAsOverridingModifyIncomingDamage()
        {
            // Guards the scan itself: an empty set would make the contract test pass vacuously.
            List<Type> overriding = TypesOverridingModifyIncomingDamage();

            Assert.That(overriding, Is.SupersetOf(new[]
            {
                typeof(ResistanceBehaviorSO), typeof(VulnerabilityBehaviorSO), typeof(ImmunityBehaviorSO),
                typeof(AbsorptionBehaviorSO), typeof(ElementalShieldHitBehaviorSO), typeof(ElementalShieldTrackerBehaviorSO)
            }));
        }

        [Test]
        public void Scan_BehaviorThatDoesNotTouchDamage_IsNotDetected()
        {
            List<Type> overriding = TypesOverridingModifyIncomingDamage();

            Assert.That(overriding, Has.No.Member(typeof(PartRegenBehaviorSO)));
        }

        [Test]
        public void EveryModifyIncomingDamageOverride_AlsoOverridesAppendDamageRulesOrIsMarkedNoDamagePrediction()
        {
            var violations = new List<string>();

            foreach (Type type in TypesOverridingModifyIncomingDamage())
            {
                bool appends = Overrides(type, nameof(HealthBehaviorSO.AppendDamageRules));
                bool optedOut = type.GetCustomAttribute<NoDamagePredictionAttribute>(inherit: false) != null;
                if (!appends && !optedOut) violations.Add(type.FullName);
            }

            Assert.That(violations, Is.Empty,
                "These behaviors change incoming damage but contribute no DamageRule: override AppendDamageRules or mark them [NoDamagePrediction].");
        }

        [Test]
        public void ElementalShieldTracker_IsMarkedNoDamagePrediction()
        {
            var attribute = typeof(ElementalShieldTrackerBehaviorSO).GetCustomAttribute<NoDamagePredictionAttribute>(inherit: false);

            Assert.That(attribute, Is.Not.Null);
        }
    }
}
