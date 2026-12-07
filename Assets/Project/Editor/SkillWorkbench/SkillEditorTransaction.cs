using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Relic.Gameplay.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using AssetDatabase = UnityEditor.AssetDatabase;

namespace Relic.Editor.SkillWorkbench
{
    public sealed class SkillEditDocument : IDisposable
    {
        public string Path;
        public string DiskHash;
        public Object Original;
        public Object Draft;
        public string Baseline;
        public string OriginalJson;
        public bool IsPrefab;
        public bool IsScene;
        public Scene PreviewScene;
        public Component SceneOriginal;
        public Component SceneDraft;
        public readonly HashSet<string> SceneProperties = new();
        public bool Dirty => Draft != null && PrefabDirty;
        public bool PrefabDirty;
        public readonly HashSet<string> Changes = new();
        public readonly HashSet<string> ExistingMissingReferences = new();
        public readonly Dictionary<string, string> OriginalFields = new();
        public IEnumerable<Object> Targets => IsScene ? new Object[] { SceneDraft } : IsPrefab
            ? ((GameObject)Draft).GetComponentsInChildren<Component>(true).Where(c => c != null).Cast<Object>()
            : new[] { Draft };
        public Dictionary<string, string> Fields()
        {
            var values = new Dictionary<string, string>();
            foreach (var target in Targets)
            {
                string prefix = target is Component component
                    ? AnimationUtility.CalculateTransformPath(component.transform, ((GameObject)Draft).transform) + "/" + component.GetType().Name + "#" + component.GetInstanceID() + "/"
                    : "";
                using var so = new SerializedObject(target); var it = so.GetIterator();
                while (it.NextVisible(true))
                {
                    if (it.propertyType == SerializedPropertyType.Generic) continue;
                    string value;
                    if (it.propertyType == SerializedPropertyType.ObjectReference)
                    {
                        Object obj = it.objectReferenceValue;
                        value = obj == null ? "(없음)" : AssetDatabase.GetAssetPath(obj) + " / " + obj.name;
                    }
                    else if (it.propertyType == SerializedPropertyType.String) value = it.stringValue;
                    else if (it.propertyType == SerializedPropertyType.Boolean) value = it.boolValue.ToString();
                    else if (it.propertyType == SerializedPropertyType.Float) value = it.doubleValue.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                    else if (it.propertyType == SerializedPropertyType.Enum) value = it.enumValueIndex.ToString();
                    else if (it.propertyType == SerializedPropertyType.Integer || it.propertyType == SerializedPropertyType.ArraySize) value = it.longValue.ToString();
                    else value = it.boxedValue?.ToString() ?? "";
                    values[prefix + it.propertyPath] = value;
                }
            }
            return values;
        }
        public IEnumerable<string> Diff()
        {
            var current = Fields();
            foreach (string key in OriginalFields.Keys.Union(current.Keys))
            {
                string before = OriginalFields.TryGetValue(key, out string a) ? a : "(항목 없음)";
                string after = current.TryGetValue(key, out string b) ? b : "(항목 없음)";
                if (before != after) yield return key + "\n" + before + "  →  " + after;
            }
        }
        public string Snapshot()
        {
            if (IsScene) return EditorJsonUtility.ToJson(SceneDraft);
            if (!IsPrefab) return EditorJsonUtility.ToJson(Draft);
            return string.Join("\n", ((GameObject)Draft).GetComponentsInChildren<Transform>(true).SelectMany(t =>
                new[] { EditorJsonUtility.ToJson(t.gameObject) }.Concat(t.GetComponents<Component>()
                    .Where(c => c != null).Select(c => EditorJsonUtility.ToJson(c)))));
        }
        public void Mark(string description) { Changes.Add(description); RefreshDirty(); }
        public void Touch(string propertyPath) { if (IsScene) SceneProperties.Add(propertyPath); }
        public void RefreshDirty() { PrefabDirty = Draft != null && Snapshot() != Baseline; }
        public void Dispose()
        {
            if (Draft == null) return;
            foreach (var target in Targets) Undo.ClearUndo(target);
            if (IsScene) EditorSceneManager.ClosePreviewScene(PreviewScene);
            else if (IsPrefab) PrefabUtility.UnloadPrefabContents((GameObject)Draft);
            else Object.DestroyImmediate(Draft);
            Draft = null;
        }
    }

    // A workspace owns isolated ScriptableObject copies / prefab contents, never the source workbook.
    public sealed class SkillEditorTransaction : IDisposable
    {
        readonly Dictionary<string, SkillEditDocument> documents = new(StringComparer.Ordinal);
        public IEnumerable<SkillEditDocument> Documents => documents.Values;
        public IEnumerable<SkillEditDocument> Changed => Documents.Where(d => d.Dirty);
        public bool HasChanges => Changed.Any();
        public static bool AllowedPath(string path) => path != null && path.StartsWith("Assets/", StringComparison.Ordinal) &&
            !path.Contains("..") && !path.StartsWith("Assets/ExcelSource/", StringComparison.OrdinalIgnoreCase) &&
            !path.StartsWith("Assets/Resources/Data/", StringComparison.OrdinalIgnoreCase) &&
            (path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase));

        public SkillEditDocument Open(Object source)
        {
            string path = AssetDatabase.GetAssetPath(source);
            if (!AllowedPath(path)) throw new InvalidOperationException("편집 가능한 DB/프리팹 원본이 아닙니다: " + path);
            if (documents.TryGetValue(path, out var existing)) return existing;
            var root = AssetDatabase.LoadMainAssetAtPath(path);
            if (EditorUtility.IsDirty(root)) throw new InvalidOperationException("다른 Inspector의 저장되지 않은 변경이 있습니다. 먼저 저장하세요: " + path);
            var doc = new SkillEditDocument { Path = path, Original = root, DiskHash = SkillEditorCatalog.Hash(path), IsPrefab = root is GameObject };
            if (doc.IsPrefab) doc.Draft = PrefabUtility.LoadPrefabContents(path);
            else
            {
                if (!(root is ScriptableObject)) throw new InvalidOperationException("지원하지 않는 에셋입니다: " + path);
                doc.OriginalJson = EditorJsonUtility.ToJson(root);
                doc.Draft = Object.Instantiate(root);
                doc.Draft.name = root.name;
                // HideAndDontSave also includes NotEditable, which disables PropertyField.
                // Keep the isolated draft hidden/nonpersistent while allowing serialized edits.
                doc.Draft.hideFlags = HideFlags.HideAndDontSave & ~HideFlags.NotEditable;
            }
            doc.Baseline = doc.Snapshot();
            foreach (var pair in doc.Fields()) doc.OriginalFields.Add(pair.Key, pair.Value);
            IEnumerable<Object> targets = doc.IsPrefab ? ((GameObject)doc.Draft).GetComponentsInChildren<Component>(true).Where(c => c != null).Cast<Object>() : new[] { doc.Draft };
            foreach (var target in targets)
            {
                using var so = new SerializedObject(target); var it = so.GetIterator();
                while (it.NextVisible(true))
                    if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue == null && it.objectReferenceInstanceIDValue != 0)
                        doc.ExistingMissingReferences.Add(target.GetInstanceID() + ":" + it.propertyPath);
            }
            documents.Add(path, doc);
            return doc;
        }

        // Only an explicitly selected, saved and clean scene component can be edited.
        // Its serialized presentation properties are copied back individually at commit.
        public SkillEditDocument OpenSceneComponent(BattleUnitAnimator source)
        {
            Scene scene = source.gameObject.scene;
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path) || !scene.path.StartsWith("Assets/", StringComparison.Ordinal))
                throw new InvalidOperationException("먼저 씬을 Assets 내부에 저장하세요.");
            string key = scene.path + ":" + source.GetInstanceID();
            if (documents.TryGetValue(key, out var existing)) return existing;
            if (scene.isDirty) throw new InvalidOperationException("씬의 기존 변경을 먼저 저장하세요: " + scene.path);
            foreach (var previous in documents.Where(p => p.Value.IsScene && p.Value.Path == scene.path).ToArray())
            {
                if (previous.Value.Dirty)
                    throw new InvalidOperationException("같은 씬의 다른 연출을 편집하려면 현재 변경을 먼저 저장/취소하세요.");
                previous.Value.Dispose(); documents.Remove(previous.Key);
            }
            var previewScene = EditorSceneManager.NewPreviewScene();
            var parent = new GameObject("SkillSceneDraft");
            SceneManager.MoveGameObjectToScene(parent, previewScene); parent.SetActive(false);
            var clone = Object.Instantiate(source.gameObject, parent.transform, false);
            var component = clone.GetComponent<BattleUnitAnimator>();
            if (component == null) { EditorSceneManager.ClosePreviewScene(previewScene); throw new InvalidOperationException("씬 연출 복제 실패"); }
            var doc = new SkillEditDocument
            {
                Path = scene.path, Original = source, OriginalJson = EditorJsonUtility.ToJson(source),
                Draft = clone, IsScene = true, SceneOriginal = source, SceneDraft = component,
                PreviewScene = previewScene, DiskHash = SkillEditorCatalog.Hash(scene.path)
            };
            doc.Baseline = doc.Snapshot();
            foreach (var pair in doc.Fields()) doc.OriginalFields.Add(pair.Key, pair.Value);
            using (var so = new SerializedObject(component))
            {
                var it = so.GetIterator();
                while (it.NextVisible(true))
                    if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue == null && it.objectReferenceInstanceIDValue != 0)
                        doc.ExistingMissingReferences.Add(component.GetInstanceID() + ":" + it.propertyPath);
            }
            documents.Add(key, doc);
            return doc;
        }

        public Object Current(Object source)
        {
            if (source == null) return null;
            return documents.TryGetValue(AssetDatabase.GetAssetPath(source), out var doc) ? doc.Draft : source;
        }

        public List<string> Conflicts()
        {
            var issues = new List<string>();
            foreach (var doc in Changed)
            {
                if (!AllowedPath(doc.Path) && !(doc.IsScene && doc.Path.StartsWith("Assets/", StringComparison.Ordinal) && doc.Path.EndsWith(".unity", StringComparison.Ordinal)))
                    issues.Add("저장 금지 경로: " + doc.Path);
                if (SkillEditorCatalog.Hash(doc.Path) != doc.DiskHash) issues.Add("외부 파일 변경: " + doc.Path);
                if (EditorUtility.IsDirty(doc.Original)) issues.Add("외부 Inspector 변경: " + doc.Path);
                if (!doc.IsPrefab && EditorJsonUtility.ToJson(doc.Original) != doc.OriginalJson) issues.Add("메모리 원본 변경: " + doc.Path);
                if (doc.IsScene && (doc.SceneOriginal == null || doc.SceneOriginal.gameObject.scene.isDirty))
                    issues.Add("씬에 외부 변경이 있습니다: " + doc.Path);
                if (!AssetDatabase.IsOpenForEdit(doc.Path, StatusQueryOptions.ForceUpdate)) issues.Add("쓰기 권한/체크아웃 필요: " + doc.Path);
                if ((File.GetAttributes(doc.Path) & FileAttributes.ReadOnly) != 0) issues.Add("읽기 전용 파일: " + doc.Path);
            }
            return issues;
        }

        public void Save()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("재생 모드에서는 원본을 저장할 수 없습니다.");
            var conflicts = Conflicts();
            if (conflicts.Count > 0) throw new InvalidOperationException(string.Join("\n", conflicts));
            var pending = Changed.ToArray();
            var backups = pending.ToDictionary(d => d.Path, d => File.ReadAllBytes(d.Path));
            // A durable recovery copy survives an editor/process interruption during a multi-file save.
            string recovery = "Library/SkillWorkbenchRecovery/" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fffffff");
            Directory.CreateDirectory(recovery);
            File.WriteAllLines(recovery + "/paths.txt", pending.Select(d => d.Path));
            for (int i = 0; i < pending.Length; i++) File.WriteAllBytes(recovery + "/" + i + ".backup", backups[pending[i].Path]);
            try
            {
                foreach (var doc in pending)
                {
                    if (doc.IsScene)
                    {
                        using var from = new SerializedObject(doc.SceneDraft);
                        using var to = new SerializedObject(doc.SceneOriginal);
                        foreach (string propertyPath in doc.SceneProperties)
                        {
                            var property = from.FindProperty(propertyPath);
                            if (property == null || to.FindProperty(propertyPath) == null) throw new InvalidOperationException("씬 속성을 찾을 수 없습니다: " + propertyPath);
                            to.CopyFromSerializedProperty(property);
                        }
                        to.ApplyModifiedPropertiesWithoutUndo();
                        PrefabUtility.RecordPrefabInstancePropertyModifications(doc.SceneOriginal);
                        EditorSceneManager.MarkSceneDirty(doc.SceneOriginal.gameObject.scene);
                        if (!EditorSceneManager.SaveScene(doc.SceneOriginal.gameObject.scene))
                            throw new IOException("씬 저장 실패: " + doc.Path);
                    }
                    else if (doc.IsPrefab)
                    {
                        PrefabUtility.SaveAsPrefabAsset((GameObject)doc.Draft, doc.Path, out bool success);
                        if (!success) throw new IOException("프리팹 저장 실패: " + doc.Path);
                    }
                    else
                    {
                        string name = doc.Original.name; HideFlags flags = doc.Original.hideFlags;
                        EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(doc.Draft), doc.Original);
                        doc.Original.name = name; doc.Original.hideFlags = flags;
                        EditorUtility.SetDirty(doc.Original);
                        AssetDatabase.SaveAssetIfDirty(doc.Original);
                        // Existing DBs keep lookup dictionaries: invalidate them after writing only that asset.
                        var initialize = doc.Original.GetType().GetMethod("Initialize", Type.EmptyTypes);
                        if (initialize != null) initialize.Invoke(doc.Original, null);
                        else doc.Original.GetType().GetMethod("RebuildCache", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(doc.Original, null);
                    }
                }
                File.WriteAllText(recovery + "/complete", "Saved");
            }
            catch (Exception error)
            {
                var failures = new List<string>();
                foreach (var doc in pending)
                {
                    try
                    {
                        if (!doc.IsPrefab) EditorJsonUtility.FromJsonOverwrite(doc.OriginalJson, doc.Original);
                        if (doc.IsScene)
                        {
                            PrefabUtility.RecordPrefabInstancePropertyModifications(doc.SceneOriginal);
                            EditorSceneManager.SaveScene(doc.SceneOriginal.gameObject.scene);
                        }
                        File.WriteAllBytes(doc.Path, backups[doc.Path]);
                        AssetDatabase.ImportAsset(doc.Path, ImportAssetOptions.ForceUpdate);
                    }
                    catch (Exception restore) { failures.Add(doc.Path + ": " + restore.Message); }
                }
                throw new IOException("저장 실패. 원본 복구 " + (failures.Count == 0 ? "완료" : "일부 실패") +
                    "\n복구 사본: " + recovery + "\n" + string.Join("\n", failures), error);
            }
            Dispose();
        }

        public void Dispose()
        {
            foreach (var doc in documents.Values) doc.Dispose();
            documents.Clear();
        }
    }
}
