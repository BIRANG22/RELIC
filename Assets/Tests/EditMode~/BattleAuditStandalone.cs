#if BATTLE_AUDIT_STANDALONE
using System;
using System.Collections.Generic;
using System.Linq;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;

// Only Unity's data/math surface is substituted. The rules, RNG, result and DB below
// are compiled from the production sources by RunBattleAuditValidation.ps1.
namespace UnityEngine
{
    public class Object { }
    public class GameObject : Object { }
    public class ScriptableObject : Object { }
    public class TextAreaAttribute : Attribute { }
    public class CreateAssetMenuAttribute : Attribute { public string menuName; }
    public static class Mathf
    {
        public static int Max(int a, int b) => Math.Max(a,b);
        public static float Max(float a, float b) => Math.Max(a,b);
        public static int CeilToInt(float v) => v >= int.MaxValue ? int.MaxValue : (int)Math.Ceiling(v);
    }
}
namespace Relic.Gameplay.Data { public enum SkillType { Attack, Buff, Debuff } }
public sealed class DataManager
{
    public static DataManager Instance;
    public BattleRandomState RandomState = new();
}
public static class BattleEquipmentEffectService
{
    public static bool IsPlayerDamageEffect(string id) => id == "E_Strike";
}
public static class BattleEffectUtility
{
    public static int GetRepeatedValue(int value, int count) => (int)Math.Min(int.MaxValue,(long)Math.Max(0,value)*Math.Max(0,count));
}
public static class BattleAuditStandalone
{
    static int checks;
    static void Check(bool value, string name) { checks++; if (!value) throw new Exception(name); }
    public static int Main()
    {
        var random = new BattleRandomState(); random.Reset(12345);
        var first = Enumerable.Range(0,64).Select(_=>random.Range(-10,11)).ToArray();
        random.Reset(12345);
        Check(first.SequenceEqual(Enumerable.Range(0,64).Select(_=>random.Range(-10,11))), "seed replay");
        var snapshot = random.Copy();
        var after = Enumerable.Range(0,128).Select(_=>random.Next()).ToArray();
        Check(after.SequenceEqual(Enumerable.Range(0,128).Select(_=>snapshot.Next())), "snapshot continuation");
        random.Reset(0); Check(random.Next()!=0,"zero seed");
        for(int i=0;i<1000;i++) { int n=random.Range(int.MinValue,int.MaxValue); Check(n<int.MaxValue,"full integer interval"); }
        long draws=random.DrawCount; Check(random.Range(4,4)==4 && random.DrawCount==draws,"empty interval does not consume");
        DataManager.Instance=new DataManager(); BattleRandom.SetSeed(73); var saved=BattleRandom.Capture();
        int next=BattleRandom.Range(0,100000); BattleRandom.Restore(saved); Check(next==BattleRandom.Range(0,100000),"facade restore");
        Check(RuneEffectRules.ResolvePurificationArmor(74,100,20)==0,"threshold before heal");
        Check(RuneEffectRules.ResolvePurificationArmor(75,100,20)==20,"inclusive threshold");
        Check(RuneEffectRules.ResolvePurificationArmor(100,100,0)==0,"blocked or capped healing");
        Check(RuneEffectRules.IsRadianceEffect("E_Boost") && RuneEffectRules.IsRadianceEffect("E_Smite"),"radiance targets");
        Check(!RuneEffectRules.IsRadianceEffect("E_Charge") && !RuneEffectRules.IsRadianceEffect("E_Cure"),"radiance exclusions");
        Check(RuneEffectRules.SaturatingAdd(int.MaxValue-1,10)==int.MaxValue,"stack saturation");
        Check(NewSkillEffectRules.ResolveArmorStrikeDamage(int.MaxValue,2)==int.MaxValue,"damage saturation");
        Check(NewSkillEffectRules.ResolveDirectDamageHitCount("E_StrikeByVulnerable",7)==1,"coefficient not hit count");
        Check(NewSkillEffectRules.ResolveDirectDamageParameterCount("E_Strike",4)==1,"per hit coefficient");
        var result=new SkillExecutionResult();
        for(int t=0;t<3;t++) for(int h=0;h<2;h++) result.RecordImpact(new SkillImpactResult { TargetRuntimeId="enemy"+t,Attempted=true,Hit=true,Killed=h==1 });
        Check(NewSkillEffectRules.ResolveManaRestore(result.DistinctHitTargetCount+result.SuccessfulHitCount,1)==9,"three targets twice restores nine");
        result.RecordKill("enemy0"); Check(result.KillCount==3,"kill deduplication");
        var db=new MonsterMechanicDatabase(); db.Entries.Add(new MonsterMechanicEntry { MechanicId="revive",MonsterIds=new[]{"Mon_11"},Parameters=new(){new(){Key="delay",Value=3}} });
        Check(db.GetInt("Mon_11","revive","delay",1)==3,"DB parameter");
        Check(db.GetInt("Mon_10","revive","delay",1)==1,"DB monster isolation");
        Check(!db.ValidateDefinitions().Any(),"DB valid"); db.Entries.Add(db.Entries[0]); Check(db.ValidateDefinitions().Any(),"DB duplicate rejected");
        Console.WriteLine("PASS: "+checks+" production-rule assertions"); return 0;
    }
}
#endif
