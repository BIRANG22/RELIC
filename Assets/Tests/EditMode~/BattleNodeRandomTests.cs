using System.Linq;
using NUnit.Framework;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using UnityEngine;

public sealed class BattleNodeRandomTests
{
    private sealed class WeightedMonster : MonsterAIBase
    {
        public override string SelectSkill(MonsterRuntimeData monster, BattleContext context) =>
            PickWeighted(("attack", 60), ("guard", 30), ("special", 10));
    }

    private static MapRuntimeData Map(int seed, int node)
    {
        var map = new MapRuntimeData { CurrentNodeIndex = node };
        map.InitializeMapSeed(seed);
        return map;
    }

    private static string[] PlayTurns()
    {
        var monster = new WeightedMonster();
        return Enumerable.Range(0, 16).Select(turn =>
        {
            string skill = monster.SelectSkill(null, null);
            var moves = MonsterLinkedMoveScheduler.SelectMoves(0, 5, 2,
                (index, slot, previous, allowed) => new Vector2Int(1, 0));
            return $"{skill}/{moves[0].RequestIndex}/{moves[0].Slot}/{moves[1].Slot}/{BattleRandom.Range(2, 14)}";
        }).ToArray();
    }

    private static string[] Cards(MapRuntimeData map)
    {
        using var scope = BattleNodeRandom.Rewards(map);
        var settings = new BattleMapData { MemoryCommonChance = 75, MemoryRareChance = 25 };
        var pool = Enumerable.Range(0, 12).Select(i => new SkillMasterData
        {
            SkillId = $"Memory{i}",
            Rarity = i < 6 ? SkillRarity.Common : SkillRarity.Rare
        }).ToList();
        return SkillRewardRoller.RollOffersWithoutReplacement(settings, pool, 3,
            new BattleSkillRewardRandom()).Select(skill => skill.SkillId).ToArray();
    }

    [TestCase(0)]
    [TestCase(-101)]
    [TestCase(int.MaxValue)]
    public void SameNode_ReplaysMonsterSkillsMovementDamageAndCards(int seed)
    {
        var original = BattleRandom.IsSeeded ? BattleRandom.Capture() : null;
        try
        {
            var map = Map(seed, 9);
            BattleNodeRandom.BeginCombat(map);
            var first = PlayTurns();
            var before = BattleRandom.Capture();
            var cards = Cards(map);
            Assert.That(cards.Distinct().Count(), Is.EqualTo(3));
            Assert.That(BattleRandom.Capture().State, Is.EqualTo(before.State));
            Assert.That(BattleRandom.Capture().DrawCount, Is.EqualTo(before.DrawCount));
            for (int i = 0; i < 47; i++) BattleRandom.Value();
            CollectionAssert.AreEqual(cards, Cards(map));

            BattleNodeRandom.BeginCombat(Map(seed, 8));
            CollectionAssert.AreNotEqual(first, PlayTurns());
            BattleNodeRandom.BeginCombat(Map(seed, 9));
            CollectionAssert.AreEqual(first, PlayTurns());
            CollectionAssert.AreEqual(cards, Cards(map));
        }
        finally { BattleRandom.Restore(original); }
    }

    [Test]
    public void LegacyMapAndMissingNode_DoNotReseed()
    {
        var original = BattleRandom.IsSeeded ? BattleRandom.Capture() : null;
        try
        {
            BattleRandom.SetSeed(55);
            var expected = BattleRandom.Capture();
            foreach (var map in new[] { null, new MapRuntimeData { CurrentNodeIndex = 2 }, Map(123, -1) })
            {
                BattleNodeRandom.BeginCombat(map);
                using (BattleNodeRandom.Rewards(map))
                    Assert.That(BattleRandom.Value(), Is.EqualTo(expected.Value()));
                Assert.That(BattleRandom.Capture().State, Is.EqualTo(expected.State));
            }
        }
        finally { BattleRandom.Restore(original); }
    }

    [Test]
    public void Checkpoint_RestoresNextTurnAfterRewardScope()
    {
        var original = BattleRandom.IsSeeded ? BattleRandom.Capture() : null;
        try
        {
            var map = Map(93, 7);
            BattleNodeRandom.BeginCombat(map);
            PlayTurns();
            var checkpoint = BattleRandom.Capture();
            var next = PlayTurns();
            BattleRandom.Restore(checkpoint);
            using (BattleNodeRandom.Rewards(map))
            {
                Assert.That(BattleRandom.Capture().Seed, Is.Not.EqualTo(checkpoint.Seed));
                BattleRandom.Value();
            }
            CollectionAssert.AreEqual(next, PlayTurns());
        }
        finally { BattleRandom.Restore(original); }
    }
}
