using System.Collections.Generic;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using UnityEngine;
using UnityEngine.EventSystems;

public class BattleCharacter : MonoBehaviour
{
    // The grid click may finish move selection before the same mouse click reaches a character.
    private static int lastMoveGridClickFrame = -1;

    public static void MarkMoveGridClicked()
    {
        lastMoveGridClickFrame = Time.frameCount;
    }

    private static bool IsMoveGridClickFrame => lastMoveGridClickFrame == Time.frameCount;
    public static bool WasMoveGridClickedThisFrame => IsMoveGridClickFrame;

    private bool IsMoveGridSelectionActive()
    {
        ResolveBattlePresentationReferences();
        return cachedReservationController != null &&
               cachedReservationController.IsMoveSkillSelectionActive();
    }

    // 튜토리얼 입장 이동 연출 중에는 캐릭터 하이라이트만 숨깁니다.
    // HUD 마우스 오버와 일반 전투의 호버 기능은 유지합니다.
    private bool IsTutorialEntryMovementPlaying()
    {
        ResolveBattlePresentationReferences();
        return cachedTutorialTransitionPresenter != null &&
               cachedTutorialTransitionPresenter.isActiveAndEnabled &&
               cachedTutorialTransitionPresenter.IsPlaying;
    }

    // 튜토리얼 조작 안내 중에는 하이라이트만 숨깁니다.
    private bool IsTutorialHighlightBlocked()
    {
        return TutorialBattleSequence.IsPresentationRunning ||
               IsTutorialEntryMovementPlaying() ||
               BattleFirstTutorialController.IsInputRestricted;
    }

    private static readonly Color CharacterSelectedHighlightColor = new Color32(0x0C, 0x58, 0xC5, 0xFF);
    private static readonly Color CharacterHoverHighlightColor = new Color32(0xEE, 0xEE, 0xEE, 0xFF);
    public const string SelectionReadyAnimationStateName = "battle_ready";
    public const string SelectionIdleAnimationStateName = "Idle";
    private const string TimelineHoverHighlightIdleBackName = "Idle_Back";
    private const string TimelineHoverHighlightShadowName = "Shadow";

    [Header("Timeline Hover Highlight")]
    [SerializeField] private GameObject timelineHoverHighlightObject;
    [SerializeField] private bool playBattleReadyAnimationOnSelect = true;
    [SerializeField, Min(0.01f)] private float idleBackHoverFadeDuration = 0.18f;
    [Tooltip("비워두면 HighlightSprite 하위 → SpriteRoot 하위 순서로 Idle_Back을 자동으로 찾습니다.")]
    [SerializeField] private GameObject idleBackObject;

    private SpriteRenderer[] timelineHoverHighlightRenderers;
    private float[] timelineHoverHighlightOriginalAlphas;
    private SpriteRenderer timelineHoverHighlightSourceRenderer;
    private SpriteRenderer[] timelineHoverHighlightForegroundRenderers;
    private SpriteRenderer[] timelineHoverHighlightIdleBackRenderers;
    private SpriteRenderer[] timelineHoverHighlightShadowRenderers;
    private Animator timelineHoverHighlightSourceAnimator;
    private Animator timelineHoverHighlightIdleBackAnimator;
    private Animator selectionReadyAnimator;
    private bool timelineHoverHighlightVisible;
    private bool selectionHighlightVisible;
    private bool firstReservationStarted;
    private bool WorldHighlightBlocked =>
        !firstReservationStarted || BattleBossCinematicInputGate.IsBlocked || IsTutorialHighlightBlocked();
    private float idleBackHoverAlpha;
    private HUDSlot worldHud;
    private BattleTurnExecutor cachedTurnExecutor;
    private PlayerSkillReservationController cachedReservationController;
    private TutorialPartyTransitionPresenter cachedTutorialTransitionPresenter;
    private bool battlePresentationReferencesResolved;
    private int nextBattlePresentationReferenceRetryFrame;
    private const int BattlePresentationReferenceRetryFrames = 300;

    public CharacterRuntimeData RuntimeData { get; private set; }

    private readonly List<SkillMasterData> equippedSkills = new();
    public IReadOnlyList<SkillMasterData> EquippedSkills => equippedSkills;

    public string CharacterId => RuntimeData != null ? RuntimeData.CharacterId : null;

    public int CurrentGridIndex { get; private set; } = -1;


    private void Awake()
    {
        ResolveBattlePresentationReferences();
        SetTimelineHoverHighlight(false);
    }

    private void ResolveBattlePresentationReferences()
    {
        if (battlePresentationReferencesResolved &&
            !BattlePresentationReferenceRetryPolicy.ShouldRetry(
                Time.frameCount,
                nextBattlePresentationReferenceRetryFrame,
                cachedTurnExecutor != null,
                cachedReservationController != null,
                cachedTutorialTransitionPresenter != null))
        {
            return;
        }

        battlePresentationReferencesResolved = true;
        nextBattlePresentationReferenceRetryFrame =
            Time.frameCount + BattlePresentationReferenceRetryFrames;

        if (cachedTurnExecutor == null)
            cachedTurnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);
        if (cachedReservationController == null)
        {
            cachedReservationController =
                FindFirstObjectByType<PlayerSkillReservationController>(FindObjectsInactive.Include);
        }
        if (cachedTutorialTransitionPresenter == null)
        {
            cachedTutorialTransitionPresenter =
                FindFirstObjectByType<TutorialPartyTransitionPresenter>(FindObjectsInactive.Include);
        }
    }

    public void Initialize(CharacterRuntimeData runtimeData)
    {
        firstReservationStarted = false;
        RuntimeData = runtimeData;
        CharacterRuntimeStore.RepairMissingExclusiveSkills(RuntimeData);
        LoadEquippedSkills();

        SetTimelineHoverHighlight(false);
    }


    public HUDSlot WorldHUD => worldHud;

    public void BindWorldHUD(HUDSlot hud)
    {
        worldHud = hud;
        if (worldHud == null)
            return;

        worldHud.Bind(RuntimeData);
        Collider2D collider2D = GetComponent<Collider2D>();
        if (collider2D == null)
            collider2D = GetComponentInChildren<Collider2D>();
        worldHud.SetFollowTarget(transform, collider2D);
        worldHud.Hide();
    }

    public void ShowAndRefreshHUDFromTimeline()
    {
        if (worldHud == null)
            return;

        worldHud.Refresh();
        worldHud.SetCharacterTimelineHover(true);
    }

    public void HideHUDFromTimelineIfNotSelected()
    {
        worldHud?.SetCharacterTimelineHover(false);
    }

    public void SetGridIndex(int gridIndex)
    {
        if (RuntimeData != null && CurrentGridIndex >= 0 && gridIndex >= 0 && CurrentGridIndex != gridIndex)
            RuntimeData.RelicMovedThisTurn = true;
        CurrentGridIndex = gridIndex;
    }

    public void SetTimelineHoverHighlight(bool active)
    {
        if (WorldHighlightBlocked)
            active = false;

        if (IsBattleEnded())
            active = false;

        SetTimelineHoverHighlightAlpha(active);
    }


    public void SetSelectionScaleFeedback(bool selected)
    {
        if (IsBattleEnded())
            selected = false;

        if (RuntimeData != null && RuntimeData.IsDead)
        {
            selectionHighlightVisible = false;
            worldHud?.SetCharacterSelected(false);
            ApplyTimelineHoverHighlightAlpha();
            return;
        }

        selectionHighlightVisible = selected;
        worldHud?.SetCharacterSelected(selected);

        if (selected)
            PlaySelectionReadyAnimation();
        else
            PlaySelectionIdleAnimation();

        ApplyTimelineHoverHighlightAlpha();
    }

    private void LateUpdate()
    {
        ResolveBattlePresentationReferences();
        bool executionActive = cachedTurnExecutor != null && cachedTurnExecutor.IsExecuting;
        // Only gate initial entry. Later execution phases keep their existing selection feedback.
        if (!firstReservationStarted && cachedTurnExecutor != null && cachedTurnExecutor.CanAcceptPlayerInput &&
            !BattleSceneController.IsBattleRoomIntroPlaying && !BattleBossCinematicInputGate.IsBlocked)
            firstReservationStarted = true;

        bool tutorialBlocked = WorldHighlightBlocked;
        bool battleEnded = IsBattleEnded();

        // 전투 행동 실행 및 튜토리얼 제한 중에는 즉시 투명하게 고정합니다.
        // 평상시에는 마우스 오버 여부에 따라 서서히 밝아지거나 사라집니다.
        bool idleBackBlocked = executionActive || tutorialBlocked || battleEnded;
        // 선택 상태는 실행 중에도 우선하며, Idle_Back의 알파를 200으로 유지합니다.
        float idleBackTarget = !idleBackBlocked && timelineHoverHighlightVisible && !selectionHighlightVisible
            ? 100f / 255f
            : 0f;
        idleBackHoverAlpha = idleBackBlocked
            ? 0f
            : Mathf.MoveTowards(idleBackHoverAlpha, idleBackTarget,
                (100f / 255f) * Time.unscaledDeltaTime / Mathf.Max(0.01f, idleBackHoverFadeDuration));
        ApplyTimelineHoverHighlightAlpha(tutorialBlocked, battleEnded, executionActive);

        if (tutorialBlocked)
        {
            if (timelineHoverHighlightVisible)
            {
                SetTimelineHoverHighlight(false);
                SetLinkedHudHover(false);
                worldHud?.SetCharacterHover(false);
            }
            return;
        }

        if (battleEnded)
        {
            if (timelineHoverHighlightVisible || selectionHighlightVisible)
            {
                ForceTimelineHoverHighlightOff();
                PlaySelectionIdleAnimation();
                SetLinkedHudHover(false);
            }

            return;
        }

        if (IsMoveGridSelectionActive())
        {
            if (!selectionHighlightVisible && timelineHoverHighlightVisible)
            {
                SetTimelineHoverHighlight(false);
                SetLinkedHudHover(false);
                worldHud?.SetCharacterHover(false);
            }
            return;
        }

        BattleCharacterHighlightFrameState frameState = new(
            selectionHighlightVisible,
            timelineHoverHighlightVisible,
            tutorialBlocked || battleEnded,
            executionActive);
        if (frameState.ShouldSynchronizeSorting)
            SynchronizeTimelineHoverHighlightSorting();

        if (frameState.ShouldSynchronizeAnimator)
        {
            SyncTimelineHoverHighlightAnimation(
                tutorialBlocked,
                battleEnded,
                executionActive);
        }
    }

    private void OnDisable()
    {
        if (worldPointerHoveredCharacter == this)
            SetWorldPointerHover(null);
        SetTimelineHoverHighlight(false);
        worldHud?.SetCharacterTimelineHover(false);
        worldHud?.SetCharacterHover(false);
    }

    private void OnDestroy()
    {
        SetTimelineHoverHighlight(false);
    }

    private static BattleCharacter worldPointerHoveredCharacter;

    internal bool CanShowWorldPointerHover() =>
        !BattleTurnExecutor.IsWaitingForFirstTurn &&
        isActiveAndEnabled && RuntimeData != null && !RuntimeData.IsDead &&
        !TutorialGuideController.IsModalOpen && !BattleBossCinematicInputGate.IsBlocked &&
        !IsTutorialHighlightBlocked() && !IsMoveGridSelectionActive() && !IsMoveGridClickFrame &&
        !IsBattleEnded() && !UIPanelButton.IsMenuPanelOpen;

    private void OnMouseEnter()
    {
        if (!GamepadNavigationRouter.UsingGamepad && CanShowWorldPointerHover() && !IsPointerOverUI())
            SetWorldPointerHover(this);
    }

    private void OnMouseOver()
    {
        if (!GamepadNavigationRouter.UsingGamepad && worldPointerHoveredCharacter != this)
            OnMouseEnter();
    }

    private void OnMouseExit()
    {
        if (!GamepadNavigationRouter.UsingGamepad && worldPointerHoveredCharacter == this)
            SetWorldPointerHover(null);
    }

    internal static void SetWorldPointerHover(BattleCharacter target)
    {
        if (worldPointerHoveredCharacter == target)
            return;

        BattleCharacter previous = worldPointerHoveredCharacter;
        worldPointerHoveredCharacter = target;
        if (previous != null) previous.ApplyWorldPointerHover(false);
        if (target != null) target.ApplyWorldPointerHover(true);
    }

    private void ApplyWorldPointerHover(bool active)
    {
        SetTimelineHoverHighlight(active);
        SetLinkedHudHover(active);
        worldHud?.SetCharacterHover(active);
    }

    /// <summary>
    /// HUD ȣ���� �����Ǿ� ĳ���� ���̶���Ʈ�� �����մϴ�.
    /// �ݴ��� HUD�� �ٽ� �������� �ʾ� ȣ�� ȣ���� ��ȯ���� �ʽ��ϴ�.
    /// </summary>
    public void SetLinkedHudHoverHighlight(bool active)
    {
        if (BattleBossCinematicInputGate.IsBlocked) active = false;
        if (selectionHighlightVisible)
            active = false;

        SetTimelineHoverHighlight(active);
    }

    private void SetLinkedHudHover(bool active)
    {
        if (RuntimeData == null || string.IsNullOrWhiteSpace(RuntimeData.CharacterId))
            return;

        PlayerHUDSlot[] hudSlots = FindObjectsByType<PlayerHUDSlot>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < hudSlots.Length; i++)
        {
            PlayerHUDSlot hudSlot = hudSlots[i];

            if (hudSlot == null || hudSlot.BoundRuntime == null)
                continue;

            if (hudSlot.BoundRuntime.CharacterId != RuntimeData.CharacterId)
                continue;

            hudSlot.SetLinkedCharacterHover(active);
        }
    }

    private int lastFinalTutorialClickFrame = -1;

    // Uses the normal character selection action after validating the world target.
    // Only Tutorial_03 step 10 may call this entry point.
    public void TryHandleFinalTutorialWorldClick()
    {
        if (lastFinalTutorialClickFrame == Time.frameCount) return;
        if (RuntimeData == null || RuntimeData.IsDead ||
            !TutorialBattleSequence.CanClickFinalTutorialWorldCharacter(RuntimeData.CharacterId)) return;
        // This tutorial deliberately requests a world character selection while
        // its normal battle input gate may still be closed for presentation.
        // Only the exact character authorized by Tutorial_03 step 10 bypasses it.
        if (IsBattleEnded() || IsBattleExecutionActive() || UIPanelButton.IsMenuPanelOpen ||
            IsMoveGridClickFrame || IsMoveGridSelectionActive())
        {
            Debug.LogWarning($"[T03CLICK] Step10 blocked by character state: ended={IsBattleEnded()} executing={IsBattleExecutionActive()} menu={UIPanelButton.IsMenuPanelOpen} moveFrame={IsMoveGridClickFrame} moveSelection={IsMoveGridSelectionActive()}", this);
            return;
        }

        BattleRoomLoader roomLoader = FindFirstObjectByType<BattleRoomLoader>(FindObjectsInactive.Include);
        if (roomLoader == null)
        {
            Debug.LogWarning("[T03CLICK] Step10 BattleRoomLoader not found", this);
            return;
        }
        lastFinalTutorialClickFrame = Time.frameCount;
        roomLoader.OnPlayerWorldCharacterClicked(RuntimeData);
        // The tutorial advances only if selection truly reached the timeline.
        BattleTimelineController timeline = FindFirstObjectByType<BattleTimelineController>(FindObjectsInactive.Include);
        bool selected = timeline != null && timeline.SelectedCharacter != null &&
            string.Equals(timeline.SelectedCharacter.CharacterId, RuntimeData.CharacterId, System.StringComparison.Ordinal);
        RelicTrace.Log($"[T03CLICK] Step10 selection result: selected={selected} timeline={timeline?.SelectedCharacter?.CharacterId ?? "null"} target={RuntimeData.CharacterId}", this);
        if (selected)
            TutorialBattleSequence.NotifyFinalTutorialWorldCharacterClicked(RuntimeData.CharacterId);
    }

    private void OnMouseDown()
    {
        if (TutorialGuideController.IsModalOpen || BattleBossCinematicInputGate.IsBlocked) return;
        if (!BattleWorldClickGate.CanProcessWorldClick()) return;
        // In Tutorial_03 order 9 only a direct world click on Kaya is allowed.
        if (TutorialFocusGuideRunner.IsTutorial03WorldSelectStep &&
            (RuntimeData == null || !TutorialBattleSequence.CanClickFinalTutorialWorldCharacter(RuntimeData.CharacterId)))
            return;
        if (RuntimeData != null && TutorialBattleSequence.CanClickFinalTutorialWorldCharacter(RuntimeData.CharacterId))
        {
            TryHandleFinalTutorialWorldClick();
            return;
        }
        // 튜토리얼 안내 및 전투방 진입 연출 중에는 캐릭터 선택만 차단합니다.
        if ((TutorialBattleSequence.IsPresentationRunning &&
             !TutorialBattleSequence.CanClickTutorialPlayer()) ||
            BattleSceneController.IsBattleRoomIntroPlaying ||
            BattleFirstTutorialController.IsInputRestricted ||
            IsTutorialEntryMovementPlaying())
            return;

        if (IsBattleEnded())
            return;

        // �� ���� �߿��� ĳ���͸� ȣ���ؼ� HUD/������ Ȯ���� �� �ְ�,
        // Ŭ�� �������� ī�޶� ��Ŀ���� �߻����� �ʵ��� �����ϴ�.
        if (IsBattleExecutionActive() || !CanAcceptCharacterSelectionInput())
            return;

        if (UIPanelButton.IsMenuPanelOpen)
            return;

        if (RuntimeData == null)
            return;

        // 이동 목적지 그리드를 선택하는 동안 월드 캐릭터 클릭은 무시합니다.
        // 같은 클릭이 그리드 이동 예약과 캐릭터 변경을 동시에 실행하지 않도록 합니다.
        PlayerSkillReservationController reservationController =
            FindFirstObjectByType<PlayerSkillReservationController>(FindObjectsInactive.Include);
        if (IsMoveGridClickFrame ||
            (reservationController != null && reservationController.IsMoveSkillSelectionActive()))
            return;

        if (RuntimeData.IsDead)
            return;

        if (!SteamBattleStateSynchronizer.CanLocalPlayerControlCharacter(RuntimeData.CharacterId))
        {
            BattleWarningUI.ShowMessage("�ٸ� �÷��̾��� ĳ�����Դϴ�.");
            return;
        }

        if (IsPointerOverUI())
            return;

        BattleRoomLoader roomLoader = FindFirstObjectByType<BattleRoomLoader>(FindObjectsInactive.Include);

        if (roomLoader == null)
        {
            Debug.LogWarning("[BattleCharacter] BattleRoomLoader�� �����ϴ�.");
            return;
        }

        roomLoader.OnPlayerWorldCharacterClicked(RuntimeData);
        TutorialBattleSequence.NotifyFinalTutorialWorldCharacterClicked(RuntimeData.CharacterId);
    }

    private static bool IsBattleEnded()
    {
        return BattleResultChecker.Instance != null && BattleResultChecker.Instance.BattleEnded;
    }

    private bool IsBattleExecutionActive()
    {
        ResolveBattlePresentationReferences();
        return cachedTurnExecutor != null && cachedTurnExecutor.IsExecuting;
    }

    // 행동 실행 및 턴 전환 시 클릭으로 선택 상태나 카메라 연출이 변경되지 않도록 합니다.
    private bool CanAcceptCharacterSelectionInput()
    {
        ResolveBattlePresentationReferences();
        return cachedTurnExecutor != null && cachedTurnExecutor.CanAcceptPlayerInput;
    }

    private bool IsPointerOverUI()
    {
        if (EventSystem.current == null)
            return false;

        if (EventSystem.current.IsPointerOverGameObject())
            return true;

        if (Input.touchCount > 0)
            return EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId);

        return false;
    }

    private void LoadEquippedSkills()
    {
        equippedSkills.Clear();

        if (RuntimeData == null)
            return;

        AddSkill(RuntimeData.MoveSkillId);

        if (RuntimeData.EquippedSkillIds == null ||
            RuntimeData.EquippedSkillIds.Length != 4)
        {
            RuntimeData.EquippedSkillIds = new string[4]
            {
                RuntimeData.UniqueSkillId,
                RuntimeData.AbilitySkillId,
                "",
                ""
            };
        }

        for (int i = 0; i < RuntimeData.EquippedSkillIds.Length; i++)
        {
            AddSkill(RuntimeData.EquippedSkillIds[i]);
        }
    }

    private void AddSkill(string skillId)
    {
        if (string.IsNullOrWhiteSpace(skillId))
            return;

        if (DataManager.Instance == null)
            return;

        for (int i = 0; i < equippedSkills.Count; i++)
        {
            if (equippedSkills[i] != null && equippedSkills[i].SkillId == skillId)
                return;
        }

        SkillMasterData skillData = DataManager.Instance.SkillDatabase.Get(skillId);

        if (skillData == null)
        {
            Debug.LogWarning($"[BattleCharacter] SkillData ����: {skillId}");
            return;
        }

        equippedSkills.Add(skillData);
    }

    private void SetTimelineHoverHighlightAlpha(bool active)
    {
        if (IsTimelineHoverHighlightBlockedByDeath())
        {
            ForceTimelineHoverHighlightOff();
            return;
        }

        timelineHoverHighlightVisible = active;

        if (timelineHoverHighlightObject == null)
            return;

        if (!timelineHoverHighlightObject.activeSelf)
            timelineHoverHighlightObject.SetActive(true);

        SyncTimelineHoverHighlightAnimation();
        ApplyTimelineHoverHighlightAlpha();
    }

    private void SyncTimelineHoverHighlightAnimation(
        bool? tutorialBlockedOverride = null,
        bool? battleEndedOverride = null,
        bool? executionActiveOverride = null)
    {
        if (IsTimelineHoverHighlightBlockedByDeath())
        {
            ForceTimelineHoverHighlightOff();
            return;
        }

        if (timelineHoverHighlightObject == null)
            return;

        if (!timelineHoverHighlightObject.activeSelf)
            timelineHoverHighlightObject.SetActive(true);

        CacheTimelineHoverHighlightRenderers();
        CacheTimelineHoverHighlightSourceRenderer();
        CacheTimelineHoverHighlightSourceAnimator();
        CacheTimelineHoverHighlightIdleBackAnimator();
        CacheTimelineHoverHighlightForegroundRenderers();
        CacheTimelineHoverHighlightIdleBackRenderers();
        CacheTimelineHoverHighlightShadowRenderers();
        SyncTimelineHoverHighlightSorting();

        if (!CanReadTimelineAnimatorState(timelineHoverHighlightSourceAnimator) ||
            !CanReadTimelineAnimatorState(timelineHoverHighlightIdleBackAnimator))
        {
            ApplyTimelineHoverHighlightAlpha(
                tutorialBlockedOverride,
                battleEndedOverride,
                executionActiveOverride);
            return;
        }

        AnimatorStateInfo sourceState = timelineHoverHighlightSourceAnimator.GetCurrentAnimatorStateInfo(0);
        int idleBackStateHash = GetTimelineHoverHighlightIdleBackStateHash();

        if (sourceState.shortNameHash == 0 || idleBackStateHash == 0)
        {
            ApplyTimelineHoverHighlightAlpha(
                tutorialBlockedOverride,
                battleEndedOverride,
                executionActiveOverride);
            return;
        }

        float normalizedTime = sourceState.normalizedTime % 1f;
        if (normalizedTime < 0f)
            normalizedTime += 1f;

        PauseTimelineHoverHighlightIdleBackAnimator();
        timelineHoverHighlightIdleBackAnimator.Play(idleBackStateHash, 0, normalizedTime);
        timelineHoverHighlightIdleBackAnimator.Update(0f);
        ApplyTimelineHoverHighlightAlpha(
            tutorialBlockedOverride,
            battleEndedOverride,
            executionActiveOverride);
    }

    private void ApplyTimelineHoverHighlightAlpha(
        bool? tutorialBlockedOverride = null,
        bool? battleEndedOverride = null,
        bool? executionActiveOverride = null)
    {
        if (timelineHoverHighlightRenderers == null)
            return;

        bool tutorialBlocked = tutorialBlockedOverride ?? WorldHighlightBlocked;
        bool battleEnded = battleEndedOverride ?? IsBattleEnded();
        bool executionActive = executionActiveOverride ?? IsBattleExecutionActive();

        for (int i = 0; i < timelineHoverHighlightRenderers.Length; i++)
        {
            SpriteRenderer spriteRenderer = timelineHoverHighlightRenderers[i];

            if (spriteRenderer == null)
                continue;

            bool shouldShow = (selectionHighlightVisible || timelineHoverHighlightVisible) &&
                              !tutorialBlocked;
            Color color = selectionHighlightVisible
                ? CharacterSelectedHighlightColor
                : CharacterHoverHighlightColor;
            color.a = shouldShow ? timelineHoverHighlightOriginalAlphas[i] : 0f;
            // Hover: HighlightSprite는 원래 알파(255)를 유지하고,
            // Idle_Back만 최대 100/255로 표시합니다.
            if (IsTimelineHoverHighlightIdleBackRenderer(spriteRenderer))
            {
                // 선택 상태의 파란색 Idle_Back은 실행 여부와 상관없이 알파 200을 유지합니다.
                // 튜토리얼 제한 및 전투 종료 시에는 숨깁니다.
                if (tutorialBlocked || battleEnded)
                    color.a = 0f;
                else if (selectionHighlightVisible)
                    color.a = 200f / 255f;
                else if (executionActive)
                    color.a = 0f;
                else
                    color.a = Mathf.Min(timelineHoverHighlightOriginalAlphas[i], idleBackHoverAlpha);
            }
            if (spriteRenderer.color != color)
                spriteRenderer.color = color;
        }
    }

    private bool IsTimelineHoverHighlightBlockedByDeath()
    {
        return RuntimeData != null && RuntimeData.IsDead;
    }

    private bool IsTimelineHoverHighlightIdleBackRenderer(SpriteRenderer renderer)
    {
        return timelineHoverHighlightIdleBackRenderers != null &&
               System.Array.IndexOf(timelineHoverHighlightIdleBackRenderers, renderer) >= 0;
    }

    private void ForceTimelineHoverHighlightOff()
    {
        timelineHoverHighlightVisible = false;
        selectionHighlightVisible = false;
        idleBackHoverAlpha = 0f;

        if (timelineHoverHighlightObject == null)
            return;

        CacheTimelineHoverHighlightRenderers();
        ApplyTimelineHoverHighlightAlpha();

        if (timelineHoverHighlightObject.activeSelf)
            timelineHoverHighlightObject.SetActive(false);
    }

    private void CacheTimelineHoverHighlightRenderers()
    {
        if (timelineHoverHighlightRenderers != null)
            return;

        List<SpriteRenderer> renderers = new(
            timelineHoverHighlightObject.GetComponentsInChildren<SpriteRenderer>(true));

        // 새 구조(SpriteRoot/Idle_Back)에서는 Idle_Back이 하이라이트 오브젝트 밖에 있으므로 따로 추가합니다.
        CacheTimelineHoverHighlightIdleBackRenderers();
        if (timelineHoverHighlightIdleBackRenderers != null)
        {
            for (int i = 0; i < timelineHoverHighlightIdleBackRenderers.Length; i++)
            {
                SpriteRenderer idleBackRenderer = timelineHoverHighlightIdleBackRenderers[i];

                if (idleBackRenderer != null && !renderers.Contains(idleBackRenderer))
                    renderers.Add(idleBackRenderer);
            }
        }

        timelineHoverHighlightRenderers = renderers.ToArray();
        timelineHoverHighlightOriginalAlphas = new float[timelineHoverHighlightRenderers.Length];

        for (int i = 0; i < timelineHoverHighlightRenderers.Length; i++)
        {
            timelineHoverHighlightOriginalAlphas[i] =
                timelineHoverHighlightRenderers[i] != null
                    ? timelineHoverHighlightRenderers[i].color.a
                    : 1f;
        }
    }

    private void PauseTimelineHoverHighlightIdleBackAnimator()
    {
        if (timelineHoverHighlightIdleBackAnimator == null)
            return;

        if (!timelineHoverHighlightIdleBackAnimator.enabled)
            timelineHoverHighlightIdleBackAnimator.enabled = true;

        timelineHoverHighlightIdleBackAnimator.speed = 0f;
    }

    private void SyncTimelineHoverHighlightSorting()
    {
        if (timelineHoverHighlightSourceRenderer == null)
            return;

        int sortingLayerId = timelineHoverHighlightSourceRenderer.sortingLayerID;
        int sourceSortingOrder = GetTimelineHoverHighlightSourceSortingOrder();
        BattleUnitHighlightSortingOrders orders =
            BattleUnitHighlightSortingPolicy.Resolve(sourceSortingOrder);

        ApplyTimelineHoverHighlightSorting(
            timelineHoverHighlightForegroundRenderers,
            sortingLayerId,
            orders.Highlight);

        ApplyTimelineHoverHighlightSorting(
            timelineHoverHighlightIdleBackRenderers,
            sortingLayerId,
            orders.Highlight);

        ApplyTimelineHoverHighlightSorting(
            timelineHoverHighlightShadowRenderers,
            sortingLayerId,
            orders.Shadow);
    }

    private void SynchronizeTimelineHoverHighlightSorting()
    {
        if (timelineHoverHighlightObject == null)
            return;

        CacheTimelineHoverHighlightSourceRenderer();
        CacheTimelineHoverHighlightForegroundRenderers();
        CacheTimelineHoverHighlightIdleBackRenderers();
        CacheTimelineHoverHighlightShadowRenderers();
        SyncTimelineHoverHighlightSorting();
    }

    private static void ApplyTimelineHoverHighlightSorting(
        SpriteRenderer[] renderers,
        int sortingLayerId,
        int sortingOrder)
    {
        if (renderers == null)
            return;

        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer renderer = renderers[i];

            if (renderer == null)
                continue;

            renderer.sortingLayerID = sortingLayerId;
            renderer.sortingOrder = sortingOrder;
        }
    }

    private int GetTimelineHoverHighlightSourceSortingOrder()
    {
        YSortSprite ySortSprite = timelineHoverHighlightSourceRenderer.GetComponent<YSortSprite>();

        if (ySortSprite != null)
            return ySortSprite.CalculateCurrentSortingOrder();

        return timelineHoverHighlightSourceRenderer.sortingOrder;
    }

    private void CacheTimelineHoverHighlightSourceRenderer()
    {
        if (timelineHoverHighlightSourceRenderer != null)
            return;

        Transform spriteRoot = transform.Find("SpriteRoot");

        if (spriteRoot != null)
            timelineHoverHighlightSourceRenderer = spriteRoot.GetComponentInChildren<SpriteRenderer>(true);

        if (timelineHoverHighlightSourceRenderer != null)
            return;

        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);

        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer renderer = renderers[i];

            if (renderer == null)
                continue;

            if (IsTimelineHoverHighlightChild(renderer.transform))
                continue;

            timelineHoverHighlightSourceRenderer = renderer;
            return;
        }
    }

    private void CacheTimelineHoverHighlightSourceAnimator()
    {
        if (timelineHoverHighlightSourceAnimator != null)
            return;

        Transform spriteRoot = transform.Find("SpriteRoot");

        if (spriteRoot != null)
            timelineHoverHighlightSourceAnimator = spriteRoot.GetComponentInChildren<Animator>(true);

        if (timelineHoverHighlightSourceAnimator != null)
            return;

        Animator[] animators = GetComponentsInChildren<Animator>(true);

        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];

            if (animator == null)
                continue;

            if (IsTimelineHoverHighlightChild(animator.transform))
                continue;

            timelineHoverHighlightSourceAnimator = animator;
            return;
        }
    }

    private void PlaySelectionReadyAnimation()
    {
        if (!playBattleReadyAnimationOnSelect)
            return;

        CacheSelectionReadyAnimator();

        if (selectionReadyAnimator == null ||
            selectionReadyAnimator.runtimeAnimatorController == null)
        {
            return;
        }

        int stateHash = Animator.StringToHash(SelectionReadyAnimationStateName);

        if (!selectionReadyAnimator.HasState(0, stateHash))
            return;

        if (!selectionReadyAnimator.enabled)
            selectionReadyAnimator.enabled = true;

        selectionReadyAnimator.speed = 1f;
        selectionReadyAnimator.Play(stateHash, 0, 0f);
        selectionReadyAnimator.Update(0f);
    }

    private void PlaySelectionIdleAnimation()
    {
        if (selectionReadyAnimator == null ||
            selectionReadyAnimator.runtimeAnimatorController == null)
        {
            return;
        }

        int stateHash = Animator.StringToHash(SelectionIdleAnimationStateName);

        if (!selectionReadyAnimator.HasState(0, stateHash))
            return;

        if (!selectionReadyAnimator.enabled)
            selectionReadyAnimator.enabled = true;

        selectionReadyAnimator.speed = 1f;
        selectionReadyAnimator.Play(stateHash, 0, 0f);
        selectionReadyAnimator.Update(0f);
    }

    private void CacheSelectionReadyAnimator()
    {
        if (selectionReadyAnimator != null)
            return;

        selectionReadyAnimator = FindSelectionReadyAnimator(transform);
    }

    public static Animator FindSelectionReadyAnimator(Transform characterRoot)
    {
        if (characterRoot == null)
            return null;

        Transform spriteRoot = characterRoot.Find("SpriteRoot");

        if (spriteRoot != null)
            return spriteRoot.GetComponentInChildren<Animator>(true);

        return null;
    }

    private void CacheTimelineHoverHighlightIdleBackAnimator()
    {
        if (timelineHoverHighlightIdleBackAnimator != null)
            return;

        Transform idleBack = FindTimelineHoverHighlightIdleBackTransform();

        if (idleBack == null)
            return;

        timelineHoverHighlightIdleBackAnimator = idleBack.GetComponent<Animator>();

        if (timelineHoverHighlightIdleBackAnimator == null)
            timelineHoverHighlightIdleBackAnimator = idleBack.GetComponentInChildren<Animator>(true);
    }

    private void CacheTimelineHoverHighlightForegroundRenderers()
    {
        if (timelineHoverHighlightForegroundRenderers != null)
            return;

        Transform idleBack = FindTimelineHoverHighlightIdleBackTransform();
        List<SpriteRenderer> foregroundRenderers = new();
        SpriteRenderer[] renderers = timelineHoverHighlightObject.GetComponentsInChildren<SpriteRenderer>(true);

        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer renderer = renderers[i];

            if (renderer == null)
                continue;

            if (idleBack != null && IsTransformChildOf(renderer.transform, idleBack))
                continue;

            foregroundRenderers.Add(renderer);
        }

        timelineHoverHighlightForegroundRenderers = foregroundRenderers.ToArray();
    }

    private void CacheTimelineHoverHighlightIdleBackRenderers()
    {
        if (timelineHoverHighlightIdleBackRenderers != null)
            return;

        Transform idleBack = FindTimelineHoverHighlightIdleBackTransform();

        if (idleBack == null)
            return;

        timelineHoverHighlightIdleBackRenderers = idleBack.GetComponentsInChildren<SpriteRenderer>(true);
    }

    private void CacheTimelineHoverHighlightShadowRenderers()
    {
        if (timelineHoverHighlightShadowRenderers != null)
            return;

        Transform shadow = transform.Find(TimelineHoverHighlightShadowName);

        if (shadow == null)
            shadow = FindChildRecursiveExcludingTimelineHoverHighlight(
                transform,
                TimelineHoverHighlightShadowName);

        timelineHoverHighlightShadowRenderers =
            shadow != null
                ? FilterShadowRenderers(shadow.GetComponentsInChildren<SpriteRenderer>(true))
                : System.Array.Empty<SpriteRenderer>();
    }

    // Shadow 하위에 들어간 HighlightSprite / Idle_Back은 그림자 정렬 대상에서 제외합니다.
    private SpriteRenderer[] FilterShadowRenderers(SpriteRenderer[] renderers)
    {
        List<SpriteRenderer> result = new();
        Transform idleBack = FindTimelineHoverHighlightIdleBackTransform();

        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer renderer = renderers[i];

            if (renderer == null)
                continue;

            if (IsTimelineHoverHighlightChild(renderer.transform))
                continue;

            if (idleBack != null && IsTransformChildOf(renderer.transform, idleBack))
                continue;

            result.Add(renderer);
        }

        return result.ToArray();
    }

    private static bool CanReadTimelineAnimatorState(Animator animator)
    {
        return animator != null &&
               animator.isActiveAndEnabled &&
               animator.runtimeAnimatorController != null &&
               animator.layerCount > 0 &&
               animator.isInitialized;
    }

    private int GetTimelineHoverHighlightIdleBackStateHash()
    {
        if (!CanReadTimelineAnimatorState(timelineHoverHighlightIdleBackAnimator))
            return 0;

        AnimatorStateInfo currentState =
            timelineHoverHighlightIdleBackAnimator.GetCurrentAnimatorStateInfo(0);

        if (currentState.shortNameHash != 0)
            return currentState.shortNameHash;

        return Animator.StringToHash(TimelineHoverHighlightIdleBackName);
    }

    private Transform FindTimelineHoverHighlightIdleBackTransform()
    {
        if (idleBackObject != null)
            return idleBackObject.transform;

        // 예전 구조: HighlightSprite/Idle_Back
        Transform idleBack = timelineHoverHighlightObject != null
            ? FindChildRecursive(timelineHoverHighlightObject.transform, TimelineHoverHighlightIdleBackName)
            : null;
        if (idleBack != null)
            return idleBack;

        // 새 구조: SpriteRoot/Idle_Back
        idleBack = FindChildRecursive(transform.Find("SpriteRoot"), TimelineHoverHighlightIdleBackName);
        if (idleBack != null)
            return idleBack;

        return FindChildRecursive(transform, TimelineHoverHighlightIdleBackName);
    }

    private static Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);

            if (string.Equals(child.name, childName, System.StringComparison.OrdinalIgnoreCase))
                return child;

            Transform nested = FindChildRecursive(child, childName);
            if (nested != null)
                return nested;
        }

        return null;
    }

    private Transform FindChildRecursiveExcludingTimelineHoverHighlight(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);

            if (IsTimelineHoverHighlightChild(child))
                continue;

            if (string.Equals(child.name, childName, System.StringComparison.OrdinalIgnoreCase))
                return child;

            Transform nested = FindChildRecursiveExcludingTimelineHoverHighlight(child, childName);
            if (nested != null)
                return nested;
        }

        return null;
    }

    private static bool IsTransformChildOf(Transform target, Transform root)
    {
        if (target == null || root == null)
            return false;

        Transform current = target;

        while (current != null)
        {
            if (current == root)
                return true;

            current = current.parent;
        }

        return false;
    }

    private bool IsTimelineHoverHighlightChild(Transform target)
    {
        if (target == null || timelineHoverHighlightObject == null)
            return false;

        Transform current = target;

        while (current != null)
        {
            if (current.gameObject == timelineHoverHighlightObject)
                return true;

            current = current.parent;
        }

        return false;
    }
}
