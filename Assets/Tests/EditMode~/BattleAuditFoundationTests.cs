using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using NUnit.Framework;
using Relic.Gameplay.Data;
using Relic.Gameplay.Battle;
public sealed class BattleAuditFoundationTests
{
    [TestCase(-1,false)] [TestCase(0,false)] [TestCase(1,true)] [TestCase(2,true)] [TestCase(3,false)] [TestCase(int.MaxValue,false)]
    public void SaveVersionRejectsUnsupportedData(int version,bool accepted) => Assert.That(SaveSystem.IsSupportedSaveVersion(version),Is.EqualTo(accepted));
    [TestCase("Map_01","Map_101")] [TestCase("Map_08","Map_108")]
    [TestCase("Map_09","Map_113")] [TestCase("Map_15","Map_119")]
    [TestCase("Map_16","Map_201")] [TestCase("Map_17","Map_202")]
    [TestCase("Map_18","Map_211")] [TestCase("Map_19","Map_203")]
    [TestCase("Map_26","Map_210")] [TestCase("Map_27","Map_001")]
    [TestCase("Map_31","Map_005")] [TestCase("Map_32","Map_32")]
    [TestCase("Map_101","Map_101")] [TestCase(null,null)]
    public void LegacyMapIdsMigrateOnce(string oldId,string expected)
    {
        var method=typeof(SaveSystem).GetMethod("MigrateLegacyMapId",BindingFlags.Static|BindingFlags.NonPublic);
        var migrated=method.Invoke(null,new object[]{oldId});
        Assert.That(migrated,Is.EqualTo(expected));
        Assert.That(method.Invoke(null,new[]{migrated}),Is.EqualTo(expected));
    }
    [Test]
    public void EventCommandsClampAndReturnStableIdResults()
    {
        var c=new CharacterRuntimeData { CharacterId="Char_01",MaxHP=100,CurrentHP=75,MaxCost=5,CurrentCost=5 };
        var party=new[]{c,c,null};
        var result=EventPartyStatService.Execute(party,new(EventPartyStat.Health,int.MaxValue));
        Assert.That(result.Count,Is.EqualTo(1)); Assert.That(result[0].CharacterId,Is.EqualTo("Char_01"));
        Assert.That(result[0].Before,Is.EqualTo(75)); Assert.That(result[0].After,Is.EqualTo(100));
        EventPartyStatService.Execute(party,new(EventPartyStat.MaxHealth,-200));
        Assert.That(c.MaxHP,Is.Zero); Assert.That(c.CurrentHP,Is.Zero);
        EventPartyStatService.Execute(party,new(EventPartyStat.MaxCost,int.MaxValue));
        Assert.That(c.MaxCost,Is.EqualTo(int.MaxValue)); Assert.That(c.CurrentCost,Is.EqualTo(int.MaxValue));
    }
    private sealed class RandomSource:ISkillRewardRandom
    {
        public readonly BattleRandomState State=new();
        public RandomSource(int seed){State.Reset(seed);}
        public float Value()=>State.Value();
        public int Range(int min,int max)=>State.Range(min,max);
    }
    private static CharacterRuntimeData[] Party()=>new[]{new CharacterRuntimeData{CharacterId="A"},new CharacterRuntimeData{CharacterId="B"},new CharacterRuntimeData{CharacterId="C"}};
    private static SkillMasterData Skill(string id,SkillRarity rarity=SkillRarity.Common,string owner="ALL")=>new(){SkillId=id,CharacterId=owner,Category=Category.Core,Rarity=rarity};
    [Test]
    public void RestOffersAreDeterministicAndExcludeEquippedSkills()
    {
        var party=Party();party[0].EquippedSkillIds=new[]{"S_1"};
        var skills=new[]{Skill("S_1"),Skill("S_2"),Skill("S_3",SkillRarity.Unique)};
        for(int seed=0;seed<100;seed++)
        {
            Assert.That(RestMeditationRewardService.TryRoll(party,skills,new RandomSource(seed),out var a),Is.True);
            Assert.That(RestMeditationRewardService.TryRoll(party,skills.Reverse().ToArray(),new RandomSource(seed),out var b),Is.True);
            Assert.That(a.Select(s=>s.SkillId),Is.EqualTo(b.Select(s=>s.SkillId)));
            Assert.That(a[0].SkillId,Is.Not.EqualTo("S_1")); Assert.That(a.Count,Is.EqualTo(3));
        }
    }
    [Test]
    public void InvalidThirdPartyPoolDoesNotConsumeRandom()
    {
        var random=new RandomSource(7);
        Assert.That(RestMeditationRewardService.TryRoll(Party(),new[]{Skill("S_A",owner:"A"),Skill("S_B",owner:"B")},random,out var offers),Is.False);
        Assert.That(random.State.DrawCount,Is.Zero); Assert.That(offers,Is.Empty);
    }
}
