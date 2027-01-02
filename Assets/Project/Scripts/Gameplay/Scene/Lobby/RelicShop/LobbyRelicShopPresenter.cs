using System;
using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Components;
using UnityEngine.UI;
using UnityEngine.Serialization;

public sealed class LobbyRelicShopPresenter : MonoBehaviour
{
    private const int RelicDescriptionSlotCount = 3;
    [Tooltip("패드 포커스가 있는 유물의 Backline 색입니다. 알파는 Backline의 현재 값을 유지합니다.")]
    [SerializeField] private Color focusedBacklineColor = new Color32(0xDD, 0xDD, 0xDD, 0xFF);

    [SerializeField] private Transform[] worldAnchors = new Transform[3];
    [SerializeField] private LobbyBlueDustiumHudUI blueDustiumHud;
    [SerializeField] private Vector2 skillUpgradeButtonStartPosition = new(2400f, 200f);
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private LobbyRelicOfferButtonUI[] offerButtons = new LobbyRelicOfferButtonUI[3];
    [SerializeField] private LobbyRelicRefreshButtonUI refreshButton;
    [SerializeField] private RelicEffectTooltipFallbackUI effectTooltip;
    [SerializeField, HideInInspector] private LobbyRelicRefreshButtonUI[] refreshButtons = Array.Empty<LobbyRelicRefreshButtonUI>();
    [SerializeField] private GameObject[] relicDescriptionRoots = new GameObject[RelicDescriptionSlotCount];

    [Header("Relic Rarity Text Colors")]
    [Tooltip("RecordPanelUI 색상을 사용할 수 없을 때 일반 등급 텍스트에 적용할 색상입니다.")]
    [SerializeField] private Color descriptionCommonColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);
    [Tooltip("RecordPanelUI 색상을 사용할 수 없을 때 사용할 레어 등급 색상입니다.")]
    [SerializeField] private Color descriptionRareColor = new Color32(0x52, 0x86, 0xC7, 0xFF);
    [Tooltip("RecordPanelUI 색상을 사용할 수 없을 때 사용할 에픽 등급 색상입니다.")]
    [SerializeField] private Color descriptionEpicColor = new Color32(0xA0, 0x72, 0xC2, 0xFF);
    [Tooltip("RecordPanelUI 색상을 사용할 수 없을 때 사용할 유니크 등급 색상입니다.")]
    [SerializeField] private Color descriptionUniqueColor = new Color32(0xCD, 0xA4, 0x52, 0xFF);

    private readonly TMP_Text[] relicDescriptionNameTexts = new TMP_Text[RelicDescriptionSlotCount];
    private readonly TMP_Text[] relicDescriptionRarityTexts = new TMP_Text[RelicDescriptionSlotCount];
    private readonly TMP_Text[] relicDescriptionBodyTexts = new TMP_Text[RelicDescriptionSlotCount];
    private readonly List<string>[] relicDescriptionEffectIds = new List<string>[RelicDescriptionSlotCount];
    private readonly List<StatusEffectRuntimeData> gamepadEffectPreview = new();
    private int shownGamepadEffectSlot = -1;
    internal bool ShowingGamepadEffects => GamepadNavigationRouter.LobbyEffectsEnabled;
    private readonly GameObject[] relicOfferRoots = new GameObject[RelicDescriptionSlotCount];
    private readonly GameObject[] relicCompletedRoots = new GameObject[RelicDescriptionSlotCount];
    private readonly Image[] relicBacklineImages = new Image[RelicDescriptionSlotCount];
    private readonly Color[] relicBacklineOriginalColors = new Color[RelicDescriptionSlotCount];
    private readonly Transform[] relicSlotRoots = new Transform[RelicDescriptionSlotCount];
    private readonly bool[] offerCardInteractionsBound = new bool[RelicDescriptionSlotCount];

    [Header("Purchase Transfer Sound")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string purchaseTransferStartSoundId = "";
    [SerializeField, Range(0f, 1f)] private float purchaseTransferStartSoundVolume = 0.5f;

    [Header("Purchase Animation")]
    [Tooltip("구매 효과가 처음 오른쪽 위로 튀어 오르는 UI 이동량입니다.")]
    [SerializeField] private Vector2 purchaseBounceOffset = new Vector2(180f, 120f);
    [Tooltip("오른쪽 위로 튀어 오르는 시간입니다. 처음에는 느리고 끝으로 갈수록 빨라집니다.")]
    [SerializeField, Min(0.01f)] private float purchaseBounceDuration = 0.18f;
    [Tooltip("튀어 오른 위치에서 Equip 버튼까지 돌진하는 시간입니다. 처음에는 느리고 끝으로 갈수록 빠르게 가속합니다.")]
    [SerializeField, Min(0.01f)] private float ringFlyDuration = 0.32f;
    [Tooltip("이동 효과가 생성될 때의 크기 배율입니다. 튜토리얼 파편과 동일한 방식으로 사용합니다.")]
    [SerializeField, Min(0.05f)] private float purchaseTransferStartScale = 2.5f;
    [FormerlySerializedAs("ringEndScale")]
    [Tooltip("Equip 타겟에 도착할 때 이동 효과의 최종 크기 배율입니다.")]
    [SerializeField, Min(0.05f)] private float purchaseTransferEndScale = 0.35f;
    [Tooltip("유물 구매 후 Equip 버튼으로 날아갈 원형 효과 Texture2D입니다. Texture Type은 Default를 사용할 수 있습니다.")]
    [SerializeField] private Texture2D purchaseTransferEffectTexture;
    [Tooltip("원형 효과의 UI 크기입니다.")]
    [SerializeField] private Vector2 purchaseTransferEffectSize = new Vector2(96f, 96f);
    [Tooltip("원형 효과가 최종적으로 들어갈 Equip 버튼 위치입니다. Equip 버튼 또는 버튼 아래의 빈 RectTransform을 직접 지정할 수 있습니다.")]
    [SerializeField] private RectTransform equipEffectTarget;

    [Header("Screen Space Purchase Transfer")]
    [Tooltip("모달 블러 위에서 재생할 범용 UI-월드 이동 구체 프리팹입니다.")]
    [SerializeField] private ScreenSpaceTransferOrbEffect screenSpaceTransferEffectPrefab;
    public ScreenSpaceTransferOrbEffect ScreenSpaceTransferEffectPrefab => screenSpaceTransferEffectPrefab;
    [Tooltip("유물 구매 구체가 도착할 Lobby_Icon/Icon_04(Storage) UI입니다.")]
    [SerializeField] private RectTransform purchaseTransferUiTarget;

    [Header("Purchase Animation Trail")]
    [Tooltip("이동 중 꼬리 잔상을 생성하는 간격입니다. 값이 작을수록 꼬리가 촘촘해집니다.")]
    [SerializeField, Min(0.005f)] private float trailSpawnInterval = 0.025f;
    [Tooltip("각 꼬리 잔상이 사라지는 데 걸리는 시간입니다.")]
    [SerializeField, Min(0.01f)] private float trailLifetime = 0.18f;
    [Tooltip("생성되는 꼬리의 시작 크기입니다. 1이면 본체와 같은 크기입니다.")]
    [SerializeField, Range(0.05f, 1f)] private float trailStartScale = 0.78f;
    [Tooltip("꼬리가 사라질 때의 최종 크기입니다.")]
    [SerializeField, Range(0f, 1f)] private float trailEndScale = 0.2f;
    [Tooltip("꼬리의 시작 불투명도입니다.")]
    [SerializeField, Range(0f, 1f)] private float trailStartAlpha = 0.48f;

    private readonly List<LobbyRelicOfferButtonUI> buttons = new();
    private Canvas ownerCanvas;
    private RecordPanelUI recordPanelUI;
    private bool missingPanelWarningLogged;
    private bool isPurchaseAnimating;
    private Coroutine purchaseAnimationCoroutine;
    private Coroutine initialTextRefreshCoroutine;
    private LobbyRelicOfferButtonUI purchaseConfirmSelectedButton;

    private void Awake()
    {
        ownerCanvas = GetComponentInParent<Canvas>();
        EnsureShopPanelReady();
        ProtectDynamicDescriptionTexts();
        InitializeSkillUpgradeButton(Camera.main);
    }

    private void OnEnable()
    {
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnLocaleTableReady;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady += OnLocaleTableReady;
        EnsureShopPanelReady();
        ProtectDynamicDescriptionTexts();
    }

    private void OnLocaleTableReady(UnityEngine.Localization.Locale _)
    {
        if (panelRoot != null && panelRoot.activeInHierarchy)
            RefreshOffers();
    }

    private void LateUpdate()
    {
        UpdateOfferBacklineColors(allowFocus: true);

        // 확인창이 ESC 등 외부 경로로 닫혀도 선택 확대 상태가 남지 않게 정리합니다.
        if (purchaseConfirmSelectedButton != null &&
            (UIManager.Instance == null || !UIManager.Instance.IsConfirmDialogOpen))
        {
            ClearPurchaseConfirmSelection();
        }
    }

    public void Open()
    {
        if (!LobbyFeatureLocks.TryOpen(LobbyFeature.Resonance))
            return;

        if (isPurchaseAnimating)
            return;

        // 다른 위치 모달이 열려 있으면 유물 상점을 중복으로 열지 않는다.
        if (LobbyPositionModalInputBlocker.IsBlockedByAnother(this))
            return;

        EnsureShopPanelReady();
        if (panelRoot == null)
            return;

        LobbyPositionModalInputBlocker.Block(this);
        RestoreShopPanelVisualState();
        LobbyPositionSharedModalBackground.ShowForPanel(panelRoot, this, Close);
        panelRoot.SetActive(true);
        RefreshOffers();

        if (initialTextRefreshCoroutine != null)
            StopCoroutine(initialTextRefreshCoroutine);
        initialTextRefreshCoroutine = StartCoroutine(RefreshOffersNextFrameRoutine());
    }

    /// <summary>
    /// 잠긴 공명을 눌렀을 때의 흐름입니다. 엘릭의 안내, 더스티움 사용 확인, 해금 순서로 진행합니다.
    /// </summary>
    internal static bool TryRequestUnlock()
    {
        LobbyRelicShopPresenter presenter =
            FindFirstObjectByType<LobbyRelicShopPresenter>(FindObjectsInactive.Include);
        Action onFinished = null;
        // 파티에 참가한 손님은 방장의 더스티움을 쓸 수 없으므로 안내 대사만 봅니다.
        if (presenter != null && CanLocalPlayerMutateHostOnlyState())
            onFinished = presenter.AskResonanceUnlock;

        return LobbyTutorialController.TryShowFeatureLine(
            LobbyTutorialController.DialogueMode.ResonanceLocked, onFinished);
    }

    private void AskResonanceUnlock()
    {
        LobbyRuntimeData runtime = DataManager.Instance?.LobbyRuntimeStore?.GetOrCreate();
        if (runtime == null || LobbyFeatureLocks.IsUnlocked(LobbyFeature.Resonance))
            return;

        if (runtime.BlueDustium < LobbyFeatureLocks.ResonanceUnlockCost)
        {
            LobbyTutorialController.TryShowFeatureLine(
                LobbyTutorialController.DialogueMode.ResonanceNotEnough);
            return;
        }

        if (UIManager.Instance == null)
            return;

        UIManager.Instance.ShowConfirmDialog(
            GameLocalization.Get(LobbyFeatureLocks.ResonanceUnlockConfirmKey),
            () =>
            {
                UIManager.Instance?.HideConfirmDialog();
                ConfirmResonanceUnlock();
            },
            () => UIManager.Instance?.HideConfirmDialog(),
            LobbyFeatureLocks.ResonanceUnlockCost,
            true);
    }

    private void ConfirmResonanceUnlock()
    {
        LobbyRuntimeData runtime = DataManager.Instance?.LobbyRuntimeStore?.GetOrCreate();
        if (runtime == null || runtime.IsResonanceUnlocked || !CanLocalPlayerMutateHostOnlyState() ||
            runtime.BlueDustium < LobbyFeatureLocks.ResonanceUnlockCost)
            return;

        runtime.BlueDustium -= LobbyFeatureLocks.ResonanceUnlockCost;
        runtime.IsResonanceUnlocked = true;

        // 저장에 실패하면 더스티움과 잠금 상태를 되돌립니다.
        if (SaveSystem.Instance?.SaveCurrentProgress() != true)
        {
            runtime.BlueDustium += LobbyFeatureLocks.ResonanceUnlockCost;
            runtime.IsResonanceUnlocked = false;
            SettingWarningUI.ShowMessage(GameLocalization.Get(LocalizationKeys.SystemMessage.SaveFailed));
            return;
        }

        LobbyBlueDustiumHudUI.RefreshAll();
        PublishHostSnapshotAfterLocalMutation();

        // 다른 패널이 로비를 가리고 있으면 연출이 보이지 않으므로 대사만 재생합니다.
        if (LobbyPositionModalInputBlocker.IsBlocked ||
            !LobbyUnlockCinematic.TryPlay(LobbyFeature.Resonance, ShowResonanceUnlockedLine))
            ShowResonanceUnlockedLine();
    }

    private static void ShowResonanceUnlockedLine()
    {
        LobbyTutorialController.TryShowFeatureLine(
            LobbyTutorialController.DialogueMode.ResonanceUnlocked);
    }

    private IEnumerator RefreshOffersNextFrameRoutine()
    {
        yield return null;
        initialTextRefreshCoroutine = null;

        if (panelRoot == null || !panelRoot.activeInHierarchy)
            yield break;

        // 패널 최초 활성화 직후 실행되는 로컬라이즈/초기화 컴포넌트가
        // 표시 문자열을 덮어쓴 뒤 현재 유물 데이터로 최종 갱신한다.
        RefreshOffers();
    }

    public void Close()
    {
        if (isPurchaseAnimating)
            return;

        if (initialTextRefreshCoroutine != null)
        {
            StopCoroutine(initialTextRefreshCoroutine);
            initialTextRefreshCoroutine = null;
        }

        if (purchaseConfirmSelectedButton != null && UIManager.Instance != null && UIManager.Instance.IsConfirmDialogOpen)
            UIManager.Instance.HideConfirmDialog();

        ClearPurchaseConfirmSelection();
        HideGamepadEffects();

        if (panelRoot != null)
            panelRoot.SetActive(false);

        LobbyPositionSharedModalBackground.HideForOwner(this);

        // ESC와 닫기 버튼 모두 같은 Close()를 사용하므로
        // 상점이 닫힐 때 월드 오브젝트 입력 차단도 반드시 해제한다.
        LobbyPositionModalInputBlocker.Unblock(this);
    }

    public bool ControlsPanel(GameObject panel)
    {
        EnsureShopPanelReady();
        return panel != null && panelRoot == panel;
    }

    private void OnDisable()
    {
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnLocaleTableReady;
        UpdateOfferBacklineColors(allowFocus: false);
        ClearPurchaseConfirmSelection();
        HideGamepadEffects();

        if (initialTextRefreshCoroutine != null)
        {
            StopCoroutine(initialTextRefreshCoroutine);
            initialTextRefreshCoroutine = null;
        }

        if (purchaseAnimationCoroutine != null)
        {
            StopCoroutine(purchaseAnimationCoroutine);
            purchaseAnimationCoroutine = null;
        }

        isPurchaseAnimating = false;
        RestoreOfferVisibility();
        SetCloseButtonInteractable(true);
        LobbyPositionSharedModalBackground.HideForOwner(this);

        // 씬 전환이나 오브젝트 비활성화로 닫히는 경우에도
        // 정적 입력 차단 상태가 남지 않게 정리한다.
        LobbyPositionModalInputBlocker.Unblock(this);
    }

    private void OnDestroy()
    {
        LobbyPositionSharedModalBackground.HideForOwner(this);
        LobbyPositionModalInputBlocker.Unblock(this);

    }

    public void RefreshOffers()
    {
        ClearGamepadEffectPreview();
        EnsureShopPanelReady();
        if (buttons.Count == 0)
            return;

        RestoreOfferVisibility();

        if (DataManager.Instance == null || DataManager.Instance.RelicDatabase == null)
        {
            ShowAllEmpty();
            return;
        }

        LobbyRuntimeData runtime = DataManager.Instance.LobbyRuntimeStore.GetOrCreate();
        bool canMutate = CanLocalPlayerMutateHostOnlyState();
        HashSet<string> ownedRelicIds = LobbyRelicShopPurchaseLimit.GetOwnedRelicIds(runtime, GetLobbyCharacters());
        bool atCapacity = ownedRelicIds.Count >= LobbyRelicShopPurchaseLimit.MaxOwnedRelics;
        bool generatedOffers = false;
        IReadOnlyList<LobbyRelicOffer> offers = atCapacity
            ? Array.Empty<LobbyRelicOffer>()
            : ResolveOffers(runtime, ownedRelicIds, canMutate, out generatedOffers);

        for (int i = 0; i < buttons.Count; i++)
        {
            if (atCapacity)
            {
                buttons[i].ShowSold();
                SetRelicSlotPurchasedVisual(i, true);
                continue;
            }

            if (i >= offers.Count || string.IsNullOrEmpty(offers[i].RelicId))
            {
                SetRelicSlotPurchasedVisual(i, false);
                buttons[i].ShowEmpty();
                HideRelicDescription(i);
                continue;
            }

            LobbyRelicOffer offer = offers[i];
            Sprite icon = null;
            DataManager.Instance.RelicIconDatabase?.TryGetIcon(offer.RelicId, out icon);

            RelicRarity rarity = RelicRarity.None;
            if (DataManager.Instance.RelicDatabase.TryGet(offer.RelicId, out RelicData relic))
                RelicRarityUtility.TryParseChestRarity(relic.Rarity, out rarity);

            buttons[i].Bind(offer, icon, rarity, Purchase);
            ShowRelicDescription(i, offer.RelicId);

            bool purchased = ownedRelicIds.Contains(offer.RelicId.Trim());
            SetRelicSlotPurchasedVisual(i, purchased);

            if (purchased)
                buttons[i].ShowSold();
            else
                buttons[i].SetInteractable(canMutate && !isPurchaseAnimating);
        }

        blueDustiumHud?.Refresh();
        RefreshRefreshButton(runtime, ownedRelicIds);

        if (generatedOffers)
            PublishHostSnapshotAfterLocalMutation();
    }

    private static IEnumerable<CharacterRuntimeData> GetLobbyCharacters() =>
        DataManager.Instance?.CharacterRuntimeStore?.GetAll()?.Values;

    private static bool IsDiscovered(string id) =>
        RecordDiscoveryService.IsRelicDiscovered(DataManager.Instance, id);

    private IReadOnlyList<LobbyRelicOffer> ResolveOffers(
        LobbyRuntimeData runtime, HashSet<string> ownedRelicIds, bool canGenerateMissingOffers,
        out bool changed)
    {
        int seed = runtime.RelicOfferSeed;
        if (seed == 0 && canGenerateMissingOffers)
        {
            seed = Environment.TickCount;
            if (seed == 0) seed = 1;
        }

        var service = new LobbyRelicOfferService(new SeededLobbyRelicShopRandom(seed));
        var offers = service.RestoreOffers(DataManager.Instance.RelicDatabase, runtime.RelicOfferIds,
            ownedRelicIds, buttons.Count, IsDiscovered, canGenerateMissingOffers, out changed);
        if (changed)
        {
            runtime.RelicOfferSeed = seed;
            runtime.RelicOfferIds = offers.ConvertAll(offer => offer.RelicId);
        }
        return offers;
    }

    private void Purchase(string relicId)
    {
        if (isPurchaseAnimating)
            return;

        if (!CanLocalPlayerMutateHostOnlyState())
            return;

        if (string.IsNullOrWhiteSpace(relicId))
            return;

        LobbyRuntimeData runtime = DataManager.Instance?.LobbyRuntimeStore?.Get();
        if (LobbyRelicShopPurchaseLimit.GetOwnedRelicIds(runtime, GetLobbyCharacters()).Count >=
            LobbyRelicShopPurchaseLimit.MaxOwnedRelics)
            return;

        if (UIManager.Instance == null)
        {
            Debug.LogWarning(
                "[LobbyRelicShopPresenter] CHECK 프리팹을 표시할 UIManager를 찾을 수 없습니다.",
                this);
            return;
        }

        if (UIManager.Instance.IsConfirmDialogOpen)
            return;

        string confirmedRelicId = relicId.Trim();
        LobbyRelicOfferButtonUI selectedButton = FindBoundOfferButton(confirmedRelicId);
        SetPurchaseConfirmSelection(selectedButton);
        HideGamepadEffects();

        UIManager.Instance.ShowConfirmDialog(
            GameLocalization.Get(LocalizationKeys.Dialog.RelicPurchaseConfirm),
            () =>
            {
                UIManager.Instance?.HideConfirmDialog();
                ClearPurchaseConfirmSelection();
                ConfirmPurchase(confirmedRelicId);
            },
            () =>
            {
                UIManager.Instance?.HideConfirmDialog();
                ClearPurchaseConfirmSelection();
            });
    }

    private void SetPurchaseConfirmSelection(LobbyRelicOfferButtonUI selectedButton)
    {
        purchaseConfirmSelectedButton = selectedButton;

        // CHECK가 열린 동안 구매 대상 외의 모든 유물 슬롯은 호버/클릭을 잠급니다.
        for (int i = 0; i < buttons.Count; i++)
        {
            LobbyRelicOfferButtonUI offerButton = buttons[i];
            if (offerButton == null)
                continue;

            offerButton.SetPurchaseConfirmInteractionLocked(
                true,
                offerButton == purchaseConfirmSelectedButton);
        }
    }

    private void ClearPurchaseConfirmSelection()
    {
        // CHECK가 닫히면 모든 슬롯의 입력 잠금을 풀고 일반 호버 상태로 되돌립니다.
        for (int i = 0; i < buttons.Count; i++)
        {
            LobbyRelicOfferButtonUI offerButton = buttons[i];
            if (offerButton != null)
                offerButton.SetPurchaseConfirmInteractionLocked(false, false);
        }

        purchaseConfirmSelectedButton = null;
    }

    private void ConfirmPurchase(string relicId)
    {
        if (!LobbyFeatureLocks.TryOpen(LobbyFeature.Resonance) || isPurchaseAnimating)
            return;

        if (!CanLocalPlayerMutateHostOnlyState())
            return;

        if (DataManager.Instance == null || DataManager.Instance.RelicDatabase == null)
            return;

        LobbyRuntimeData runtime = DataManager.Instance.LobbyRuntimeStore?.GetOrCreate();
        if (runtime == null)
            return;

        LobbyRelicOfferButtonUI selectedButton = FindBoundOfferButton(relicId);

        LobbyRelicPurchaseResult result =
            new LobbyRelicPurchaseService(DataManager.Instance.RelicDatabase)
                .Execute(new LobbyRelicPurchaseCommand(relicId), runtime, GetLobbyCharacters(), IsDiscovered);

        if (!result.Succeeded)
        {
            RefreshOffers();
            return;
        }

        bool discoveryAdded = RecordDiscoveryService.RegisterRelic(DataManager.Instance, result.RelicId);

        // Commit the purchase before showing its result.
        if (SaveSystem.Instance?.SaveCurrentProgress() != true)
        {
            runtime.BlueDustium += result.Price;
            runtime.OwnedRelicIds.Remove(result.RelicId);
            if (discoveryAdded)
                DataManager.Instance.PlayerRuntimeStore?.Data?.DiscoveredRelicIds?.Remove(result.RelicId);

            RefreshOffers();
            SettingWarningUI.ShowMessage(GameLocalization.Get(LocalizationKeys.SystemMessage.SaveFailed));
            return;
        }

        // 구매 결과는 연출과 기다리지 않고 즉시 UI/저장 데이터에 반영합니다.
        // 이동 연출은 생성된 Effect 자신의 코루틴에서 독립적으로 재생되므로,
        // 연출이 진행 중이어도 곧바로 다음 유물을 연속 구매할 수 있습니다.
        PlayPurchaseTransferEffect(selectedButton);
        FinalizePurchasePresentation(runtime);
    }

    private void PlayPurchaseTransferEffect(LobbyRelicOfferButtonUI selectedButton)
    {
        RectTransform selectedIconRect = selectedButton != null
            ? selectedButton.IconRectTransform
            : null;
        Color rarityColor = selectedButton != null
            ? selectedButton.CurrentRarityColor
            : Color.white;

        if (selectedIconRect == null ||
            purchaseTransferUiTarget == null ||
            screenSpaceTransferEffectPrefab == null)
        {
            return;
        }

        Camera sourceCamera = ScreenSpaceTransferOrbEffect.ResolveUiCamera(
            selectedIconRect,
            Camera.main);
        Camera targetCamera = ScreenSpaceTransferOrbEffect.ResolveUiCamera(
            purchaseTransferUiTarget,
            Camera.main);
        Vector2 startScreenPosition = ScreenSpaceTransferOrbEffect.GetRectScreenCenter(
            selectedIconRect,
            sourceCamera);
        Vector2 endScreenPosition = ScreenSpaceTransferOrbEffect.GetRectScreenCenter(
            purchaseTransferUiTarget,
            targetCamera);

        PlayPurchaseTransferStartSound();

        // Presenter의 코루틴으로 기다리지 않습니다. Effect가 자기 자신에서 재생되기 때문에
        // 상점 입력, 다음 구매, 패널 닫기와 독립적으로 끝까지 재생됩니다.
        ScreenSpaceTransferOrbEffect effect = Instantiate(screenSpaceTransferEffectPrefab);
        effect.PlayDetached(startScreenPosition, endScreenPosition, rarityColor);
    }

    private void PlayPurchaseTransferStartSound()
    {
        if (string.IsNullOrWhiteSpace(purchaseTransferStartSoundId) || AudioManager.Instance == null)
            return;

        AudioManager.Instance.PlaySfx(
            purchaseTransferStartSoundId,
            Mathf.Clamp01(purchaseTransferStartSoundVolume));
    }

    private void FinalizePurchasePresentation(LobbyRuntimeData runtime)
    {
        isPurchaseAnimating = false;
        purchaseAnimationCoroutine = null;
        RestoreOfferVisibility();
        RestoreShopPanelVisualState();
        SetCloseButtonInteractable(true);

        blueDustiumHud?.Refresh();
        RelicEquipPanelUI.RefreshAll();
        RefreshOffers();
        PublishHostSnapshotAfterLocalMutation();

        if (!LobbyFeatureLocks.IsUnlocked(LobbyFeature.Resonance))
            Close();
    }

    private void EnsureShopPanelReady()
    {
        if (panelRoot == null)
            panelRoot = FindScenePanelRoot();

        if (panelRoot == null)
        {
            buttons.Clear();

            if (!missingPanelWarningLogged)
            {
                Debug.LogWarning(
                    "[LobbyRelicShopPresenter] RelicShopPanel must be assigned in the Lobby scene.",
                    this);
                missingPanelWarningLogged = true;
            }

            return;
        }

        BindOfferButtons();

        BindRefreshButtons();
        EnsureDescriptionViews();
        EnsurePurchasedVisualViews();
    }

    private GameObject FindScenePanelRoot()
    {
        Transform localPanel = transform.Find("RelicShopPanel");
        if (localPanel != null)
            return localPanel.gameObject;

        if (ownerCanvas == null)
            return null;

        Transform[] children = ownerCanvas.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i] != null && children[i].name == "RelicShopPanel")
                return children[i].gameObject;
        }

        return null;
    }

    private void BindOfferButtons()
    {
        buttons.Clear();

        if (offerButtons != null)
        {
            for (int i = 0; i < offerButtons.Length; i++)
            {
                if (offerButtons[i] != null)
                    buttons.Add(offerButtons[i]);
            }
        }

        if (buttons.Count > 0 || panelRoot == null)
            return;

        LobbyRelicOfferButtonUI[] sceneButtons =
            panelRoot.GetComponentsInChildren<LobbyRelicOfferButtonUI>(true);
        for (int i = 0; i < sceneButtons.Length; i++)
            buttons.Add(sceneButtons[i]);
    }

    private void BindRefreshButtons()
    {
        if (panelRoot == null)
            return;

        // 현재 UI는 공용 RelicRefreshButton 하나만 사용합니다.
        if (refreshButton == null)
        {
            LobbyRelicRefreshButtonUI[] found =
                panelRoot.GetComponentsInChildren<LobbyRelicRefreshButtonUI>(true);

            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] == null)
                    continue;

                if (string.Equals(found[i].name, "RelicRefreshButton", StringComparison.Ordinal))
                {
                    refreshButton = found[i];
                    break;
                }
            }

            if (refreshButton == null && found.Length > 0)
                refreshButton = found[0];
        }

        if (refreshButton == null && refreshButtons != null)
        {
            for (int i = 0; i < refreshButtons.Length; i++)
            {
                if (refreshButtons[i] != null)
                {
                    refreshButton = refreshButtons[i];
                    break;
                }
            }
        }

        refreshButton?.Initialize(0, _ => RefreshRelicOffers());
    }

    private void RefreshRelicOffers()
    {
        if (isPurchaseAnimating || !CanLocalPlayerMutateHostOnlyState())
            return;

        LobbyRuntimeData runtime = DataManager.Instance?.LobbyRuntimeStore?.GetOrCreate();
        if (runtime == null || DataManager.Instance.RelicDatabase == null)
            return;

        int nextSeed = unchecked(
            runtime.RelicOfferSeed * 1664525 +
            1013904223 +
            runtime.RelicRefreshCount * 31 +
            1);

        LobbyRelicRefreshResult result = new LobbyRelicRefreshService(
            DataManager.Instance.RelicDatabase,
            new SeededLobbyRelicShopRandom(nextSeed)).Execute(runtime, nextSeed, GetLobbyCharacters(), IsDiscovered);

        if (!result.Succeeded)
        {
            Debug.LogWarning(
                $"[LobbyRelicShopPresenter] Relic offers refresh failed. Failure={result.Failure}");
            RefreshRefreshButton(runtime, LobbyRelicShopPurchaseLimit.GetOwnedRelicIds(runtime, GetLobbyCharacters()));
            refreshButton?.ShowUnavailableWarning(result.Failure switch
            {
                LobbyRelicRefreshFailure.AllOffersPurchased or LobbyRelicRefreshFailure.PurchaseLimitReached
                    => LocalizationKeys.Warning.NoRelicOffersToResonate,
                LobbyRelicRefreshFailure.InsufficientBlueDustium => LocalizationKeys.Warning.InsufficientBlueDustium,
                _ => LocalizationKeys.Warning.FeatureUnavailable
            });
            return;
        }

        refreshButton?.PlayAcceptedPressSound();
        RefreshOffers();
        PublishHostSnapshotAfterLocalMutation();
    }

    private void RefreshRefreshButton(LobbyRuntimeData runtime, HashSet<string> ownedRelicIds)
    {
        if (runtime == null || refreshButton == null)
            return;

        int price = LobbyRelicRefreshPricePolicy.GetPrice(runtime.RelicRefreshCount);
        bool noAvailableOffers = ownedRelicIds.Count >= LobbyRelicShopPurchaseLimit.MaxOwnedRelics ||
            LobbyRelicRefreshService.AreAllOffersPurchased(runtime, ownedRelicIds);
        bool interactable =
            !isPurchaseAnimating &&
            CanLocalPlayerMutateHostOnlyState() &&
            !noAvailableOffers;

        refreshButton.SetState(price, interactable, noAvailableOffers
            ? LocalizationKeys.Warning.NoRelicOffersToResonate
            : LocalizationKeys.Warning.FeatureUnavailable);
    }

    private static bool CanLocalPlayerMutateHostOnlyState()
    {
        SteamLobbySharedStateSynchronizer synchronizer =
            SteamLobbySharedStateSynchronizer.Instance;
        return synchronizer == null ||
               synchronizer.CanLocalPlayerMutateHostOnlyState();
    }

    private static void PublishHostSnapshotAfterLocalMutation()
    {
        SteamLobbySharedStateSynchronizer.Instance
            ?.PublishHostSnapshotAfterLocalMutation();
    }

    private void InitializeSkillUpgradeButton(Camera camera)
    {
        Transform upgradeButton = transform.Find("SkillUpgradeOpenButton");
        if (upgradeButton == null)
            return;

        upgradeButton.gameObject.SetActive(false);
    }

    private void ShowAllEmpty()
    {
        for (int i = 0; i < RelicDescriptionSlotCount; i++)
            HideRelicDescription(i);

        for (int i = 0; i < buttons.Count; i++)
            buttons[i].ShowEmpty();
    }

    private void ShowRelicDescription(int slotIndex, string relicId)
    {
        if (!IsValidDescriptionSlot(slotIndex))
            return;

        if (string.IsNullOrWhiteSpace(relicId))
        {
            HideRelicDescription(slotIndex);
            return;
        }

        EnsureDescriptionViews();
        RelicData relic = DataManager.Instance?.RelicDatabase?.Get(relicId);
        GameObject root = relicDescriptionRoots[slotIndex];
        if (relic == null || root == null)
        {
            HideRelicDescription(slotIndex);
            return;
        }

        TMP_Text nameText = relicDescriptionNameTexts[slotIndex];
        TMP_Text rarityText = relicDescriptionRarityTexts[slotIndex];
        TMP_Text bodyText = relicDescriptionBodyTexts[slotIndex];

        if (nameText != null)
        {
            nameText.text = string.IsNullOrWhiteSpace(relic.Name)
                ? relicId
                : GameDataLocalization.RelicName(relic);
        }

        if (rarityText != null)
        {
            rarityText.text = FormatRelicRarityLabel(relic.Rarity);
            rarityText.color = ResolveRecordRarityColor(relic.Rarity);
        }

        if (bodyText != null)
        {
            RelicDescriptionPresenter.Set(bodyText, GameDataLocalization.RelicEffectDescription(relic));
            relicDescriptionEffectIds[slotIndex] = RelicDescriptionFormatter.ExtractEffectIds(bodyText.text);
        }
    }


    internal void ToggleGamepadEffects(GameObject selection)
    {
        if (GamepadNavigationRouter.ToggleLobbyEffects())
            UpdateGamepadEffects(selection);
        else
            HideGamepadEffects();
    }

    internal void UpdateGamepadEffects(GameObject selection)
    {
        if (!ShowingGamepadEffects || effectTooltip == null)
            return;

        int slot = GetGamepadEffectSlot(selection);
        if (slot == shownGamepadEffectSlot)
            return;

        ClearGamepadEffectPreview();
        shownGamepadEffectSlot = slot;
        if (slot < 0)
            return;

        foreach (string effectId in relicDescriptionEffectIds[slot])
            gamepadEffectPreview.Add(new StatusEffectRuntimeData(effectId, 1));

        effectTooltip.ShowToRightOfOffer(this, gamepadEffectPreview, selection.transform as RectTransform);
    }

    internal void HideGamepadEffects()
    {
        ClearGamepadEffectPreview();
    }

    private void ClearGamepadEffectPreview()
    {
        if (shownGamepadEffectSlot >= 0)
            effectTooltip?.Hide(this);
        shownGamepadEffectSlot = -1;
        gamepadEffectPreview.Clear();
    }

    private int GetGamepadEffectSlot(GameObject selection)
    {
        if (selection == null || effectTooltip == null || !effectTooltip.isActiveAndEnabled ||
            !effectTooltip.HasAssignedPrefab)
            return -1;

        int slot = Array.IndexOf(relicOfferRoots, selection);
        return slot >= 0 && relicDescriptionBodyTexts[slot] != null &&
            relicDescriptionBodyTexts[slot].isActiveAndEnabled &&
            relicDescriptionEffectIds[slot] is { Count: > 0 } ? slot : -1;
    }

    private void HideRelicDescription(int slotIndex)
    {
        if (!IsValidDescriptionSlot(slotIndex))
            return;

        relicDescriptionEffectIds[slotIndex] = null;
        TMP_Text nameText = relicDescriptionNameTexts[slotIndex];
        TMP_Text rarityText = relicDescriptionRarityTexts[slotIndex];
        TMP_Text bodyText = relicDescriptionBodyTexts[slotIndex];

        if (nameText != null)
            nameText.text = string.Empty;

        if (rarityText != null)
        {
            rarityText.text = string.Empty;
            rarityText.color = Color.white;
        }

        if (bodyText != null)
            bodyText.text = string.Empty;
    }

    private void EnsureDescriptionViews()
    {
        if (panelRoot == null)
            return;

        if (relicDescriptionRoots == null || relicDescriptionRoots.Length != RelicDescriptionSlotCount)
            Array.Resize(ref relicDescriptionRoots, RelicDescriptionSlotCount);

        string[] rootNames = { "relic01_info", "relic02_info", "relic03_info" };
        for (int i = 0; i < RelicDescriptionSlotCount; i++)
        {
            if (relicDescriptionRoots[i] == null)
            {
                Transform info = panelRoot.transform.Find(rootNames[i]);
                if (info == null)
                    info = FindDescendant(panelRoot.transform, rootNames[i]);

                if (info != null)
                    relicDescriptionRoots[i] = info.gameObject;
            }

            GameObject root = relicDescriptionRoots[i];
            if (root == null)
                continue;

            if (relicDescriptionNameTexts[i] == null)
            {
                Transform nameTransform = FindDescendant(root.transform, "relic_name");
                if (nameTransform != null)
                    relicDescriptionNameTexts[i] = nameTransform.GetComponent<TMP_Text>();
            }

            if (relicDescriptionRarityTexts[i] == null)
            {
                Transform rarityTransform = FindDescendant(root.transform, "relic_Rarity");
                if (rarityTransform != null)
                    relicDescriptionRarityTexts[i] = rarityTransform.GetComponent<TMP_Text>();
            }

            if (relicDescriptionBodyTexts[i] == null)
            {
                Transform effectTransform = FindDescendant(root.transform, "relic_effect");
                if (effectTransform != null)
                    relicDescriptionBodyTexts[i] = effectTransform.GetComponent<TMP_Text>();
            }

            ProtectDynamicDescriptionText(relicDescriptionNameTexts[i]);
            ProtectDynamicDescriptionText(relicDescriptionRarityTexts[i]);
            ProtectDynamicDescriptionText(relicDescriptionBodyTexts[i]);
            // 활성/비활성 상태는 SetRelicSlotPurchasedVisual()에서만 관리한다.
            // 여기서 강제로 활성화하면 구매 완료된 relic##_info가 다시 켜질 수 있다.
        }
    }

    private void ProtectDynamicDescriptionTexts()
    {
        EnsureDescriptionViews();
        for (int i = 0; i < RelicDescriptionSlotCount; i++)
        {
            ProtectDynamicDescriptionText(relicDescriptionNameTexts[i]);
            ProtectDynamicDescriptionText(relicDescriptionRarityTexts[i]);
            ProtectDynamicDescriptionText(relicDescriptionBodyTexts[i]);
        }
    }

    private static void ProtectDynamicDescriptionText(TMP_Text text)
    {
        if (text == null)
            return;

        GameObject target = text.gameObject;
        if (target.GetComponent<LocalizationIgnore>() == null)
            target.AddComponent<LocalizationIgnore>();
        if (target.GetComponent<LocalizationAutoBindingIgnore>() == null)
            target.AddComponent<LocalizationAutoBindingIgnore>();

        LocalizedTMPText staticWriter = target.GetComponent<LocalizedTMPText>();
        if (staticWriter != null)
            staticWriter.enabled = false;
        DynamicLocalizedTMPText dynamicWriter = target.GetComponent<DynamicLocalizedTMPText>();
        if (dynamicWriter != null)
            dynamicWriter.enabled = false;
        LocalizeStringEvent legacyWriter = target.GetComponent<LocalizeStringEvent>();
        if (legacyWriter != null)
            legacyWriter.enabled = false;
    }

    private void EnsurePurchasedVisualViews()
    {
        if (panelRoot == null)
            return;

        string[] slotNames = { "Relic01", "Relic02", "Relic03" };
        string[] offerNames = { "RelicOffer_1", "RelicOffer_2", "RelicOffer_3" };

        for (int i = 0; i < RelicDescriptionSlotCount; i++)
        {
            Transform slotRoot = panelRoot.transform.Find(slotNames[i]);
            if (slotRoot == null)
                slotRoot = FindDescendant(panelRoot.transform, slotNames[i]);

            if (slotRoot == null)
                continue;

            if (relicOfferRoots[i] == null)
            {
                Transform offer = slotRoot.Find(offerNames[i]);
                if (offer == null)
                    offer = FindDescendant(slotRoot, offerNames[i]);

                if (offer != null)
                    relicOfferRoots[i] = offer.gameObject;
            }

            relicSlotRoots[i] = slotRoot;
            BindOfferCardInteractions(i, slotRoot.gameObject);

            string infoName = $"relic0{i + 1}_info";
            Transform info = slotRoot.Find(infoName);
            if (info == null)
                info = FindDescendant(slotRoot, infoName);

            // 슬롯별 info를 Hierarchy 이름 기준으로 매번 다시 연결한다.
            // Inspector에 이전 참조가 남아 있어도 Relic02/03이 Relic01_info를 끄지 않게 한다.
            relicDescriptionRoots[i] = info != null ? info.gameObject : null;

            if (relicCompletedRoots[i] == null)
            {
                Transform completed = slotRoot.Find("Completed");
                if (completed == null)
                    completed = FindDescendant(slotRoot, "Completed");

                if (completed != null)
                    relicCompletedRoots[i] = completed.gameObject;
            }

            if (relicBacklineImages[i] == null)
            {
                Transform backline = slotRoot.Find("Backline");
                if (backline == null)
                    backline = FindDescendant(slotRoot, "Backline");

                if (backline != null && backline.TryGetComponent(out Image image))
                {
                    relicBacklineImages[i] = image;
                    relicBacklineOriginalColors[i] = image.color;
                }
            }
        }
    }

    private void SetRelicSlotPurchasedVisual(int slotIndex, bool purchased)
    {
        if (!IsValidDescriptionSlot(slotIndex))
            return;

        EnsurePurchasedVisualViews();

        if (relicOfferRoots[slotIndex] != null)
            relicOfferRoots[slotIndex].SetActive(!purchased);

        // 구매 상태 갱신 때마다 현재 슬롯 아래의 정확한 relic##_info를 다시 찾는다.
        // Inspector의 오래된 참조나 이전 초기화 순서와 관계없이 해당 슬롯만 제어한다.
        if (relicDescriptionRoots[slotIndex] != null)
            relicDescriptionRoots[slotIndex].SetActive(!purchased);

        if (relicCompletedRoots[slotIndex] != null)
            relicCompletedRoots[slotIndex].SetActive(purchased);

        if (purchased && relicSlotRoots[slotIndex] != null)
            relicSlotRoots[slotIndex].localScale = Vector3.one;

        SetOfferBacklineColor(slotIndex, !purchased && IsOfferGamepadFocused(slotIndex));
    }

    private void UpdateOfferBacklineColors(bool allowFocus)
    {
        for (int i = 0; i < RelicDescriptionSlotCount; i++)
        {
            GameObject completed = relicCompletedRoots[i];
            bool purchased = completed != null && completed.activeSelf;
            SetOfferBacklineColor(i, allowFocus && !purchased && IsOfferGamepadFocused(i));
        }
    }

    private bool IsOfferGamepadFocused(int slotIndex)
    {
        GameObject offer = relicOfferRoots[slotIndex];
        if (offer == null || !offer.activeInHierarchy)
            return false;

        return GamepadNavigationRouter.IsGamepadFocused(offer.transform);
    }

    private void SetOfferBacklineColor(int slotIndex, bool focused)
    {
        Color color = focused ? focusedBacklineColor : relicBacklineOriginalColors[slotIndex];
        SetLineColor(relicBacklineImages[slotIndex], color);
    }

    private static void SetLineColor(Image line, Color color)
    {
        if (line == null)
            return;

        color.a = line.color.a;
        if (line.color != color)
            line.color = color;
    }

    private void BindOfferCardInteractions(int slotIndex, GameObject root)
    {
        if (!IsValidDescriptionSlot(slotIndex) ||
            root == null ||
            offerCardInteractionsBound[slotIndex])
        {
            return;
        }

        EventTrigger trigger = root.GetComponent<EventTrigger>();
        if (trigger == null)
            trigger = root.AddComponent<EventTrigger>();

        trigger.triggers ??= new List<EventTrigger.Entry>();

        int capturedSlotIndex = slotIndex;
        AddCardTrigger(
            trigger,
            EventTriggerType.PointerEnter,
            _ => SetOfferCardHover(capturedSlotIndex, true));
        AddCardTrigger(
            trigger,
            EventTriggerType.PointerExit,
            _ => SetOfferCardHover(capturedSlotIndex, false));
        AddCardTrigger(
            trigger,
            EventTriggerType.PointerClick,
            eventData =>
            {
                if (eventData is PointerEventData { button: PointerEventData.InputButton.Left })
                    GetOfferButton(capturedSlotIndex)?.RequestPurchaseFromExternal();
            });

        offerCardInteractionsBound[slotIndex] = true;
    }

    private static void AddCardTrigger(
        EventTrigger trigger,
        EventTriggerType eventType,
        UnityEngine.Events.UnityAction<BaseEventData> callback)
    {
        if (trigger == null || callback == null)
            return;

        var entry = new EventTrigger.Entry
        {
            eventID = eventType
        };
        entry.callback.AddListener(callback);
        trigger.triggers.Add(entry);
    }

    private void SetOfferCardHover(int slotIndex, bool hovered)
    {
        LobbyRelicOfferButtonUI button = GetOfferButton(slotIndex);
        button?.SetExternalHover(hovered);
    }


    private LobbyRelicOfferButtonUI GetOfferButton(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= buttons.Count)
            return null;

        return buttons[slotIndex];
    }

    private static bool IsValidDescriptionSlot(int slotIndex)
    {
        return slotIndex >= 0 && slotIndex < RelicDescriptionSlotCount;
    }

    private static string FormatRelicRarityLabel(string rarity)
    {
        string normalized = string.IsNullOrWhiteSpace(rarity) ? string.Empty : rarity.Trim();

        if (string.Equals(normalized, "Common", StringComparison.OrdinalIgnoreCase))
            return GameLocalization.Get("common.rarity.common");
        if (string.Equals(normalized, "Rare", StringComparison.OrdinalIgnoreCase))
            return GameLocalization.Get("common.rarity.rare");
        if (string.Equals(normalized, "Epic", StringComparison.OrdinalIgnoreCase))
            return GameLocalization.Get("common.rarity.epic");
        if (string.Equals(normalized, "Unique", StringComparison.OrdinalIgnoreCase))
            return GameLocalization.Get("common.rarity.unique");

        return normalized;
    }

    private Color ResolveRecordRarityColor(string rarity)
    {
        if (RecordPanelUI.TryGetCachedRarityDisplayColor(rarity, out Color cachedColor) &&
            !IsUnconfiguredRarityColor(rarity, cachedColor))
        {
            return cachedColor;
        }

        if (recordPanelUI == null)
        {
            RecordPanelUI[] panels = FindObjectsByType<RecordPanelUI>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            if (panels.Length > 0)
                recordPanelUI = panels[0];
        }

        if (recordPanelUI != null)
        {
            Color color = recordPanelUI.GetRarityDisplayColor(rarity);
            if (!IsUnconfiguredRarityColor(rarity, color))
                return color;
        }

        switch ((rarity ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "rare": return descriptionRareColor;
            case "epic": return descriptionEpicColor;
            case "unique": return descriptionUniqueColor;
            default: return descriptionCommonColor;
        }
    }

    private static bool IsUnconfiguredRarityColor(string rarity, Color color)
    {
        // RecordPanelUI의 필드는 기본적으로 흰색이므로, 색상이 등록되지 않은
        // 레어/에픽/유니크는 상점의 기본 팔레트로 대체한다.
        if (string.IsNullOrWhiteSpace(rarity) ||
            string.Equals(rarity.Trim(), "Common", StringComparison.OrdinalIgnoreCase))
            return false;

        return Mathf.Approximately(color.r, 1f) &&
               Mathf.Approximately(color.g, 1f) &&
               Mathf.Approximately(color.b, 1f);
    }

    private void RestoreOfferVisibility()
    {
        for (int i = 0; i < buttons.Count; i++)
        {
            if (buttons[i] != null)
                buttons[i].SetTemporaryHidden(false);
        }
    }

    private void SetCloseButtonInteractable(bool interactable)
    {
        // BackButton은 PositionPanel/Background의 공용 버튼에서 관리합니다.
    }

    private LobbyRelicOfferButtonUI FindBoundOfferButton(string relicId)
    {
        for (int i = 0; i < buttons.Count; i++)
        {
            if (buttons[i] == null)
                continue;

            if (string.Equals(buttons[i].RelicId?.Trim(), relicId?.Trim(), StringComparison.Ordinal))
                return buttons[i];
        }

        return null;
    }

    private RectTransform ResolveEquipButtonTarget()
    {
        if (equipEffectTarget != null)
            return equipEffectTarget;

        LobbyEquipOpenButton[] equipButtons = FindObjectsByType<LobbyEquipOpenButton>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < equipButtons.Length; i++)
        {
            if (equipButtons[i] == null)
                continue;

            if (equipButtons[i].isActiveAndEnabled)
                return equipButtons[i].transform as RectTransform;
        }

        for (int i = 0; i < equipButtons.Length; i++)
        {
            if (equipButtons[i] != null)
                return equipButtons[i].transform as RectTransform;
        }

        return FindDescendant(ownerCanvas != null ? ownerCanvas.transform : transform, "Equip") as RectTransform;
    }

    private Canvas ResolveTransferEffectCanvas()
    {
        if (purchaseTransferEffectTexture == null)
        {
            Debug.LogWarning(
                "[LobbyRelicShopPresenter] Purchase Transfer Effect Texture가 지정되지 않았습니다.",
                this);
            return null;
        }

        if (ownerCanvas == null)
            ownerCanvas = GetComponentInParent<Canvas>();

        if (ownerCanvas == null)
        {
            Debug.LogWarning(
                "[LobbyRelicShopPresenter] 구매 이동 효과를 표시할 기존 Canvas를 찾을 수 없습니다.",
                this);
            return null;
        }

        return ownerCanvas;
    }

    private RawImage CreateTransferEffectImage(
        Canvas transferCanvas,
        RectTransform transferParent,
        Vector2 screenPosition,
        Color rarityColor)
    {
        if (transferCanvas == null || purchaseTransferEffectTexture == null)
            return null;

        GameObject effectObject = new GameObject(
            "RelicPurchaseTransferEffect",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(RawImage));

        RectTransform rect = effectObject.GetComponent<RectTransform>();
        rect.SetParent(transferParent != null ? transferParent : transferCanvas.transform, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = purchaseTransferEffectSize;
        rect.localScale = Vector3.one * purchaseTransferStartScale;
        rect.anchoredPosition = ScreenToUiLocalPosition(transferCanvas, transferParent, screenPosition);
        rect.SetAsLastSibling();

        RawImage image = effectObject.GetComponent<RawImage>();
        image.texture = purchaseTransferEffectTexture;
        image.color = rarityColor;
        image.raycastTarget = false;
        return image;
    }

    private sealed class PurchaseTrailGhost
    {
        public RectTransform Rect;
        public RawImage Image;
        public Vector3 StartScale;
        public Color StartColor;
        public float Age;
    }

    private IEnumerator AnimateUiTransferEffectRoutine(
        RectTransform target,
        Canvas transferCanvas,
        RectTransform transferParent,
        Vector2 fromScreenPosition,
        Vector2 toScreenPosition)
    {
        if (target == null || transferCanvas == null)
            yield break;

        RawImage sourceImage = target.GetComponent<RawImage>();
        Vector2 fromPosition = ScreenToUiLocalPosition(transferCanvas, transferParent, fromScreenPosition);
        Vector2 toPosition = ScreenToUiLocalPosition(transferCanvas, transferParent, toScreenPosition);
        Vector2 bouncePosition = fromPosition + purchaseBounceOffset;

        Vector3 startScale = target.localScale;
        Vector3 endScale = Vector3.one * purchaseTransferEndScale;
        float totalDuration = Mathf.Max(0.02f, purchaseBounceDuration + ringFlyDuration);
        float bounceRatio = Mathf.Clamp01(purchaseBounceDuration / totalDuration);
        Vector3 bounceScale = Vector3.LerpUnclamped(startScale, endScale, bounceRatio);
        var trailGhosts = new List<PurchaseTrailGhost>();
        float trailTimer = 0f;

        target.SetAsLastSibling();

        // 1단계: 오른쪽 위로 툭 튀어 오릅니다.
        // EaseInCubic을 사용해 처음에는 천천히 움직이다가 끝에서 속도가 붙도록 합니다.
        float bounceElapsed = 0f;
        float safeBounceDuration = Mathf.Max(0.01f, purchaseBounceDuration);
        while (bounceElapsed < safeBounceDuration)
        {
            float deltaTime = Time.unscaledDeltaTime;
            bounceElapsed += deltaTime;
            float t = Mathf.Clamp01(bounceElapsed / safeBounceDuration);
            float eased = EaseInCubic(t);

            target.anchoredPosition = Vector2.LerpUnclamped(fromPosition, bouncePosition, eased);
            target.localScale = Vector3.LerpUnclamped(startScale, bounceScale, eased);

            trailTimer += deltaTime;
            SpawnTrailGhostsIfNeeded(
                target,
                sourceImage,
                transferCanvas,
                transferParent,
                trailGhosts,
                ref trailTimer);
            UpdateTrailGhosts(trailGhosts, deltaTime);
            yield return null;
        }

        target.anchoredPosition = bouncePosition;
        target.localScale = bounceScale;

        // 2단계: 튕겨 오른 위치에서 Equip 목표점으로 빨려 들어가듯 가속합니다.
        // 시작은 느리고 마지막에 빠르게 치고 들어가도록 EaseInQuint를 사용합니다.
        float dashElapsed = 0f;
        float safeDashDuration = Mathf.Max(0.01f, ringFlyDuration);
        while (dashElapsed < safeDashDuration)
        {
            float deltaTime = Time.unscaledDeltaTime;
            dashElapsed += deltaTime;
            float t = Mathf.Clamp01(dashElapsed / safeDashDuration);
            float eased = EaseInQuint(t);

            target.anchoredPosition = Vector2.LerpUnclamped(bouncePosition, toPosition, eased);
            target.localScale = Vector3.LerpUnclamped(bounceScale, endScale, eased);

            trailTimer += deltaTime;
            SpawnTrailGhostsIfNeeded(
                target,
                sourceImage,
                transferCanvas,
                transferParent,
                trailGhosts,
                ref trailTimer);
            UpdateTrailGhosts(trailGhosts, deltaTime);
            yield return null;
        }

        target.anchoredPosition = toPosition;
        target.localScale = endScale;

        // 본체가 도착한 뒤에도 남아 있는 꼬리는 짧게 자연스럽게 사라집니다.
        while (trailGhosts.Count > 0)
        {
            UpdateTrailGhosts(trailGhosts, Time.unscaledDeltaTime);
            yield return null;
        }
    }

    private void SpawnTrailGhostsIfNeeded(
        RectTransform sourceRect,
        RawImage sourceImage,
        Canvas transferCanvas,
        RectTransform transferParent,
        List<PurchaseTrailGhost> trailGhosts,
        ref float trailTimer)
    {
        if (sourceRect == null ||
            sourceImage == null ||
            sourceImage.texture == null ||
            transferCanvas == null ||
            trailGhosts == null)
        {
            return;
        }

        float safeInterval = Mathf.Max(0.005f, trailSpawnInterval);
        while (trailTimer >= safeInterval)
        {
            trailTimer -= safeInterval;
            PurchaseTrailGhost ghost = CreateTrailGhost(sourceRect, sourceImage, transferCanvas, transferParent);
            if (ghost != null)
                trailGhosts.Add(ghost);
        }
    }

    private PurchaseTrailGhost CreateTrailGhost(
        RectTransform sourceRect,
        RawImage sourceImage,
        Canvas transferCanvas,
        RectTransform transferParent)
    {
        GameObject ghostObject = new GameObject(
            "RelicPurchaseTrail",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(RawImage));

        RectTransform ghostRect = ghostObject.GetComponent<RectTransform>();
        ghostRect.SetParent(transferParent != null ? transferParent : transferCanvas.transform, false);
        ghostRect.anchorMin = sourceRect.anchorMin;
        ghostRect.anchorMax = sourceRect.anchorMax;
        ghostRect.pivot = sourceRect.pivot;
        ghostRect.sizeDelta = sourceRect.sizeDelta;
        ghostRect.anchoredPosition = sourceRect.anchoredPosition;
        ghostRect.localRotation = sourceRect.localRotation;
        ghostRect.localScale = sourceRect.localScale * trailStartScale;

        // 본체 바로 아래 형제 순서에 두어 꼬리가 본체를 덮지 않게 합니다.
        int sourceSiblingIndex = sourceRect.GetSiblingIndex();
        ghostRect.SetSiblingIndex(Mathf.Max(0, sourceSiblingIndex));
        sourceRect.SetAsLastSibling();

        RawImage ghostImage = ghostObject.GetComponent<RawImage>();
        ghostImage.texture = sourceImage.texture;
        ghostImage.uvRect = sourceImage.uvRect;
        Color ghostColor = sourceImage.color;
        ghostColor.a *= trailStartAlpha;
        ghostImage.color = ghostColor;
        ghostImage.raycastTarget = false;

        return new PurchaseTrailGhost
        {
            Rect = ghostRect,
            Image = ghostImage,
            StartScale = ghostRect.localScale,
            StartColor = ghostColor,
            Age = 0f
        };
    }

    private void UpdateTrailGhosts(List<PurchaseTrailGhost> trailGhosts, float deltaTime)
    {
        if (trailGhosts == null)
            return;

        float safeLifetime = Mathf.Max(0.01f, trailLifetime);
        for (int i = trailGhosts.Count - 1; i >= 0; i--)
        {
            PurchaseTrailGhost ghost = trailGhosts[i];
            if (ghost == null || ghost.Rect == null || ghost.Image == null)
            {
                trailGhosts.RemoveAt(i);
                continue;
            }

            ghost.Age += deltaTime;
            float t = Mathf.Clamp01(ghost.Age / safeLifetime);
            float fade = 1f - t;

            Color color = ghost.StartColor;
            color.a = ghost.StartColor.a * fade;
            ghost.Image.color = color;

            float scaleMultiplier = Mathf.Lerp(trailStartScale, trailEndScale, t) /
                                    Mathf.Max(0.0001f, trailStartScale);
            ghost.Rect.localScale = ghost.StartScale * scaleMultiplier;

            if (t < 1f)
                continue;

            Destroy(ghost.Rect.gameObject);
            trailGhosts.RemoveAt(i);
        }
    }

    private static float EaseInCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t;
    }

    private static float EaseInQuint(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t * t * t;
    }

    private static Vector2 ScreenToUiLocalPosition(
        Canvas canvas,
        RectTransform coordinateRoot,
        Vector2 screenPosition)
    {
        if (canvas == null)
            return Vector2.zero;

        RectTransform targetRect = coordinateRoot != null
            ? coordinateRoot
            : canvas.transform as RectTransform;
        if (targetRect == null)
            return Vector2.zero;

        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : canvas.worldCamera;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                targetRect,
                screenPosition,
                uiCamera,
                out Vector2 localPoint))
        {
            return localPoint;
        }

        return Vector2.zero;
    }

    private static RectTransform ResolveTransferEffectParent(Canvas transferCanvas)
    {
        if (transferCanvas == null)
            return null;

        RectTransform contentRoot =
            ResolutionCanvasViewportFitter.ResolveContentRoot(transferCanvas.transform);
        return contentRoot != null ? contentRoot : transferCanvas.transform as RectTransform;
    }

    private static Vector2 GetRectScreenCenter(RectTransform targetRect, Camera fallbackCamera)
    {
        if (targetRect == null)
            return Vector2.zero;

        Canvas targetCanvas = targetRect.GetComponentInParent<Canvas>();
        Camera uiCamera = targetCanvas != null && targetCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? (targetCanvas.worldCamera != null ? targetCanvas.worldCamera : fallbackCamera)
            : null;

        Vector3[] corners = new Vector3[4];
        targetRect.GetWorldCorners(corners);
        Vector3 worldCenter = (corners[0] + corners[2]) * 0.5f;
        return RectTransformUtility.WorldToScreenPoint(uiCamera, worldCenter);
    }

    private void RestoreShopPanelVisualState()
    {
        if (panelRoot == null)
            return;

        CanvasGroup group = panelRoot.GetComponent<CanvasGroup>();
        if (group == null)
            return;

        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;
    }

    private static Transform FindDescendant(Transform root, string objectName)
    {
        if (root == null)
            return null;

        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i] != null && children[i].name == objectName)
                return children[i];
        }

        return null;
    }


}
