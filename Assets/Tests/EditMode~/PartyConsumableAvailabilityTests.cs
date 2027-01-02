using NUnit.Framework;
using Relic.Gameplay.Data;

public sealed class PartyConsumableAvailabilityTests
{
    [TestCase("E_Rush", true)]
    [TestCase("unregistered-effect", false)]
    public void AvailabilityRequiresRegisteredEffects(string id, bool expected)
    {
        var item = new CompoundData { CompoundId = "test" };
        item.EffectEntries.Add(new SkillEffectEntry { EffectId = id, EffectData = new EffectMasterData() });
        var database = new CompoundDatabase();
        database.Initialize(new[] { item });
        var availability = new ActiveRelicService(database).GetConsumableAvailability(" test ");
        Assert.That(availability.CanUse, Is.EqualTo(expected));
        Assert.That(availability.RelicData, Is.SameAs(item));
    }

    [Test]
    public void RejectedEffectLeavesSlotAvailableAndSuccessfulUseConsumesItOnce()
    {
        var battle = new BattleRuntimeData();
        PartyConsumableRuntime.NormalizeBattle(battle);
        battle.ConsumableSlots[0].ItemId = "test";
        var command = new UseConsumableCommand { SlotIndex = 0, ItemId = "test" };
        var rejected = BattleConsumableService.TryUseParty(battle, command,
            new CharacterRuntimeData[0], true, new ActiveRelicService(new CompoundDatabase()));
        Assert.That(rejected.RejectReason, Is.EqualTo(ConsumableRejectReason.EffectRejected));
        Assert.That(battle.ConsumableSlots[0].IsUsed, Is.False);

        int applications = 0;
        bool Apply() { applications++; return true; }
        Assert.That(BattleConsumableService.TryUse(battle, command, true, Apply).Succeeded, Is.True);
        Assert.That(BattleConsumableService.TryUse(battle, command, true, Apply).RejectReason,
            Is.EqualTo(ConsumableRejectReason.AlreadyUsed));
        Assert.That(applications, Is.EqualTo(1));
    }
}
