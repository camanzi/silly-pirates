using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.ShipEquipment.Data
{
    /// <summary>
    /// The definition is a read-only list of 1-based levels. Spec: MaxLevel is the number of levels; TryGetLevel
    /// delegates to EquipmentLevelUtils.TryResolve (clamped, false with no levels); Configure replaces the levels.
    /// </summary>
    public class EquipmentDefinitionSOTests : ScriptableObjectFixture
    {
        private static EquipmentLevel LevelWithCooldown(int cooldown) => new EquipmentLevel(null, null, 1, cooldown);

        [Test]
        public void MaxLevel_NewDefinition_IsZero()
        {
            Assert.That(NewSO<EquipmentDefinitionSO>().MaxLevel, Is.EqualTo(0));
        }

        [Test]
        public void TryGetLevel_NoLevels_ReturnsFalse()
        {
            EquipmentDefinitionSO definition = NewSO<EquipmentDefinitionSO>();

            Assert.That(definition.TryGetLevel(1, out _, out int resolved), Is.False);
            Assert.That(resolved, Is.EqualTo(0));
        }

        [TestCase(2, 2, 20)]
        [TestCase(9, 3, 30)]
        [TestCase(0, 1, 10)]
        public void TryGetLevel_ThreeLevels_ReturnsTheClampedOneBasedEntry(int requested, int expectedLevel, int expectedCooldown)
        {
            EquipmentDefinitionSO definition = NewSO<EquipmentDefinitionSO>();
            definition.Configure(EquipmentType.Offensive,
                new[] { LevelWithCooldown(10), LevelWithCooldown(20), LevelWithCooldown(30) });

            bool found = definition.TryGetLevel(requested, out EquipmentLevel level, out int resolved);

            Assert.That(found, Is.True);
            Assert.That(resolved, Is.EqualTo(expectedLevel));
            Assert.That(level.Cooldown, Is.EqualTo(expectedCooldown));
        }

        [Test]
        public void Configure_Twice_ReplacesTheLevelsAndType()
        {
            EquipmentDefinitionSO definition = NewSO<EquipmentDefinitionSO>();
            definition.Configure(EquipmentType.Offensive, new[] { LevelWithCooldown(1), LevelWithCooldown(2) });

            definition.Configure(EquipmentType.Utility, new[] { LevelWithCooldown(7) });

            Assert.That(definition.MaxLevel, Is.EqualTo(1));
            Assert.That(definition.Levels[0].Cooldown, Is.EqualTo(7));
            Assert.That(definition.EquipmentType, Is.EqualTo(EquipmentType.Utility));
        }

        [Test]
        public void Configure_NullLevels_LeavesNoLevels()
        {
            EquipmentDefinitionSO definition = NewSO<EquipmentDefinitionSO>();
            definition.Configure(EquipmentType.Offensive, new[] { LevelWithCooldown(1) });

            definition.Configure(EquipmentType.Offensive, null);

            Assert.That(definition.MaxLevel, Is.EqualTo(0));
        }
    }
}
