using System.Collections.Generic;
using NUnit.Framework;
using Relic.Gameplay.Data;
using UnityEngine;

public sealed class HighHpRelicManaTests
{
    private GameObject host;
    private DataManager previous;
    private CharacterRuntimeData actor;
    private readonly List<BattleRelicEffectResult> events = new();

    [SetUp]
    public void SetUp()
    {
        previous = DataManager.Instance;
        host = new GameObject("High HP relic tests");
        host.SetActive(false);
        var manager = host.AddComponent<DataManager>();
        typeof(Singleton<DataManager>).GetProperty("Instance").SetValue(null, manager);
        manager.RelicDatabase.Initialize(new[]
        {
            new RelicData { FragmentId = "Relic_P_047", EffectIds = "E_High_HP_Cost_Recovery_Delta", ValueRate = "1", CountRate = "1" },
            new RelicData { FragmentId = "Relic_P_048", EffectIds = "E_High_HP_First_Memory_Per_Turn_Cost_Delta", ValueRate = "-1", CountRate = "1" }
        });
        actor = new CharacterRuntimeData
        {
            CharacterId = "Char_01", CurrentHP = 90, MaxHP = 100, CurrentCost = 2,
            MaxCost = 10, CostRecovery = 4, EquippedRelicIds = new[] { "Relic_P_047", "Relic_P_048" }
        };
        events.Clear();
        BattleRelicEffectEvents.Applied += events.Add;
    }

    [TearDown]
    public void TearDown()
    {
        BattleRelicEffectEvents.Applied -= events.Add;
        typeof(Singleton<DataManager>).GetProperty("Instance").SetValue(null, previous);
        Object.DestroyImmediate(host);
    }

    [TestCase(89, 2, 4, 4)]
    [TestCase(90, 2, 5, 5)]
    [TestCase(100, 8, 5, 2)]
    [TestCase(100, 10, 5, 0)]
    public void PearAddsToRegenerationWithoutSeparateEvent(int hp, int mana, int regen, int gain)
    {
        actor.CurrentHP = hp;
        actor.CurrentCost = mana;
        Assert.AreEqual(regen, BattleSettingPanelUI.BuildSnapshot(actor).CostRecovery);
        Assert.AreEqual(gain, BattleEquipmentEffectService.RecoverTurnMana(actor, null));
        Assert.AreEqual(mana + gain, actor.CurrentCost);
        Assert.AreEqual(4, actor.CostRecovery);
        Assert.IsEmpty(events);
    }

    private PlayerReservedCommand Memory(int cost = 3) => new(actor, new SkillMasterData
    {
        Category = Category.Ability, ReferenceResource = ReferenceResource.Cost, ResourceCostValue = cost
    });

    private static void Price(PlayerReservedCommand command, int earlier)
    {
        command.SetEarlierSkillReservationCount(earlier);
        BattleEquipmentEffectService.ApplyReservationCostModifiers(command, earlier, false, false);
    }

    [Test]
    public void StaffDiscountsBeforeAffordabilityCheckAndNeverRefundsOnExecution()
    {
        var first = Memory();
        Price(first, 0);
        Assert.AreEqual(2, first.Cost);
        Assert.IsTrue(actor.CanReserveCost(first.Cost));
        actor.AddReservedCost(first.Cost);
        Assert.AreEqual(0, actor.PreviewCost);
        Assert.IsEmpty(first.CostRelicResults);
        actor.ApplyReservedCosts();
        BattleEquipmentEffectService.PublishCommandRelicResults(first, true);
        Assert.AreEqual(0, actor.CurrentCost);
        Assert.IsEmpty(events);
    }

    [Test]
    public void StaffRepricesFreeReservationWhenAnotherMemoryGoesFirst()
    {
        var oldFirst = Memory(1);
        Price(oldFirst, 0);
        Assert.AreEqual(0, oldFirst.Cost);
        var inserted = Memory(3);
        Price(inserted, 0);
        Price(oldFirst, 1);
        Assert.AreEqual(1, oldFirst.Cost);
        Assert.IsFalse(actor.CanReserveCost(inserted.Cost + oldFirst.Cost));
        Price(oldFirst, 0);
        Assert.AreEqual(0, oldFirst.Cost);
    }

    [Test]
    public void StaffMovesToNewFirstMemoryAndDoesNotStack()
    {
        var a = Memory();
        var b = Memory();
        Price(a, 0);
        Price(b, 1);
        Assert.AreEqual(2, a.Cost);
        Assert.AreEqual(3, b.Cost);
        Price(b, 0);
        Price(a, 1);
        Assert.AreEqual(2, b.Cost);
        Assert.AreEqual(3, a.Cost);
        Price(a, 0);
        Price(a, 0);
        Assert.AreEqual(2, a.Cost);
    }

    [TestCase(89, false, 3)]
    [TestCase(90, true, 3)]
    [TestCase(90, false, 2)]
    public void StaffChecksHealthAndTurnUsage(int hp, bool used, int expected)
    {
        actor.CurrentHP = hp;
        actor.RelicMemoryUsedThisTurn = used;
        var first = Memory();
        Price(first, 0);
        Assert.AreEqual(expected, first.Cost);
        var free = Memory(0);
        Price(free, 0);
        Assert.AreEqual(0, free.Cost);
    }
}
