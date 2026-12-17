using System;
using NUnit.Framework;
using Relic.Gameplay.Data;
using Relic.Gameplay.Battle;

public sealed class BattleAdditionalFixTests
{
    [Test]
    public void ArmorPreservesOrdinaryRoundingAndClampsExtremeGain()
    {
        for (int value=0; value<500; value++)
            foreach (int percent in new[]{-100,-50,0,25,50,100})
                Assert.That(BattleGainRules.Armor(value,2,percent), Is.EqualTo((int)Math.Ceiling((value+2)*(1f+percent/100f))));
        Assert.That(BattleGainRules.Armor(int.MaxValue,100,50),Is.EqualTo(int.MaxValue));
        Assert.That(BattleGainRules.Armor(16777217,0,0),Is.EqualTo(16777217));
        Assert.That(BattleGainRules.Multiply(int.MaxValue,2),Is.EqualTo(int.MaxValue));
        Assert.That(BattleGainRules.Multiply(3,2),Is.EqualTo(6));
    }
    [Test]
    public void ArmorCommitsActualDeltaAndRejectsDeadTarget()
    {
        var target=new CharacterRuntimeData{CurrentHP=10,CurrentShield=int.MaxValue-1};
        Assert.That(BattleGainRules.AvailableShieldGain(target,3),Is.EqualTo(1));
        Assert.That(BattleGainRules.AddShield(target,3),Is.EqualTo(1));
        Assert.That(target.CurrentShield,Is.EqualTo(int.MaxValue));
        Assert.That(BattleGainRules.AddShield(target,3),Is.Zero);
        target.CurrentHP=0;
        Assert.That(BattleGainRules.AddShield(target,3),Is.Zero);
    }
    [TestCase(0,1,1,1)]
    [TestCase(2147483645,1,1,0)]
    [TestCase(2147483646,1,0,0)]
    [TestCase(2147483647,0,0,0)]
    public void PoisonAttributesActualBaseRuneRelicInOrder(int before,int basePart,int runePart,int relicPart)
    {
        var target=new MonsterRuntimeData("target",null){CurrentHP=10,MaxHP=10};
        if(before>0) BattlePoisonApplicationService.Execute(target,new("target","Char_03",before,0,0));
        var result=BattlePoisonApplicationService.Execute(target,new("target","Char_03",1,1,1));
        Assert.That(result.BaseAmount,Is.EqualTo(basePart));
        Assert.That(result.RuneAmount,Is.EqualTo(runePart));
        Assert.That(result.RelicAmount,Is.EqualTo(relicPart));
        Assert.That(result.ActualAmount,Is.EqualTo(basePart+runePart+relicPart));
        var evt=new BattleRelicEffectResult("Relic_P_030","target","E_Poison",result.ActualAmount,true,"Char_03",result.BaseAmount);
        Assert.That(evt.Amount,Is.EqualTo(result.ActualAmount));
        Assert.That(evt.SourceContribution,Is.EqualTo(basePart));
    }
    [Test]
    public void FortressCommitsWithoutPresentationAndChecksIdentityTraitAndDeath()
    {
        var target=new MonsterRuntimeData("rook",null){CurrentHP=10,MaxHP=10};
        Assert.That(BattleFortressService.Execute(target,"rook").Applied,Is.False);
        target.StatusEffects.Add(new StatusEffectRuntimeData{EffectId="E_Fortress",IsMonsterInnateTrait=true});
        Assert.That(BattleFortressService.Execute(target,"other").Applied,Is.False);
        var result=BattleFortressService.Execute(target,"rook");
        Assert.That(result.RuntimeId,Is.EqualTo("rook"));
        Assert.That(result.ArmorAdded,Is.EqualTo(10));
        Assert.That(target.CurrentShield,Is.EqualTo(10));
        target.CurrentShield=int.MaxValue-1;
        Assert.That(BattleFortressService.Execute(target,"rook").ArmorAdded,Is.EqualTo(1));
        target.CurrentHP=0;
        Assert.That(BattleFortressService.Execute(target,"rook").Applied,Is.False);
    }
}
