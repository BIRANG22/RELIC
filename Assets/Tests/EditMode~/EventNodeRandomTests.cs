using NUnit.Framework;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using UnityEngine;

public sealed class EventNodeRandomTests
{
    private static MapRuntimeData CreateMap(int seed, int node = 7)
    {
        var map = new MapRuntimeData { CurrentNodeIndex = node };
        map.InitializeMapSeed(seed);
        return map;
    }

    [TestCase(0)]
    [TestCase(-12345)]
    [TestCase(int.MaxValue)]
    public void SameNode_ReplaysRewardsAndChecksDespiteCombatAndDifferentDrawOrder(int seed)
    {
        var original = BattleRandom.IsSeeded ? BattleRandom.Capture() : null;
        try
        {
            BattleRandom.SetSeed(12);
            var first = CreateMap(seed);
            var replay = CreateMap(seed);
            for (int i = 0; i < 32; i++)
            {
                int reward = EventNodeRandomState.RewardIndex(first, 31);
                int die = EventNodeRandomState.Die(first);
                bool heads = EventNodeRandomState.Heads(first);
                float chance = EventNodeRandomState.ChanceValue(first);
                BattleRandom.Value();
                Assert.That(EventNodeRandomState.ChanceValue(replay), Is.EqualTo(chance));
                Assert.That(EventNodeRandomState.Heads(replay), Is.EqualTo(heads));
                Assert.That(EventNodeRandomState.Die(replay), Is.EqualTo(die));
                Assert.That(EventNodeRandomState.RewardIndex(replay, 31), Is.EqualTo(reward));
            }

            Assert.That(BattleRandom.Capture().DrawCount, Is.EqualTo(32));
            Assert.That(first.EventRandom.Coin.DrawCount, Is.GreaterThanOrEqualTo(32));
            Assert.That(first.EventRandom.Dice.DrawCount, Is.GreaterThanOrEqualTo(32));
        }
        finally { BattleRandom.Restore(original); }
    }

    [Test]
    public void NextNode_IsIndependentOfPreviousNode()
    {
        var map = CreateMap(101);
        int previousSeed = map.GetEventRandom().Rewards.Seed;
        EventNodeRandomState.RewardIndex(map, 8);
        EventNodeRandomState.Die(map);
        map.CurrentNodeIndex = 8;
        var direct = CreateMap(101, 8);
        Assert.That(map.GetEventRandom().Rewards.Seed, Is.Not.EqualTo(previousSeed));
        Assert.That(EventNodeRandomState.RewardIndex(map, 100), Is.EqualTo(EventNodeRandomState.RewardIndex(direct, 100)));
        Assert.That(EventNodeRandomState.Die(map), Is.EqualTo(EventNodeRandomState.Die(direct)));
    }

    [Test]
    public void SavedMap_ContinuesEveryStream()
    {
        var map = CreateMap(2345);
        EventNodeRandomState.RewardIndex(map, 5);
        EventNodeRandomState.Die(map);
        EventNodeRandomState.Heads(map);
        EventNodeRandomState.ChanceValue(map);
        var restored = JsonUtility.FromJson<MapRuntimeData>(JsonUtility.ToJson(map));
        AssertContinuation(map, restored);
    }

    public static void AssertContinuation(MapRuntimeData map, MapRuntimeData restored)
    {
        for (int i = 0; i < 12; i++)
        {
            Assert.That(EventNodeRandomState.RewardIndex(restored, 27), Is.EqualTo(EventNodeRandomState.RewardIndex(map, 27)));
            Assert.That(EventNodeRandomState.Die(restored), Is.EqualTo(EventNodeRandomState.Die(map)));
            Assert.That(EventNodeRandomState.Heads(restored), Is.EqualTo(EventNodeRandomState.Heads(map)));
            Assert.That(EventNodeRandomState.ChanceValue(restored), Is.EqualTo(EventNodeRandomState.ChanceValue(map)));
        }
    }

    [Test]
    public void NoMapSeed_UsesExistingBattleRandom()
    {
        var original = BattleRandom.IsSeeded ? BattleRandom.Capture() : null;
        try
        {
            var map = new MapRuntimeData { CurrentNodeIndex = 7 };
            BattleRandom.SetSeed(89);
            var expected = BattleRandom.Capture();
            Assert.That(EventNodeRandomState.Die(map), Is.EqualTo(expected.Range(1, 7)));
            Assert.That(EventNodeRandomState.Heads(map), Is.EqualTo(expected.Range(0, 2) == 0));
            Assert.That(EventNodeRandomState.RewardIndex(map, 17), Is.EqualTo(expected.Range(0, 17)));
            Assert.That(EventNodeRandomState.ChanceValue(map), Is.EqualTo(expected.Value()));
            Assert.That(map.EventRandom, Is.Null);
        }
        finally { BattleRandom.Restore(original); }
    }
}
