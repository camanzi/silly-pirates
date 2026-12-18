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
                Track(ShipEquipmentRig.NewDefaultDefinition(EquipmentType.Offensive)),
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
    }
}
