using Relic.Gameplay.Data;
using UnityEditor;

[CustomEditor(typeof(ManualBattleMapTemplate))]
public sealed class ManualBattleMapTemplateEditor : Editor
{
    public override bool RequiresConstantRepaint() => EditorApplication.isPlaying;

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("맵 시드 설정", EditorStyles.boldLabel);
        SerializedProperty useFixed = serializedObject.FindProperty("useFixedSeedId");
        EditorGUILayout.PropertyField(useFixed, new UnityEngine.GUIContent("고정 시드 ID 사용"));
        using (new EditorGUI.DisabledScope(!useFixed.boolValue))
            EditorGUILayout.PropertyField(serializedObject.FindProperty("fixedSeedId"),
                new UnityEngine.GUIContent("고정 시드 ID"));

        MapRuntimeData map = EditorApplication.isPlaying && DataManager.Instance != null
            ? DataManager.Instance.MapRuntimeStore?.Get() : null;
        string current = map?.HasMapSeed == true && map.SeedSource == target
            ? map.MapSeedId.ToString() : "—";
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.TextField("현재 시드 ID", current);
        EditorGUILayout.Space();

        SerializedProperty expedition = serializedObject.FindProperty("expeditionRules");
        EditorGUILayout.PropertyField(expedition, includeChildren: true);

        if (!expedition.FindPropertyRelative("enabled").boolValue)
            DrawPropertiesExcluding(serializedObject, "m_Script", "expeditionRules", "useFixedSeedId", "fixedSeedId");

        serializedObject.ApplyModifiedProperties();
    }
}
