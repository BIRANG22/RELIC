using NUnit.Framework;
using Relic.Gameplay.Data;
using System.Reflection;
using TMPro;
using UnityEngine;

public class BattleCharacterPanelTimelineDragTests
{
    [Test]
    public void RefreshPartyNames_RewritesAllThreeLabelsWithoutChangingParty()
    {
        var previous = DataManager.Instance;
        var instance = typeof(Singleton<DataManager>).GetProperty("Instance");
        var host = new GameObject("HUD");
        host.SetActive(false);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        try
        {
            instance.SetValue(null, host.AddComponent<DataManager>());
            var panel = host.AddComponent<BattleCharacterPanelUI>();
            var type = typeof(BattleCharacterPanelUI);
            var slots = (System.Array)type.GetField("partySlots", flags).GetValue(panel);
            var runtimes = (CharacterRuntimeData[])type.GetField("partyRuntimes", flags).GetValue(panel);
            var labels = new TMP_Text[3];
            var masters = new CharacterMasterData[3];
            for (int i = 0; i < labels.Length; i++)
            {
                var child = new GameObject("NameText", typeof(RectTransform));
                child.transform.SetParent(host.transform);
                labels[i] = child.AddComponent<TextMeshProUGUI>();
                labels[i].text = "Previous language";
                var slot = System.Activator.CreateInstance(slots.GetType().GetElementType(), true);
                slot.GetType().GetField("NameText").SetValue(slot, labels[i]);
                slots.SetValue(slot, i);
                masters[i] = new CharacterMasterData { CharacterId = "char_0" + (i + 1), Name = "Hero " + i };
                runtimes[i] = new CharacterRuntimeData { CharacterId = masters[i].CharacterId };
            }
            DataManager.Instance.CharacterDatabase.Initialize(masters);
            type.GetMethod("HandleLocaleTableReady", flags).Invoke(panel, new object[] { null });
            for (int i = 0; i < labels.Length; i++)
            {
                Assert.AreEqual(GameDataLocalization.CharacterName(masters[i]), labels[i].text);
                Assert.AreEqual(masters[i].CharacterId, runtimes[i].CharacterId);
            }
        }
        finally
        {
            instance.SetValue(null, previous);
            Object.DestroyImmediate(host);
        }
    }

    [TestCase(true, true, true)]
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    public void CanBeginNewSkillDrag_RequiresInputAndPreviewResources(
        bool canAcceptInput,
        bool hasPreviewResources,
        bool expected)
    {
        Assert.That(
            BattleCharacterPanelUI.CanBeginNewSkillDrag(
                canAcceptInput,
                hasPreviewResources),
            Is.EqualTo(expected));
    }

    [Test]
    public void CanAffordPreviewCosts_RejectsSecondaryManaCost()
    {
        Assert.That(
            BattleCharacterPanelUI.CanAffordPreviewCosts(
                previewHP: 10,
                previewCost: 0,
                previewResource: 5,
                previewShield: 0,
                hpCost: 0,
                cost: 1,
                resourceCost: 5,
                shieldCost: 0),
            Is.False);
    }

    [Test]
    public void CanAffordPreviewCosts_RequiresHpToRemainPositive()
    {
        Assert.That(
            BattleCharacterPanelUI.CanAffordPreviewCosts(
                previewHP: 5,
                previewCost: 10,
                previewResource: 10,
                previewShield: 10,
                hpCost: 5,
                cost: 0,
                resourceCost: 0,
                shieldCost: 0),
            Is.False);
    }

    [Test]
    public void BeginNewFacingFlip_CreatesDistinctSingleOrderContext()
    {
        var runtime = new CharacterRuntimeData
        {
            CharacterId = "Char01",
            CurrentHP = 10
        };
        var moveSkill = new SkillMasterData
        {
            SkillId = "S_Move_1",
            Category = Category.Move
        };

        TimelineReservationDragContext.BeginNewFacingFlip(
            runtime,
            moveSkill,
            null,
            null);

        Assert.That(TimelineReservationDragContext.Active, Is.Not.Null);
        Assert.That(TimelineReservationDragContext.Active.IsFacingFlip, Is.True);
        Assert.That(TimelineReservationDragContext.Active.IsExistingReservation, Is.False);
        Assert.That(TimelineReservationDragContext.Active.OccupiedOrders, Is.EqualTo(0));

        TimelineReservationDragContext.End();
    }
}
