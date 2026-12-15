using Relic.Gameplay.Data;
using UnityEditor;

[CustomEditor(typeof(ManualBattleMapTemplate))]
public sealed class ManualBattleMapTemplateEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));

        SerializedProperty expedition = serializedObject.FindProperty("expeditionRules");
        EditorGUILayout.PropertyField(expedition, includeChildren: true);

        if (!expedition.FindPropertyRelative("enabled").boolValue)
            DrawPropertiesExcluding(serializedObject, "m_Script", "expeditionRules");

        serializedObject.ApplyModifiedProperties();
    }
}
