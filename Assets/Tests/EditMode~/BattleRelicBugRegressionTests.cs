using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Relic.Gameplay.Data;
using UnityEngine;

public sealed class BattleRelicBugRegressionTests
{
    [TestCase("E_Strike", 4, true, true, "E_Pierce")]
    [TestCase("E_Strike", 3, true, true, "E_Strike")]
    [TestCase("E_Strike", 4, true, false, "E_Strike")]
    [TestCase("E_Strike", 4, false, true, "E_Strike")]
    [TestCase("E_Pierce", 4, true, true, "E_Pierce")]
    [TestCase("E_Bleed", 4, true, true, "E_Bleed")]
    public void ObsidianRingUsesTheSameFifthSlotRuleForExecutionAndPreview(
        string effect, int slot, bool attack, bool equipped, string expected)
    {
        Assert.That(RelicEffectRules.ResolveDamageEffectId(effect, slot, attack, equipped), Is.EqualTo(expected));
    }

    [TestCase(0, 0)]
    [TestCase(1, 3)]
    [TestCase(2, 0)]
    [TestCase(3, 0)]
    public void BrokenBladeAddsDamageOnlyForOneMemory(int memories, int expected)
    {
        Assert.That(ConditionalDamage("E_Turn_Start_Boost_If_One_Attack_Command", memories, 3, 1), Is.EqualTo(expected));
    }

    [TestCase(0, 0)]
    [TestCase(1, 0)]
    [TestCase(2, 0)]
    [TestCase(3, 1)]
    [TestCase(4, 1)]
    [TestCase(5, 1)]
    public void TridentAddsDamageAtInclusiveThreshold(int memories, int expected)
    {
        Assert.That(ConditionalDamage("E_Turn_Start_Boost_If_Attack_Command_Count_At_Least", memories, 1, 3), Is.EqualTo(expected));
    }

    private static int ConditionalDamage(string effectId, int count, int amount, int threshold)
    {
        var runtime = new CharacterRuntimeData { CharacterId = "Char_01", CurrentHP = 10 };
        var command = new PlayerReservedCommand(runtime, new SkillMasterData
        {
            SkillId = "test", Category = Category.Core, SkillType = SkillType.Attack
        });
        command.RelicReservedMemoryCount = count;
        var entry = new SkillEffectEntry { EffectId = effectId, ValueAmount = amount, CountAmount = threshold };
        // Exercise the actual ordered damage dispatch, rather than only the predicate.
        var method = typeof(BattleEquipmentEffectService).GetMethod("GetRelicDamageDeltaForEntry",
            BindingFlags.Static | BindingFlags.NonPublic);
        int result = (int)method.Invoke(null, new object[] { runtime, command, entry });
        Assert.That(runtime.StatusEffects, Is.Empty, "Conditional damage must not create Boost.");
        return result;
    }

    [TestCase(Category.Core, SkillType.Attack, true)]
    [TestCase(Category.Core, SkillType.Buff, true)]
    [TestCase(Category.Core, SkillType.Debuff, true)]
    [TestCase(Category.Move, SkillType.Move, false)]
    [TestCase(Category.Passive, SkillType.Passive, false)]
    public void ReservationConditionCountsMemoriesRatherThanOnlyAttacks(Category category, SkillType type, bool expected)
    {
        var command = new PlayerReservedCommand(null, new SkillMasterData { Category = category, SkillType = type });
        Assert.That(BattleEquipmentEffectService.IsRelicMemory(command), Is.EqualTo(expected));
    }

    [Test]
    public void MultiEntryMemoryCountsOnceAndOtherCharactersAreExcluded()
    {
        var owner = new CharacterRuntimeData { CharacterId = "owner" };
        var other = new CharacterRuntimeData { CharacterId = "other" };
        var attack = new SkillMasterData { Category = Category.Core, SkillType = SkillType.Attack };
        var buff = new SkillMasterData { Category = Category.Core, SkillType = SkillType.Buff };
        var first = new PlayerReservedCommand(owner, attack, "first");
        var reconstructed = new PlayerReservedCommand(owner, attack, "first");
        var second = new PlayerReservedCommand(owner, buff, "second");
        var ally = new PlayerReservedCommand(other, attack, "ally");
        Assert.That(BattleEquipmentEffectService.CountReservedRelicMemories(
            new[] { first, first, reconstructed, ally }, "owner"), Is.EqualTo(1));
        Assert.That(BattleEquipmentEffectService.CountReservedRelicMemories(
            new[] { first, reconstructed, second, ally }, "owner"), Is.EqualTo(2));
    }

    [TestCase(0, 3, 0, 0)]
    [TestCase(1, 3, 0, 1)]
    [TestCase(-1, 0, 0, 0)]
    [TestCase(-1, 3, 1, 2)]
    public void FlintUsesCapturedManaBeforeChargeRecovery(int captured, int current, int reserved, int expected)
    {
        Assert.That(RelicEffectRules.ResolveTurnEndMana(captured, current, reserved), Is.EqualTo(expected));
    }

    [TestCase(0, 5, 3, 3)]
    [TestCase(4, 5, 3, 5)]
    [TestCase(5, 5, 3, 5)]
    [TestCase(7, 5, 3, 7)]
    [TestCase(2, 5, -1, 2)]
    public void ImmediateRecoveryIsCappedAndNeverDestroysOverflow(int current, int max, int amount, int expected)
    {
        Assert.That(RelicEffectRules.RecoverMana(current, max, amount), Is.EqualTo(expected));
    }

    [TestCase(0, 0, false)]
    [TestCase(1, 0, false)]
    [TestCase(2, 0, false)]
    [TestCase(3, 0, true)]
    [TestCase(3, 1, false)]
    public void BloodWedgeBleedRequiresAuthoredEndpoint(int x, int y, bool expected)
    {
        var offsets = new[] { new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(3, 0), Vector2Int.zero };
        Assert.That(SkillEffectTargetingDatabase.IsRangeEnd(offsets, new Vector2Int(x, y)), Is.EqualTo(expected));
    }

    [Test]
    public void BloodWedgeLeftFacingUsesTheSameAuthoredEndpoint()
    {
        var offsets = new[] { new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(3, 0) };
        var offset = BattleDirectionUtility.RotateOffset(new Vector2Int(-3, 0), BattleDirection.Left);
        Assert.That(SkillEffectTargetingDatabase.IsRangeEnd(offsets, offset), Is.True);
        Assert.That(SkillEffectTargetingDatabase.IsRangeEnd(offsets, new Vector2Int(2, 0)), Is.False,
            "An off-board endpoint must not promote the last in-board cell.");
    }

    [Test]
    public void ResultsPreserveSourceTargetAndAmountAndDeduplicateWithinCommand()
    {
        var received = new List<BattleRelicEffectResult>();
        Action<BattleRelicEffectResult> listener = received.Add;
        BattleRelicEffectEvents.Applied += listener;
        try
        {
            var command = new PlayerReservedCommand(null, null);
            var result = new BattleRelicEffectResult("Relic_P_004", "Char_02", "DamageBonus", 2);
            command.PendingRelicResults.Add(result);
            command.PendingRelicResults.Add(result);
            BattleEquipmentEffectService.PublishCommandRelicResults(command);
            Assert.That(received.Count, Is.EqualTo(1));
            Assert.That(received[0].RelicId, Is.EqualTo("Relic_P_004"));
            Assert.That(received[0].TargetId, Is.EqualTo("Char_02"));
            Assert.That(received[0].Amount, Is.EqualTo(2));
            Assert.That(command.PendingRelicResults, Is.Empty);
        }
        finally { BattleRelicEffectEvents.Applied -= listener; }
    }

    [Test]
    public void AlwaysAppliedModifiersDoNotPublishAlongsideConditionalRelicActivations()
    {
        var received = new List<BattleRelicEffectResult>();
        Action<BattleRelicEffectResult> listener = received.Add;
        BattleRelicEffectEvents.Applied += listener;
        try
        {
            var command = new PlayerReservedCommand(null, null);
            command.PendingRelicResults.Add(new BattleRelicEffectResult("Relic_P_001", "Char_01", "E_Max_HP", 5));
            command.PendingRelicResults.Add(new BattleRelicEffectResult("Relic_P_005", "Char_01", "E_Attack_Value_Delta", -2));
            command.PendingRelicResults.Add(new BattleRelicEffectResult("Relic_P_028", "Char_01", BattleEquipmentEffectService.StartHalfKarma, 2));
            command.PendingRelicResults.Add(new BattleRelicEffectResult("Relic_P_031", "Char_01", "E_Armor", 10));
            command.PendingRelicResults.Add(new BattleRelicEffectResult("Relic_P_010", "Char_01", BattleEquipmentEffectService.Slot3Repeat, 1));

            BattleEquipmentEffectService.PublishCommandRelicResults(command);

            Assert.That(received.ConvertAll(result => result.RelicId),
                Is.EqualTo(new[] { "Relic_P_028", "Relic_P_031", "Relic_P_010" }));
            Assert.That(command.PendingRelicResults, Is.Empty);
        }
        finally { BattleRelicEffectEvents.Applied -= listener; }
    }

    [Test]
    public void ZeroRecoveryDoesNotPublishAFalseActivation()
    {
        int count = 0;
        Action<BattleRelicEffectResult> listener = _ => count++;
        BattleRelicEffectEvents.Applied += listener;
        try
        {
            BattleRelicEffectEvents.Publish(new BattleRelicEffectResult("Relic_P_065", "Char_01", "ManaRecovery", 0));
            Assert.That(count, Is.Zero);
        }
        finally { BattleRelicEffectEvents.Applied -= listener; }
    }

    [Test]
    public void LonelySwordRuntimeDataReplacesRetiredBloodSwordCostEffect()
    {
        string row = Array.Find(File.ReadAllLines("Assets/Resources/Data/GameDataRuntime.csv"),
            line => line.StartsWith("Relic_P_004,", StringComparison.Ordinal));
        string effectIds = row.Split(',')[2];
        Assert.That(effectIds, Is.EqualTo(BattleEquipmentEffectService.SoloFirstSlotDamage));
    }
    [Test]
    public void RelicLabelsAppearOncePerTargetAndActivation()
    {
        var feed = new object();
        bool Claim(string target, string status, string owner = "Char_01", string relic = "Relic_P_030") =>
            BattleRelicEffectEvents.TryClaimTargetLabel(feed,
                new BattleRelicEffectResult(relic, target, status, 1, true, owner));

        using (BattleRelicEffectEvents.BeginActivation())
        {
            Assert.IsTrue(Claim("A", "E_Poison"));
            Assert.IsTrue(Claim("B", "E_Poison"));
            Assert.IsFalse(Claim("A", "E_Bleed"));
            Assert.IsFalse(Claim("B", "E_Bleed"));
            Assert.IsTrue(Claim("A", "E_Bleed", "Char_02"));
            Assert.IsTrue(Claim("A", "E_Bleed", relic: "Relic_P_031"));
            using (BattleRelicEffectEvents.BeginActivation())
                Assert.IsTrue(Claim("A", "E_Bleed"));
            Assert.IsFalse(Claim("A", "E_Bleed"));
        }
        using (BattleRelicEffectEvents.BeginActivation())
            Assert.IsTrue(Claim("A", "E_Poison"));
    }

    [Test]
    public void RelicFeedGroupsTargetsAndEffectsButKeepsSeparateTriggers()
    {
        object feed = new object();
        var rows = new List<Action>();
        int callbacks = 0;
        void Report(string target, string status, string owner = "Char_01", string relic = "Relic_P_030")
        {
            var result = new BattleRelicEffectResult(relic, target, status, 1, true, owner);
            if (BattleRelicEffectEvents.TryQueuePresentation(feed, result, () => callbacks++, out var play))
                rows.Add(play);
        }

        using (BattleRelicEffectEvents.BeginActivation())
        {
            Report("A", "E_Poison");
            Report("B", "E_Poison");
            Report("A", "E_Bleed");
            Report("B", "E_Bleed");
            Assert.AreEqual(1, rows.Count);
            rows[0]();
            Assert.AreEqual(4, callbacks);
            using (BattleRelicEffectEvents.BeginActivation())
                Report("C", "E_Poison");
            Report("D", "E_Poison");
            Assert.AreEqual(2, rows.Count);
            Assert.AreEqual(5, callbacks);
            Report("A", "E_Poison", "Char_02");
            Report("A", "E_Poison", relic: "Relic_P_031");
            Assert.AreEqual(4, rows.Count);
        }
        using (BattleRelicEffectEvents.BeginActivation())
            Report("A", "E_Poison");
        Assert.AreEqual(5, rows.Count);
        for (int i = 1; i < rows.Count; i++) rows[i]();
        Assert.AreEqual(9, callbacks);
    }
}
