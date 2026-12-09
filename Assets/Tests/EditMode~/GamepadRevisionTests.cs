using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class GamepadRevisionTests
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    readonly List<Object> owned = new List<Object>();
    GameObject Make(string name) { var go = new GameObject(name, typeof(RectTransform)); owned.Add(go); return go; }
    [TearDown] public void Cleanup()
    {
        for (int i = owned.Count - 1; i >= 0; i--) if (owned[i] != null) Object.DestroyImmediate(owned[i]);
        owned.Clear();
    }
    [Test] public void SharedDialogRepairsLegacyLayoutAndDirectButtonsOnEveryUse()
    {
        var root = Make("dialog"); root.SetActive(false);
        var scope = root.AddComponent<GamepadNavigationScope>();
        var yes = Make("yes").AddComponent<Button>(); yes.transform.SetParent(root.transform);
        var no = Make("no").AddComponent<Button>(); no.transform.SetParent(root.transform);
        var yr = (RectTransform)yes.transform; var nr = (RectTransform)no.transform;
        yr.anchoredPosition = new Vector2(100,-60); nr.anchoredPosition = new Vector2(-100,-60);
        var dialog = root.AddComponent<BootstrapConfirmDialogUI>();
        typeof(BootstrapConfirmDialogUI).GetField("yesButton", Private).SetValue(dialog, yes);
        typeof(BootstrapConfirmDialogUI).GetField("noButton", Private).SetValue(dialog, no);
        var apply = typeof(BootstrapConfirmDialogUI).GetMethod("ApplyGamepadDialogLayout", Private);
        apply.Invoke(dialog,null); apply.Invoke(dialog,null);
        Assert.IsTrue(scope.directConfirmation); Assert.AreSame(yes,scope.yesButton); Assert.AreSame(no,scope.cancelButton);
        Assert.AreEqual(new Vector2(-100,-60),yr.anchoredPosition); Assert.AreEqual(new Vector2(100,-60),nr.anchoredPosition);
    }
    [Test]
    public void ResetBeforeFirstOpen_PreservesAuthoredConfirmationButtonScales()
    {
        var root = Make("dialog");
        root.SetActive(false);
        var dialog = root.AddComponent<BootstrapConfirmDialogUI>();
        var yes = Make("yes").AddComponent<Button>();
        var no = Make("no").AddComponent<Button>();
        yes.transform.SetParent(root.transform, false);
        no.transform.SetParent(root.transform, false);
        Vector3 yesScale = new Vector3(1.2f, 1f, 1f);
        Vector3 noScale = new Vector3(0.9f, 1f, 1f);
        yes.transform.localScale = yesScale;
        no.transform.localScale = noScale;
        typeof(BootstrapConfirmDialogUI).GetField("yesButton", Private).SetValue(dialog, yes);
        typeof(BootstrapConfirmDialogUI).GetField("noButton", Private).SetValue(dialog, no);

        dialog.ClearButtonAnimationState();
        Assert.That(yes.transform.localScale, Is.EqualTo(yesScale));
        Assert.That(no.transform.localScale, Is.EqualTo(noScale));

        typeof(BootstrapConfirmDialogUI).GetMethod("CaptureButtonScales", Private).Invoke(dialog, null);
        yes.transform.localScale = yesScale * 1.1f;
        no.transform.localScale = noScale * 1.1f;
        dialog.ClearButtonAnimationState();
        Assert.That(yes.transform.localScale, Is.EqualTo(yesScale));
        Assert.That(no.transform.localScale, Is.EqualTo(noScale));
    }

    [Test] public void ConfirmationAcceptsSelectedChoiceAndCancelWinsSimultaneousInput()
    {
        var events = Make("events").AddComponent<EventSystem>();
        var router = Make("router").AddComponent<GamepadNavigationRouter>(); router.eventSystem=events;
        var scope=Make("scope").AddComponent<GamepadNavigationScope>();
        var yes=Make("yes").AddComponent<Button>(); var no=Make("no").AddComponent<Button>();
        scope.yesButton=yes; scope.cancelButton=no; scope.selected=no.gameObject;
        typeof(GamepadNavigationRouter).GetField("scope",Private).SetValue(router,scope);
        int accepts=0,rejects=0; yes.onClick.AddListener(()=>accepts++);no.onClick.AddListener(()=>rejects++);
        var dispatch=typeof(GamepadNavigationRouter).GetMethod("HandleDirectConfirmation",Private);
        dispatch.Invoke(router,new object[]{true,false}); Assert.AreEqual(0,accepts); Assert.AreEqual(1,rejects);
        scope.selected=yes.gameObject; dispatch.Invoke(router,new object[]{true,false});
        dispatch.Invoke(router,new object[]{true,true});Assert.AreEqual(1,accepts);Assert.AreEqual(2,rejects);

    }
    [Test] public void SettingsLeftRightInvokeValueChangeWithoutSelectingOppositeArrow()
    {
        var root=Make("options");root.SetActive(false);var options=root.AddComponent<OptionPanelUI>();
        var left=Make("left").AddComponent<Button>();var right=Make("right").AddComponent<Button>();
        typeof(OptionPanelUI).GetField("tutorialPreviousButton",Private).SetValue(options,left);
        typeof(OptionPanelUI).GetField("tutorialNextButton",Private).SetValue(options,right);
        int value=0;left.onClick.AddListener(()=>value--);right.onClick.AddListener(()=>value++);
        Assert.IsTrue(options.GamepadAdjustRow(left.gameObject,1));Assert.AreEqual(1,value);
        Assert.IsTrue(options.GamepadAdjustRow(right.gameObject,-1));Assert.AreEqual(0,value);
        right.interactable=false;options.GamepadAdjustRow(left.gameObject,1);Assert.AreEqual(0,value);
    }
    [Test] public void RewardTargetsExcludeSkipAndNestedEquipment()
    {
        var scope=Make("reward").AddComponent<GamepadNavigationScope>();var cards=new List<GameObject>();
        for(int i=0;i<3;i++){var card=Make("card");card.transform.SetParent(scope.transform);card.AddComponent<Button>();cards.Add(card);}
        var skip=Make("skip");skip.transform.SetParent(scope.transform);skip.AddComponent<Button>();
        var nested=Make("equipment");nested.transform.SetParent(cards[0].transform);nested.AddComponent<Button>();
        scope.explicitTargets=cards.ToArray();var targets=new List<GameObject>();scope.Collect(targets);
        CollectionAssert.AreEqual(cards,targets);cards[1].GetComponent<Button>().interactable=false;scope.Collect(targets);Assert.AreEqual(2,targets.Count);
    }
}
