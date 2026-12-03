using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

public class GamepadNavigationTests
{
    readonly List<Object> owned = new List<Object>();
    T Own<T>(T value) where T : Object { owned.Add(value); return value; }
    GameObject Root(string name) => Own(new GameObject(name, typeof(RectTransform)));
    [TearDown] public void Cleanup()
    {
        for (int i = owned.Count - 1; i >= 0; i--) if (owned[i] != null) Object.DestroyImmediate(owned[i]);
        owned.Clear();
    }
    [Test] public void SwappingConfirmCancelPreservesOtherBindingsAndLabels()
    {
        var profile = Own(ScriptableObject.CreateInstance<GamepadControlProfile>());
        profile.swapConfirmCancel = true;
        Assert.AreEqual(GamepadButton.East, profile.Confirm);
        Assert.AreEqual(GamepadButton.South, profile.Cancel);
        Assert.AreEqual(GamepadButton.North, profile.primary);
        profile.symbols = GamepadControlProfile.Symbols.PlayStation;
        Assert.AreEqual("○", profile.Label(profile.Confirm, null));
        profile.symbols = GamepadControlProfile.Symbols.Xbox;
        Assert.AreEqual("B", profile.Label(profile.Confirm, null));
    }
    [Test] public void NavigationIgnoresDriftAndChoosesOnlyDominantAxis()
    {
        Assert.AreEqual(Vector2Int.zero, GamepadNavigationRouter.Quantize(new Vector2(.12f, .2f), .5f));
        Assert.AreEqual(Vector2Int.right, GamepadNavigationRouter.Quantize(new Vector2(.9f, .8f), .5f));
        Assert.AreEqual(Vector2Int.down, GamepadNavigationRouter.Quantize(new Vector2(.4f, -.8f), .5f));
    }
    [Test] public void ForegroundScopeBlocksBackgroundEvenWithNoButtons()
    {
        var router = Root("router").AddComponent<GamepadNavigationRouter>();
        var background = Root("background").AddComponent<GamepadNavigationScope>();
        background.priority = 9000;
        var modal = Root("modal").AddComponent<GamepadNavigationScope>();
        modal.priority = 9001;
        var resolve = typeof(GamepadNavigationRouter).GetMethod("ResolveScope", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.AreSame(modal, resolve.Invoke(router, null));
        modal.gameObject.SetActive(false);
        Assert.AreSame(background, resolve.Invoke(router, null));
    }
    [Test] public void HiddenCanvasGroupCannotCapturePadInput()
    {
        var root = Root("hidden");
        var scope = root.AddComponent<GamepadNavigationScope>();
        var group = root.AddComponent<CanvasGroup>();
        group.alpha = 0;
        Assert.IsFalse(scope.Visible);
        group.alpha = 1;
        group.interactable = false;
        Assert.IsFalse(scope.Visible);
    }
    [Test] public void ParentScopeDoesNotCollectChildModalButtons()
    {
        var parent = Root("parent").AddComponent<GamepadNavigationScope>();
        var child = Root("modal"); child.transform.SetParent(parent.transform);
        child.AddComponent<GamepadNavigationScope>(); child.AddComponent<Button>();
        var list = new List<GameObject>(); parent.Collect(list);
        Assert.IsEmpty(list);
    }
    [Test] public void DisabledControlsAreExcludedFromNavigation()
    {
        var root = Root("screen"); var scope = root.AddComponent<GamepadNavigationScope>();
        var buttonRoot = Root("button"); buttonRoot.transform.SetParent(root.transform);
        var button = buttonRoot.AddComponent<Button>(); button.interactable = false;
        var list = new List<GameObject>(); scope.Collect(list); Assert.IsEmpty(list);
        button.interactable = true; scope.Collect(list); Assert.Contains(buttonRoot, list);
    }

    [Test] public void ClosedRewardOwnerDoesNotCaptureBattleOrEventInput()
    {
        var router = Root("router").AddComponent<GamepadNavigationRouter>();
        var eventScreen = Root("event").AddComponent<GamepadNavigationScope>();
        eventScreen.priority = 9000;
        var rewardCanvas = Root("shared reward canvas");
        var rewardScope = rewardCanvas.AddComponent<GamepadNavigationScope>();
        rewardScope.priority = 9001;
        var owner = Root("actual reward screen"); owner.transform.SetParent(rewardCanvas.transform);
        rewardScope.visibilityRoot = owner;
        var resolve = typeof(GamepadNavigationRouter).GetMethod("ResolveScope", BindingFlags.Instance | BindingFlags.NonPublic);
        owner.SetActive(false);
        Assert.IsTrue(rewardCanvas.activeInHierarchy);
        Assert.AreSame(eventScreen, resolve.Invoke(router, null));
        owner.SetActive(true);
        Assert.AreSame(rewardScope, resolve.Invoke(router, null));
        owner.SetActive(false);
        Assert.AreSame(eventScreen, resolve.Invoke(router, null));
    }

    [Test] public void PadConfirmationPassesRealRewardButtonGuardExactlyOnce()
    {
        var routerRoot = Root("router");
        var events = routerRoot.AddComponent<EventSystem>();
        var router = routerRoot.AddComponent<GamepadNavigationRouter>();
        router.eventSystem = events;
        var button = Root("next button").AddComponent<Button>();
        var reward = Root("reward owner").AddComponent<BattleRewardPanelUI>();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(BattleRewardPanelUI).GetField("gainButton", flags).SetValue(reward, button);
        typeof(BattleRewardPanelUI).GetMethod("BindNextButtonPointerEvents", flags).Invoke(reward, null);
        int accepted = 0;
        button.onClick.AddListener(() => { if (reward.ConsumeNextButtonPointerClick()) accepted++; });
        var activate = typeof(GamepadNavigationRouter).GetMethod("Activate", flags);
        activate.Invoke(router, new object[] { button.gameObject });
        Assert.AreEqual(1, accepted);
        Assert.IsFalse(reward.ConsumeNextButtonPointerClick(), "A guarded confirmation must be consumed only once.");
        button.interactable = false;
        activate.Invoke(router, new object[] { button.gameObject });
        Assert.AreEqual(1, accepted, "A disabled button must not receive confirmation.");
    }

    [Test] public void SharedContinueRemainsSelectableAfterRewardOwnerCloses()
    {
        var router = Root("router").AddComponent<GamepadNavigationRouter>();
        var eventScreen = Root("event").AddComponent<GamepadNavigationScope>();
        eventScreen.priority = 9000;
        var canvas = Root("shared reward canvas");
        var scope = canvas.AddComponent<GamepadNavigationScope>();
        scope.priority = 9001;
        var owner = Root("reward owner"); owner.transform.SetParent(canvas.transform);
        var next = Root("shared continue"); next.transform.SetParent(canvas.transform);
        next.AddComponent<Button>();
        scope.visibilityRoot = owner;
        scope.additionalVisibilityRoots = new[] { next };
        var resolve = typeof(GamepadNavigationRouter).GetMethod("ResolveScope", BindingFlags.Instance | BindingFlags.NonPublic);
        owner.SetActive(false); next.SetActive(false);
        Assert.AreSame(eventScreen, resolve.Invoke(router, null));
        next.SetActive(true);
        Assert.AreSame(scope, resolve.Invoke(router, null));
        var targets = new List<GameObject>(); scope.Collect(targets);
        CollectionAssert.AreEqual(new[] { next }, targets);
        next.SetActive(false);
        Assert.AreSame(eventScreen, resolve.Invoke(router, null));
        owner.SetActive(true);
        Assert.AreSame(scope, resolve.Invoke(router, null));
    }

    [Test] public void ChildButtonHoverReachesRowAndSharedRowDoesNotFlicker()
    {
        var router = Root("router").AddComponent<GamepadNavigationRouter>();
        router.eventSystem = Root("events").AddComponent<EventSystem>();
        var row = Root("row").AddComponent<GamepadRowHoverProbe>();
        var left = Root("left"); left.transform.SetParent(row.transform); left.AddComponent<Button>();
        var right = Root("right"); right.transform.SetParent(row.transform); right.AddComponent<Button>();
        var setHover = typeof(GamepadNavigationRouter).GetMethod("SetHover", BindingFlags.Instance | BindingFlags.NonPublic);
        setHover.Invoke(router, new object[] { left });
        Assert.AreEqual(1, row.enters);
        setHover.Invoke(router, new object[] { right });
        Assert.AreEqual(1, row.enters);
        Assert.AreEqual(0, row.exits);
        setHover.Invoke(router, new object[] { null });
        Assert.AreEqual(1, row.exits);
    }
}

public sealed class GamepadRowHoverProbe : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public int enters, exits;
    public void OnPointerEnter(PointerEventData data) => enters++;
    public void OnPointerExit(PointerEventData data) => exits++;
}
