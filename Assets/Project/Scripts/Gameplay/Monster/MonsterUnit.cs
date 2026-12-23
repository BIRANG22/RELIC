using Relic.Gameplay.Battle;
using System;
using Relic.Gameplay.Data;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;

namespace Relic.Gameplay.Monster
{
    public class MonsterUnit : MonoBehaviour
    {
        [Header("Click Collider")]
        [SerializeField] private bool autoAddClickCollider2D = true;
        [SerializeField] private Vector2 fallbackColliderSize = new Vector2(1f, 1f);
        [Header("Timeline Hover Highlight")]
        [SerializeField] private GameObject timelineHoverHighlightObject;
        private SpriteRenderer timelineHoverHighlightSourceRenderer;
        private SpriteRenderer[] timelineHoverHighlightRenderers;
        private YSortSprite timelineHoverHighlightSourceSorter;

        [Header("Mouse Hover Attack Range")]
        [SerializeField] private bool showAttackRangeOnHover = true;
        [Tooltip("켜면 마우스 호버(월드/타임라인 아이콘)만으로도 공격범위를 보여 줍니다. 끄면 클릭 선택했을 때만 보여 줍니다.")]
        [SerializeField] private bool showAttackRangeOnPointerHover = false;

        [Header("Reservation Visual")]
        [SerializeField] private bool dimMonsterDuringMoveTargetSelection = true;
        [SerializeField, Range(0f, 1f)] private float reservationAlpha = 0.45f;
        [SerializeField] private bool disableInteractionDuringReservationVisual = true;

        [Header("Status Hover Tooltip")]
        [FormerlySerializedAs("showStatusTooltipOnClick")]
        [SerializeField] private bool showStatusTooltipOnHover = true;
        [SerializeField] private UnitStatusEffectTooltipUI statusTooltipUI;

        [Header("Effect HUD")]
        [SerializeField, Min(0f)] private float effectHudVisibleDuration = 1.5f;

        private bool isStatusTooltipHovering;

        public MonsterRuntimeData RuntimeData { get; private set; }

        private MonsterAIBase ai;
        internal bool UsesCinderAi => ai is CinderAI;
        private bool aiEnabled = true;
        private HUDSlot hud;
        private Collider2D clickCollider2D;
        private Coroutine temporaryHUDRoutine;
        private bool isTemporaryHUDVisible;
        private MaterialPropertyBlock reservationPropertyBlock;
        private bool reservationVisualActive;
        private readonly Dictionary<SpriteRenderer, float> originalSpriteRendererAlphas = new();
        private RangePreview hoverRangePreview;
        private GridManager hoverGridManager;
        private PlayerSkillReservationController reservationController;
        private bool isAttackRangePreviewVisible;

        private static readonly List<RaycastHit2D> pointerHits = new();
        private static MonsterUnit worldPointerHoveredMonster;
        private static MonsterUnit selectedMonster;
        private static MonsterUnit infoSelectedMonster;
        private static int selectedMonsterClickFrame = -1000;

        public static event Action<MonsterUnit> MonsterInfoSelectionChanged;
        public static MonsterUnit CurrentInfoSelectedMonster => infoSelectedMonster;

        private readonly List<int> occupiedGridIndices = new();
        public IReadOnlyList<int> OccupiedGridIndices => occupiedGridIndices;

        public bool IsSelected => selectedMonster == this;

        public int MainGridIndex
        {
            get
            {
                if (occupiedGridIndices.Count <= 0)
                    return -1;

                return occupiedGridIndices[0];
            }
        }

        public void Initialize(MonsterRuntimeData runtimeData)
        {
            RuntimeData = runtimeData;

            if (RuntimeData != null)
            {
                bool hasNewDiscovery = RecordDiscoveryService.RegisterMonster(DataManager.Instance, RuntimeData.MonsterId);
                SaveSystem.Instance?.SaveMonsterDiscoveries(hasNewDiscovery);
                ai = MonsterAIFactory.Create(RuntimeData.MonsterId);
            }

            EnsureClickCollider2D();

            RefreshRuntimeDisplayName();
        }


        public void RefreshRuntimeDisplayName()
        {
            if (RuntimeData == null)
                return;

            string displayName = RuntimeData.GetDisplayName();
            if (string.IsNullOrWhiteSpace(displayName))
                displayName = RuntimeData.MonsterId;

            gameObject.name = $"{displayName}_{RuntimeData.RuntimeId}";

            if (hud != null)
                hud.Bind(RuntimeData);
        }

        public MonsterAIPlan CreateAIPlan(
            BattleContext context,
            GridManager gridManager)
        {
            if (!aiEnabled)
                return new MonsterAIPlan();

            if (ai == null)
            {
                Debug.LogWarning($"[MonsterUnit] AI 없음: {RuntimeData?.MonsterId}");
                return new MonsterAIPlan();
            }

            return ai.CreatePlan(this, context, gridManager);
        }

        public void SetAIEnabled(bool enabled)
        {
            aiEnabled = enabled;
        }

        public string SelectSkill(BattleContext context)
        {
            if (ai == null)
            {
                Debug.LogWarning($"[MonsterUnit] AI 없음: {RuntimeData?.MonsterId}");
                return null;
            }

            return ai.SelectSkill(RuntimeData, context);
        }

        public void DestroyHUD()
        {
            if (hud != null)
            {
                hud.ForceHideImmediately();
                Destroy(hud.gameObject);
                hud = null;
            }
        }

        public Vector2Int SelectMoveOffset(
            BattleContext context,
            GridManager gridManager,
            int moveAmount)
        {
            if (ai == null)
                return Vector2Int.left * moveAmount;

            return ai.SelectMoveOffset(this, context, gridManager, moveAmount);
        }

        public void SetTimelineHoverHighlight(bool active)
        {
            if (timelineHoverHighlightObject != null)
            {
                timelineHoverHighlightObject.SetActive(active);
                if (active)
                    SynchronizeTimelineHoverHighlightSorting();
            }
        }

        private void LateUpdate()
        {
            if (timelineHoverHighlightObject != null &&
                timelineHoverHighlightObject.activeSelf)
            {
                SynchronizeTimelineHoverHighlightSorting();
            }
        }

        private void SynchronizeTimelineHoverHighlightSorting()
        {
            CacheTimelineHoverHighlightSortingReferences();
            if (timelineHoverHighlightSourceRenderer == null ||
                timelineHoverHighlightRenderers == null)
            {
                return;
            }

            int unitOrder = timelineHoverHighlightSourceSorter != null
                ? timelineHoverHighlightSourceSorter.CalculateCurrentSortingOrder()
                : timelineHoverHighlightSourceRenderer.sortingOrder;
            BattleUnitHighlightSortingOrders orders =
                BattleUnitHighlightSortingPolicy.Resolve(unitOrder);

            for (int i = 0; i < timelineHoverHighlightRenderers.Length; i++)
            {
                SpriteRenderer renderer = timelineHoverHighlightRenderers[i];
                if (renderer == null)
                    continue;

                renderer.sortingLayerID = timelineHoverHighlightSourceRenderer.sortingLayerID;
                renderer.sortingOrder = orders.Highlight;
            }
        }

        private void CacheTimelineHoverHighlightSortingReferences()
        {
            if (timelineHoverHighlightSourceRenderer == null)
            {
                Transform spriteRoot = transform.Find("SpriteRoot");
                if (spriteRoot != null)
                {
                    timelineHoverHighlightSourceRenderer =
                        spriteRoot.GetComponentInChildren<SpriteRenderer>(true);
                }

                if (timelineHoverHighlightSourceRenderer == null)
                {
                    YSortSprite[] sorters = GetComponentsInChildren<YSortSprite>(true);
                    for (int i = 0; i < sorters.Length; i++)
                    {
                        YSortSprite sorter = sorters[i];
                        if (sorter == null ||
                            sorter.transform.IsChildOf(timelineHoverHighlightObject.transform))
                        {
                            continue;
                        }

                        SpriteRenderer renderer = sorter.GetComponent<SpriteRenderer>();
                        if (renderer == null)
                            continue;

                        timelineHoverHighlightSourceRenderer = renderer;
                        timelineHoverHighlightSourceSorter = sorter;
                        break;
                    }
                }
            }

            if (timelineHoverHighlightSourceRenderer != null &&
                timelineHoverHighlightSourceSorter == null)
            {
                timelineHoverHighlightSourceSorter =
                    timelineHoverHighlightSourceRenderer.GetComponent<YSortSprite>();
            }

            if (timelineHoverHighlightRenderers == null &&
                timelineHoverHighlightObject != null)
            {
                timelineHoverHighlightRenderers =
                    timelineHoverHighlightObject.GetComponentsInChildren<SpriteRenderer>(true);
            }
        }

        public void SetOccupiedCells(List<int> cells)
        {
            occupiedGridIndices.Clear();

            if (cells == null)
                return;

            for (int i = 0; i < cells.Count; i++)
            {
                if (!occupiedGridIndices.Contains(cells[i]))
                    occupiedGridIndices.Add(cells[i]);
            }
        }

        public bool ContainsGridIndex(int gridIndex)
        {
            return occupiedGridIndices.Contains(gridIndex);
        }

        public void MoveOccupiedCells(Vector2Int moveOffset, GridManager gridManager)
        {
            if (gridManager == null || moveOffset == Vector2Int.zero)
                return;

            // 모든 점유 칸이 유효한 경우에만 이동을 확정합니다.
            // 맵 밖 좌표를 인덱스로 변환하면 공격 판정과 화면 위치가 어긋날 수 있습니다.
            List<int> nextIndices = new List<int>(occupiedGridIndices.Count);
            for (int i = 0; i < occupiedGridIndices.Count; i++)
            {
                int currentIndex = occupiedGridIndices[i];
                if (gridManager.GetCellByIndex(currentIndex) == null)
                    return;

                Vector2Int nextCoord = gridManager.IndexToCoord(currentIndex) + moveOffset;
                if (!gridManager.IsValidCoord(nextCoord))
                    return;

                int nextIndex = gridManager.CoordToIndex(nextCoord);
                if (gridManager.GetCellByIndex(nextIndex) == null)
                    return;

                nextIndices.Add(nextIndex);
            }

            for (int i = 0; i < nextIndices.Count; i++)
                occupiedGridIndices[i] = nextIndices[i];
        }

        private void OnDisable()
        {
            if (worldPointerHoveredMonster == this)
                worldPointerHoveredMonster = null;

            HideAttackRangePreview();
            HideTemporaryHUD();

            if (selectedMonster == this)
            {
                SetSelected(false);
                selectedMonster = null;
            }

            if (infoSelectedMonster == this)
            {
                infoSelectedMonster = null;
                MonsterInfoSelectionChanged?.Invoke(null);
            }

            HideStatusHoverTooltip();
        }

        private void OnDestroy()
        {
            HideAttackRangePreview();
            HideTemporaryHUD();

            if (selectedMonster == this)
            {
                SetSelected(false);
                selectedMonster = null;
            }

            if (infoSelectedMonster == this)
            {
                infoSelectedMonster = null;
                MonsterInfoSelectionChanged?.Invoke(null);
            }

            HideStatusHoverTooltip();
        }

        private bool wasBossCinematicBlocked;

        private void Update()
        {
            if (BattleBossCinematicInputGate.IsBlocked)
            {
                // Clear pre-existing hover only once; the cinematic may intentionally
                // display the boss HP/HUD during its phase transition.
                if (!wasBossCinematicBlocked)
                {
                    HideStatusHoverTooltip();
                    HideAttackRangePreview();
                    HideTemporaryHUD();
                    SetTimelineHoverHighlight(false);
                }
                wasBossCinematicBlocked = true;
                return;
            }
            wasBossCinematicBlocked = false;
            UpdateStatusHoverTooltipPosition();

            if (selectedMonster != this)
                return;

            // 행동 실행 및 턴 전환 중에는 클릭으로 몬스터 정보 선택을 해제하지 않습니다.
            if (!CanAcceptMonsterInfoClick())
                return;

            if (!Input.GetMouseButtonDown(0))
                return;

            if (Time.frameCount <= selectedMonsterClickFrame + 1)
                return;

            if (IsPointerOverUI())
                return;

            if (IsScreenPointOverAnyMonster(Input.mousePosition))
                return;

            if (IsPlayerReservationInputActive())
                return;

            if (infoSelectedMonster == this)
                ClearMonsterInfoSelection();
            else
                DeselectCurrentMonster();
        }

        private static bool IsPlayerReservationInputActive()
        {
            BattleTimelineController timelineController =
                FindFirstObjectByType<BattleTimelineController>(
                    FindObjectsInactive.Include);

            return timelineController != null &&
                   timelineController.IsPlayerReservationInputActive;
        }

        private void UpdateStatusHoverTooltipPosition()
        {
            if (!isStatusTooltipHovering || statusTooltipUI == null)
                return;

            statusTooltipUI.UpdateMonsterPrefabPosition(
                this,
                GetStatusTooltipScreenPosition(UnitStatusEffectTooltipSide.Right),
                GetStatusTooltipScreenPosition(UnitStatusEffectTooltipSide.Left));
        }

        internal void ShowStatusHoverTooltip()
        {
            // Monster information takes priority over world-space status hover tooltips.
            if (infoSelectedMonster != null)
            {
                HideStatusHoverTooltip();
                return;
            }

            if (!showStatusTooltipOnHover)
                return;

            if (RuntimeData == null)
            {
                HideStatusHoverTooltip();
                return;
            }

            List<StatusEffectRuntimeData> displayStatuses = new();
            if (RuntimeData.StatusEffects != null)
            {
                foreach (StatusEffectRuntimeData status in RuntimeData.StatusEffects)
                {
                    if (status != null && status.IsValid() &&
                        !string.Equals(status.EffectId, "E_Armor", System.StringComparison.OrdinalIgnoreCase))
                        displayStatuses.Add(status);
                }
            }
            if (RuntimeData.CurrentShield > 0)
                displayStatuses.Add(new StatusEffectRuntimeData("E_Armor", RuntimeData.CurrentShield, 1));
            if (displayStatuses.Count == 0)
            {
                HideStatusHoverTooltip();
                return;
            }

            if (statusTooltipUI == null)
                statusTooltipUI = UnitStatusEffectTooltipUI.GetOrCreate();

            if (statusTooltipUI == null)
                return;

            isStatusTooltipHovering = true;
            statusTooltipUI.ShowMonsterPrefab(
                this,
                displayStatuses,
                GetStatusTooltipScreenPosition(UnitStatusEffectTooltipSide.Right),
                GetStatusTooltipScreenPosition(UnitStatusEffectTooltipSide.Left));
        }

        private Vector2 GetStatusTooltipScreenPosition(UnitStatusEffectTooltipSide side)
        {
            Camera mainCamera = Camera.main;
            if (mainCamera == null)
                return GamepadNavigationRouter.HoverScreenPosition;

            Bounds bounds;
            Collider2D collider = GetClickCollider2D();
            if (collider != null)
                bounds = collider.bounds;
            else if (!TryGetRendererBounds(out bounds))
                bounds = new Bounds(transform.position, Vector3.zero);

            float anchorX = side == UnitStatusEffectTooltipSide.Left
                ? bounds.min.x
                : bounds.max.x;
            Vector3 worldPosition = new Vector3(anchorX, bounds.center.y, bounds.center.z);
            return mainCamera.WorldToScreenPoint(worldPosition);
        }

        internal void HideStatusHoverTooltip()
        {
            isStatusTooltipHovering = false;

            if (statusTooltipUI == null)
                return;

            statusTooltipUI.HideMonsterPrefab(this);
        }

        private int lastTutorialWorldClickFrame = -1;

        // Physics2D raycast fallback for colliders on child objects. Reuses the
        // normal click/selection path and guards against duplicate same-frame events.
        public void TryHandleFinalTutorialWorldClick()
        {
            if (!TutorialBattleSequence.CanClickFinalTutorialWorldMonster(this)) return;
            OnMouseDown();
        }

        private void OnMouseDown()
        {
            // 월드 몬스터 클릭 → 몬스터 클릭 상태(HUD의 monster 탭 표시). 캐릭터 선택은 유지합니다.
#pragma warning disable CS0162
            if (TutorialGuideController.IsModalOpen || BattleBossCinematicInputGate.IsBlocked) return;
            if (!BattleWorldClickGate.CanProcessWorldClick()) return;
            if (TutorialBattleSequence.CanClickFinalTutorialWorldMonster(this))
            {
                if (lastTutorialWorldClickFrame == Time.frameCount) return;
                lastTutorialWorldClickFrame = Time.frameCount;
            }
            bool diagnoseWorldClick = TutorialBattleSequence.IsFinalTutorialRunning && TutorialBattleSequence.ActiveBattleGuideStep == 4;
            if (diagnoseWorldClick) Debug.Log($"[T03CLICK] OnMouseDown monster={name} id={RuntimeData?.MonsterId} frame={Time.frameCount}", this);
            // Tutorial_03 permits the required world target, not an arbitrary monster.
            bool allowedTutorialWorldClick =
                TutorialBattleSequence.CanClickFinalTutorialWorldMonster(this);
            // 튜토리얼 전투 시작 전에는 정보 패널 클릭을 허용하지 않습니다.
            if ((TutorialBattleSequence.IsPresentationRunning &&
                 !TutorialBattleSequence.CanClickTutorialMonster()) ||
                BattleSceneController.IsBattleRoomIntroPlaying ||
                BattleMapIntroText.IsAnyPlayingOrVisible())
            {
                if (diagnoseWorldClick) Debug.LogWarning($"[T03CLICK] BLOCK intro/presentation presentation={TutorialBattleSequence.IsPresentationRunning} allowedStage={TutorialBattleSequence.CanClickTutorialMonster()} sceneIntro={BattleSceneController.IsBattleRoomIntroPlaying} mapIntro={BattleMapIntroText.IsAnyPlayingOrVisible()}", this);
                return;
            }

            if (!allowedTutorialWorldClick && !BattleFirstTutorialController.CanClickMonster(this))
            {
                if (diagnoseWorldClick) Debug.LogWarning("[T03CLICK] BLOCK first tutorial monster gate", this);
                return;
            }

            // 턴 실행 중에는 몬스터 클릭 선택과 카메라 포커스를 막습니다.
            // 호버 HUD/범위/상태 정보는 OnMouseEnter에서 계속 표시합니다.
            if (!CanAcceptMonsterInfoClick())
            {
                if (diagnoseWorldClick) Debug.LogWarning("[T03CLICK] BLOCK CanAcceptMonsterInfoClick", this);
                return;
            }

            if (UIPanelButton.IsMenuPanelOpen)
            {
                if (diagnoseWorldClick) Debug.LogWarning("[T03CLICK] BLOCK menu open", this);
                return;
            }

            if (reservationVisualActive)
            {
                if (diagnoseWorldClick) Debug.LogWarning("[T03CLICK] BLOCK reservationVisualActive", this);
                return;
            }

            // 스킬 대상 선택 중에는 몬스터 클릭 상태로 들어가지 않습니다.
            FindHoverRangeReferences();
            if (reservationController != null && reservationController.IsSkillSelectionActive())
                return;

            if (RuntimeData == null || RuntimeData.IsDead)
            {
                if (diagnoseWorldClick) Debug.LogWarning("[T03CLICK] BLOCK runtime missing/dead", this);
                return;
            }

            if (!allowedTutorialWorldClick && IsPointerOverUI())
            {
                if (diagnoseWorldClick) Debug.LogWarning("[T03CLICK] BLOCK pointer over UI", this);
                return;
            }

            MonsterUnit previousInfoSelectedMonster = infoSelectedMonster;

            SelectThisMonster();

            if (previousInfoSelectedMonster != null &&
                previousInfoSelectedMonster != this)
            {
                previousInfoSelectedMonster.SetSelected(false);
                previousInfoSelectedMonster.HideAttackRangePreview();
                previousInfoSelectedMonster.HideStatusHoverTooltip();
            }

            infoSelectedMonster = this;
            // Hide the currently hovered status item immediately, even if the pointer stays on this monster.
            HideStatusHoverTooltip();
            // 몬스터를 선택하면 캐릭터 선택을 풉니다. (카메라는 BattleHudMonsterTabController가 몬스터로 이동)
            BattleTimelineController.ClearCurrentCharacterSelection();

            // 몬스터 정보 선택 시 기존 캐릭터 선택용 카메라 포커스를 실행하지 않습니다.
            // MonsterInfoCanvas가 패널 표시 시점에 전용 카메라 포커스를 처리하므로,
            // 여기서 카메라를 움직이면 두 이동이 겹쳐 포커스 위치가 다시 변경됩니다.

            // 클릭으로 선택한 몬스터는 마우스가 빠져도 HUD와 행동 범위를 유지합니다.
            SetSelected(true);
            ShowAttackRangePreview();

            if (diagnoseWorldClick) Debug.Log("[T03CLICK] PASS MonsterInfoSelectionChanged event sent", this);
            MonsterInfoSelectionChanged?.Invoke(this);
#pragma warning restore CS0162
        }

        internal static void UpdateGamepadPointerHover(Vector2 screenPosition)
        {
            MonsterUnit target = null;
            if (Camera.main is Camera camera && camera.pixelRect.Contains(screenPosition))
            {
                Ray ray = camera.ScreenPointToRay(screenPosition);
                int count = Physics2D.GetRayIntersection(ray, Mathf.Infinity, pointerHits,
                    camera.cullingMask & camera.eventMask);
                for (int i = 0; i < count; i++)
                {
                    MonsterUnit monster = pointerHits[i].collider.GetComponentInParent<MonsterUnit>();
                    if (monster == null || !monster.CanShowWorldPointerHover())
                        continue;

                    target = monster;
                    break;
                }
            }

            SetWorldPointerHover(target);
        }

        internal static bool IsWorldPointerHoverHud(Transform target)
        {
            return worldPointerHoveredMonster != null && worldPointerHoveredMonster.hud != null &&
                   target.IsChildOf(worldPointerHoveredMonster.hud.transform);
        }

        internal static void ClearWorldPointerHover()
        {
            SetWorldPointerHover(null);
        }

        private static void SetWorldPointerHover(MonsterUnit target)
        {
            if (worldPointerHoveredMonster == target)
                return;

            MonsterUnit previous = worldPointerHoveredMonster;
            worldPointerHoveredMonster = target;
            if (previous != null)
                previous.HideWorldPointerHover();
            if (target != null)
                target.ShowWorldPointerHover();
        }

        private bool CanShowWorldPointerHover()
        {
            return isActiveAndEnabled && RuntimeData != null && !RuntimeData.IsDead &&
                   infoSelectedMonster == null && !reservationVisualActive &&
                   !TutorialGuideController.IsModalOpen && !TutorialBattleSequence.IsPresentationRunning &&
                   !BattleBossCinematicInputGate.IsBlocked && !UIPanelButton.IsMenuPanelOpen &&
                   UIManager.Instance?.IsConfirmDialogOpen != true;
        }

        private void OnMouseEnter()
        {
            if (!GamepadNavigationRouter.UsingGamepad && CanShowWorldPointerHover() && !IsPointerOverUI())
                SetWorldPointerHover(this);
        }

        private void OnMouseOver()
        {
            if (worldPointerHoveredMonster != this)
                OnMouseEnter();
        }

        private void OnMouseExit()
        {
            if (!GamepadNavigationRouter.UsingGamepad && worldPointerHoveredMonster == this)
                ClearWorldPointerHover();
        }

        private void ShowWorldPointerHover()
        {
            if (IsBattleExecutionActive())
            {
                // 턴 실행 중에는 실제 선택 상태를 만들지 않고 호버 정보만 표시합니다.
                if (hud != null)
                    hud.Show();

                if (showAttackRangeOnPointerHover)
                    ShowAttackRangePreview();
                ShowStatusHoverTooltip();
                return;
            }

            if (infoSelectedMonster == null || infoSelectedMonster == this)
            {
                SelectThisMonster();
            }
            else if (hud != null)
            {
                // 다른 몬스터가 클릭 선택되어 있어도 현재 호버한 몬스터의 HUD는 임시로 함께 표시합니다.
                hud.Show();
            }

            // 공격범위는 클릭 선택한 몬스터만 보여 줍니다. (showAttackRangeOnPointerHover로 예전 동작 복구 가능)
            if (showAttackRangeOnPointerHover)
                ShowAttackRangePreview();
            else if (infoSelectedMonster == this)
                ShowAttackRangePreviewIfHidden();
            ShowStatusHoverTooltip();
        }

        private void HideWorldPointerHover()
        {
            HideStatusHoverTooltip();

            if (UIPanelButton.IsMenuPanelOpen)
                return;

            if (reservationVisualActive)
                return;

            if (IsBattleExecutionActive())
            {
                HideAttackRangePreview();

                if (!isTemporaryHUDVisible && hud != null)
                    hud.Hide();

                return;
            }

            // 클릭 선택된 몬스터는 호버가 끝나도 HUD와 행동 범위를 유지합니다.
            if (infoSelectedMonster == this)
            {
                SetSelected(true);
                ShowAttackRangePreviewIfHidden();
                return;
            }

            HideAttackRangePreview();

            if (infoSelectedMonster != null)
            {
                if (!isTemporaryHUDVisible && hud != null)
                    hud.Hide();

                // 다른 몬스터를 잠깐 호버했다면 클릭 선택된 몬스터의 범위를 다시 표시합니다.
                infoSelectedMonster.SetSelected(true);
                infoSelectedMonster.ShowAttackRangePreviewIfHidden();
                return;
            }

            if (selectedMonster != this)
                return;

            DeselectCurrentMonster();
        }


        // 이미 범위가 보이는 중이면 다시 그리지 않습니다. (호버 출입 때마다 퍼짐 애니메이션이 재생되지 않게)
        private void ShowAttackRangePreviewIfHidden()
        {
            if (!isAttackRangePreviewVisible)
                ShowAttackRangePreview();
        }

        private void ShowAttackRangePreview()
        {
            HideAttackRangePreview();

            if (!showAttackRangeOnHover || RuntimeData == null || RuntimeData.IsDead)
                return;

            if (string.IsNullOrWhiteSpace(RuntimeData.AttackRangeId))
                return;

            FindHoverRangeReferences();

            if (hoverRangePreview == null || hoverGridManager == null)
                return;

            if (reservationController != null && reservationController.IsSkillSelectionActive())
                return;

            if (DataManager.Instance == null || DataManager.Instance.RangeDatabase == null)
                return;

            bool facingRight = RuntimeData.Direction == BattleDirection.Right;
            List<int> rangeIndices = MonsterSkillRangeService.BuildRangeGridIndices(
                this,
                RuntimeData.AttackRangeId,
                hoverGridManager,
                facingRight,
                MainGridIndex,
                DataManager.Instance.RangeDatabase);

            if (rangeIndices.Count <= 0)
                return;

            hoverRangePreview.SetSpreadOrigin(MainGridIndex);
            hoverRangePreview.ShowRangeCells(rangeIndices);
            isAttackRangePreviewVisible = true;
        }

        private void HideAttackRangePreview()
        {
            if (!isAttackRangePreviewVisible)
                return;

            if (hoverRangePreview != null)
                hoverRangePreview.ClearRangeOnly();

            isAttackRangePreviewVisible = false;
        }

        private void FindHoverRangeReferences()
        {
            if (hoverRangePreview == null)
                hoverRangePreview = UnityEngine.Object.FindFirstObjectByType<RangePreview>(FindObjectsInactive.Include);

            if (hoverGridManager == null)
                hoverGridManager = UnityEngine.Object.FindFirstObjectByType<GridManager>(FindObjectsInactive.Include);

            if (reservationController == null)
            {
                reservationController = UnityEngine.Object.FindFirstObjectByType<PlayerSkillReservationController>(
                    FindObjectsInactive.Include);
            }
        }

        private static bool CanAcceptMonsterInfoClick()
        {
            BattleTurnExecutor executor = UnityEngine.Object.FindFirstObjectByType<BattleTurnExecutor>(
                FindObjectsInactive.Include);
            return executor != null && BattleWorldClickGate.CanOpenMonsterInfo(
                executor.CanAcceptPlayerInput,
                TutorialBattleSequence.CanClickTutorialMonster());
        }

        private static bool IsBattleExecutionActive()
        {
            BattleTurnExecutor executor = UnityEngine.Object.FindFirstObjectByType<BattleTurnExecutor>(
                FindObjectsInactive.Include);
            return executor != null && executor.IsExecuting;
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

        private bool IsScreenPointOverAnyMonster(Vector2 screenPoint)
        {
            Camera mainCamera = Camera.main;
            if (mainCamera == null)
                return false;

            Ray ray = mainCamera.ScreenPointToRay(screenPoint);
            RaycastHit2D[] rayHits = Physics2D.GetRayIntersectionAll(ray);

            for (int i = 0; i < rayHits.Length; i++)
            {
                Collider2D hitCollider = rayHits[i].collider;
                if (hitCollider == null)
                    continue;

                if (hitCollider.GetComponentInParent<MonsterUnit>() != null)
                    return true;
            }

            Vector3 worldPoint = mainCamera.ScreenToWorldPoint(screenPoint);
            Vector2 overlapPoint = new Vector2(worldPoint.x, worldPoint.y);
            Collider2D[] overlapHits = Physics2D.OverlapPointAll(overlapPoint);

            for (int i = 0; i < overlapHits.Length; i++)
            {
                Collider2D hitCollider = overlapHits[i];
                if (hitCollider == null)
                    continue;

                if (hitCollider.GetComponentInParent<MonsterUnit>() != null)
                    return true;
            }

            return false;
        }

        public void ShowOwnerMoveRangeFromTimeline()
        {
            if (RuntimeData == null || RuntimeData.IsDead)
                return;

            // Use the first movement skill of the current phase, even on an attack slot.
            var database = DataManager.Instance?.MonsterSkillDatabase;
            if (database == null)
                return;

            foreach (string id in RuntimeData.PossSkillIds)
            {
                MonsterSkillData skill = database.Get(id);
                if (skill?.TimelineNotation != TimelineActionType.Move || string.IsNullOrWhiteSpace(skill.RangeId))
                    continue;

                ShowSkillPreview(skill);
                return;
            }
        }

        public void ShowAttackRangePreviewFromTimeline(MonsterReservedCommand command = null)
        {
            if (command?.SkillData == null)
            {
                if (showAttackRangeOnPointerHover || infoSelectedMonster == this)
                    ShowAttackRangePreview();
                return;
            }

            ShowSkillPreview(command.SkillData, command);
        }

        private static bool UsesReservedPreview(MonsterSkillData skill) =>
            skill.SkillId == NocturnAI.PortalSkillId ||
            skill.SkillId == ArabellaAI.PositionPressureSkillId ||
            skill.SkillId == ArabellaAI.SpawnEggSkillId;

        private MonsterReservedCommand FindPreviewReservation(string skillId)
        {
            var timeline = FindFirstObjectByType<BattleTimelineController>();
            if (timeline == null) return null;
            for (int slot = 0; slot < timeline.SlotCount; slot++)
            {
                var commands = timeline.GetMonsterCommands(slot);
                if (commands == null) continue;
                foreach (var action in commands)
                    if (action != null && action.RuntimeId == RuntimeData.RuntimeId && action.SkillId == skillId)
                        return action;
            }
            return null;
        }

        public void ShowSkillPreview(MonsterSkillData skill, MonsterReservedCommand command = null)
        {
            if (skill == null || BattleBossCinematicInputGate.IsBlocked)
                return;
            FindHoverRangeReferences();
            if (RuntimeData == null || RuntimeData.IsDead || MainGridIndex < 0 ||
                hoverRangePreview == null || hoverGridManager == null ||
                (reservationController != null && reservationController.IsSkillSelectionActive()))
                return;

            HideAttackRangePreview();
            List<int> cells = new();
            if (command == null && UsesReservedPreview(skill))
                command = FindPreviewReservation(skill.SkillId);

            if (skill.SkillId == NocturnAI.PortalSkillId || command?.IsPortalMove == true)
            {
                int destination = NocturnAI.GetPortalDestinationGridIndex(command);
                if (destination < 0 || destination >= hoverGridManager.Width * hoverGridManager.Height)
                    return;

                cells.Add(destination);
            }
            else if (skill.TimelineNotation == TimelineActionType.Move)
            {
                // Preview the full movement pattern, independent of the AI-selected destination.
                cells = BattleRangeCalculator.GetSelectionRangeIndices(
                    MainGridIndex, skill.RangeId, DataManager.Instance?.RangeDatabase, hoverGridManager);
            }
            else if (UsesReservedPreview(skill))
            {
                if (command == null) return;
                cells.AddRange(command.RangeGridIndices.Count > 0 ? command.RangeGridIndices : command.TargetGridIndices);
            }
            else if (MonsterAttackSpatialPolicyResolver.Resolve(skill.RangeId) == MonsterAttackSpatialPolicy.LockedTargetGrid)
            {
                cells = MonsterSkillRangeService.BuildForwardPreview(this, skill, hoverGridManager,
                    RuntimeData.Direction == BattleDirection.Right);
            }
            else
            {
                BattleDirection direction = command?.HasForcedDirection == true ? command.ForcedDirection : RuntimeData.Direction;
                cells = MonsterSkillRangeService.BuildRangeGridIndices(this, skill,
                    hoverGridManager, direction == BattleDirection.Right, MainGridIndex);
            }

            if (cells.Count == 0)
                return;

            hoverRangePreview.SetSpreadOrigin(MainGridIndex);
            hoverRangePreview.ShowRangeCells(cells);
            isAttackRangePreviewVisible = true;
        }

        public void HideAttackRangePreviewFromTimeline()
        {
            if (infoSelectedMonster == this)
            {
                ShowAttackRangePreview();
                return;
            }

            HideAttackRangePreview();

            if (infoSelectedMonster != null && infoSelectedMonster != this)
                infoSelectedMonster.ShowAttackRangePreview();
        }

        public void SelectForInfoFromTimeline()
        {
            // 몬스터 정보 선택으로 캐릭터 예약과 실행 카메라를 변경하지 않도록 보호합니다.
            if (!CanAcceptMonsterInfoClick())
                return;

            if (TutorialBattleSequence.IsPresentationRunning ||
                BattleSceneController.IsBattleRoomIntroPlaying ||
                BattleMapIntroText.IsAnyPlayingOrVisible() ||
                !BattleFirstTutorialController.CanClickMonster(this))
                return;

            if (UIPanelButton.IsMenuPanelOpen)
                return;

            if (reservationVisualActive)
                return;

            if (RuntimeData == null || RuntimeData.IsDead)
                return;

            MonsterUnit previousInfoSelectedMonster = infoSelectedMonster;

            SelectThisMonster();

            if (previousInfoSelectedMonster != null &&
                previousInfoSelectedMonster != this)
            {
                previousInfoSelectedMonster.SetSelected(false);
                previousInfoSelectedMonster.HideAttackRangePreview();
                previousInfoSelectedMonster.HideStatusHoverTooltip();
            }

            infoSelectedMonster = this;
            // 몬스터를 선택하면 캐릭터 선택을 풉니다. (카메라는 BattleHudMonsterTabController가 몬스터로 이동)
            BattleTimelineController.ClearCurrentCharacterSelection();

            // 몬스터 정보 선택 시 기존 캐릭터 선택용 카메라 포커스를 실행하지 않습니다.
            // MonsterInfoCanvas가 패널 표시 시점에 전용 카메라 포커스를 처리하므로,
            // 여기서 카메라를 움직이면 두 이동이 겹쳐 포커스 위치가 다시 변경됩니다.

            SetSelected(true);
            ShowAttackRangePreview();
            MonsterInfoSelectionChanged?.Invoke(this);
        }

        public static void ClearMonsterInfoSelection()
        {
            if (infoSelectedMonster == null)
                return;

            MonsterUnit previous = infoSelectedMonster;
            infoSelectedMonster = null;

            previous.HideAttackRangePreview();

            if (selectedMonster == previous)
                DeselectCurrentMonster();
            else
                previous.SetSelected(false);

            MonsterInfoSelectionChanged?.Invoke(null);
        }

        private static void DeselectCurrentMonster()
        {
            if (selectedMonster == null)
                return;

            MonsterUnit monster = selectedMonster;
            selectedMonster = null;

            monster.SetSelected(false);
            monster.HideStatusHoverTooltip();
        }

        private void EnsureClickCollider2D()
        {
            clickCollider2D = GetComponentInChildren<Collider2D>();

            if (clickCollider2D != null || !autoAddClickCollider2D)
                return;

            BoxCollider2D boxCollider = gameObject.AddComponent<BoxCollider2D>();
            boxCollider.isTrigger = false;

            if (TryGetRendererBounds(out Bounds bounds))
            {
                Vector3 localCenter = transform.InverseTransformPoint(bounds.center);
                Vector3 lossyScale = transform.lossyScale;

                float scaleX = Mathf.Approximately(lossyScale.x, 0f) ? 1f : Mathf.Abs(lossyScale.x);
                float scaleY = Mathf.Approximately(lossyScale.y, 0f) ? 1f : Mathf.Abs(lossyScale.y);

                boxCollider.offset = new Vector2(localCenter.x, localCenter.y);
                boxCollider.size = new Vector2(
                    Mathf.Max(0.01f, bounds.size.x / scaleX),
                    Mathf.Max(0.01f, bounds.size.y / scaleY)
                );
            }
            else
            {
                boxCollider.offset = Vector2.zero;
                boxCollider.size = fallbackColliderSize;
            }

            clickCollider2D = boxCollider;
        }

        private bool TryGetRendererBounds(out Bounds bounds)
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            bounds = new Bounds(transform.position, Vector3.zero);
            bool hasBounds = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];

                if (renderer == null)
                    continue;

                if (!hasBounds)
                {
                    bounds = renderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return hasBounds;
        }

        public Collider2D GetClickCollider2D()
        {
            if (clickCollider2D == null)
                EnsureClickCollider2D();

            return clickCollider2D;
        }

        public HUDSlot WorldHUD => hud;

        public void BindHUD(HUDSlot hud)
        {
            this.hud = hud;

            if (this.hud != null)
            {
                this.hud.Bind(RuntimeData);
                this.hud.SetFollowTarget(transform, GetClickCollider2D());
                this.hud.Hide();
            }
        }

        public void HideHUDIfNotSelected()
        {
            if (IsSelected)
                return;

            if (hud != null)
                hud.Hide();
        }

        public void SetReservationVisualState(bool reservation)
        {
            SetReservationVisualState(reservation, true);
        }

        public void SetReservationVisualState(bool reservation, bool dimVisual)
        {
            reservationVisualActive = reservation;

            if (reservation)
            {
                if (selectedMonster == this)
                    DeselectCurrentMonster();

                HideTemporaryHUD();
                HideStatusHoverTooltip();
            }

            float alpha = reservation && dimVisual && dimMonsterDuringMoveTargetSelection ? reservationAlpha : 1f;

            SpriteRenderer[] spriteRenderers = GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < spriteRenderers.Length; i++)
            {
                SpriteRenderer spriteRenderer = spriteRenderers[i];

                if (spriteRenderer == null)
                    continue;

                if (!originalSpriteRendererAlphas.TryGetValue(spriteRenderer, out float originalAlpha))
                {
                    originalAlpha = spriteRenderer.color.a;
                    originalSpriteRendererAlphas.Add(spriteRenderer, originalAlpha);
                }

                Color color = spriteRenderer.color;
                color.a = reservation && dimVisual && dimMonsterDuringMoveTargetSelection
                    ? originalAlpha * reservationAlpha
                    : originalAlpha;
                spriteRenderer.color = color;
            }

            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];

                if (renderer == null || renderer is SpriteRenderer)
                    continue;

                SetRendererAlpha(renderer, alpha);
            }

            Collider2D collider = GetClickCollider2D();
            if (collider != null)
                collider.enabled = !reservation || !disableInteractionDuringReservationVisual;
        }

        public static void SetAllReservationVisualState(bool reservation)
        {
            SetAllReservationVisualState(reservation, true);
        }

        public static void SetAllReservationVisualState(bool reservation, bool dimVisual)
        {
            MonsterUnit[] monsters =
                UnityEngine.Object.FindObjectsByType<MonsterUnit>(
                    FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None
                );

            for (int i = 0; i < monsters.Length; i++)
            {
                if (monsters[i] != null)
                    monsters[i].SetReservationVisualState(reservation, dimVisual);
            }
        }

        private void SetRendererAlpha(Renderer renderer, float alpha)
        {
            Material sharedMaterial = renderer.sharedMaterial;

            if (sharedMaterial == null)
                return;

            string colorProperty = null;

            if (sharedMaterial.HasProperty("_BaseColor"))
                colorProperty = "_BaseColor";
            else if (sharedMaterial.HasProperty("_Color"))
                colorProperty = "_Color";

            if (string.IsNullOrEmpty(colorProperty))
                return;

            if (reservationPropertyBlock == null)
                reservationPropertyBlock = new MaterialPropertyBlock();

            renderer.GetPropertyBlock(reservationPropertyBlock);

            Color color = sharedMaterial.GetColor(colorProperty);
            color.a = alpha;
            reservationPropertyBlock.SetColor(colorProperty, color);

            renderer.SetPropertyBlock(reservationPropertyBlock);
        }

        public void SelectThisMonster()
        {
            if (selectedMonster != null && selectedMonster != this)
            {
                selectedMonster.SetSelected(false);
                selectedMonster.HideStatusHoverTooltip();
            }

            selectedMonster = this;
            selectedMonsterClickFrame = Time.frameCount;

            SetSelected(true);
        }

        public void SetSelected(bool selected)
        {
            if (hud == null)
                return;

            if (selected)
            {
                hud.Show();
            }
            else if (!isTemporaryHUDVisible)
            {
                hud.Hide();
            }
        }

        public void ShowHUD()
        {
            if (hud == null)
                return;

            hud.Show();
        }

        public void RefreshHUD()
        {
            if (hud == null)
                return;

            hud.Refresh();
        }

        public void BeginPhaseTransitionHUDPresentation()
        {
            if (hud != null)
                hud.BeginPhaseTransitionPresentation();
        }

        public void EndPhaseTransitionHUDPresentation()
        {
            if (hud != null)
                hud.EndPhaseTransitionPresentation();
        }

        public void ShowPhaseTransitionHPFill(float duration)
        {
            if (hud != null)
                hud.BeginPhaseTransitionHPFill(duration);
        }

        public void ShowAndRefreshHUD()
        {
            if (hud == null)
                return;

            hud.Show();
            hud.Refresh();
        }

        public void ShowTemporaryHUD(float duration)
        {
            if (hud == null)
                return;

            if (temporaryHUDRoutine != null)
            {
                StopCoroutine(temporaryHUDRoutine);
                temporaryHUDRoutine = null;
            }

            isTemporaryHUDVisible = true;
            ShowAndRefreshHUD();

            if (duration > 0f)
                temporaryHUDRoutine = StartCoroutine(HideTemporaryHUDAfterDelay(duration));
        }

        public void ShowTemporaryHUDForEffect()
        {
            ShowTemporaryHUD(Mathf.Max(1.5f, effectHudVisibleDuration));
        }

        public void HideTemporaryHUD()
        {
            if (temporaryHUDRoutine != null)
            {
                StopCoroutine(temporaryHUDRoutine);
                temporaryHUDRoutine = null;
            }

            isTemporaryHUDVisible = false;

            if (!IsSelected && hud != null)
                hud.Hide();
        }

        public static void HideAllTemporaryHUDs()
        {
            MonsterUnit[] monsters =
                UnityEngine.Object.FindObjectsByType<MonsterUnit>(
                    FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None
                );

            for (int i = 0; i < monsters.Length; i++)
            {
                if (monsters[i] != null)
                    monsters[i].HideTemporaryHUD();
            }
        }

        private IEnumerator HideTemporaryHUDAfterDelay(float duration)
        {
            yield return new WaitForSeconds(duration);

            temporaryHUDRoutine = null;
            HideTemporaryHUD();
        }
    }
}
