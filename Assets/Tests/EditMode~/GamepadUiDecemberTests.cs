using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

public sealed class GamepadUiDecemberTests
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    readonly List<Object> owned = new List<Object>();
    GameObject Make(string name) { var value = new GameObject(name, typeof(RectTransform)); owned.Add(value); return value; }
    void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
    [TearDown] public void Cleanup()
    {
        for (int i = owned.Count - 1; i >= 0; i--) if (owned[i] != null) Object.DestroyImmediate(owned[i]);
        owned.Clear();
    }
    [Test] public void ConfirmationReopensOnNoEvenAfterYesWasSelected()
    {
        var root = Make("dialog"); root.SetActive(false);
        var scope = root.AddComponent<GamepadNavigationScope>();
        scope.directConfirmation = true;
        scope.yesButton = Make("yes").AddComponent<Button>();
        scope.cancelButton = Make("no").AddComponent<Button>();
        root.SetActive(true); Assert.AreSame(scope.cancelButton.gameObject, scope.selected);
        scope.selected = scope.yesButton.gameObject;
        root.SetActive(false); root.SetActive(true);
        Assert.AreSame(scope.cancelButton.gameObject, scope.selected);
    }
    [Test] public void ReconfiguringHoveredMovePreservesOriginalScale()
    {
        var root = Make("move"); var rect = (RectTransform)root.transform;
        rect.localScale = new Vector3(1.2f, 1.2f, 1.2f);
        var hover = root.AddComponent<BattleCharacterSkillHoverUI>();
        hover.Configure(null, null, rect);
        rect.localScale *= 1.05f;
        hover.Configure(null, null, rect);
        Assert.That(Vector3.Distance(new Vector3(1.2f, 1.2f, 1.2f), rect.localScale), Is.LessThan(.0001f));
        rect.localScale *= 1.05f; hover.Configure(null, null, rect);
        Assert.That(Vector3.Distance(new Vector3(1.2f, 1.2f, 1.2f), rect.localScale), Is.LessThan(.0001f));
    }
    [Test] public void TimelineContinuationAndEmptyOrdersAreNotActions()
    {
        var group = Make("group").AddComponent<BattleTimelineGroupUI>();
        var entries = (List<BattleTimelinePreviewEntry>)typeof(BattleTimelineGroupUI).GetField("currentEntries", Private).GetValue(group);
        entries.Add(new BattleTimelinePreviewEntry { OrderIndex = 0, OccupiedOrders = 2 });
        entries.Add(null);
        entries.Add(new BattleTimelinePreviewEntry { OrderIndex = 2, OccupiedOrders = 1 });
        var order = Make("order").AddComponent<TimelineOrderClickTarget>();
        order.Init(group, 0); Assert.IsTrue(order.HasAction);
        order.Init(group, 1); Assert.IsFalse(order.HasAction);
        order.Init(group, 2); Assert.IsTrue(order.HasAction);
        order.Init(group, 3); Assert.IsFalse(order.HasAction);
    }
    [Test] public void EmptyConsumableIsSkippedExceptWhileChoosingAnEquipDestination()
    {
        var panel = Make("PartyConsumables").AddComponent<LobbyConsumablePanelUI>();
        var info = Make("Info_Panel").AddComponent<LobbyInfoPanelUI>();
        Set(panel, "infoPanel", info);
        var slot = Make("slot").AddComponent<LobbyConsumableSlotUI>();
        Set(slot, "panel", panel);
        slot.Refresh("", false);
        Assert.IsFalse(GamepadNavigationScope.IsUsable(slot.gameObject));
        Set(info, "selectedItemIsCompound", true);
        Set(info, "selectedItemId", "compound");
        Assert.IsTrue(GamepadNavigationScope.IsUsable(slot.gameObject));
        Set(panel, "blocked", true);
        slot.Refresh("", true);
        Assert.IsFalse(GamepadNavigationScope.IsUsable(slot.gameObject));
    }
    [Test] public void ErosionPlaceholderCannotReceiveFocus()
    {
        var item = Make("X").AddComponent<ErosionDifficultyLevelItemUI>();
        Assert.IsFalse(GamepadNavigationScope.IsUsable(item.gameObject));
    }
    [Test] public void ErosionHorizontalNavigationSkipsSoundOnlyPanelInBothDirections()
    {
        var root = Make("erosion panel");
        root.AddComponent<DBAudioSource>();
        var scope = root.AddComponent<GamepadNavigationScope>();
        GameObject Slot(string name, Vector2 position, bool selectable)
        {
            var go = Make(name); go.transform.SetParent(root.transform, false);
            ((RectTransform)go.transform).anchoredPosition = position;
            go.AddComponent<DBAudioSource>();
            var item = go.AddComponent<ErosionDifficultyLevelItemUI>();
            Set(item, "isSelectable", selectable);
            return go;
        }
        var left = Slot("Level01_5", new Vector2(-145, 32), true);
        var empty = Slot("Level01_6", new Vector2(5, 32), false);
        var right = Slot("Level01_7", new Vector2(155, 32), true);
        var diagonal = Slot("Level02_6", new Vector2(5, -108), true);
        var collected = new List<GameObject>(); scope.Collect(collected);
        CollectionAssert.DoesNotContain(collected, root);
        CollectionAssert.DoesNotContain(collected, empty);
        CollectionAssert.Contains(collected, left);
        CollectionAssert.Contains(collected, right);
        var events = Make("events").AddComponent<UnityEngine.EventSystems.EventSystem>();
        var router = Make("router").AddComponent<GamepadNavigationRouter>(); router.eventSystem = events;
        Set(router, "scope", scope);
        var targets = (List<GameObject>)typeof(GamepadNavigationRouter).GetField("targets", Private).GetValue(router);
        targets.AddRange(collected);
        var move = typeof(GamepadNavigationRouter).GetMethod("Move", Private);
        scope.selected = left;
        move.Invoke(router, new object[] { Vector2Int.right });
        Assert.AreSame(right, scope.selected, "Right must cross the empty cell in one input.");
        move.Invoke(router, new object[] { Vector2Int.left });
        Assert.AreSame(left, scope.selected, "Left must cross the empty cell in one input.");
    }
    GameObject ErosionCell(int column, int tier, bool selectable = true)
    {
        var root = Make($"Level{tier:00}_{column}");
        var item = root.AddComponent<ErosionDifficultyLevelItemUI>();
        Set(item, "isSelectable", selectable);
        Set(item, "difficultyData", new Relic.Gameplay.Data.ErosionData
        { SlotName = root.name, Tier = tier, Selectable = selectable });
        return root;
    }
    [Test] public void ErosionGeneratedColumnUsesAssignedPositionWithoutSlotName()
    {
        var generated = Make("new-condition").AddComponent<ErosionDifficultyLevelItemUI>();
        var data = new Relic.Gameplay.Data.ErosionData
        {
            DifficultyId = "new-condition",
            CatalogId = "new-catalog",
            Tier = 3,
            Selectable = true
        };
        generated.Initialize(null, data, null, Color.white, Color.gray, 1f, 0f, new Vector2Int(9, -3));
        var targets = new List<GameObject> { generated.gameObject };

        Assert.AreSame(generated.gameObject,
            GamepadNavigationRouter.FindErosionTarget(targets, new Vector2Int(8, -3), Vector2Int.right));
    }
    [Test] public void ErosionBottomXMovesToAdjacentValidCellNotAuxiliaryUi()
    {
        var current = ErosionCell(5, 2);
        var empty = ErosionCell(5, 3, false);
        var left = ErosionCell(4, 3);
        var right = ErosionCell(6, 3);
        var auxiliary = Make("selected erosion summary").AddComponent<Button>().gameObject;
        var targets = new List<GameObject> { auxiliary, current, empty, left, right };
        Assert.AreSame(right, GamepadNavigationRouter.FindErosionTarget(targets, new Vector2Int(5, -2), Vector2Int.down));
        right.SetActive(false);
        Assert.AreSame(left, GamepadNavigationRouter.FindErosionTarget(targets, new Vector2Int(5, -2), Vector2Int.down));
    }
    [Test] public void ErosionSkipsXAlongAxisBeforeUsingAdjacentCells()
    {
        var below = ErosionCell(4, 3);
        var adjacent = ErosionCell(5, 2);
        var empty = ErosionCell(4, 2, false);
        var targets = new List<GameObject> { adjacent, empty, below };
        Assert.AreSame(below, GamepadNavigationRouter.FindErosionTarget(targets, new Vector2Int(4, -1), Vector2Int.down));
        Assert.IsNull(GamepadNavigationRouter.FindErosionTarget(targets, new Vector2Int(4, -3), Vector2Int.down));
    }
    [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)]
    public void GamepadTimelineKeepsItsNumber(int index)
    {
        var mode = typeof(GamepadNavigationRouter).GetField("<UsingGamepad>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        object previous = mode.GetValue(null);
        try
        {
            mode.SetValue(null, true);
            var root = Make("timeline slot"); var text = Make("KeyText").AddComponent<TMPro.TextMeshProUGUI>();
            text.transform.SetParent(root.transform, false);
            var slot = root.AddComponent<ReserveTurnSlotUI>();
            slot.Init(null, index);
            Assert.AreEqual((index + 1).ToString(), text.text);
            slot.SetKeyTextVisible(false); Assert.AreEqual("", text.text);
        }
        finally { mode.SetValue(null, previous); }
    }
    [Test] public void ActionAreaExcludesCharactersAndConsumables()
    {
        var root = Make("battle"); var scope = root.AddComponent<GamepadNavigationScope>();
        var battle = root.AddComponent<GamepadBattleNavigation>(); scope.battle = battle; battle.scope = scope;
        var actions = Make("actions"); actions.transform.SetParent(root.transform, false);
        var timeline = Make("timeline"); timeline.transform.SetParent(root.transform, false);
        var character = Make("character").AddComponent<Button>(); character.transform.SetParent(root.transform, false);
        var action = Make("move").AddComponent<Button>(); action.transform.SetParent(actions.transform, false);
        var potion = Make("potion").AddComponent<Button>(); potion.transform.SetParent(actions.transform, false);
        var panelRoot = Make("consumables owner"); panelRoot.SetActive(false);
        var panel = panelRoot.AddComponent<BattleConsumablePanelUI>(); battle.consumables = panel;
        var viewType = typeof(BattleConsumablePanelUI).GetNestedType("SlotView", BindingFlags.NonPublic);
        var view = System.Activator.CreateInstance(viewType, true); viewType.GetField("Button").SetValue(view, potion);
        var views = System.Array.CreateInstance(viewType, 1); views.SetValue(view, 0); Set(panel, "slots", views);
        scope.regions = new[] { actions.transform, timeline.transform, actions.transform };
        var targets = new List<GameObject>(); scope.Collect(targets);
        CollectionAssert.AreEqual(new[] { action.gameObject }, targets);
    }
    [Test] public void ClosingLobbyButtonClearsInterruptedLabelTransition()
    {
        var root = Make("lobby icon"); var label = Make("label");
        label.transform.localPosition = new Vector3(3, 5, 0);
        var toggle = root.AddComponent<ActivateObjectsOnClick>();
        Set(toggle, "targetObjects", new[] { label }); Set(toggle, "resetTargetsOnDisable", true);
        typeof(ActivateObjectsOnClick).GetMethod("RememberOriginalPosition", Private).Invoke(toggle, new object[] { label });
        label.transform.localPosition += Vector3.up * 30;
        label.AddComponent<CanvasGroup>().alpha = .5f;
        root.SetActive(false);
        Assert.IsFalse(label.activeSelf);
        Assert.AreEqual(new Vector3(3, 5, 0), label.transform.localPosition);
        Assert.AreEqual(0, label.GetComponent<CanvasGroup>().alpha);
    }
}
