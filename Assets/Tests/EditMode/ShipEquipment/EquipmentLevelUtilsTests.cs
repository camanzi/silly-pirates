using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SillyPirates.Tests.EditMode.ShipEquipment
{
    /// <summary>
    /// The pure level logic of ship equipment. Spec (EquipmentLevelUtils): levels are 1-based (level n is
    /// Levels[n - 1]); a requested level is clamped into [1, count], and resolves to 0 / failure when there are no
    /// levels. Validation appends without clearing: no levels is an Error at level 0; per level, a missing ability
    /// (always: every level must carry one), AwakeningPoints &lt; 1, a negative Cooldown, an ability that is not an instance of the
    /// required ability class (when one is required; a null ability is only the "No ability" error), a missing
    /// VisualPrefab and a visual with non-trigger colliders are Errors; a starting level out of range is an Error at level 0, except when there are no
    /// levels. ResolveVisual checks, in order: no levels (NoLevels) → no usable visual root, null or the equipment's
    /// own root (NoVisualRoot) → requested level not in range (PlaceholderLevelMissing) → resolved level without a
    /// VisualPrefab (PlaceholderNoVisual) → Visual. The prefab out is set only for Visual; resolvedLevel is always
    /// the clamped level. DescribePlaceholder returns the console text for the two placeholder outcomes, null else.
    /// </summary>
    public class EquipmentLevelUtilsTests : ScriptableObjectFixture
    {
        private readonly List<EquipmentLevelIssue> _issues = new();

        [SetUp]
        public void SetUp() => _issues.Clear();

        private AbilityBase NewAbility() => NewSO<ShootWithEquipmentAbility>();

        /// <summary>A stand-in for a visual prefab: a plain, collider-free, tracked GameObject.</summary>
        private GameObject NewVisual(string name = "visual") => NewInactiveGameObject(name);

        private static EquipmentLevel Level(int cooldown, AbilityBase ability = null, int awakeningPoints = 1,
                                            GameObject visual = null) =>
            new EquipmentLevel(ability, awakeningPoints, cooldown, visual);

        /// <summary>A level that passes every rule for an equipment accepting an ability of any class.</summary>
        private EquipmentLevel ValidOffensiveLevel() =>
            Level(cooldown: 2, ability: NewAbility(), awakeningPoints: 3, visual: NewVisual());

        private void ValidateOffensive(in EquipmentLevel level, int levelNumber = 1,
                                       System.Type requiredAbilityType = null) =>
            EquipmentLevelUtils.ValidateLevel(level, levelNumber, requiredAbilityType, _issues);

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
            Assert.That(level.VisualPrefab, Is.Null);
        }

        // ---------------------------------------------------------------- ValidateLevels

        [Test]
        public void ValidateLevels_NullList_ReportsOneSetupError()
        {
            EquipmentLevelUtils.ValidateLevels(null, null, _issues);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Level, Is.EqualTo(0));
        }

        [Test]
        public void ValidateLevels_EmptyList_ReportsOneSetupError()
        {
            EquipmentLevelUtils.ValidateLevels(new List<EquipmentLevel>(), null, _issues);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Level, Is.EqualTo(0));
        }

        [Test]
        public void ValidateLevels_AllLevelsValid_ReportsNothing()
        {
            var levels = new List<EquipmentLevel> { ValidOffensiveLevel(), ValidOffensiveLevel() };

            EquipmentLevelUtils.ValidateLevels(levels, null, _issues);

            Assert.That(_issues, Is.Empty);
        }

        [Test]
        public void ValidateLevels_SecondLevelBroken_ReportsItAsLevelTwo()
        {
            var levels = new List<EquipmentLevel>
            {
                ValidOffensiveLevel(), Level(cooldown: -1, ability: NewAbility(), visual: NewVisual())
            };

            EquipmentLevelUtils.ValidateLevels(levels, null, _issues);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].Level, Is.EqualTo(2));
        }

        [Test]
        public void ValidateLevels_ExistingIssues_AppendsWithoutClearing()
        {
            var existing = new EquipmentLevelIssue(EquipmentLevelIssueSeverity.Warning, 0, "pre-existing");
            _issues.Add(existing);

            EquipmentLevelUtils.ValidateLevels(null, null, _issues);

            Assert.That(_issues, Has.Count.EqualTo(2));
            Assert.That(_issues[0].Message, Is.EqualTo("pre-existing"));
        }

        /// <summary>
        /// A blank entry: no ability, AwakeningPoints 0 and no visual prefab, three errors.
        /// </summary>
        [Test]
        public void ValidateLevels_BlankEntry_ReportsMissingAbilityAwakeningPointsAndVisual()
        {
            var levels = new List<EquipmentLevel> { default };

            EquipmentLevelUtils.ValidateLevels(levels, null, _issues);

            Assert.That(_issues, Has.Count.EqualTo(3));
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
        public void ValidateLevel_NoVisualPrefab_ReportsExactlyOneError()
        {
            ValidateOffensive(Level(cooldown: 1, ability: NewAbility(), visual: null), levelNumber: 2);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Level, Is.EqualTo(2));
            Assert.That(_issues[0].Message, Does.Contain("visual prefab"));
        }

        /// <summary>
        /// Every level must carry an ability: a missing one is an error even when no ability class is required
        /// (the old "ability not required" exemption is gone).
        /// </summary>
        [Test]
        public void ValidateLevel_NoAbilityAndNoRequiredType_ReportsANoAbilityError()
        {
            ValidateOffensive(Level(cooldown: 1, visual: NewVisual()), levelNumber: 3);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Level, Is.EqualTo(3));
            Assert.That(_issues[0].Message, Does.Contain("No ability"));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void ValidateLevel_AwakeningPointsBelowOne_ReportsAnError(int awakeningPoints)
        {
            ValidateOffensive(Level(cooldown: 1, ability: NewAbility(), awakeningPoints: awakeningPoints,
                                    visual: NewVisual()));

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Message, Does.Contain("Awakening points"));
        }

        [Test]
        public void ValidateLevel_NegativeCooldown_ReportsAnError()
        {
            ValidateOffensive(Level(cooldown: -1, ability: NewAbility(), visual: NewVisual()));

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Message, Does.Contain("Cooldown"));
        }

        [Test]
        public void ValidateLevel_ZeroCooldown_ReportsNothing()
        {
            ValidateOffensive(Level(cooldown: 0, ability: NewAbility(), visual: NewVisual()));

            Assert.That(_issues, Is.Empty);
        }

        [Test]
        public void ValidateLevel_VisualWithSolidCollider_ReportsAnError()
        {
            GameObject visual = NewVisual();
            visual.AddComponent<BoxCollider>();

            ValidateOffensive(Level(cooldown: 1, ability: NewAbility(), visual: visual));

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].Severity, Is.EqualTo(EquipmentLevelIssueSeverity.Error));
            Assert.That(_issues[0].Message, Does.Contain("collider"));
        }

        [Test]
        public void ValidateLevel_VisualWithOnlyTriggerColliders_ReportsNothing()
        {
            GameObject visual = NewVisual();
            visual.AddComponent<BoxCollider>().isTrigger = true;

            ValidateOffensive(Level(cooldown: 1, ability: NewAbility(), visual: visual));

            Assert.That(_issues, Is.Empty);
        }

        /// <summary>The trigger lives on an inactive child: HasSolidColliders scans inactive children too.</summary>
        [Test]
        public void ValidateLevel_VisualWithTriggerOnInactiveChild_ReportsNothing()
        {
            GameObject visual = NewVisual();
            var child = new GameObject("child");
            child.SetActive(false);
            child.transform.SetParent(visual.transform, false);
            child.AddComponent<SphereCollider>().isTrigger = true;

            ValidateOffensive(Level(cooldown: 1, ability: NewAbility(), visual: visual));

            Assert.That(_issues, Is.Empty);
        }

        // ---------------------------------------------------------------- ResolveVisual

        /// <summary>An equipment root with a "VisualRoot" child, both tracked.</summary>
        private (Transform equipmentRoot, Transform visualRoot) NewRoots()
        {
            GameObject equipment = NewInactiveGameObject("Equipment");
            var visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(equipment.transform, false);
            return (equipment.transform, visualRoot.transform);
        }

        /// <summary>Two levels, both with a visual named "L1" / "L2".</summary>
        private List<EquipmentLevel> TwoLevelsWithVisuals() => new()
        {
            Level(cooldown: 0, visual: NewVisual("L1")),
            Level(cooldown: 0, visual: NewVisual("L2"))
        };

        [Test]
        public void ResolveVisual_NullLevels_IsNoLevelsWithNoPrefabAndLevelZero()
        {
            (Transform equipmentRoot, Transform visualRoot) = NewRoots();

            EquipmentVisualOutcome outcome = EquipmentLevelUtils.ResolveVisual(null, 1, visualRoot, equipmentRoot,
                                                                               out GameObject prefab, out int resolved);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.NoLevels));
            Assert.That(prefab, Is.Null);
            Assert.That(resolved, Is.EqualTo(0));
        }

        [Test]
        public void ResolveVisual_EmptyLevels_IsNoLevelsWithNoPrefab()
        {
            (Transform equipmentRoot, Transform visualRoot) = NewRoots();

            EquipmentVisualOutcome outcome = EquipmentLevelUtils.ResolveVisual(new List<EquipmentLevel>(), 1, visualRoot,
                                                                               equipmentRoot, out GameObject prefab, out _);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.NoLevels));
            Assert.That(prefab, Is.Null);
        }

        /// <summary>Precedence: no levels is reported before a missing visual root.</summary>
        [Test]
        public void ResolveVisual_NoLevelsAndNoVisualRoot_IsNoLevels()
        {
            EquipmentVisualOutcome outcome = EquipmentLevelUtils.ResolveVisual(null, 1, null, null, out _, out _);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.NoLevels));
        }

        [Test]
        public void ResolveVisual_NullVisualRoot_IsNoVisualRootWithTheClampedLevel()
        {
            (Transform equipmentRoot, _) = NewRoots();
            var levels = new List<EquipmentLevel> { Level(cooldown: 0, visual: NewVisual()) };

            EquipmentVisualOutcome outcome = EquipmentLevelUtils.ResolveVisual(levels, 1, null, equipmentRoot,
                                                                               out GameObject prefab, out int resolved);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.NoVisualRoot));
            Assert.That(prefab, Is.Null);
            Assert.That(resolved, Is.EqualTo(1));
        }

        /// <summary>The equipment's own root is never cleared, so it is never a usable visual root.</summary>
        [Test]
        public void ResolveVisual_VisualRootIsTheEquipmentRoot_IsNoVisualRootWithNoPrefab()
        {
            (Transform equipmentRoot, _) = NewRoots();
            var levels = new List<EquipmentLevel> { Level(cooldown: 0, visual: NewVisual()) };

            EquipmentVisualOutcome outcome = EquipmentLevelUtils.ResolveVisual(levels, 1, equipmentRoot, equipmentRoot,
                                                                               out GameObject prefab, out _);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.NoVisualRoot));
            Assert.That(prefab, Is.Null);
        }

        /// <summary>Precedence: without a usable root nothing is swapped, not even a placeholder for a missing level.</summary>
        [Test]
        public void ResolveVisual_OutOfRangeLevelWithoutVisualRoot_IsNoVisualRoot()
        {
            (Transform equipmentRoot, _) = NewRoots();

            EquipmentVisualOutcome outcome = EquipmentLevelUtils.ResolveVisual(TwoLevelsWithVisuals(), 7, null,
                                                                               equipmentRoot, out _, out int resolved);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.NoVisualRoot));
            Assert.That(resolved, Is.EqualTo(2));
        }

        [TestCase(1, "L1")]
        [TestCase(2, "L2")]
        [TestCase(3, "L3")]
        public void ResolveVisual_InRangeLevel_IsVisualWithThatLevelsPrefab(int requested, string expectedVisual)
        {
            (Transform equipmentRoot, Transform visualRoot) = NewRoots();
            var levels = new List<EquipmentLevel>
            {
                Level(cooldown: 0, visual: NewVisual("L1")),
                Level(cooldown: 0, visual: NewVisual("L2")),
                Level(cooldown: 0, visual: NewVisual("L3"))
            };

            EquipmentVisualOutcome outcome = EquipmentLevelUtils.ResolveVisual(levels, requested, visualRoot,
                                                                               equipmentRoot, out GameObject prefab,
                                                                               out int resolved);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.Visual));
            Assert.That(prefab, Is.SameAs(levels[requested - 1].VisualPrefab));
            Assert.That(prefab.name, Is.EqualTo(expectedVisual));
            Assert.That(resolved, Is.EqualTo(requested));
        }

        /// <summary>
        /// A level that does not exist no longer borrows the clamped level's look: the clamped level still drives
        /// gameplay (resolvedLevel), the visual becomes a placeholder.
        /// </summary>
        [TestCase(0, 1)]
        [TestCase(-4, 1)]
        [TestCase(3, 2)]
        [TestCase(99, 2)]
        public void ResolveVisual_OutOfRangeLevel_IsPlaceholderLevelMissingWithTheClampedLevel(int requested,
                                                                                               int expectedResolved)
        {
            (Transform equipmentRoot, Transform visualRoot) = NewRoots();

            EquipmentVisualOutcome outcome = EquipmentLevelUtils.ResolveVisual(TwoLevelsWithVisuals(), requested,
                                                                               visualRoot, equipmentRoot,
                                                                               out GameObject prefab, out int resolved);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.PlaceholderLevelMissing));
            Assert.That(prefab, Is.Null);
            Assert.That(resolved, Is.EqualTo(expectedResolved));
        }

        [Test]
        public void ResolveVisual_LevelWithoutVisual_IsPlaceholderNoVisualWithNoPrefab()
        {
            (Transform equipmentRoot, Transform visualRoot) = NewRoots();
            var levels = new List<EquipmentLevel> { Level(cooldown: 0, visual: NewVisual("L1")), Level(cooldown: 0) };

            EquipmentVisualOutcome outcome = EquipmentLevelUtils.ResolveVisual(levels, 2, visualRoot, equipmentRoot,
                                                                               out GameObject prefab, out int resolved);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.PlaceholderNoVisual));
            Assert.That(prefab, Is.Null);
            Assert.That(resolved, Is.EqualTo(2));
        }

        /// <summary>Precedence: a missing level is reported before the clamped level's missing visual.</summary>
        [Test]
        public void ResolveVisual_OutOfRangeLevelClampedOntoALevelWithoutVisual_IsPlaceholderLevelMissing()
        {
            (Transform equipmentRoot, Transform visualRoot) = NewRoots();
            var levels = new List<EquipmentLevel> { Level(cooldown: 0, visual: NewVisual("L1")), Level(cooldown: 0) };

            EquipmentVisualOutcome outcome = EquipmentLevelUtils.ResolveVisual(levels, 5, visualRoot, equipmentRoot,
                                                                               out _, out _);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.PlaceholderLevelMissing));
        }

        /// <summary>A visual root unrelated to the equipment root (not a child) is still usable.</summary>
        [Test]
        public void ResolveVisual_NullEquipmentRoot_IsVisual()
        {
            (_, Transform visualRoot) = NewRoots();
            GameObject visual = NewVisual();
            var levels = new List<EquipmentLevel> { Level(cooldown: 0, visual: visual) };

            EquipmentVisualOutcome outcome = EquipmentLevelUtils.ResolveVisual(levels, 1, visualRoot, null,
                                                                               out GameObject prefab, out _);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.Visual));
            Assert.That(prefab, Is.SameAs(visual));
        }

        // ---------------------------------------------------------------- IsPlaceholder / DescribePlaceholder

        [TestCase(EquipmentVisualOutcome.Visual, false)]
        [TestCase(EquipmentVisualOutcome.PlaceholderLevelMissing, true)]
        [TestCase(EquipmentVisualOutcome.PlaceholderNoVisual, true)]
        [TestCase(EquipmentVisualOutcome.NoVisualRoot, false)]
        [TestCase(EquipmentVisualOutcome.NoLevels, false)]
        public void IsPlaceholder_ReturnsTrueOnlyForThePlaceholderOutcomes(EquipmentVisualOutcome outcome, bool expected)
        {
            Assert.That(outcome.IsPlaceholder(), Is.EqualTo(expected));
        }

        [Test]
        public void DescribePlaceholder_LevelMissing_NamesRequestedLevelRangeAndGameplayLevel()
        {
            string text = EquipmentLevelUtils.DescribePlaceholder(EquipmentVisualOutcome.PlaceholderLevelMissing,
                                                                  7, 3, 3, "Def_Cannon");

            Assert.That(text, Does.Contain("level 7 is out of range"));
            Assert.That(text, Does.Contain("'Def_Cannon'"));
            Assert.That(text, Does.Contain("(1-3)"));
            Assert.That(text, Does.Contain("Level 3 is used for gameplay"));
        }

        [Test]
        public void DescribePlaceholder_NoVisual_NamesTheResolvedLevelAndDefinition()
        {
            string text = EquipmentLevelUtils.DescribePlaceholder(EquipmentVisualOutcome.PlaceholderNoVisual,
                                                                  2, 2, 3, "Def_Cannon");

            Assert.That(text, Does.Contain("level 2 of 'Def_Cannon' has no visual prefab"));
        }

        [TestCase(EquipmentVisualOutcome.Visual)]
        [TestCase(EquipmentVisualOutcome.NoVisualRoot)]
        [TestCase(EquipmentVisualOutcome.NoLevels)]
        public void DescribePlaceholder_NotAPlaceholder_IsNull(EquipmentVisualOutcome outcome)
        {
            Assert.That(EquipmentLevelUtils.DescribePlaceholder(outcome, 1, 1, 3, "Def_Cannon"), Is.Null);
        }

        // ---------------------------------------------------------------- ValidateAbilityType

        /// <summary>A missing ability is ValidateLevel's to report, never this check's.</summary>
        [Test]
        public void ValidateAbilityType_NullAbilityWithRequiredType_ReportsNothing()
        {
            EquipmentLevelUtils.ValidateAbilityType(null, 1, typeof(AgilityBoostAbility), _issues);

            Assert.That(_issues, Is.Empty);
        }

        [Test]
        public void ValidateAbilityType_NoRequiredType_ReportsNothing()
        {
            EquipmentLevelUtils.ValidateAbilityType(NewAbility(), 1, null, _issues);

            Assert.That(_issues, Is.Empty);
        }

        [Test]
        public void ValidateAbilityType_MatchingType_ReportsNothing()
        {
            EquipmentLevelUtils.ValidateAbilityType(NewSO<AgilityBoostAbility>(), 1, typeof(AgilityBoostAbility),
                                                    _issues);

            Assert.That(_issues, Is.Empty);
        }

        /// <summary>IsInstanceOfType, not an exact match: a subclass of the required class is accepted.</summary>
        [Test]
        public void ValidateAbilityType_RequiredTypeIsABaseClass_ReportsNothing()
        {
            EquipmentLevelUtils.ValidateAbilityType(NewSO<AgilityBoostAbility>(), 1, typeof(AbilityBase), _issues);

            Assert.That(_issues, Is.Empty);
        }

        [Test]
        public void ValidateAbilityType_WrongType_ReportsOneErrorAtThatLevel()
        {
            EquipmentLevelUtils.ValidateAbilityType(NewAbility(), 2, typeof(AgilityBoostAbility), _issues);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Level, Is.EqualTo(2));
        }

        [Test]
        public void ValidateAbilityType_WrongType_MessageNamesTheRequiredType()
        {
            EquipmentLevelUtils.ValidateAbilityType(NewAbility(), 2, typeof(AgilityBoostAbility), _issues);

            Assert.That(_issues[0].Message, Does.Contain(nameof(AgilityBoostAbility)));
        }

        [Test]
        public void ValidateLevel_AbilityOfTheWrongType_ReportsExactlyOneErrorNamingTheRequiredType()
        {
            EquipmentLevel level = Level(cooldown: 2, ability: NewAbility(), awakeningPoints: 3, visual: NewVisual());

            ValidateOffensive(level, levelNumber: 3, requiredAbilityType: typeof(AgilityBoostAbility));

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].IsError, Is.True);
            Assert.That(_issues[0].Level, Is.EqualTo(3));
            Assert.That(_issues[0].Message, Does.Contain(nameof(AgilityBoostAbility)));
        }

        [Test]
        public void ValidateLevel_AbilityOfTheRequiredType_ReportsNothing()
        {
            EquipmentLevel level = Level(cooldown: 2, ability: NewSO<AgilityBoostAbility>(), awakeningPoints: 3,
                                         visual: NewVisual());

            ValidateOffensive(level, requiredAbilityType: typeof(AgilityBoostAbility));

            Assert.That(_issues, Is.Empty);
        }

        /// <summary>Type required and ability missing: one "No ability" error only, not a second one for the type.</summary>
        [Test]
        public void ValidateLevel_NoAbilityWithRequiredType_ReportsOnlyTheMissingAbilityError()
        {
            EquipmentLevel level = Level(cooldown: 2, ability: null, awakeningPoints: 3, visual: NewVisual());

            ValidateOffensive(level, requiredAbilityType: typeof(AgilityBoostAbility));

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].Message, Does.Contain("No ability"));
        }

        [Test]
        public void ValidateLevels_SecondLevelOfTheWrongType_ReportsOneErrorAtLevelTwo()
        {
            var levels = new List<EquipmentLevel>
            {
                Level(cooldown: 2, ability: NewSO<AgilityBoostAbility>(), awakeningPoints: 3, visual: NewVisual()),
                Level(cooldown: 2, ability: NewAbility(), awakeningPoints: 3, visual: NewVisual())
            };

            EquipmentLevelUtils.ValidateLevels(levels, typeof(AgilityBoostAbility), _issues);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].Level, Is.EqualTo(2));
            Assert.That(_issues[0].Message, Does.Contain(nameof(AgilityBoostAbility)));
        }

        // ---------------------------------------------------------------- ValidateStartingLevel

        [TestCase(0, 3)]
        [TestCase(-1, 3)]
        [TestCase(4, 3)]
        public void ValidateStartingLevel_OutOfRange_ReportsASetupError(int startingLevel, int count)
        {
            EquipmentLevelUtils.ValidateStartingLevel(startingLevel, count, _issues);

            Assert.That(_issues, Has.Count.EqualTo(1));
            Assert.That(_issues[0].Severity, Is.EqualTo(EquipmentLevelIssueSeverity.Error));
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
