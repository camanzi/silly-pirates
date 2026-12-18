using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace SillyPirates.Tests.EditMode.ShipEquipment
{
    /// <summary>
    /// The agility booster and its wiring into the ShipTurnRosterSO (ShipEquipment's OnActiveChanged hook).
    /// Spec: bonuses come from the AgilityBoosterStatsSO of its EquipmentDefinitionSO level (0 without stats or
    /// without a definition); reaching the awakening threshold puts it in the roster; OnShipTurnEnded on an awake
    /// booster spends every point and starts the cooldown of its level, at least 1 (1 without a definition, whose
    /// cooldown is 0), which takes it out of the roster; undoing the awakening takes it out too.
    ///
    /// Rig: ShipEquipmentRig (the real component with its real EquipmentStateMachine, lifecycle by reflection).
    /// Every booster has a Utility definition with ToAwakePoints, except the tests of the missing definition.
    /// </summary>
    public class AgilityBoosterEquipmentTests : ScriptableObjectFixture
    {
        private const int ToAwakePoints = 3;

        private ShipTurnRosterSO _roster;

        [SetUp]
        public void SetUp() => _roster = NewSO<ShipTurnRosterSO>();

        private AgilityBoosterStatsSO NewStats(int flat, float percentage)
        {
            AgilityBoosterStatsSO stats = NewSO<AgilityBoosterStatsSO>();
            SerializedObject so = new SerializedObject(stats);
            so.FindProperty("_flatAgilityBonus").intValue = flat;
            so.FindProperty("_percentageAgilityBonus").floatValue = percentage;
            so.ApplyModifiedPropertiesWithoutUndo();
            return stats;
        }

        /// <summary>A Utility definition whose levels carry no ability, the given stats and ToAwakePoints.</summary>
        private EquipmentDefinitionSO NewDefinition(params (AgilityBoosterStatsSO stats, int cooldown)[] levels)
        {
            EquipmentDefinitionSO definition = NewSO<EquipmentDefinitionSO>();
            var entries = new EquipmentLevel[levels.Length];
            for (int i = 0; i < levels.Length; i++)
                entries[i] = new EquipmentLevel(null, levels[i].stats, ToAwakePoints, levels[i].cooldown);
            definition.Configure(EquipmentType.Utility, entries);
            return definition;
        }

        /// <summary>A one-level booster with <paramref name="stats"/> and a 1-turn cooldown.</summary>
        private AgilityBoosterEquipment NewBooster(AgilityBoosterStatsSO stats) =>
            NewLeveledBooster(NewDefinition((stats, 1)));

        /// <summary>Leveled booster: everything comes from <paramref name="definition"/> at <paramref name="startingLevel"/>.</summary>
        private AgilityBoosterEquipment NewLeveledBooster(EquipmentDefinitionSO definition, int startingLevel = 1) =>
            ShipEquipmentRig.Build<AgilityBoosterEquipment>(NewInactiveGameObject("Booster"), definition, so =>
            {
                so.FindProperty("_startingLevel").intValue = startingLevel;
                so.FindProperty("_shipTurnRoster").objectReferenceValue = _roster;
            });

        /// <summary>A booster with no definition: expects the error ShipEquipment logs in Awake.</summary>
        private AgilityBoosterEquipment NewBoosterWithoutDefinition()
        {
            LogAssert.Expect(LogType.Error, ShipEquipmentRig.MissingDefinitionError);
            return ShipEquipmentRig.Build<AgilityBoosterEquipment>(NewInactiveGameObject("Booster"), null,
                so => so.FindProperty("_shipTurnRoster").objectReferenceValue = _roster);
        }

        private static void Enable(AgilityBoosterEquipment booster) => ShipEquipmentRig.Enable(booster);

        private static void Disable(AgilityBoosterEquipment booster) => ShipEquipmentRig.Disable(booster);

        // ---------------------------------------------------------------- Bonuses

        [Test]
        public void GetFlatAgilityBonus_WithStats_ReturnsTheStatsValue()
        {
            AgilityBoosterEquipment booster = NewBooster(NewStats(flat: 25, percentage: 0f));

            Assert.That(booster.GetFlatAgilityBonus(), Is.EqualTo(25));
        }

        [Test]
        public void GetPercentageAgilityBonus_WithStats_ReturnsTheStatsValue()
        {
            AgilityBoosterEquipment booster = NewBooster(NewStats(flat: 0, percentage: 15f));

            Assert.That(booster.GetPercentageAgilityBonus(), Is.EqualTo(15f).Within(0.0001f));
        }

        [Test]
        public void GetFlatAgilityBonus_Leveled_ReturnsTheStatsOfTheStartingLevel()
        {
            EquipmentDefinitionSO definition = NewDefinition((NewStats(10, 0f), 2), (NewStats(30, 0f), 2));

            AgilityBoosterEquipment booster = NewLeveledBooster(definition, startingLevel: 2);

            Assert.That(booster.GetFlatAgilityBonus(), Is.EqualTo(30));
        }

        [Test]
        public void GetFlatAgilityBonus_WithoutStats_ReturnsZero()
        {
            AgilityBoosterEquipment booster = NewBooster(null);

            Assert.That(booster.GetFlatAgilityBonus(), Is.EqualTo(0));
        }

        [Test]
        public void GetPercentageAgilityBonus_WithoutStats_ReturnsZero()
        {
            AgilityBoosterEquipment booster = NewBooster(null);

            Assert.That(booster.GetPercentageAgilityBonus(), Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void GetFlatAgilityBonus_WithoutDefinition_ReturnsZero()
        {
            AgilityBoosterEquipment booster = NewBoosterWithoutDefinition();

            Assert.That(booster.GetFlatAgilityBonus(), Is.EqualTo(0));
        }

        // ---------------------------------------------------------------- Awakening ↔ roster

        [Test]
        public void Start_FreshBooster_IsNotInTheRoster()
        {
            AgilityBoosterEquipment booster = NewBooster(NewStats(20, 0f));

            Assert.That(booster.IsAwake, Is.False);
            Assert.That(_roster.Contains(booster), Is.False);
        }

        [Test]
        public void AddAwakeningPoints_BelowThreshold_DoesNotRegister()
        {
            AgilityBoosterEquipment booster = NewBooster(NewStats(20, 0f));

            booster.AddAwakeningPoints(ToAwakePoints - 1);

            Assert.That(_roster.Contains(booster), Is.False);
        }

        [Test]
        public void AddAwakeningPoints_ReachingThreshold_RegistersInTheRoster()
        {
            AgilityBoosterEquipment booster = NewBooster(NewStats(20, 0f));

            booster.AddAwakeningPoints(ToAwakePoints);

            Assert.That(booster.IsAwake, Is.True);
            Assert.That(_roster.Contains(booster), Is.True);
        }

        [Test]
        public void RemoveAwakeningPoints_UndoingTheAwakening_UnregistersFromTheRoster()
        {
            AgilityBoosterEquipment booster = NewBooster(NewStats(20, 0f));
            booster.AddAwakeningPoints(ToAwakePoints);

            booster.RemoveAwakeningPoints(1);

            Assert.That(booster.IsAwake, Is.False);
            Assert.That(_roster.Contains(booster), Is.False);
        }

        [Test]
        public void OnDisable_WhileAwake_UnregistersFromTheRoster()
        {
            AgilityBoosterEquipment booster = NewBooster(NewStats(20, 0f));
            booster.AddAwakeningPoints(ToAwakePoints);

            Disable(booster);

            Assert.That(_roster.Contains(booster), Is.False);
        }

        [Test]
        public void OnEnable_ReEnabledWhileStillAwake_RegistersAgain()
        {
            AgilityBoosterEquipment booster = NewBooster(NewStats(20, 0f));
            booster.AddAwakeningPoints(ToAwakePoints);
            Disable(booster);

            Enable(booster);

            Assert.That(_roster.Contains(booster), Is.True);
        }

        /// <summary>OnDisable unsubscribes from OnActiveChanged: a disabled booster that awakens stays out.</summary>
        [Test]
        public void AddAwakeningPoints_AfterOnDisable_DoesNotRegister()
        {
            AgilityBoosterEquipment booster = NewBooster(NewStats(20, 0f));
            Disable(booster);

            booster.AddAwakeningPoints(ToAwakePoints);

            Assert.That(_roster.Contains(booster), Is.False);
        }

        // ---------------------------------------------------------------- OnShipTurnEnded

        [Test]
        public void OnShipTurnEnded_Awake_StartsTheCooldownOfTheLevel()
        {
            AgilityBoosterEquipment booster = NewLeveledBooster(NewDefinition((NewStats(20, 0f), 3)));
            booster.AddAwakeningPoints(ToAwakePoints);

            booster.OnShipTurnEnded();

            Assert.That(booster.IsOnCooldown, Is.True);
            Assert.That(booster.Cooldown, Is.EqualTo(3));
        }

        [Test]
        public void OnShipTurnEnded_StartingLevelTwo_StartsTheCooldownOfLevelTwo()
        {
            EquipmentDefinitionSO definition = NewDefinition((NewStats(20, 0f), 2), (NewStats(20, 0f), 4));
            AgilityBoosterEquipment booster = NewLeveledBooster(definition, startingLevel: 2);
            booster.AddAwakeningPoints(ToAwakePoints);

            booster.OnShipTurnEnded();

            Assert.That(booster.Cooldown, Is.EqualTo(4));
        }

        /// <summary>With 0 the booster would never leave the active state, and would boost forever.</summary>
        [Test]
        public void OnShipTurnEnded_LevelCooldownZero_CooldownIsOneTurn()
        {
            AgilityBoosterEquipment booster = NewLeveledBooster(NewDefinition((NewStats(20, 0f), 0)));
            booster.AddAwakeningPoints(ToAwakePoints);

            booster.OnShipTurnEnded();

            Assert.That(booster.IsOnCooldown, Is.True);
            Assert.That(booster.Cooldown, Is.EqualTo(1));
        }

        [Test]
        public void OnShipTurnEnded_Awake_ConsumesEveryAwakeningPoint()
        {
            AgilityBoosterEquipment booster = NewBooster(NewStats(20, 0f));
            booster.AddAwakeningPoints(ToAwakePoints);

            booster.OnShipTurnEnded();

            Assert.That(booster.CurrentAwakeningPoints, Is.EqualTo(0));
        }

        [Test]
        public void OnShipTurnEnded_Awake_UnregistersFromTheRoster()
        {
            AgilityBoosterEquipment booster = NewBooster(NewStats(20, 0f));
            booster.AddAwakeningPoints(ToAwakePoints);

            booster.OnShipTurnEnded();

            Assert.That(booster.IsAwake, Is.False);
            Assert.That(_roster.Contains(booster), Is.False);
        }

        /// <summary>Without a definition CooldownTurns is 0: the booster must still leave the active state.</summary>
        [Test]
        public void OnShipTurnEnded_AwakeWithoutDefinition_CooldownIsOneTurn()
        {
            AgilityBoosterEquipment booster = NewBoosterWithoutDefinition();
            booster.AddAwakeningPoints(global::ShipEquipment.FallbackAwakeningPoints);

            booster.OnShipTurnEnded();

            Assert.That(booster.IsOnCooldown, Is.True);
            Assert.That(booster.Cooldown, Is.EqualTo(1));
        }

        [Test]
        public void OnShipTurnEnded_NotAwake_LeavesPointsAndStateUntouched()
        {
            AgilityBoosterEquipment booster = NewBooster(NewStats(20, 0f));
            booster.AddAwakeningPoints(ToAwakePoints - 1);

            booster.OnShipTurnEnded();

            Assert.That(booster.CurrentAwakeningPoints, Is.EqualTo(ToAwakePoints - 1));
            Assert.That(booster.IsOnCooldown, Is.False);
        }

        /// <summary>The real path: the roster notifies, the booster leaves the roster from inside the call.</summary>
        [Test]
        public void RosterNotifyShipTurnEnded_TwoAwakeBoosters_BothGoOnCooldownAndLeaveTheRoster()
        {
            AgilityBoosterEquipment first = NewBooster(NewStats(20, 0f));
            AgilityBoosterEquipment second = NewBooster(NewStats(10, 0f));
            first.AddAwakeningPoints(ToAwakePoints);
            second.AddAwakeningPoints(ToAwakePoints);

            _roster.NotifyShipTurnEnded();

            Assert.That(first.IsOnCooldown, Is.True, "first booster");
            Assert.That(second.IsOnCooldown, Is.True, "second booster");
            Assert.That(_roster.Participants, Is.Empty);
        }
    }
}
