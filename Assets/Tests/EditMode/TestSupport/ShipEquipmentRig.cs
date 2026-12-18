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
    /// GridElement.OnEnable looks for a floor that does not exist in EditMode and logs an error on that intended
    /// path: every <see cref="Enable"/> expects it. Same rig as AgilityBoosterEquipmentTests.
    /// </summary>
    internal static class ShipEquipmentRig
    {
        internal const int ToAwakePoints = 1;
        private static readonly Regex NoFloorError = new Regex("no floor found");

        /// <param name="configure">Extra serialized fields to set before the lifecycle runs (Apply is done here).</param>
        internal static T Build<T>(GameObject inactiveGameObject, Action<SerializedObject> configure = null)
            where T : global::ShipEquipment
        {
            T equipment = inactiveGameObject.AddComponent<T>();
            EquipmentStateMachine stateMachine = equipment.GetComponent<EquipmentStateMachine>();
            Assert.That(stateMachine, Is.Not.Null, "RequireComponent should have added the EquipmentStateMachine");

            SerializedObject so = new SerializedObject(equipment);
            so.FindProperty("_toAwakePoints").intValue = ToAwakePoints;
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
