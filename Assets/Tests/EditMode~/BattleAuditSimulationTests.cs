using System;
using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using Relic.Gameplay.Data;
using Relic.Gameplay.Battle;
public sealed class BattleAuditSimulationTests
{
    static MonsterRuntimeData Enemy(string id,int hp=100)=>new(id,null){MaxHP=hp,CurrentHP=hp,CurrentShield=10};
    static PoisonApplicationResult Poison(MonsterRuntimeData target,int amount,int rune=1,int relic=2)=>
        BattlePoisonApplicationService.Execute(target,new(target.RuntimeId,"Char_05",amount,rune,relic));
    [Test]
    public void RepeatedMemoryRelicAndPoisonDoublingUseActualDeltas()
    {
        var enemy=Enemy("enemy");int echoArmor=0;
        for(int i=0;i<3;i++)echoArmor+=Poison(enemy,2).ActualAmount;
        Assert.That(echoArmor,Is.EqualTo(15));
        int previous=BattleEquipmentEffectService.RelicStatusStack(enemy.StatusEffects,"E_Poison");
        echoArmor+=Poison(enemy,NewSkillEffectRules.ResolveEqualTargetPoison(previous)).ActualAmount;
        Assert.That(echoArmor,Is.EqualTo(33));
        Assert.That(enemy.StatusEffects.Single().Stack,Is.EqualTo(33));
        Assert.That(enemy.StatusEffects.Single().SourceCharacterId,Is.EqualTo("Char_05"));
        Assert.That(Poison(enemy,0).ActualAmount,Is.Zero);
    }
    [Test]
    public void PoisonAtCapDeathAndWrongTargetProduceNoArmorEvent()
    {
        var enemy=Enemy("enemy"); Poison(enemy,int.MaxValue-2,0,0);
        Assert.That(Poison(enemy,5).ActualAmount,Is.EqualTo(2));
        Assert.That(Poison(enemy,5).Applied,Is.False);
        Assert.That(BattlePoisonApplicationService.Execute(enemy,new("other","owner",4,1,2)).Applied,Is.False);
        enemy.TakeDamage(100);Assert.That(Poison(enemy,5).Applied,Is.False);
    }
    [Test]
    public void MovementBleedStopsAtFirstLethalStepAndKillCreditIsUnique()
    {
        var enemy=Enemy("enemy",3);var owner=new CharacterRuntimeData{CharacterId="Char_05",CurrentHP=20};
        BattleEffectUtility.AddOrStackStatus(enemy.StatusEffects,"E_Bleed",4,1,owner.CharacterId);
        int position=0;
        for(int step=0;step<5 && !enemy.IsDead;step++)
        { position++;enemy.TakeDamage(BattleStatusEffectService.ConsumeBleedMoveStep(enemy.StatusEffects)); }
        Assert.That(position,Is.EqualTo(1));Assert.That(enemy.CurrentShield,Is.EqualTo(10));
        Assert.That(BattleEquipmentEffectService.TryRecordRelicKill(owner,enemy),Is.True);
        Assert.That(BattleEquipmentEffectService.TryRecordRelicKill(owner,enemy),Is.False);
        Assert.That(enemy.RelicDefeatedByCharacterId,Is.EqualTo(owner.CharacterId));
    }
    [Test]
    public void SixHitsThreeTargetsRecoverNineAndKilledTargetsAreNotHitAgain()
    {
        var enemies=new[]{Enemy("A",4),Enemy("B",8),Enemy("C",8)};var result=new SkillExecutionResult();
        for(int hit=0;hit<2;hit++)foreach(var enemy in enemies)
        {
            if(enemy.IsDead)continue;
            enemy.TakeDamage(2);
            result.RecordImpact(new(){TargetRuntimeId=enemy.RuntimeId,Attempted=true,Hit=true,DamageAmount=2,Killed=enemy.IsDead});
        }
        Assert.That(result.DistinctHitTargetCount+result.SuccessfulHitCount,Is.EqualTo(9));
        Assert.That(RelicEffectRules.RecoverMana(4,10,9),Is.EqualTo(10));
        result.RecordKill("A");Assert.That(result.KillCount,Is.EqualTo(1));
    }
    [Test]
    public void SeededHundredTurnStateSequencesMatchIndependentModelAndResume()
    {
        for(int seed=1;seed<=100;seed++)
        {
            var rng=new BattleRandomState();rng.Reset(seed);var enemy=Enemy("enemy",10000);
            long expectedPoison=0;int armor=0;
            for(int turn=0;turn<100;turn++)
            {
                if(turn==50){var snapshot=rng.Copy();Assert.That(snapshot.Copy().Next(),Is.EqualTo(rng.Copy().Next()));rng=snapshot;}
                int amount=rng.Range(1,11),rune=rng.Range(0,2),relic=rng.Range(0,4);
                int before=(int)expectedPoison;
                expectedPoison=Math.Min(int.MaxValue,expectedPoison+amount+rune+relic);
                var applied=Poison(enemy,amount,rune,relic);
                armor=RuneEffectRules.SaturatingAdd(armor,applied.ActualAmount);
                Assert.That(applied.ActualAmount,Is.EqualTo((int)expectedPoison-before));
                Assert.That(enemy.StatusEffects.Single().Stack,Is.EqualTo((int)expectedPoison));
                Assert.That(armor,Is.EqualTo((int)expectedPoison));
            }
        }
    }
    [TestCase(true)] [TestCase(false)]
    public void MonsterMovementUsesEveryAxisCellWithoutDiagonalShortcuts(bool horizontalFirst)
    {
        var steps=BattleMovementStepRules.AxisSteps(new UnityEngine.Vector2Int(2,-3),horizontalFirst).ToArray();
        Assert.That(steps.Length,Is.EqualTo(5));
        Assert.That(steps.Sum(s=>s.x),Is.EqualTo(2));Assert.That(steps.Sum(s=>s.y),Is.EqualTo(-3));
        Assert.That(steps.All(s=>Math.Abs(s.x)+Math.Abs(s.y)==1),Is.True);
        Assert.That(horizontalFirst ? steps[0].x : steps[0].y,Is.EqualTo(horizontalFirst ? 1 : -1));
    }
    [Test]
    public void ExtremeRelicValuesRemainNonNegative()
    {
        Assert.That(RelicEffectRules.RecoverMana(int.MaxValue-1,int.MaxValue,9),Is.EqualTo(int.MaxValue));
        Assert.That(RelicEffectRules.ApplyFirstArmor(int.MaxValue,2,false),Is.EqualTo(int.MaxValue));
        Assert.That(RelicEffectRules.KarmaArmor(int.MaxValue,int.MaxValue),Is.EqualTo(int.MaxValue));
        Assert.That(RelicEffectRules.MeetsResourceThreshold(1,int.MaxValue,int.MaxValue,0,0),Is.True);
    }
}
