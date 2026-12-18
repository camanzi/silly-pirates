using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace SillyPirates.Tests.EditMode
{
    /// <summary>
    /// Builds a real ShipEquipment subclass with its real EquipmentStateMachine on an inactive GameObject and runs
    /// its lifecycle by reflection in Unity's order (Awake on both, OnEnable, Start on the state machine), so
    /// AddAwakeningPoints drives the real awakening and OnActiveChanged hooks.
    ///
    /// Every equipment reads its awakening points, stats, cooldown and type from an EquipmentDefinitionSO: build it
    /// with <see cref="NewDefinition"/> (or <see cref="NewDefaultDefinition"/>) and hand it to <see cref="Build{T}"/>.
    /// Passing null is the deliberate "no definition" path: ShipEquipment logs an error in Awake, and the caller
    /// must expect it (<see cref="MissingDefinitionError"/>).
    ///
    /// GridElement.OnEnable looks for a floor that does not exist in EditMode and logs an error on that intended
    /// path: every <see cref="Enable"/> expects it.
    /// </summary>
    internal static class ShipEquipmentRig
    {
        /// <summary>The awakening points of the level built by <see cref="Level"/> by default.</summary>
        internal const int ToAwakePoints = 1;

        /// <summary>The error ShipEquipment logs when it loads without a definition.</summary>
        internal static readonly Regex MissingDefinitionError = new Regex("has no EquipmentDefinitionSO");

        private static readonly Regex NoFloorError = new Regex("no floor found");

        /// <summary>One level: no ability and no stats by default, so it keeps the authored ability.</summary>
        internal static EquipmentLevel Level(int awakeningPoints = ToAwakePoints, int cooldown = 0,
                                             AbilityBase ability = null, EquipmentStatsSO stats = null,
                                             GameObject visual = null) =>
            new EquipmentLevel(ability, stats, awakeningPoints, cooldown, visual);

        /// <summary>
        /// A fresh definition built through its <c>Configure</c> seam. Untracked: the caller owns it and must
        /// destroy it (in a ScriptableObjectFixture, wrap it in <c>Track(...)</c>).
        /// </summary>
        internal static EquipmentDefinitionSO NewDefinition(EquipmentType type, params EquipmentLevel[] levels)
        {
            EquipmentDefinitionSO definition = ScriptableObject.CreateInstance<EquipmentDefinitionSO>();
            definition.Configure(type, levels);
            return definition;
        }

        /// <summary>A one-level definition: <see cref="ToAwakePoints"/>, no cooldown, no stats, no ability. Untracked.</summary>
        internal static EquipmentDefinitionSO NewDefaultDefinition(EquipmentType type) => NewDefinition(type, Level());

        /// <param name="definition">The equipment's definition; null only to exercise the missing-definition path.</param>
        /// <param name="configure">Extra serialized fields to set before the lifecycle runs (Apply is done here).</param>
        internal static T Build<T>(GameObject inactiveGameObject, EquipmentDefinitionSO definition,
                                   Action<SerializedObject> configure = null)
            where T : global::ShipEquipment
        {
            T equipment = inactiveGameObject.AddComponent<T>();
            EquipmentStateMachine stateMachine = equipment.GetComponent<EquipmentStateMachine>();
            Assert.That(stateMachine, Is.Not.Null, "RequireComponent should have added the EquipmentStateMachine");

            SerializedObject so = new SerializedObject(equipment);
            so.FindProperty("_definition").objectReferenceValue = definition;
            configure?.Invoke(so);
            so.ApplyModifiedPropertiesWithoutUndo();

            LifecycleInvoker.Invoke(equipment, typeof(global::ShipEquipment), "Awake");
            LifecycleInvoker.Invoke(stateMachine, typeof(EquipmentStateMachine), "Awake");
            Enable(equipment);
            LifecycleInvoker.Invoke(stateMachine, typeof(EquipmentStateMachine), "Start");
            return equipment;
        }

        internal static void Enable(global::ShipEquipment equipment)
        {
            LogAssert.Expect(LogType.Error, NoFloorError);
            LifecycleInvoker.Invoke(equipment, typeof(global::ShipEquipment), "OnEnable");
        }

        internal static void Disable(global::ShipEquipment equipment) =>
            LifecycleInvoker.Invoke(equipment, typeof(global::ShipEquipment), "OnDisable");
    }
}
