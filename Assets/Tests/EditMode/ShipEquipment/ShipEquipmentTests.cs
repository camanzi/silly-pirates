using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace SillyPirates.Tests.EditMode.ShipEquipment
{
    /// <summary>
    /// ShipEquipment's levels (ApplyLevel, run from Awake). Spec: with a definition, the starting level is clamped
    /// into [1, MaxLevel] (warning when it had to be); the level's ability becomes the AbilityController's default
    /// (an empty one keeps the authored ability); MaxAwakeningPoints and CooldownTurns come from the level; a level's VisualPrefab replaces everything under the visual root (the
    /// explicit _visualRoot, else the offensive aim pivot, never the equipment's root) and the muzzle is re-resolved
    /// from the new visual's MuzzleAnchor (kept when it lived outside the discarded visual, cleared when inside).
    /// A level's AwakeningPoints are read as at least 1 and its Cooldown as at least 0 (validation reports the bad
    /// values; the runtime never trusts them). Without a definition, or with an empty one, exactly one error is
    /// logged in Awake and the equipment runs on safe defaults: Level 0, the authored ability,
    /// CooldownTurns 0, MaxAwakeningPoints = FallbackAwakeningPoints. ValidateLevels with
    /// no definition reports a single Error; with levels but no usable visual root (none, or the equipment's root)
    /// it reports one more Error at level 0. A level without a VisualPrefab, or a requested level that does not
    /// exist, puts a MissingVisualPlaceholder under the visual root with exactly one warning (no MuzzleAnchor
    /// warning) while gameplay uses the clamped level; out of range without a visual root keeps the plain clamp
    /// warning. GetPreviewVisual is a pure configuration read returning ResolveVisual's outcome for the starting
    /// level: the prefab only for Visual, the visual root only for Visual or a placeholder, NoLevels without a
    /// definition.
    ///
    /// Rig: ShipEquipmentRig on OffensiveEquipment (concrete, owns the aim pivot), with an AbilityController and any
    /// hierarchy added to the inactive GameObject before the lifecycle runs.
    /// </summary>
    public class ShipEquipmentTests : ScriptableObjectFixture
    {
        private GameObject _go;
        private AbilityController _abilityController;

        [SetUp]
        public void SetUp()
        {
            _go = NewInactiveGameObject("Cannon");
            _abilityController = _go.AddComponent<AbilityController>();
        }

        private AbilityBase NewAbility() => NewSO<ShootWithEquipmentAbility>();

        private EquipmentDefinitionSO NewDefinition(params EquipmentLevel[] levels) =>
            Track(ShipEquipmentRig.NewDefinition(levels));

        private static EquipmentLevel Level(int awakeningPoints = 2, int cooldown = 1, AbilityBase ability = null,
                                            GameObject visual = null) =>
            ShipEquipmentRig.Level(awakeningPoints, cooldown, ability, visual);

        private Transform NewChild(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child.transform;
        }

        /// <summary>A stand-in for a visual prefab: a plain GameObject, optionally with a MuzzleAnchor child.</summary>
        private GameObject NewVisualPrefab(string name, bool withMuzzle)
        {
            GameObject visual = NewInactiveGameObject(name);
            if (withMuzzle) NewChild(visual.transform, "NewMuzzle").gameObject.AddComponent<MuzzleAnchor>();
            return visual;
        }

        private OffensiveEquipment Build(EquipmentDefinitionSO definition, int startingLevel = 1,
                                         Action<SerializedObject> configure = null) =>
            ShipEquipmentRig.Build<OffensiveEquipment>(_go, definition, so =>
            {
                so.FindProperty("_startingLevel").intValue = startingLevel;
                configure?.Invoke(so);
            });

        // ---------------------------------------------------------------- Level data

        [Test]
        public void Awake_WithDefinition_AppliesTheStartingLevel()
        {
            OffensiveEquipment equipment = Build(NewDefinition(Level(), Level()), startingLevel: 2);

            Assert.That(equipment.Level, Is.EqualTo(2));
        }

        [Test]
        public void Awake_LevelWithAbility_SetsItAsTheDefaultAbility()
        {
            AbilityBase levelTwoAbility = NewAbility();
            EquipmentDefinitionSO definition = NewDefinition(Level(ability: NewAbility()), Level(ability: levelTwoAbility));

            Build(definition, startingLevel: 2);

            Assert.That(_abilityController.DefaultAbility, Is.SameAs(levelTwoAbility));
        }

        [Test]
        public void Awake_LevelWithoutAbility_KeepsTheAuthoredAbility()
        {
            AbilityBase authored = NewAbility();
            _abilityController.SetDefaultAbility(authored);

            Build(NewDefinition(Level(ability: null)));

            Assert.That(_abilityController.DefaultAbility, Is.SameAs(authored));
        }

        [Test]
        public void MaxAwakeningPoints_WithDefinition_IsTheLevelValue()
        {
            OffensiveEquipment equipment = Build(NewDefinition(Level(awakeningPoints: 2), Level(awakeningPoints: 5)),
                                                 startingLevel: 2);

            Assert.That(equipment.MaxAwakeningPoints, Is.EqualTo(5));
        }

        [Test]
        public void CooldownTurns_WithDefinition_IsTheLevelValue()
        {
            OffensiveEquipment equipment = Build(NewDefinition(Level(cooldown: 1), Level(cooldown: 3)), startingLevel: 2);

            Assert.That(equipment.CooldownTurns, Is.EqualTo(3));
        }

        /// <summary>The level threshold drives the real awakening, not the fallback threshold (1).</summary>
        [Test]
        public void AddAwakeningPoints_BelowTheLevelThreshold_StaysAsleep()
        {
            OffensiveEquipment equipment = Build(NewDefinition(Level(awakeningPoints: 3)));

            equipment.AddAwakeningPoints(2);

            Assert.That(equipment.IsAwake, Is.False);
        }

        [Test]
        public void AddAwakeningPoints_ReachingTheLevelThreshold_Awakens()
        {
            OffensiveEquipment equipment = Build(NewDefinition(Level(awakeningPoints: 3)));

            equipment.AddAwakeningPoints(3);

            Assert.That(equipment.IsAwake, Is.True);
        }

        /// <summary>Before Awake (Inspector, validation) the values come from the level the starting level resolves to.</summary>
        [Test]
        public void MaxAwakeningPoints_BeforeAwake_IsTheStartingLevelValue()
        {
            OffensiveEquipment equipment = _go.AddComponent<OffensiveEquipment>();
            var so = new SerializedObject(equipment);
            so.FindProperty("_definition").objectReferenceValue =
                NewDefinition(Level(awakeningPoints: 2), Level(awakeningPoints: 4));
            so.FindProperty("_startingLevel").intValue = 2;
            so.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(equipment.MaxAwakeningPoints, Is.EqualTo(4));
        }

        // ---------------------------------------------------------------- Runtime clamps on a misconfigured level

        [TestCase(0)]
        [TestCase(-3)]
        public void MaxAwakeningPoints_LevelBelowOne_IsOne(int awakeningPoints)
        {
            OffensiveEquipment equipment = Build(NewDefinition(Level(awakeningPoints: awakeningPoints)));

            Assert.That(equipment.MaxAwakeningPoints, Is.EqualTo(1));
        }

        /// <summary>With a threshold of 0 any call, even adding 0, would awaken the equipment.</summary>
        [Test]
        public void AddAwakeningPoints_ZeroOnALevelWithZeroPoints_StaysAsleep()
        {
            OffensiveEquipment equipment = Build(NewDefinition(Level(awakeningPoints: 0)));

            equipment.AddAwakeningPoints(0);

            Assert.That(equipment.IsAwake, Is.False);
        }

        [Test]
        public void CooldownTurns_NegativeLevelCooldown_IsZero()
        {
            OffensiveEquipment equipment = Build(NewDefinition(Level(cooldown: -1)));

            Assert.That(equipment.CooldownTurns, Is.EqualTo(0));
        }

        // ---------------------------------------------------------------- Clamp

        [Test]
        public void Awake_StartingLevelBeyondMax_ClampsToTheLastLevelWithAWarning()
        {
            LogAssert.Expect(LogType.Warning, new Regex("level 7 is out of range"));

            OffensiveEquipment equipment = Build(NewDefinition(Level(cooldown: 1), Level(cooldown: 4)), startingLevel: 7);

            Assert.That(equipment.Level, Is.EqualTo(2));
            Assert.That(equipment.CooldownTurns, Is.EqualTo(4));
        }

        [TestCase(0)]
        [TestCase(-2)]
        public void ApplyLevel_BelowOne_ClampsToTheFirstLevelWithAWarning(int requested)
        {
            OffensiveEquipment equipment = Build(NewDefinition(Level(cooldown: 6), Level(cooldown: 4)), startingLevel: 2);
            LogAssert.Expect(LogType.Warning, new Regex($"level {requested} is out of range"));

            equipment.ApplyLevel(requested);

            Assert.That(equipment.Level, Is.EqualTo(1));
            Assert.That(equipment.CooldownTurns, Is.EqualTo(6));
        }

        // ---------------------------------------------------------------- Missing definition

        /// <summary>Builds with no definition, expecting the one error Awake logs for it.</summary>
        private OffensiveEquipment BuildWithoutDefinition()
        {
            LogAssert.Expect(LogType.Error, ShipEquipmentRig.MissingDefinitionError);
            return Build(null);
        }

        /// <summary>
        /// One error, no throw, and nothing more logged when the values are read afterwards (the old one-time
        /// cooldown warning is gone).
        /// </summary>
        [Test]
        public void Awake_WithoutDefinition_LogsOneErrorAndNothingOnLaterReads()
        {
            OffensiveEquipment equipment = null;
            LogAssert.Expect(LogType.Error, ShipEquipmentRig.MissingDefinitionError);

            Assert.DoesNotThrow(() => equipment = Build(null));
            _ = equipment.CooldownTurns;
            _ = equipment.MaxAwakeningPoints;

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Level_WithoutDefinition_IsZero()
        {
            Assert.That(BuildWithoutDefinition().Level, Is.EqualTo(0));
        }

        [Test]
        public void CooldownTurns_WithoutDefinition_IsZero()
        {
            Assert.That(BuildWithoutDefinition().CooldownTurns, Is.EqualTo(0));
        }

        [Test]
        public void MaxAwakeningPoints_WithoutDefinition_IsTheFallback()
        {
            Assert.That(BuildWithoutDefinition().MaxAwakeningPoints, Is.EqualTo(global::ShipEquipment.FallbackAwakeningPoints));
        }

        /// <summary>The fallback must never be 0: a threshold of 0 awakens the equipment on any call.</summary>
        [Test]
        public void FallbackAwakeningPoints_IsAtLeastOne()
        {
            Assert.That(global::ShipEquipment.FallbackAwakeningPoints, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void Awake_WithoutDefinition_LeavesTheAuthoredAbility()
        {
            AbilityBase authored = NewAbility();
            _abilityController.SetDefaultAbility(authored);

            BuildWithoutDefinition();

            Assert.That(_abilityController.DefaultAbility, Is.SameAs(authored));
        }

        [Test]
        public void AddAwakeningPoints_WithoutDefinitionFallbackPoints_Awakens()
        {
            OffensiveEquipment equipment = BuildWithoutDefinition();

            equipment.AddAwakeningPoints(global::ShipEquipment.FallbackAwakeningPoints);

            Assert.That(equipment.IsAwake, Is.True);
        }

        [Test]
        public void Awake_EmptyDefinition_LogsAHasNoLevelsErrorAndLevelIsZero()
        {
            LogAssert.Expect(LogType.Error, new Regex("has no levels"));

            OffensiveEquipment equipment = Build(NewDefinition());

            Assert.That(equipment.Level, Is.EqualTo(0));
        }

        [Test]
        public void Awake_EmptyDefinition_RunsOnTheSafeDefaults()
        {
            LogAssert.Expect(LogType.Error, new Regex("has no levels"));

            OffensiveEquipment equipment = Build(NewDefinition());

            Assert.That(equipment.CooldownTurns, Is.EqualTo(0));
            Assert.That(equipment.MaxAwakeningPoints, Is.EqualTo(global::ShipEquipment.FallbackAwakeningPoints));
        }

        /// <summary>ValidateLevels needs no lifecycle: the component is never awoken, so nothing is logged.</summary>
        [Test]
        public void ValidateLevels_WithoutDefinition_ReportsOneLevelZeroError()
        {
            OffensiveEquipment equipment = _go.AddComponent<OffensiveEquipment>();
            var issues = new List<EquipmentLevelIssue>();

            equipment.ValidateLevels(issues);

            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].IsError, Is.True);
            Assert.That(issues[0].Level, Is.EqualTo(0));
        }

        // ---------------------------------------------------------------- Visual swap

        /// <summary>Aim pivot "Pivot" holding "OldMesh", whose child "OldMuzzle" carries the MuzzleAnchor.</summary>
        private (Transform pivot, GameObject oldMesh, Transform oldMuzzle) NewAimPivotHierarchy()
        {
            Transform pivot = NewChild(_go.transform, "Pivot");
            Transform oldMesh = NewChild(pivot, "OldMesh");
            Transform oldMuzzle = NewChild(oldMesh, "OldMuzzle");
            oldMuzzle.gameObject.AddComponent<MuzzleAnchor>();
            return (pivot, oldMesh.gameObject, oldMuzzle);
        }

        private OffensiveEquipment BuildWithPivot(Transform pivot, GameObject visualPrefab) =>
            Build(NewDefinition(Level(visual: visualPrefab)),
                  configure: so => so.FindProperty("_aimPivot").objectReferenceValue = pivot);

        [Test]
        public void Awake_LevelVisual_ReplacesEverythingUnderTheAimPivot()
        {
            (Transform pivot, GameObject oldMesh, _) = NewAimPivotHierarchy();
            NewChild(pivot, "OldExtra");
            GameObject prefab = NewVisualPrefab("LevelVisual", withMuzzle: true);

            BuildWithPivot(pivot, prefab);

            Assert.That(oldMesh == null, Is.True, "the old visual should be destroyed");
            Assert.That(pivot.childCount, Is.EqualTo(1));
            Assert.That(pivot.GetChild(0).name, Is.EqualTo("LevelVisual"));
            Assert.That(pivot.GetChild(0).gameObject, Is.Not.SameAs(prefab), "an instance, not the prefab itself");
        }

        [Test]
        public void Awake_LevelVisual_LeavesThePrefabUntouched()
        {
            (Transform pivot, _, _) = NewAimPivotHierarchy();
            GameObject prefab = NewVisualPrefab("LevelVisual", withMuzzle: true);

            BuildWithPivot(pivot, prefab);

            Assert.That(prefab.transform.parent, Is.Null);
            Assert.That(prefab.transform.childCount, Is.EqualTo(1));
        }

        [Test]
        public void Awake_LevelVisualWithMuzzle_ResolvesTheMuzzleFromTheNewVisual()
        {
            (Transform pivot, _, _) = NewAimPivotHierarchy();
            GameObject prefab = NewVisualPrefab("LevelVisual", withMuzzle: true);

            OffensiveEquipment equipment = BuildWithPivot(pivot, prefab);

            Assert.That(equipment.Muzzle, Is.Not.Null);
            Assert.That(equipment.Muzzle.GetComponent<MuzzleAnchor>(), Is.Not.Null);
            Assert.That(equipment.Muzzle.IsChildOf(pivot.GetChild(0)), Is.True, "muzzle should be inside the new visual");
        }

        [Test]
        public void Awake_LevelVisualWithoutMuzzle_ClearsAMuzzleThatLivedInTheOldVisual()
        {
            (Transform pivot, _, _) = NewAimPivotHierarchy();
            GameObject prefab = NewVisualPrefab("LevelVisual", withMuzzle: false);
            LogAssert.Expect(LogType.Warning, new Regex("has no MuzzleAnchor"));

            OffensiveEquipment equipment = BuildWithPivot(pivot, prefab);

            Assert.That(ReferenceEquals(equipment.Muzzle, null), Is.True,
                "the muzzle should be cleared, not left pointing at a destroyed transform");
        }

        [Test]
        public void Awake_LevelVisualWithoutMuzzle_KeepsAMuzzleOutsideTheVisualRoot()
        {
            Transform pivot = NewChild(_go.transform, "Pivot");
            NewChild(pivot, "OldMesh");
            Transform rootMuzzle = NewChild(_go.transform, "RootMuzzle");
            rootMuzzle.gameObject.AddComponent<MuzzleAnchor>();
            GameObject prefab = NewVisualPrefab("LevelVisual", withMuzzle: false);

            OffensiveEquipment equipment = BuildWithPivot(pivot, prefab);

            Assert.That(equipment.Muzzle, Is.SameAs(rootMuzzle));
        }

        [Test]
        public void Awake_ExplicitVisualRoot_WinsOverTheAimPivot()
        {
            (Transform pivot, GameObject pivotMesh, _) = NewAimPivotHierarchy();
            Transform visualRoot = NewChild(_go.transform, "VisualRoot");
            GameObject oldVisual = NewChild(visualRoot, "OldVisual").gameObject;
            GameObject prefab = NewVisualPrefab("LevelVisual", withMuzzle: true);

            Build(NewDefinition(Level(visual: prefab)), configure: so =>
            {
                so.FindProperty("_aimPivot").objectReferenceValue = pivot;
                so.FindProperty("_visualRoot").objectReferenceValue = visualRoot;
            });

            Assert.That(oldVisual == null, Is.True, "the visual root's children should be replaced");
            Assert.That(visualRoot.childCount, Is.EqualTo(1));
            Assert.That(visualRoot.GetChild(0).name, Is.EqualTo("LevelVisual"));
            Assert.That(pivotMesh != null, Is.True, "the aim pivot should be left alone");
        }

        [Test]
        public void Awake_LevelVisualWithoutVisualRoot_WarnsAndNeverClearsTheRoot()
        {
            Transform rootChild = NewChild(_go.transform, "AuthoredMesh");
            GameObject prefab = NewVisualPrefab("LevelVisual", withMuzzle: true);
            LogAssert.Expect(LogType.Warning, new Regex("no visual root"));

            Build(NewDefinition(Level(visual: prefab)));

            Assert.That(rootChild != null, Is.True, "the root's children must never be discarded");
            Assert.That(_go.transform.Find("LevelVisual"), Is.Null, "no visual should be instantiated");
        }

        // ---------------------------------------------------------------- Missing visual placeholder
        // A level without a visual prefab, or a requested level that does not exist, puts the MissingVisualPlaceholder
        // under the visual root (with one warning) while gameplay runs on the clamped level.

        private static readonly Regex NoVisualPrefabWarning = new Regex("level 1 of '.*' has no visual prefab");

        /// <summary>Was "keeps the prefab visual": a level without a visual now gets the placeholder instead.</summary>
        [Test]
        public void Awake_LevelWithoutVisual_ReplacesTheOldVisualWithThePlaceholder()
        {
            (Transform pivot, GameObject oldMesh, _) = NewAimPivotHierarchy();
            LogAssert.Expect(LogType.Warning, NoVisualPrefabWarning);

            BuildWithPivot(pivot, null);

            Assert.That(oldMesh == null, Is.True, "the old visual should be discarded");
            Assert.That(pivot.childCount, Is.EqualTo(1));
            Assert.That(pivot.GetChild(0).name, Is.EqualTo(MissingVisualPlaceholder.Name));
        }

        [Test]
        public void Awake_LevelWithoutVisual_LogsExactlyOneWarningAndNoMuzzleWarning()
        {
            (Transform pivot, _, _) = NewAimPivotHierarchy();
            LogAssert.Expect(LogType.Warning, NoVisualPrefabWarning);

            BuildWithPivot(pivot, null);

            // Fails on the MuzzleAnchor warning, or on any second warning.
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Awake_LevelWithoutVisual_ClearsAMuzzleThatLivedInTheOldVisual()
        {
            (Transform pivot, _, _) = NewAimPivotHierarchy();
            LogAssert.Expect(LogType.Warning, NoVisualPrefabWarning);

            OffensiveEquipment equipment = BuildWithPivot(pivot, null);

            Assert.That(ReferenceEquals(equipment.Muzzle, null), Is.True,
                "the muzzle should be cleared, not left pointing at a destroyed transform");
        }

        /// <summary>Builds two levels (cooldown 1 / 4, awakening points 2 / 5, with visuals) on the aim pivot.</summary>
        private OffensiveEquipment BuildOutOfRangeWithPivot(Transform pivot, int startingLevel) =>
            Build(NewDefinition(Level(awakeningPoints: 2, cooldown: 1, visual: NewVisualPrefab("L1", true)),
                                Level(awakeningPoints: 5, cooldown: 4, visual: NewVisualPrefab("L2", true))),
                  startingLevel,
                  so => so.FindProperty("_aimPivot").objectReferenceValue = pivot);

        [Test]
        public void Awake_StartingLevelOutOfRangeWithVisualRoot_PutsThePlaceholderUnderTheRoot()
        {
            (Transform pivot, GameObject oldMesh, _) = NewAimPivotHierarchy();
            LogAssert.Expect(LogType.Warning, new Regex("level 7 is out of range"));

            BuildOutOfRangeWithPivot(pivot, 7);

            Assert.That(oldMesh == null, Is.True, "the old visual should be discarded");
            Assert.That(pivot.childCount, Is.EqualTo(1));
            Assert.That(pivot.GetChild(0).name, Is.EqualTo(MissingVisualPlaceholder.Name),
                "the clamped level's visual must not be borrowed");
        }

        [Test]
        public void Awake_StartingLevelOutOfRangeWithVisualRoot_PlaceholderHasARendererAndNoCollider()
        {
            (Transform pivot, _, _) = NewAimPivotHierarchy();
            LogAssert.Expect(LogType.Warning, new Regex("level 7 is out of range"));

            BuildOutOfRangeWithPivot(pivot, 7);

            GameObject placeholder = pivot.GetChild(0).gameObject;
            Assert.That(placeholder.GetComponentInChildren<Collider>(true), Is.Null);
            Assert.That(placeholder.GetComponent<MeshRenderer>(), Is.Not.Null);
        }

        /// <summary>The placeholder's message replaces the old clamp warning: one warning, not two.</summary>
        [Test]
        public void Awake_StartingLevelOutOfRangeWithVisualRoot_LogsExactlyOneWarning()
        {
            (Transform pivot, _, _) = NewAimPivotHierarchy();
            LogAssert.Expect(LogType.Warning, new Regex("level 7 is out of range"));

            BuildOutOfRangeWithPivot(pivot, 7);

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Awake_StartingLevelOutOfRangeWithVisualRoot_TakesGameplayFromTheClampedLevel()
        {
            (Transform pivot, _, _) = NewAimPivotHierarchy();
            LogAssert.Expect(LogType.Warning, new Regex("level 7 is out of range"));

            OffensiveEquipment equipment = BuildOutOfRangeWithPivot(pivot, 7);

            Assert.That(equipment.Level, Is.EqualTo(2));
            Assert.That(equipment.CooldownTurns, Is.EqualTo(4));
            Assert.That(equipment.MaxAwakeningPoints, Is.EqualTo(5));
        }

        [Test]
        public void Awake_StartingLevelOutOfRangeWithVisualRoot_ClearsAMuzzleThatLivedInTheOldVisual()
        {
            (Transform pivot, _, _) = NewAimPivotHierarchy();
            LogAssert.Expect(LogType.Warning, new Regex("level 7 is out of range"));

            OffensiveEquipment equipment = BuildOutOfRangeWithPivot(pivot, 7);

            Assert.That(ReferenceEquals(equipment.Muzzle, null), Is.True);
        }

        [Test]
        public void Awake_StartingLevelOutOfRangeWithVisualRoot_KeepsAMuzzleOutsideTheVisualRoot()
        {
            Transform pivot = NewChild(_go.transform, "Pivot");
            NewChild(pivot, "OldMesh");
            Transform rootMuzzle = NewChild(_go.transform, "RootMuzzle");
            rootMuzzle.gameObject.AddComponent<MuzzleAnchor>();
            LogAssert.Expect(LogType.Warning, new Regex("level 7 is out of range"));

            OffensiveEquipment equipment = BuildOutOfRangeWithPivot(pivot, 7);

            Assert.That(equipment.Muzzle, Is.SameAs(rootMuzzle));
        }

        [TestCase(0)]
        [TestCase(-2)]
        public void ApplyLevel_BelowOneWithVisualRoot_SwapsInThePlaceholderAndUsesLevelOne(int requested)
        {
            (Transform pivot, _, _) = NewAimPivotHierarchy();
            OffensiveEquipment equipment = BuildOutOfRangeWithPivot(pivot, 2);
            LogAssert.Expect(LogType.Warning, new Regex($"level {requested} is out of range"));

            equipment.ApplyLevel(requested);

            Assert.That(equipment.Level, Is.EqualTo(1));
            Assert.That(equipment.CooldownTurns, Is.EqualTo(1));
            Assert.That(pivot.childCount, Is.EqualTo(1));
            Assert.That(pivot.GetChild(0).name, Is.EqualTo(MissingVisualPlaceholder.Name));
        }

        // ---------------------------------------------------------------- Unawoken configuration reads
        // ValidateLevels and TryGetPreviewVisual are pure configuration reads used by the Inspector and the editor
        // preview: the component is only added and configured, its lifecycle never runs.

        private OffensiveEquipment AddUnawoken(EquipmentDefinitionSO definition, int startingLevel = 1,
                                               Action<SerializedObject> configure = null)
        {
            OffensiveEquipment equipment = _go.AddComponent<OffensiveEquipment>();
            var so = new SerializedObject(equipment);
            so.FindProperty("_definition").objectReferenceValue = definition;
            so.FindProperty("_startingLevel").intValue = startingLevel;
            configure?.Invoke(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            return equipment;
        }

        /// <summary>A level that passes every per-level rule for OffensiveEquipment (ability + visual).</summary>
        private EquipmentLevel ValidLevel(GameObject visual = null) =>
            Level(ability: NewAbility(), visual: visual != null ? visual : NewVisualPrefab("LevelVisual", false));

        // ---------------------------------------------------------------- ValidateLevels: visual root

        [Test]
        public void ValidateLevels_NoVisualRoot_ReportsOneLevelZeroError()
        {
            OffensiveEquipment equipment = AddUnawoken(NewDefinition(ValidLevel()));
            var issues = new List<EquipmentLevelIssue>();

            equipment.ValidateLevels(issues);

            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].IsError, Is.True);
            Assert.That(issues[0].Level, Is.EqualTo(0));
            Assert.That(issues[0].Message, Does.Contain("visual root"));
        }

        [Test]
        public void ValidateLevels_VisualRootIsTheEquipmentRoot_ReportsOneLevelZeroError()
        {
            OffensiveEquipment equipment = AddUnawoken(NewDefinition(ValidLevel()),
                configure: so => so.FindProperty("_visualRoot").objectReferenceValue = _go.transform);
            var issues = new List<EquipmentLevelIssue>();

            equipment.ValidateLevels(issues);

            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].IsError, Is.True);
            Assert.That(issues[0].Level, Is.EqualTo(0));
            Assert.That(issues[0].Message, Does.Contain("visual root"));
        }

        [Test]
        public void ValidateLevels_AimPivotAsVisualRoot_ReportsNothing()
        {
            Transform pivot = NewChild(_go.transform, "Pivot");
            OffensiveEquipment equipment = AddUnawoken(NewDefinition(ValidLevel()),
                configure: so => so.FindProperty("_aimPivot").objectReferenceValue = pivot);
            var issues = new List<EquipmentLevelIssue>();

            equipment.ValidateLevels(issues);

            Assert.That(issues, Is.Empty);
        }

        [Test]
        public void ValidateLevels_ExplicitVisualRoot_ReportsNothing()
        {
            Transform visualRoot = NewChild(_go.transform, "VisualRoot");
            OffensiveEquipment equipment = AddUnawoken(NewDefinition(ValidLevel()),
                configure: so => so.FindProperty("_visualRoot").objectReferenceValue = visualRoot);
            var issues = new List<EquipmentLevelIssue>();

            equipment.ValidateLevels(issues);

            Assert.That(issues, Is.Empty);
        }

        /// <summary>No levels is already the one setup error: the missing visual root is not reported on top.</summary>
        [Test]
        public void ValidateLevels_EmptyDefinitionWithoutVisualRoot_ReportsOnlyTheNoLevelsError()
        {
            OffensiveEquipment equipment = AddUnawoken(NewDefinition());
            var issues = new List<EquipmentLevelIssue>();

            equipment.ValidateLevels(issues);

            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].Message, Does.Not.Contain("visual root"));
        }

        // ---------------------------------------------------------------- TryGetLevelAbility
        // Spec: the definition's ability at _startingLevel, clamped like ApplyLevel (same TryGetLevel). False with
        // ability null and resolvedLevel 0 without a definition or without levels; false with resolvedLevel set when
        // the resolved level has no ability.

        [Test]
        public void TryGetLevelAbility_InRangeStartingLevel_ReturnsThatLevelsAbility()
        {
            AbilityBase levelTwoAbility = NewAbility();
            OffensiveEquipment equipment =
                AddUnawoken(NewDefinition(Level(ability: NewAbility()), Level(ability: levelTwoAbility)), startingLevel: 2);

            bool found = equipment.TryGetLevelAbility(out AbilityBase ability, out int resolvedLevel);

            Assert.That(found, Is.True);
            Assert.That(ability, Is.SameAs(levelTwoAbility));
            Assert.That(resolvedLevel, Is.EqualTo(2));
        }

        [Test]
        public void TryGetLevelAbility_StartingLevelBeyondMax_ReturnsTheClampedLevelsAbility()
        {
            AbilityBase lastAbility = NewAbility();
            OffensiveEquipment equipment =
                AddUnawoken(NewDefinition(Level(ability: NewAbility()), Level(ability: lastAbility)), startingLevel: 7);

            bool found = equipment.TryGetLevelAbility(out AbilityBase ability, out int resolvedLevel);

            Assert.That(found, Is.True);
            Assert.That(ability, Is.SameAs(lastAbility));
            Assert.That(resolvedLevel, Is.EqualTo(2));
        }

        [Test]
        public void TryGetLevelAbility_WithoutDefinition_IsFalseWithNullAbilityAndLevelZero()
        {
            OffensiveEquipment equipment = AddUnawoken(null);

            bool found = equipment.TryGetLevelAbility(out AbilityBase ability, out int resolvedLevel);

            Assert.That(found, Is.False);
            Assert.That(ability, Is.Null);
            Assert.That(resolvedLevel, Is.EqualTo(0));
        }

        [Test]
        public void TryGetLevelAbility_EmptyDefinition_IsFalseWithNullAbilityAndLevelZero()
        {
            OffensiveEquipment equipment = AddUnawoken(NewDefinition());

            bool found = equipment.TryGetLevelAbility(out AbilityBase ability, out int resolvedLevel);

            Assert.That(found, Is.False);
            Assert.That(ability, Is.Null);
            Assert.That(resolvedLevel, Is.EqualTo(0));
        }

        [Test]
        public void TryGetLevelAbility_LevelWithoutAbility_IsFalseButReportsTheResolvedLevel()
        {
            OffensiveEquipment equipment =
                AddUnawoken(NewDefinition(Level(ability: NewAbility()), Level(ability: null)), startingLevel: 2);

            bool found = equipment.TryGetLevelAbility(out AbilityBase ability, out int resolvedLevel);

            Assert.That(found, Is.False);
            Assert.That(ability, Is.Null);
            Assert.That(resolvedLevel, Is.EqualTo(2));
        }

        // ---------------------------------------------------------------- OnValidate: AbilityController sync
        // Spec: in edit mode, when TryGetLevelAbility succeeds, OnValidate makes the sibling AbilityController's
        // default ability the level's; otherwise it leaves the authored default untouched. The authored default is
        // set AFTER the configuration is applied (ApplyModifiedProperties may itself fire OnValidate), so only the
        // explicit OnValidate call can realign it.

        private static void InvokeOnValidate(OffensiveEquipment equipment) =>
            LifecycleInvoker.Invoke(equipment, typeof(global::ShipEquipment), "OnValidate");

        [Test]
        public void OnValidate_LevelWithAbility_SetsItAsTheControllersDefaultAbility()
        {
            AbilityBase levelAbility = NewAbility();
            OffensiveEquipment equipment = AddUnawoken(NewDefinition(Level(ability: levelAbility)));
            _abilityController.SetDefaultAbility(NewAbility());

            InvokeOnValidate(equipment);

            Assert.That(_abilityController.DefaultAbility, Is.SameAs(levelAbility));
        }

        [Test]
        public void OnValidate_OutOfRangeStartingLevel_SyncsTheClampedLevelsAbility()
        {
            AbilityBase lastAbility = NewAbility();
            OffensiveEquipment equipment =
                AddUnawoken(NewDefinition(Level(ability: NewAbility()), Level(ability: lastAbility)), startingLevel: 5);
            _abilityController.SetDefaultAbility(NewAbility());

            InvokeOnValidate(equipment);

            Assert.That(_abilityController.DefaultAbility, Is.SameAs(lastAbility));
        }

        [Test]
        public void OnValidate_WithoutDefinition_LeavesTheAuthoredAbility()
        {
            OffensiveEquipment equipment = AddUnawoken(null);
            AbilityBase authored = NewAbility();
            _abilityController.SetDefaultAbility(authored);

            InvokeOnValidate(equipment);

            Assert.That(_abilityController.DefaultAbility, Is.SameAs(authored));
        }

        [Test]
        public void OnValidate_LevelWithoutAbility_LeavesTheAuthoredAbility()
        {
            OffensiveEquipment equipment = AddUnawoken(NewDefinition(Level(ability: null)));
            AbilityBase authored = NewAbility();
            _abilityController.SetDefaultAbility(authored);

            InvokeOnValidate(equipment);

            Assert.That(_abilityController.DefaultAbility, Is.SameAs(authored));
        }

        // ---------------------------------------------------------------- GetPreviewVisual

        [Test]
        public void GetPreviewVisual_ExplicitVisualRoot_WinsOverTheAimPivot()
        {
            Transform pivot = NewChild(_go.transform, "Pivot");
            Transform visualRoot = NewChild(_go.transform, "VisualRoot");
            GameObject prefab = NewVisualPrefab("LevelVisual", withMuzzle: false);
            OffensiveEquipment equipment = AddUnawoken(NewDefinition(Level(visual: prefab)), configure: so =>
            {
                so.FindProperty("_aimPivot").objectReferenceValue = pivot;
                so.FindProperty("_visualRoot").objectReferenceValue = visualRoot;
            });

            EquipmentVisualOutcome outcome = equipment.GetPreviewVisual(out GameObject previewPrefab,
                                                                        out Transform previewRoot, out _);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.Visual));
            Assert.That(previewPrefab, Is.SameAs(prefab));
            Assert.That(previewRoot, Is.SameAs(visualRoot));
        }

        [Test]
        public void GetPreviewVisual_NoExplicitVisualRoot_UsesTheAimPivot()
        {
            Transform pivot = NewChild(_go.transform, "Pivot");
            GameObject prefab = NewVisualPrefab("LevelVisual", withMuzzle: false);
            OffensiveEquipment equipment = AddUnawoken(NewDefinition(Level(visual: prefab)),
                configure: so => so.FindProperty("_aimPivot").objectReferenceValue = pivot);

            EquipmentVisualOutcome outcome = equipment.GetPreviewVisual(out GameObject previewPrefab,
                                                                        out Transform previewRoot, out _);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.Visual));
            Assert.That(previewPrefab, Is.SameAs(prefab));
            Assert.That(previewRoot, Is.SameAs(pivot));
        }

        private OffensiveEquipment AddUnawokenTwoLevelsOnPivot(Transform pivot, int startingLevel) =>
            AddUnawoken(NewDefinition(Level(visual: NewVisualPrefab("L1", false)),
                                      Level(visual: NewVisualPrefab("L2", false))),
                        startingLevel, so => so.FindProperty("_aimPivot").objectReferenceValue = pivot);

        [Test]
        public void GetPreviewVisual_InRangeStartingLevel_IsThatLevelsVisual()
        {
            Transform pivot = NewChild(_go.transform, "Pivot");
            OffensiveEquipment equipment = AddUnawokenTwoLevelsOnPivot(pivot, 2);

            EquipmentVisualOutcome outcome = equipment.GetPreviewVisual(out GameObject previewPrefab, out _,
                                                                        out int resolvedLevel);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.Visual));
            Assert.That(previewPrefab.name, Is.EqualTo("L2"));
            Assert.That(resolvedLevel, Is.EqualTo(2));
        }

        /// <summary>Was "returns the clamped level's visual": a missing level now previews the placeholder.</summary>
        [Test]
        public void GetPreviewVisual_OutOfRangeStartingLevel_IsPlaceholderLevelMissingUnderTheRoot()
        {
            Transform pivot = NewChild(_go.transform, "Pivot");
            OffensiveEquipment equipment = AddUnawokenTwoLevelsOnPivot(pivot, 9);

            EquipmentVisualOutcome outcome = equipment.GetPreviewVisual(out GameObject previewPrefab,
                                                                        out Transform previewRoot, out int resolvedLevel);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.PlaceholderLevelMissing));
            Assert.That(previewPrefab, Is.Null);
            Assert.That(previewRoot, Is.SameAs(pivot));
            Assert.That(resolvedLevel, Is.EqualTo(2));
        }

        [Test]
        public void GetPreviewVisual_NoDefinition_IsNoLevelsWithBothOutsNull()
        {
            Transform pivot = NewChild(_go.transform, "Pivot");
            OffensiveEquipment equipment = AddUnawoken(null,
                configure: so => so.FindProperty("_aimPivot").objectReferenceValue = pivot);

            EquipmentVisualOutcome outcome = equipment.GetPreviewVisual(out GameObject previewPrefab,
                                                                        out Transform previewRoot, out int resolvedLevel);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.NoLevels));
            Assert.That(previewPrefab, Is.Null);
            Assert.That(previewRoot, Is.Null);
            Assert.That(resolvedLevel, Is.EqualTo(0));
        }

        /// <summary>Was "false with both outs null": a level without a visual now previews the placeholder.</summary>
        [Test]
        public void GetPreviewVisual_LevelWithoutVisual_IsPlaceholderNoVisualUnderTheRoot()
        {
            Transform pivot = NewChild(_go.transform, "Pivot");
            OffensiveEquipment equipment = AddUnawoken(NewDefinition(Level(visual: null)),
                configure: so => so.FindProperty("_aimPivot").objectReferenceValue = pivot);

            EquipmentVisualOutcome outcome = equipment.GetPreviewVisual(out GameObject previewPrefab,
                                                                        out Transform previewRoot, out _);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.PlaceholderNoVisual));
            Assert.That(previewPrefab, Is.Null);
            Assert.That(previewRoot, Is.SameAs(pivot));
        }

        [Test]
        public void GetPreviewVisual_NoVisualRootAtAll_IsNoVisualRootWithBothOutsNull()
        {
            OffensiveEquipment equipment = AddUnawoken(NewDefinition(Level(visual: NewVisualPrefab("L1", false))));

            EquipmentVisualOutcome outcome = equipment.GetPreviewVisual(out GameObject previewPrefab,
                                                                        out Transform previewRoot, out _);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.NoVisualRoot));
            Assert.That(previewPrefab, Is.Null);
            Assert.That(previewRoot, Is.Null);
        }

        [Test]
        public void GetPreviewVisual_VisualRootIsTheEquipmentRoot_IsNoVisualRootWithBothOutsNull()
        {
            OffensiveEquipment equipment = AddUnawoken(NewDefinition(Level(visual: NewVisualPrefab("L1", false))),
                configure: so => so.FindProperty("_visualRoot").objectReferenceValue = _go.transform);

            EquipmentVisualOutcome outcome = equipment.GetPreviewVisual(out GameObject previewPrefab,
                                                                        out Transform previewRoot, out _);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.NoVisualRoot));
            Assert.That(previewPrefab, Is.Null);
            Assert.That(previewRoot, Is.Null);
        }

        /// <summary>The preview's promise: what it reports is exactly what Awake swaps in, under the same root.</summary>
        [Test]
        public void GetPreviewVisual_AfterAwake_MatchesTheVisualActuallySwappedIn()
        {
            (Transform pivot, _, _) = NewAimPivotHierarchy();
            GameObject prefab = NewVisualPrefab("LevelVisual", withMuzzle: true);
            OffensiveEquipment equipment = BuildWithPivot(pivot, prefab);

            EquipmentVisualOutcome outcome = equipment.GetPreviewVisual(out GameObject previewPrefab,
                                                                        out Transform previewRoot, out _);

            Assert.That(outcome, Is.EqualTo(EquipmentVisualOutcome.Visual));
            Assert.That(previewRoot, Is.SameAs(pivot));
            Assert.That(previewRoot.childCount, Is.EqualTo(1));
            Assert.That(previewRoot.GetChild(0).name, Is.EqualTo(previewPrefab.name));
        }

        /// <summary>Same promise for the placeholder: a placeholder preview means Awake swaps in the placeholder.</summary>
        [Test]
        public void GetPreviewVisual_PlaceholderAfterAwake_MatchesThePlaceholderActuallySwappedIn()
        {
            (Transform pivot, _, _) = NewAimPivotHierarchy();
            LogAssert.Expect(LogType.Warning, NoVisualPrefabWarning);
            OffensiveEquipment equipment = BuildWithPivot(pivot, null);

            EquipmentVisualOutcome outcome = equipment.GetPreviewVisual(out _, out Transform previewRoot, out _);

            Assert.That(outcome.IsPlaceholder(), Is.True);
            Assert.That(previewRoot.childCount, Is.EqualTo(1));
            Assert.That(previewRoot.GetChild(0).name, Is.EqualTo(MissingVisualPlaceholder.Name));
        }

        // ---------------------------------------------------------------- DescribePreviewPlaceholder

        [Test]
        public void DescribePreviewPlaceholder_OutOfRangeStartingLevel_NamesTheLevelAndDefinition()
        {
            Transform pivot = NewChild(_go.transform, "Pivot");
            OffensiveEquipment equipment = AddUnawokenTwoLevelsOnPivot(pivot, 9);
            equipment.Definition.name = "Def_Test";
            EquipmentVisualOutcome outcome = equipment.GetPreviewVisual(out _, out _, out int resolvedLevel);

            string text = equipment.DescribePreviewPlaceholder(outcome, resolvedLevel);

            Assert.That(text, Does.Contain("level 9 is out of range for 'Def_Test' (1-2)"));
        }

        [Test]
        public void DescribePreviewPlaceholder_VisualOutcome_IsNull()
        {
            Transform pivot = NewChild(_go.transform, "Pivot");
            OffensiveEquipment equipment = AddUnawokenTwoLevelsOnPivot(pivot, 1);
            EquipmentVisualOutcome outcome = equipment.GetPreviewVisual(out _, out _, out int resolvedLevel);

            Assert.That(equipment.DescribePreviewPlaceholder(outcome, resolvedLevel), Is.Null);
        }

        [Test]
        public void DescribePreviewPlaceholder_NoDefinition_IsNull()
        {
            OffensiveEquipment equipment = AddUnawoken(null);

            Assert.That(equipment.DescribePreviewPlaceholder(EquipmentVisualOutcome.PlaceholderNoVisual, 1), Is.Null);
        }
    }
}
