using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Relic.Gameplay.Data;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using AssetDatabase = UnityEditor.AssetDatabase;

namespace Relic.Editor.SkillWorkbench
{
    [CustomPropertyDrawer(typeof(MonsterSkillAnimationEntry))]
    [CustomPropertyDrawer(typeof(MonsterSkillVfxEntry))]
    public sealed class MonsterSkillEntryDrawer : PropertyDrawer
    {
        static SkillEditorCatalog catalog;
        static long stamp;
        static double nextCheck;
        static SkillEditorCatalog Catalog()
        {
            if (EditorApplication.timeSinceStartup < nextCheck) return catalog;
            nextCheck = EditorApplication.timeSinceStartup + 1;
            try
            {
                long next = File.GetLastWriteTimeUtc(SkillEditorCatalog.SourcePath).Ticks;
                if (catalog == null || next != stamp)
                { var loaded = new SkillEditorCatalog(); loaded.Load(); catalog = loaded; stamp = next; }
            }
            catch (Exception) { /* Keep the last usable list while Excel is saving. */ }
            return catalog;
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float height = EditorGUIUtility.singleLineHeight;
            if (!property.isExpanded) return height;
            return Height(property);
        }

        static float Height(SerializedProperty property)
        {
            float height = EditorGUIUtility.singleLineHeight;
            var it = property.Copy(); var end = property.GetEndProperty(); bool enter = true;
            while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
            { height += EditorGUI.GetPropertyHeight(it, true) + 2; enter = false; }
            return height;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var row = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            string id = property.FindPropertyRelative("SkillId").stringValue;
            string owner = property.FindPropertyRelative("MonsterId").stringValue;
            property.isExpanded = EditorGUI.Foldout(row, property.isExpanded, id + " / " + (string.IsNullOrWhiteSpace(owner) ? "공용" : owner), true);
            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;
                var data = Catalog();
                var it = property.Copy(); var end = property.GetEndProperty(); bool enter = true;
                while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
                {
                    enter = false; row.y += row.height + 2; row.height = EditorGUI.GetPropertyHeight(it, true);
                    if (data != null && it.name == "SkillId")
                        Popup(row, it, data.Skills.Where(s => s.Kind == SkillKind.Monster).Select(s => (s.Id, s.Id + " / " + s.Name)));
                    else if (data != null && it.name == "MonsterId")
                        Popup(row, it, new[] { ("", "모든 몬스터 (공용)") }.Concat(data.Monsters.Select(m => (m.MonsterId, m.Name + " (" + m.MonsterId + ")"))));
                    else if (it.name == "stateName" || it.name == "prepareStateName")
                    {
                        var options = States(owner);
                        if (options.Length > 0) Popup(row, it, new[] { "" }.Concat(options).Select(s => (s, s.Length == 0 ? "미설정" : s)));
                        else EditorGUI.PropertyField(row, it, true);
                    }
                    else EditorGUI.PropertyField(row, it, true);
                }
                EditorGUI.indentLevel--;
            }
            EditorGUI.EndProperty();
        }

        static void Popup(Rect rect, SerializedProperty property, IEnumerable<(string id, string label)> source)
        {
            var items = source.GroupBy(s => s.id).Select(g => g.First()).ToList();
            if (!items.Any(s => s.id == property.stringValue)) items.Insert(0, (property.stringValue, property.stringValue.Length == 0 ? "미설정" : property.stringValue + " (원본 ID 없음)"));
            int current = items.FindIndex(s => s.id == property.stringValue);
            int next = EditorGUI.Popup(rect, property.displayName, current, items.Select(s => s.label).ToArray());
            if (next != current) property.stringValue = items[next].id;
        }

        static string[] States(string owner)
        {
            var db = AssetDatabase.LoadAssetAtPath<MonsterPrefabDatabase>("Assets/DB/MonsterPrefabDatabase.asset");
            if (db == null || !db.TryGetPrefab(owner, out var prefab)) return Array.Empty<string>();
            var unit = prefab.GetComponentInChildren<BattleUnitAnimator>(true);
            var animator = unit != null ? new SerializedObject(unit).FindProperty("animator").objectReferenceValue as Animator : null;
            animator ??= prefab.GetComponentInChildren<Animator>(true);
            var runtime = animator != null ? animator.runtimeAnimatorController : null;
            var controller = (runtime is AnimatorOverrideController overrides ? overrides.runtimeAnimatorController : runtime) as AnimatorController;
            return controller == null ? Array.Empty<string>() : controller.layers.SelectMany(l => Names(l.stateMachine)).Distinct().OrderBy(s => s).ToArray();
        }
        static IEnumerable<string> Names(AnimatorStateMachine machine) => machine.states.Select(s => s.state.name).Concat(machine.stateMachines.SelectMany(s => Names(s.stateMachine)));
    }
}
