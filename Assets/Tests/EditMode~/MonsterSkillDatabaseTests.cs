using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Relic.Gameplay.Data;
using Relic.Editor.SkillWorkbench;
using UnityEditor;
using UnityEngine;
using AssetDatabase = UnityEditor.AssetDatabase;
using Object = UnityEngine.Object;

public class MonsterSkillDatabaseTests
{
    static void Entries<T>(Object database, List<T> entries) => database.GetType().GetField("entries", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(database, entries);

    [Test]
    public void SpecificOwnerWinsAndUnknownOwnerUsesShared()
    {
        var db = ScriptableObject.CreateInstance<MonsterSkillAttackOverrideDatabase>();
        try
        {
            Entries(db, new List<MonsterSkillAnimationEntry> {
                new() { SkillId = "S_Test", stateName = "Shared" },
                new() { MonsterId = "Mon_One", SkillId = "S_Test", stateName = "Specific" } });
            Assert.That(db.TryGetEntry(" mon_one ", " s_test ", out var specific), Is.True);
            Assert.That(specific.stateName, Is.EqualTo("Specific"));
            Assert.That(db.TryGetEntry("Mon_Other", "S_Test", out var shared), Is.True);
            Assert.That(shared.stateName, Is.EqualTo("Shared"));
            Assert.That(db.TryGetEntry("Mon_One", "missing", out _), Is.False);
        }
        finally { Object.DestroyImmediate(db); }
    }

    [Test]
    public void PartialDatabaseRetainsOtherLegacySettingsWithoutMutatingThem()
    {
        var db = ScriptableObject.CreateInstance<MonsterSkillAttackOverrideDatabase>();
        try
        {
            Entries(db, new List<MonsterSkillAnimationEntry> { new() { SkillId = "S_Test", stateName = "New", prepareDuration = .7f } });
            var effects = new BattleVfxEntry();
            var legacy = new BattleUnitActionPresentation { stateName = "Old", vfx = effects, spawnVfxOnEachTargetGrid = true };
            Assert.That(MonsterSkillPresentationLookup.TryResolve(db, null, "Mon", "S_Test", legacy, out var result), Is.True);
            Assert.That(result.stateName, Is.EqualTo("New"));
            Assert.That(result.vfx, Is.SameAs(effects));
            Assert.That(result.spawnVfxOnEachTargetGrid, Is.True);
            Assert.That(legacy.stateName, Is.EqualTo("Old"));
            Assert.That(MonsterSkillPresentationLookup.TryResolve(db, null, "Mon", "missing", legacy, out var fallback), Is.False);
            Assert.That(fallback, Is.SameAs(legacy));
        }
        finally { Object.DestroyImmediate(db); }
    }

    [Test]
    public void MigratedEntriesPreserveEveryExistingMappedPresentation()
    {
        var catalog = new SkillEditorCatalog(); catalog.Load();
        var animations = AssetDatabase.LoadAssetAtPath<MonsterSkillAttackOverrideDatabase>("Assets/DB/MonsterSkillAttackOverrideDatabase.asset");
        var effects = AssetDatabase.LoadAssetAtPath<MonsterSkillVfxDatabase>("Assets/DB/MonsterSkillVfxDatabase.asset");
        var prefabs = AssetDatabase.LoadAssetAtPath<MonsterPrefabDatabase>("Assets/DB/MonsterPrefabDatabase.asset");
        Assert.That(animations, Is.Not.Null); Assert.That(effects, Is.Not.Null);
        foreach (var monster in catalog.Monsters)
        {
            Assert.That(prefabs.TryGetPrefab(monster.MonsterId, out var prefab), Is.True, monster.MonsterId);
            var unit = prefab.GetComponentInChildren<BattleUnitAnimator>(true);
            var slots = (BattleUnitActionPresentation[])typeof(BattleUnitAnimator).GetField("monsterActionPresentations", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(unit);
            using var so = new SerializedObject(unit);
            bool usesIds = slots.Any(s => !string.IsNullOrWhiteSpace(s.monsterSkillId));
            foreach (var id in monster.GetPossibleSkillIds())
            {
                var record = catalog.Skills.FirstOrDefault(s => s.Kind == SkillKind.Monster && s.Id == id && !s.SourceMissing);
                if (record == null) continue;
                string key = monster.MonsterId + "/" + id;
                Assert.That(animations.TryGetEntry(monster.MonsterId, id, out var animation), Is.True, key);
                Assert.That(effects.TryGetEntry(monster.MonsterId, id, out var vfx), Is.True, key);
                int index = catalog.MonsterSlot(monster.MonsterId, id);
                var original = usesIds ? slots.FirstOrDefault(s => MonsterSkillPresentationLookup.Same(s.monsterSkillId, id)) : index > 0 ? slots[index - 1] : null;
                if (original != null)
                {
                    Assert.That(animation.stateName, Is.EqualTo(original.stateName), key);
                    Assert.That(animation.prepareStateName, Is.EqualTo(original.prepareStateName), key);
                    Assert.That(animation.prepareDuration, Is.EqualTo(original.prepareDuration), key);
                    Assert.That(JsonUtility.ToJson(vfx.prepareVfx), Is.EqualTo(JsonUtility.ToJson(original.prepareVfx)), key);
                    Assert.That(JsonUtility.ToJson(vfx.vfx), Is.EqualTo(JsonUtility.ToJson(original.vfx)), key);
                    Assert.That(JsonUtility.ToJson(vfx.projectileVfx), Is.EqualTo(JsonUtility.ToJson(original.projectileVfx)), key);
                    Assert.That(vfx.spawnVfxOnEachTargetGrid, Is.EqualTo(original.spawnVfxOnEachTargetGrid), key);
                }
                else if (SkillEditorCatalog.IsMove(record.Monster))
                {
                    Assert.That(animation.stateName, Is.EqualTo(so.FindProperty("moveStateName").stringValue), key);
                    Assert.That(animation.prepareDuration, Is.Zero, key);
                    var move = typeof(BattleUnitAnimator).GetField("moveVfx", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(unit);
                    Assert.That(JsonUtility.ToJson(vfx.vfx), Is.EqualTo(JsonUtility.ToJson(move)), key);
                }
            }
        }
    }

    [Test]
    public void WorkbenchOnlyExposesScriptableObjectDatabaseSections()
    {
        var catalog = new SkillEditorCatalog(); catalog.Load();
        using var workspace = new SkillEditorTransaction();
        foreach (var record in catalog.Skills.Where(s => !s.SourceMissing))
        {
            var resolver = new SkillEditorResolver { Catalog = catalog, Workspace = workspace, Record = record,
                Owner = catalog.Owners(record).FirstOrDefault() ?? "", SoundSource = AssetDatabase.LoadAssetAtPath<SoundDatabase>("Assets/DB/SoundDatabase.asset") };
            resolver.Resolve();
            Assert.That(resolver.Sections.All(s => s.Target is ScriptableObject), Is.True, record.Key);
            Assert.That(resolver.Sections.Any(s => s.Title.Contains("프리팹") || s.Title.StartsWith("공통 /") || s.Title.StartsWith("상태 효과") || s.Title.StartsWith("VFX 사운드")), Is.False, record.Key);
        }
    }
}
