using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Relic.Gameplay.Data;

public class CharPick : MonoBehaviour
{
    [Header("Character Change Sound")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string characterChangeSfxId = AudioIds.Sfx.LobbyCharacterSelectionChange;
    private enum CharacterSelectUsage
    {
        Auto = 0,
        Legacy = 1,
        CharacterSettingInfoOnly = 2,
        InfoPanelPartyEdit = 3
    }

    [Header("Character Select Usage")]
    [SerializeField] private CharacterSelectUsage characterSelectUsage = CharacterSelectUsage.Auto;

    [Header("Buttons")]
    [SerializeField] private RectTransform readyLeftHint;
    [SerializeField] private RectTransform readyRightHint;
    [SerializeField] private List<CharBtn> charBtns = new();
    [SerializeField] private bool autoBindCharButtons = true;
    [SerializeField] private Transform charButtonRoot;

    [Header("Character Pointer SFX")]
    [Tooltip("캐릭터 버튼을 마우스 왼쪽 버튼으로 누르는 순간 재생할 SoundDatabase SFX ID입니다.")]
    [SerializeField] private string characterPointerDownSfxId = string.Empty;
    [Tooltip("캐릭터 버튼에서 시작한 마우스 왼쪽 버튼을 놓는 순간 재생할 SoundDatabase SFX ID입니다.")]
    [SerializeField] private string characterPointerUpSfxId = string.Empty;
    [Range(0f, 1f)]
    [SerializeField] private float characterPointerDownSfxVolume = 1f;
    [Range(0f, 1f)]
    [SerializeField] private float characterPointerUpSfxVolume = 1f;

    [Header("Current Action Target Indicator")]
    [SerializeField] private SpawnGridPanel actionTargetPlacementPanel;
    private PointerEventData actionTargetPointer;
    private readonly List<RaycastResult> actionTargetRaycasts = new();

    [Header("Preview")]
    [SerializeField] private Transform previewRoot;

    [Header("Setting Panel")]
    [SerializeField] private Setting setting;

    [Header("Preview Background Animation")]
    [SerializeField] private Transform previewBackground;
    [SerializeField] private float bgShrinkDuration = 0.12f;
    [SerializeField] private float bgExpandDuration = 0.12f;

    [Header("Party Confirm")]
    [SerializeField] private bool resetPendingSelectionOnEnable = true;
    [SerializeField] private bool resetPendingSelectionOnDisable = true;

    private readonly List<string> pendingCharacterIds = new();
    private readonly List<string> runtimeCharacterIdsSnapshot = new();

    private int centerIndex = 0;
    private int partyEditTargetSlot = -1;

    private GameObject currentPreview;
    private string currentPreviewCharacterId;
    // 캐릭터 프리뷰는 플레이 중 교체할 때 Destroy하지 않고 캐시해 재사용합니다.
    // Inspector가 런타임 프리뷰를 선택하고 있어도 대상이 갑자기 사라지지 않아
    // SerializedObjectNotCreatableException / MissingReferenceException 발생을 막습니다.
    private readonly Dictionary<string, GameObject> previewCache = new(System.StringComparer.OrdinalIgnoreCase);

    private Coroutine bgAnimRoutine;
    private Vector3 previewBackgroundOriginalScale;
    private bool hasPreviewBackgroundOriginalScale;
    private bool isStarted;
    private bool characterPointerHeld;
    private readonly List<RaycastResult> characterPointerRaycastResults = new();
    private SteamLobbyPartySynchronizer subscribedPartySynchronizer;

    public CharBtn CurrentButton
    {
        get
        {
            if (centerIndex < 0 || centerIndex >= charBtns.Count)
                return null;

            return charBtns[centerIndex];
        }
    }

    private void OnEnable()
    {
        AutoBindCharButtonsIfNeeded();
        EnsureReadyPanelGridController();
        ClampCenterIndex();
        SubscribeNetworkPartyEvents();

        if (IsNetworkPartyActive())
            RefreshFromNetworkPartyState();
        else if (resetPendingSelectionOnEnable)
            ResetPendingSelectionFromRuntime();

        if (isStarted)
        {
            RefreshFixedButtons();

            if (!IsNetworkPartyActive())
            {
                if (ResolveCharacterSelectUsage() == CharacterSelectUsage.InfoPanelPartyEdit)
                    ClearViewedCharacterStateForInfoPanel();
                else
                    RefreshCenterInfo();
            }
        }
    }

    private void Start()
    {
        isStarted = true;
        ConfigurePreviewCanvasScaler();
        CachePreviewBackgroundScale();
        AutoBindCharButtonsIfNeeded();
        EnsureReadyPanelGridController();
        ClampCenterIndex();

        for (int i = 0; i < charBtns.Count; i++)
        {
            if (charBtns[i] != null)
                charBtns[i].Init(this);
        }

        bool isNetworkPartyActive = IsNetworkPartyActive();

        if (isNetworkPartyActive)
            RefreshFromNetworkPartyState();
        else if (pendingCharacterIds.Count <= 0)
            ResetPendingSelectionFromRuntime();
        else
            RefreshAllSelectedPartyMarkers();

        RefreshFixedButtons();

        if (!isNetworkPartyActive &&
            charBtns.Count > 0 &&
            charBtns[centerIndex] != null)
        {
            if (ResolveCharacterSelectUsage() == CharacterSelectUsage.InfoPanelPartyEdit)
                ClearViewedCharacterStateForInfoPanel();
            else
            {
                CreateOrUpdateRuntimeData(charBtns[centerIndex]);
                RefreshCenterInfo();
            }
        }
    }

    private void OnDisable()
    {
        if (actionTargetPlacementPanel != null)
        {
            foreach (CharBtn button in charBtns)
            {
                if (button == null) continue;
                button.SetReadyFocus(false, false);
                button.SetReadyPlacementSelected(false);
            }
        }
        characterPointerHeld = false;
        ReleaseEditorSelectionFromAllPreviews();
        ClearNetworkViewedCharacterOnDisable();
        UnsubscribeNetworkPartyEvents();

        if (resetPendingSelectionOnDisable)
            ResetPendingSelectionFromRuntime();
    }

    private void Update()
    {
        // 기존 고정형 캐릭터 버튼의 위치 및 크기는 변경하지 않습니다.
        UpdateCharacterPointerSfx();
    }

    private void LateUpdate()
    {
        // Only the ready-panel picker has this explicit scene reference.
        if (actionTargetPlacementPanel == null) return;
        string placingId = actionTargetPlacementPanel.ActionTargetCharacterId;
        bool placing = !string.IsNullOrWhiteSpace(placingId);
        bool gamepadFocus = GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.UsingGamepadPointer;
        CharBtn target = ResolveReadyFocus(gamepadFocus);
        foreach (CharBtn button in charBtns)
        {
            if (button == null) continue;
            button.SetReadyFocus(button == target, gamepadFocus);
            button.SetReadyPlacementSelected(placing &&
                button.gameObject.activeInHierarchy && button.CharacterId == placingId);
        }
    }

    private CharBtn ResolveReadyFocus(bool gamepadFocus)
    {
        EventSystem events = EventSystem.current;
        if (events == null) return null;
        GameObject targetObject = null;
        if (gamepadFocus)
        {
            targetObject = events.currentSelectedGameObject;
        }
        else if (GamepadNavigationRouter.UsingGamepadPointer)
        {
            targetObject = GamepadNavigationRouter.GamepadPointerTarget;
        }
        else
        {
            actionTargetPointer ??= new PointerEventData(events);
            actionTargetPointer.Reset();
            actionTargetPointer.position = Input.mousePosition;
            actionTargetRaycasts.Clear();
            events.RaycastAll(actionTargetPointer, actionTargetRaycasts);
            if (actionTargetRaycasts.Count > 0) targetObject = actionTargetRaycasts[0].gameObject;
        }

        // Equipment-slot children resolve to their owning character as well.
        CharBtn hovered = targetObject != null ? targetObject.GetComponentInParent<CharBtn>() : null;
        return hovered != null && hovered.gameObject.activeInHierarchy &&
            charBtns.Contains(hovered) ? hovered : null;
    }

    private void UpdateCharacterPointerSfx()
    {
        if (Input.GetMouseButtonDown(0))
        {
            characterPointerHeld = IsPointerOverOwnCharacterButton();
            if (characterPointerHeld)
                PlayCharacterPointerSfx(characterPointerDownSfxId, characterPointerDownSfxVolume);
        }

        // 버튼 밖으로 드래그한 뒤 놓는 경우도 정상적으로 마우스 해제음을 재생합니다.
        if (Input.GetMouseButtonUp(0) && characterPointerHeld)
        {
            characterPointerHeld = false;
            PlayCharacterPointerSfx(characterPointerUpSfxId, characterPointerUpSfxVolume);
        }
    }

    private bool IsPointerOverOwnCharacterButton()
    {
        if (EventSystem.current == null)
            return false;

        PointerEventData pointerData = new PointerEventData(EventSystem.current)
        {
            position = Input.mousePosition
        };

        characterPointerRaycastResults.Clear();
        EventSystem.current.RaycastAll(pointerData, characterPointerRaycastResults);

        // UI의 가장 앞에 있는 요소를 기준으로 판단하여 뒤쪽 버튼의 오작동을 방지합니다.
        for (int i = 0; i < characterPointerRaycastResults.Count; i++)
        {
            GameObject hit = characterPointerRaycastResults[i].gameObject;
            if (hit == null)
                continue;

            CharBtn btn = hit.GetComponentInParent<CharBtn>();
            if (btn == null)
                return false;

            if (btn.IsInfoEquipmentAreaTransform(hit.transform))
                return false;

            return btn.isActiveAndEnabled && !btn.IsLocked && charBtns.Contains(btn);
        }

        return false;
    }

    private static void PlayCharacterPointerSfx(string sfxId, float volume)
    {
        if (string.IsNullOrWhiteSpace(sfxId) || AudioManager.Instance == null)
            return;

        AudioManager.Instance.PlaySfx(sfxId, Mathf.Clamp01(volume));
    }

    public void PointerEnterButton(CharBtn btn)
    {
        // 고정형 버튼 배치에서는 CharPick이 호버 위치나 크기를 제어하지 않는다.
    }

    public void PointerExitButton(CharBtn btn)
    {
        // 고정형 버튼 배치에서는 CharPick이 호버 위치나 크기를 제어하지 않는다.
    }

    public void ClickBtn(CharBtn btn)
    {
        ClickBtn(btn, true);
    }

    internal CharBtn CycleSettingCharacter(int direction)
    {
        if (ResolveCharacterSelectUsage() != CharacterSelectUsage.CharacterSettingInfoOnly)
            return null;

        int first = direction < 0 ? 4 : 0;
        int current = centerIndex >= 0 && centerIndex < charBtns.Count && charBtns[centerIndex] != null
            ? ExtractTrailingNumber(charBtns[centerIndex].name) : -1;
        for (int step = 0; step < 5; step++)
        {
            int index = current >= 0 && current < 5 ? (current + direction * (step + 1) + 5) % 5 : first + direction * step;
            CharBtn candidate = charBtns.Find(button => button != null && button.name == $"CharBtn_{index}");
            if (candidate == null || !candidate.isActiveAndEnabled || candidate.IsLocked || !HasUsableCharacterData(candidate))
                continue;

            ClickBtn(candidate);
            return candidate;
        }

        return null;
    }

    public void ClickBtn(CharBtn btn, bool playPartyActionSound)
    {
        int index = charBtns.IndexOf(btn);

        if (index < 0)
            return;

        // 잠긴/사용 불가 캐릭터는 정보 화면과 파티 편성 모두 진입하지 않습니다.
        // centerIndex도 바꾸기 전에 차단하여 현재 보고 있던 캐릭터를 그대로 유지합니다.
        if (btn == null || btn.IsLocked || !HasUsableCharacterData(btn))
            return;

        CharacterSelectUsage usage = ResolveCharacterSelectUsage();

        // CharacterSettingPanel에서는 캐릭터 정보/세팅 대상만 바꿉니다.
        // 파티 편성은 절대 변경하지 않습니다.
        if (usage == CharacterSelectUsage.CharacterSettingInfoOnly)
        {
            centerIndex = index;
            RefreshCenterInfo(playCharacterChangeSound: true);
            return;
        }

        // Info_Panel의 CharacterSelect는 파티 편성 전용 토글 UI입니다.
        // 이미 파티에 등록된 캐릭터를 다시 누르면 해당 슬롯에서 해제하고,
        // 미등록 캐릭터를 누르면 Char1 -> Char2 -> Char3 순서의 첫 빈 슬롯에 자동 등록합니다.
        if (usage == CharacterSelectUsage.InfoPanelPartyEdit)
        {
            if (btn.IsLocked || !HasUsableCharacterData(btn))
                return;

            if (!btn.PrepareCharacterForPartyAction(playPartyActionSound))
                return;

            ToggleCharacterInInfoPanelParty(btn);
            return;
        }

        if (TryHandleNetworkCharacterClick(btn, playPartyActionSound))
            return;

        // 그 외 기존 CharacterSelect는 이전 동작을 유지합니다.
        bool wasCurrentInfoCharacter = centerIndex == index;

        centerIndex = index;
        RefreshCenterInfo(playCharacterChangeSound: true);

        if (btn.IsLocked || !HasUsableCharacterData(btn))
            return;

        if (!wasCurrentInfoCharacter)
            return;

        ToggleButtonPartyMarker(btn, playPartyActionSound);
    }

    public void SetPartyEditTargetSlot(int partySlotIndex)
    {
        partyEditTargetSlot = partySlotIndex;

        if (CharacterSelectionState.Instance != null)
            CharacterSelectionState.Instance.SelectPartySlot(partySlotIndex);
    }

    private CharacterSelectUsage ResolveCharacterSelectUsage()
    {
        if (characterSelectUsage != CharacterSelectUsage.Auto)
            return characterSelectUsage;

        Transform current = transform;
        while (current != null)
        {
            if (string.Equals(current.name, "Info_Panel", System.StringComparison.OrdinalIgnoreCase))
                return CharacterSelectUsage.InfoPanelPartyEdit;

            if (string.Equals(current.name, "CharacterSettingPanel", System.StringComparison.OrdinalIgnoreCase))
                return CharacterSelectUsage.CharacterSettingInfoOnly;

            current = current.parent;
        }

        return CharacterSelectUsage.Legacy;
    }

    private bool ApplyCharacterToFirstEmptyInfoPanelPartySlot(CharBtn btn)
    {
        if (btn == null || DataManager.Instance == null || DataManager.Instance.PartyRuntimeStore == null)
            return false;

        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;
        int emptySlot = -1;

        for (int i = 0; i < partyStore.MaxPartyCountValue; i++)
        {
            if (string.IsNullOrWhiteSpace(partyStore.GetCharacterId(i)))
            {
                emptySlot = i;
                break;
            }
        }

        if (emptySlot < 0)
        {
            Debug.LogWarning("[Party] 빈 파티 슬롯이 없습니다.");
            return false;
        }

        partyEditTargetSlot = emptySlot;

        if (CharacterSelectionState.Instance != null)
            CharacterSelectionState.Instance.SelectPartySlot(emptySlot);

        SaveCharacterToEnteredPartySlot(btn);
        RefreshInfoPanelPartyEditState();

        // Info_Panel의 CharacterSelect는 파티 편성 전용 상시 UI입니다.
        // 캐릭터를 등록한 뒤에도 닫지 않고 그대로 유지합니다.
        return true;
    }


    private void ToggleCharacterInInfoPanelParty(CharBtn btn)
    {
        if (btn == null || DataManager.Instance == null || DataManager.Instance.PartyRuntimeStore == null)
            return;

        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;
        string characterId = btn.CharacterId;
        int registeredSlot = partyStore.FindCharacterSlot(characterId);

        // 이미 배치된 캐릭터를 CharacterSelect에서 클릭하면 즉시 편성 해제합니다.
        // 다른 Grid를 선택하기 위한 대기 상태로 바꾸지 않습니다.
        if (registeredSlot >= 0)
        {
            LobbyCharacterEquipmentReleaseUtility.ReleaseAll(characterId);
            ClearReadyPanelPlacementSelection(registeredSlot);
            partyStore.ClearSlot(registeredSlot);
            ClearPendingReadyPanelInfoSelection(btn);
            RefreshInfoPanelPartyEditState();
            return;
        }

        // A second click on an unregistered selection cancels selection.
        if (actionTargetPlacementPanel != null && actionTargetPlacementPanel.isActiveAndEnabled)
        {
            if (actionTargetPlacementPanel.IsInfoCharacterSelectedForPlacement(btn))
                actionTargetPlacementPanel.ClearInfoCharacterPlacementSelection(btn);
            else
                actionTargetPlacementPanel.SelectInfoCharacterForPlacement(btn);
            return;
        }

        if (IsInfoCharacterPendingForReadyPanelPlacement(btn))
        {
            ClearPendingReadyPanelInfoSelection(btn);
            return;
        }

        SelectInfoCharacterForReadyPanelPlacement(btn);
    }

    private static bool IsInfoCharacterPendingForReadyPanelPlacement(CharBtn btn)
    {
        if (btn == null)
            return false;

        SpawnGridPanel[] panels = FindObjectsByType<SpawnGridPanel>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (int i = 0; i < panels.Length; i++)
        {
            if (panels[i] != null && panels[i].IsInfoCharacterSelectedForPlacement(btn))
                return true;
        }

        return false;
    }

    public bool TryGetOrRegisterPartySlotForReadyDrag(CharBtn btn, out int partySlotIndex)
    {
        partySlotIndex = -1;

        if (btn == null || btn.IsLocked || !HasUsableCharacterData(btn) ||
            DataManager.Instance?.PartyRuntimeStore == null)
        {
            return false;
        }

        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;
        partySlotIndex = partyStore.FindCharacterSlot(btn.CharacterId);
        if (partySlotIndex >= 0)
            return true;

        if (!btn.PrepareCharacterForPartyAction(false))
            return false;

        if (!ApplyCharacterToFirstEmptyInfoPanelPartySlot(btn))
            return false;

        partySlotIndex = partyStore.FindCharacterSlot(btn.CharacterId);
        return partySlotIndex >= 0;
    }

    public bool TryRegisterCharacterToReadyGrid(CharBtn btn, int gridIndex, out int partySlotIndex)
    {
        partySlotIndex = -1;

        if (btn == null || btn.IsLocked || !HasUsableCharacterData(btn) ||
            DataManager.Instance?.PartyRuntimeStore == null)
        {
            return false;
        }

        if (!btn.PrepareCharacterForPartyAction(false))
            return false;

        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;
        string characterId = btn.CharacterId;
        partySlotIndex = partyStore.FindCharacterSlot(characterId);
        bool newlyRegistered = partySlotIndex < 0;

        int occupiedSlot = -1;
        for (int i = 0; i < partyStore.MaxPartyCountValue; i++)
        {
            if (!string.IsNullOrWhiteSpace(partyStore.GetCharacterId(i)) &&
                partyStore.GetSpawnGridIndex(i) == gridIndex)
            {
                occupiedSlot = i;
                break;
            }
        }

        // 이미 편성된 캐릭터를 다른 편성 캐릭터의 Grid에 놓으면
        // 파티 구성과 장비는 유지하고 두 캐릭터의 시작 위치만 교환합니다.
        if (occupiedSlot >= 0 && occupiedSlot != partySlotIndex && !newlyRegistered)
        {
            if (!partyStore.TrySwapSpawnGridIndices(partySlotIndex, occupiedSlot))
                return false;

            ClearPendingReadyPanelInfoSelection(btn);
            RefreshInfoPanelPartyEditState();
            return true;
        }

        // 아직 등록되지 않은 캐릭터는 기존의 파티원 교체 규칙을 유지합니다.
        if (occupiedSlot >= 0 && occupiedSlot != partySlotIndex)
        {
            string previousCharacterId = partyStore.GetCharacterId(occupiedSlot);
            int previousGridIndex = partyStore.GetSpawnGridIndex(occupiedSlot);
            partyStore.ClearSlot(occupiedSlot);

            if (!partyStore.SetCharacter(occupiedSlot, characterId) ||
                !partyStore.SetSpawnGridIndex(occupiedSlot, gridIndex))
            {
                partyStore.ClearSlot(occupiedSlot);
                if (!string.IsNullOrWhiteSpace(previousCharacterId))
                {
                    partyStore.SetCharacter(occupiedSlot, previousCharacterId);
                    if (previousGridIndex >= 0)
                        partyStore.SetSpawnGridIndex(occupiedSlot, previousGridIndex);
                }
                partySlotIndex = -1;
                return false;
            }

            partySlotIndex = occupiedSlot;
            if (!string.IsNullOrWhiteSpace(previousCharacterId))
                LobbyCharacterEquipmentReleaseUtility.ReleaseAll(previousCharacterId);
        }
        else
        {
            if (newlyRegistered)
            {
                for (int i = 0; i < partyStore.MaxPartyCountValue; i++)
                {
                    if (!string.IsNullOrWhiteSpace(partyStore.GetCharacterId(i)))
                        continue;

                    if (!partyStore.SetCharacter(i, characterId))
                        return false;

                    partySlotIndex = i;
                    break;
                }

                if (partySlotIndex < 0)
                    return false;
            }

            if (!partyStore.SetSpawnGridIndex(partySlotIndex, gridIndex))
            {
                if (newlyRegistered)
                    partyStore.ClearSlot(partySlotIndex);

                partySlotIndex = -1;
                return false;
            }
        }

        ClearPendingReadyPanelInfoSelection(btn);
        RefreshInfoPanelPartyEditState();
        return true;
    }

    private static void SelectInfoCharacterForReadyPanelPlacement(CharBtn btn)
    {
        if (btn == null)
            return;

        SpawnGridPanel[] panels = FindObjectsByType<SpawnGridPanel>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < panels.Length; i++)
        {
            if (panels[i] != null)
                panels[i].SelectInfoCharacterForPlacement(btn);
        }
    }

    private static void ClearPendingReadyPanelInfoSelection(CharBtn btn)
    {
        SpawnGridPanel[] panels = FindObjectsByType<SpawnGridPanel>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < panels.Length; i++)
        {
            if (panels[i] != null)
                panels[i].ClearInfoCharacterPlacementSelection(btn);
        }
    }

    private static void SelectCharacterForReadyPanelPlacement(int partySlotIndex)
    {
        if (partySlotIndex < 0)
            return;

        SpawnGridPanel[] panels = FindObjectsByType<SpawnGridPanel>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < panels.Length; i++)
        {
            if (panels[i] != null)
                panels[i].SelectPartySlotForPlacement(partySlotIndex);
        }
    }

    private static void ClearReadyPanelPlacementSelection(int partySlotIndex)
    {
        if (partySlotIndex < 0)
            return;

        SpawnGridPanel[] panels = FindObjectsByType<SpawnGridPanel>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < panels.Length; i++)
        {
            if (panels[i] != null)
                panels[i].ClearSelectionForPartySlot(partySlotIndex);
        }
    }

    private void RefreshInfoPanelPartyEditState()
    {
        ResetPendingSelectionFromRuntime();
        RefreshPartyViews();
        RefreshAllSelectedPartyMarkers();
        SyncRuntimeSnapshotFromPendingSelection();
        LobbyInfoPanelUI.RefreshAll();
        LobbyEquipPanelUI.RefreshAllCharacterData();
        LobbyPartyCharacterSettingOpenButton.RefreshAll();
        SavePartySelectionImmediately();
    }

    /// <summary>
    /// Ready_Panel 파티 편성/배치 변경을 즉시 저장합니다.
    /// 게임을 바로 종료해도 마지막 등록 상태가 다음 실행에서 복원되도록 합니다.
    /// </summary>
    private static void SavePartySelectionImmediately()
    {
        if (SaveSystem.Instance != null)
            SaveSystem.Instance.SaveCurrentProgress();
    }

    public void ToggleButtonPartyMarker(CharBtn btn)
    {
        ToggleButtonPartyMarker(btn, true);
    }

    public void ToggleButtonPartyMarker(CharBtn btn, bool withClickSound)
    {
        if (btn == null)
            return;

        if (btn.IsLocked || !HasUsableCharacterData(btn))
            return;

        if (!btn.PrepareCharacterForPartyAction(withClickSound))
            return;

        string characterId = btn.CharacterId;

        if (string.IsNullOrWhiteSpace(characterId))
            return;

        SteamLobbyPartySynchronizer synchronizer = SteamLobbyPartySynchronizer.Instance;

        if (synchronizer != null && synchronizer.IsNetworkPartyActive)
        {
            synchronizer.RequestAutomaticCharacterToggle(characterId);
            return;
        }

        EnsurePendingSlotCount();

        int registeredSlot = pendingCharacterIds.IndexOf(characterId);

        if (registeredSlot >= 0)
        {
            // 선택 해제 시 해당 슬롯만 비운다.
            // 뒤 슬롯의 캐릭터를 앞으로 당기지 않는다.
            pendingCharacterIds[registeredSlot] = string.Empty;
        }
        else
        {
            int emptySlot = FindFirstEmptyPendingSlot();

            if (emptySlot < 0)
            {
                Debug.LogWarning("[Party] 빈 파티 슬롯이 없습니다.");
                return;
            }

            pendingCharacterIds[emptySlot] = characterId;
        }

        RefreshAllSelectedPartyMarkers();

        // 캐릭터 버튼을 누르는 즉시 실제 파티 데이터에 반영한다.
        // LobbyMainPanel이 현재 비활성화되어 있어도 PartySlot이 다시 활성화될 때
        // PartyRuntimeStore의 최신 편성 정보를 읽어 정상적으로 표시할 수 있다.
        ApplyPendingSelectionToRuntime();
        RefreshPartyViews();
        SyncRuntimeSnapshotFromPendingSelection();
        SavePartySelectionImmediately();
    }

    private bool PendingSelectionContainsCharacter(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            return false;

        for (int i = 0; i < pendingCharacterIds.Count; i++)
        {
            if (string.Equals(
                    pendingCharacterIds[i],
                    characterId,
                    System.StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    public int FindPendingPartySlot(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            return -1;

        return pendingCharacterIds.IndexOf(characterId);
    }

    /// <summary>
    /// 기존 SelectButton 연결을 위한 호환 메서드입니다.
    /// 현재는 캐릭터 버튼을 누르는 즉시 파티 편성이 저장되므로
    /// SelectButton을 사용하거나 씬에 배치할 필요가 없습니다.
    /// </summary>
    public void ConfirmCurrentCharacter()
    {
        ConfirmCurrentCharacter(true);
    }

    /// <summary>
    /// 기존 UnityEvent 연결이 남아 있어도 오류가 발생하지 않도록 유지합니다.
    /// 파티 데이터는 이미 즉시 반영되어 있으므로 추가 편성이나 슬롯 이동은 하지 않습니다.
    /// </summary>
    public void ConfirmCurrentCharacter(bool withClickSound)
    {
        RefreshPartyViews();
        RefreshAllSelectedPartyMarkers();
    }

    public void RefreshFromPartyRuntime()
    {
        if (IsNetworkPartyActive())
        {
            RefreshFromNetworkPartyState();
            return;
        }

        ResetPendingSelectionFromRuntime();
        RefreshPartyViews();
        RefreshAllSelectedPartyMarkers();
    }

    public void RefreshFromNetworkPartyState()
    {
        SubscribeNetworkPartyEvents();
        ResetPendingSelectionFromRuntime();
        ApplyNetworkViewedCharacter();
        RefreshPartyViews();
        RefreshAllSelectedPartyMarkers();
    }

    /// <summary>
    /// CharacterSettingPanel을 외부 파티 슬롯에서 열 때,
    /// CharacterSelect의 현재 선택 버튼도 해당 캐릭터로 맞춥니다.
    /// 파티 편성 자체는 변경하지 않습니다.
    /// </summary>
    public bool SelectViewedCharacterForSetting(string characterId)
    {
        AutoBindCharButtonsIfNeeded();

        int index = FindButtonIndexByCharacterId(characterId);
        if (index < 0)
            return false;

        CharBtn button = charBtns[index];
        if (button == null || !CanShowCharacterData(button, characterId))
            return false;

        centerIndex = index;
        RefreshFixedButtons();
        RefreshViewedCharacterButtons(true);

        CreateOrUpdateRuntimeData(button);
        SelectCenterCharacterState(button, characterId, false);
        ShowPreview(characterId);

        return true;
    }

    /// <summary>
    /// 빈 파티 슬롯에서 CharacterSettingPanel을 열 때 사용합니다.
    /// CharacterSelect의 앞쪽 버튼부터 확인하여 현재 파티에 아직 편성되지 않은
    /// 사용 가능한 캐릭터를 선택합니다. 파티 편성 자체는 변경하지 않습니다.
    /// </summary>
    public bool TrySelectFirstUnassignedCharacterForSetting(out string characterId)
    {
        characterId = null;
        AutoBindCharButtonsIfNeeded();

        if (DataManager.Instance == null || DataManager.Instance.PartyRuntimeStore == null)
            return false;

        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;

        for (int i = 0; i < charBtns.Count; i++)
        {
            CharBtn button = charBtns[i];
            if (button == null || button.IsLocked || !HasUsableCharacterData(button))
                continue;

            string candidateId = button.CharacterId;
            if (string.IsNullOrWhiteSpace(candidateId))
                continue;

            if (partyStore.FindCharacterSlot(candidateId) >= 0)
                continue;

            if (!SelectViewedCharacterForSetting(candidateId))
                continue;

            characterId = candidateId;
            return true;
        }

        return false;
    }

    public void ShowCurrentPreviewNormal()
    {
        if (TryGetCurrentPreviewAnimator(out ButtonResponsiveSpriteAnimator animator))
            animator.ShowNormal();
    }

    public void ShowCurrentPreviewSkill()
    {
        if (TryGetCurrentPreviewAnimator(out ButtonResponsiveSpriteAnimator animator))
            animator.ShowSkill();
    }

    public void ShowCurrentPreviewRune()
    {
        if (TryGetCurrentPreviewAnimator(out ButtonResponsiveSpriteAnimator animator))
            animator.ShowRune();
    }

    private int GetMaxPartyCount()
    {
        if (DataManager.Instance == null)
            return 3;

        return DataManager.Instance.PartyRuntimeStore.MaxPartyCountValue;
    }


    private void EnsurePendingSlotCount()
    {
        int maxPartyCount = GetMaxPartyCount();

        while (pendingCharacterIds.Count < maxPartyCount)
            pendingCharacterIds.Add(string.Empty);

        if (pendingCharacterIds.Count > maxPartyCount)
            pendingCharacterIds.RemoveRange(maxPartyCount, pendingCharacterIds.Count - maxPartyCount);
    }

    private int FindFirstEmptyPendingSlot()
    {
        EnsurePendingSlotCount();

        for (int i = 0; i < pendingCharacterIds.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(pendingCharacterIds[i]))
                return i;
        }

        return -1;
    }

    private void ResetPendingSelectionFromRuntime()
    {
        pendingCharacterIds.Clear();
        runtimeCharacterIdsSnapshot.Clear();

        int maxPartyCount = GetMaxPartyCount();

        for (int i = 0; i < maxPartyCount; i++)
            pendingCharacterIds.Add(string.Empty);

        if (DataManager.Instance != null)
        {
            PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;

            for (int i = 0; i < maxPartyCount; i++)
            {
                string characterId = partyStore.GetCharacterId(i);

                if (string.IsNullOrWhiteSpace(characterId))
                    continue;

                // 런타임 파티의 슬롯 번호를 그대로 유지한다.
                pendingCharacterIds[i] = characterId;
            }
        }

        SyncRuntimeSnapshotFromPendingSelection();
        RefreshAllSelectedPartyMarkers();
    }

    private void SyncRuntimeSnapshotFromPendingSelection()
    {
        runtimeCharacterIdsSnapshot.Clear();

        for (int i = 0; i < pendingCharacterIds.Count; i++)
            runtimeCharacterIdsSnapshot.Add(pendingCharacterIds[i]);
    }

    private bool HasPendingSelectionChanged()
    {
        if (pendingCharacterIds.Count != runtimeCharacterIdsSnapshot.Count)
            return true;

        for (int i = 0; i < pendingCharacterIds.Count; i++)
        {
            if (pendingCharacterIds[i] != runtimeCharacterIdsSnapshot[i])
                return true;
        }

        return false;
    }

    private bool TryHandleNetworkCharacterClick(
        CharBtn btn,
        bool playPartyActionSound)
    {
        SteamLobbyPartySynchronizer synchronizer = SteamLobbyPartySynchronizer.Instance;

        if (synchronizer == null || !synchronizer.IsNetworkPartyActive)
            return false;

        if (btn == null || btn.IsLocked || !HasUsableCharacterData(btn))
            return true;

        string characterId = btn.CharacterId;

        if (string.IsNullOrWhiteSpace(characterId))
            return true;

        string viewedCharacterId = synchronizer.GetLocalViewedCharacterId();

        if (viewedCharacterId != characterId)
        {
            synchronizer.RequestViewedCharacter(characterId);
            return true;
        }

        ToggleButtonPartyMarker(btn, playPartyActionSound);
        return true;
    }

    private void ApplyNetworkViewedCharacter()
    {
        SteamLobbyPartySynchronizer synchronizer = SteamLobbyPartySynchronizer.Instance;

        if (synchronizer == null || !synchronizer.IsNetworkPartyActive)
            return;

        string viewedCharacterId = synchronizer.GetLocalViewedCharacterId();
        int viewedIndex = FindButtonIndexByCharacterId(viewedCharacterId);

        if (viewedIndex < 0)
        {
            ClearNetworkViewedCharacter();
            return;
        }

        centerIndex = viewedIndex;
        RefreshFixedButtons();

        if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
        {
            RefreshViewedCharacterButtons(true);
            return;
        }

        RefreshCenterInfo();
    }

    private void ClearNetworkViewedCharacter()
    {
        RefreshViewedCharacterButtons(true);

        if (isActiveAndEnabled && gameObject.activeInHierarchy)
            ClearCenterCharacterInfo();
    }

    private int FindButtonIndexByCharacterId(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            return -1;

        for (int i = 0; i < charBtns.Count; i++)
        {
            if (charBtns[i] != null && charBtns[i].CharacterId == characterId)
                return i;
        }

        return -1;
    }

    private bool IsNetworkPartyActive()
    {
        SteamLobbyPartySynchronizer synchronizer = SteamLobbyPartySynchronizer.Instance;
        return synchronizer != null && synchronizer.IsNetworkPartyActive;
    }

    private void SubscribeNetworkPartyEvents()
    {
        SteamLobbyPartySynchronizer synchronizer = SteamLobbyPartySynchronizer.Instance;

        if (subscribedPartySynchronizer == synchronizer)
            return;

        UnsubscribeNetworkPartyEvents();
        subscribedPartySynchronizer = synchronizer;

        if (subscribedPartySynchronizer != null)
            subscribedPartySynchronizer.PartyStateApplied += HandleNetworkPartyStateApplied;
    }

    private void UnsubscribeNetworkPartyEvents()
    {
        if (subscribedPartySynchronizer == null)
            return;

        subscribedPartySynchronizer.PartyStateApplied -= HandleNetworkPartyStateApplied;
        subscribedPartySynchronizer = null;
    }

    private void HandleNetworkPartyStateApplied()
    {
        if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
            return;

        if (IsNetworkPartyActive())
            RefreshFromNetworkPartyState();
    }

    private void ClearNetworkViewedCharacterOnDisable()
    {
        SteamLobbyPartySynchronizer synchronizer = SteamLobbyPartySynchronizer.Instance;

        if (synchronizer != null && synchronizer.IsNetworkPartyActive)
            synchronizer.RequestClearViewedCharacter();
    }

    private void ApplyPendingSelectionToRuntime()
    {
        if (DataManager.Instance == null)
        {
            Debug.LogWarning("[CharPick] DataManager instance is missing.");
            return;
        }

        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;
        int maxPartyCount = partyStore.MaxPartyCountValue;

        EnsurePendingSlotCount();

        for (int i = 0; i < maxPartyCount; i++)
        {
            string characterId = i < pendingCharacterIds.Count
                ? pendingCharacterIds[i]
                : string.Empty;
            string previousCharacterId = partyStore.GetCharacterId(i);

            if (!string.IsNullOrWhiteSpace(previousCharacterId) &&
                !string.Equals(previousCharacterId, characterId, System.StringComparison.Ordinal) &&
                !PendingSelectionContainsCharacter(previousCharacterId))
            {
                LobbyCharacterEquipmentReleaseUtility.ReleaseAll(previousCharacterId);
            }

            if (string.IsNullOrWhiteSpace(characterId))
            {
                partyStore.ClearSlot(i);
                continue;
            }

            bool characterChanged = !string.IsNullOrWhiteSpace(previousCharacterId) &&
                                    !string.Equals(previousCharacterId, characterId, System.StringComparison.Ordinal);

            if (characterChanged)
                partyStore.ClearSlot(i);

            // 시작 위치는 자동 지정하지 않습니다.
            // 새로 등록된 캐릭터는 Ready_Panel의 Grid01~15에서 사용자가 직접 배치합니다.
            partyStore.SetCharacter(i, characterId);
        }
    }

    private void SaveCharacterToEnteredPartySlot(CharBtn btn)
    {
        if (btn == null)
            return;

        if (DataManager.Instance == null)
        {
            Debug.LogWarning("[CharPick] DataManager instance is missing.");
            return;
        }

        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;
        string characterId = btn.CharacterId;
        int enteredSlot = partyEditTargetSlot;

        if (enteredSlot < 0 && CharacterSelectionState.Instance != null)
            enteredSlot = CharacterSelectionState.Instance.CurrentPartySlotIndex;

        if (enteredSlot < 0 || enteredSlot >= partyStore.MaxPartyCountValue)
        {
            Debug.LogWarning("[Party] 선택된 파티 슬롯이 없습니다.");
            return;
        }

        for (int i = 0; i < partyStore.MaxPartyCountValue; i++)
        {
            if (i == enteredSlot)
                continue;

            if (partyStore.GetCharacterId(i) != characterId)
                continue;

            partyStore.ClearSlot(i);
        }

        string previousCharacterId = partyStore.GetCharacterId(enteredSlot);
        if (!string.IsNullOrWhiteSpace(previousCharacterId) &&
            !string.Equals(previousCharacterId, characterId, System.StringComparison.Ordinal))
        {
            LobbyCharacterEquipmentReleaseUtility.ReleaseAll(previousCharacterId);
        }

        if (!string.IsNullOrWhiteSpace(previousCharacterId) &&
            !string.Equals(previousCharacterId, characterId, System.StringComparison.Ordinal))
        {
            // 교체된 캐릭터가 기존 캐릭터의 시작 위치를 자동으로 이어받지 않도록 초기화합니다.
            partyStore.ClearSlot(enteredSlot);
        }

        // 시작 위치는 Ready_Panel에서 직접 선택합니다.
        partyStore.SetCharacter(enteredSlot, characterId);
    }

    private void RefreshPartyViews()
    {
        SpawnGridPanel[] spawnGridPanels = FindObjectsByType<SpawnGridPanel>(FindObjectsSortMode.None);

        for (int i = 0; i < spawnGridPanels.Length; i++)
        {
            if (spawnGridPanels[i] == null)
                continue;

            spawnGridPanels[i].Refresh();
        }
    }

    private void RefreshAllSelectedPartyMarkers()
    {
        for (int i = 0; i < charBtns.Count; i++)
        {
            if (charBtns[i] != null)
                charBtns[i].RefreshSelectedPartyMarker();
        }
    }

    private void CreateOrUpdateRuntimeData(CharBtn btn)
    {
        if (btn == null)
            return;

        if (DataManager.Instance == null)
        {
            Debug.LogWarning("[CharPick] DataManager instance is missing.");
            return;
        }

        string characterId = btn.CharacterId;

        if (string.IsNullOrWhiteSpace(characterId))
            return;

        if (!DataManager.Instance.CharacterDatabase.TryGet(characterId, out var master))
        {
            Debug.LogWarning("[CharPick] Character master not found: " + characterId);
            return;
        }

        var runtimeStore = DataManager.Instance.CharacterRuntimeStore;

        if (runtimeStore.TryGet(characterId, out var runtime))
        {
            if (LobbyCharacterAccess.IsLocked(characterId)) return;
            // 이전 버전에서 MaxHP 없이 생성된 캐릭터 런타임을 복구합니다.
            if (runtime.MaxHP <= 0)
            {
                runtime.MaxHP = Mathf.Max(1, master.MaxHP);
                if (runtime.CurrentHP <= 1)
                    runtime.CurrentHP = runtime.MaxHP;
            }
            if (runtime.MaxCost <= 0)
                runtime.MaxCost = Mathf.Max(0, master.MaxCost);
            if (runtime.CostRecovery <= 0)
                runtime.CostRecovery = Mathf.Max(0, master.CostRecovery);

            CharacterStartingRelicUtility.EnsureStartingRelicEquippedIfEmpty(
                runtime,
                master,
                DataManager.Instance.RelicDatabase);
            return;
        }

        runtime = new CharacterRuntimeData
        {
            CharacterId = master.CharacterId,
            Level = 1,
            Exp = 0,

            MaxHP = master.MaxHP,
            MaxCost = master.MaxCost,
            CostRecovery = master.CostRecovery,
            CurrentHP = master.MaxHP,
            CurrentCost = master.MaxCost,
            CurrentResource = 0,
            CurrentMoveLevel = 0,

            IsUnlocked = master.IsDefaultProvided,

            MoveSkillId = "S_Move_1",
            PassiveSkillId = master.PassiveSkill1,
            UniqueSkillId = master.UniqueSkill1,
            AbilitySkillId = master.CharacterSkill1,

            EquippedSkillIds = new string[4]
            {
                master.UniqueSkill1,
                master.CharacterSkill1,
                "",
                ""
            },

            EquippedRuneIds = new string[6],
            EquippedRelicIds = CharacterStartingRelicUtility.CreateStartingRelicSlots(master)
        };

        CharacterStartingRelicUtility.InitializeActiveRelicUses(
            runtime,
            DataManager.Instance.RelicDatabase);

        runtimeStore.AddOrUpdate(runtime);
    }

    public void BeginDrag(PointerEventData eventData)
    {
        // 고정형 캐릭터 버튼 목록에서는 드래그로 캐릭터를 넘기지 않는다.
    }

    public void Drag(PointerEventData eventData)
    {
        // 고정형 캐릭터 버튼 목록에서는 드래그로 캐릭터를 넘기지 않는다.
    }

    public void EndDrag(PointerEventData eventData)
    {
        // 고정형 캐릭터 버튼 목록에서는 드래그로 캐릭터를 넘기지 않는다.
    }

    private void EnsureReadyPanelGridController()
    {
        GameObject[] roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();

        for (int i = 0; i < roots.Length; i++)
        {
            Transform readyPanel = FindChildByNameRecursive(roots[i].transform, "Ready_Panel");
            if (readyPanel == null)
                continue;

            if (readyPanel.GetComponent<SpawnGridPanel>() == null)
                readyPanel.gameObject.AddComponent<SpawnGridPanel>();

            return;
        }
    }

    private static Transform FindChildByNameRecursive(Transform root, string targetName)
    {
        if (root == null || string.IsNullOrWhiteSpace(targetName))
            return null;

        if (string.Equals(root.name, targetName, System.StringComparison.OrdinalIgnoreCase))
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildByNameRecursive(root.GetChild(i), targetName);
            if (found != null)
                return found;
        }

        return null;
    }

    private void AutoBindCharButtonsIfNeeded()
    {
        if (!autoBindCharButtons)
            return;

        Transform root = ResolveCharButtonRoot();

        if (root == null)
            return;

        List<CharBtn> foundButtons = CollectCharButtons(root);

        if (foundButtons.Count <= 0)
            return;

        bool shouldReplace = charBtns == null || charBtns.Count != foundButtons.Count;

        if (!shouldReplace)
        {
            for (int i = 0; i < foundButtons.Count; i++)
            {
                if (charBtns[i] != foundButtons[i])
                {
                    shouldReplace = true;
                    break;
                }
            }
        }

        if (!shouldReplace)
            return;

        charBtns = foundButtons;

        for (int i = 0; i < charBtns.Count; i++)
        {
            if (charBtns[i] != null)
                charBtns[i].Init(this);
        }

        ClampCenterIndex();
    }

    private List<CharBtn> CollectCharButtons(Transform root)
    {
        List<CharBtn> result = new();

        if (root == null)
            return result;

        List<Transform> candidates = new();
        CollectCharButtonTransforms(root, candidates);

        candidates.Sort(CompareCharButtonTransforms);

        for (int i = 0; i < candidates.Count; i++)
        {
            Transform candidate = candidates[i];

            if (candidate == null)
                continue;

            CharBtn btn = candidate.GetComponent<CharBtn>();

            if (btn == null && IsCharButtonName(candidate.name))
                btn = candidate.gameObject.AddComponent<CharBtn>();

            if (btn == null)
                continue;

            if (result.Contains(btn))
                continue;

            result.Add(btn);
        }

        return result;
    }

    private void CollectCharButtonTransforms(Transform root, List<Transform> result)
    {
        if (root == null || result == null)
            return;

        CharBtn rootButton = root.GetComponent<CharBtn>();

        if (rootButton != null || IsCharButtonName(root.name))
            result.Add(root);

        for (int i = 0; i < root.childCount; i++)
            CollectCharButtonTransforms(root.GetChild(i), result);
    }

    private static bool IsCharButtonName(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return false;

        return objectName.StartsWith("CharBtn_", System.StringComparison.OrdinalIgnoreCase);
    }

    private static int CompareCharButtonTransforms(Transform a, Transform b)
    {
        int aIndex = ExtractTrailingNumber(a != null ? a.name : string.Empty);
        int bIndex = ExtractTrailingNumber(b != null ? b.name : string.Empty);

        if (aIndex != bIndex)
            return aIndex.CompareTo(bIndex);

        int aSibling = a != null ? a.GetSiblingIndex() : 0;
        int bSibling = b != null ? b.GetSiblingIndex() : 0;

        return aSibling.CompareTo(bSibling);
    }

    private static int ExtractTrailingNumber(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return int.MaxValue;

        int end = value.Length - 1;

        while (end >= 0 && char.IsDigit(value[end]))
            end--;

        if (end >= value.Length - 1)
            return int.MaxValue;

        string numberText = value.Substring(end + 1);

        if (int.TryParse(numberText, out int number))
            return number;

        return int.MaxValue;
    }

    private Transform ResolveCharButtonRoot()
    {
        if (charButtonRoot != null)
            return charButtonRoot;

        if (charBtns != null)
        {
            for (int i = 0; i < charBtns.Count; i++)
            {
                if (charBtns[i] != null && charBtns[i].transform.parent != null)
                    return charBtns[i].transform.parent;
            }
        }

        return transform;
    }

    private void ClampCenterIndex()
    {
        if (charBtns == null || charBtns.Count <= 0)
        {
            centerIndex = 0;
            return;
        }

        centerIndex = Mathf.Clamp(centerIndex, 0, charBtns.Count - 1);
    }

    private void ClearViewedCharacterStateForInfoPanel()
    {
        for (int i = 0; i < charBtns.Count; i++)
        {
            if (charBtns[i] != null)
                charBtns[i].SetViewedCharacter(false, true);
        }
    }

    private void RefreshCenterInfo(bool playCharacterChangeSound = false)
    {
        if (charBtns.Count <= 0)
            return;

        ClampCenterIndex();
        RefreshViewedCharacterButtons();

        if (centerIndex < 0 || centerIndex >= charBtns.Count)
            return;

        CharBtn centerBtn = charBtns[centerIndex];

        if (centerBtn == null)
        {
            ClearCenterCharacterInfo();
            return;
        }

        string characterId = centerBtn.CharacterId;

        if (!CanShowCharacterData(centerBtn, characterId))
        {
            ClearCenterCharacterInfo();
            return;
        }

        CreateOrUpdateRuntimeData(centerBtn);
        SelectCenterCharacterState(centerBtn, characterId, playCharacterChangeSound);
        ShowPreview(characterId);

        if (setting != null)
            setting.OpenCharacterSetting(characterId);
    }

    private void RefreshViewedCharacterButtons(bool immediate = false)
    {
        SteamLobbyPartySynchronizer synchronizer = SteamLobbyPartySynchronizer.Instance;
        bool isNetworkPartyActive = synchronizer != null && synchronizer.IsNetworkPartyActive;

        for (int i = 0; i < charBtns.Count; i++)
        {
            CharBtn button = charBtns[i];

            if (button == null)
                continue;

            if (isNetworkPartyActive)
            {
                string characterId = button.CharacterId;
                button.SetNetworkViewedCharacterState(
                    synchronizer.IsLocalViewingCharacter(characterId),
                    synchronizer.IsCharacterViewedByRemoteMember(characterId),
                    immediate);
                continue;
            }

            button.SetViewedCharacter(i == centerIndex, immediate);
        }
    }

    private bool CanShowCharacterData(CharBtn btn, string characterId)
    {
        if (btn == null)
            return false;

        if (btn.IsLocked)
            return false;

        return HasUsableCharacterData(btn);
    }

    private bool HasUsableCharacterData(CharBtn btn)
    {
        if (btn == null)
            return false;

        string characterId = btn.CharacterId;

        if (string.IsNullOrWhiteSpace(characterId))
            return false;

        if (DataManager.Instance == null)
            return false;

        if (DataManager.Instance.CharacterDatabase == null)
            return false;

        return DataManager.Instance.CharacterDatabase.TryGet(characterId, out _);
    }

    private void ClearCenterCharacterInfo()
    {
        ShowPreview(null);

        if (CharacterSelectionState.Instance != null)
            CharacterSelectionState.Instance.SelectCharacter(CharacterType.None, null);

        if (setting != null)
            setting.Clear();
    }

    private void SelectCenterCharacterState(CharBtn btn, string characterId, bool userInitiated = false)
    {
        if (btn == null)
            return;

        if (CharacterSelectionState.Instance == null)
            return;

        string previousCharacterId = CharacterSelectionState.Instance.CurrentCharacterId;
        CharacterSelectionState.Instance.SelectCharacter(btn.CharacterType, characterId);
        if (ShouldPlayCharacterChangeSound(userInitiated, previousCharacterId, characterId))
            AudioManager.Instance?.PlaySfx(characterChangeSfxId);
    }

    public static bool ShouldPlayCharacterChangeSound(
        bool userInitiated,
        string previousCharacterId,
        string nextCharacterId)
    {
        return userInitiated &&
               !string.IsNullOrWhiteSpace(nextCharacterId) &&
               !string.Equals(previousCharacterId, nextCharacterId, System.StringComparison.Ordinal);
    }


    /// <summary>
    /// 플레이 중 교체되는 프리뷰를 Unity Inspector가 선택하고 있으면 Destroy 직전에
    /// 안전한 오브젝트로 선택을 옮겨 Editor의 SerializedObject/MissingReference 오류를 방지합니다.
    /// 빌드에는 UnityEditor 코드가 포함되지 않습니다.
    /// </summary>
    private void ReleaseEditorSelectionFromPreview(GameObject preview)
    {
#if UNITY_EDITOR
        if (preview == null)
            return;

        GameObject selected = UnityEditor.Selection.activeGameObject;
        if (selected == null)
            return;

        Transform selectedTransform = selected.transform;
        Transform previewTransform = preview.transform;
        if (selectedTransform != previewTransform && !selectedTransform.IsChildOf(previewTransform))
            return;

        GameObject safeTarget = previewRoot != null ? previewRoot.gameObject : gameObject;
        UnityEditor.Selection.activeGameObject = safeTarget;
#endif
    }

    private void ReleaseEditorSelectionFromAllPreviews()
    {
#if UNITY_EDITOR
        GameObject selected = UnityEditor.Selection.activeGameObject;
        if (selected == null)
            return;

        Transform selectedTransform = selected.transform;
        foreach (KeyValuePair<string, GameObject> pair in previewCache)
        {
            GameObject preview = pair.Value;
            if (preview == null)
                continue;

            Transform previewTransform = preview.transform;
            if (selectedTransform == previewTransform || selectedTransform.IsChildOf(previewTransform))
            {
                UnityEditor.Selection.activeGameObject = previewRoot != null ? previewRoot.gameObject : gameObject;
                return;
            }
        }
#endif
    }

    private void ShowPreview(string characterId)
    {
        if (previewRoot == null)
            return;

        string normalizedId = string.IsNullOrWhiteSpace(characterId) ? null : characterId.Trim();
        if (!string.IsNullOrEmpty(normalizedId) &&
            string.Equals(normalizedId, currentPreviewCharacterId, System.StringComparison.OrdinalIgnoreCase) &&
            currentPreview != null)
        {
            if (!currentPreview.activeSelf)
                currentPreview.SetActive(true);
            return;
        }

        if (currentPreview != null)
            currentPreview.SetActive(false);

        currentPreview = null;
        currentPreviewCharacterId = normalizedId;

        if (string.IsNullOrEmpty(normalizedId))
            return;

        if (previewCache.TryGetValue(normalizedId, out GameObject cachedPreview) && cachedPreview != null)
        {
            currentPreview = cachedPreview;
            currentPreview.transform.SetParent(previewRoot, false);
            currentPreview.transform.localScale = Vector3.one * 0.4f;
            currentPreview.SetActive(true);
            PlayPreviewBackgroundAnim();
            return;
        }

        if (DataManager.Instance == null)
        {
            Debug.LogWarning("[CharPick] DataManager instance is missing.");
            return;
        }

        if (DataManager.Instance.CharacterPrefabDatabase == null)
        {
            Debug.LogWarning("[CharPick] CharacterPrefabDatabase is missing.");
            return;
        }

        if (!DataManager.Instance.CharacterPrefabDatabase.TryGetPreviewUIPrefab(normalizedId, out var prefab))
        {
            Debug.LogWarning("[CharPick] PreviewUIPrefab not found: " + normalizedId);
            return;
        }

        if (prefab == null)
            return;

        currentPreview = Instantiate(prefab, previewRoot, false);
        currentPreview.name = "Preview_" + normalizedId;
        currentPreview.transform.localScale = Vector3.one * 0.4f;
        previewCache[normalizedId] = currentPreview;

        PlayPreviewBackgroundAnim();
    }

    private void ConfigurePreviewCanvasScaler()
    {
        if (previewRoot == null)
            return;

        Canvas canvas = previewRoot.GetComponentInParent<Canvas>();
        if (canvas == null)
            return;

        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler == null)
            return;

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0f;
    }

    private bool TryGetCurrentPreviewAnimator(out ButtonResponsiveSpriteAnimator animator)
    {
        animator = null;

        if (currentPreview == null)
            return false;

        animator = currentPreview.GetComponentInChildren<ButtonResponsiveSpriteAnimator>(true);
        return animator != null;
    }

    private void CachePreviewBackgroundScale()
    {
        if (previewBackground == null)
            return;

        previewBackgroundOriginalScale = previewBackground.localScale;
        hasPreviewBackgroundOriginalScale = true;
    }

    private void PlayPreviewBackgroundAnim()
    {
        if (previewBackground == null)
            return;

        if (!hasPreviewBackgroundOriginalScale)
            CachePreviewBackgroundScale();

        if (bgAnimRoutine != null)
            StopCoroutine(bgAnimRoutine);

        previewBackground.localScale = previewBackgroundOriginalScale;
        bgAnimRoutine = StartCoroutine(PreviewBackgroundAnimRoutine());
    }

    private IEnumerator PreviewBackgroundAnimRoutine()
    {
        Vector3 originalScale = previewBackgroundOriginalScale;

        float startX = originalScale.x;
        float y = originalScale.y;
        float z = originalScale.z;

        float timer = 0f;

        while (timer < bgShrinkDuration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / bgShrinkDuration);
            float x = Mathf.Lerp(startX, 0f, t);

            previewBackground.localScale = new Vector3(x, y, z);

            yield return null;
        }

        previewBackground.localScale = new Vector3(0f, y, z);

        timer = 0f;

        while (timer < bgExpandDuration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / bgExpandDuration);
            float x = Mathf.Lerp(0f, startX, t);

            previewBackground.localScale = new Vector3(x, y, z);

            yield return null;
        }

        previewBackground.localScale = originalScale;
        bgAnimRoutine = null;
    }

    internal void RefreshReadyAvailability()
    {
        if (isStarted && ResolveCharacterSelectUsage() == CharacterSelectUsage.InfoPanelPartyEdit)
            RefreshFixedButtons();
    }

    private void RefreshFixedButtons()
    {
        bool ready = ResolveCharacterSelectUsage() == CharacterSelectUsage.InfoPanelPartyEdit;
        RectTransform first = null, last = null;
        for (int i = 0; i < charBtns.Count; i++)
        {
            CharBtn btn = charBtns[i];

            if (btn == null)
                continue;

            if (ready)
            {
                var database = DataManager.Instance?.CharacterDatabase;
                bool available = !string.IsNullOrWhiteSpace(btn.CharacterId) && database != null &&
                    database.TryGet(btn.CharacterId, out var master) && master != null &&
                    !string.IsNullOrWhiteSpace(master.Name);
                if (btn.gameObject.activeSelf != available)
                    btn.gameObject.SetActive(available);
                if (!available) continue;
                btn.SetReadyLocked(LobbyCharacterAccess.IsLocked(btn.CharacterId));
                if (btn.transform is RectTransform slot)
                {
                    if (first == null || slot.GetSiblingIndex() < first.GetSiblingIndex()) first = slot;
                    if (last == null || slot.GetSiblingIndex() > last.GetSiblingIndex()) last = slot;
                }
            }
            btn.SetVisible(true);
            btn.SetCenter(false);
        }

        if (first != null && isActiveAndEnabled && TryGetComponent(out HorizontalLayoutGroup layout))
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform);
            PositionReadyHint(readyLeftHint, first, true, layout.spacing);
            PositionReadyHint(readyRightHint, last, false, layout.spacing);
        }
    }

    internal static void PositionReadyHint(RectTransform hint, RectTransform slot, bool left, float gap)
    {
        if (hint == null) return;

        // Use the layout bounds so hover scaling never moves the hints.
        Vector3 edge = slot.localPosition;
        edge.x += left ? slot.rect.xMin : slot.rect.xMax;
        float edgeX = hint.parent.InverseTransformPoint(slot.parent.TransformPoint(edge)).x;
        Vector3 position = hint.localPosition;
        position.x = edgeX + (left ? -gap - hint.rect.xMax : gap - hint.rect.xMin);
        hint.localPosition = position;
    }


}
