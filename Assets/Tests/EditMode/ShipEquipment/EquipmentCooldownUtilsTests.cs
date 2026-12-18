using System;
using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.ShipEquipment
{
    /// <summary>
    /// The common closing of an equipment's action. Spec (EquipmentCooldownUtils.ConsumeAndStartCooldown): a caster
    /// that is not IAwakable is ignored; an IAwakable has every awakening point consumed and its Cooldown set to its
    /// IEquipmentStats.CooldownTurns, or to 0 when it does not expose IEquipmentStats.
    /// </summary>
    public class EquipmentCooldownUtilsTests
    {
        private class FakeAwakable : IAwakable
        {
            public int ConsumeCalls;
            public int CooldownSets;
            private int _cooldown = -1;

            public int MaxAwakeningPoints => 3;
            public int CurrentAwakeningPoints { get; private set; } = 3;
            public bool IsAwake => true;
            public bool IsOnCooldown => false;

            public int Cooldown
            {
                get => _cooldown;
                set { _cooldown = value; CooldownSets++; }
            }

            public void AddAwakeningPoints(int count) { }
            public void RemoveAwakeningPoints(int count) { }

            public void ConsumeAllAwakeningPoints()
            {
                ConsumeCalls++;
                CurrentAwakeningPoints = 0;
            }

            public Action OnAwakeningCountersChanged { get; set; }
            public Action<int> OnCooldownChanged { get; set; }
            public Action<int> OnAwakeningHoverPreview { get; set; }
        }

        private class FakeLeveledEquipment : FakeAwakable, IEquipmentStats
        {
            public FakeLeveledEquipment(int cooldownTurns) => CooldownTurns = cooldownTurns;

            public EquipmentType EquipmentType => EquipmentType.Offensive;
            public EquipmentStatsSO StatsConfig => null;
            public int CooldownTurns { get; }
        }

        [Test]
        public void ConsumeAndStartCooldown_WithStats_ConsumesEveryPoint()
        {
            var caster = new FakeLeveledEquipment(cooldownTurns: 2);

            EquipmentCooldownUtils.ConsumeAndStartCooldown(caster);

            Assert.That(caster.ConsumeCalls, Is.EqualTo(1));
            Assert.That(caster.CurrentAwakeningPoints, Is.EqualTo(0));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(4)]
        public void ConsumeAndStartCooldown_WithStats_SetsTheCooldownTurns(int cooldownTurns)
        {
            var caster = new FakeLeveledEquipment(cooldownTurns);

            EquipmentCooldownUtils.ConsumeAndStartCooldown(caster);

            Assert.That(caster.Cooldown, Is.EqualTo(cooldownTurns));
            Assert.That(caster.CooldownSets, Is.EqualTo(1));
        }

        [Test]
        public void ConsumeAndStartCooldown_AwakableWithoutStats_ConsumesAndSetsCooldownZero()
        {
            var caster = new FakeAwakable();

            EquipmentCooldownUtils.ConsumeAndStartCooldown(caster);

            Assert.That(caster.ConsumeCalls, Is.EqualTo(1));
            Assert.That(caster.Cooldown, Is.EqualTo(0));
        }

        [Test]
        public void ConsumeAndStartCooldown_NotAwakable_DoesNothing()
        {
            Assert.That(() => EquipmentCooldownUtils.ConsumeAndStartCooldown(new object()), Throws.Nothing);
        }

        [Test]
        public void ConsumeAndStartCooldown_Null_DoesNothing()
        {
            Assert.That(() => EquipmentCooldownUtils.ConsumeAndStartCooldown(null), Throws.Nothing);
        }
    }
}
