#if MONSTER_DB_STANDALONE
using System;
using System.Collections.Generic;
using System.Reflection;
using Relic.Gameplay.Data;
namespace UnityEngine
{
    public class ScriptableObject { }
    public sealed class SerializeField : Attribute { }
    public sealed class TooltipAttribute : Attribute { public TooltipAttribute(string text) { } }
    public sealed class MinAttribute : Attribute { public MinAttribute(float value) { } }
    public sealed class CreateAssetMenuAttribute : Attribute { public string menuName; }
}
public class BattleVfxEntry { public string Marker; }
public class BattleProjectileVfxEntry { public string Marker; }
public class BattleUnitActionPresentation
{
    public string monsterSkillId, stateName, prepareStateName;
    public float prepareDuration;
    public BattleVfxEntry prepareVfx, vfx;
    public BattleProjectileVfxEntry projectileVfx;
    public bool spawnVfxOnEachTargetGrid;
}
public static class MonsterSkillDatabaseStandalone
{
    static int assertions;
    static void Check(bool value, string message) { assertions++; if (!value) throw new Exception(message); }
    static void Set<T>(object db, List<T> entries) => db.GetType().GetField("entries", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(db, entries);
    public static int Main()
    {
        var animations = new MonsterSkillAttackOverrideDatabase();
        var effects = new MonsterSkillVfxDatabase();
        var shared = new MonsterSkillAnimationEntry { SkillId = "S_Test", stateName = "Shared" };
        var specific = new MonsterSkillAnimationEntry { MonsterId = "Mon_One", SkillId = "S_Test", stateName = "Specific", prepareDuration = .8f };
        Set(animations, new List<MonsterSkillAnimationEntry> { shared, specific });
        var sharedVfx = new MonsterSkillVfxEntry { SkillId = "S_Test", vfx = new() { Marker = "shared" } };
        var specificVfx = new MonsterSkillVfxEntry { MonsterId = "Mon_One", SkillId = "S_Test", vfx = new() { Marker = "specific" }, spawnVfxOnEachTargetGrid = true };
        Set(effects, new List<MonsterSkillVfxEntry> { sharedVfx, specificVfx });
        Check(animations.TryGetEntry(" mon_one ", " s_test ", out var a) && a == specific, "animation specific precedence/normalization");
        Check(animations.TryGetEntry("other", "S_Test", out a) && a == shared, "animation shared fallback");
        Check(!animations.TryGetEntry("Mon_One", " ", out _), "blank animation ID");
        Check(!animations.TryGetEntry("Mon_One", "unknown", out _), "unknown animation ID");
        Check(effects.TryGetEntry(" MON_ONE ", "s_test", out var v) && v == specificVfx, "VFX specific precedence");
        Check(effects.TryGetEntry("other", "S_Test", out v) && v == sharedVfx, "VFX shared fallback");
        Check(!effects.TryGetEntry("Mon_One", "unknown", out _), "unknown VFX ID");
        var legacy = new BattleUnitActionPresentation { stateName = "Legacy", prepareDuration = .3f, vfx = new() { Marker = "legacy" } };
        Check(MonsterSkillPresentationLookup.TryResolve(animations, effects, "Mon_One", "S_Test", legacy, out var result), "combined lookup");
        Check(result.stateName == "Specific" && result.prepareDuration == .8f && result.vfx == specificVfx.vfx && result.spawnVfxOnEachTargetGrid, "combined fields");
        Check(legacy.stateName == "Legacy" && specific.stateName == "Specific", "source data immutable");
        Check(MonsterSkillPresentationLookup.TryResolve(animations, null, "Mon_One", "S_Test", legacy, out result) && result.vfx == legacy.vfx, "animation-only retains legacy VFX");
        Check(MonsterSkillPresentationLookup.TryResolve(null, effects, "Mon_One", "S_Test", legacy, out result) && result.stateName == legacy.stateName, "VFX-only retains legacy animation");
        Check(!MonsterSkillPresentationLookup.TryResolve(animations, effects, "Mon_One", "missing", legacy, out result) && result == legacy, "missing lookup preserves legacy");
        Check(!MonsterSkillPresentationLookup.TryResolve(null, null, "Mon_One", "missing", null, out result) && result == null, "empty environment");
        specificVfx.vfx = null;
        Check(MonsterSkillPresentationLookup.TryResolve(animations, effects, "Mon_One", "S_Test", legacy, out result) && result.vfx == null, "explicit empty DB VFX suppresses old VFX");
        Console.WriteLine("PASS: " + assertions + " database lookup assertions (actual runtime DB sources, Unity types stubbed).");
        return 0;
    }
}
#endif
