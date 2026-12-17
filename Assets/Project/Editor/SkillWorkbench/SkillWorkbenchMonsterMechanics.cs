using System;
using System.Linq;
using Relic.Gameplay.Data;
using UnityEditor;
using UnityEngine;
using AssetDatabase = UnityEditor.AssetDatabase;

namespace Relic.Editor.SkillWorkbench
{
    public sealed partial class SkillWorkbenchWindow
    {
        const string MechanicDatabasePath = "Assets/DB/MonsterMechanicDatabase.asset";
        bool showMechanics;
        Vector2 mechanicScroll;

        void DrawMonsterMechanics()
        {
            var source = AssetDatabase.LoadAssetAtPath<MonsterMechanicDatabase>(MechanicDatabasePath);
            if (source == null) { EditorGUILayout.HelpBox("몬스터 기믹 DB가 없습니다: " + MechanicDatabasePath, MessageType.Warning); return; }
            var document = workspace.Open(source);
            using var serialized = new SerializedObject(document.Draft);
            serialized.Update();
            var entries = serialized.FindProperty("Entries");
            EditorGUILayout.HelpBox("특성·AI 규칙과 스킬 밖의 연출 연결을 함께 관리합니다. 수치 설정은 DB, 프리팹 설정은 연결된 실제 원본에 저장됩니다.", MessageType.Info);
            if (GUILayout.Button("기믹 추가"))
            {
                Undo.RecordObject(document.Draft, "기믹 추가");
                ((MonsterMechanicDatabase)document.Draft).Entries.Add(new MonsterMechanicEntry());
                document.Mark("몬스터 기믹 추가");
                serialized.Update();
            }
            using (var scroll = new EditorGUILayout.ScrollViewScope(mechanicScroll))
            {
                mechanicScroll = scroll.scrollPosition;
                var database = (MonsterMechanicDatabase)document.Draft;
                for (int i = 0; i < entries.arraySize; i++)
                {
                    var entry = database.Entries[i];
                    if (entry == null) continue;
                    var ids = entry.MonsterIds ?? Array.Empty<string>();
                    if (ownerFilter != "전체" && ownerFilter != "미연결" && !ids.Contains(ownerFilter)) continue;
                    if (ownerFilter == "미연결" && ids.Length != 0) continue;
                    if (gradeFilter != "전체" && !catalog.Monsters.Any(m => ids.Contains(m.MonsterId) && SkillEditorCatalog.GradeName(m.Grade) == gradeFilter)) continue;
                    string searchable = entry.MechanicId + " " + entry.Name + " " + entry.Description + " " + string.Join(" ", ids);
                    if (!string.IsNullOrWhiteSpace(query) && searchable.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        EditorGUILayout.LabelField(entry.Name + " · " + string.Join(", ", ids), EditorStyles.boldLabel);
                        EditorGUI.BeginChangeCheck();
                        var property = entries.GetArrayElementAtIndex(i);
                        foreach (string field in new[] { "MechanicId", "Name", "Trigger", "Description", "Implementation", "SourcePrefab", "ComponentType", "PropertyPaths", "Parameters" })
                            EditorGUILayout.PropertyField(property.FindPropertyRelative(field), true);
                        DrawMechanicIds(property.FindPropertyRelative("MonsterIds"), catalog.Monsters.Select(m => m.MonsterId));
                        DrawMechanicIds(property.FindPropertyRelative("SkillIds"), catalog.Skills.Where(k => k.Kind == SkillKind.Monster).Select(k => k.Id));
                        DrawMechanicIds(property.FindPropertyRelative("EffectIds"), MechanicEffectIds());
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(document.Draft, "기믹 DB 수정");
                            serialized.ApplyModifiedProperties(); document.Mark("몬스터 기믹 " + entry.MechanicId);
                        }
                        if (entry.Implementation != null && GUILayout.Button("구현 코드 위치")) EditorGUIUtility.PingObject(entry.Implementation);
                        DrawMechanicSource(entry);
                        if (GUILayout.Button("기믹 연결 삭제"))
                        {
                            Undo.RecordObject(document.Draft, "기믹 삭제");
                            entries.DeleteArrayElementAtIndex(i); serialized.ApplyModifiedProperties();
                            document.Mark("몬스터 기믹 삭제"); break;
                        }
                    }
                }
            }
            hasUnsavedChanges = workspace.HasChanges;
        }

        System.Collections.Generic.IEnumerable<string> MechanicEffectIds() =>
            catalog.Workbook.Values.SelectMany(rows => rows).Where(row => row.ContainsKey("EffectId")).Select(row => row["EffectId"]);

        static void DrawMechanicIds(SerializedProperty array, System.Collections.Generic.IEnumerable<string> ids)
        {
            EditorGUILayout.LabelField(array.displayName);
            var known = ids.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToArray();
            for (int i = 0; i < array.arraySize; i++)
            {
                var item = array.GetArrayElementAtIndex(i);
                string current = item.stringValue;
                var options = new[] { "" }.Concat(known).ToList();
                if (!options.Contains(current)) options.Add(current);
                using (new EditorGUILayout.HorizontalScope())
                {
                    int selected = EditorGUILayout.Popup(Math.Max(0, options.IndexOf(current)), options.Select(id => string.IsNullOrEmpty(id) ? "(미지정)" : id).ToArray());
                    item.stringValue = options[selected];
                    if (GUILayout.Button("삭제", GUILayout.Width(48))) { array.DeleteArrayElementAtIndex(i); break; }
                }
            }
            if (GUILayout.Button(array.displayName + " 추가"))
            { array.InsertArrayElementAtIndex(array.arraySize); array.GetArrayElementAtIndex(array.arraySize - 1).stringValue = ""; }
        }

        void DrawMechanicSource(MonsterMechanicEntry entry)
        {
            if (entry.SourcePrefab == null || string.IsNullOrEmpty(entry.ComponentType)) return;
            string key = "mechanic-source/" + entry.MechanicId;
            folds.TryGetValue(key, out bool expanded);
            expanded = EditorGUILayout.Foldout(expanded, "실제 프리팹 설정 (공유 원본)", true); folds[key] = expanded;
            if (!expanded) return;
            var document = workspace.Open(entry.SourcePrefab);
            var target = document.Targets.OfType<Component>().FirstOrDefault(c => c.GetType().Name == entry.ComponentType || c.GetType().FullName == entry.ComponentType);
            if (target == null) { EditorGUILayout.HelpBox("연결 컴포넌트가 없습니다: " + entry.ComponentType, MessageType.Error); return; }
            using var serialized = new SerializedObject(target);
            serialized.Update(); EditorGUI.BeginChangeCheck();
            foreach (string path in entry.PropertyPaths ?? Array.Empty<string>())
            {
                var property = serialized.FindProperty(path);
                if (property == null) EditorGUILayout.HelpBox("설정 경로가 없습니다: " + path, MessageType.Error);
                else EditorGUILayout.PropertyField(property, true);
            }
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(target, "몬스터 기믹 원본 수정"); serialized.ApplyModifiedProperties();
                document.Mark("기믹 원본 " + entry.MechanicId);
            }
        }

        void ValidateMonsterMechanics()
        {
            var source = AssetDatabase.LoadAssetAtPath<MonsterMechanicDatabase>(MechanicDatabasePath);
            if (source == null) return;
            var database = workspace.Current(source) as MonsterMechanicDatabase;
            validation.AddRange(database.ValidateDefinitions());
            var effects = new System.Collections.Generic.HashSet<string>(MechanicEffectIds(), StringComparer.Ordinal);
            foreach (var entry in database.Entries.Where(e => e != null))
            {
                foreach (string id in entry.MonsterIds ?? Array.Empty<string>())
                    if (!catalog.Monsters.Any(m => m.MonsterId == id)) validation.Add(entry.MechanicId + ": 없는 몬스터 " + id);
                foreach (string id in entry.EffectIds ?? Array.Empty<string>())
                    if (!effects.Contains(id)) validation.Add(entry.MechanicId + ": 없는 효과 " + id);
                foreach (string id in entry.SkillIds ?? Array.Empty<string>())
                    if (!catalog.Skills.Any(k => k.Kind == SkillKind.Monster && k.Id == id)) validation.Add(entry.MechanicId + ": 없는 몬스터 스킬 " + id);
                if (entry.Implementation == null) validation.Add(entry.MechanicId + ": 구현 참조 없음");
                if (entry.SourcePrefab == null || string.IsNullOrEmpty(entry.ComponentType)) continue;
                var prefab = workspace.Current(entry.SourcePrefab) as GameObject;
                var component = prefab.GetComponentsInChildren<Component>(true).FirstOrDefault(c => c != null && (c.GetType().Name == entry.ComponentType || c.GetType().FullName == entry.ComponentType));
                if (component == null) { validation.Add(entry.MechanicId + ": 연결 컴포넌트 없음"); continue; }
                using var serialized = new SerializedObject(component);
                foreach (string path in entry.PropertyPaths ?? Array.Empty<string>())
                    if (serialized.FindProperty(path) == null) validation.Add(entry.MechanicId + ": 없는 설정 " + path);
            }
            validation.AddRange(workspace.Conflicts());
        }
    }
}
