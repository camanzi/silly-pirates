using System.Collections.Generic;
using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Ship.Broadside
{
    /// <summary>
    /// The armed-equipment roster and its frozen target choices. Spec (BroadsideRosterSO + plan 1.5):
    /// Register arms with no choice (re-registering keeps the place, drops the choice) and raises;
    /// FreezeAutoChoice sets an Auto choice only when there is none and never raises (a rebuild must not trigger a
    /// rebuild); SetOverrideTarget / ClearOverrideTarget raise; ResetForNewCombat clears and raises.
    ///
    /// A fresh roster per test (the project asset is a CombatSession resettable). Equipment are real
    /// AutomaticOffensiveEquipment components on inactive GameObjects: only their identity is used, no lifecycle runs.
    /// </summary>
    public class BroadsideRosterSOTests : ScriptableObjectFixture
    {
        private BroadsideRosterSO _roster;
        private int _changedCount;

        [SetUp]
        public void SetUp()
        {
            _roster = NewSO<BroadsideRosterSO>();
            _changedCount = 0;
            _roster.OnRosterChanged += CountChange;
        }

        [TearDown]
        public void TearDown()
        {
            if (_roster != null) _roster.OnRosterChanged -= CountChange;
        }

        private void CountChange() => _changedCount++;

        private AutomaticOffensiveEquipment NewEquipment(string name = "cannon") =>
            NewInactiveGameObject(name).AddComponent<AutomaticOffensiveEquipment>();

        private BroadsideTargetChoice ChoiceOf(AutomaticOffensiveEquipment equipment)
        {
            Assert.That(_roster.TryGetChoice(equipment, out BroadsideTargetChoice choice), Is.True, "equipment should be armed");
            return choice;
        }

        // ---------------------------------------------------------------- Register / Unregister

        [Test]
        public void Register_NewEquipment_ArmsItWithNoChoiceAndRaisesOnce()
        {
            AutomaticOffensiveEquipment cannon = NewEquipment();

            _roster.Register(cannon);

            Assert.That(_roster.Contains(cannon), Is.True);
            Assert.That(ChoiceOf(cannon).Source, Is.EqualTo(BroadsideChoiceSource.None));
            Assert.That(_changedCount, Is.EqualTo(1));
        }

        [Test]
        public void Register_Null_DoesNothing()
        {
            _roster.Register(null);

            Assert.That(_roster.Entries, Is.Empty);
            Assert.That(_changedCount, Is.EqualTo(0));
        }

        [Test]
        public void Register_AlreadyArmed_KeepsItsPlaceButDropsItsChoice()
        {
            AutomaticOffensiveEquipment first = NewEquipment("first");
            AutomaticOffensiveEquipment second = NewEquipment("second");
            _roster.Register(first);
            _roster.Register(second);
            _roster.FreezeAutoChoice(first, new FakeTargettable());
            _changedCount = 0;

            _roster.Register(first);

            Assert.That(_roster.Entries[0].Equipment, Is.SameAs(first));
            Assert.That(_roster.Entries[1].Equipment, Is.SameAs(second));
            Assert.That(_roster.Entries, Has.Count.EqualTo(2));
            Assert.That(ChoiceOf(first).Source, Is.EqualTo(BroadsideChoiceSource.None));
            Assert.That(_changedCount, Is.EqualTo(1));
        }

        [Test]
        public void Unregister_Armed_RemovesItAndRaises()
        {
            AutomaticOffensiveEquipment cannon = NewEquipment();
            _roster.Register(cannon);
            _changedCount = 0;

            _roster.Unregister(cannon);

            Assert.That(_roster.Contains(cannon), Is.False);
            Assert.That(_changedCount, Is.EqualTo(1));
        }

        [Test]
        public void Unregister_NotArmed_DoesNotRaise()
        {
            _roster.Unregister(NewEquipment());

            Assert.That(_changedCount, Is.EqualTo(0));
        }

        [Test]
        public void TryGetChoice_NotArmed_ReturnsFalseAndNone()
        {
            bool found = _roster.TryGetChoice(NewEquipment(), out BroadsideTargetChoice choice);

            Assert.That(found, Is.False);
            Assert.That(choice.HasChoice, Is.False);
        }

        // ---------------------------------------------------------------- FreezeAutoChoice

        [Test]
        public void FreezeAutoChoice_NoChoiceYet_FreezesAnAutoChoiceWithoutRaising()
        {
            AutomaticOffensiveEquipment cannon = NewEquipment();
            var target = new FakeTargettable();
            _roster.Register(cannon);
            _changedCount = 0;

            bool frozen = _roster.FreezeAutoChoice(cannon, target);

            Assert.That(frozen, Is.True);
            Assert.That(ChoiceOf(cannon).Source, Is.EqualTo(BroadsideChoiceSource.Auto));
            Assert.That(ChoiceOf(cannon).Target, Is.SameAs(target));
            Assert.That(_changedCount, Is.EqualTo(0));
        }

        [Test]
        public void FreezeAutoChoice_AlreadyFrozen_KeepsTheOriginalChoice()
        {
            AutomaticOffensiveEquipment cannon = NewEquipment();
            var original = new FakeTargettable("original");
            _roster.Register(cannon);
            _roster.FreezeAutoChoice(cannon, original);

            bool frozen = _roster.FreezeAutoChoice(cannon, new FakeTargettable("other"));

            Assert.That(frozen, Is.False);
            Assert.That(ChoiceOf(cannon).Target, Is.SameAs(original));
        }

        [Test]
        public void FreezeAutoChoice_OverrideChoice_IsNotOverwritten()
        {
            AutomaticOffensiveEquipment cannon = NewEquipment();
            var overridden = new FakeTargettable("override");
            _roster.Register(cannon);
            _roster.SetOverrideTarget(cannon, overridden);

            bool frozen = _roster.FreezeAutoChoice(cannon, new FakeTargettable("auto"));

            Assert.That(frozen, Is.False);
            Assert.That(ChoiceOf(cannon).Source, Is.EqualTo(BroadsideChoiceSource.Override));
            Assert.That(ChoiceOf(cannon).Target, Is.SameAs(overridden));
        }

        [Test]
        public void FreezeAutoChoice_NotArmed_ReturnsFalse()
        {
            Assert.That(_roster.FreezeAutoChoice(NewEquipment(), new FakeTargettable()), Is.False);
        }

        [Test]
        public void FreezeAutoChoice_NullTarget_ReturnsFalseAndLeavesNoChoice()
        {
            AutomaticOffensiveEquipment cannon = NewEquipment();
            _roster.Register(cannon);

            bool frozen = _roster.FreezeAutoChoice(cannon, null);

            Assert.That(frozen, Is.False);
            Assert.That(ChoiceOf(cannon).HasChoice, Is.False);
        }

        // ---------------------------------------------------------------- Override

        [Test]
        public void SetOverrideTarget_OverAnAutoChoice_SetsOverrideAndRaises()
        {
            AutomaticOffensiveEquipment cannon = NewEquipment();
            var overridden = new FakeTargettable("override");
            _roster.Register(cannon);
            _roster.FreezeAutoChoice(cannon, new FakeTargettable("auto"));
            _changedCount = 0;

            bool set = _roster.SetOverrideTarget(cannon, overridden);

            Assert.That(set, Is.True);
            Assert.That(ChoiceOf(cannon).Source, Is.EqualTo(BroadsideChoiceSource.Override));
            Assert.That(ChoiceOf(cannon).Target, Is.SameAs(overridden));
            Assert.That(_changedCount, Is.EqualTo(1));
        }

        [Test]
        public void SetOverrideTarget_NotArmedOrNullTarget_ReturnsFalseWithoutRaising()
        {
            AutomaticOffensiveEquipment armed = NewEquipment("armed");
            _roster.Register(armed);
            _changedCount = 0;

            bool notArmed = _roster.SetOverrideTarget(NewEquipment("idle"), new FakeTargettable());
            bool nullTarget = _roster.SetOverrideTarget(armed, null);

            Assert.That(notArmed, Is.False);
            Assert.That(nullTarget, Is.False);
            Assert.That(_changedCount, Is.EqualTo(0));
        }

        [Test]
        public void ClearOverrideTarget_OverrideChoice_ResetsToNoneAndRaises()
        {
            AutomaticOffensiveEquipment cannon = NewEquipment();
            _roster.Register(cannon);
            _roster.SetOverrideTarget(cannon, new FakeTargettable());
            _changedCount = 0;

            bool cleared = _roster.ClearOverrideTarget(cannon);

            Assert.That(cleared, Is.True);
            Assert.That(ChoiceOf(cannon).Source, Is.EqualTo(BroadsideChoiceSource.None));
            Assert.That(_changedCount, Is.EqualTo(1));
        }

        [Test]
        public void ClearOverrideTarget_AutoChoice_IsLeftAloneWithoutRaising()
        {
            AutomaticOffensiveEquipment cannon = NewEquipment();
            var auto = new FakeTargettable();
            _roster.Register(cannon);
            _roster.FreezeAutoChoice(cannon, auto);
            _changedCount = 0;

            bool cleared = _roster.ClearOverrideTarget(cannon);

            Assert.That(cleared, Is.False);
            Assert.That(ChoiceOf(cannon).Target, Is.SameAs(auto));
            Assert.That(_changedCount, Is.EqualTo(0));
        }

        // ---------------------------------------------------------------- Reset / copy

        [Test]
        public void ResetForNewCombat_ArmedEquipment_ClearsAndRaises()
        {
            _roster.Register(NewEquipment("a"));
            _roster.Register(NewEquipment("b"));
            _changedCount = 0;

            _roster.ResetForNewCombat();

            Assert.That(_roster.Entries, Is.Empty);
            Assert.That(_changedCount, Is.EqualTo(1));
        }

        [Test]
        public void CopyEntries_ExistingResults_AreReplacedBySnapshotInOrder()
        {
            AutomaticOffensiveEquipment a = NewEquipment("a");
            AutomaticOffensiveEquipment b = NewEquipment("b");
            _roster.Register(a);
            _roster.Register(b);
            var results = new List<BroadsideEntry> { new BroadsideEntry(null) };

            _roster.CopyEntries(results);
            _roster.Unregister(a);

            Assert.That(results, Has.Count.EqualTo(2), "a snapshot: later changes do not leak in");
            Assert.That(results[0].Equipment, Is.SameAs(a));
            Assert.That(results[1].Equipment, Is.SameAs(b));
        }
    }
}
