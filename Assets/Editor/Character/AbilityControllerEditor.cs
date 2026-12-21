using UnityEditor;
using UnityEngine;

/// <summary>
/// On a ship equipment whose definition gives its starting level an ability, the default ability is not authored
/// here: <see cref="ShipEquipment"/> assigns it when it loads. The field is then drawn read-only, with its source,
/// and realigned if it has drifted (e.g. the level's ability was changed inside the definition asset).
/// Everywhere else (characters, equipment without a definition or without a level ability) it stays editable.
/// </summary>
[CustomEditor(typeof(AbilityController))]
[CanEditMultipleObjects]
public class AbilityControllerEditor : Editor
{
    private SerializedProperty _defaultAbility;
    private SerializedProperty _activeAbility;

    private void OnEnable()
    {
        _defaultAbility = serializedObject.FindProperty("_defaultAbility");
        _activeAbility = serializedObject.FindProperty("_activeAbility");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.ObjectField("Script", MonoScript.FromMonoBehaviour((AbilityController)target),
                                        typeof(MonoScript), false);

        ShipEquipment equipment = serializedObject.isEditingMultipleObjects
            ? null
            : ((AbilityController)target).GetComponent<ShipEquipment>();

        if (equipment != null && equipment.TryGetLevelAbility(out AbilityBase levelAbility, out int resolvedLevel))
        {
            if (_defaultAbility.objectReferenceValue != levelAbility)
                _defaultAbility.objectReferenceValue = levelAbility;

            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.PropertyField(_defaultAbility);
            EditorGUILayout.HelpBox(
                $"Set by '{equipment.Definition.name}', level {resolvedLevel} ({nameof(ShipEquipment)}). " +
                "Change the definition or the starting level to change it.", MessageType.Info);
        }
        else
        {
            EditorGUILayout.PropertyField(_defaultAbility);
        }

        EditorGUILayout.PropertyField(_activeAbility);
        serializedObject.ApplyModifiedProperties();
    }
}
