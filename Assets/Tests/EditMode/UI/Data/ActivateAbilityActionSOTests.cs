using System;
using NUnit.Framework;
using UnityEngine;

namespace SillyPirates.Tests.EditMode.UI.Data
{
    /// <summary>
    /// Readiness of the "activate ability" interaction. Spec (ActivateAbilityActionSO.CanExecute): only an
    /// IAwakable can be activated, only while awake, and never an IAutoActivatedEquipment — that equipment acts
    /// by itself and the crew only awakens it. Mostly plain fakes (CanExecute reads only these interfaces), plus
    /// the real offensive equipment: the manual OffensiveEquipment can be activated, AutomaticOffensiveEquipment never.
    /// </summary>
    public class ActivateAbilityActionSOTests : ScriptableObjectFixture
    {
        private ActivateAbilityActionSO _action;

        // The interaction range gate is switched off here so the readiness tests pin readiness only; the gate has
        // its own section below, which switches it back on.
        [SetUp]
        public void SetUp()
        {
            _action = NewSO<ActivateAbilityActionSO>();
            SetRequiresRange(_action, false);
        }

        private static void SetRequiresRange(ActivateAbilityActionSO action, bool value)
        {
            var so = new UnityEditor.SerializedObject(action);
            UnityEditor.SerializedProperty prop = so.FindProperty("_requiresInteractionRange");
            Assert.That(prop, Is.Not.Null, "_requiresInteractionRange not found: was it renamed?");
            prop.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- fakes

        private class FakeElement : IInteractableElement
        {
            public Transform Transform => null;
            public OutlinerHelper OutlinerHelper => null;
            public SelectionContextSO SelectionContext => null;
            public InteractableElementEventChannel ClickChannel => null;
            public void OnHoverEnter() { }
            public void OnHoverExit() { }
            public void OnClick() { }
        }

        private class FakeAwakable : FakeElement, IAwakable
        {
            public int MaxAwakeningPoints { get; set; }
            public int CurrentAwakeningPoints { get; set; }
            public bool IsAwake { get; set; }
            public bool IsOnCooldown { get; set; }
            public int Cooldown { get; set; }
            public void AddAwakeningPoints(int count) { }
            public void RemoveAwakeningPoints(int count) { }
            public void ConsumeAllAwakeningPoints() { }
            public Action OnAwakeningCountersChanged { get; set; }
            public Action<int> OnCooldownChanged { get; set; }
            public Action<int> OnAwakeningHoverPreview { get; set; }
        }

        private sealed class FakeAutoActivatedAwakable : FakeAwakable, IAutoActivatedEquipment { }

        // ---------------------------------------------------------------- CanExecute

        [Test]
        public void CanExecute_AwakeAwakable_ReturnsTrue()
        {
            FakeAwakable element = new FakeAwakable { IsAwake = true };

            Assert.That(_action.CanExecute(element, new FakeTurnAgent()), Is.True);
        }

        [Test]
        public void CanExecute_AsleepAwakable_ReturnsFalse()
        {
            FakeAwakable element = new FakeAwakable { IsAwake = false };

            Assert.That(_action.CanExecute(element, new FakeTurnAgent()), Is.False);
        }

        [Test]
        public void CanExecute_AwakeAutoActivatedEquipment_ReturnsFalse()
        {
            FakeAutoActivatedAwakable element = new FakeAutoActivatedAwakable { IsAwake = true };

            Assert.That(_action.CanExecute(element, new FakeTurnAgent()), Is.False);
        }

        [Test]
        public void CanExecute_ElementThatIsNotAwakable_ReturnsFalse()
        {
            Assert.That(_action.CanExecute(new FakeElement(), new FakeTurnAgent()), Is.False);
        }

        // ---------------------------------------------------------------- Real offensive equipment
        // The manual/automatic split of the offensive hierarchy, on the real components (ShipEquipmentRig runs
        // their lifecycle so AddAwakeningPoints drives the real state machine).

        private T BuildEquipment<T>(string name) where T : global::ShipEquipment =>
            ShipEquipmentRig.Build<T>(NewInactiveGameObject(name),
                                      Track(ShipEquipmentRig.NewDefaultDefinition()));

        [Test]
        public void CanExecute_AwakeManualOffensiveEquipment_ReturnsTrue()
        {
            OffensiveEquipment manual = BuildEquipment<OffensiveEquipment>("net");
            manual.AddAwakeningPoints(ShipEquipmentRig.ToAwakePoints);

            Assert.That(manual.IsAwake, Is.True);
            Assert.That(_action.CanExecute(manual, new FakeTurnAgent()), Is.True);
        }

        [Test]
        public void CanExecute_AsleepManualOffensiveEquipment_ReturnsFalse()
        {
            OffensiveEquipment manual = BuildEquipment<OffensiveEquipment>("net");

            Assert.That(_action.CanExecute(manual, new FakeTurnAgent()), Is.False);
        }

        [Test]
        public void CanExecute_AwakeAutomaticOffensiveEquipment_ReturnsFalse()
        {
            AutomaticOffensiveEquipment automatic = BuildEquipment<AutomaticOffensiveEquipment>("cannon");
            automatic.AddAwakeningPoints(ShipEquipmentRig.ToAwakePoints);

            Assert.That(automatic.IsAwake, Is.True);
            Assert.That(_action.CanExecute(automatic, new FakeTurnAgent()), Is.False);
        }

        // ---------------------------------------------------------------- Interaction range gate
        // Spec (InteractionActionSO.IsReachableBy + ActivateAbilityActionSO.CanShow comment): with
        // _requiresInteractionRange on (the default), CanExecute also needs the acting crew member within its
        // interaction range; out of range the action stays visible (CanShow ignores the range) but disabled. The
        // range never makes a not-ready action executable. A real awake manual OffensiveEquipment sits at (x,0)
        // and a GridCharacter at the origin, exactly x hexes away; no Tilemap is involved.

        private OffensiveEquipment NewEquipmentAt(int x, bool awake = true)
        {
            GridStateDataSO gridState = NewSO<GridStateDataSO>();
            OffensiveEquipment equipment = ShipEquipmentRig.Build<OffensiveEquipment>(NewInactiveGameObject("net"),
                Track(ShipEquipmentRig.NewDefaultDefinition()),
                so => so.FindProperty("_gridStateData").objectReferenceValue = gridState);
            equipment.gridPosition = new Vector3Int(x, 0, 0);
            if (awake) equipment.AddAwakeningPoints(ShipEquipmentRig.ToAwakePoints);
            Assert.That(equipment.IsAwake, Is.EqualTo(awake), "Precondition: awake state");
            return equipment;
        }

        private GridCharacter NewCrewAtOrigin(int interactionRange)
        {
            TurnAgentDataSO data = NewSO<TurnAgentDataSO>();
            var dataSo = new UnityEditor.SerializedObject(data);
            dataSo.FindProperty("_interactionRange").intValue = interactionRange;
            dataSo.ApplyModifiedPropertiesWithoutUndo();

            GridCharacter agent = NewInactiveGameObject("crew").AddComponent<GridCharacter>();
            var agentSo = new UnityEditor.SerializedObject(agent);
            agentSo.FindProperty("_agentData").objectReferenceValue = data;
            agentSo.ApplyModifiedPropertiesWithoutUndo();
            return agent;
        }

        [Test]
        public void RequiresInteractionRange_NewAction_IsOnByDefault()
        {
            ActivateAbilityActionSO fresh = NewSO<ActivateAbilityActionSO>();

            Assert.That(fresh.RequiresInteractionRange, Is.True);
        }

        [Test]
        public void CanExecute_RangeRequiredAndCrewOutOfRange_ReturnsFalse()
        {
            SetRequiresRange(_action, true);
            OffensiveEquipment equipment = NewEquipmentAt(x: 3);
            GridCharacter crew = NewCrewAtOrigin(interactionRange: 1);

            Assert.That(_action.CanExecute(equipment, crew), Is.False);
        }

        [Test]
        public void CanShow_RangeRequiredAndCrewOutOfRange_StaysTrue()
        {
            SetRequiresRange(_action, true);
            OffensiveEquipment equipment = NewEquipmentAt(x: 3);
            GridCharacter crew = NewCrewAtOrigin(interactionRange: 1);

            Assert.That(_action.CanShow(equipment, crew), Is.True);
        }

        [TestCase(0)]
        [TestCase(1)]   // boundary: exactly at the interaction range
        public void CanExecute_RangeRequiredAndCrewInRange_ReturnsTrue(int x)
        {
            SetRequiresRange(_action, true);
            OffensiveEquipment equipment = NewEquipmentAt(x);
            GridCharacter crew = NewCrewAtOrigin(interactionRange: 1);

            Assert.That(_action.CanExecute(equipment, crew), Is.True);
        }

        [Test]
        public void CanExecute_RangeRequiredInRangeButAsleep_ReturnsFalse()
        {
            SetRequiresRange(_action, true);
            OffensiveEquipment equipment = NewEquipmentAt(x: 0, awake: false);
            GridCharacter crew = NewCrewAtOrigin(interactionRange: 1);

            Assert.That(_action.CanExecute(equipment, crew), Is.False);
        }

        [Test]
        public void CanExecute_RangeRequiredAndAgentNotOnTheGrid_ReturnsFalse()
        {
            SetRequiresRange(_action, true);
            FakeAwakable element = new FakeAwakable { IsAwake = true };

            Assert.That(_action.CanExecute(element, new FakeTurnAgent()), Is.False);
        }

        [Test]
        public void CanExecute_RangeNotRequiredAndCrewOutOfRange_ReturnsTrue()
        {
            OffensiveEquipment equipment = NewEquipmentAt(x: 3);
            GridCharacter crew = NewCrewAtOrigin(interactionRange: 1);

            Assert.That(_action.CanExecute(equipment, crew), Is.True);
        }
    }
}
