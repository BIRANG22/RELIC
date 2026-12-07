using NUnit.Framework;

public class RelicEffectRulesTests
{
    [Test]
    public void AdditionalApplicationHasIndependentHitCountersAndMergesItsResult()
    {
        var command = new PlayerReservedCommand(null, null, "repeat-test");
        command.ExecutionResult.WasValidExecution = true;
        command.ExecutionResult.RecordImpact(new SkillImpactResult { Attempted = true, Hit = true, TargetRuntimeId = "enemy1" });
        command.BeginRelicEffectRepeat();
        Assert.That(command.ExecutionResult.SuccessfulHitCount, Is.EqualTo(0));
        Assert.That(command.ExecutionResult.WasValidExecution, Is.True);
        command.ExecutionResult.RecordImpact(new SkillImpactResult { Attempted = true, Hit = true, TargetRuntimeId = "enemy2" });
        command.EndRelicEffectRepeat();
        Assert.That(command.ExecutionResult.SuccessfulHitCount, Is.EqualTo(2));
        Assert.That(command.ExecutionResult.DistinctHitTargetCount, Is.EqualTo(2));
        command.EndRelicEffectRepeat();
        Assert.That(command.ExecutionResult.SuccessfulHitCount, Is.EqualTo(2));
    }

    [Test]
    public void ARepeatMissDoesNotReuseTheFirstApplicationsHitForPostEffects()
    {
        var command = new PlayerReservedCommand(null, null, "miss-test");
        command.ExecutionResult.RecordImpact(new SkillImpactResult { Attempted = true, Hit = true, TargetRuntimeId = "enemy" });
        command.BeginRelicEffectRepeat();
        command.ExecutionResult.RecordImpact(new SkillImpactResult { Attempted = true, Hit = false });
        Assert.That(command.ExecutionResult.SuccessfulHitCount, Is.Zero);
        command.EndRelicEffectRepeat();
        Assert.That(command.ExecutionResult.AttemptedHitCount, Is.EqualTo(2));
        Assert.That(command.ExecutionResult.SuccessfulHitCount, Is.EqualTo(1));
    }
    [TestCase(0, true, true)]
    [TestCase(1, false, true)]
    [TestCase(2, true, false)]
    [TestCase(4, false, true)]
    [TestCase(8, true, false)]
    [TestCase(16, false, true)]
    [TestCase(10, true, false)]
    [TestCase(21, false, true)]
    [TestCase(31, false, false)]
    public void OddAndEvenConditionsUseDisplayedSlots(int mask, bool oddEmpty, bool evenEmpty)
    {
        Assert.That(RelicEffectRules.AreOddSlotsEmpty(mask), Is.EqualTo(oddEmpty));
        Assert.That(RelicEffectRules.AreEvenSlotsEmpty(mask), Is.EqualTo(evenEmpty));
    }

    [TestCase(0, false)]
    [TestCase(30, false)]
    [TestCase(15, false)]
    [TestCase(31, true)]
    public void PartyChargeRequiresAllFiveSlots(int mask, bool expected) =>
        Assert.That(RelicEffectRules.AllSlotsUsed(mask), Is.EqualTo(expected));

    [TestCase(4, 2, true)]
    [TestCase(4, 1, false)]
    [TestCase(31, -1, false)]
    [TestCase(31, 5, false)]
    [TestCase(0, 2, false)]
    public void BookmarkRequiresTheSamePreviousSlot(int mask, int slot, bool expected) =>
        Assert.That(RelicEffectRules.WasSlotUsed(mask, slot), Is.EqualTo(expected));

    [TestCase(0, 1, 0)]
    [TestCase(1, 1, 0)]
    [TestCase(5, 1, 4)]
    [TestCase(3, 5, 0)]
    [TestCase(5, 0, 5)]
    public void FlatReductionNeverHeals(int damage, int reduction, int expected) =>
        Assert.That(RelicEffectRules.ReduceDamage(damage, reduction), Is.EqualTo(expected));

    [TestCase(3, 2, false, 6)]
    [TestCase(3, 2, true, 3)]
    [TestCase(3, 0, false, 3)]
    [TestCase(0, 2, false, 0)]
    public void BannerOnlyMultipliesFirstArmor(int value, int multiplier, bool used, int expected) =>
        Assert.That(RelicEffectRules.ApplyFirstArmor(value, multiplier, used), Is.EqualTo(expected));

    [TestCase(4, 0, 3, 0, 0, false)]
    [TestCase(4, 0, 4, 0, 0, true)]
    [TestCase(4, 0, 5, 0, 0, true)]
    [TestCase(4, 1, 1, 1, 1, true)]
    [TestCase(0, 0, 5, 0, 0, false)]
    public void LarvaUsesActualPaymentAndInclusiveThreshold(int threshold, int hp, int mana, int resource, int shield, bool expected) =>
        Assert.That(RelicEffectRules.MeetsResourceThreshold(threshold, hp, mana, resource, shield), Is.EqualTo(expected));

    [TestCase(0, 2, 0)]
    [TestCase(1, 2, 1)]
    [TestCase(2, 2, 2)]
    [TestCase(6, 2, 6)]
    [TestCase(2, 0, 0)]
    public void BeadsUseHalfUnitKarmaWithoutDoublingTwice(int halfUnits, int multiplier, int expected) =>
        Assert.That(RelicEffectRules.KarmaArmor(halfUnits, multiplier), Is.EqualTo(expected));
}
