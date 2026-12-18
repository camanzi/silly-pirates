using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SillyPirates.Tests.EditMode.Ship.Broadside
{
    /// <summary>
    /// BroadsideCandidateQuery.CollectLivingParts (T2 bridge). Spec (its XML doc + plan "Raccolta e snapshot"): only
    /// living HostileCharacter bodies in the turn queue contribute; a binding counts only when it has a PartHealth
    /// whose object is active in the hierarchy, alive, and carries an ITargettable that is alive; a part is listed
    /// once; the result list is cleared first.
    ///
    /// Rig: ACTIVE GameObjects (activeInHierarchy is part of the rule). EditMode sends no Unity messages, so the
    /// Awake of HostileCharacter and EnemyPartBehavior (which only cache their HealthController) is run through
    /// LifecycleInvoker; HPs come from _standaloneMaxHp + Revive; EnemyPartController._parts is written through
    /// SerializedObject. TurnOrderDataSO.AddEntity reads EffectiveAgility, hence the TurnAgentDataSO.
    /// </summary>
    public class BroadsideCandidateQueryTests : ScriptableObjectFixture
    {
        private TurnOrderDataSO _turnOrder;
        private readonly List<BroadsidePartCandidate> _results = new();

        [SetUp]
        public void SetUp()
        {
            _turnOrder = NewSO<TurnOrderDataSO>();
            _results.Clear();
        }

        private static void SetSerialized(Object target, string field, System.Action<SerializedProperty> write)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(field);
            Assert.That(prop, Is.Not.Null, $"{target.GetType().Name}.{field} not found: was it renamed?");
            write(prop);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetHp(HealthController health, float hp)
        {
            SetSerialized(health, "_standaloneMaxHp", p => p.floatValue = 50f);
            if (hp > 0f) health.Revive(hp);
        }

        private HostileCharacter NewOwner(bool alive = true, bool withPartController = true)
        {
            GameObject go = Track(new GameObject("owner"));
            HostileCharacter owner = go.AddComponent<HostileCharacter>();
            if (withPartController) go.AddComponent<EnemyPartController>();
            TurnAgentDataSO data = Track(TurnAgentDataBuilder.New().Build());
            SetSerialized(owner, "_agentData", p => p.objectReferenceValue = data);
            SetHp(owner.GetComponent<HealthController>(), alive ? 50f : 0f);
            LifecycleInvoker.Invoke(owner, typeof(HostileCharacter), "Awake");
            return owner;
        }

        private HealthController NewPart(HostileCharacter owner, bool alive = true, bool targettable = true)
        {
            GameObject go = Track(new GameObject("part"));
            go.transform.SetParent(owner.transform);
            HealthController health;
            if (targettable)
            {
                EnemyPartBehavior behavior = go.AddComponent<EnemyPartBehavior>();
                health = go.GetComponent<HealthController>();
                SetHp(health, alive ? 20f : 0f);
                LifecycleInvoker.Invoke(behavior, typeof(EnemyPartBehavior), "Awake");
            }
            else
            {
                health = go.AddComponent<HealthController>();
                SetHp(health, alive ? 20f : 0f);
            }
            return health;
        }

        private void Bind(HostileCharacter owner, params (EnemyPartSO part, HealthController health)[] bindings)
        {
            SetSerialized(owner.GetComponent<EnemyPartController>(), "_parts", list =>
            {
                list.arraySize = bindings.Length;
                for (int i = 0; i < bindings.Length; i++)
                {
                    SerializedProperty element = list.GetArrayElementAtIndex(i);
                    element.FindPropertyRelative("Part").objectReferenceValue = bindings[i].part;
                    element.FindPropertyRelative("PartHealth").objectReferenceValue = bindings[i].health;
                }
            });
        }

        // ---------------------------------------------------------------- Collected

        [Test]
        public void CollectLivingParts_LivingOwnerAndPart_CollectsTargetPartHealthAndOwner()
        {
            HostileCharacter owner = NewOwner();
            HealthController health = NewPart(owner);
            EnemyPartSO data = NewSO<EnemyPartSO>();
            Bind(owner, (data, health));
            _turnOrder.AddEntity(owner);

            BroadsideCandidateQuery.CollectLivingParts(_turnOrder, _results);

            Assert.That(_results, Has.Count.EqualTo(1));
            Assert.That(_results[0].Target, Is.SameAs(health.GetComponent<EnemyPartBehavior>()));
            Assert.That(_results[0].Part, Is.SameAs(data));
            Assert.That(_results[0].Health, Is.SameAs(health));
            Assert.That(_results[0].Owner, Is.SameAs(owner));
        }

        [Test]
        public void CollectLivingParts_SeveralBindings_KeepsTheBindingOrder()
        {
            HostileCharacter owner = NewOwner();
            HealthController first = NewPart(owner);
            HealthController second = NewPart(owner);
            Bind(owner, (NewSO<EnemyPartSO>(), second), (NewSO<EnemyPartSO>(), first));
            _turnOrder.AddEntity(owner);

            BroadsideCandidateQuery.CollectLivingParts(_turnOrder, _results);

            Assert.That(_results, Has.Count.EqualTo(2));
            Assert.That(_results[0].Health, Is.SameAs(second));
            Assert.That(_results[1].Health, Is.SameAs(first));
        }

        // ---------------------------------------------------------------- Skipped

        [Test]
        public void CollectLivingParts_NullPartHealthBinding_IsSkippedAndTheNextOneKept()
        {
            HostileCharacter owner = NewOwner();
            HealthController health = NewPart(owner);
            Bind(owner, (NewSO<EnemyPartSO>(), null), (NewSO<EnemyPartSO>(), health));
            _turnOrder.AddEntity(owner);

            BroadsideCandidateQuery.CollectLivingParts(_turnOrder, _results);

            Assert.That(_results, Has.Count.EqualTo(1));
            Assert.That(_results[0].Health, Is.SameAs(health));
        }

        [Test]
        public void CollectLivingParts_BrokenPart_IsSkipped()
        {
            HostileCharacter owner = NewOwner();
            Bind(owner, (NewSO<EnemyPartSO>(), NewPart(owner, alive: false)));
            _turnOrder.AddEntity(owner);

            BroadsideCandidateQuery.CollectLivingParts(_turnOrder, _results);

            Assert.That(_results, Is.Empty);
        }

        [Test]
        public void CollectLivingParts_InactivePartObject_IsSkipped()
        {
            HostileCharacter owner = NewOwner();
            HealthController health = NewPart(owner);
            health.gameObject.SetActive(false);
            Bind(owner, (NewSO<EnemyPartSO>(), health));
            _turnOrder.AddEntity(owner);

            BroadsideCandidateQuery.CollectLivingParts(_turnOrder, _results);

            Assert.That(_results, Is.Empty);
        }

        [Test]
        public void CollectLivingParts_PartWithoutTargettable_IsSkipped()
        {
            HostileCharacter owner = NewOwner();
            Bind(owner, (NewSO<EnemyPartSO>(), NewPart(owner, targettable: false)));
            _turnOrder.AddEntity(owner);

            BroadsideCandidateQuery.CollectLivingParts(_turnOrder, _results);

            Assert.That(_results, Is.Empty);
        }

        [Test]
        public void CollectLivingParts_SamePartBoundTwice_IsListedOnce()
        {
            HostileCharacter owner = NewOwner();
            HealthController health = NewPart(owner);
            Bind(owner, (NewSO<EnemyPartSO>(), health), (NewSO<EnemyPartSO>(), health));
            _turnOrder.AddEntity(owner);

            BroadsideCandidateQuery.CollectLivingParts(_turnOrder, _results);

            Assert.That(_results, Has.Count.EqualTo(1));
        }

        [Test]
        public void CollectLivingParts_DeadOwner_ItsLivingPartsAreNotCollected()
        {
            HostileCharacter owner = NewOwner(alive: false);
            Bind(owner, (NewSO<EnemyPartSO>(), NewPart(owner)));
            _turnOrder.AddEntity(owner);

            BroadsideCandidateQuery.CollectLivingParts(_turnOrder, _results);

            Assert.That(_results, Is.Empty);
        }

        [Test]
        public void CollectLivingParts_OwnerNotInTheQueue_ItsPartsAreNotCollected()
        {
            HostileCharacter owner = NewOwner();
            Bind(owner, (NewSO<EnemyPartSO>(), NewPart(owner)));

            BroadsideCandidateQuery.CollectLivingParts(_turnOrder, _results);

            Assert.That(_results, Is.Empty);
        }

        [Test]
        public void CollectLivingParts_OwnerWithoutPartController_ContributesNothing()
        {
            HostileCharacter owner = NewOwner(withPartController: false);
            NewPart(owner);
            _turnOrder.AddEntity(owner);

            BroadsideCandidateQuery.CollectLivingParts(_turnOrder, _results);

            Assert.That(_results, Is.Empty);
        }

        [Test]
        public void CollectLivingParts_NullTurnOrder_ClearsTheResults()
        {
            _results.Add(new BroadsidePartCandidate(null, null, null, null));

            BroadsideCandidateQuery.CollectLivingParts(null, _results);

            Assert.That(_results, Is.Empty);
        }
    }
}
