using System;
using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.ShipEquipment
{
    /// <summary>
    /// When a dormant equipment "snores". Spec (EquipmentSleepVFX.ShouldSnore): only while the equipment is neither
    /// awake nor cooling down, and never during the ship's turn; no IAwakable means no snoring. The particle system
    /// itself (Play/Stop, the rising cubes) is a VFX and deliberately not tested.
    /// </summary>
    public class EquipmentSleepVFXTests
    {
        private sealed class FakeAwakable : IAwakable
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

        /// <summary>Every combination of the three gates: only the all-clear row snores.</summary>
        [TestCase(false, false, false, true)]
        [TestCase(true, false, false, false)]   // awake
        [TestCase(false, true, false, false)]   // cooling down
        [TestCase(false, false, true, false)]   // ship's turn
        [TestCase(true, true, false, false)]
        [TestCase(true, false, true, false)]
        [TestCase(false, true, true, false)]
        [TestCase(true, true, true, false)]
        public void ShouldSnore_AwakeCooldownShipTurn_IsTrueOnlyWhenDormantAndNotShipTurn(
            bool isAwake, bool isOnCooldown, bool isShipTurn, bool expected)
        {
            var awakable = new FakeAwakable { IsAwake = isAwake, IsOnCooldown = isOnCooldown };

            bool result = EquipmentSleepVFX.ShouldSnore(awakable, isShipTurn);

            Assert.That(result, Is.EqualTo(expected));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ShouldSnore_NullAwakable_IsFalse(bool isShipTurn)
        {
            Assert.That(EquipmentSleepVFX.ShouldSnore(null, isShipTurn), Is.False);
        }
    }
}
