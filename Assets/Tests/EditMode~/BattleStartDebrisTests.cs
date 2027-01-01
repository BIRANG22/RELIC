using System.Collections.Generic;
using NUnit.Framework;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;

public sealed class BattleStartDebrisTests
{
    [Test]
    public void EveryPairOfNeighborsIsRejectedIncludingDiagonals()
    {
        // 5 rows, 7 columns. Center monster is at (2,2).
        int[][] monsters = { new[] { 12 } };
        int[] neighbors = { 6, 7, 8, 11, 13, 16, 17, 18 };
        foreach (int first in neighbors)
            foreach (int next in neighbors)
                if (next != first)
                    Assert.IsFalse(BattleGridEffectService.CanPlaceDebris(next, 5, new[] { first }, monsters));
    }

    [Test]
    public void FootprintsAreGroupedByMonsterAndNeverWrapAcrossColumns()
    {
        bool Allowed(int first, int next, params int[][] monsters) =>
            BattleGridEffectService.CanPlaceDebris(next, 5, new[] { first }, monsters);

        Assert.IsFalse(Allowed(6, 24, new[] { 12, 13, 17, 18 }));
        Assert.IsTrue(Allowed(6, 24, new[] { 12 }, new[] { 18 }));
        Assert.IsFalse(Allowed(12, 23, new[] { 7 }, new[] { 17 }));
        Assert.IsFalse(Allowed(1, 6, new[] { 0 }));
        Assert.IsTrue(Allowed(1, 4, new[] { 0 }));
        Assert.IsFalse(BattleGridEffectService.CanPlaceDebris(20, 5, new[] { 1, 4 }, new int[0][]));
    }

    [Test]
    public void SeededSpawnsKeepCountAndReplaceBlockedDebrisWithThorns()
    {
        var db = new GridEffectDatabase();
        db.Initialize(new[]
        {
            new GridEffectData { GridEffectID = "GR_debris", SpawnType = "BattleStart", HP = 45 },
            new GridEffectData { GridEffectID = "GR_thorn", SpawnType = "BattleStart", Passed = 1 }
        });
        var service = new BattleGridEffectService(db);
        var original = BattleRandom.IsSeeded ? BattleRandom.Capture() : null;
        bool sawTwo = false, sawThree = false, sawTwoDebris = false, sawReplacement = false;
        try
        {
            for (int seed = 1; seed <= 512; seed++)
            {
                BattleRandom.SetSeed(seed);
                var open = service.SpawnRandomEffects(new BattleGridEffectState(), 3, 3,
                    new[] { 4 }, new int[0][]);
                long draws = BattleRandom.Capture().DrawCount;
                int openDebris = 0;
                foreach (var slot in open)
                    if (slot.GridEffectId == "GR_debris") openDebris++;
                Assert.LessOrEqual(openDebris, 2);
                sawTwoDebris |= openDebris == 2;

                BattleRandom.SetSeed(seed);
                var guarded = service.SpawnRandomEffects(new BattleGridEffectState(), 3, 3,
                    new[] { 4 }, new[] { new[] { 4 } });
                Assert.AreEqual(draws, BattleRandom.Capture().DrawCount);
                Assert.AreEqual(open.Count, guarded.Count);
                Assert.That(guarded.Count, Is.InRange(2, 3));
                sawTwo |= guarded.Count == 2;
                sawThree |= guarded.Count == 3;
                int count = 0;
                for (int i = 0; i < guarded.Count; i++)
                {
                    Assert.AreEqual(open[i].GridIndex, guarded[i].GridIndex);
                    Assert.AreNotEqual(4, guarded[i].GridIndex);
                    if (guarded[i].GridEffectId == "GR_debris") count++;
                    else Assert.AreEqual("GR_thorn", guarded[i].GridEffectId);
                    sawReplacement |= open[i].GridEffectId != guarded[i].GridEffectId;
                }
                Assert.LessOrEqual(count, 1);
            }
            Assert.IsTrue(sawTwo && sawThree && sawTwoDebris && sawReplacement);
        }
        finally { BattleRandom.Restore(original); }
    }
}
