using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

public sealed class ReportedBugfixBatchTests
{
    [Test]
    public void CharacterHud_ShowWithoutFollowPosition_RemainsHidden()
    {
        GameObject hudObject = new GameObject(
            "CharacterHUDSlot-Test",
            typeof(RectTransform),
            typeof(CanvasGroup));

        try
        {
            CharacterHUDSlot hud = hudObject.AddComponent<CharacterHUDSlot>();

            hud.Show();

            Assert.That(hudObject.GetComponent<CanvasGroup>().alpha, Is.Zero);
        }
        finally
        {
            Object.DestroyImmediate(hudObject);
        }
    }

    [Test]
    public void DamageResolution_DoesNotChangeDefenderFacing()
    {
        string playerDamageSource = System.IO.File.ReadAllText(
            "Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Actionrunner/BattleActionRunner.cs");
        string monsterDamageSource = System.IO.File.ReadAllText(
            "Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Actionrunner/MonsterSkillEffectService.cs");

        StringAssert.DoesNotContain("FaceMonsterAgainstAttackDirection", playerDamageSource);
        StringAssert.DoesNotContain("FacePlayerToAttacker", monsterDamageSource);
        StringAssert.DoesNotContain("FaceMonsterToAttacker", playerDamageSource);
        StringAssert.DoesNotContain("FaceByWorldTarget(", playerDamageSource);
        StringAssert.DoesNotContain("target.RuntimeData.Direction =", playerDamageSource);

        const string movePath = "Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Effect/Effects/Move/";
        foreach (string file in new[] { "KnockbackEffect.cs", "GrabEffect.cs" })
        {
            string forcedMove = System.IO.File.ReadAllText(movePath + file);
            StringAssert.DoesNotContain("BattleUnitFacing", forcedMove);
            StringAssert.DoesNotContain("RuntimeData.Direction =", forcedMove);
        }
    }

    [Test]
    public void BossIntroSceneStartPosition_UsesPanelDownBattleHeight()
    {
        Vector3 result = BattleCameraPositionPolicy.ResolveSceneStartBattlePosition(
            new Vector3(0f, 0f, -20f), 1f);

        Assert.That(result, Is.EqualTo(new Vector3(0f, 1f, -20f)));
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public void BattleEntry_PlaysDefaultBgmOnlyWithoutUnclearedCurrentNode(
        bool hasUnclearedCurrentNode,
        bool expected)
    {
        Assert.That(
            BattleState.ShouldPlayDefaultBattleBgm(hasUnclearedCurrentNode),
            Is.EqualTo(expected));
    }

    [TestCase(BgmState.Stage1TutorialBattle)]
    [TestCase(BgmState.ArabellaPhase2)]
    public void LongRunningBattleBgm_IsConfiguredToLoop(BgmState state)
    {
        SoundDatabase database = AssetDatabase.LoadAssetAtPath<SoundDatabase>(
            "Assets/DB/SoundDatabase.asset");

        BgmData entry = database.BgmEntries.First(value => value.state == state);
        Assert.That(entry.mainClip.loop, Is.True, state.ToString());
    }

    [Test]
    public void MonsterStatusName_RemainsPlainAndDisplaysActualStack()
    {
        Assert.That(
            MonsterInfoStatusItemUI.FormatDisplayName("거미줄", "E_Spider_Web", 1, false),
            Is.EqualTo("거미줄 1"));
        Assert.That(
            MonsterInfoStatusItemUI.FormatDisplayName("점액", "E_Strike", 2, false),
            Is.EqualTo("점액 2"));
        Assert.That(
            MonsterInfoStatusItemUI.FormatDisplayName("특성", "E_Test", 1, true),
            Is.EqualTo("특성 ∞"));
    }

    [TestCase(false, false, false)]
    [TestCase(true, false, false)]
    [TestCase(true, true, true)]
    public void WorldHudFollowPolicy_RequiresActiveLivingTarget(
        bool targetActive,
        bool runtimeAlive,
        bool expected)
    {
        Assert.That(WorldFollowHUD.ShouldDisplay(targetActive, runtimeAlive), Is.EqualTo(expected));
    }

    [Test]
    public void RefreshButton_ClearsLatchedClickVisualAfterRequest()
    {
        string source = System.IO.File.ReadAllText(
            "Assets/Project/Scripts/Gameplay/Scene/Lobby/RelicShop/LobbyRelicRefreshButtonUI.cs");
        StringAssert.Contains("ResetClickVisualState", source);
        StringAssert.Contains("WaitForEndOfFrame", source);
        StringAssert.Contains("button.OnPointerExit", source);
    }

    [Test]
    public void TimelineMonsterHover_ShowsAndHidesTheSameMonsterHud()
    {
        string source = System.IO.File.ReadAllText(
            "Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/TimeLine/BattleTimelineMonsterHoverTarget.cs");
        StringAssert.Contains("ShowTemporaryHUD", source);
        StringAssert.Contains("HideTemporaryHUD", source);
    }

    [Test]
    public void ArabellaIntro_ZoomsDuringDialogueSequence()
    {
        string prefab = System.IO.File.ReadAllText(
            "Assets/Project/PrefabsR/Monster/Boss/01.Arabella/Arabella.prefab");
        int sequence = prefab.IndexOf("  sequenceSteps:", System.StringComparison.Ordinal);
        int end = prefab.IndexOf("  useBattleEffectSlide:", sequence, System.StringComparison.Ordinal);
        string block = prefab.Substring(sequence, end - sequence).Replace("\r\n", "\n");

        StringAssert.Contains("  - label: move\n    action: 0\n", block);
        StringAssert.DoesNotContain("    action: 1\n", block);
        StringAssert.Contains("  restoreCameraOnPresentationEnd: 1\n", prefab);

        string source = System.IO.File.ReadAllText(
            "Assets/Project/Scripts/Gameplay/Monster/BossSpawnPresentation.cs");
        StringAssert.Contains("restoreCameraOnPresentationEnd", source);
        StringAssert.Contains("FinishIntroCameraRoutine", source);
        StringAssert.Contains("EndCinematicCameraKeepingCurrentPose", source);

        string sceneController = System.IO.File.ReadAllText(
            "Assets/Project/Scripts/Gameplay/Scene/Battle/BattleSceneController.cs");
        StringAssert.Contains("preserveBossIntroCameraPoseOnFinalize", sceneController);
        StringAssert.Contains("presenter.KeepsCameraPoseOnPresentationEnd", sceneController);
    }

    [Test]
    public void CharacterChange_PreservesStandaloneFacingFlips()
    {
        string source = System.IO.File.ReadAllText(
            "Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/TimeLine/BattleTimelineController.cs");
        int method = source.IndexOf(
            "public void SelectCharacter(CharacterRuntimeData runtimeData)",
            System.StringComparison.Ordinal);
        int next = source.IndexOf(
            "public static bool ShouldPlayCharacterChangeSound",
            method,
            System.StringComparison.Ordinal);
        string block = source.Substring(method, next - method);

        StringAssert.DoesNotContain("CancelUnmergedFacingFlips", source);
        StringAssert.DoesNotContain("ClearAllPlayerReservations", block);

        int clearMethod = source.IndexOf(
            "public void ClearCharacterSelection()",
            System.StringComparison.Ordinal);
        int clearNext = source.IndexOf(
            "public static void ClearCurrentCharacterSelection()",
            clearMethod,
            System.StringComparison.Ordinal);
        string clearBlock = source.Substring(clearMethod, clearNext - clearMethod);
        StringAssert.DoesNotContain("ClearAllPlayerReservations", clearBlock);
    }

    [Test]
    public void StandaloneFacingFlip_MarksOnlyTheNextActionByItsOwner()
    {
        var pending = new System.Collections.Generic.HashSet<string>();
        var first = new Relic.Gameplay.Data.CharacterRuntimeData { CharacterId = "first" };
        var second = new Relic.Gameplay.Data.CharacterRuntimeData { CharacterId = "second" };
        var skill = new Relic.Gameplay.Data.SkillMasterData();
        var flip = new PlayerReservedCommand(first, skill);
        flip.SetFacingFlipCommand();
        var firstAction = new PlayerReservedCommand(first, skill);
        var secondAction = new PlayerReservedCommand(second, skill);

        Assert.That(BattleTimelineBarUI.TrackPriorFacingFlip(pending, flip), Is.False);
        Assert.That(BattleTimelineBarUI.TrackPriorFacingFlip(pending, secondAction), Is.False);
        bool mark = BattleTimelineBarUI.TrackPriorFacingFlip(pending, firstAction);
        Assert.That(BattleTimelinePreviewEntry.CreatePlayer(1, 0, firstAction, 0, mark).HasMergedFacingFlip, Is.True);
        Assert.That(firstAction.FlipBeforeAction, Is.False);
        Assert.That(BattleTimelineBarUI.TrackPriorFacingFlip(pending, firstAction), Is.False);
    }

    [Test]
    public void TurnExecution_AppliesStandaloneFacingFlipWithoutMoving()
    {
        string root = "Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/";
        string executor = System.IO.File.ReadAllText(root + "BattleTurnExecutor.cs");
        StringAssert.DoesNotContain("CancelUnmergedFacingFlips", executor);

        string runner = System.IO.File.ReadAllText(root + "Actionrunner/BattleActionRunner.cs");
        int start = runner.IndexOf("if (command.IsFacingFlipCommand)", System.StringComparison.Ordinal);
        int move = runner.IndexOf("if (command.ReservedMoveGridIndex >= 0)", start, System.StringComparison.Ordinal);
        StringAssert.Contains(
            "ExecutePlayerCommandAndNotify(command, timelineSlotIndex, null)",
            runner.Substring(start, move - start));

        int flip = runner.IndexOf("if (command.IsFacingFlipCommand)", move, System.StringComparison.Ordinal);
        int action = runner.IndexOf("ApplyFlipBeforePlayerAction(command)", flip, System.StringComparison.Ordinal);
        StringAssert.Contains("ApplyPlayerFacingDirection(command, command.Direction)", runner.Substring(flip, action - flip));
    }

    [Test]
    public void BattleFinish_ClearsWorldHudAndPopupPresentation()
    {
        string resultChecker = System.IO.File.ReadAllText(
            "Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Reward/BattleResultChecker.cs");
        int method = resultChecker.IndexOf(
            "private static void PrepareBattleFinishedPresentation()",
            System.StringComparison.Ordinal);
        int next = resultChecker.IndexOf(
            "private void OpenExplorationResultPanel()",
            method,
            System.StringComparison.Ordinal);
        string block = resultChecker.Substring(method, next - method);

        StringAssert.Contains("BattleDamageTextPopupUI.ClearBattlePresentation();", block);
        StringAssert.Contains("BattleCharacterHUDController.HideAllForBattleEnd();", block);
        StringAssert.Contains("MonsterUnit.HideAllTemporaryHUDs();", block);
    }

    [Test]
    public void ArabellaWebPresentation_DoesNotFlipTowardTemporaryWebTarget()
    {
        string source = System.IO.File.ReadAllText(
            "Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Actionrunner/BattleStatusEffectService.cs");
        int method = source.IndexOf(
            "private static IEnumerator PlayArabellaWebCreationRoutine",
            System.StringComparison.Ordinal);
        int next = source.IndexOf(
            "private static IEnumerator PlayNocturnPortalPresentationsRoutine",
            method,
            System.StringComparison.Ordinal);
        string block = source.Substring(method, next - method);

        StringAssert.DoesNotContain("FaceByWorldTarget", block);
        StringAssert.DoesNotContain("UnityEngine.Random", block);
        StringAssert.Contains("BattleRandom.Range", block);
    }

    [Test]
    public void ArabellaWebPresentation_WaitsForCameraMotionBeforeAnimation()
    {
        string camera = System.IO.File.ReadAllText(
            "Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/BattleCameraController.cs");
        StringAssert.Contains("public IEnumerator WaitForCurrentMotionComplete()", camera);

        string source = System.IO.File.ReadAllText(
            "Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Actionrunner/BattleStatusEffectService.cs");
        int method = source.IndexOf(
            "private static IEnumerator PlayArabellaWebCreationRoutine",
            System.StringComparison.Ordinal);
        int animation = source.IndexOf(
            "animator.TryPlayMonsterSkillAnimationOnly(ArabellaAI.SpawnEggSkillId)",
            method,
            System.StringComparison.Ordinal);
        int wait = source.LastIndexOf(
            "yield return cameraController.WaitForCurrentMotionComplete();",
            animation,
            System.StringComparison.Ordinal);

        int placement = source.IndexOf(
            "gridEffects.TryPlaceEffect(chosen, ArabellaWebGridEffectId)", method,
            System.StringComparison.Ordinal);
        int animationWait = source.IndexOf(
            "yield return new WaitForSeconds(ArabellaWebPresentationDelay);", animation,
            System.StringComparison.Ordinal);

        Assert.That(wait, Is.GreaterThan(method));
        Assert.That(placement, Is.GreaterThan(wait));
        Assert.That(animation, Is.GreaterThan(placement));
        StringAssert.DoesNotContain("yield return", source.Substring(placement, animation - placement));
        Assert.That(animationWait, Is.GreaterThan(animation));
    }

    [Test]
    public void TimelineSkillPopup_RendersAboveTutorialFocusOverlay()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Project/PrefabsR/TimelinePopupPrefab.prefab");

        Assert.That(prefab, Is.Not.Null);
        TutorialForegroundTooltipCanvas sorting =
            prefab.GetComponent<TutorialForegroundTooltipCanvas>();
        Assert.That(sorting, Is.Not.Null);
        Assert.That(sorting.TutorialSortingOrder, Is.EqualTo(29930));
    }

    [Test]
    public void TutorialMenu_SortsAboveEveryTutorialLayer()
    {
        int rewardTooltipOrder =
            TutorialFocusGuideRunner.GetForegroundTooltipSortingOrder(32500);

        Assert.That(rewardTooltipOrder,
            Is.LessThan(BattleMenuEscapeInputController.DefaultTutorialMenuRootSortingOrder));
        Assert.That(BattleMenuEscapeInputController.DefaultTutorialMenuRootSortingOrder,
            Is.LessThan(BattleMenuEscapeInputController.DefaultTutorialMenuPanelSortingOrder));
    }

    [Test]
    public void SpiderWeb_StatusValueIsOneWhileMoveCostMultiplierRemainsTwo()
    {
        Assert.That(Relic.Gameplay.Battle.BattleGridEffectService.SpiderWebStatusStack, Is.EqualTo(1));
        Assert.That(BattleEquipmentEffectService.SpiderWebCostMultiplier, Is.EqualTo(2));
    }

    [Test]
    public void ActiveMonsterPanel_UnderlinesOnlyLinkedEffectsInSkillDescription()
    {
        const string linked = "턴 시작 시 <link=\"effecticon:E_Spider_Web\">거미줄</link>을 설치한다.";
        string formatted = BattleMonsterInfoPanelUI.FormatMonsterEffectDescription(linked, null);

        Assert.That(formatted, Does.Contain(
            "<link=\"effecticon:E_Spider_Web\"><u>거미줄</u></link>"));
    }
}
