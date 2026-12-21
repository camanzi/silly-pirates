using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace SillyPirates.Tests.EditMode.Character
{
    /// <summary>
    /// ElementalShieldController.DescribeBreak (IBroadsideBreakEffectSource) against the real HandleBreak. Spec (its
    /// XML doc + plan "Rottura nella simulazione"): removed ids = the behaviors granted now (they change on every
    /// element switch), added rules = the Vulnerability of each element row in row order, SendOwnerToBack only when
    /// the break passive can send to back and the owner has a PassiveAbilityController; null without an owner; no
    /// side effects. The parity claim: owner rules before the break + ApplyTo == owner rules after the real break,
    /// compared by Kind / Element / Value (SourceIds differ by construction: the break grants fresh clones).
    ///
    /// Rig: an ACTIVE owner GameObject with a HostileCharacter (+ its required HealthController) and an active child
    /// with the ElementalShieldController — active because Awake resolves the owner through GetComponentInParent,
    /// which skips inactive objects. EditMode sends no Unity messages, so HostileCharacter.Awake and the shield's
    /// Awake are run through LifecycleInvoker; Start (random element) never runs, the element is pinned with the
    /// public SetElement. The private _elements rows are written through SerializedObject.
    ///
    /// HealthController.RemoveBehavior destroys revoked clones with DestroyImmediate outside Play, so revocation
    /// logs nothing here; the revoked clones are still tracked as a safety net for TearDown.
    /// </summary>
    public class ElementalShieldControllerTests : ScriptableObjectFixture
    {
        private static readonly DamageType[] Elements = { DamageType.Physical, DamageType.Fire, DamageType.Ice, DamageType.Lightning };

        private HostileCharacter _owner;
        private ElementalShieldController _shield;

        // ---------------------------------------------------------------- Rig

        private static void SetSerialized(Object target, string field, System.Action<SerializedProperty> write)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(field);
            Assert.That(prop, Is.Not.Null, $"{target.GetType().Name}.{field} not found: was it renamed?");
            write(prop);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private T NewElementBehavior<T>(string field, DamageType element) where T : HealthBehaviorSO
        {
            T behavior = NewSO<T>();
            SetSerialized(behavior, field, p => p.enumValueIndex = (int)element);
            return behavior;
        }

        private HostileCharacter NewOwner(bool withPassiveController = false)
        {
            GameObject go = Track(new GameObject("owner"));
            HostileCharacter owner = go.AddComponent<HostileCharacter>();
            if (withPassiveController) go.AddComponent<PassiveAbilityController>();
            LifecycleInvoker.Invoke(owner, typeof(HostileCharacter), "Awake");
            Assert.That(owner.Health, Is.Not.Null, "Precondition: Awake cached the HealthController");
            return owner;
        }

        /// <summary>A shield under <paramref name="owner"/> (null = no parent) with one row per element, Awake run.</summary>
        private ElementalShieldController NewShield(HostileCharacter owner, bool withTracker = false)
        {
            GameObject go = Track(new GameObject("shield"));
            if (owner != null) go.transform.SetParent(owner.transform);
            ElementalShieldController shield = go.AddComponent<ElementalShieldController>();

            var so = new SerializedObject(shield);
            SerializedProperty rows = so.FindProperty("_elements");
            Assert.That(rows, Is.Not.Null, "ElementalShieldController._elements not found: was it renamed?");
            rows.arraySize = Elements.Length;
            for (int i = 0; i < Elements.Length; i++)
            {
                SerializedProperty row = rows.GetArrayElementAtIndex(i);
                row.FindPropertyRelative("Element").enumValueIndex = (int)Elements[i];
                row.FindPropertyRelative("Resistance").objectReferenceValue =
                    NewElementBehavior<ResistanceBehaviorSO>("_resistantTo", Elements[i]);
                row.FindPropertyRelative("Absorption").objectReferenceValue =
                    NewElementBehavior<AbsorptionBehaviorSO>("_absorbs", Elements[i]);
                row.FindPropertyRelative("Vulnerability").objectReferenceValue =
                    NewElementBehavior<VulnerabilityBehaviorSO>("_vulnerableTo", Elements[i]);
            }
            if (withTracker) so.FindProperty("_tracker").objectReferenceValue = NewSO<ElementalShieldTrackerBehaviorSO>();
            so.ApplyModifiedPropertiesWithoutUndo();

            HealthController shieldHealth = shield.GetComponent<HealthController>();
            SetSerialized(shieldHealth, "_standaloneMaxHp", p => p.floatValue = 30f);
            shieldHealth.Revive(30f);

            LifecycleInvoker.Invoke(shield, typeof(ElementalShieldController), "Awake");
            return shield;
        }

        /// <summary>
        /// Tracks every behavior currently on the owner, which is about to be revoked. RemoveBehavior destroys them
        /// immediately outside Play; tracking is a safety net, since TearDown skips the ones already destroyed.
        /// </summary>
        private void ExpectRevocationOfGrantedBehaviors(int baseBehaviorCount)
        {
            IReadOnlyList<HealthBehaviorSO> behaviors = _owner.Health.Behaviors;
            for (int i = baseBehaviorCount; i < behaviors.Count; i++)
                Track(behaviors[i]);
        }

        /// <summary>Runs before the base fixture's TearDown (NUnit: derived first), so the clones still granted get destroyed.</summary>
        [TearDown]
        public void TrackAllOwnerBehaviors()
        {
            if (_owner != null && _owner.Health != null)
                foreach (HealthBehaviorSO behavior in _owner.Health.Behaviors) Track(behavior);
            _owner = null;
            _shield = null;
        }

        private List<DamageRule> OwnerRules()
        {
            var rules = new List<DamageRule>();
            _owner.Health.AppendDamageRules(rules);
            return rules;
        }

        private static string Shape(List<DamageRule> rules)
        {
            var parts = new string[rules.Count];
            for (int i = 0; i < rules.Count; i++)
                parts[i] = $"{rules[i].Kind} {rules[i].Element} {rules[i].Value.ToString("R", CultureInfo.InvariantCulture)}";
            return string.Join(" | ", parts);
        }

        private void BreakForReal()
        {
            HealthController shieldHealth = _shield.GetComponent<HealthController>();
            shieldHealth.TakeDamage(new DamagePayload(1000f, DamageType.Physical));
            Assert.That(shieldHealth.IsAlive, Is.False, "Precondition: the shield part died");
        }

        // ---------------------------------------------------------------- Parity with HandleBreak

        [Test]
        public void DescribeBreak_AppliedToTheRulesBeforeTheBreak_MatchesTheOwnerRulesAfterTheRealBreak(
            [Values(DamageType.Physical, DamageType.Fire, DamageType.Ice, DamageType.Lightning)] DamageType active)
        {
            _owner = NewOwner();
            _owner.Health.AddBehavior(NewElementBehavior<ImmunityBehaviorSO>("_immuneTo", DamageType.Lightning)); // the character's own
            _shield = NewShield(_owner, withTracker: true);
            _shield.SetElement(active, silent: true);
            var predicted = new BroadsideSimTarget { CurrentHp = 10f };
            predicted.Rules.AddRange(OwnerRules());

            _shield.DescribeBreak().ApplyTo(predicted, null);
            ExpectRevocationOfGrantedBehaviors(baseBehaviorCount: 1);
            BreakForReal();

            Assert.That(Shape(predicted.Rules), Is.EqualTo(Shape(OwnerRules())));
        }

        [Test]
        public void DescribeBreak_AfterTheBreak_OwnerHasOnlyItsOwnRulesPlusDoubleOnEveryElement()
        {
            // Pins the expected shape independently of DescribeBreak, so the parity above cannot pass on two equal mistakes.
            _owner = NewOwner();
            _owner.Health.AddBehavior(NewElementBehavior<ImmunityBehaviorSO>("_immuneTo", DamageType.Lightning));
            _shield = NewShield(_owner, withTracker: true);
            _shield.SetElement(DamageType.Ice, silent: true);
            var predicted = new BroadsideSimTarget { CurrentHp = 10f };
            predicted.Rules.AddRange(OwnerRules());

            _shield.DescribeBreak().ApplyTo(predicted, null);

            Assert.That(Shape(predicted.Rules), Is.EqualTo(
                "Multiply Lightning 0 | Multiply Physical 2 | Multiply Fire 2 | Multiply Ice 2 | Multiply Lightning 2"));
        }

        // ---------------------------------------------------------------- Removed ids

        [Test]
        public void DescribeBreak_RemovedIds_AreExactlyTheGrantedInstances()
        {
            _owner = NewOwner();
            HealthBehaviorSO own = NewElementBehavior<ImmunityBehaviorSO>("_immuneTo", DamageType.Lightning);
            _owner.Health.AddBehavior(own);
            _shield = NewShield(_owner, withTracker: true);
            _shield.SetElement(DamageType.Fire, silent: true);
            var granted = new List<int>();
            for (int i = 1; i < _owner.Health.Behaviors.Count; i++) granted.Add(_owner.Health.Behaviors[i].GetInstanceID());

            BroadsideBreakEffect effect = _shield.DescribeBreak();

            Assert.That(granted, Has.Count.EqualTo(5), "Precondition: 3 resistances + 1 absorption + tracker");
            Assert.That(effect.RemovedSourceIds, Is.EquivalentTo(granted));
            Assert.That(effect.RemovedSourceIds, Has.No.Member(own.GetInstanceID()));
        }

        [Test]
        public void DescribeBreak_AfterAnElementSwitch_RemovedIdsChange()
        {
            _owner = NewOwner();
            _shield = NewShield(_owner);
            _shield.SetElement(DamageType.Fire, silent: true);
            var before = new List<int>(_shield.DescribeBreak().RemovedSourceIds);
            ExpectRevocationOfGrantedBehaviors(baseBehaviorCount: 0);

            _shield.SetElement(DamageType.Ice, silent: true);
            List<int> after = _shield.DescribeBreak().RemovedSourceIds;

            Assert.That(after, Has.Count.EqualTo(4));
            foreach (int id in before) Assert.That(after, Has.No.Member(id));
        }

        [Test]
        public void DescribeBreak_AddedRules_AreTheVulnerabilitiesInRowOrder()
        {
            _owner = NewOwner();
            _shield = NewShield(_owner);
            _shield.SetElement(DamageType.Physical, silent: true);

            BroadsideBreakEffect effect = _shield.DescribeBreak();

            Assert.That(Shape(effect.AddedRules), Is.EqualTo(
                "Multiply Physical 2 | Multiply Fire 2 | Multiply Ice 2 | Multiply Lightning 2"));
        }

        [Test]
        public void DescribeBreak_HasNoSideEffects()
        {
            _owner = NewOwner();
            _shield = NewShield(_owner, withTracker: true);
            _shield.SetElement(DamageType.Ice, silent: true);
            string rulesBefore = Shape(OwnerRules());
            int behaviorsBefore = _owner.Health.Behaviors.Count;

            _shield.DescribeBreak();
            _shield.DescribeBreak();

            Assert.That(Shape(OwnerRules()), Is.EqualTo(rulesBefore));
            Assert.That(_owner.Health.Behaviors.Count, Is.EqualTo(behaviorsBefore));
            Assert.That(_shield.ActiveElement, Is.EqualTo(DamageType.Ice));
        }

        // ---------------------------------------------------------------- No owner

        [Test]
        public void DescribeBreak_NoOwner_ReturnsNull()
        {
            _shield = NewShield(owner: null);

            Assert.That(_shield.DescribeBreak(), Is.Null);
        }

        // ---------------------------------------------------------------- SendOwnerToBack

        private ShieldBreakSlowPassiveSO NewBreakPassive(bool withTurnOrder)
        {
            ShieldBreakSlowPassiveSO passive = NewSO<ShieldBreakSlowPassiveSO>();
            if (withTurnOrder) SetSerialized(passive, "_turnOrderData", p => p.objectReferenceValue = NewSO<TurnOrderDataSO>());
            return passive;
        }

        [TestCase(false, false, false, false)] // no passive
        [TestCase(true, false, true, false)]   // passive that cannot send to back
        [TestCase(true, true, false, false)]   // owner without PassiveAbilityController
        [TestCase(true, true, true, true)]
        public void DescribeBreak_SendOwnerToBack_OnlyWhenThePassiveCanAndTheOwnerTakesPassives(
            bool hasPassive, bool passiveHasTurnOrder, bool ownerHasPassiveController, bool expected)
        {
            _owner = NewOwner(withPassiveController: ownerHasPassiveController);
            _shield = NewShield(_owner);
            if (hasPassive)
            {
                ShieldBreakSlowPassiveSO passive = NewBreakPassive(passiveHasTurnOrder);
                SetSerialized(_shield, "_breakPassive", p => p.objectReferenceValue = passive);
            }

            BroadsideBreakEffect effect = _shield.DescribeBreak();

            Assert.That(effect.SendOwnerToBack, Is.EqualTo(expected));
        }

        // ---------------------------------------------------------------- Physical is never the active element
        //
        // Spec (IsSelectable + class doc): the active (absorbed) element is drawn only among Fire / Ice / Lightning.
        // Physical hits are still counted, its row still grants Resistance while the shield is up, but it is never
        // picked. The random draws run under a fixed seed with the global Random state restored afterwards, so the
        // loops are deterministic and leak nothing into other tests; the draw counts make a regression (Physical back
        // among 4 candidates) miss with probability (3/4)^N even without the seed.

        private const int Draws = 60;

        private static readonly DamageType[] SelectableElements = { DamageType.Fire, DamageType.Ice, DamageType.Lightning };

        private Random.State _savedRandomState;

        [SetUp]
        public void SeedRandom()
        {
            _savedRandomState = Random.state;
            Random.InitState(12345);
        }

        [TearDown]
        public void RestoreRandom() => Random.state = _savedRandomState;

        [Test]
        public void PickDenialElement_PhysicalHasTheMostHits_ReturnsTheMostHitSelectableElement()
        {
            _owner = NewOwner();
            _shield = NewShield(_owner);
            _shield.SetElement(DamageType.Fire, silent: true);
            for (int i = 0; i < 10; i++) _shield.RegisterHit(DamageType.Physical);
            _shield.RegisterHit(DamageType.Ice);

            DamageType picked = _shield.PickDenialElement();

            Assert.That(picked, Is.EqualTo(DamageType.Ice));
        }

        [Test]
        public void PickDenialElement_NoHits_ReturnsOnlyNonActiveSelectableElements()
        {
            _owner = NewOwner();
            _shield = NewShield(_owner);
            _shield.SetElement(DamageType.Fire, silent: true);
            var picks = new HashSet<DamageType>();

            for (int i = 0; i < Draws; i++) picks.Add(_shield.PickDenialElement());

            Assert.That(picks, Is.SubsetOf(new[] { DamageType.Ice, DamageType.Lightning }));
        }

        [Test]
        public void Start_RepeatedDraws_NeverPickPhysical()
        {
            _owner = NewOwner();
            _shield = NewShield(_owner);
            var picks = new HashSet<DamageType>();

            for (int i = 0; i < Draws; i++)
            {
                LifecycleInvoker.Invoke(_shield, typeof(ElementalShieldController), "Start");
                picks.Add(_shield.ActiveElement);
            }

            Assert.That(picks, Is.SubsetOf(SelectableElements));
        }

        [Test]
        public void HandleRestore_ShieldRevivedRepeatedly_NeverPicksPhysical()
        {
            _owner = NewOwner();
            _shield = NewShield(_owner);
            _shield.SetElement(DamageType.Fire, silent: true);
            HealthController shieldHealth = _shield.GetComponent<HealthController>();
            var picks = new HashSet<DamageType>();

            for (int i = 0; i < Draws; i++)
            {
                BreakForReal();
                shieldHealth.Revive(30f); // OnRevive -> HandleRestore -> SetElement(PickRandomElement())
                picks.Add(_shield.ActiveElement);
            }

            Assert.That(picks, Is.SubsetOf(SelectableElements));
        }

        [Test]
        public void SetElement_NonPhysicalElement_GrantsPhysicalResistanceToTheOwner(
            [Values(DamageType.Fire, DamageType.Ice, DamageType.Lightning)] DamageType active)
        {
            _owner = NewOwner();
            _shield = NewShield(_owner);

            _shield.SetElement(active, silent: true);

            // ResistanceBehaviorSO: Multiply(element, 0.5). Shape renders the multiplier with "R" formatting.
            List<DamageRule> rules = OwnerRules();
            var shapes = new List<string>();
            foreach (DamageRule rule in rules) shapes.Add(Shape(new List<DamageRule> { rule }));
            Assert.That(shapes, Has.Member("Multiply Physical 0.5"));
        }
    }
}
