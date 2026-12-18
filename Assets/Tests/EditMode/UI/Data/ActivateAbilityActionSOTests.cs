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

        [SetUp]
        public void SetUp() => _action = NewSO<ActivateAbilityActionSO>();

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
                                      Track(ShipEquipmentRig.NewDefaultDefinition(EquipmentType.Offensive)));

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
    }
}
