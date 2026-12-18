using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SillyPirates.Tests.EditMode.ShipEquipment
{
    /// <summary>
    /// The pure level logic of ship equipment. Spec (EquipmentLevelUtils): levels are 1-based (level n is
    /// Levels[n - 1]); a requested level is clamped into [1, count], and resolves to 0 / failure when there are no
    /// levels. Validation appends without clearing: no levels is an Error at level 0; per level, a missing ability
    /// (when required), AwakeningPoints &lt; 1, a negative Cooldown, stats of the wrong category or of the wrong
    /// class are Errors; missing stats (when a class is required) and a visual with non-trigger colliders are
    /// Warnings; a starting level out of range is a Warning at level 0, except when there are no levels.
    /// </summary>
    public class EquipmentLevelUtilsTests : ScriptableObjectFixture
    {
        private readonly List<EquipmentLevelIssue> _issues = new();

        [SetUp]
        public void SetUp() => _issues.Clear();

        private AbilityBase NewAbility() => NewSO<ShootWithEquipmentAbility>();

        private static EquipmentLevel Level(int cooldown, AbilityBase ability = null, EquipmentStatsSO stats = null,
                                            int awakeningPoints = 1, GameObject visual = null) =>
            new EquipmentLevel(ability, stats, awakeningPoints, cooldown, visual);

        /// <summary>A level that passes every rule for an Offensive equipment requiring an ability and any stats.</summary>
        private EquipmentLevel ValidOffensiveLevel() =>
            Level(cooldown: 2, ability: NewAbility(), stats: NewSO<OffensiveEquipmentStatsSO>(), awakeningPoints: 3);

        private void ValidateOffensive(in EquipmentLevel level, int levelNumber = 1, bool requiresAbility = true,
                                       System.Type requiredStatsType = null) =>
            EquipmentLevelUtils.ValidateLevel(level, levelNumber, EquipmentType.Offensive, requiresAbility,
                                              requiredStatsType, _issues);

        // ---------------------------------------------------------------- ClampLevel / IsInRange

        [TestCase(1, 3, 1)]
        [TestCase(2, 3, 2)]
        [TestCase(3, 3, 3)]
        [TestCase(0, 3, 1)]
        [TestCase(-5, 3, 1)]
        [TestCase(4, 3, 3)]
        [TestCase(99, 3, 3)]
        [TestCase(1, 1, 1)]
        public void ClampLevel_WithLevels_ClampsIntoOneToCount(int level, int count, int expected)
        {
            Assert.That(EquipmentLevelUtils.ClampLevel(level, count), Is.EqualTo(expected));
        }

        [TestCase(1, 0)]
        [TestCase(5, 0)]
        [TestCase(-1, 0)]
        [TestCase(1, -2)]
        public void ClampLevel_NoLevels_ReturnsZero(int level, int count)
        {
            Assert.That(EquipmentLevelUtils.ClampLevel(level, count), Is.EqualTo(0));
        }

        [TestCase(1, 3, true)]
        [TestCase(3, 3, true)]
        [TestCase(0, 3, false)]
        [TestCase(-1, 3, false)]
        [TestCase(4, 3, false)]
        [TestCase(1, 0, false)]
        public void IsInRange_ReturnsWhetherTheLevelIsOneBasedWithinCount(int level, int count, bool expected)
        {
            Assert.That(EquipmentLevelUtils.IsInRange(level, count), Is.EqualTo(expected));
        }

        // ---------------------------------------------------------------- TryResolve

        [Test]
        public void TryResolve_NullList_FailsWithLevelZero()
        {
            bool resolved = EquipmentLevelUtils.TryResolve(null, 1, out EquipmentLevel level, out int resolvedLevel);

            Assert.That(resolved, Is.False);
            Assert.That(resolvedLevel, Is.EqualTo(0));
            Assert.That(level.Cooldown, Is.EqualTo(0));
            Assert.That(level.Ability, Is.Null);
        }

        [Test]
        public void TryResolve_EmptyList_FailsWithLevelZero()
        {
            bool resolved = EquipmentLevelUtils.TryResolve(new List<EquipmentLevel>(), 1, out _, out int resolvedLevel);

            Assert.That(resolved, Is.False);
            Assert.That(resolvedLevel, Is.EqualTo(0));
        }

        // Each level's cooldown is a marker for its index: cooldown 10 + index.
        [TestCase(1, 1, 10)]
        [TestCase(2, 2, 11)]
        [TestCase(3, 3, 12)]
        [TestCase(0, 1, 10)]
        [TestCase(-3, 1, 10)]
        [TestCase(4, 3, 12)]
        public void TryResolve_ThreeLevels_MapsTheOneBasedLevelToItsClampedEntry(int requested, int expectedLevel,
                                                                                int expectedCooldown)
        {
            var levels = new List<EquipmentLevel> { Level(10), Level(11), Level(12) };

            bool resolved = EquipmentLevelUtils.TryResolve(levels, requested, out EquipmentLevel level, out int resolvedLevel);

            Assert.That(resolved, Is.True);
            Assert.That(resolvedLevel, Is.EqualTo(expectedLevel));
            Assert.That(level.Cooldown, Is.EqualTo(expectedCooldown));
        }

        /// <summary>An entry left blank in the Inspector (all references null) still resolves: validation reports it.</summary>
        [Test]
        public void TryResolve_BlankEntry_ResolvesWithNullReferences()
        {
            var levels = new List<EquipmentLevel> { default };

            bool resolved = EquipmentLevelUtils.TryResolve(levels, 1, out EquipmentLevel level, out int resolvedLevel);

            Assert.That(resolved, Is.True);
            Assert.That(resolvedLevel, Is.EqualTo(1));
            Assert.That(level.Ability, Is.Null);
            Assert.That(level.Stats, Is.Null);
            Assert.That(level.VisualPrefab, Is.Null);
        }

        // ---------------------------------------------------------------- ValidateLevels

        [Test]
        public void ValidateLevels_NullList_ReportsOneSetupError()
        {
            EquipmentLevelUtils.ValidateLevels(EquipmentType.Offensive, null, true, null, _issues);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Level, Is.EqualTo(0));
        }

        [Test]
        public void ValidateLevels_EmptyList_ReportsOneSetupError()
        {
            EquipmentLevelUtils.ValidateLevels(EquipmentType.Offensive, new List<EquipmentLevel>(), true, null, _issues);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Level, Is.EqualTo(0));
        }

        [Test]
        public void ValidateLevels_AllLevelsValid_ReportsNothing()
        {
            var levels = new List<EquipmentLevel> { ValidOffensiveLevel(), ValidOffensiveLevel() };

            EquipmentLevelUtils.ValidateLevels(EquipmentType.Offensive, levels, true, null, _issues);

            Assert.That(_issues, Is.Empty);
        }

        [Test]
        public void ValidateLevels_SecondLevelBroken_ReportsItAsLevelTwo()
        {
            var levels = new List<EquipmentLevel> { ValidOffensiveLevel(), Level(cooldown: -1, ability: NewAbility()) };

            EquipmentLevelUtils.ValidateLevels(EquipmentType.Offensive, levels, true, null, _issues);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].Level, Is.EqualTo(2));
        }

        [Test]
        public void ValidateLevels_ExistingIssues_AppendsWithoutClearing()
        {
            var existing = new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Warning, 0, "pre-existing");
            _issues.Add(existing);

            EquipmentLevelUtils.ValidateLevels(EquipmentType.Offensive, null, true, null, _issues);

            Assert.That(_issues, Has.Count.EqualTo(2));
            Assert.That(_issues[0].Message, Is.EqualTo("pre-existing"));
        }

        /// <summary>A blank entry with a required ability: no ability and AwakeningPoints 0, two errors.</summary>
        [Test]
        public void ValidateLevels_BlankEntry_ReportsMissingAbilityAndAwakeningPoints()
        {
            var levels = new List<EquipmentLevel> { default };

            EquipmentLevelUtils.ValidateLevels(EquipmentType.Offensive, levels, true, null, _issues);

            Assert.That(_issues, Has.Count.EqualTo(2));
            Assert.That(_issues, Has.All.Matches<EquipmentLevelIssue>(i => i.IsError && i.Level == 1));
        }

        // ---------------------------------------------------------------- ValidateLevel

        [Test]
        public void ValidateLevel_ValidLevel_ReportsNothing()
        {
            ValidateOffensive(ValidOffensiveLevel());

            Assert.That(_issues, Is.Empty);
        }

        [Test]
        public void ValidateLevel_NoAbilityWhenRequired_ReportsAnError()
        {
            ValidateOffensive(Level(cooldown: 1), levelNumber: 3);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Level, Is.EqualTo(3));
            Assert.That(_issues[0].Message, Does.Contain("ability"));
        }

        [Test]
        public void ValidateLevel_NoAbilityWhenNotRequired_ReportsNothing()
        {
            ValidateOffensive(Level(cooldown: 1), requiresAbility: false);

            Assert.That(_issues, Is.Empty);
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void ValidateLevel_AwakeningPointsBelowOne_ReportsAnError(int awakeningPoints)
        {
            ValidateOffensive(Level(cooldown: 1, ability: NewAbility(), awakeningPoints: awakeningPoints));

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Message, Does.Contain("Awakening points"));
        }

        [Test]
        public void ValidateLevel_NegativeCooldown_ReportsAnError()
        {
            ValidateOffensive(Level(cooldown: -1, ability: NewAbility()));

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Message, Does.Contain("Cooldown"));
        }

        [Test]
        public void ValidateLevel_ZeroCooldown_ReportsNothing()
        {
            ValidateOffensive(Level(cooldown: 0, ability: NewAbility()));

            Assert.That(_issues, Is.Empty);
        }

        [Test]
        public void ValidateLevel_VisualWithSolidCollider_ReportsAWarning()
        {
            GameObject visual = NewInactiveGameObject("visual");
            visual.AddComponent<BoxCollider>();

            ValidateOffensive(Level(cooldown: 1, ability: NewAbility(), visual: visual));

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].Severity, Is.EqualTo(EquipmentLevelIssueSeverity.Warning));
            Assert.That(_issues[0].Message, Does.Contain("collider"));
        }

        [Test]
        public void ValidateLevel_VisualWithOnlyTriggerColliders_ReportsNothing()
        {
            GameObject visual = NewInactiveGameObject("visual");
            visual.AddComponent<BoxCollider>().isTrigger = true;

            ValidateOffensive(Level(cooldown: 1, ability: NewAbility(), visual: visual));

            Assert.That(_issues, Is.Empty);
        }

        // ---------------------------------------------------------------- ValidateStats

        [Test]
        public void ValidateStats_NoStatsWithRequiredClass_ReportsAWarning()
        {
            EquipmentLevelUtils.ValidateStats(null, 1, EquipmentType.Utility, typeof(AgilityBoosterStatsSO), _issues);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].Severity, Is.EqualTo(EquipmentLevelIssueSeverity.Warning));
        }

        [Test]
        public void ValidateStats_NoStatsWithoutRequiredClass_ReportsNothing()
        {
            EquipmentLevelUtils.ValidateStats(null, 1, EquipmentType.Offensive, null, _issues);

            Assert.That(_issues, Is.Empty);
        }

        [Test]
        public void ValidateStats_MatchingCategoryAndClass_ReportsNothing()
        {
            EquipmentLevelUtils.ValidateStats(NewSO<AgilityBoosterStatsSO>(), 1, EquipmentType.Utility,
                                              typeof(AgilityBoosterStatsSO), _issues);

            Assert.That(_issues, Is.Empty);
        }

        [Test]
        public void ValidateStats_StatsOfAnotherCategory_ReportsAnError()
        {
            EquipmentLevelUtils.ValidateStats(NewSO<OffensiveEquipmentStatsSO>(), 2, EquipmentType.Defensive, null, _issues);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Level, Is.EqualTo(2));
        }

        /// <summary>Defensive stats on a Defensive equipment: right category, but not the class it reads.</summary>
        [Test]
        public void ValidateStats_SameCategoryWrongClass_ReportsAnError()
        {
            EquipmentLevelUtils.ValidateStats(NewSO<DefensiveEquipmentStatsSO>(), 1, EquipmentType.Defensive,
                                              typeof(AgilityBoosterStatsSO), _issues);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Message, Does.Contain(nameof(AgilityBoosterStatsSO)));
        }

        [Test]
        public void ValidateStats_WrongCategoryAndWrongClass_ReportsTwoErrors()
        {
            EquipmentLevelUtils.ValidateStats(NewSO<OffensiveEquipmentStatsSO>(), 1, EquipmentType.Utility,
                                              typeof(AgilityBoosterStatsSO), _issues);

            Assert.That(_issues, Has.Count.EqualTo(2));
            Assert.That(_issues, Has.All.Matches<EquipmentLevelIssue>(i => i.IsError));
        }

        // ---------------------------------------------------------------- ValidateStartingLevel

        [TestCase(0, 3)]
        [TestCase(-1, 3)]
        [TestCase(4, 3)]
        public void ValidateStartingLevel_OutOfRange_ReportsASetupWarning(int startingLevel, int count)
        {
            EquipmentLevelUtils.ValidateStartingLevel(startingLevel, count, _issues);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].Severity, Is.EqualTo(EquipmentLevelIssueSeverity.Warning));
            Assert.That(_issues[0].Level, Is.EqualTo(0));
        }

        [TestCase(1, 3)]
        [TestCase(3, 3)]
        public void ValidateStartingLevel_InRange_ReportsNothing(int startingLevel, int count)
        {
            EquipmentLevelUtils.ValidateStartingLevel(startingLevel, count, _issues);

            Assert.That(_issues, Is.Empty);
        }

        /// <summary>No levels is already reported by ValidateLevels: the starting level adds nothing.</summary>
        [Test]
        public void ValidateStartingLevel_NoLevels_ReportsNothing()
        {
            EquipmentLevelUtils.ValidateStartingLevel(5, 0, _issues);

            Assert.That(_issues, Is.Empty);
        }

        // ---------------------------------------------------------------- HasSolidColliders

        [Test]
        public void HasSolidColliders_Null_IsFalse()
        {
            Assert.That(EquipmentLevelUtils.HasSolidColliders(null), Is.False);
        }

        [Test]
        public void HasSolidColliders_NoColliders_IsFalse()
        {
            Assert.That(EquipmentLevelUtils.HasSolidColliders(NewInactiveGameObject("visual")), Is.False);
        }

        [Test]
        public void HasSolidColliders_SolidColliderOnInactiveChild_IsTrue()
        {
            GameObject visual = NewInactiveGameObject("visual");
            var child = new GameObject("child");
            child.SetActive(false);
            child.transform.SetParent(visual.transform, false);
            child.AddComponent<SphereCollider>();

            Assert.That(EquipmentLevelUtils.HasSolidColliders(visual), Is.True);
        }

        [Test]
        public void HasSolidColliders_TriggerAndSolid_IsTrue()
        {
            GameObject visual = NewInactiveGameObject("visual");
            visual.AddComponent<BoxCollider>().isTrigger = true;
            visual.AddComponent<SphereCollider>();

            Assert.That(EquipmentLevelUtils.HasSolidColliders(visual), Is.True);
        }
    }
}
