using System.Collections.Generic;
using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.ShipEquipment
{
    /// <summary>
    /// The automatic offensive equipment: its two target selections and how it arms in the broadside roster.
    /// Spec (AutomaticOffensiveEquipment): Enemy is the default mode; Character is the character of the active
    /// mode (null when that one is not assigned); SetTargetMode raises OnTargetModeChanged once with the new mode,
    /// and nothing for the same mode; the mode is fixed during combat, so switching it never touches the roster nor
    /// a frozen choice. Awakening arms it in the roster, leaving the active state disarms it. It is an
    /// IAutoActivatedEquipment, the manual OffensiveEquipment is not.
    ///
    /// Selection tests use the component on an inactive GameObject with no lifecycle (only fields are read);
    /// roster tests use ShipEquipmentRig to run the real lifecycle and state machine.
    /// </summary>
    public class AutomaticOffensiveEquipmentTests : ScriptableObjectFixture
    {
        private LowestHpBroadsideCharacterSO _enemyCharacter;
        private TacticalBroadsideCharacterSO _satelliteCharacter;

        [SetUp]
        public void SetUp()
        {
            _enemyCharacter = NewSO<LowestHpBroadsideCharacterSO>();
            _satelliteCharacter = NewSO<TacticalBroadsideCharacterSO>();
        }

        private AutomaticOffensiveEquipment NewEquipment(bool withSatellite = true)
        {
            AutomaticOffensiveEquipment equipment =
                NewInactiveGameObject("cannon").AddComponent<AutomaticOffensiveEquipment>();
            equipment.EnemyCharacter = _enemyCharacter;
            if (withSatellite) equipment.SatelliteCharacter = _satelliteCharacter;
            return equipment;
        }

        private AutomaticOffensiveEquipment NewArmableEquipment(BroadsideRosterSO roster) =>
            ShipEquipmentRig.Build<AutomaticOffensiveEquipment>(NewInactiveGameObject("cannon"),
                Track(ShipEquipmentRig.NewDefaultDefinition()),
                so => so.FindProperty("_broadsideRoster").objectReferenceValue = roster);

        // ---------------------------------------------------------------- Target selection

        [Test]
        public void TargetMode_NewEquipment_IsEnemy()
        {
            Assert.That(NewEquipment().TargetMode, Is.EqualTo(BroadsideTargetMode.Enemy));
        }

        [Test]
        public void Character_EnemyMode_IsTheEnemyCharacter()
        {
            AutomaticOffensiveEquipment equipment = NewEquipment();

            Assert.That(equipment.Character, Is.SameAs(_enemyCharacter));
        }

        [Test]
        public void Character_SatelliteMode_IsTheSatelliteCharacter()
        {
            AutomaticOffensiveEquipment equipment = NewEquipment();

            equipment.SetTargetMode(BroadsideTargetMode.Satellite);

            Assert.That(equipment.Character, Is.SameAs(_satelliteCharacter));
        }

        [Test]
        public void Character_BackToEnemyMode_IsTheEnemyCharacterAgain()
        {
            AutomaticOffensiveEquipment equipment = NewEquipment();
            equipment.SetTargetMode(BroadsideTargetMode.Satellite);

            equipment.SetTargetMode(BroadsideTargetMode.Enemy);

            Assert.That(equipment.Character, Is.SameAs(_enemyCharacter));
        }

        [Test]
        public void Character_ActiveModeNotAssigned_IsNull()
        {
            AutomaticOffensiveEquipment equipment = NewEquipment(withSatellite: false);

            equipment.SetTargetMode(BroadsideTargetMode.Satellite);

            Assert.That(equipment.Character, Is.Null);
        }

        [Test]
        public void SetTargetMode_DifferentMode_RaisesOnceWithTheNewMode()
        {
            AutomaticOffensiveEquipment equipment = NewEquipment();
            var raised = new List<BroadsideTargetMode>();
            equipment.OnTargetModeChanged += raised.Add;

            equipment.SetTargetMode(BroadsideTargetMode.Satellite);

            Assert.That(raised, Is.EqualTo(new[] { BroadsideTargetMode.Satellite }));
            Assert.That(equipment.TargetMode, Is.EqualTo(BroadsideTargetMode.Satellite));
        }

        [Test]
        public void SetTargetMode_SameMode_DoesNotRaise()
        {
            AutomaticOffensiveEquipment equipment = NewEquipment();
            int raised = 0;
            equipment.OnTargetModeChanged += _ => raised++;

            equipment.SetTargetMode(BroadsideTargetMode.Enemy);

            Assert.That(raised, Is.EqualTo(0));
        }

        // ---------------------------------------------------------------- Kind of equipment

        [Test]
        public void AutomaticOffensiveEquipment_IsAutoActivated()
        {
            Assert.That(NewEquipment(), Is.InstanceOf<IAutoActivatedEquipment>());
        }

        [Test]
        public void ManualOffensiveEquipment_IsNotAutoActivated()
        {
            OffensiveEquipment manual = NewInactiveGameObject("net").AddComponent<OffensiveEquipment>();

            Assert.That(manual, Is.Not.InstanceOf<IAutoActivatedEquipment>());
        }

        // ---------------------------------------------------------------- Broadside roster

        [Test]
        public void AddAwakeningPoints_ReachingThreshold_ArmsInTheRoster()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            AutomaticOffensiveEquipment equipment = NewArmableEquipment(roster);

            equipment.AddAwakeningPoints(ShipEquipmentRig.ToAwakePoints);

            Assert.That(equipment.IsAwake, Is.True);
            Assert.That(roster.Contains(equipment), Is.True);
        }

        [Test]
        public void RemoveAwakeningPoints_UndoingTheAwakening_DisarmsFromTheRoster()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            AutomaticOffensiveEquipment equipment = NewArmableEquipment(roster);
            equipment.AddAwakeningPoints(ShipEquipmentRig.ToAwakePoints);

            equipment.RemoveAwakeningPoints(1);

            Assert.That(roster.Contains(equipment), Is.False);
        }

        [Test]
        public void OnDisable_WhileArmed_DisarmsFromTheRoster()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            AutomaticOffensiveEquipment equipment = NewArmableEquipment(roster);
            equipment.AddAwakeningPoints(ShipEquipmentRig.ToAwakePoints);

            ShipEquipmentRig.Disable(equipment);

            Assert.That(roster.Contains(equipment), Is.False);
        }

        [Test]
        public void SetTargetMode_WhileArmedWithAFrozenChoice_LeavesTheRosterAndTheChoiceAlone()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            AutomaticOffensiveEquipment equipment = NewArmableEquipment(roster);
            equipment.AddAwakeningPoints(ShipEquipmentRig.ToAwakePoints);
            var frozen = new FakeTargettable("frozen");
            roster.FreezeAutoChoice(equipment, frozen);
            int rosterChanges = 0;
            roster.OnRosterChanged += () => rosterChanges++;

            equipment.SetTargetMode(BroadsideTargetMode.Satellite);

            Assert.That(roster.TryGetChoice(equipment, out BroadsideTargetChoice choice), Is.True);
            Assert.That(choice.Source, Is.EqualTo(BroadsideChoiceSource.Auto));
            Assert.That(choice.Target, Is.SameAs(frozen));
            Assert.That(rosterChanges, Is.EqualTo(0));
        }

        // ---------------------------------------------------------------- Broadside target
        // Spec (TryGetBroadsideTarget): false when not armed or the target has not been picked yet; otherwise the
        // committed target. Read-only on the roster, so no lifecycle: the roster is injected and armed by hand.

        private AutomaticOffensiveEquipment NewEquipmentOn(BroadsideRosterSO roster)
        {
            AutomaticOffensiveEquipment equipment = NewEquipment();
            var so = new UnityEditor.SerializedObject(equipment);
            so.FindProperty("_broadsideRoster").objectReferenceValue = roster;
            so.ApplyModifiedPropertiesWithoutUndo();
            return equipment;
        }

        [Test]
        public void TryGetBroadsideTarget_NoRosterAssigned_ReturnsFalseAndNull()
        {
            AutomaticOffensiveEquipment equipment = NewEquipment();

            bool found = equipment.TryGetBroadsideTarget(out ITargettable target);

            Assert.That(found, Is.False);
            Assert.That(target, Is.Null);
        }

        [Test]
        public void TryGetBroadsideTarget_NotArmed_ReturnsFalseAndNull()
        {
            AutomaticOffensiveEquipment equipment = NewEquipmentOn(NewSO<BroadsideRosterSO>());

            bool found = equipment.TryGetBroadsideTarget(out ITargettable target);

            Assert.That(found, Is.False);
            Assert.That(target, Is.Null);
        }

        [Test]
        public void TryGetBroadsideTarget_ArmedWithNoChoiceYet_ReturnsFalseAndNull()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            AutomaticOffensiveEquipment equipment = NewEquipmentOn(roster);
            roster.Register(equipment);

            bool found = equipment.TryGetBroadsideTarget(out ITargettable target);

            Assert.That(found, Is.False);
            Assert.That(target, Is.Null);
        }

        [Test]
        public void TryGetBroadsideTarget_FrozenAutoChoice_ReturnsTrueWithThatTarget()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            AutomaticOffensiveEquipment equipment = NewEquipmentOn(roster);
            var frozen = new FakeTargettable("frozen");
            roster.Register(equipment);
            roster.FreezeAutoChoice(equipment, frozen);

            bool found = equipment.TryGetBroadsideTarget(out ITargettable target);

            Assert.That(found, Is.True);
            Assert.That(target, Is.SameAs(frozen));
        }

        [Test]
        public void TryGetBroadsideTarget_OverrideChoice_ReturnsTrueWithTheOverrideTarget()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            AutomaticOffensiveEquipment equipment = NewEquipmentOn(roster);
            var overridden = new FakeTargettable("override");
            roster.Register(equipment);
            roster.FreezeAutoChoice(equipment, new FakeTargettable("auto"));
            roster.SetOverrideTarget(equipment, overridden);

            bool found = equipment.TryGetBroadsideTarget(out ITargettable target);

            Assert.That(found, Is.True);
            Assert.That(target, Is.SameAs(overridden));
        }

        // Spec (OnBroadsideTargetChanged): relays the roster's OnChoiceChanged for this equipment only. The
        // subscription lives in OnEnable, so these use ShipEquipmentRig to run the real lifecycle.

        [Test]
        public void OnBroadsideTargetChanged_OwnChoiceFrozen_IsRaisedOnce()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            AutomaticOffensiveEquipment equipment = NewArmableEquipment(roster);
            roster.Register(equipment);
            int raised = 0;
            equipment.OnBroadsideTargetChanged += () => raised++;

            roster.FreezeAutoChoice(equipment, new FakeTargettable());

            Assert.That(raised, Is.EqualTo(1));
        }

        [Test]
        public void OnBroadsideTargetChanged_AnotherEquipmentsChoiceChanges_IsNotRaised()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            AutomaticOffensiveEquipment watched = NewArmableEquipment(roster);
            AutomaticOffensiveEquipment other = NewArmableEquipment(roster);
            roster.Register(watched);
            int raised = 0;
            watched.OnBroadsideTargetChanged += () => raised++;

            roster.Register(other);
            roster.FreezeAutoChoice(other, new FakeTargettable());
            roster.Unregister(other);

            Assert.That(raised, Is.EqualTo(0));
        }

        [Test]
        public void OnBroadsideTargetChanged_AfterOnDisable_IsNoLongerRelayed()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            AutomaticOffensiveEquipment equipment = NewArmableEquipment(roster);
            ShipEquipmentRig.Disable(equipment);
            int raised = 0;
            equipment.OnBroadsideTargetChanged += () => raised++;

            roster.Register(equipment);

            Assert.That(raised, Is.EqualTo(0));
        }
    }
}
