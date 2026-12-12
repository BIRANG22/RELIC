using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Relic.Gameplay.Data;

public sealed class RelicDataIntegrationTests
{
    [TestCase(5, 10, 50, true)]
    [TestCase(6, 10, 50, false)]
    [TestCase(0, 10, 50, false)]
    [TestCase(1, 0, 50, false)]
    [TestCase(1, 3, 33, false)]
    [TestCase(1, 3, 34, true)]
    [TestCase(1500000000, 2000000000, 75, true)]
    public void HealThresholdUsesInclusiveExactHealthRatio(int hp, int max, int threshold, bool expected)
    {
        Assert.That(BattleEquipmentEffectService.MeetsRelicHealthThreshold(hp, max, threshold), Is.EqualTo(expected));
    }

    [TestCase(0, false, SkillType.Attack, 2)]
    [TestCase(0, false, SkillType.Buff, 2)]
    [TestCase(0, true, SkillType.Attack, 0)]
    [TestCase(1, false, SkillType.Attack, 0)]
    public void LonelySwordUsesActualDamageDispatch(int slot, bool otherAlly, SkillType type, int expected)
    {
        var owner = new CharacterRuntimeData { CharacterId = "owner", CurrentHP = 10 };
        var command = new PlayerReservedCommand(owner, new SkillMasterData { Category = Category.Core, SkillType = type });
        typeof(PlayerReservedCommand).GetProperty("TimelineSlotIndex").SetValue(command, slot);
        command.RelicHasOtherAllyReservation = otherAlly;
        var method = typeof(BattleEquipmentEffectService).GetMethod("GetRelicDamageDeltaForEntry", BindingFlags.NonPublic | BindingFlags.Static);
        var entry = new SkillEffectEntry { EffectId = BattleEquipmentEffectService.SoloFirstSlotDamage, ValueAmount = 2, CountAmount = 1 };
        Assert.That(method.Invoke(null, new object[] { owner, command, entry }), Is.EqualTo(expected));
    }

    [Test]
    public void ADeadEnemyCanAwardKillCreditOnlyOnceAcrossOwners()
    {
        var first = new CharacterRuntimeData { CharacterId = "a", CurrentHP = 5 };
        var second = new CharacterRuntimeData { CharacterId = "b", CurrentHP = 5 };
        var enemy = new MonsterRuntimeData("enemy-1", null) { CurrentHP = 1 };
        Assert.That(BattleEquipmentEffectService.TryRecordRelicKill(first, enemy), Is.False);
        enemy.CurrentHP = 0;
        Assert.That(BattleEquipmentEffectService.TryRecordRelicKill(first, enemy), Is.True);
        Assert.That(BattleEquipmentEffectService.TryRecordRelicKill(first, enemy), Is.False);
        Assert.That(BattleEquipmentEffectService.TryRecordRelicKill(second, enemy), Is.False);
        Assert.That(enemy.RelicDefeatedByCharacterId, Is.EqualTo("a"));
    }

    [Test]
    public void PartySlotRequiresEveryLivingAllyAndIgnoresDeadAllies()
    {
        var first = new CharacterRuntimeData { CurrentHP = 5, RelicUsedMemorySlotMask = 4 };
        var second = new CharacterRuntimeData { CurrentHP = 5, RelicUsedMemorySlotMask = 0 };
        var dead = new CharacterRuntimeData { CurrentHP = 0 };
        var party = new[] { first, second, dead };
        Assert.That(BattleEquipmentEffectService.AllLivingAlliesUsedSlot(party, 2), Is.False);
        second.RelicUsedMemorySlotMask = 4;
        Assert.That(BattleEquipmentEffectService.AllLivingAlliesUsedSlot(party, 2), Is.True);
        Assert.That(BattleEquipmentEffectService.AllLivingAlliesUsedSlot(party, 1), Is.False);
        Assert.That(BattleEquipmentEffectService.AllLivingAlliesUsedSlot(new[] { dead }, 2), Is.False);
        Assert.That(BattleEquipmentEffectService.AllLivingAlliesUsedSlot(party, 5), Is.False);
    }

    [TestCase(1, 2, 1, false, 0)]
    [TestCase(2, 2, 1, false, 1)]
    [TestCase(3, 2, 1, false, 1)]
    [TestCase(3, 2, 1, true, 0)]
    [TestCase(0, 0, 1, false, 0)]
    [TestCase(3, 2, -1, false, 0)]
    public void ResonanceBraceletUsesCountAsThresholdNotChargeMultiplier(int boost, int threshold, int charge, bool used, int expected)
    {
        Assert.That(BattleEquipmentEffectService.ResolveRelicAllyBoostCharge(boost, threshold, charge, used), Is.EqualTo(expected));
    }

    [TestCase("E_Poison")]
    [TestCase("E_Bleed")]
    [TestCase("E_Heal")]
    public void PeriodicStacksPreserveTotalAndLatestContributor(string effect)
    {
        var statuses = new List<StatusEffectRuntimeData>();
        Assert.That(BattleEffectUtility.AddOrStackStatus(statuses, effect, 2, 1, "first"), Is.True);
        Assert.That(BattleEffectUtility.AddOrStackStatus(statuses, effect, 3, 1, "second"), Is.True);
        Assert.That(statuses.Count, Is.EqualTo(1));
        Assert.That(statuses[0].Stack, Is.EqualTo(5));
        Assert.That(statuses[0].SourceCharacterId, Is.EqualTo("second"));
        Assert.That(BattleEffectUtility.AddOrStackStatus(statuses, effect, 0, 1, "invalid"), Is.False);
        Assert.That(statuses[0].SourceCharacterId, Is.EqualTo("second"));
    }
}
