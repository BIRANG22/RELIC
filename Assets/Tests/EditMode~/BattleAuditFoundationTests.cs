using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using NUnit.Framework;
using Relic.Gameplay.Data;
using Relic.Gameplay.Battle;
public sealed class BattleAuditFoundationTests
{
    [TestCase(-1,false)] [TestCase(0,false)] [TestCase(1,true)] [TestCase(2,true)] [TestCase(3,true)] [TestCase(4,true)] [TestCase(5,false)] [TestCase(int.MaxValue,false)]
    public void SaveVersionRejectsUnsupportedData(int version,bool accepted) => Assert.That(SaveSystem.IsSupportedSaveVersion(version),Is.EqualTo(accepted));
    [TestCase(1,0,500)] [TestCase(9,4000,500)] [TestCase(10,4500,1000)]
    [TestCase(19,13500,1000)] [TestCase(20,14500,1500)] [TestCase(30,29500,0)]
    public void LevelThresholds(int level, int total, int required)
    {
        Assert.That(BattleStageClearExperienceService.GetCumulativeExperienceForLevel(level), Is.EqualTo(total));
        Assert.That(BattleStageClearExperienceService.GetRequiredExperienceForNextLevel(level), Is.EqualTo(required));
    }

    [TestCase(1, "Map_15", "Map_118")]
    [TestCase(2, "Map_09", "Map_112")]
    [TestCase(3, "Map_101", "Map_101")]
    [TestCase(3, "Map_102", "Map_101")]
    [TestCase(3, "Map_118", "Map_117")]
    [TestCase(3, "Map_201", "Map_201")]
    [TestCase(4, "Map_118", "Map_118")]
    public void CombatMapRenumberingIsAppliedOnce(int version, string before, string after)
    {
        var save = new GameSaveData
        {
            Version = version, Resume = new ResumeData { MapId = before },
            Map = new MapRuntimeData { CurrentMapId = before }
        };
        save.Map.GeneratedNodes.Add(new GeneratedMapNodeData { MapId = before });
        save.Map.VisitedMapIds.Add("118");
        var normalize = typeof(SaveSystem).GetMethod("NormalizeSaveData", BindingFlags.NonPublic | BindingFlags.Static);
        for (int i = 0; i < 2; i++) normalize.Invoke(null, new object[] { save, "Battle" });
        Assert.That(save.Version, Is.EqualTo(4));
        Assert.That(save.Resume.MapId, Is.EqualTo(after));
        Assert.That(save.Map.CurrentMapId, Is.EqualTo(after));
        Assert.That(save.Map.GeneratedNodes[0].MapId, Is.EqualTo(after));
        Assert.That(save.Map.VisitedMapIds[0], Is.EqualTo("118"));
    }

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
        var party=Party();
        var skills=party.SelectMany(member => Enumerable.Range(1,4)
            .Select(i => Skill("S_" + member.CharacterId + "_" + i, owner:member.CharacterId))).ToArray();
        party[0].EquippedSkillIds=new[]{skills[0].SkillId};
        for(int seed=0;seed<100;seed++)
        {
            Assert.That(RestMeditationRewardService.TryRoll(party,skills,new RandomSource(seed),out var a,out var owner),Is.True);
            Assert.That(RestMeditationRewardService.TryRoll(party,skills.Reverse().ToArray(),new RandomSource(seed),out var b,out var replayOwner),Is.True);
            Assert.That(a.Select(s=>s.SkillId),Is.EqualTo(b.Select(s=>s.SkillId)));
            Assert.That(owner, Is.EqualTo(replayOwner));
            Assert.That(a.All(s => s.CharacterId == owner && s.SkillId != skills[0].SkillId), Is.True);
            Assert.That(a.Select(s => s.SkillId).Distinct().Count(), Is.EqualTo(3));
        }
    }
    [Test]
    public void NoEligibleOwnerDoesNotConsumeRandom()
    {
        var random=new RandomSource(7);
        Assert.That(RestMeditationRewardService.TryRoll(Party(),new[]{Skill("S_A",owner:"A"),Skill("S_B",owner:"B")},random,out var offers,out _),Is.False);
        Assert.That(random.State.DrawCount,Is.Zero); Assert.That(offers,Is.Empty);
    }
}
