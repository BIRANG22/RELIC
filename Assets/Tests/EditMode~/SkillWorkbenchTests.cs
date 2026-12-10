using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Relic.Editor.SkillWorkbench;
using Relic.Gameplay.Data;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using AssetDatabase = UnityEditor.AssetDatabase;

public class SkillWorkbenchTests
{
    [TestCase("Assets/DB/SkillVfxDatabase.asset", true)]
    [TestCase("Assets/Project/PrefabsR/Monster/Muck.prefab", true)]
    [TestCase("Assets/ExcelSource/GameData.xlsx", false)]
    [TestCase("Assets/ExcelSource/Unexpected.asset", false)]
    [TestCase("Assets/Resources/Data/GameDataRuntime.csv", false)]
    [TestCase("Assets/Resources/Data/Generated.asset", false)]
    [TestCase("Assets/../Outside.asset", false)]
    [TestCase("Packages/Test.asset", false)]
    [TestCase("Assets/Test.unity", false)]
    public void SaveBoundaryRejectsSourceAndGeneratedData(string path, bool allowed)
    {
        Assert.That(SkillEditorTransaction.AllowedPath(path), Is.EqualTo(allowed));
    }

    [Test]
    public void CatalogReadsBothKindsWithoutChangingExcelOrCsv()
    {
        string excel = SkillEditorCatalog.Hash(SkillEditorCatalog.SourcePath);
        string csv = SkillEditorCatalog.Hash(SkillEditorCatalog.RuntimePath);
        var catalog = new SkillEditorCatalog(); catalog.Load();
        Assert.That(catalog.Skills.Any(s => s.Kind == SkillKind.Character));
        Assert.That(catalog.Skills.Any(s => s.Kind == SkillKind.Monster));
        Assert.That(catalog.Skills.GroupBy(s => s.Key).All(g => g.Count() == 1));
        Assert.That(SkillEditorCatalog.Hash(SkillEditorCatalog.SourcePath), Is.EqualTo(excel));
        Assert.That(SkillEditorCatalog.Hash(SkillEditorCatalog.RuntimePath), Is.EqualTo(csv));
    }

    [Test]
    public void MonsterPresentationIndexExcludesMovement()
    {
        var catalog = new SkillEditorCatalog();
        catalog.Monsters.Add(new MonsterMasterData { MonsterId = "Mon_Test", PossSkillId01 = "move", PossSkillId02 = "attack", PossSkillId03 = "buff" });
        catalog.Skills.Add(new SkillRecord { Kind = SkillKind.Monster, Id = "move", Monster = new MonsterSkillData { TimelineNotation = TimelineActionType.Move } });
        catalog.Skills.Add(new SkillRecord { Kind = SkillKind.Monster, Id = "attack", Monster = new MonsterSkillData { TimelineNotation = TimelineActionType.Attack, EffectIds = "E_Move" } });
        catalog.Skills.Add(new SkillRecord { Kind = SkillKind.Monster, Id = "buff", Monster = new MonsterSkillData { TimelineNotation = TimelineActionType.Buff } });
        Assert.That(catalog.MonsterSlot("Mon_Test", "move"), Is.EqualTo(0));
        Assert.That(catalog.MonsterSlot("Mon_Test", "attack"), Is.EqualTo(1));
        Assert.That(catalog.MonsterSlot("Mon_Test", "buff"), Is.EqualTo(2));
    }

    [Test]
    public void NewArrayEntryDoesNotCopyPreviousSkillReference()
    {
        var db = ScriptableObject.CreateInstance<SkillVfxDatabase>();
        try
        {
            var so = new SerializedObject(db); var array = so.FindProperty("entries");
            var first = SkillEditorProperties.Append(array);
            first.FindPropertyRelative("SkillId").stringValue = "existing";
            first.FindPropertyRelative("ProjectileVfx").FindPropertyRelative("travelDuration").floatValue = 17;
            var second = SkillEditorProperties.Append(array); SkillEditorProperties.Defaults(second);
            Assert.That(second.FindPropertyRelative("SkillId").stringValue, Is.Empty);
            Assert.That(second.FindPropertyRelative("ProjectileVfx").FindPropertyRelative("travelDuration").floatValue, Is.EqualTo(.25f));
            Assert.That(first.FindPropertyRelative("SkillId").stringValue, Is.EqualTo("existing"));
        }
        finally { Object.DestroyImmediate(db); }
    }

    [Test]
    public void IndependentSoundKeysDoNotCollideBetweenSkillKinds()
    {
        var db = ScriptableObject.CreateInstance<SoundDatabase>();
        try
        {
            var so = new SerializedObject(db);
            var array = so.FindProperty("skillSfxList");
            SkillEditorProperties.Append(array).FindPropertyRelative("key").stringValue = "Character:same";
            SkillEditorProperties.Append(array).FindPropertyRelative("key").stringValue = "Monster:same";
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(db.TryGetSkillSfx("Character:same", out var character));
            Assert.That(db.TryGetSkillSfx("Monster:same", out var monster));
            Assert.That(character, Is.Not.SameAs(monster));
            Assert.That(db.TryGetSkillSfx("Monster:missing", out _), Is.False);
        }
        finally { Object.DestroyImmediate(db); }
    }

    [Test]
    public void MonsterIconOverrideFallsBackWhenItsImageIsEmpty()
    {
        var db = ScriptableObject.CreateInstance<MonsterSkillIconDatabase>();
        var texture = new Texture2D(2, 2);
        var sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
        try
        {
            var so = new SerializedObject(db);
            var shared = SkillEditorProperties.Append(so.FindProperty("entries"));
            shared.FindPropertyRelative("iconId").stringValue = "shared";
            shared.FindPropertyRelative("sprite").objectReferenceValue = sprite;
            var entry = SkillEditorProperties.Append(so.FindProperty("skillOverrides"));
            entry.FindPropertyRelative("skillId").stringValue = "skill";
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(db.TryGetSkillIcon("skill", "shared", out var result));
            Assert.That(result, Is.SameAs(sprite));
        }
        finally { Object.DestroyImmediate(db); Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture); }
    }

    [Test]
    public void WorkspaceDiscardDoesNotMutateSourceDatabase()
    {
        var source = UnityEditor.AssetDatabase.LoadAssetAtPath<SkillVfxDatabase>("Assets/DB/SkillVfxDatabase.asset");
        string hash = SkillEditorCatalog.Hash(UnityEditor.AssetDatabase.GetAssetPath(source));
        string before = EditorJsonUtility.ToJson(source);
        using (var workspace = new SkillEditorTransaction())
        {
            var doc = workspace.Open(source);
            Assert.That(workspace.HasChanges, Is.False);
            Assert.That(doc.Draft.hideFlags & HideFlags.NotEditable, Is.EqualTo(HideFlags.None));
            Assert.That(doc.Draft.hideFlags & HideFlags.DontSaveInEditor, Is.EqualTo(HideFlags.DontSaveInEditor));
            var so = new SerializedObject(doc.Draft);
            var entry = SkillEditorProperties.Append(so.FindProperty("entries"));
            var id = entry.FindPropertyRelative("SkillId");
            Assert.That(id.editable, Is.True, "Draft properties must support Unity editor input.");
            var duration = entry.FindPropertyRelative("ProjectileVfx").FindPropertyRelative("travelDuration");
            Assert.That(duration.editable, Is.True);
            duration.floatValue = 1.75f;
            id.stringValue = "discard-test";
            so.ApplyModifiedPropertiesWithoutUndo(); doc.Mark("test");
            so.Update();
            Assert.That(duration.floatValue, Is.EqualTo(1.75f));
            Assert.That(workspace.HasChanges);
            Assert.That(EditorJsonUtility.ToJson(source), Is.EqualTo(before));
        }
        Assert.That(SkillEditorCatalog.Hash(UnityEditor.AssetDatabase.GetAssetPath(source)), Is.EqualTo(hash));
        Assert.That(EditorJsonUtility.ToJson(source), Is.EqualTo(before));
    }

    [Test]
    public void PreviewVfxUsesSerializedBattleSpawnPointAndInheritsItsScale()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Project/PrefabsR/Character/A/A_BattlePrefab.prefab");
        var actor = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        var vfxPrefab = new GameObject("PreviewVfxTestPrefab");
        SkillEditorPreview preview = null;
        try
        {
            Transform spawn = SkillEditorPreview.ResolveVfxSpawnPoint(actor);
            Assert.That(spawn, Is.Not.Null);
            Assert.That(spawn.name, Is.EqualTo("VfxSpawnPoint"));
            Assert.That(spawn.lossyScale.x, Is.EqualTo(.18f).Within(.001f));

            preview = new SkillEditorPreview();
            GameObject instance = preview.SpawnVfxForTest(vfxPrefab, spawn);
            Assert.That(instance.transform.parent, Is.SameAs(spawn));
            Assert.That(instance.transform.lossyScale.x, Is.EqualTo(.18f).Within(.001f));
        }
        finally
        {
            preview?.Dispose();
            Object.DestroyImmediate(vfxPrefab);
            Object.DestroyImmediate(actor);
        }
    }
}
