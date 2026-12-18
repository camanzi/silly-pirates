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
    /// (an empty one keeps the authored ability); MaxAwakeningPoints, CooldownTurns, StatsConfig and EquipmentType
    /// come from the level / definition; a level's VisualPrefab replaces everything under the visual root (the
    /// explicit _visualRoot, else the offensive aim pivot, never the equipment's root) and the muzzle is re-resolved
    /// from the new visual's MuzzleAnchor (kept when it lived outside the discarded visual, cleared when inside).
    /// A level's AwakeningPoints are read as at least 1 and its Cooldown as at least 0 (validation reports the bad
    /// values; the runtime never trusts them). Without a definition, or with an empty one, exactly one error is
    /// logged in Awake and the equipment runs on safe defaults: Level 0, the authored ability, StatsConfig null,
    /// CooldownTurns 0, MaxAwakeningPoints = FallbackAwakeningPoints, EquipmentType = default. ValidateLevels with
    /// no definition reports a single Error.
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
            Track(ShipEquipmentRig.NewDefinition(EquipmentType.Offensive, levels));

        private static EquipmentLevel Level(int awakeningPoints = 2, int cooldown = 1, AbilityBase ability = null,
                                            EquipmentStatsSO stats = null, GameObject visual = null) =>
            ShipEquipmentRig.Level(awakeningPoints, cooldown, ability, stats, visual);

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

        [Test]
        public void StatsConfig_WithDefinition_IsTheLevelStats()
        {
            var levelTwoStats = NewSO<OffensiveEquipmentStatsSO>();
            EquipmentDefinitionSO definition = NewDefinition(Level(stats: NewSO<OffensiveEquipmentStatsSO>()),
                                                             Level(stats: levelTwoStats));

            OffensiveEquipment equipment = Build(definition, startingLevel: 2);

            Assert.That(equipment.StatsConfig, Is.SameAs(levelTwoStats));
        }

        [Test]
        public void EquipmentType_WithDefinition_IsTheDefinitionType()
        {
            // Healing on purpose: not the enum's default, so the assert cannot pass on a fallback.
            EquipmentDefinitionSO definition = Track(ShipEquipmentRig.NewDefinition(EquipmentType.Healing, Level()));

            OffensiveEquipment equipment = Build(definition);

            Assert.That(equipment.EquipmentType, Is.EqualTo(EquipmentType.Healing));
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
            _ = equipment.StatsConfig;
            _ = equipment.EquipmentType;

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Level_WithoutDefinition_IsZero()
        {
            Assert.That(BuildWithoutDefinition().Level, Is.EqualTo(0));
        }

        [Test]
        public void StatsConfig_WithoutDefinition_IsNull()
        {
            Assert.That(BuildWithoutDefinition().StatsConfig, Is.Null);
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
        public void EquipmentType_WithoutDefinition_IsTheEnumDefault()
        {
            Assert.That(BuildWithoutDefinition().EquipmentType, Is.EqualTo(default(EquipmentType)));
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

            Assert.That(equipment.StatsConfig, Is.Null);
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

        [Test]
        public void Awake_LevelWithoutVisual_KeepsThePrefabVisual()
        {
            (Transform pivot, GameObject oldMesh, Transform oldMuzzle) = NewAimPivotHierarchy();

            OffensiveEquipment equipment = BuildWithPivot(pivot, null);

            Assert.That(oldMesh != null, Is.True);
            Assert.That(equipment.Muzzle, Is.SameAs(oldMuzzle));
        }
    }
}
