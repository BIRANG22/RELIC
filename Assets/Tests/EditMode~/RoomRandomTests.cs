using System.Linq;
using NUnit.Framework;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using UnityEngine;

public sealed class RoomRandomTests
{
    private static MapRuntimeData Map(int seed, int node = 4)
    {
        var map = new MapRuntimeData { CurrentNodeIndex = node };
        map.InitializeMapSeed(seed);
        return map;
    }

    private static RelicData[] Relics() => Enumerable.Range(0, 32).Select(i => new RelicData
    {
        FragmentId = $"Relic_P_{i:000}",
        RedDustiumCost = 100,
        Rarity = new[] { "Common", "Rare", "Epic", "Unique" }[i % 4]
    }).ToArray();

    private static string[] Stock(ISkillRewardRandom random) =>
        RestRoomShopService.CreateStock(null, Relics(), null, new[] { "Relic_P_000" }, null, random)
            .Select(x => x.Id).ToArray();

    private static string[] Meditation(ISkillRewardRandom random)
    {
        var party = Enumerable.Range(1, 3).Select(i => new CharacterRuntimeData
            { CharacterId = $"Char_{i}" }).ToList();
        var pool = Enumerable.Range(0, 20).Select(i => new SkillMasterData
        {
            SkillId = $"Core_{i}", CharacterId = "ALL", Category = Category.Core,
            Rarity = new[] { SkillRarity.Common, SkillRarity.Rare, SkillRarity.Epic, SkillRarity.Unique }[i % 4]
        }).ToList();
        Assert.That(RestMeditationRewardService.TryRoll(party, pool, random, out var offers, out var owner), Is.True);
        Assert.That(offers.Select(s => s.SkillId).Distinct().Count(), Is.EqualTo(3));
        return offers.Select(s => s.SkillId).Prepend(owner).ToArray();
    }

    private static string[] Fill(MapRuntimeData map)
    {
        var db = new RelicDatabase();
        var box = new RelicData { FragmentId = "Relic_P_075", EffectIds = BattleEquipmentEffectService.FillEmptyRelics };
        db.Initialize(Relics().Append(box));
        var character = new CharacterRuntimeData { CharacterId = "Char_1" };
        character.EquippedRelicIds[1] = box.FragmentId;
        RelicEquipService.FillEmptySlotsOnEquip(character, box.FragmentId, db, map);
        Assert.That(character.EquippedRelicIds[1], Is.EqualTo(box.FragmentId));
        var filled = character.EquippedRelicIds.Where(id => !string.IsNullOrEmpty(id)).ToArray();
        Assert.That(filled.Length, Is.GreaterThan(1));
        Assert.That(filled.Distinct().Count(), Is.EqualTo(filled.Length));
        return filled;
    }

    [TestCase(0)]
    [TestCase(-123)]
    [TestCase(int.MaxValue)]
    public void ResultsReplayAcrossDifferentCombatAndRoomDrawOrders(int seed)
    {
        var original = BattleRandom.IsSeeded ? BattleRandom.Capture() : null;
        try
        {
            BattleRandom.SetSeed(42);
            var a = Map(seed);
            var b = Map(seed);
            for (int i = 0; i < 5; i++)
            {
                var stock = Stock(new BattleSkillRewardRandom(a.GetRoomRandom().Shop));
                Assert.That(stock.Distinct().Count(), Is.EqualTo(4));
                CollectionAssert.DoesNotContain(stock, "Relic_P_000");
                var cards = Meditation(new BattleSkillRewardRandom(a.GetRoomRandom().Meditation));
                var relics = Fill(a);
                BattleRandom.Value();
                CollectionAssert.AreEqual(relics, Fill(b));
                CollectionAssert.AreEqual(cards, Meditation(new BattleSkillRewardRandom(b.GetRoomRandom().Meditation)));
                CollectionAssert.AreEqual(stock, Stock(new BattleSkillRewardRandom(b.GetRoomRandom().Shop)));
            }
            Assert.That(BattleRandom.Capture().DrawCount, Is.EqualTo(5));
        }
        finally { BattleRandom.Restore(original); }
    }

    [Test]
    public void SameInputsMatchOriginalShopAndMeditationRolls()
    {
        var original = BattleRandom.IsSeeded ? BattleRandom.Capture() : null;
        try
        {
            var room = Map(121).GetRoomRandom();
            BattleRandom.SetSeed(room.Shop.Seed);
            CollectionAssert.AreEqual(Stock(new BattleSkillRewardRandom()), Stock(new BattleSkillRewardRandom(room.Shop)));
            BattleRandom.SetSeed(room.Meditation.Seed);
            CollectionAssert.AreEqual(Meditation(new BattleSkillRewardRandom()), Meditation(new BattleSkillRewardRandom(room.Meditation)));
            Assert.That(new MapRuntimeData().GetRoomRandom(), Is.Null);
        }
        finally { BattleRandom.Restore(original); }
    }

    [Test]
    public void StartRoomAndNextNodeUseSeparateStreams()
    {
        var map = Map(123, -1);
        var first = map.GetRoomRandom();
        var replay = Map(123, -1).GetRoomRandom();
        first.StartSkills.Next();
        first.ShopCards.Next();
        Assert.That(first.StartRelics.Next(), Is.EqualTo(replay.StartRelics.Next()));
        Assert.That(first.StartCards.Next(), Is.EqualTo(replay.StartCards.Next()));
        map.CurrentNodeIndex = 4;
        Assert.That(map.GetRoomRandom().Shop.Seed, Is.Not.EqualTo(first.Shop.Seed));
        Assert.That(map.GetRoomRandom().Shop.Next(), Is.EqualTo(Map(123).GetRoomRandom().Shop.Next()));
    }

    [Test]
    public void SavedRoomContinuesNextDraw()
    {
        var map = Map(123);
        var room = map.GetRoomRandom();
        room.Shop.Next();
        room.Meditation.Next();
        room.FillSlots.Next();
        var restored = JsonUtility.FromJson<MapRuntimeData>(JsonUtility.ToJson(map)).GetRoomRandom();
        Assert.That(restored.Shop.Next(), Is.EqualTo(room.Shop.Next()));
        Assert.That(restored.Meditation.Next(), Is.EqualTo(room.Meditation.Next()));
        Assert.That(restored.FillSlots.Next(), Is.EqualTo(room.FillSlots.Next()));
    }
}
