using System.Collections.Generic;
using NUnit.Framework;

public sealed class CinderSlotWeightTests
{
    [Test]
    public void FreeFrontSlots_UseThirtyFiftyTwenty()
    {
        var counts = new int[5];
        var slots = new List<int> { 0, 1, 2, 3, 4 };
        for (int i = 0; i < 100; i++)
        {
            int picked = BattleMonsterTurnPlanner.PickCinderSlot(slots, _ => true, (min, max) => i);
            counts[picked]++;
        }
        CollectionAssert.AreEqual(new[] { 30, 50, 20, 0, 0 }, counts);
    }

    [TestCase(2, false, 3)]
    [TestCase(2, true, 4)]
    [TestCase(3, false, 4)]
    public void WaitsUntilBlockerHasLeft(int blockerSlot, bool last, int expected)
    {
        var slots = new List<int> { 0, 1, 2, 3, 4 };
        slots.Remove(blockerSlot);
        int picked = BattleMonsterTurnPlanner.PickCinderSlot(slots,
            slot => slot > blockerSlot, (min, max) => last ? max - 1 : min);
        Assert.That(picked, Is.EqualTo(expected));
    }

    [Test]
    public void OccupiedSecondSlot_RenormalizesRemainingFrontWeights()
    {
        var slots = new List<int> { 0, 2, 3, 4 };
        Assert.That(BattleMonsterTurnPlanner.PickCinderSlot(slots, _ => true, (_, _) => 29), Is.Zero);
        Assert.That(BattleMonsterTurnPlanner.PickCinderSlot(slots, _ => true, (_, _) => 30), Is.EqualTo(2));
    }
}
