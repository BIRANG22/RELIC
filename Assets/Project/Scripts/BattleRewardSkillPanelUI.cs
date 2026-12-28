using System;
using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// 전투/이벤트 기억 보상 전용 패널. 카드 1~3은 서로 다른 기억 후보입니다.
public sealed class BattleRewardSkillPanelUI : MonoBehaviour
{
    // ===== 표시 캐릭터 (SkillPanelCharacterView 연동) =====
    /// <summary>표시 캐릭터 ID가 정해질 때 호출됩니다. (패널, 캐릭터 ID)</summary>
    public static event Action<BattleRewardSkillPanelUI, string> DisplayCharacterChanged;

    /// <summary>스킬 콘텐츠(Skill_content, Char_content, SkipButton)가 나타나기 시작할 때 호출됩니다.</summary>
    public static event Action<BattleRewardSkillPanelUI> ContentRevealStarted;

    /// <summary>선택지를 고른 순간 호출됩니다. (스킬 카드 클릭 - 교체 모드 포함, 또는 스킵)</summary>
    public static event Action<BattleRewardSkillPanelUI> SelectionConfirmed;

    /// <summary>이번에 열린 패널의 스킬 콘텐츠가 이미 나타나기 시작했는지입니다.</summary>
    public bool IsContentRevealed { get; private set; }

    /// <summary>현재 보상에서 표시할 캐릭터 ID입니다. 첫 번째 카드의 캐릭터를 씁니다.</summary>
    public string DisplayCharacterId { get; private set; }

    private string ResolveDisplayCharacterId()
    {
        if (!string.IsNullOrWhiteSpace(characterIds[0])) return characterIds[0];
        for (int i = 1; i < characterIds.Length; i++)
            if (!string.IsNullOrWhiteSpace(characterIds[i])) return characterIds[i];
        return null;
    }

    private void SetDisplayCharacterId(string characterId)
    {
        DisplayCharacterId = characterId;
        DisplayCharacterChanged?.Invoke(this, characterId);
    }

    // ===== 눈 깜빡임 등장 연출 =====
    [Header("눈 깜빡임 등장 연출")]
    [Tooltip("켜면 패널을 열 때 눈을 감았다 뜹니다. 감긴 동안 배경만 켜지고, 눈이 다 떠지면 나머지 내용과 카드 연출이 시작됩니다. Main Camera에 EyeBlinkEffect가 없으면 바로 열립니다.")]
    [SerializeField] private bool useEyeBlinkIntro = true;
    [Tooltip("눈이 다 떠진 뒤 나타날 오브젝트입니다(배경 제외). 비어 있으면 Skill_content, Char_content, SkipButton을 씁니다.")]
    [SerializeField] private GameObject[] eyeBlinkIntroHiddenObjects;
    [Tooltip("눈이 다 떠진 뒤 나머지 내용이 나타나는 페이드 시간(초, 실제 시간)입니다.")]
    [SerializeField, Min(0f)] private float eyeBlinkIntroContentFadeDuration = 0.3f;
    private int eyeBlinkIntroToken;
    private Coroutine eyeBlinkIntroFadeRoutine;
    private readonly List<CanvasGroup> eyeBlinkIntroGroups = new List<CanvasGroup>();
    [Tooltip("켜면 선택지(스킬 카드, 교체 칸, 스킵)를 고르는 순간 눈을 감고, 감긴 동안 장착 처리 후 패널을 닫은 뒤 눈을 뜹니다. Main Camera에 EyeBlinkEffect가 없으면 기존 닫기 연출을 씁니다.")]
    [SerializeField] private bool useEyeBlinkOnClose = true;
    [Tooltip("선택지를 고른 뒤 눈이 감기기 시작할 때까지 기다리는 시간(초, 실제 시간)입니다. 기다리는 동안 입력은 막힙니다.")]
    [SerializeField, Min(0f)] private float eyeBlinkCloseDelay = 0f;
    [Tooltip("선택지를 고른 뒤 눈이 완전히 감기고(패널이 닫힌 뒤) 눈이 떠지기 시작할 때까지 유지하는 시간(초, 실제 시간)입니다.")]
    [SerializeField, Min(0f)] private float eyeBlinkCloseHoldDuration = 0.1f;
    private int eyeBlinkCloseToken;
    [Tooltip("고르지 않은 카드의 Mask에 씌울 디졸브 머티리얼입니다(Dustium/UI/Card Image Dissolve). 비어 있으면 카드 그림(Card/Cardimage)이 쓰는 CardImage_Dissolve를 씁니다.")]
    [SerializeField] private Material unselectedCardDissolveMaterial;
    [Tooltip("고르지 않은 카드를 디졸브할 때, 카드 밖으로 나간 memory(유리·파티클)까지 덮도록 마스크 범위에 더하는 여유분입니다.")]
    [SerializeField, Min(0f)] private float unselectedDissolveMaskPadding = 150f;
    private readonly UnityEngine.UI.Mask[] runtimeDissolveMasks = new UnityEngine.UI.Mask[3];
    private readonly Image[] runtimeDissolveMaskImages = new Image[3];
    private readonly UIMeshPadding[] runtimeDissolvePaddings = new UIMeshPadding[3];
    private readonly Material[] unselectedMaskMaterials = new Material[3];
    private readonly Image[] unselectedMaskImages = new Image[3];
    private readonly Material[] unselectedMaskOriginalMaterials = new Material[3];
    private readonly CardUIStencilDissolveMaskController[] unselectedMaskControllers = new CardUIStencilDissolveMaskController[3];

    // ===== 카드 등장 연출 (가운데 → 원래 자리) =====
    [Header("카드 등장 연출 (가운데 → 원래 자리)")]
    [Tooltip("콘텐츠가 나타날 때 카드가 Skill_content 가운데에 모인 상태에서 재생할 VFX 프리팹입니다.")]
    [SerializeField] private GameObject cardIntroVfxPrefab;
    [Tooltip("등장 VFX 위치 보정값(가운데 기준)입니다.")]
    [SerializeField] private Vector3 cardIntroVfxOffset = Vector3.zero;
    [Tooltip("등장 VFX 스케일입니다.")]
    [SerializeField] private Vector3 cardIntroVfxScale = Vector3.one;
    [Tooltip("카드가 가운데에 모여 있는 시간(초, 실제 시간)입니다.")]
    [SerializeField, Min(0f)] private float cardIntroHoldDuration = 0.8f;
    [Tooltip("켜면 카드가 가운데에서 이동을 시작하기까지의 대기 시간으로, 켜진 등급 VFX(common/rare/epic/unique) 안 Star의 Start Delay를 씁니다. Star가 없으면 Card Intro Hold Duration을 씁니다.")]
    [SerializeField] private bool useStarDelayForHold = true;
    private float activeCardIntroHold = -1f;
    private static readonly string[] CardIntroVfxTierNames = { "common", "rare", "epic", "unique" };
    [Tooltip("카드가 원래 자리로 이동하는 시간(초, 실제 시간)입니다.")]
    [SerializeField, Min(0f)] private float cardIntroMoveDuration = 0.4f;
    [Tooltip("원래 자리로 이동하는 속도 곡선입니다. 가로 0~1 = 진행, 세로 0~1 = 이동한 정도.")]
    [SerializeField] private AnimationCurve cardIntroMoveCurve = new AnimationCurve(new Keyframe(0f, 0f, 2f, 2f), new Keyframe(1f, 1f, 0f, 0f));
    [Tooltip("켜면 가운데에서 제자리로 갈 때 '터져 나오는' 움직임을 씁니다. 출발 순간 확 튀어 나가고 끝에서 부드럽게 멈춥니다. 끄면 Card Intro Move Curve를 씁니다.")]
    [SerializeField] private bool useBurstMove = true;
    [Tooltip("터지는 세기입니다. 클수록 출발 직후 더 많이 이동하고 끝에서 더 오래 미끄러지듯 멈춥니다. (권장 5~12)")]
    [SerializeField, Range(1f, 20f)] private float burstMoveStrength = 8f;
    private Coroutine cardIntroRoutine;
    private const string CardVisualRootName = "Visual";
    [Header("Explanation Fade In")]
    [Tooltip("카드가 제자리로 돌아온 뒤 explanation이 나타나는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float explanationFadeInDuration = 0.3f;
    [Tooltip("카드가 제자리 이동을 마친 뒤 Icon이 나타나기까지의 시간(초)입니다. Icon이 나타나는 순간 explanation 페이드인이 시작됩니다.")]
    [SerializeField, Min(0f)] private float cardIconRevealDelay = 0.2f;
    [Tooltip("기억을 선택했을 때 세 카드의 explanation이 사라지는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float explanationFadeOutDuration = 0.15f;
    [Tooltip("기억을 선택했을 때 explanation과 함께 사라질 Back 프리팹 안 오브젝트 이름입니다.")]
    [SerializeField] private string cardBackSelectFadeTarget = "Vfx_glass";
    private Coroutine explanationFadeRoutine;
    private readonly Coroutine[] explanationFadeOuts = new Coroutine[3];
    private GameObject activeCardIntroVfx;

    // ===== 카드 Back (깨진 유리) =====
    [Header("카드 Back (깨진 유리)")]
    [Tooltip("카드마다 무작위로 하나씩 띄울 VFX 프리팹 목록입니다. 3개 이상이면 세 카드가 겹치지 않게 고릅니다. memory 안에서 Icon 뒤에 생성됩니다.")]
    [SerializeField] private GameObject[] cardBackVfxPrefabs;
    [Tooltip("Back VFX 위치 보정값(Icon 위치 기준)입니다.")]
    [SerializeField] private Vector3 cardBackVfxOffset = Vector3.zero;
    [Tooltip("등급 색을 Start Color에 넣을 파티클 오브젝트 이름입니다. (프리팹 안의 card)")]
    [SerializeField] private string cardBackVfxColorTarget = "card";
    [Tooltip("켜면 Start Color의 원래 알파를 유지하고 색(RGB)만 등급 색으로 바꿉니다.")]
    [SerializeField] private bool keepCardBackVfxAlpha = true;
    private readonly GameObject[] cardBackVfxInstances = new GameObject[3];

    [Header("Card Back Hover Rotation")]
    [Tooltip("카드에 마우스를 올렸을 때, 마우스가 카드 왼쪽 끝에 있으면 memory가 이 Y 회전값이 됩니다.")]
    [SerializeField] private float cardBackHoverYMin = -15f;
    [Tooltip("마우스가 카드 오른쪽 끝에 있을 때의 memory Y 회전값입니다. 사이는 마우스 위치에 따라 정해집니다.")]
    [SerializeField] private float cardBackHoverYMax = 15f;
    [Tooltip("목표 각도를 따라가는 빠르기입니다. 클수록 빨리 따라가고, 0이면 바로 맞춥니다.")]
    [SerializeField, Min(0f)] private float cardBackHoverRotateSpeed = 10f;
    [Tooltip("호버 기울기의 원근 거리입니다. 작을수록 원근감(한쪽이 커지고 반대쪽이 작아지는 정도)이 강해집니다.")]
    [SerializeField, Min(1f)] private float cardBackHoverPerspective = 400f;
    internal float CardBackHoverPerspective => cardBackHoverPerspective;
    internal float CardBackHoverYMin => cardBackHoverYMin;
    internal float CardBackHoverYMax => cardBackHoverYMax;
    internal float CardBackHoverRotateSpeed => cardBackHoverRotateSpeed;
    // 호버 회전 대상: 카드의 memory(Back VFX와 Icon이 들어 있음)만 회전합니다.
    internal Transform GetCardHoverRotationTarget(int index)
    {
        Transform card = index >= 0 && index < scaleCardRoots.Length ? scaleCardRoots[index] : null;
        return card != null ? FindChild(card, "memory") : null;
    }
    internal Transform GetCardBackVfxTransform(int index) =>
        index >= 0 && index < cardBackVfxInstances.Length && cardBackVfxInstances[index] != null
            ? cardBackVfxInstances[index].transform : null;
    private readonly List<GameObject>[] earlyHiddenSkillChildren = { new List<GameObject>(), new List<GameObject>(), new List<GameObject>() };
    private readonly List<GameObject> cardBackVfxPool = new List<GameObject>();

    [SerializeField] private Color commonColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);
    [SerializeField] private Color exclusiveTooltipLineColor = Color.white;
    [SerializeField] private Color rareColor = new Color32(0x52, 0x86, 0xC7, 0xFF);
    [SerializeField] private Color epicColor = new Color32(0xA0, 0x72, 0xC2, 0xFF);
    [SerializeField] private Color uniqueColor = new Color32(0xCD, 0xA4, 0x52, 0xFF);
    [SerializeField] private Color hpColor = new Color32(0xD2, 0x66, 0x66, 0xFF);
    [SerializeField] private Color mpColor = new Color32(0x62, 0x9B, 0xDA, 0xFF);
    [SerializeField] private Color karmaColor = Color.white;
    [SerializeField] private Sprite hpIcon;
    [SerializeField] private Sprite mpIcon;
    [SerializeField] private Sprite karmaIcon;

    [Header("Card Image Dissolve")]
    [Tooltip("Delay before SkillPanel1 dissolve starts (seconds).")]
    [SerializeField, Min(0f)] private float dissolveDelay = 0f;
    [Tooltip("Additional delay from SkillPanel1 start to SkillPanel2 start (seconds).")]
    [SerializeField, Min(0f)] private float skillPanel2DissolveDelay = 0.5f;
    [Tooltip("Additional delay from SkillPanel2 start to SkillPanel3 start (seconds).")]
    [SerializeField, Min(0f)] private float skillPanel3DissolveDelay = 0.5f;
    [SerializeField, Min(0f)] private float dissolveDuration = 2f;

    [Header("Skill Details Reveal")]
    [SerializeField, Min(0f)] private float skillRevealDelay = 1f;

    [Header("Skill Card Scale")]
    [SerializeField, Min(0.01f)] private float normalScale = 1f;
    [SerializeField, Min(0.01f)] private float hoverScale = 1.1f;
    [SerializeField, Min(0.01f)] private float clickedScale = 1.15f;
    [SerializeField, Min(0f)] private float scaleTransitionSpeed = 12f;

    [Header("Equipped Skill VFX")]
    [Tooltip("VFX prefab played over the actual equipped skill icon in Char_content.")]
    [SerializeField] private GameObject equippedSkillVfxPrefab;
    [Tooltip("Local position offset from the equipped skill icon.")]
    [SerializeField] private Vector3 equippedSkillVfxOffset = Vector3.zero;
    [Tooltip("Local scale applied to the spawned VFX.")]
    [SerializeField] private Vector3 equippedSkillVfxScale = Vector3.one;

    [Header("Skill Slot Hover Preview VFX")]
    [Tooltip("Preview VFX shown on the destination empty slot when hovering a reward card, or on an occupied slot while choosing a replacement.")]
    [SerializeField] private GameObject skillSlotPreviewVfxPrefab;
    [SerializeField] private Vector3 skillSlotPreviewVfxOffset = Vector3.zero;
    [SerializeField] private Vector3 skillSlotPreviewVfxScale = Vector3.one;
    private GameObject activeSkillSlotPreviewVfx;
    private string previewCharacterId;
    private int previewEquippedIndex = -1;
    private bool previewFromReplacement;
    private int previewOfferedCardIndex = -1;
    private const float FastTypeGap = 8f;
    private readonly Dictionary<TMP_Text, (Vector4 Margin, TextOverflowModes Overflow, float CenterX)> cardTitleLayouts = new();



    private readonly GameObject[] activeRarityIndicators = new GameObject[3];
    private readonly Dictionary<Image, Color> originalRarityImageColors = new Dictionary<Image, Color>();

    [Serializable]
    private sealed class SkillCardReferences
    {
        public Transform root;
        public Image rarityLine;
        [Tooltip("Optional image tinted to this card's memory rarity. Original alpha is preserved.")]
        public Image rarityColorImage;
        public TMP_Text typeText;
        public Image skillIcon;
        public TMP_Text skillName;
        public Image rangeIcon;
        public TMP_Text detailText;
        public Image resourceIcon;
        public TMP_Text resourceValue;
        public Image characterSideIcon;
        public GameObject select;
        [Tooltip("Parent for this card's rarity VFX. Defaults to the card root.")]
        public Transform rarityVfxRoot;

    }

    [Serializable]
    private sealed class PartyCardReferences
    {
        public Transform root;
        public Image characterIcon;
        public TMP_Text characterName;
        public Image skill01Icon;
        public Image skill02Icon;
        public Image skill03Icon;
    }

    [Header("Skill_content - inspector references")]
    [SerializeField] private TMP_Text panelTitleText;
    [SerializeField] private Transform skillContent;
    [SerializeField] private SkillCardReferences[] skillCards = new SkillCardReferences[3];
    [Header("Char_content - inspector references")]
    [SerializeField] private Transform charContent;
    [SerializeField] private PartyCardReferences[] partyCards = new PartyCardReferences[3];

    [Header("Equipped Skill Tooltip")]
    [SerializeField] private GameObject equippedSkillTooltipPrefab;
    [SerializeField] private RectTransform equippedSkillTooltipPanel;
    [SerializeField, Min(0f)] private float equippedSkillTooltipGap = 10f;
    [SerializeField, Min(0f)] private float equippedSkillEffectGap = 5f;
    private RectTransform equippedSkillTooltipFrame;
    [SerializeField, Min(0f)] private float equippedSkillTooltipFadeIn = 0.12f;
    [SerializeField, Min(0f)] private float equippedSkillTooltipFadeOut = 0.08f;
    private CanvasGroup equippedSkillTooltipGroup;
    private Coroutine equippedSkillTooltipFadeRoutine;
    private RectTransform equippedSkillTooltipAnchor;
    private readonly Vector3[] equippedSkillTooltipCorners = new Vector3[4];

    [Header("Reward Skill Effect Text Cursor Tooltip")]
    [Tooltip("Horizontal distance from the cursor to the underlined effect tooltip.")]
    [SerializeField, Min(0f)] private float rewardEffectCursorRightGap = 12f;
    [Tooltip("Vertical offset of the underlined effect tooltip relative to the cursor.")]
    [SerializeField] private float rewardEffectCursorTopOffset = 8f;
    public float RewardEffectCursorRightGap => rewardEffectCursorRightGap;
    public float RewardEffectCursorTopOffset => rewardEffectCursorTopOffset;

    [Header("Offered Skill Effect Tooltip (Below Card)")]
    [SerializeField, Min(0f)] private float offeredSkillEffectTooltipVerticalSpacing = 8f;
    private UnitStatusEffectTooltipUI offeredSkillEffectTooltip;
    private UnitStatusEffectTooltipUI equippedSkillEffectTooltip;
    private bool showingEquippedSkillEffects;
    private Matrix4x4 equippedEffectAnchorMatrix;
    private Rect equippedEffectAnchorRect;
    private readonly List<StatusEffectRuntimeData> offeredSkillEffectPreview = new();
    private int offeredSkillEffectCardIndex = -1;
    private Matrix4x4 offeredEffectAnchorMatrix;
    private Rect offeredEffectAnchorRect;
    internal bool ShowingGamepadEffects { get; private set; }

    internal void ToggleGamepadEffects()
    {
        ShowingGamepadEffects = !ShowingGamepadEffects;
        if (!ShowingGamepadEffects)
            HideOfferedSkillEffectTooltip();

        foreach (RewardSkillEquippedSlotClick slot in replacementSlotHandlers)
        {
            if (slot != null && slot.TryRefreshGamepadTooltip())
                break;
        }
    }

    [Header("Skip Reward Button")]
    [Tooltip("Assign Skill_panel/SkipButton. If empty, the direct child SkipButton is found automatically.")]
    [SerializeField] private Button skipButton;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string skipClickSfxId = AudioIds.Sfx.NormalButtonClick;

    private static readonly Color SkipDisabledColor = new Color32(0x77, 0x77, 0x77, 0xFF);
    private static readonly Color SkipEnabledColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);
    private static readonly Color SkipEnabledTextColor = Color.white;
    private bool skipRevealComplete;

    // Tutorial_03 reward dialogue: block selection until all offer-card intro
    // animations finish and the two dialogue lines have been acknowledged.
    private bool tutorial03RewardDialoguePending;
    private Coroutine tutorial03RewardDialogueRoutine;


    private void SetSkipRevealState(bool ready)
    {
        skipRevealComplete = ready;
        BindSkipButton();
        if (skipButton == null) return;
        bool interactionEnabled = ready && reward != null && !tutorial03RewardDialoguePending && !IsSkipInteractionLocked();
        skipButton.interactable = interactionEnabled;
        skipButton.gameObject.SetActive(true);
        string[] names = { "back (1)", "back (2)", "front", "Text (TMP)" };
        for (int i = 0; i < names.Length; i++)
        {
            Transform part = skipButton.transform.Find(names[i]);
            if (part == null) continue;
            Graphic graphic = part.GetComponent<Graphic>();
            if (graphic != null)
                graphic.color = interactionEnabled
                    ? (i == 3 ? SkipEnabledTextColor : SkipEnabledColor)
                    : SkipDisabledColor;
        }
        foreach (DBAudioSource audio in skipButton.GetComponentsInChildren<DBAudioSource>(true))
            audio.SetInteractionEnabled(interactionEnabled);
        foreach (UIChildHoverTransform hover in skipButton.GetComponentsInChildren<UIChildHoverTransform>(true))
        {
            if (!interactionEnabled)
                hover.ApplyDefaultImmediately();

            hover.enabled = interactionEnabled;
        }
    }

    private void RefreshSkipRevealState()
    {
        if (reward == null || IsSkipInteractionLocked() || skipRevealComplete) return;
        for (int i = 0; i < offeredSkills.Length; i++)
        {
            if (offeredSkills[i] == null) continue;
            if (pendingSkillReveal[i] != null || cardDissolveCoroutines[i] != null || !cardInteractionReady[i])
                return;
        }
        SetSkipRevealState(true);
    }

    private bool IsSkipInteractionLocked()
    {
        return processing || (clickedCardIndex >= 0 && !IsSelectingReplacementSlot);
    }

    private void LockSkipButtonForSelection()
    {
        SetSkipRevealState(false);
    }

    private bool isRestMeditationReward;
    private BattleRewardData reward;
    private Action completed;
    private bool processing;
    private int pendingReplacementCard = -1;
    private string pendingReplacementCharacterId;
    private readonly List<RewardSkillEquippedSlotClick> replacementSlotHandlers = new List<RewardSkillEquippedSlotClick>();
    [Header("Equip Close Delay")]
    [SerializeField, Min(0f)] private float equipCloseDelay = 1f;
    private Coroutine equipCloseCoroutine;
    [Header("Skill Panel Close Fade")]
    [Tooltip("Duration for the whole Skill_panel to fade out before it is disabled.")]
    [SerializeField, Min(0f)] private float skillPanelCloseFadeDuration = 0.5f;
    private CanvasGroup skillPanelCloseCanvasGroup;

    [Header("Unselected Card Mask Dissolve")]
    [Tooltip("Duration for the two unselected cards to dissolve after selecting a reward.")]
    [SerializeField, Min(0f)] private float unselectedCardDissolveDuration = 0.6f;

    [Header("Selected Card Fade Out")]
    [Tooltip("Time for the selected card contents to fade out after selection.")]
    [SerializeField, Min(0f)] private float selectedCardFadeDuration = 0.6f;
    private Coroutine selectedCardFadeCoroutine;
    private readonly CanvasGroup[] selectedCardFadeGroups = new CanvasGroup[3];

    [Header("Selected Card Equip Shrink")]
    [Tooltip("Seconds for the selected Mask width and height to contract toward the center when equipped.")]
    [SerializeField, Min(0f)] private float selectedCardEquipShrinkDuration = 0.18f;
    [Tooltip("Final width/height ratio for the selected Mask. 0 collapses into its center.")]
    [SerializeField, Range(0f, 1f)] private float selectedCardEquipEndScale = 0f;

    [Header("Selected Card Move To Center")]
    [Tooltip("Seconds for the chosen card's visual contents to slide to SkillPanel2 while other cards dissolve. The three SkillPanel layout objects stay active.")]
    [SerializeField, Min(0f)] private float selectedCardMoveDuration = 0.6f;
    private Coroutine selectedCardMoveCoroutine;
    private bool selectionUsedCenterMove;
    private readonly Transform[] selectedCardVisualRoots = new Transform[3];
    private readonly Vector3[] selectedCardVisualBasePositions = new Vector3[3];
    private readonly Vector3[] selectedCardVisualBaseScales = new Vector3[3];
    private readonly Vector2[] selectedCardMaskBaseSizeDeltas = new Vector2[3];
    private bool orbTransferPending;

    private Coroutine selectionDissolveCoroutine;
    private readonly CardUIStencilDissolveMaskController[] selectionDissolveMasks = new CardUIStencilDissolveMaskController[3];
    [Header("Skill Equip Transfer Orb")]
    [Tooltip("Prefab containing ScreenSpaceTransferOrbEffect. Its own VFX prefab and rarity colors are used.")]
    [SerializeField] private ScreenSpaceTransferOrbEffect skillEquipOrbEffectPrefab;

    private GameObject activeEquippedSkillVfx;
    [SerializeField, Min(1f)] private float equippedIconStartScale = 1.5f;
    [SerializeField, Min(0f)] private float equippedIconScaleDuration = 0.2f;
    private RectTransform animatedSkillIcon;
    private Vector3 originalSkillIconScale;
    private readonly Transform[] scaleCardRoots = new Transform[3];
    private readonly Vector3[] baseCardScales = new Vector3[3];
    private readonly bool[] cardHovered = new bool[3];
    private readonly bool[] cardInteractionReady = new bool[3];
    private int clickedCardIndex = -1;
    private readonly Button[] buttons = new Button[3];
    private readonly string[] characterIds = new string[3];
    private readonly SkillMasterData[] offeredSkills = new SkillMasterData[3];
    private readonly GameObject[] activeRarityVfx = new GameObject[3];
    private readonly Coroutine[] pendingRarityVfx = new Coroutine[3];
    private readonly Coroutine[] pendingSkillReveal = new Coroutine[3];
    private static readonly int DissolveAmountId = Shader.PropertyToID("_DissolveAmount");
    private static readonly int DissolveEdgeColorId = Shader.PropertyToID("_DissolveEdgeColor");
    private readonly Material[] cardDissolveMaterials = new Material[3];
    private readonly Image[] cardDissolveImages = new Image[3];
    private readonly Material[] originalCardMaterials = new Material[3];
    private readonly Coroutine[] cardDissolveCoroutines = new Coroutine[3];

    private CanvasGroup detailPrompt;
    private CanvasGroup replacementPrompt;
    private float replacementBlend;

    private CanvasGroup FindPrompt(string path)
    {
        Transform label = transform.Find(path);
        if (label == null) return null;
        if (!label.TryGetComponent(out CanvasGroup group))
            group = label.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        return group;
    }

    private void RefreshPrompt(bool immediate)
    {
        if (detailPrompt == null || replacementPrompt == null) return;
        float target = IsSelectingReplacementSlot ? 1f : 0f;
        // On confirmation fade out with the panel instead of flashing the initial prompt.
        if (!immediate && processing) return;
        if (!immediate && replacementBlend == target) return;
        replacementBlend = immediate ? target :
            Mathf.MoveTowards(replacementBlend, target, Time.unscaledDeltaTime / 0.2f);
        float alpha = Mathf.SmoothStep(0f, 1f, replacementBlend);
        detailPrompt.alpha = 1f - alpha;
        replacementPrompt.alpha = alpha;
        detailPrompt.gameObject.SetActive(replacementBlend < 1f);
        replacementPrompt.gameObject.SetActive(replacementBlend > 0f);
    }

    private void OnEnable()
    {
        detailPrompt = FindPrompt("Background/Detail");
        replacementPrompt = FindPrompt("Background/Replacement");
        RefreshPrompt(true);
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnLocaleTableReady;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady += OnLocaleTableReady;
        BindSkipButton();
        if (reward == null) SetSkipRevealState(false);
    }

    private void OnDisable()
    {
        StopExplanationFade();
        ClearEquippedSkillVfx();
        orbTransferPending = false;
        eyeBlinkIntroFadeRoutine = null;
        SetEyeBlinkIntroGroups(1f, true);
        if (tutorial03RewardDialogueRoutine != null)
        {
            StopCoroutine(tutorial03RewardDialogueRoutine);
            tutorial03RewardDialogueRoutine = null;
        }
        tutorial03RewardDialoguePending = false;
        ShowingGamepadEffects = false;
        HideOfferedSkillEffectTooltip();
        HideEquippedSkillTooltipImmediately();
        SetSkipRevealState(false);
        cardAudioSuspendedForPause = false;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnLocaleTableReady;
        if (skipButton != null)
            skipButton.onClick.RemoveListener(DiscardReward);
    }

    private void BindSkipButton()
    {
        if (skipButton == null)
        {
            Transform target = transform.Find("SkipButton");
            if (target != null)
                skipButton = target.GetComponent<Button>();
        }

        if (skipButton == null) return;
        skipButton.onClick.RemoveListener(DiscardReward);
        skipButton.onClick.AddListener(DiscardReward);
    }

    private void OnLocaleTableReady(Locale _)
    {
        if (reward == null)
            return;

        RefreshLocalizedText();
        HideOfferedSkillEffectTooltip();
    }


    public static BattleRewardSkillPanelUI FindPanel()
    {
        return UnityEngine.Object.FindFirstObjectByType<BattleRewardSkillPanelUI>(FindObjectsInactive.Include);
    }

    public static bool TryOpenSkillReward(string skillId, Action onCompleted = null)
    {
        if (string.IsNullOrWhiteSpace(skillId))
            return false;

        return TryOpenSkillReward(
            new BattleRewardData
            {
                Type = BattleRewardType.Skill,
                RewardId = skillId.Trim()
            },
            onCompleted);
    }

    public static bool TryOpenSkillReward(BattleRewardData rewardData, Action onCompleted = null)
    {
        if (rewardData == null || rewardData.Type != BattleRewardType.Skill)
            return false;

        BattleRewardSkillPanelUI panel = FindPanel();
        return panel != null && panel.Open(rewardData, onCompleted);
    }

    public bool Open(BattleRewardData data, Action onCompleted)
    {
        if (data == null || data.Type != BattleRewardType.Skill || processing || reward != null || DataManager.Instance == null)
            return false;
        if (!DataManager.Instance.SkillDatabase.TryGet(data.RewardId, out SkillMasterData skill) || skill == null)
            return false;
        reward = data;
        // Only the fixed Tutorial_03 battle reward in Map_003 triggers these lines.
        var tutorialMap = DataManager.Instance?.MapRuntimeStore?.Get();
        tutorial03RewardDialoguePending =
            string.Equals(tutorialMap?.CurrentMapId, TutorialMapRoute.GetMapId(TutorialRoomProfile.MemoryBattle), StringComparison.OrdinalIgnoreCase) &&
            TutorialBattleSequence.HasTutorialRewardSteps(TutorialMapRoute.GetMapId(TutorialRoomProfile.MemoryBattle), "Tutorial_03", 26, 27) &&
            (data.SourceKey == null || !data.SourceKey.Contains("|RestOffers="));
        if (tutorial03RewardDialogueRoutine != null)
        {
            StopCoroutine(tutorial03RewardDialogueRoutine);
            tutorial03RewardDialogueRoutine = null;
        }
        isRestMeditationReward = data.SourceKey != null && data.SourceKey.Contains("|RestOffers=");
        SetSkipRevealState(false);
        completed = onCompleted;
        processing = false;
        ClearSkillSlotPreviewVfx();
        CancelReplacementSelection();
        RefreshPrompt(true);
        if (equipCloseCoroutine != null)
        {
            StopCoroutine(equipCloseCoroutine);
            equipCloseCoroutine = null;
        }
        StopSelectedCardFade();
        ResetSelectedCardMovement();
        ResetSkillPanelCloseFade();
        if (selectionDissolveCoroutine != null)
        {
            StopCoroutine(selectionDissolveCoroutine);
            selectionDissolveCoroutine = null;
        }
        Transform content = skillContent != null ? skillContent : FindChild(transform, "Skill_content");
        if (content == null) { reward = null; completed = null; return false; }
        RefreshPanelTitle();
        ResetAllCardScales();
        ClearEquippedSkillVfx();
        clickedCardIndex = -1;
        List<SkillMasterData> offers = BuildOffers(skill, data, out string battleOfferCharacterId);
        Debug.Log($"[BattleRewardSkillPanelUI] Reward rarity: {skill.Rarity}, offers: {offers.Count} / {string.Join(", ", offers.ConvertAll(x => x.SkillId))}");
        StopExplanationFade();
        PrepareCardBackPool();
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            Transform card = GetSkillCardRoot(content, i);
            offeredSkills[i] = i < offers.Count ? offers[i] : null;
            characterIds[i] = null;
            ClearRarityVfx(i);
            RestoreCardRarityImageColor(i);
            ReleaseCardDissolve(i);
            StopSkillReveal(i);
            if (card == null) continue;
            scaleCardRoots[i] = card;
            EnsureCardVisualRoot(card);
            Image cardHitArea = card.GetComponent<Image>();
            if (cardHitArea != null)
                cardHitArea.raycastTarget = true;
            else
                EnsureMemoryHitArea(card);
            SetExplanationAlpha(i, 0f);
            SetIconFadeAlpha(i, 1f);
            Transform fadeRoot = FindChild(card, "Mask") ?? card;
            // Move only the visual Mask child, never the LayoutGroup-controlled SkillPanel.
            // Record the original position so the next reward opens correctly.
            selectedCardVisualRoots[i] = fadeRoot != card ? fadeRoot : null;
            if (selectedCardVisualRoots[i] != null)
            {
                selectedCardVisualBasePositions[i] = selectedCardVisualRoots[i].localPosition;
                selectedCardVisualBaseScales[i] = selectedCardVisualRoots[i].localScale;
                if (selectedCardVisualRoots[i] is RectTransform maskRect)
                    selectedCardMaskBaseSizeDeltas[i] = maskRect.sizeDelta;
            }
            CanvasGroup fadeGroup = fadeRoot.GetComponent<CanvasGroup>();
            if (fadeGroup == null) fadeGroup = fadeRoot.gameObject.AddComponent<CanvasGroup>();
            selectedCardFadeGroups[i] = fadeGroup;
            fadeGroup.alpha = 1f;
            fadeGroup.interactable = true;
            fadeGroup.blocksRaycasts = true;
            selectionDissolveMasks[i] = FindSelectionDissolveMask(card);
            if (selectionDissolveMasks[i] != null)
                selectionDissolveMasks[i].ResetDissolve();
            baseCardScales[i] = card.localScale;
            cardHovered[i] = false;
            cardInteractionReady[i] = false;
            SetCardAudioEnabled(card, false);
            card.localScale = baseCardScales[i] * normalScale;
            Transform skillRoot = FindChild(card, "Skill");
            RestoreEarlyHiddenSkillChildren(i);
            if (skillRoot != null) skillRoot.gameObject.SetActive(false);
            card.gameObject.SetActive(false);
            ClearCard(card);
            RestoreCardRarityImageColor(i);
            SkillMasterData choice = offeredSkills[i];
            if (choice == null) continue;
            characterIds[i] = !string.IsNullOrWhiteSpace(battleOfferCharacterId) ? battleOfferCharacterId
                : isRestMeditationReward ? DataManager.Instance.PartyRuntimeStore.GetCharacterId(i)
                : ResolveOwner(choice);
            BindCard(i, card, string.IsNullOrWhiteSpace(choice.CharacterId) || string.Equals(choice.CharacterId, "ALL", StringComparison.OrdinalIgnoreCase) ? characterIds[i] : choice.CharacterId, choice, data);
            ApplyCardBack(i, card, choice.Rarity);
            // Assign the sprite and initialize the material before the card becomes visible.
            PrepareCardDissolve(i, card, choice.Rarity);
            card.gameObject.SetActive(true);
            Button button = card.GetComponent<Button>();
            if (button == null) button = card.gameObject.AddComponent<Button>();
            button.onClick.RemoveAllListeners();
            buttons[i] = button;
            button.onClick.AddListener(index == 0 ? SelectFirst : index == 1 ? SelectSecond : SelectThird);
            button.interactable = cardInteractionReady[i] && !string.IsNullOrEmpty(characterIds[i]) &&
                BattleRewardEquipSelectionPolicy.CanEquipRewardSkill(choice, characterIds[i]) &&
                true;
            Transform select = FindChild(card, "explanation/Select") ?? FindChild(card, "Mask/Skill/Select") ?? FindChild(card, "Skill/Select") ?? FindChild(card, "Select");
            if (select == null && SkillRef(i)?.select != null) select = SkillRef(i).select.transform;
            if (select != null)
                select.gameObject.SetActive(false);

            RewardSkillCardHover hover = card.GetComponent<RewardSkillCardHover>();
            if (hover == null) hover = card.gameObject.AddComponent<RewardSkillCardHover>();
            hover.Configure(FindChild(card, "explanation/BackGround")?.GetComponent<Image>(), select, this, i);
        }
        // 패널에 표시할 캐릭터(첫 번째 카드의 캐릭터)를 알립니다. SkillPanelCharacterView가 사용합니다.
        SetDisplayCharacterId(ResolveDisplayCharacterId());
        BindPartyContent();
        BattleUIBlurRootCollector.ConfigureForPanel(gameObject);
        // 눈 깜빡임 등장 연출: 감긴 동안 배경만 켜고, 눈이 다 떠지면 나머지 내용과 카드 연출을 시작합니다.
        ShowPanelWithEyeBlinkIntro(content);
        return true;
    }

    // 눈을 감고, 완전히 감긴 순간 whileClosed(장착 처리·닫기)를 실행합니다. 눈은 그 뒤 hold 후 떠집니다.
    // 눈 깜빡임 효과가 없거나 꺼져 있으면 false를 돌려주며, 호출한 쪽은 기존 닫기 연출을 씁니다.
    private bool TryCloseWithEyeBlink(Action whileClosed, float? delay = null)
    {
        EyeBlinkEffect blink = useEyeBlinkOnClose && Application.isPlaying ? EyeBlinkEffect.FindDefault() : null;
        if (blink == null || whileClosed == null)
            return false;

        // 눈이 감기는 동안 다른 입력을 막습니다.
        CanvasGroup group = GetSkillPanelCloseCanvasGroup();
        if (group != null)
        {
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        int token = ++eyeBlinkCloseToken;
        BattleRewardData closingReward = reward;
        blink.PlayBlink(delay ?? eyeBlinkCloseDelay, () =>
        {
            if (token != eyeBlinkCloseToken || reward == null || reward != closingReward) return;
            whileClosed();
        }, null, eyeBlinkCloseHoldDuration, true);
        return true;
    }

    // 카드 등장: 세 카드의 Mask를 Skill_content 가운데에 모아 두고, 등장 VFX를 재생한 뒤 원래 자리로 이동합니다.
    // 레이아웃이 위치를 정하는 SkillPanel 루트는 건드리지 않고 안쪽 Mask만 움직입니다.
    private IEnumerator PlayCardGatherIntro(Transform content)
    {
        RectTransform contentRect = content as RectTransform;
        if (contentRect != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
        Vector3 center = contentRect != null ? contentRect.TransformPoint(contentRect.rect.center) : content.position;

        // 1) 등장 VFX와 함께 가운데에서 Back VFX만 보이게 합니다. (Icon·explanation은 숨김)
        //    움직일 묶음(Visual)이 이때 켜지므로, 이동 대상을 고르기 전에 먼저 실행합니다.
        for (int i = 0; i < 3; i++)
            if (offeredSkills[i] != null) EarlyRevealCardBack(i);

        Transform[] movers = new Transform[3];
        Vector3[] starts = new Vector3[3];
        Vector3[] targets = new Vector3[3];
        for (int i = 0; i < 3; i++)
        {
            if (offeredSkills[i] == null) continue;
            Transform mover = selectedCardVisualRoots[i];
            if (mover == null || !mover.gameObject.activeInHierarchy) continue;
            targets[i] = selectedCardVisualBasePositions[i];
            mover.localPosition = targets[i];
            RectTransform moverRect = mover as RectTransform;
            Vector3 moverCenter = moverRect != null ? moverRect.TransformPoint(moverRect.rect.center) : mover.position;
            // 가운데에 맞추는 기준점은 Back VFX(없으면 Icon) 위치입니다. 등장 VFX와 같은 자리에서 소환되게 합니다.
            Transform anchorPoint = cardBackVfxInstances[i] != null ? cardBackVfxInstances[i].transform
                : scaleCardRoots[i] != null ? FindChild(scaleCardRoots[i], "Icon") : null;
            if (anchorPoint != null && anchorPoint.IsChildOf(mover)) moverCenter = anchorPoint.position;
            Vector3 delta = center - moverCenter;
            starts[i] = targets[i] + (mover.parent != null ? mover.parent.InverseTransformVector(delta) : delta);
            mover.localPosition = starts[i];
            movers[i] = mover;
        }
        SpawnCardIntroVfx(content, center);

        // 2) cardIntroHoldDuration(0.8초) 뒤 가운데에서 제자리로 이동합니다.
        float introHold = GetCardIntroHoldDuration();
        for (float t = 0f; t < introHold && reward != null; t += Time.unscaledDeltaTime)
            yield return null;

        for (int i = 0; i < 3 && reward != null; i++)
            if (offeredSkills[i] != null) ShowCardBackVfx(i);

        float duration = Mathf.Max(0f, cardIntroMoveDuration);
        for (float t = 0f; t < duration && reward != null; t += Time.unscaledDeltaTime)
        {
            float normalized = t / duration;
            float amount = useBurstMove ? BurstMoveAmount(normalized)
                : cardIntroMoveCurve != null && cardIntroMoveCurve.length > 0 ? cardIntroMoveCurve.Evaluate(normalized) : normalized;
            for (int i = 0; i < 3; i++)
                if (movers[i] != null) movers[i].localPosition = Vector3.LerpUnclamped(starts[i], targets[i], amount);
            yield return null;
        }

        for (int i = 0; i < 3; i++)
            if (movers[i] != null) movers[i].localPosition = targets[i];

        // 3) 이동이 끝나고 cardIconRevealDelay(0.2초) 뒤 Icon을 보여 주고, 동시에 explanation을 알파 0 → 1로 페이드인합니다.
        for (float t = 0f; t < cardIconRevealDelay && reward != null; t += Time.unscaledDeltaTime)
            yield return null;
        for (int i = 0; i < 3 && reward != null; i++)
        {
            if (offeredSkills[i] == null || scaleCardRoots[i] == null) continue;
            Transform revealSkillRoot = FindChild(scaleCardRoots[i], "Skill");
            if (revealSkillRoot != null && revealSkillRoot.Find("memory") != null)
                RevealSkillContent(i, revealSkillRoot);
        }

        cardIntroRoutine = null;
        StartExplanationFadeIn();
        for (int i = 0; i < 3; i++)
        {
            if (offeredSkills[i] == null) continue;
            cardDissolveCoroutines[i] = null;
            UnlockCardInteraction(i);
        }
        RefreshSkipRevealState();
    }

    // 지수 감속(Expo Out): 0에서 1로, 출발 직후 크게 이동하고 끝에서 부드럽게 멈춥니다.
    private float BurstMoveAmount(float t)
    {
        t = Mathf.Clamp01(t);
        float k = Mathf.Max(0.01f, burstMoveStrength);
        return (1f - Mathf.Exp(-k * t)) / (1f - Mathf.Exp(-k));
    }

    private void SpawnCardIntroVfx(Transform content, Vector3 center)
    {
        ClearCardIntroVfx();
        activeCardIntroHold = -1f;
        if (cardIntroVfxPrefab == null)
            return;

        // Skill_content(레이아웃) 안에 넣으면 카드 배치가 바뀌므로 패널 아래, Skill_content 바로 위 순서에 둡니다.
        activeCardIntroVfx = Instantiate(cardIntroVfxPrefab, transform, false);
        ApplyCardIntroVfxRarity(activeCardIntroVfx);
        activeCardIntroVfx.name = cardIntroVfxPrefab.name + "_CardIntroVFX";
        activeCardIntroVfx.AddComponent<BattleRewardRarityVfxPauseOnMenu>();
        if (content != null && content.parent == transform)
            activeCardIntroVfx.transform.SetSiblingIndex(content.GetSiblingIndex() + 1);
        activeCardIntroVfx.transform.position = center;
        activeCardIntroVfx.transform.localPosition += cardIntroVfxOffset;
        activeCardIntroVfx.transform.localRotation = Quaternion.identity;
        activeCardIntroVfx.transform.localScale = cardIntroVfxScale;
        activeCardIntroVfx.SetActive(true);
    }

    // 등급 묶음: 0 common, 1 rare, 2 epic, 3 unique
    private static int GetRarityTier(SkillRarity rarity)
    {
        switch (rarity)
        {
            case SkillRarity.Rare: return 1; // CoreRare와 같은 값
            case SkillRarity.Epic: return 2; // CoreEpic과 같은 값
            case SkillRarity.Unique: return 3;
            default: return 0;
        }
    }

    // 세 카드 중 가장 높은 등급을 씁니다.
    private int GetHighestOfferedTier()
    {
        int tier = 0;
        for (int i = 0; i < offeredSkills.Length; i++)
            if (offeredSkills[i] != null) tier = Mathf.Max(tier, GetRarityTier(offeredSkills[i].Rarity));
        return tier;
    }

    private static bool IsCardIntroVfxTierName(string name)
    {
        foreach (string tierName in CardIntroVfxTierNames)
            if (string.Equals(name, tierName, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    // 등장 VFX(Vfx_memory) 안에서 등급에 맞는 자식(common/rare/epic/unique)만 켜고 재생합니다.
    // 맞는 자식이 없으면 common을 켭니다. 켜진 자식 안 Star의 Start Delay를 이동 대기 시간으로 기억합니다.
    private void ApplyCardIntroVfxRarity(GameObject vfx)
    {
        activeCardIntroHold = -1f;
        if (vfx == null) return;
        string wanted = CardIntroVfxTierNames[GetHighestOfferedTier()];
        Transform chosen = null;
        Transform fallback = null;
        foreach (Transform child in vfx.transform)
        {
            if (string.Equals(child.name, wanted, StringComparison.OrdinalIgnoreCase)) chosen = child;
            if (string.Equals(child.name, "common", StringComparison.OrdinalIgnoreCase)) fallback = child;
        }
        if (chosen == null) chosen = fallback;
        if (chosen == null) return;

        foreach (Transform child in vfx.transform)
            if (IsCardIntroVfxTierName(child.name)) child.gameObject.SetActive(child == chosen);
        foreach (ParticleSystem particle in chosen.GetComponentsInChildren<ParticleSystem>(true))
            if (!particle.isPlaying) particle.Play(false);

        Transform star = chosen.Find("Star");
        ParticleSystem starParticle = star != null ? star.GetComponent<ParticleSystem>() : null;
        if (starParticle == null) return;
        ParticleSystem.MinMaxCurve delay = starParticle.main.startDelay;
        if (delay.mode == ParticleSystemCurveMode.Constant) activeCardIntroHold = delay.constant;
        else if (delay.mode == ParticleSystemCurveMode.TwoConstants) activeCardIntroHold = delay.constantMax;
        else activeCardIntroHold = delay.curveMultiplier;
    }

    private float GetCardIntroHoldDuration()
    {
        if (useStarDelayForHold && activeCardIntroHold >= 0f) return activeCardIntroHold;
        return Mathf.Max(0f, cardIntroHoldDuration);
    }

    private void ClearCardIntroVfx()
    {
        if (activeCardIntroVfx == null) return;
        activeCardIntroVfx.SetActive(false);
        Destroy(activeCardIntroVfx);
        activeCardIntroVfx = null;
    }

    // ===== 카드 Back (깨진 유리) =====
    private void PrepareCardBackPool()
    {
        cardBackVfxPool.Clear();
        if (cardBackVfxPrefabs == null) return;
        foreach (GameObject prefab in cardBackVfxPrefabs)
            if (prefab != null) cardBackVfxPool.Add(prefab);
    }

    // 목록에서 무작위로 하나 꺼냅니다. 다 쓰면 목록을 다시 채웁니다. (3개 이상이면 세 카드가 겹치지 않음)
    private GameObject TakeCardBackVfxPrefab()
    {
        if (cardBackVfxPool.Count == 0) PrepareCardBackPool();
        if (cardBackVfxPool.Count == 0) return null;
        int pick = UnityEngine.Random.Range(0, cardBackVfxPool.Count);
        GameObject prefab = cardBackVfxPool[pick];
        cardBackVfxPool.RemoveAt(pick);
        return prefab;
    }

    private void ApplyCardBack(int index, Transform card, SkillRarity rarity)
    {
        ReleaseCardBack(index);
        Transform icon = card != null ? FindChild(card, "Icon") : null;
        if (icon == null || icon.parent == null) return;

        GameObject prefab = TakeCardBackVfxPrefab();
        if (prefab == null) return;

        // Icon과 같은 부모·같은 위치에, Icon 뒤 순서로 만듭니다. (카드 묶음 안이라 등장 이동을 함께 따라갑니다.)
        GameObject vfx = Instantiate(prefab, icon.parent, false);
        vfx.name = prefab.name + "_CardBackVFX";
        Transform back = vfx.transform;
        back.SetSiblingIndex(icon.GetSiblingIndex());
        back.localRotation = icon.localRotation;
        if (icon is RectTransform iconRect && back is RectTransform backRect)
            backRect.pivot = iconRect.pivot;
        back.localScale = Vector3.one * 1.75f;
        back.localPosition = icon.localPosition + cardBackVfxOffset;
        if (vfx.GetComponent<BattleRewardRarityVfxPauseOnMenu>() == null)
            vfx.AddComponent<BattleRewardRarityVfxPauseOnMenu>();
        CanvasGroup group = vfx.GetComponent<CanvasGroup>();
        if (group == null) group = vfx.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        // 등급 색을 프리팹 안 card 파티클의 Start Color에 넣습니다. (인스턴스만 바뀌고 프리팹은 그대로입니다.)
        Color rarityColor = RarityColor(rarity);
        // 프리팹 루트(glass)의 Image 색도 등급 색으로 바꿉니다. 하위 Image는 건드리지 않습니다.
        Image glassImage = vfx.GetComponent<Image>();
        if (glassImage != null)
        {
            float glassAlpha = keepCardBackVfxAlpha ? glassImage.color.a : rarityColor.a;
            glassImage.color = new Color(rarityColor.r, rarityColor.g, rarityColor.b, glassAlpha);
        }
        foreach (ParticleSystem particle in vfx.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (!string.IsNullOrWhiteSpace(cardBackVfxColorTarget) &&
                !string.Equals(particle.gameObject.name, cardBackVfxColorTarget, StringComparison.OrdinalIgnoreCase))
                continue;
            ParticleSystem.MainModule main = particle.main;
            float alpha = keepCardBackVfxAlpha ? main.startColor.color.a : rarityColor.a;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(rarityColor.r, rarityColor.g, rarityColor.b, alpha));
        }

        cardBackVfxInstances[index] = vfx;
    }

    private void ReleaseCardBack(int index)
    {
        if (cardBackVfxInstances[index] == null) return;
        cardBackVfxInstances[index].SetActive(false);
        Destroy(cardBackVfxInstances[index]);
        cardBackVfxInstances[index] = null;
    }

    // 등장 VFX가 재생되는 순간 Back(Background)과 Back VFX만 먼저 보이게 합니다.
    // Skill 안의 나머지(이름, 설명, 아이콘 등)는 숨겨 두었다가 스킬 정보 공개(RevealSkillContent) 때 다시 켭니다.
    private void EarlyRevealCardBack(int index)
    {
        Transform card = scaleCardRoots[index];
        Transform skillRoot = card != null ? FindChild(card, "Skill") : null;
        if (skillRoot == null || skillRoot.gameObject.activeSelf) return;

        earlyHiddenSkillChildren[index].Clear();
        Transform revealRoot = skillRoot.Find("memory") ?? skillRoot;
        SetExplanationAlpha(index, 0f);
        for (int c = 0; c < revealRoot.childCount; c++)
        {
            GameObject child = revealRoot.GetChild(c).gameObject;
            if (!child.activeSelf || child.name == "Background" || child.name.EndsWith("_RarityIndicatorVFX") || child.name.EndsWith("_CardBackVFX")) continue;
            child.SetActive(false);
            earlyHiddenSkillChildren[index].Add(child);
        }
        skillRoot.gameObject.SetActive(true);

        // Back VFX는 0초에는 숨겨 두고, 카드가 가운데에서 이동을 시작할 때 켭니다. (ShowCardBackVfx)
        if (cardBackVfxInstances[index] != null)
            cardBackVfxInstances[index].SetActive(false);
    }

    // Back VFX를 켜고 파티클을 처음부터 재생합니다.
    private void ShowCardBackVfx(int index)
    {
        GameObject vfx = index >= 0 && index < cardBackVfxInstances.Length ? cardBackVfxInstances[index] : null;
        if (vfx == null || vfx.activeSelf) return;
        vfx.SetActive(true);
        foreach (ParticleSystem particle in vfx.GetComponentsInChildren<ParticleSystem>(true))
        {
            particle.Clear(true);
            particle.Play(true);
        }
    }

    private void RestoreEarlyHiddenSkillChildren(int index)
    {
        foreach (GameObject child in earlyHiddenSkillChildren[index])
            if (child != null) child.SetActive(true);
        earlyHiddenSkillChildren[index].Clear();
    }

    private void ShowPanelWithEyeBlinkIntro(Transform content)
    {
        IsContentRevealed = false;
        int token = ++eyeBlinkIntroToken;
        EyeBlinkEffect blink = useEyeBlinkIntro && Application.isPlaying ? EyeBlinkEffect.FindDefault() : null;
        if (blink == null)
        {
            ActivatePanelForIntro(false);
            StartPanelIntro(content, false);
            return;
        }

        blink.PlayBlink(0f,
            () =>
            {
                if (token == eyeBlinkIntroToken && reward != null)
                    ActivatePanelForIntro(true);
            },
            () =>
            {
                if (token != eyeBlinkIntroToken || reward == null) return;
                if (!gameObject.activeSelf) ActivatePanelForIntro(true);
                StartPanelIntro(content, true);
            }, -1f, true);
    }

    // 패널을 켭니다. hideContent면 배경을 뺀 나머지(Skill_content 등)를 숨긴 채로 켭니다.
    private void ActivatePanelForIntro(bool hideContent)
    {
        CollectEyeBlinkIntroGroups();
        SetEyeBlinkIntroGroups(hideContent ? 0f : 1f, !hideContent);
        BattleUiGroups.Show(gameObject);
        transform.SetAsLastSibling();
    }

    // 카드 디졸브, 등급 VFX, 스킬 정보 공개, 스킵 버튼 준비, 튜토리얼 대사를 시작합니다.
    private void StartPanelIntro(Transform content, bool fadeContent)
    {
        if (!gameObject.activeInHierarchy) return;
        IsContentRevealed = true;
        ContentRevealStarted?.Invoke(this);
        if (eyeBlinkIntroFadeRoutine != null)
        {
            StopCoroutine(eyeBlinkIntroFadeRoutine);
            eyeBlinkIntroFadeRoutine = null;
        }
        if (fadeContent) eyeBlinkIntroFadeRoutine = StartCoroutine(FadeInEyeBlinkIntroGroups());
        else SetEyeBlinkIntroGroups(1f, true);
        // 등급별 VFX와 등급 표시(Rarity Indicator) VFX는 쓰지 않습니다.
        for (int i = 0; i < 3; i++)
        {
            if (offeredSkills[i] == null) continue;
            Transform card = GetSkillCardRoot(content, i);
            if (card == null) continue;
            Transform skillRoot = FindChild(card, "Skill");
            if (skillRoot == null) continue;
            // 새 구조(memory)는 카드가 이동을 시작하기 직전에 공개합니다. (PlayCardGatherIntro)
            if (skillRoot.Find("memory") != null) continue;
            // Skill information reveal is timed independently from the card dissolve sequence.
            float revealDelay = Mathf.Max(0f, skillRevealDelay);
            if (revealDelay <= 0f) RevealSkillContent(i, skillRoot);
            else pendingSkillReveal[i] = StartCoroutine(RevealSkillAfterDelay(i, skillRoot, revealDelay));
        }
        // 카드 그림 디졸브는 쓰지 않습니다. 끝난 상태(완전히 보임)로 바로 맞추고,
        // 카드가 가운데에 모였다가 원래 자리로 이동한 뒤 선택할 수 있게 합니다.
        for (int i = 0; i < 3; i++)
        {
            if (offeredSkills[i] == null) continue;
            SetCardDissolveAmount(i, 1f);
        }
        if (cardIntroRoutine != null) StopCoroutine(cardIntroRoutine);
        cardIntroRoutine = StartCoroutine(PlayCardGatherIntro(content));
        for (int i = 0; i < 3; i++)
            if (offeredSkills[i] != null) cardDissolveCoroutines[i] = cardIntroRoutine;
        RefreshSkipRevealState();
        if (tutorial03RewardDialoguePending)
            tutorial03RewardDialogueRoutine = StartCoroutine(PlayTutorial03RewardDialogueAfterIntro());
    }

    private void CollectEyeBlinkIntroGroups()
    {
        eyeBlinkIntroGroups.Clear();
        if (eyeBlinkIntroHiddenObjects != null && eyeBlinkIntroHiddenObjects.Length > 0)
        {
            foreach (GameObject target in eyeBlinkIntroHiddenObjects)
                AddEyeBlinkIntroGroup(target != null ? target.transform : null);
            return;
        }

        AddEyeBlinkIntroGroup(skillContent != null ? skillContent : FindChild(transform, "Skill_content"));
        AddEyeBlinkIntroGroup(charContent != null ? charContent : FindChild(transform, "Char_content"));
        AddEyeBlinkIntroGroup(skipButton != null ? skipButton.transform : FindChild(transform, "SkipButton"));
    }

    private void AddEyeBlinkIntroGroup(Transform target)
    {
        if (target == null) return;
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        if (group == null) group = target.gameObject.AddComponent<CanvasGroup>();
        if (!eyeBlinkIntroGroups.Contains(group)) eyeBlinkIntroGroups.Add(group);
    }

    private void SetEyeBlinkIntroGroups(float alpha, bool interactive)
    {
        foreach (CanvasGroup group in eyeBlinkIntroGroups)
        {
            if (group == null) continue;
            group.alpha = alpha;
            group.interactable = interactive;
            group.blocksRaycasts = interactive;
        }
    }

    private IEnumerator FadeInEyeBlinkIntroGroups()
    {
        SetEyeBlinkIntroGroups(0f, true);
        float duration = Mathf.Max(0f, eyeBlinkIntroContentFadeDuration);
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float a = Mathf.SmoothStep(0f, 1f, t / duration);
            foreach (CanvasGroup group in eyeBlinkIntroGroups)
                if (group != null) group.alpha = a;
            yield return null;
        }
        SetEyeBlinkIntroGroups(1f, true);
        eyeBlinkIntroFadeRoutine = null;
    }

    private IEnumerator PlayTutorial03RewardDialogueAfterIntro()
    {
        // Wait for all visible offered cards to finish dissolving and revealing.
        // Waiting on the coroutine fields (rather than a hard-coded duration)
        // follows the per-card inspector timing and optional animations.
        while (reward != null && gameObject.activeInHierarchy)
        {
            bool finished = true;
            for (int i = 0; i < offeredSkills.Length; i++)
            {
                if (offeredSkills[i] == null) continue;
                if (!cardInteractionReady[i] || cardDissolveCoroutines[i] != null || pendingSkillReveal[i] != null)
                {
                    finished = false;
                    break;
                }
            }
            if (finished) break;
            yield return null;
        }
        if (reward != null && gameObject.activeInHierarchy)
        {
            // The reward panel stays open, but its cards cannot be selected
            // while the dialogue UI is showing.
            TutorialBattleSequence tutorial = TutorialBattleSequence.FindOrCreateForReward(this);
            if (tutorial == null)
            {
                Debug.LogWarning("[BattleRewardSkillPanelUI] Tutorial_03 reward dialogue runner missing; unlock skill choices.", this);
            }
            else
            {
                yield return StartCoroutine(tutorial.PlayThirdTutorialSkillRewardDialogue());
            }
        }
        tutorial03RewardDialoguePending = false;
        tutorial03RewardDialogueRoutine = null;
        if (reward != null && gameObject.activeInHierarchy)
        {
            RefreshSkipRevealState();
            BattleSceneController scene = FindFirstObjectByType<BattleSceneController>(FindObjectsInactive.Exclude);
            if (scene != null)
            {
                TutorialFocusGuideRunner guide = scene.GetComponent<TutorialFocusGuideRunner>();
                if (guide == null) guide = scene.gameObject.AddComponent<TutorialFocusGuideRunner>();
                guide.BeginTutorial03RewardGuide(TutorialMapRoute.GetMapId(TutorialRoomProfile.MemoryBattle));
            }
            else Debug.LogWarning("[BattleRewardSkillPanelUI] Cannot start Tutorial_03 Order 27: BattleSceneController missing.", this);
        }
    }

    // 파티의 현재 장착 기억을 Char_content에 표시합니다. 이 영역은 정보 표시 전용입니다.
    // Prefer the matching card in the actual Skill_content hierarchy. Inspector refs are fallback.
    private Transform GetSkillCardRoot(Transform content, int index)
    {
        if (content == null || index < 0 || index >= 3) return null;
        Transform card = FindChild(content, "SkillPanel" + (index + 1));
        if (card == null) card = FindChild(content, "Skill0" + (index + 1));
        if (card == null) card = FindChild(content, "Skill " + (index + 1));
        if (card == null) card = FindChild(content, "Skill" + (index + 1));
        if (card == null) card = SkillRef(index)?.root;
        return card;
    }

    // 새 카드 구조(Skill n 아래 memory, explanation)는 카드 루트를 레이아웃이 배치하므로,
    // 움직임·축소·페이드에 쓸 묶음(Visual)을 실행 중에 만들고 memory, explanation을 그 안으로 옮깁니다.
    private static void EnsureCardVisualRoot(Transform card)
    {
        if (card == null || card.Find("Mask") != null || card.Find(CardVisualRootName) != null) return;
        Transform memory = card.Find("memory");
        Transform explanation = card.Find("explanation");
        if (memory == null && explanation == null) return;

        GameObject go = new GameObject(CardVisualRootName, typeof(RectTransform));
        go.layer = card.gameObject.layer;
        RectTransform visual = (RectTransform)go.transform;
        visual.SetParent(card, false);
        visual.anchorMin = Vector2.zero;
        visual.anchorMax = Vector2.one;
        visual.pivot = new Vector2(0.5f, 0.5f);
        visual.offsetMin = Vector2.zero;
        visual.offsetMax = Vector2.zero;
        visual.localRotation = Quaternion.identity;
        visual.localScale = Vector3.one;
        go.AddComponent<LayoutElement>().ignoreLayout = true;

        Transform first = memory;
        Transform second = explanation;
        if (first == null || (second != null && second.GetSiblingIndex() < first.GetSiblingIndex()))
        {
            first = explanation;
            second = memory;
        }
        visual.SetSiblingIndex(first.GetSiblingIndex());
        first.SetParent(visual, false);
        if (second != null) second.SetParent(visual, false);
    }

    // memory 영역도 호버·클릭을 받도록 투명한 레이캐스트 Image를 붙입니다. (Back VFX는 레이캐스트를 막아 둡니다.)
    private static void EnsureMemoryHitArea(Transform card)
    {
        Transform memory = card != null ? FindChild(card, "memory") : null;
        if (memory == null) return;
        Image hitArea = memory.GetComponent<Image>();
        if (hitArea == null)
        {
            hitArea = memory.gameObject.AddComponent<Image>();
            hitArea.color = new Color(1f, 1f, 1f, 0f);
        }
        hitArea.raycastTarget = true;
    }

    private CanvasGroup GetExplanationGroup(int index)
    {
        Transform card = index >= 0 && index < scaleCardRoots.Length ? scaleCardRoots[index] : null;
        Transform explanation = card != null ? FindChild(card, "explanation") : null;
        if (explanation == null) return null;
        CanvasGroup group = explanation.GetComponent<CanvasGroup>();
        if (group == null) group = explanation.gameObject.AddComponent<CanvasGroup>();
        return group;
    }

    private void SetExplanationAlpha(int index, float alpha)
    {
        CanvasGroup group = GetExplanationGroup(index);
        if (group != null) group.alpha = alpha;
    }

    private void StopExplanationFade()
    {
        for (int i = 0; i < explanationFadeOuts.Length; i++)
        {
            if (explanationFadeOuts[i] != null) StopCoroutine(explanationFadeOuts[i]);
            explanationFadeOuts[i] = null;
        }
        if (explanationFadeRoutine == null) return;
        StopCoroutine(explanationFadeRoutine);
        explanationFadeRoutine = null;
    }

    // 카드가 제자리로 돌아온 뒤 explanation을 페이드인합니다.
    private void StartExplanationFadeIn()
    {
        StopExplanationFade();
        explanationFadeRoutine = StartCoroutine(FadeInExplanations());
    }

    private void StartExplanationFadeOut(int selectedIndex)
    {
        StopExplanationFade();
        SetExplanationAlpha(selectedIndex, 1f);
        SetIconFadeAlpha(selectedIndex, 1f);
        for (int i = 0; i < explanationFadeOuts.Length; i++)
            explanationFadeOuts[i] = StartCoroutine(FadeOutExplanation(i, i == selectedIndex));
    }

    private IEnumerator FadeOutExplanation(int index, bool selected)
    {
        // Use the actual movement completion, including the no-move center choice.
        while (selected && selectedCardMoveCoroutine != null && reward != null)
            yield return null;
        if (reward == null) yield break;

        CanvasGroup group = GetExplanationGroup(index);
        float from = group != null ? group.alpha : 0f;
        Transform target = cardBackVfxInstances[index] != null && !string.IsNullOrWhiteSpace(cardBackSelectFadeTarget)
            ? cardBackVfxInstances[index].transform.Find(cardBackSelectFadeTarget) : null;
        CanvasGroup glass = null;
        if (target != null && target.gameObject.activeInHierarchy)
        {
            foreach (ParticleSystem particle in target.GetComponentsInChildren<ParticleSystem>(true))
                particle.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            glass = target.GetComponent<CanvasGroup>();
            if (glass == null) glass = target.gameObject.AddComponent<CanvasGroup>();
            glass.interactable = false;
            glass.blocksRaycasts = false;
        }

        float glassFrom = glass != null ? glass.alpha : 0f;
        float duration = Mathf.Max(0f, explanationFadeOutDuration);
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / duration);
            if (group != null) group.alpha = Mathf.Lerp(from, 0f, k);
            if (glass != null) glass.alpha = Mathf.Lerp(glassFrom, 0f, k);
            yield return null;
        }
        if (group != null) group.alpha = 0f;
        if (glass != null)
        {
            glass.alpha = 0f;
            glass.gameObject.SetActive(false);
        }
        explanationFadeOuts[index] = null;
    }

    private CanvasGroup GetIconFadeGroup(int index)
    {
        if (index < 0 || index >= scaleCardRoots.Length) return null;
        Transform icon = FindChild(scaleCardRoots[index], "Icon");
        if (icon == null) return null;
        CanvasGroup group = icon.GetComponent<CanvasGroup>();
        if (group == null) group = icon.gameObject.AddComponent<CanvasGroup>();
        return group;
    }

    private void SetIconFadeAlpha(int index, float alpha)
    {
        CanvasGroup group = GetIconFadeGroup(index);
        if (group != null) group.alpha = alpha;
    }

    private IEnumerator FadeInExplanations()
    {
        CanvasGroup[] groups = new CanvasGroup[3];
        for (int i = 0; i < 3; i++)
            if (offeredSkills[i] != null) groups[i] = GetExplanationGroup(i);
        // Icon도 explanation과 같은 시간·같은 타이밍으로 페이드인합니다.
        CanvasGroup[] iconGroups = new CanvasGroup[3];
        for (int i = 0; i < 3; i++)
        {
            if (offeredSkills[i] == null) continue;
            iconGroups[i] = GetIconFadeGroup(i);
            if (iconGroups[i] != null) iconGroups[i].alpha = 0f;
        }
        float duration = Mathf.Max(0f, explanationFadeInDuration);
        for (float t = 0f; t < duration && reward != null; t += Time.unscaledDeltaTime)
        {
            float alpha = Mathf.Clamp01(t / duration);
            for (int i = 0; i < 3; i++)
                if (groups[i] != null) groups[i].alpha = alpha;
            for (int i = 0; i < 3; i++)
                if (iconGroups[i] != null) iconGroups[i].alpha = alpha;
            yield return null;
        }
        for (int i = 0; i < 3; i++)
            if (groups[i] != null) groups[i].alpha = 1f;
        for (int i = 0; i < 3; i++)
            if (iconGroups[i] != null) iconGroups[i].alpha = 1f;
        explanationFadeRoutine = null;
    }

    private float GetCardDissolveStartDelay(int index)
    {
        float delay = Mathf.Max(0f, dissolveDelay);
        if (index >= 1) delay += Mathf.Max(0f, skillPanel2DissolveDelay);
        if (index >= 2) delay += Mathf.Max(0f, skillPanel3DissolveDelay);
        return delay;
    }

    private IEnumerator RevealSkillAfterDelay(int index, Transform skillRoot, float delay)
    {
        yield return new WaitForSeconds(Mathf.Max(0f, delay));
        pendingSkillReveal[index] = null;
        if (reward != null && skillRoot != null && gameObject.activeInHierarchy &&
            skillRoot.parent != null && skillRoot.parent.gameObject.activeInHierarchy)
            RevealSkillContent(index, skillRoot);
        RefreshSkipRevealState();
    }

    private void RevealSkillContent(int index, Transform skillRoot)
    {
        ShowCardBackVfx(index);
        skillRoot.gameObject.SetActive(true);
        RestoreEarlyHiddenSkillChildren(index);
        PositionFastType(scaleCardRoots[index]);
    }

    private void StopSkillReveal(int index)
    {
        if (pendingSkillReveal[index] != null)
        {
            StopCoroutine(pendingSkillReveal[index]);
            pendingSkillReveal[index] = null;
        }
    }

    public void SetCardHovered(int index, bool hovered)
    {
        if (index < 0 || index >= cardHovered.Length) return;
        cardHovered[index] = clickedCardIndex < 0 && pendingReplacementCard < 0 && !processing && cardInteractionReady[index] && hovered;
        if (cardHovered[index])
            ShowPreviewForOfferedCard(index);
    }

    public static List<StatusEffectRuntimeData> BuildEffectPreview(SkillMasterData skill)
    {
        return BuildEffectPreview(skill, DataManager.Instance?.EffectDatabase);
    }

    public static List<StatusEffectRuntimeData> BuildEffectPreview(
        SkillMasterData skill,
        EffectDatabase effectDatabase)
    {
        var result = new List<StatusEffectRuntimeData>();
        if (skill == null)
            return result;

        string description = SkillDescriptionFormatter.Format(
            GameDataLocalization.SkillDetailsTemplate(skill),
            skill.ValueRate,
            skill.CountRate,
            skill.ScalingType,
            false,
            skill.EffectIds,
            skill.ResourceCostValue);
        List<string> effectIds = SkillDescriptionFormatter.ExtractLinkedEffectIds(description);
        var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < effectIds.Count; i++)
        {
            if (added.Add(effectIds[i]))
                result.Add(new StatusEffectRuntimeData(effectIds[i], 1));
        }

        if (!string.IsNullOrWhiteSpace(skill.EffectIds) && effectDatabase != null)
        {
            string[] directIds = skill.EffectIds.Split(';');
            for (int i = 0; i < directIds.Length; i++)
            {
                string id = directIds[i].Trim();
                if (string.IsNullOrWhiteSpace(id) || added.Contains(id))
                    continue;
                if (!effectDatabase.TryGet(id, out EffectMasterData effect) ||
                    effect == null || effect.Mark != 1)
                    continue;

                added.Add(id);
                result.Add(new StatusEffectRuntimeData(id, 1));
            }
        }

        return result;
    }

    private void RefreshOfferedSkillEffectTooltip()
    {
        int index = -1;
        if (ShowingGamepadEffects && GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.UsingGamepadPointer &&
            !UIPanelButton.IsMenuPanelOpen && UIManager.Instance?.IsConfirmDialogOpen != true &&
            UIManager.Instance?.IsOptionPanelOpen != true && UIManager.Instance?.IsRecordPanelOpen != true)
        {
            for (int i = 0; i < scaleCardRoots.Length; i++)
            {
                if (!IsCardInteractionReady(i) || offeredSkills[i] == null ||
                    scaleCardRoots[i] is not RectTransform || !GamepadNavigationRouter.IsGamepadFocused(scaleCardRoots[i]))
                    continue;

                index = i;
                break;
            }
        }

        if (index != offeredSkillEffectCardIndex)
        {
            HideOfferedSkillEffectTooltip();
            if (index >= 0)
                ShowOfferedSkillEffectTooltip(index, (RectTransform)scaleCardRoots[index]);
            return;
        }

        if (index < 0 || offeredSkillEffectPreview.Count == 0 || offeredSkillEffectTooltip == null)
            return;

        var anchor = (RectTransform)scaleCardRoots[index];
        if (offeredEffectAnchorMatrix == anchor.localToWorldMatrix && offeredEffectAnchorRect == anchor.rect)
            return;

        offeredEffectAnchorMatrix = anchor.localToWorldMatrix;
        offeredEffectAnchorRect = anchor.rect;
        offeredSkillEffectTooltip.UpdateSkillEffectListPosition(this, anchor, null, Vector2.zero,
            offeredSkillEffectTooltipVerticalSpacing, SkillEffectTooltipPlacement.BelowCenter);
    }

    private void ShowOfferedSkillEffectTooltip(int index, RectTransform anchor)
    {
        offeredSkillEffectCardIndex = index;
        offeredSkillEffectPreview.AddRange(BuildEffectPreview(offeredSkills[index]));
        if (offeredSkillEffectPreview.Count == 0)
            return;

        offeredSkillEffectTooltip ??= UnitStatusEffectTooltipUI.GetOrCreate();
        if (offeredSkillEffectTooltip == null)
            return;

        offeredEffectAnchorMatrix = anchor.localToWorldMatrix;
        offeredEffectAnchorRect = anchor.rect;
        offeredSkillEffectTooltip.ShowSkillEffectList(this, offeredSkillEffectPreview,
            anchor, null, Vector2.zero, offeredSkillEffectTooltipVerticalSpacing,
            placement: SkillEffectTooltipPlacement.BelowCenter);
    }

    private void HideOfferedSkillEffectTooltip()
    {
        offeredSkillEffectCardIndex = -1;
        offeredSkillEffectPreview.Clear();
        offeredSkillEffectTooltip?.HideSkillEffectList(this);
    }

    private bool cardAudioSuspendedForPause;

    private void LateUpdate()
    {
        RefreshPrompt(false);
        if (equippedSkillTooltipAnchor != null && equippedSkillTooltipPanel != null &&
            equippedSkillTooltipPanel.gameObject.activeInHierarchy)
        {
            PositionEquippedSkillTooltip();
            RefreshEquippedSkillEffectPosition();
        }
        if (reward == null) return;
        RefreshOfferedSkillEffectTooltip();
        // Treat exits and enters in the same frame as a single focus change.
        if (!previewFromReplacement && previewOfferedCardIndex >= 0 && !cardHovered[previewOfferedCardIndex])
            ClearSkillSlotPreviewVfx();

        bool isPaused = Time.timeScale <= 0.0001f;
        if (isPaused != cardAudioSuspendedForPause)
        {
            cardAudioSuspendedForPause = isPaused;
            for (int i = 0; i < scaleCardRoots.Length; i++)
                SetCardAudioEnabled(scaleCardRoots[i], !isPaused && cardInteractionReady[i]);
        }
        if (isPaused) return;
        float blend = scaleTransitionSpeed <= 0f
            ? 1f : 1f - Mathf.Exp(-scaleTransitionSpeed * Time.deltaTime);
        for (int i = 0; i < scaleCardRoots.Length; i++)
        {
            Transform card = scaleCardRoots[i];
            if (card == null || offeredSkills[i] == null) continue;
            float multiplier = !cardInteractionReady[i] ? normalScale
                : clickedCardIndex == i ? clickedScale
                : (clickedCardIndex >= 0 ? normalScale
                : (cardHovered[i] ? hoverScale : normalScale));
            card.localScale = Vector3.Lerp(card.localScale, baseCardScales[i] * multiplier, blend);
        }
    }

    private void ResetAllCardScales()
    {
        for (int i = 0; i < scaleCardRoots.Length; i++)
        {
            if (scaleCardRoots[i] != null)
                scaleCardRoots[i].localScale = baseCardScales[i];
            SetCardAudioEnabled(scaleCardRoots[i], false);
            scaleCardRoots[i] = null;
            cardHovered[i] = false;
            cardInteractionReady[i] = false;
        }
        clickedCardIndex = -1;
    }

    private void BindPartyContent()
    {
        Transform content = charContent != null ? charContent : FindChild(transform, "Char_content");
        if (content == null) return;
        DataManager dm = DataManager.Instance;
        // Char_content에는 카드 하나(Char)만 두고, 이 패널이 표시하는 캐릭터의 정보와 장착 스킬만 보여 줍니다.
        content.gameObject.SetActive(true);
        Transform card = GetDisplayCharacterCard(content);
        HideOtherCharacterCards(content, card);
        if (card == null) return;
        string characterId = GetDisplayPartyCharacterId();
        CharacterRuntimeData character = null;
        bool hasCharacter = !string.IsNullOrWhiteSpace(characterId) &&
            dm?.CharacterRuntimeStore != null &&
            dm.CharacterRuntimeStore.TryGet(characterId, out character) && character != null;
        card.gameObject.SetActive(hasCharacter);
        if (!hasCharacter) return;

        Sprite portrait = null;
        if (dm.CharacterIconDatabase != null)
        {
            dm.CharacterIconDatabase.TryGetIcon(characterId, out portrait);
        }
        if (portrait == null && dm.CharacterDatabase != null &&
            dm.CharacterDatabase.TryGet(characterId, out CharacterMasterData portraitData))
            portrait = portraitData.Icon;
        SetSprite(GetImage(card, "Icon/Mask/Image"), portrait);

        TMP_Text nameLabel = GetText(card, "Name");
        if (nameLabel != null)
        {
            string characterName = characterId;
            if (dm.CharacterDatabase != null &&
                dm.CharacterDatabase.TryGet(characterId, out CharacterMasterData master))
            {
                string localizedName = GameDataLocalization.CharacterName(master);
                if (!string.IsNullOrWhiteSpace(localizedName)) characterName = localizedName;
                else if (!string.IsNullOrWhiteSpace(master.Name)) characterName = master.Name;
            }
            SetDynamicText(nameLabel, characterName);
        }

        SkillInventoryEquipService.EnsureEquippedSkillArray(character);
        for (int slot = 0; slot < 3; slot++)
        {
            Transform skillSlot = FindChild(card, "Skill/Skill0" + (slot + 1));
            if (skillSlot == null) continue;
            // 장착 기억의 런타임 인덱스는 1~3이고, 0은 패시브 슬롯입니다.
            int runtimeIndex = slot + 1;
            string skillId = character.EquippedSkillIds != null && runtimeIndex < character.EquippedSkillIds.Length
                ? character.EquippedSkillIds[runtimeIndex] : null;
            Sprite skillIcon = null;
            if (!string.IsNullOrWhiteSpace(skillId))
            {
                if (dm.SkillIconDatabase != null)
                    dm.SkillIconDatabase.TryGetIcon(skillId.Trim(), out skillIcon);
                if (skillIcon == null && dm.SkillDatabase != null &&
                    dm.SkillDatabase.TryGet(skillId.Trim(), out SkillMasterData masterSkill))
                    skillIcon = masterSkill.Icon;
            }
            SetSprite(GetImage(skillSlot, "Icon"), skillIcon);
            RewardSkillEquippedSlotClick click = skillSlot.GetComponent<RewardSkillEquippedSlotClick>();
            if (click == null) click = skillSlot.gameObject.AddComponent<RewardSkillEquippedSlotClick>();
            click.Configure(this, characterId, runtimeIndex, !string.IsNullOrWhiteSpace(skillId));
            click.SetTooltipSkillId(skillId);
            if (!replacementSlotHandlers.Contains(click)) replacementSlotHandlers.Add(click);
            // Ensure the slot itself can receive UI raycasts even if the icon has none.
            Image hitArea = skillSlot.GetComponent<Image>();
            if (hitArea == null)
            {
                hitArea = skillSlot.gameObject.AddComponent<Image>();
                hitArea.color = new Color(1f, 1f, 1f, 0f);
            }
            hitArea.raycastTarget = true;
        }
    }

    // Char_content에서 표시용 캐릭터 카드(Char)를 찾습니다. 인스펙터 Party Cards[0]을 먼저 씁니다.
    private Transform GetDisplayCharacterCard(Transform content)
    {
        if (PartyRef(0)?.root != null) return PartyRef(0).root;
        if (content == null) return null;
        return FindChild(content, "Char") ?? FindChild(content, "Char1");
    }

    // 패널이 표시하는 캐릭터(첫 번째 카드의 캐릭터)입니다. 없으면 파티 첫 번째 캐릭터를 씁니다.
    private string GetDisplayPartyCharacterId()
    {
        if (!string.IsNullOrWhiteSpace(DisplayCharacterId)) return DisplayCharacterId;
        return DataManager.Instance?.PartyRuntimeStore?.GetCharacterId(0);
    }

    private void HideOtherCharacterCards(Transform content, Transform keep)
    {
        for (int i = 1; i < 3; i++)
        {
            Transform other = PartyRef(i)?.root;
            if (other != null && other != keep) other.gameObject.SetActive(false);
            other = content != null ? content.Find("Char" + (i + 1)) : null;
            if (other != null && other != keep) other.gameObject.SetActive(false);
        }
    }

    internal void OnEquippedSkillHover(RectTransform anchor, string skillId, bool hovered,
        bool showEffects = true)
    {
        if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
        {
            HideEquippedSkillTooltipImmediately();
            return;
        }
        if (!hovered || anchor == null || string.IsNullOrWhiteSpace(skillId))
        {
            HideEquippedSkillTooltip();
            return;
        }
        DataManager dm = DataManager.Instance;
        if (dm == null || dm.SkillDatabase == null ||
            !dm.SkillDatabase.TryGet(skillId.Trim(), out SkillMasterData skill) || skill == null)
        {
            HideEquippedSkillTooltip();
            return;
        }
        if (equippedSkillTooltipPanel == null)
        {
            if (equippedSkillTooltipPrefab != null)
            {
                var view = Instantiate(equippedSkillTooltipPrefab, transform, false);
                equippedSkillTooltipPanel = (RectTransform)view.transform;
                equippedSkillTooltipPanel.pivot = new Vector2(0.5f, 0.5f);
                view.SetActive(false);
            }
            Transform found = equippedSkillTooltipPanel == null ? FindChild(transform, "TooltipPanel") : null;
            if (found != null) equippedSkillTooltipPanel = found as RectTransform;
        }
        if (equippedSkillTooltipPanel == null) return;
        equippedSkillTooltipAnchor = anchor;
        if (equippedSkillTooltipFrame == null)
            equippedSkillTooltipFrame = (equippedSkillTooltipPanel.Find("BackGround/Back") as RectTransform)
                ?? (equippedSkillTooltipPanel.Find("Background/Back") as RectTransform)
                ?? equippedSkillTooltipPanel;
        bool wasHidden = !equippedSkillTooltipPanel.gameObject.activeSelf;
        if (wasHidden)
            equippedSkillTooltipPanel.gameObject.SetActive(true);
        equippedSkillTooltipPanel.SetAsLastSibling();
        SetDynamicText(GetText(equippedSkillTooltipPanel, "NameText") ?? GetText(equippedSkillTooltipPanel, "Name"),
            GameDataLocalization.SkillName(skill));
        SetText(equippedSkillTooltipPanel, "Type/Type_text", GetSkillTypeName(skill));
        TMP_Text detail = GetText(equippedSkillTooltipPanel, "DescriptionText")
            ?? GetText(equippedSkillTooltipPanel, "Detail");
        if (detail != null)
        {
            DisableStaticLocalization(detail);
            SkillEffectInlineIconUtility.SetTooltipTextWithoutIcons(detail,
                GameDataLocalization.SkillDetails(skill));
        }
        Sprite range = null;
        if (!string.IsNullOrWhiteSpace(skill.RangeId) && dm.SkillRangeIconDatabase != null)
            dm.SkillRangeIconDatabase.TryGetIcon(skill.RangeId.Trim(), out range);
        SetSprite(GetImage(equippedSkillTooltipPanel, "Range"), range);
        Image resource = GetImage(equippedSkillTooltipPanel, "Resources_Image")
            ?? GetImage(equippedSkillTooltipPanel, "Resources_Icon");
        if (resource != null)
        {
            Sprite icon = skill.ReferenceResource == ReferenceResource.HP ? hpIcon :
                skill.ReferenceResource == ReferenceResource.UniqueResource ? karmaIcon : mpIcon;
            if (icon == null)
            {
                BattleCharacterPanelUI hud = UnityEngine.Object.FindFirstObjectByType<BattleCharacterPanelUI>(FindObjectsInactive.Include);
                if (hud != null) icon = hud.GetResourceIcon(skill.ReferenceResource);
            }
            resource.sprite = icon;
            resource.color = skill.ReferenceResource == ReferenceResource.HP ? hpColor :
                skill.ReferenceResource == ReferenceResource.UniqueResource ? karmaColor : mpColor;
            resource.gameObject.SetActive(skill.Category != Category.Passive);
        }
        TMP_Text resourceValue = GetText(equippedSkillTooltipPanel, "Resources_Text")
            ?? GetText(equippedSkillTooltipPanel, "Resources_Value");
        TMP_Text duration = GetText(equippedSkillTooltipPanel, "Duration_Text");
        bool passive = skill.Category == Category.Passive;
        if (duration != null) duration.gameObject.SetActive(passive);
        if (resourceValue != null) resourceValue.gameObject.SetActive(!passive || duration == null);
        TMP_Text costLabel = passive && duration != null ? duration : resourceValue;
        if (costLabel != null)
            SetDynamicText(costLabel, passive ? GameLocalization.Get("battle.skill.passive_duration")
                : GetResourceCostDisplayText(skill));
        for (int i = 0; i < 3; i++)
        {
            Image back = GetImage(equippedSkillTooltipPanel, "Entry_Slot/Entry0" + (i + 1) + "/Back");
            if (back != null) back.color = i < Mathf.Clamp(skill.Entry, 0, 3)
                ? new Color32(0xEE, 0xEE, 0xEE, 0xFF) : new Color32(0x11, 0x11, 0x11, 0xFF);
        }
        // Only Background/Line represents the hovered skill rarity.
        // Background/Line2 keeps its prefab-defined color.
        Color tooltipRarityColor = skill.Rarity == SkillRarity.Exclusive
            ? exclusiveTooltipLineColor : RarityColor(skill.Rarity);
        Image line = GetImage(equippedSkillTooltipPanel, "Background/Line");
        if (line != null) line.color = tooltipRarityColor;
        if (equippedSkillTooltipGroup == null)
        {
            equippedSkillTooltipGroup = equippedSkillTooltipPanel.GetComponent<CanvasGroup>();
            if (equippedSkillTooltipGroup == null)
                equippedSkillTooltipGroup = equippedSkillTooltipPanel.gameObject.AddComponent<CanvasGroup>();
        }
        equippedSkillTooltipGroup.interactable = false;
        equippedSkillTooltipGroup.blocksRaycasts = false;
        if (wasHidden) equippedSkillTooltipGroup.alpha = 0f;
        PositionEquippedSkillTooltip();
        FadeEquippedSkillTooltip(1f, equippedSkillTooltipFadeIn);

        ClearEquippedSkillEffects();
        if (!showEffects)
            return;

        List<StatusEffectRuntimeData> effects = BuildEffectPreview(skill);
        if (effects.Count == 0)
            return;

        equippedSkillEffectTooltip ??= UnitStatusEffectTooltipUI.GetOrCreate();
        if (equippedSkillEffectTooltip == null)
            return;

        equippedSkillEffectTooltip.ShowSkillEffectList(equippedSkillTooltipPanel, effects,
            equippedSkillTooltipPanel, equippedSkillTooltipFrame, Vector2.zero, equippedSkillEffectGap,
            placement: SkillEffectTooltipPlacement.AboveRight);
        showingEquippedSkillEffects = true;
        equippedEffectAnchorMatrix = equippedSkillTooltipFrame.localToWorldMatrix;
        equippedEffectAnchorRect = equippedSkillTooltipFrame.rect;
    }

    private void RefreshEquippedSkillEffectPosition()
    {
        if (!showingEquippedSkillEffects || equippedSkillEffectTooltip == null)
            return;

        Matrix4x4 matrix = equippedSkillTooltipFrame.localToWorldMatrix;
        Rect rect = equippedSkillTooltipFrame.rect;
        if (matrix == equippedEffectAnchorMatrix && rect == equippedEffectAnchorRect)
            return;

        equippedEffectAnchorMatrix = matrix;
        equippedEffectAnchorRect = rect;
        equippedSkillEffectTooltip.UpdateSkillEffectListPosition(equippedSkillTooltipPanel,
            equippedSkillTooltipPanel, equippedSkillTooltipFrame, Vector2.zero, equippedSkillEffectGap,
            SkillEffectTooltipPlacement.AboveRight);
    }

    private void ClearEquippedSkillEffects()
    {
        showingEquippedSkillEffects = false;
        if (equippedSkillTooltipPanel != null)
            equippedSkillEffectTooltip?.HideSkillEffectList(equippedSkillTooltipPanel);
    }

    private void PositionEquippedSkillTooltip()
    {
        if (equippedSkillTooltipAnchor == null || equippedSkillTooltipPanel == null) return;
        RectTransform parent = equippedSkillTooltipPanel.parent as RectTransform;
        if (parent == null) return;
        equippedSkillTooltipAnchor.GetWorldCorners(equippedSkillTooltipCorners);
        Vector3 worldTop = (equippedSkillTooltipCorners[1] + equippedSkillTooltipCorners[2]) * 0.5f;
        Canvas canvas = equippedSkillTooltipAnchor.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(camera, worldTop);
        Canvas tooltipCanvas = parent.GetComponentInParent<Canvas>();
        Camera tooltipCamera = tooltipCanvas != null && tooltipCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? tooltipCanvas.worldCamera : null;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPoint, tooltipCamera, out Vector2 local))
            return;
        equippedSkillTooltipFrame.GetWorldCorners(equippedSkillTooltipCorners);
        Vector2 bottom = parent.InverseTransformPoint(
            (equippedSkillTooltipCorners[0] + equippedSkillTooltipCorners[3]) * 0.5f);
        equippedSkillTooltipPanel.localPosition += (Vector3)(local + Vector2.up * equippedSkillTooltipGap - bottom);
    }

    private void HideEquippedSkillTooltip()
    {
        ClearEquippedSkillEffects();
        equippedSkillTooltipAnchor = null;
        FadeEquippedSkillTooltip(0f, equippedSkillTooltipFadeOut);
    }

    private void HideEquippedSkillTooltipImmediately()
    {
        ClearEquippedSkillEffects();
        equippedSkillTooltipAnchor = null;
        if (equippedSkillTooltipFadeRoutine != null)
        {
            StopCoroutine(equippedSkillTooltipFadeRoutine);
            equippedSkillTooltipFadeRoutine = null;
        }
        if (equippedSkillTooltipGroup != null)
            equippedSkillTooltipGroup.alpha = 0f;
        if (equippedSkillTooltipPanel != null)
            equippedSkillTooltipPanel.gameObject.SetActive(false);
    }

    private void FadeEquippedSkillTooltip(float target, float duration)
    {
        if (equippedSkillTooltipGroup == null) return;
        if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
        {
            HideEquippedSkillTooltipImmediately();
            return;
        }
        if (equippedSkillTooltipFadeRoutine != null)
        {
            StopCoroutine(equippedSkillTooltipFadeRoutine);
            equippedSkillTooltipFadeRoutine = null;
        }
        equippedSkillTooltipFadeRoutine = StartCoroutine(FadeEquippedSkillTooltipRoutine(target, duration));
    }

    private IEnumerator FadeEquippedSkillTooltipRoutine(float target, float duration)
    {
        float start = equippedSkillTooltipGroup.alpha;
        float elapsed = 0f;
        while (elapsed < duration && duration > 0f)
        {
            elapsed += Time.unscaledDeltaTime;
            equippedSkillTooltipGroup.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        equippedSkillTooltipGroup.alpha = target;
        if (target <= 0f && equippedSkillTooltipPanel != null)
            equippedSkillTooltipPanel.gameObject.SetActive(false);
        equippedSkillTooltipFadeRoutine = null;
    }

    // A reward-card hover previews the first free slot of the memory's owner.
    // When all three slots are occupied, the preview is shown on the chosen
    // replacement slot instead (see RewardSkillEquippedSlotClick).
    private void ShowPreviewForOfferedCard(int cardIndex)
    {
        if (cardIndex < 0 || cardIndex >= characterIds.Length ||
            clickedCardIndex >= 0 || pendingReplacementCard >= 0 || processing)
            return;
        string id = characterIds[cardIndex];
        DataManager dm = DataManager.Instance;
        if (string.IsNullOrWhiteSpace(id) || dm?.CharacterRuntimeStore == null ||
            !dm.CharacterRuntimeStore.TryGet(id, out CharacterRuntimeData character) || character == null)
            return;
        SkillInventoryEquipService.EnsureEquippedSkillArray(character);
        if (character.EquippedSkillIds == null) return;
        for (int slot = 1; slot <= 3 && slot < character.EquippedSkillIds.Length; slot++)
        {
            if (!string.IsNullOrWhiteSpace(character.EquippedSkillIds[slot])) continue;
            ShowSkillSlotPreviewVfx(id, slot, false, cardIndex);
            return;
        }
        ClearSkillSlotPreviewVfx();
    }

    internal void SetReplacementSlotPreview(string characterId, int equippedIndex, bool hovering)
    {
        bool eligible = hovering && CanShowReplacementHover(characterId, equippedIndex);
        if (eligible)
            ShowSkillSlotPreviewVfx(characterId, equippedIndex, true, -1);
        else if (previewFromReplacement && previewEquippedIndex == equippedIndex &&
                 string.Equals(previewCharacterId, characterId, StringComparison.OrdinalIgnoreCase))
            ClearSkillSlotPreviewVfx();
    }

    private void ShowSkillSlotPreviewVfx(string characterId, int equippedIndex,
        bool replacement, int cardIndex)
    {
        if (skillSlotPreviewVfxPrefab == null) return;
        if (activeSkillSlotPreviewVfx != null &&
            previewEquippedIndex == equippedIndex && previewFromReplacement == replacement &&
            string.Equals(previewCharacterId, characterId, StringComparison.OrdinalIgnoreCase))
        {
            previewOfferedCardIndex = cardIndex;
            return;
        }

        ClearSkillSlotPreviewVfx();
        RectTransform slotRect = FindEquippedSkillIconRect(characterId, equippedIndex);
        if (slotRect == null || !slotRect.gameObject.activeInHierarchy) return;
        GameObject instance = Instantiate(skillSlotPreviewVfxPrefab, transform, false);
        instance.name = skillSlotPreviewVfxPrefab.name + "_SkillSlotPreviewVFX";
        instance.transform.position = slotRect.TransformPoint(slotRect.rect.center) +
            transform.TransformVector(skillSlotPreviewVfxOffset);
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = skillSlotPreviewVfxScale;
        instance.transform.SetAsLastSibling();
        // An overlaid preview must never block the pointer from reaching the slot.
        CanvasGroup group = instance.GetComponent<CanvasGroup>();
        if (group == null) group = instance.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        foreach (Graphic graphic in instance.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
        instance.SetActive(true);
        activeSkillSlotPreviewVfx = instance;
        previewCharacterId = characterId;
        previewEquippedIndex = equippedIndex;
        previewFromReplacement = replacement;
        previewOfferedCardIndex = cardIndex;
    }

    private void ClearSkillSlotPreviewVfx()
    {
        if (activeSkillSlotPreviewVfx != null)
        {
            activeSkillSlotPreviewVfx.SetActive(false);
            Destroy(activeSkillSlotPreviewVfx);
        }
        activeSkillSlotPreviewVfx = null;
        previewCharacterId = null;
        previewEquippedIndex = -1;
        previewFromReplacement = false;
        previewOfferedCardIndex = -1;
    }

    private void SelectFirst() { Select(0); }
    private void SelectSecond() { Select(1); }
    private void SelectThird() { Select(2); }

    private void Select(int index)
    {
        if (tutorial03RewardDialoguePending || processing || reward == null || index < 0 || index >= characterIds.Length || !cardInteractionReady[index]) return;
        if (TutorialFocusGuideRunner.IsTutorial03RewardSelectionStep && index != 1) return;
        // Once replacement mode begins, the offered skill is locked until an
        // equipped slot is clicked. Do not allow reselecting or cancelling it.
        if (pendingReplacementCard >= 0) return;
        HideOfferedSkillEffectTooltip();
        string id = characterIds[index];
        ClearSkillSlotPreviewVfx();
        SkillMasterData skill = offeredSkills[index];
        if (string.IsNullOrWhiteSpace(id) || skill == null) return;
        var dm = DataManager.Instance;
        if (dm == null || !BattleRewardEquipSelectionPolicy.CanEquipRewardSkill(skill, id)) return;
        if (!dm.CharacterRuntimeStore.TryGet(id, out CharacterRuntimeData character) || character == null) return;
        TutorialFocusGuideRunner.NotifyTutorial03RewardSelected(index);
        SkillInventoryEquipService.EnsureEquippedSkillArray(character);
        if (!string.Equals(DisplayCharacterId, id, StringComparison.OrdinalIgnoreCase))
        {
            SetDisplayCharacterId(id);
            BindPartyContent();
        }
        SelectionConfirmed?.Invoke(this);
        // 임의의 장착 기억 교체를 피하기 위해 비어 있는 슬롯에만 장착합니다.
        int target = -1;
        for (int i = 1; i <= 3 && i < character.EquippedSkillIds.Length; i++)
            if (string.IsNullOrWhiteSpace(character.EquippedSkillIds[i])) { target = i; break; }
        if (target < 0)
        {
            // All active slots are occupied. Wait for the player to click an
            // equipped slot belonging to the selected skill's character.
            pendingReplacementCard = index;
            pendingReplacementCharacterId = id;
            clickedCardIndex = index;
            // While waiting for the equipped slot choice, dissolve only the other cards.
            // The selected card remains visible until replacement is actually confirmed.
            PlaySelectionCardEffects(index, false);
            SetSkipRevealState(true);
            RefreshReplacementSlotHovers();
            return;
        }
        ConfirmSkillSelection(index, id, skill.SkillId.Trim(), character, target);
    }

    internal bool IsSelectingReplacementSlot => reward != null && !processing && pendingReplacementCard >= 0;

    internal static string GetReplacementActionLabel()
    {
        string translated = GameLocalization.Get("common.replace", string.Empty);
        if (!string.IsNullOrWhiteSpace(translated))
            return translated;

        string locale = LocalizationSettings.SelectedLocale?.Identifier.Code;
        if (locale == null)
            return "교체";
        if (locale.StartsWith("ko", StringComparison.OrdinalIgnoreCase))
            return "교체";
        if (locale.StartsWith("ja", StringComparison.OrdinalIgnoreCase))
            return "入れ替え";
        if (locale.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase) ||
            locale.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase))
            return "替換";
        if (locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            return "替换";
        if (locale.StartsWith("es", StringComparison.OrdinalIgnoreCase))
            return "Reemplazar";
        return "Replace";
    }

    internal void CollectGamepadReplacementTargets(List<GameObject> targets)
    {
        foreach (RewardSkillEquippedSlotClick slot in replacementSlotHandlers)
        {
            if (slot != null && slot.CanReplace && GamepadNavigationScope.IsUsable(slot.gameObject))
                targets.Add(slot.gameObject);
        }
    }

    internal bool CanShowReplacementHover(string characterId, int equippedIndex)
    {
        return IsSelectingReplacementSlot && equippedIndex >= 1 && equippedIndex <= 3 &&
            string.Equals(characterId, pendingReplacementCharacterId, StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshReplacementSlotHovers()
    {
        foreach (RewardSkillEquippedSlotClick handler in replacementSlotHandlers)
            if (handler != null) handler.RefreshHover();
    }

    internal void OnEquippedSlotClicked(string characterId, int equippedIndex)
    {
        if (processing || reward == null || pendingReplacementCard < 0 ||
            !string.Equals(characterId, pendingReplacementCharacterId, StringComparison.OrdinalIgnoreCase) ||
            equippedIndex < 1 || equippedIndex > 3) return;
        int cardIndex = pendingReplacementCard;
        SkillMasterData skill = offeredSkills[cardIndex];
        DataManager dm = DataManager.Instance;
        if (skill == null || dm?.CharacterRuntimeStore == null ||
            !dm.CharacterRuntimeStore.TryGet(characterId, out CharacterRuntimeData character) || character == null ||
            !BattleRewardEquipSelectionPolicy.CanEquipRewardSkill(skill, characterId)) return;
        SkillInventoryEquipService.EnsureEquippedSkillArray(character);
        if (character.EquippedSkillIds == null || equippedIndex >= character.EquippedSkillIds.Length) return;
        // Replacement is restricted to an existing equipped skill, not a passive slot.
        if (string.IsNullOrWhiteSpace(character.EquippedSkillIds[equippedIndex])) return;
        ConfirmSkillSelection(cardIndex, characterId, skill.SkillId.Trim(), character, equippedIndex);
    }

    private void ConfirmSkillSelection(int index, string id, string skillId, CharacterRuntimeData character, int target)
    {
        ClearSkillSlotPreviewVfx();
        HideEquippedSkillTooltipImmediately();
        LockSkipButtonForSelection();
        // Replacement mode already started the unselected-card dissolve.
        // Fade the selected card only after the player confirms the replacement slot.
        bool isReplacement = pendingReplacementCard == index;
        pendingReplacementCard = -1;
        pendingReplacementCharacterId = null;
        RefreshReplacementSlotHovers();
        processing = true;
        if (isReplacement)
            StartSelectedCardFade(index);
        else
            PlaySelectionCardEffects(index, true);
        bool orbStarted = PlaySkillEquipTransferOrb(index, id, target);
        EquipSelectedSkill(id, skillId, character, target, orbStarted);
    }

    // The transfer effect owns an independent Overlay Canvas and remains alive
    // after the reward panel closes. Screen coordinates are captured at equip time.
    private bool PlaySkillEquipTransferOrb(int selectedIndex, string characterId, int equippedSlot)
    {
        if (skillEquipOrbEffectPrefab == null || !skillEquipOrbEffectPrefab.HasMovingVfxPrefab ||
            selectedIndex < 0 || selectedIndex >= scaleCardRoots.Length)
            return false;

        Transform source = selectedCardVisualRoots[selectedIndex] != null
            ? selectedCardVisualRoots[selectedIndex] : scaleCardRoots[selectedIndex];
        RectTransform startRect = source as RectTransform;
        RectTransform destinationRect = FindEquippedSkillIconRect(characterId, equippedSlot);
        if (startRect == null || destinationRect == null)
        {
            Debug.LogWarning("[BattleRewardSkillPanelUI] Could not resolve the transfer orb's source card or destination slot.", this);
            return false;
        }

        Camera startCamera = ScreenSpaceTransferOrbEffect.ResolveUiCamera(startRect, Camera.main);
        Camera endCamera = ScreenSpaceTransferOrbEffect.ResolveUiCamera(destinationRect, Camera.main);
        Vector2 startScreen = ScreenSpaceTransferOrbEffect.GetRectScreenCenter(startRect, startCamera);
        Vector2 endScreen = ScreenSpaceTransferOrbEffect.GetRectScreenCenter(destinationRect, endCamera);

        ScreenSpaceTransferOrbEffect effect = Instantiate(skillEquipOrbEffectPrefab);
        effect.gameObject.SetActive(true);
        // Preserve the transfer VFX prefab's original particle colors regardless of skill rarity.
        orbTransferPending = true;
        effect.ReachedDestination += () =>
        {
            if (!orbTransferPending) return;
            orbTransferPending = false;
            if (this != null && reward != null && gameObject.activeInHierarchy)
            {
                // The equipped icon must appear on the exact frame the orb arrives.
                // Before this callback, Char_content still displays its previous state.
                BindPartyContent();
                PlayEquippedSkillVfx(characterId, equippedSlot);
            }
        };
        effect.PlayDetachedOriginalColors(startScreen, endScreen);
        return true;
    }

    private RectTransform FindEquippedSkillIconRect(string characterId, int equippedSlot)
    {
        if (string.IsNullOrWhiteSpace(characterId) || equippedSlot < 1 || equippedSlot > 3)
            return null;
        Transform content = charContent != null ? charContent : FindChild(transform, "Char_content");
        DataManager dm = DataManager.Instance;
        if (content == null || dm?.PartyRuntimeStore == null) return null;
        if (!string.Equals(GetDisplayPartyCharacterId(), characterId, StringComparison.OrdinalIgnoreCase))
            return null;
        Transform owner = GetDisplayCharacterCard(content);
        Transform slot = FindChild(owner, "Skill/Skill0" + equippedSlot);
        return (FindChild(slot, "Icon") ?? slot) as RectTransform;
    }

    private void PlaySelectionCardEffects(int selectedIndex, bool fadeSelectedCard)
    {
        clickedCardIndex = selectedIndex;
        // Remove all rarity indicators on the selection frame, including the selected card.
        // Keep the separate rarity-effect prefabs and their original behavior unchanged.
        for (int i = 0; i < activeRarityIndicators.Length; i++)
            ClearRarityIndicator(i);
        if (scaleCardRoots[selectedIndex] != null)
            scaleCardRoots[selectedIndex].localScale = baseCardScales[selectedIndex] * clickedScale;

        // Hide hover selection immediately: PointerExit may not occur when clicks lock the cards.
        for (int i = 0; i < scaleCardRoots.Length; i++)
        {
            cardHovered[i] = false;
            if (scaleCardRoots[i] != null)
            {
                RewardSkillCardHover hover = scaleCardRoots[i].GetComponent<RewardSkillCardHover>();
                if (hover != null) hover.ClearHover();
            }
        }

        // Keep all three SkillPanel roots active to avoid LayoutGroup repositioning.
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null) continue;
            // Lock every card as soon as a choice is made, including while
            // waiting for an occupied equipped slot to be replaced.
            buttons[i].interactable = false;
        }
        for (int i = 0; i < scaleCardRoots.Length; i++)
        {
            if (i == selectedIndex || scaleCardRoots[i] == null) continue;
            cardHovered[i] = false;
            SetCardAudioEnabled(scaleCardRoots[i], false);
        }
        if (selectedCardMoveCoroutine != null)
        {
            StopCoroutine(selectedCardMoveCoroutine);
            selectedCardMoveCoroutine = null;
        }
        // Both equip paths move the outer cards while the other choices dissolve.
        selectionUsedCenterMove = selectedIndex != 1 && selectedCardMoveDuration > 0f &&
            selectedCardVisualRoots[selectedIndex] != null && scaleCardRoots[1] != null;
        if (selectionUsedCenterMove)
            selectedCardMoveCoroutine = StartCoroutine(MoveSelectedCardToCenter(selectedIndex));
        StartExplanationFadeOut(selectedIndex);
        if (fadeSelectedCard)
            StartSelectedCardFade(selectedIndex);
        if (selectionDissolveCoroutine != null)
            StopCoroutine(selectionDissolveCoroutine);
        selectionDissolveCoroutine = StartCoroutine(FadeUnselectedCards(selectedIndex));
    }

    private void RestorePendingReplacementChoice()
    {
        ResetSelectedCardMovement();
        if (selectionDissolveCoroutine != null)
        {
            StopCoroutine(selectionDissolveCoroutine);
            selectionDissolveCoroutine = null;
        }
        pendingReplacementCard = -1;
        pendingReplacementCharacterId = null;
        clickedCardIndex = -1;
        for (int i = 0; i < scaleCardRoots.Length; i++)
        {
            Transform card = scaleCardRoots[i];
            if (card == null || offeredSkills[i] == null) continue;
            CardUIStencilDissolveMaskController mask = GetUnselectedDissolveMask(i);
            if (mask != null) mask.ResetDissolve();
            CanvasGroup group = selectedCardFadeGroups[i];
            if (group != null)
            {
                group.alpha = 1f;
                group.interactable = true;
                group.blocksRaycasts = true;
            }
            card.localScale = baseCardScales[i] * normalScale;
            cardHovered[i] = false;
            SetCardAudioEnabled(card, cardInteractionReady[i]);
            if (buttons[i] != null)
                buttons[i].interactable = cardInteractionReady[i] &&
                    !string.IsNullOrEmpty(characterIds[i]) &&
                    BattleRewardEquipSelectionPolicy.CanEquipRewardSkill(offeredSkills[i], characterIds[i]);
        }
        RefreshReplacementSlotHovers();
    }

    private IEnumerator MoveSelectedCardToCenter(int selectedIndex)
    {
        Transform visual = selectedCardVisualRoots[selectedIndex];
        Transform centerCard = scaleCardRoots[1];
        if (visual == null || centerCard == null || selectedIndex == 1)
        {
            selectedCardMoveCoroutine = null;
            yield break;
        }

        RectTransform centerRect = centerCard as RectTransform;
        RectTransform visualRect = visual as RectTransform;
        Vector3 startingWorldPosition = visual.position;
        float duration = Mathf.Max(0f, selectedCardMoveDuration);
        float elapsed = 0f;
        while (elapsed < duration && reward != null && visual != null && centerCard != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            // Convert both centers into world space; safe with CanvasScaler and
            // nested UI transforms. The original panel layout slots never move.
            Vector3 targetCenter = centerRect != null
                ? centerRect.TransformPoint(centerRect.rect.center) : centerCard.position;
            Vector3 visualCenterOffset = visualRect != null
                ? visual.TransformPoint(visualRect.rect.center) - visual.position : Vector3.zero;
            Vector3 destination = targetCenter - visualCenterOffset;
            visual.position = Vector3.Lerp(startingWorldPosition, destination, t);
            yield return null;
        }
        if (reward != null && visual != null && centerCard != null)
        {
            Vector3 center = centerRect != null
                ? centerRect.TransformPoint(centerRect.rect.center) : centerCard.position;
            Vector3 offset = visualRect != null
                ? visual.TransformPoint(visualRect.rect.center) - visual.position : Vector3.zero;
            visual.position = center - offset;
        }
        selectedCardMoveCoroutine = null;
    }

    private void ResetSelectedCardMovement()
    {
        if (cardIntroRoutine != null)
        {
            StopCoroutine(cardIntroRoutine);
            cardIntroRoutine = null;
        }
        ClearCardIntroVfx();
        ReleaseAllUnselectedMaskDissolves();
        selectionUsedCenterMove = false;
        if (selectedCardMoveCoroutine != null)
        {
            StopCoroutine(selectedCardMoveCoroutine);
            selectedCardMoveCoroutine = null;
        }
        for (int i = 0; i < selectedCardVisualRoots.Length; i++)
        {
            if (selectedCardVisualRoots[i] != null)
            {
                selectedCardVisualRoots[i].localPosition = selectedCardVisualBasePositions[i];
                selectedCardVisualRoots[i].localScale = selectedCardVisualBaseScales[i];
                if (selectedCardVisualRoots[i] is RectTransform maskRect)
                    maskRect.sizeDelta = selectedCardMaskBaseSizeDeltas[i];
            }
        }
    }

    private void StartSelectedCardFade(int index)
    {
        if (selectedCardFadeCoroutine != null)
        {
            StopCoroutine(selectedCardFadeCoroutine);
            selectedCardFadeCoroutine = null;
        }
        selectedCardFadeCoroutine = StartCoroutine(FadeSelectedCard(index));
    }

    private IEnumerator FadeSelectedCard(int index)
    {
        // Let the selected card complete its travel to SkillPanel2 first.
        while (selectedCardMoveCoroutine != null && reward != null)
            yield return null;

        CanvasGroup group = selectedCardFadeGroups[index];
        Transform visual = selectedCardVisualRoots[index];
        if (group == null)
        {
            selectedCardFadeCoroutine = null;
            yield break;
        }

        // 고른 카드: Mask의 스케일을 줄이면서(내용이 통째로 작아짐) 알파를 0으로 만듭니다.
        RectTransform maskRect = visual as RectTransform;
        Vector3 baseVisualScale = visual != null ? visual.localScale : Vector3.one;
        float endRatio = Mathf.Clamp01(selectedCardEquipEndScale);
        // Keep the geometric center fixed even when the RectTransform pivot is not 0.5.
        Vector3 fixedCenter = maskRect != null
            ? maskRect.TransformPoint(maskRect.rect.center) : Vector3.zero;
        group.alpha = 1f;
        // 스케일은 알파와 같은 시간(selectedCardFadeDuration) 동안 줄어듭니다.
        float fadeDuration = Mathf.Max(0f, selectedCardFadeDuration);
        float shrinkDuration = fadeDuration;
        float totalDuration = Mathf.Max(shrinkDuration, fadeDuration);
        float elapsed = 0f;
        while (elapsed < totalDuration && reward != null)
        {
            elapsed += Time.deltaTime;
            if (visual != null)
            {
                float t = shrinkDuration <= 0f ? 1f : Mathf.Clamp01(elapsed / shrinkDuration);
                t = t * t * (3f - 2f * t);
                visual.localScale = Vector3.LerpUnclamped(baseVisualScale, baseVisualScale * endRatio, t);
                // 피벗이 가운데가 아니어도 카드 가운데를 기준으로 작아지게 위치를 보정합니다.
                if (maskRect != null)
                    maskRect.position += fixedCenter - maskRect.TransformPoint(maskRect.rect.center);
            }
            group.alpha = fadeDuration <= 0f ? 0f : 1f - Mathf.Clamp01(elapsed / fadeDuration);
            yield return null;
        }
        if (reward != null)
        {
            if (visual != null)
            {
                visual.localScale = baseVisualScale * endRatio;
                if (maskRect != null)
                    maskRect.position += fixedCenter - maskRect.TransformPoint(maskRect.rect.center);
            }
            group.alpha = 0f;
        }
        selectedCardFadeCoroutine = null;
    }

    private void StopSelectedCardFade()
    {
        if (selectedCardFadeCoroutine != null)
        {
            StopCoroutine(selectedCardFadeCoroutine);
            selectedCardFadeCoroutine = null;
        }
        for (int i = 0; i < selectedCardFadeGroups.Length; i++)
        {
            if (selectedCardFadeGroups[i] != null) selectedCardFadeGroups[i].alpha = 1f;
            selectedCardFadeGroups[i] = null;
        }
    }

    private static CardUIStencilDissolveMaskController FindSelectionDissolveMask(Transform card)
    {
        if (card == null) return null;
        Transform mask = card.Find("Mask");
        if (mask != null)
        {
            CardUIStencilDissolveMaskController direct = mask.GetComponent<CardUIStencilDissolveMaskController>();
            if (direct != null) return direct;
        }
        return card.GetComponentInChildren<CardUIStencilDissolveMaskController>(true);
    }

    // Rebind each unselected card's own Mask each time a choice is made.
    // Never touch the selected Mask; it must remain visible until the slot is replaced.
    private CardUIStencilDissolveMaskController GetUnselectedDissolveMask(int index)
    {
        if (index < 0 || index >= scaleCardRoots.Length) return null;
        Transform card = scaleCardRoots[index];
        if (card == null) return null;
        Transform maskRoot = card.Find("Mask");
        CardUIStencilDissolveMaskController controller = maskRoot != null
            ? maskRoot.GetComponent<CardUIStencilDissolveMaskController>() : null;
        if (controller == null)
            controller = FindSelectionDissolveMask(card);
        selectionDissolveMasks[index] = controller;
        if (controller == null && maskRoot != null)
            Debug.LogWarning($"[BattleRewardSkillPanelUI] Missing CardUIStencilDissolveMaskController on {card.name}/Mask.", card);
        return controller;
    }

    // Fade only unselected cards. Keep their root objects active so layout positions do not change.
    // The original stencil dissolve routine is retained separately for compatibility.
    // 고르지 않은 카드: Mask Image에 디졸브 머티리얼(CardImage_Dissolve) 인스턴스를 씌워 _DissolveAmount를 0 → 1로 올립니다.
    // UNITY_UI_ALPHACLIP을 켜서 디졸브된 픽셀에는 Mask 스텐실이 쓰이지 않으므로, 하위 오브젝트도 함께 사라집니다.
    // 머티리얼을 쓸 수 없는 카드만 기존처럼 알파로 사라집니다.
    private IEnumerator FadeUnselectedCards(int selectedIndex)
    {
        CanvasGroup[] alphaTargets = new CanvasGroup[selectedCardFadeGroups.Length];
        bool[] dissolving = new bool[selectedCardFadeGroups.Length];
        for (int i = 0; i < alphaTargets.Length; i++)
        {
            if (i == selectedIndex || scaleCardRoots[i] == null ||
                !scaleCardRoots[i].gameObject.activeInHierarchy)
                continue;

            CanvasGroup group = selectedCardFadeGroups[i];
            if (group != null)
            {
                group.alpha = 1f;
                group.interactable = false;
                group.blocksRaycasts = false;
            }
            ClearRarityVfx(i);

            dissolving[i] = BeginUnselectedMaskDissolve(i);
            if (!dissolving[i]) alphaTargets[i] = group;
        }

        float duration = Mathf.Max(0f, unselectedCardDissolveDuration);
        float elapsed = 0f;
        while (elapsed < duration && reward != null)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            for (int i = 0; i < alphaTargets.Length; i++)
            {
                if (dissolving[i]) SetUnselectedMaskDissolve(i, progress);
                else if (alphaTargets[i] != null) alphaTargets[i].alpha = 1f - progress;
            }
            yield return null;
        }

        if (reward == null) yield break;
        for (int i = 0; i < alphaTargets.Length; i++)
        {
            if (dissolving[i]) SetUnselectedMaskDissolve(i, 1f);
            else if (alphaTargets[i] != null) alphaTargets[i].alpha = 0f;
        }
        selectionDissolveCoroutine = null;
    }

    private bool BeginUnselectedMaskDissolve(int index)
    {
        ReleaseUnselectedMaskDissolve(index);
        Transform maskRoot = selectedCardVisualRoots[index];
        Image maskImage = maskRoot != null ? maskRoot.GetComponent<Image>() : null;
        Material source = unselectedCardDissolveMaterial != null ? unselectedCardDissolveMaterial : originalCardMaterials[index];
        if (source == null || !source.HasProperty(DissolveAmountId))
            return false;
        // 새 구조의 Visual 묶음에는 Mask가 없으므로, 선택 순간에만 Mask와 투명 마스크 이미지를 붙여 하위 전체를 함께 디졸브합니다.
        if (maskImage == null && maskRoot != null && maskRoot.name == CardVisualRootName)
            maskImage = CreateRuntimeDissolveMask(index, maskRoot);
        if (maskImage == null)
            return false;

        // 기존 Mask 디졸브 컨트롤러가 매 프레임 값을 덮어쓰지 않도록 잠시 끕니다.
        CardUIStencilDissolveMaskController controller = maskImage.GetComponent<CardUIStencilDissolveMaskController>();
        if (controller != null && controller.enabled)
        {
            controller.enabled = false;
            unselectedMaskControllers[index] = controller;
        }

        Material instance = new Material(source)
        {
            name = source.name + " (Unselected Mask " + (index + 1) + ")",
            hideFlags = HideFlags.DontSave
        };
        instance.EnableKeyword("UNITY_UI_ALPHACLIP");
        instance.SetFloat(DissolveAmountId, 0f);
        if (instance.HasProperty(DissolveEdgeColorId) && offeredSkills[index] != null)
            instance.SetColor(DissolveEdgeColorId, RarityColor(offeredSkills[index].Rarity));

        unselectedMaskOriginalMaterials[index] = maskImage.material;
        unselectedMaskImages[index] = maskImage;
        unselectedMaskMaterials[index] = instance;
        maskImage.material = instance;
        maskImage.SetMaterialDirty();
        return true;
    }

    // Mask는 스텐실용 머티리얼(materialForRendering)을 따로 만들기 때문에 그쪽에도 값을 넣습니다.
    private void SetUnselectedMaskDissolve(int index, float amount)
    {
        Material instance = unselectedMaskMaterials[index];
        Image maskImage = unselectedMaskImages[index];
        if (instance == null || maskImage == null) return;
        instance.SetFloat(DissolveAmountId, amount);
        Material rendered = maskImage.materialForRendering;
        if (rendered != null && rendered != instance && rendered.HasProperty(DissolveAmountId))
            rendered.SetFloat(DissolveAmountId, amount);
    }

    private void ReleaseUnselectedMaskDissolve(int index)
    {
        Image maskImage = unselectedMaskImages[index];
        Material instance = unselectedMaskMaterials[index];
        if (maskImage != null && instance != null && maskImage.material == instance)
        {
            maskImage.material = unselectedMaskOriginalMaterials[index];
            maskImage.SetMaterialDirty();
        }
        if (instance != null) Destroy(instance);
        if (unselectedMaskControllers[index] != null) unselectedMaskControllers[index].enabled = true;
        unselectedMaskMaterials[index] = null;
        unselectedMaskImages[index] = null;
        unselectedMaskOriginalMaterials[index] = null;
        unselectedMaskControllers[index] = null;
        if (runtimeDissolveMasks[index] != null) Destroy(runtimeDissolveMasks[index]);
        if (runtimeDissolvePaddings[index] != null) Destroy(runtimeDissolvePaddings[index]);
        if (runtimeDissolveMaskImages[index] != null) Destroy(runtimeDissolveMaskImages[index]);
        runtimeDissolveMasks[index] = null;
        runtimeDissolvePaddings[index] = null;
        runtimeDissolveMaskImages[index] = null;
    }

    // Visual 묶음에 Mask + 투명 마스크 이미지를 붙입니다. 마스크 이미지가 그려지는 범위는
    // 하위 오브젝트 전체 + 여유분까지 넓혀, 카드 밖으로 나간 유리·파티클도 잘리지 않고 함께 디졸브되게 합니다.
    private Image CreateRuntimeDissolveMask(int index, Transform visual)
    {
        Image image = visual.gameObject.AddComponent<Image>();
        if (image == null) return null;
        image.color = Color.white;
        image.raycastTarget = false;
        UIMeshPadding padding = visual.gameObject.AddComponent<UIMeshPadding>();
        if (padding != null) padding.FitToChildren(unselectedDissolveMaskPadding);
        UnityEngine.UI.Mask mask = visual.gameObject.AddComponent<UnityEngine.UI.Mask>();
        if (mask != null) mask.showMaskGraphic = false;
        runtimeDissolveMaskImages[index] = image;
        runtimeDissolvePaddings[index] = padding;
        runtimeDissolveMasks[index] = mask;
        return image;
    }

    private void ReleaseAllUnselectedMaskDissolves()
    {
        for (int i = 0; i < unselectedMaskMaterials.Length; i++)
            ReleaseUnselectedMaskDissolve(i);
    }

    private IEnumerator DissolveUnselectedCards(int selectedIndex)
    {
        // Only the two unselected Mask controllers dissolve. Never animate their alpha.
        // The Mask Image must use Dustium/UI/Card Stencil Dissolve Mask.
        // Its material uses procedural noise by default, so no texture is required.
        CardUIStencilDissolveMaskController[] targets = new CardUIStencilDissolveMaskController[3];
        for (int i = 0; i < targets.Length; i++)
        {
            if (i == selectedIndex || scaleCardRoots[i] == null ||
                !scaleCardRoots[i].gameObject.activeInHierarchy) continue;

            targets[i] = GetUnselectedDissolveMask(i);
            if (targets[i] != null)
            {
                targets[i].enabled = true;
                targets[i].ResetDissolve();
            }

            // Do not fade or disable the Mask root: that would bypass the dissolve
            // and would move remaining panels if a LayoutGroup is in use.
            CanvasGroup maskGroup = selectedCardFadeGroups[i];
            if (maskGroup != null)
            {
                maskGroup.alpha = 1f;
                maskGroup.interactable = false;
                maskGroup.blocksRaycasts = false;
            }
            ClearRarityVfx(i);
        }

        float duration = Mathf.Max(0f, unselectedCardDissolveDuration);
        float elapsed = 0f;
        while (elapsed < duration && reward != null)
        {
            elapsed += Time.deltaTime;
            float amount = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
            for (int i = 0; i < targets.Length; i++)
                if (i != selectedIndex && targets[i] != null)
                    targets[i].SetDissolveAmount(amount);
            yield return null;
        }

        if (reward == null) yield break;
        for (int i = 0; i < targets.Length; i++)
            if (i != selectedIndex && targets[i] != null)
                targets[i].SetDissolveAmount(1f);
        selectionDissolveCoroutine = null;
    }

    private void EquipSelectedSkill(string characterId, string skillId,
        CharacterRuntimeData character, int targetSlot, bool orbStarted)
    {
        if (reward == null || !gameObject.activeInHierarchy) return;
        var dm = DataManager.Instance;
        if (dm == null || character == null) return;
        character.EquippedSkillIds[targetSlot] = skillId;
        dm.CharacterRuntimeStore.AddOrUpdate(character);
        BattleRuntimeData runtime = dm.BattleRuntimeStore.GetOrCreate();
        runtime.AcquiredSkillIds ??= new List<string>();
        if (!runtime.AcquiredSkillIds.Contains(skillId)) runtime.AcquiredSkillIds.Add(skillId);
        dm.BattleRuntimeStore.Set(runtime);
        RecordDiscoveryService.RegisterSkill(dm, skillId);
        // Keep the current slot image (or empty slot) visible during orb travel.
        // Updating Char_content here would reveal the new equipped skill too early.
        // Without an orb, equip and show the icon immediately as before.
        if (!orbStarted)
        {
            BindPartyContent();
            PlayEquippedSkillVfx(characterId, targetSlot);
        }
        equipCloseCoroutine = StartCoroutine(CloseAfterEquippedPreview(characterId, targetSlot));
    }

    private void PlayEquippedSkillVfx(string characterId, int equippedIndex)
    {
        ClearEquippedSkillVfx();
        RectTransform icon = FindEquippedSkillIconRect(characterId, equippedIndex);
        if (icon == null) return;
        Canvas.ForceUpdateCanvases();
        Vector3 center = icon.TransformPoint(icon.rect.center);
        if (icon.name == "Icon" && equippedIconScaleDuration > 0f)
        {
            animatedSkillIcon = icon;
            originalSkillIconScale = icon.localScale;
            icon.localScale = originalSkillIconScale * equippedIconStartScale;
        }
        if (equippedSkillVfxPrefab == null) return;
        // Keep the effect outside the slot mask and independent of the icon scale.
        activeEquippedSkillVfx = Instantiate(equippedSkillVfxPrefab, transform, false);
        activeEquippedSkillVfx.name = equippedSkillVfxPrefab.name + "_EquipVFX";
        activeEquippedSkillVfx.transform.position = center + icon.TransformVector(equippedSkillVfxOffset);
        activeEquippedSkillVfx.transform.localRotation = Quaternion.identity;
        activeEquippedSkillVfx.transform.localScale = equippedSkillVfxScale;
        activeEquippedSkillVfx.SetActive(true);
    }

    private void ClearEquippedSkillVfx()
    {
        if (animatedSkillIcon != null) animatedSkillIcon.localScale = originalSkillIconScale;
        animatedSkillIcon = null;
        if (activeEquippedSkillVfx == null) return;
        activeEquippedSkillVfx.SetActive(false);
        Destroy(activeEquippedSkillVfx);
        activeEquippedSkillVfx = null;
    }

    private IEnumerator CloseAfterEquippedPreview(string characterId, int targetSlot)
    {
        // Keep the panel open until the orb reaches the equipped slot.
        // A safety timeout avoids locking the reward panel if the effect is interrupted.
        float orbWait = 0f;
        while (orbTransferPending && orbWait < 10f)
        {
            orbWait += Time.unscaledDeltaTime;
            yield return null;
        }
        if (orbTransferPending)
        {
            // Safety fallback: if the orb is interrupted, do not leave the
            // newly equipped icon hidden indefinitely.
            orbTransferPending = false;
            if (reward == null) yield break;
            BindPartyContent();
            PlayEquippedSkillVfx(characterId, targetSlot);
        }
        // Wait until the selected-card fade, other-card dissolves, and equipped preview finish.
        float previewDelay = Mathf.Max(0f, equipCloseDelay, unselectedCardDissolveDuration,
            (selectionUsedCenterMove ? selectedCardMoveDuration : 0f) +
            Mathf.Max(selectedCardFadeDuration, selectedCardEquipShrinkDuration));
        float elapsedPreview = 0f;
        while (animatedSkillIcon != null && elapsedPreview < equippedIconScaleDuration)
        {
            yield return null;
            elapsedPreview += Time.unscaledDeltaTime;
            if (animatedSkillIcon == null) break;
            float t = Mathf.SmoothStep(0f, 1f, elapsedPreview / equippedIconScaleDuration);
            animatedSkillIcon.localScale = originalSkillIconScale * Mathf.Lerp(equippedIconStartScale, 1f, t);
        }
        if (animatedSkillIcon != null) animatedSkillIcon.localScale = originalSkillIconScale;
        animatedSkillIcon = null;
        if (previewDelay > elapsedPreview)
            yield return new WaitForSecondsRealtime(previewDelay - elapsedPreview);

        // The preview already covered the card animation delay. Skip retains its original delay.
        if (TryCloseWithEyeBlink(Finish, Mathf.Max(0f, eyeBlinkCloseDelay - previewDelay)))
        {
            equipCloseCoroutine = null;
            yield break;
        }
        CanvasGroup group = GetSkillPanelCloseCanvasGroup();
        float duration = Mathf.Max(0f, skillPanelCloseFadeDuration);
        if (group != null && duration > 0f)
        {
            float startAlpha = group.alpha;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                group.alpha = Mathf.Lerp(startAlpha, 0f, Mathf.Clamp01(elapsed / duration));
                SetCloseBlurAlpha(group.alpha);
                yield return null;
            }
            group.alpha = 0f;
            SetCloseBlurAlpha(0f);
        }
        equipCloseCoroutine = null;
        Finish();
    }

    private UIBlurBackground closeBlurBackground;

    // 닫기 페이드에 맞춰 블러 배경(SharedBlurCanvas)도 함께 투명하게 만듭니다.
    // 블러는 패널 밖의 별도 캔버스에서 그려져서 패널 CanvasGroup 페이드가 적용되지 않기 때문입니다.
    private void SetCloseBlurAlpha(float alpha)
    {
        if (!UIBlurBackgroundManager.HasInstance) return;
        if (closeBlurBackground == null) closeBlurBackground = GetComponentInChildren<UIBlurBackground>(true);
        if (closeBlurBackground != null)
            UIBlurBackgroundManager.Instance.SetPresentationAlpha(closeBlurBackground, alpha);
    }

    private CanvasGroup GetSkillPanelCloseCanvasGroup()
    {
        if (skillPanelCloseCanvasGroup == null)
        {
            skillPanelCloseCanvasGroup = GetComponent<CanvasGroup>();
            if (skillPanelCloseCanvasGroup == null)
                skillPanelCloseCanvasGroup = gameObject.AddComponent<CanvasGroup>();
        }
        return skillPanelCloseCanvasGroup;
    }

    private void ResetSkillPanelCloseFade()
    {
        CanvasGroup group = GetSkillPanelCloseCanvasGroup();
        if (group != null)
        {
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
        }
        SetCloseBlurAlpha(1f);
        SetSkipRevealState(false);
    }

    // Skip the offered memory without equipping or registering it. Finish invokes
    // the reward completion callback so the existing reward flow can continue.
    public void DiscardReward()
    {
        if (tutorial03RewardDialoguePending || reward == null || processing || !skipRevealComplete || !gameObject.activeInHierarchy) return;
        PlaySkipClickSfx();
        HideOfferedSkillEffectTooltip();
        HideEquippedSkillTooltipImmediately();
        processing = true;
        SelectionConfirmed?.Invoke(this);
        ClearSkillSlotPreviewVfx();
        SetSkipRevealState(false);
        if (TryCloseWithEyeBlink(Finish))
            return;
        StartCoroutine(CloseAfterSkippedReward());
    }

    private void PlaySkipClickSfx()
    {
        if (!string.IsNullOrWhiteSpace(skipClickSfxId))
            AudioManager.Instance?.PlaySfx(skipClickSfxId);
    }

    private IEnumerator CloseAfterSkippedReward()
    {
        // Use the same close-fade duration as the equip completion flow.
        CanvasGroup group = GetSkillPanelCloseCanvasGroup();
        float duration = Mathf.Max(0f, skillPanelCloseFadeDuration);
        if (group != null)
        {
            group.interactable = false;
            group.blocksRaycasts = false;
            float startAlpha = group.alpha;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                group.alpha = Mathf.Lerp(startAlpha, 0f, Mathf.Clamp01(elapsed / duration));
                SetCloseBlurAlpha(group.alpha);
                yield return null;
            }
            group.alpha = 0f;
            SetCloseBlurAlpha(0f);
        }
        Finish();
    }

    private void CancelReplacementSelection()
    {
        pendingReplacementCard = -1;
        pendingReplacementCharacterId = null;
        foreach (RewardSkillEquippedSlotClick handler in replacementSlotHandlers)
            if (handler != null) handler.Configure(null, null, -1, false);
        replacementSlotHandlers.Clear();
    }

    private void Finish()
    {
        StopExplanationFade();
        ClearSkillSlotPreviewVfx();
        orbTransferPending = false;
        CancelReplacementSelection();
        ResetSelectedCardMovement();
        ResetSkillPanelCloseFade();
        StopSelectedCardFade();
        if (selectionDissolveCoroutine != null)
        {
            StopCoroutine(selectionDissolveCoroutine);
            selectionDissolveCoroutine = null;
        }
        for (int i = 0; i < selectionDissolveMasks.Length; i++)
        {
            if (selectionDissolveMasks[i] != null) selectionDissolveMasks[i].ResetDissolve();
            // These were blocked while the losing cards dissolved. Restore for
            // the next reward; otherwise only the previously chosen card works.
            CanvasGroup group = selectedCardFadeGroups[i];
            if (group != null)
            {
                group.alpha = 1f;
                group.interactable = true;
                group.blocksRaycasts = true;
            }
        }
        ClearEquippedSkillVfx();
        ResetAllCardScales();
        for (int i = 0; i < activeRarityVfx.Length; i++)
        {
            ClearRarityVfx(i);
            RestoreCardRarityImageColor(i);
            ReleaseCardDissolve(i);
            StopSkillReveal(i);
        }
        Action callback = completed;
        isRestMeditationReward = false;
        reward = null;
        completed = null;
        gameObject.SetActive(false);
        processing = false;
        callback?.Invoke();
    }

    public bool IsCardInteractionReady(int index)
    {
        return index >= 0 && index < cardInteractionReady.Length &&
               reward != null && !processing && clickedCardIndex < 0 && pendingReplacementCard < 0 && cardInteractionReady[index];
    }

    private static void SetCardAudioEnabled(Transform card, bool allow)
    {
        if (card == null) return;
        foreach (DBAudioSource audio in card.GetComponentsInChildren<DBAudioSource>(true))
            audio.SetInteractionEnabled(allow);
    }

    private IEnumerator UnlockAfterConfiguredTime(int index)
    {
        float delay = GetCardDissolveStartDelay(index) + Mathf.Max(0f, dissolveDuration);
        if (delay > 0f) yield return new WaitForSeconds(delay);
        cardDissolveCoroutines[index] = null;
        UnlockCardInteraction(index);
    }

    private void UnlockCardInteraction(int index)
    {
        if (index < 0 || index >= cardInteractionReady.Length || reward == null || processing) return;
        Transform card = scaleCardRoots[index];
        if (card == null || !card.gameObject.activeInHierarchy) return;
        cardInteractionReady[index] = true;
        RefreshSkipRevealState();
        SetCardAudioEnabled(card, Time.timeScale > 0.0001f);
        if (buttons[index] != null)
            buttons[index].interactable = !string.IsNullOrEmpty(characterIds[index]) &&
                offeredSkills[index] != null &&
                BattleRewardEquipSelectionPolicy.CanEquipRewardSkill(offeredSkills[index], characterIds[index]) &&
                true;

        // The pointer may have entered while the card was still locked by the
        // reveal animation. In that case Unity will not send another Enter event.
        // Refresh the hover immediately after unlocking without requiring an exit/re-enter.
        if (buttons[index] != null && buttons[index].interactable)
        {
            RewardSkillCardHover hover = card.GetComponent<RewardSkillCardHover>();
            if (hover != null) hover.RefreshPointerAfterUnlock();
        }
    }

    private void PrepareCardDissolve(int index, Transform card, SkillRarity rarity)
    {
        Image target = GetImage(card, "Card/Cardimage");
        if (target == null || target.material == null) return;
        Material source = target.material;
        if (!source.HasProperty(DissolveAmountId))
        {
            Debug.LogWarning($"[BattleRewardSkillPanelUI] Character/Icon material has no _DissolveAmount: {card.name}", target);
            return;
        }
        originalCardMaterials[index] = source;
        Material instance = new Material(source);
        instance.name = source.name + " (Reward Card " + (index + 1) + ")";
        instance.SetFloat(DissolveAmountId, 0f);
        if (instance.HasProperty(DissolveEdgeColorId))
            instance.SetColor(DissolveEdgeColorId, RarityColor(rarity));
        cardDissolveMaterials[index] = instance;
        cardDissolveImages[index] = target;
        target.material = instance;
        target.SetMaterialDirty();
        SetCardDissolveAmount(index, 0f);
    }

    // Unity UI Mask creates a separate stencil material for child graphics.
    // Update that rendered material as well as the Image's own material.
    private void SetCardDissolveAmount(int index, float amount)
    {
        if (index < 0 || index >= cardDissolveMaterials.Length) return;
        Material instance = cardDissolveMaterials[index];
        if (instance == null) return;

        amount = Mathf.Clamp01(amount);
        instance.SetFloat(DissolveAmountId, amount);

        Image image = cardDissolveImages[index];
        if (image == null || !image.isActiveAndEnabled) return;

        // materialForRendering contains the stencil variant generated by Mask.
        Material rendered = image.materialForRendering;
        if (rendered != null && rendered != instance && rendered.HasProperty(DissolveAmountId))
            rendered.SetFloat(DissolveAmountId, amount);
    }

    private IEnumerator AnimateCardDissolve(int index, float startDelay)
    {
        if (cardDissolveMaterials[index] == null) yield break;
        SetCardDissolveAmount(index, 0f);
        if (startDelay > 0f)
            yield return new WaitForSeconds(startDelay);
        float duration = Mathf.Max(0f, dissolveDuration);
        if (duration > 0f)
        {
            float elapsed = 0f;
            while (elapsed < duration && cardDissolveMaterials[index] != null)
            {
                elapsed += Time.deltaTime;
                SetCardDissolveAmount(index, elapsed / duration);
                yield return null;
            }
        }
        SetCardDissolveAmount(index, 1f);
        cardDissolveCoroutines[index] = null;
        UnlockCardInteraction(index);
    }

    private void ReleaseCardDissolve(int index)
    {
        ReleaseCardBack(index);
        if (cardDissolveCoroutines[index] != null)
        {
            StopCoroutine(cardDissolveCoroutines[index]);
            cardDissolveCoroutines[index] = null;
        }
        if (cardDissolveImages[index] != null && cardDissolveMaterials[index] != null &&
            cardDissolveImages[index].material == cardDissolveMaterials[index])
        {
            cardDissolveImages[index].material = originalCardMaterials[index];
            cardDissolveImages[index].SetMaterialDirty();
        }
        if (cardDissolveMaterials[index] != null)
            Destroy(cardDissolveMaterials[index]);
        cardDissolveMaterials[index] = null;
        cardDissolveImages[index] = null;
        originalCardMaterials[index] = null;
    }

    private void OnDestroy()
    {
        ClearSkillSlotPreviewVfx();
        StopSelectedCardFade();
        ResetSelectedCardMovement();
        ClearEquippedSkillVfx();
        ResetAllCardScales();
        for (int i = 0; i < cardDissolveMaterials.Length; i++)
        {
            ClearRarityVfx(i);
            RestoreCardRarityImageColor(i);
            ReleaseCardDissolve(i);
            StopSkillReveal(i);
        }
    }

    private void ClearCard(Transform card)
    {
        if (card == null) return;
        RestoreCardRarityImageColor(card);
        BindCardTitle(card, null);
        SetText(card, "Detail", string.Empty);
        SetText(card, "Resources/Value", string.Empty);
        SetSprite(GetImage(card, "Icon/Icon"), null);
        SetSprite(GetImage(card, "Range"), null);
        SetSprite(GetImage(card, "Resources/Icon"), null);
        SetSprite(GetImage(card, "Card/Cardimage"), null);
        UpdateEntrySlotBacks(card, 0);
    }

    // Toggle only Back objects. Keep Entry and Line objects as configured in the prefab.
    private static void UpdateEntrySlotBacks(Transform card, int entryCount)
    {
        Transform entryRoot = FindChild(card, "Entry_Slot");
        if (entryRoot == null) return;

        int used = Mathf.Clamp(entryCount, 0, 3);
        for (int i = 0; i < 3; i++)
        {
            Transform entry = entryRoot.Find("Entry" + (i + 1).ToString("00"));
            Transform back = entry != null ? entry.Find("Back") : null;
            if (back != null) back.gameObject.SetActive(i < used);
        }
    }

    // Each SkillPanel has an independently assigned Image and uses its own memory rarity.
    private void ApplyCardRarityImageColor(int index, SkillRarity rarity)
    {
        SkillCardReferences reference = SkillRef(index);
        Image image = reference != null ? reference.rarityColorImage : null;
        if (image == null) return;

        if (!originalRarityImageColors.TryGetValue(image, out Color original))
        {
            original = image.color;
            originalRarityImageColors[image] = original;
        }

        if (!RecordPanelUI.TryGetCachedRarityDisplayColor(SkillRarityUtility.GetCanonicalName(rarity), out Color tint))
            tint = rarity == SkillRarity.Exclusive ? exclusiveTooltipLineColor : RarityColor(rarity);
        image.color = new Color(tint.r, tint.g, tint.b, original.a);
    }

    private void RestoreCardRarityImageColor(int index)
    {
        SkillCardReferences reference = SkillRef(index);
        Image image = reference != null ? reference.rarityColorImage : null;
        if (image != null && originalRarityImageColors.TryGetValue(image, out Color original))
            image.color = original;
    }

    private void RestoreCardRarityImageColor(Transform card)
    {
        if (card == null) return;
        for (int i = 0; i < 3; i++)
        {
            SkillCardReferences reference = SkillRef(i);
            if (reference == null || reference.root != card || reference.rarityColorImage == null)
                continue;
            Image image = reference.rarityColorImage;
            if (originalRarityImageColors.TryGetValue(image, out Color original))
                image.color = original;
        }
    }

    private void BindCard(int index, Transform card, string characterId, SkillMasterData skill, BattleRewardData data)
    {
        ApplyCardRarityImageColor(index, skill.Rarity);
        Image line = GetImage(card, "Background/Line2");
        if (line != null) line.color = RarityColor(skill.Rarity);
        Image portrait = GetImage(card, "Card/Cardimage");
        Sprite side = null;
        if (!string.IsNullOrWhiteSpace(characterId))
        {
            var iconDatabase = DataManager.Instance.CharacterIconDatabase;
            if (iconDatabase != null)
            {
                iconDatabase.TryGetCardImage(characterId, out side);
                if (side == null)
                    iconDatabase.TryGetSideImage(characterId, out side);
            }
        }
        SetSprite(portrait, side);
        Sprite icon = null;
        if (DataManager.Instance.SkillIconDatabase != null)
            DataManager.Instance.SkillIconDatabase.TryGetIcon(skill.SkillId, out icon);
        if (icon == null) icon = skill.Icon;
        SetSprite(GetImage(card, "Icon/Icon"), icon);
        BindCardTitle(card, skill);
        SetDetailText(card, skill);
        UpdateEntrySlotBacks(card, skill.Entry);
        Image range = GetImage(card, "Range") ?? GetImage(card, "Range/Icon");
        Sprite rangeIcon = null;
        if (!string.IsNullOrWhiteSpace(skill.RangeId) && DataManager.Instance.SkillRangeIconDatabase != null)
            DataManager.Instance.SkillRangeIconDatabase.TryGetIcon(skill.RangeId.Trim(), out rangeIcon);
        SetSprite(range, rangeIcon);
        Image cost = GetImage(card, "Resources/Icon");
        TMP_Text value = GetText(card, "Resources/Value");
        Color color = skill.ReferenceResource == ReferenceResource.HP ? hpColor :
            skill.ReferenceResource == ReferenceResource.UniqueResource ? karmaColor : mpColor;
        Sprite resource = skill.ReferenceResource == ReferenceResource.HP ? hpIcon :
            skill.ReferenceResource == ReferenceResource.UniqueResource ? karmaIcon : mpIcon;
        if (resource == null)
        {
            BattleCharacterPanelUI hud = UnityEngine.Object.FindFirstObjectByType<BattleCharacterPanelUI>(FindObjectsInactive.Include);
            if (hud != null) resource = hud.GetResourceIcon(skill.ReferenceResource);
        }
        SetSprite(cost, resource);
        if (cost != null) cost.color = color;
        if (value != null) SetDynamicText(value, GetResourceCostDisplayText(skill));
    }

    public static string GetResourceCostDisplayText(SkillMasterData skill)
    {
        return SkillDescriptionFormatter.GetResourceCostDisplayText(skill);
    }

    private static RectTransform FindCardType(Transform card) =>
        (FindChild(card, "Skill/Type") ?? FindChild(card, "Type")) as RectTransform;

    private void BindCardTitle(Transform card, SkillMasterData skill)
    {
        TMP_Text name = GetText(card, "Name");
        RectTransform badge = FindCardType(card);
        TMP_Text badgeText = GetText(card, "Type/Type_text");
        bool showBadge = skill?.IsFastSkill == 1 && name != null && badge != null && badgeText != null;
        if (badge != null)
            badge.gameObject.SetActive(showBadge);

        if (name == null)
            return;

        if (!cardTitleLayouts.TryGetValue(name, out var layout))
        {
            layout = (name.margin, name.overflowMode, name.rectTransform.anchoredPosition.x);
            cardTitleLayouts.Add(name, layout);
        }

        Vector2 anchor = name.rectTransform.anchoredPosition;
        anchor.x = layout.CenterX;
        name.rectTransform.anchoredPosition = anchor;
        Vector4 margin = layout.Margin;
        name.margin = margin;
        name.overflowMode = layout.Overflow;
        SetDynamicText(name, skill != null ? GameDataLocalization.SkillName(skill) : string.Empty);
        SetDynamicText(badgeText, showBadge ? GameLocalization.Get("ui.record.fast_skill", "선행") : string.Empty);
        if (showBadge)
            PositionFastType(card);
    }

    private void PositionFastType(Transform card)
    {
        RectTransform badge = FindCardType(card);
        if (badge == null || !badge.gameObject.activeInHierarchy)
            return;

        TMP_Text name = GetText(card, "Name");
        if (name == null || badge.parent == null)
            return;

        LocaleTMPFontGuard.Prepare(name);
        name.ForceMeshUpdate();
        // Center the full title and badge on the original title anchor on every refresh.
        if (!cardTitleLayouts.TryGetValue(name, out var layout)) return;
        RectTransform title = name.rectTransform;
        float badgeWidth = badge.rect.width * badge.localScale.x;
        Vector2 anchor = title.anchoredPosition;
        anchor.x = layout.CenterX - (badgeWidth + FastTypeGap) * 0.5f
            - (name.textBounds.center.x - title.rect.center.x) * title.localScale.x;
        title.anchoredPosition = anchor;
        Vector3 titleRight = name.rectTransform.TransformPoint(
            new Vector3(name.textBounds.max.x, name.rectTransform.rect.center.y, 0f));
        Vector3 position = badge.parent.InverseTransformPoint(titleRight);
        position.x += FastTypeGap + badgeWidth * badge.pivot.x;
        position.y += badge.rect.height * (badge.pivot.y - 0.5f) * badge.localScale.y;
        position.z = badge.localPosition.z;
        badge.localPosition = position;
    }

    private static string GetSkillTypeName(SkillMasterData skill)
    {
        if (skill.TimelineNotation == TimelineActionType.Move)
            return GameLocalization.Get("common.move");
        string key = BattleSettingPanelUI.GetSkillTypeLocalizationKey(skill);
        return GameLocalization.Get(string.IsNullOrEmpty(key) ? "common.passive" : key);
    }

    private void RefreshPanelTitle()
    {
        SetDynamicText(panelTitleText, GameLocalization.Get("battle.reward.skill_panel_title", "기억"));
    }

    private void RefreshLocalizedText()
    {
        RefreshPanelTitle();
        Transform content = skillContent != null ? skillContent : FindChild(transform, "Skill_content");
        for (int i = 0; i < offeredSkills.Length; i++)
        {
            SkillMasterData skill = offeredSkills[i];
            Transform card = GetSkillCardRoot(content, i);
            if (skill == null || card == null)
                continue;

            BindCardTitle(card, skill);
            SetDetailText(card, skill);
        }

        BindPartyContent();
    }

    // For battle rewards, choose one party character and offer up to three unique memories for that character.
    // The event reward source carries the selection filter; a random memory is not
    // restricted to the rarity of the placeholder skill selected by the event system.
    internal static bool PrepareBattleSkillReward(BattleRewardData rewardData)
    {
        if (rewardData == null || rewardData.Type != BattleRewardType.Skill ||
            string.IsNullOrWhiteSpace(rewardData.RewardId) ||
            string.IsNullOrWhiteSpace(rewardData.SourceKey) ||
            !rewardData.SourceKey.StartsWith("Skill|", StringComparison.OrdinalIgnoreCase) ||
            ReadSourceField(rewardData.SourceKey, "|BattleOffers=") != null)
            return false;

        DataManager dm = DataManager.Instance;
        if (dm?.SkillDatabase == null ||
            !dm.SkillDatabase.TryGet(rewardData.RewardId, out SkillMasterData skill) || skill == null)
            return false;

        List<SkillMasterData> offers = BuildOffers(skill, rewardData, out string owner);
        if (offers.Count == 0 || string.IsNullOrWhiteSpace(owner))
            return false;

        rewardData.SourceKey += "|BattleOwner=" + owner + "|BattleOffers=" +
            string.Join(",", offers.ConvertAll(offer => offer.SkillId));
        return true;
    }

    internal static string GetPreparedBattleOfferOwner(BattleRewardData rewardData) =>
        ReadSourceField(rewardData?.SourceKey, "|BattleOwner=");

    private static string ReadSourceField(string source, string field)
    {
        if (string.IsNullOrEmpty(source))
            return null;

        int index = source.IndexOf(field, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
            return null;

        int start = index + field.Length;
        int end = source.IndexOf('|', start);
        return (end < 0 ? source.Substring(start) : source.Substring(start, end - start)).Trim();
    }

    private static List<SkillMasterData> BuildOffers(SkillMasterData rewardSkill, BattleRewardData rewardData,
        out string battleOfferCharacterId)
    {
        var offers = new List<SkillMasterData>();
        battleOfferCharacterId = null;
        DataManager dm = DataManager.Instance;
        if (dm?.SkillDatabase == null || dm.PartyRuntimeStore == null)
            return offers;

        string preparedOffers = ReadSourceField(rewardData?.SourceKey, "|BattleOffers=");
        if (preparedOffers != null)
        {
            battleOfferCharacterId = GetPreparedBattleOfferOwner(rewardData);
            foreach (string skillId in preparedOffers.Split(','))
            {
                if (offers.Count == 3)
                    break;

                if (dm.SkillDatabase.TryGet(skillId.Trim(), out SkillMasterData offered) &&
                    offered != null && !offers.Exists(item => item.SkillId == offered.SkillId))
                    offers.Add(offered);
            }
            return offers;
        }

        // Event selections explicitly supply the three weighted, character-filtered offers.
        // Never redraw them using the generic battle reward pool.
        string sourceKey = rewardData?.SourceKey ?? string.Empty;
        int offersMarker = sourceKey.IndexOf("|EventOffers=", StringComparison.Ordinal);
        bool isRestMeditation = sourceKey.Contains("|RestOffers=");
        if (isRestMeditation) offersMarker = sourceKey.IndexOf("|RestOffers=", StringComparison.Ordinal);
        if (offersMarker >= 0)
        {
            battleOfferCharacterId = GetPreparedBattleOfferOwner(rewardData);
            int begin = offersMarker + (isRestMeditation ? "|RestOffers=".Length : "|EventOffers=".Length);
            int end = sourceKey.IndexOf('|', begin);
            string value = end >= 0 ? sourceKey.Substring(begin, end - begin) : sourceKey.Substring(begin);
            foreach (string id in value.Split(','))
            {
                if (offers.Count >= 3) break;
                if (dm.SkillDatabase.TryGet(id.Trim(), out SkillMasterData offered) && offered != null &&
                    !offers.Exists(x => string.Equals(x.SkillId, offered.SkillId, StringComparison.OrdinalIgnoreCase)))
                    offers.Add(offered);
            }
            return offers;
        }

        HashSet<string> party = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < 3; i++)
        {
            string id = dm.PartyRuntimeStore.GetCharacterId(i)?.Trim();
            if (!string.IsNullOrWhiteSpace(id) && dm.CharacterRuntimeStore != null &&
                dm.CharacterRuntimeStore.TryGet(id, out CharacterRuntimeData character) && character != null)
                party.Add(id);
        }
        if (party.Count == 0) return offers;

        // Favor party members with fewer equipped core memories.
        // Slot 0 is the default skill and does not count as an acquired memory.
        // The selected character will own all three offered memories.
        List<string> eligibleOwners = new List<string>();
        for (int i = 0; i < 3; i++)
        {
            string id = dm.PartyRuntimeStore.GetCharacterId(i)?.Trim();
            if (!string.IsNullOrWhiteSpace(id) && party.Contains(id) && !eligibleOwners.Contains(id))
                eligibleOwners.Add(id);
        }
        if (eligibleOwners.Count == 0) return offers;

        // Battle drops draw from the character's full memory catalogue.  Inventory
        // history must not accidentally narrow the pool to a single rarity.
        // Exclude already owned memories (equipped, acquired, or in inventory).
        string source = rewardData?.SourceKey ?? string.Empty;
        bool isBattleDrop = source.StartsWith("Skill|", StringComparison.OrdinalIgnoreCase);
        HashSet<string> acquired = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> equipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        BattleRuntimeData runtime = dm.BattleRuntimeStore?.GetOrCreate();
        if (runtime?.AcquiredSkillIds != null)
            foreach (string id in runtime.AcquiredSkillIds) BlockSkillAndVariant(acquired, id);
        if (runtime?.SkillInventoryIds != null)
            foreach (string id in runtime.SkillInventoryIds) BlockSkillAndVariant(acquired, id);
        if (dm.CharacterRuntimeStore != null)
            foreach (CharacterRuntimeData character in dm.CharacterRuntimeStore.GetAll().Values)
            {
                if (character == null) continue;
                if (character.EquippedSkillIds != null)
                    foreach (string id in character.EquippedSkillIds)
                    {
                        BlockSkillAndVariant(acquired, id);
                        BlockSkillAndVariant(equipped, id);
                    }
            }

        // Battle drops roll from all available rarities; the map percentages are
        // per-memory selection weights rather than a preselected rarity restriction.
        bool allRarities = isBattleDrop || source.Contains("|AnyRarity|") || source.Contains("|Attack|") ||
            source.Contains("|Buff|") || source.Contains("|Debuff|");
        bool commonRare = source.Contains("|CommonToRare|");
        SkillType? typeFilter = source.Contains("|Attack|") ? SkillType.Attack :
            source.Contains("|Buff|") ? SkillType.Buff :
            source.Contains("|Debuff|") ? SkillType.Debuff : (SkillType?)null;

        // Build a separate pool per character before making the weighted roll.
        // This avoids selecting a character who cannot receive any memory.
        Dictionary<string, List<SkillMasterData>> pools = new Dictionary<string, List<SkillMasterData>>(StringComparer.OrdinalIgnoreCase);
        foreach (string id in eligibleOwners)
            pools[id] = new List<SkillMasterData>();
        foreach (SkillMasterData skill in dm.SkillDatabase.GetAll())
        {
            if (skill == null || string.IsNullOrWhiteSpace(skill.SkillId) || skill.Category != Category.Core ||
                !SkillRarityUtility.IsCoreDropRarity(skill.Rarity) ||
                !SkillRarityUtility.IsBaseSkillVariant(skill.SkillId) ||
                acquired.Contains(skill.SkillId.Trim())) continue;
            if (typeFilter.HasValue && skill.SkillType != typeFilter.Value) continue;
            if (commonRare)
            {
                if (skill.Rarity != SkillRarity.Common && skill.Rarity != SkillRarity.Rare) continue;
            }
            else if (!allRarities && skill.Rarity != rewardSkill.Rarity) continue;

            foreach (string id in eligibleOwners)
                if (SkillOwnershipPolicy.CanEquip(skill, id))
                    pools[id].Add(skill);
        }

        // Prefer characters with at least three obtainable memories when possible.
        // A battle drop considers all eligible rarities while excluding memories
        // already owned by the party.
        bool hasFullOfferPool = eligibleOwners.Exists(id => pools[id].Count >= 3);
        float totalWeight = 0f;
        foreach (string id in eligibleOwners)
        {
            if (pools[id].Count == 0 || (hasFullOfferPool && pools[id].Count < 3)) continue;
            CharacterRuntimeData character;
            if (!dm.CharacterRuntimeStore.TryGet(id, out character) || character == null) continue;
            int equippedMemoryCount = 0;
            if (character.EquippedSkillIds != null)
                for (int slot = 1; slot < character.EquippedSkillIds.Length; slot++)
                    if (!string.IsNullOrWhiteSpace(character.EquippedSkillIds[slot])) equippedMemoryCount++;
            // 0 / 1 / 2 / 3 equipped memories => weights 1 / 0.5 / 0.333 / 0.25.
            totalWeight += 1f / (1f + equippedMemoryCount);
        }
        if (totalWeight <= 0f) return offers;
        float roll = (isBattleDrop ? BattleRandom.Value() : Relic.Gameplay.Battle.BattleRandom.Value()) * totalWeight;
        foreach (string id in eligibleOwners)
        {
            if (pools[id].Count == 0 || (hasFullOfferPool && pools[id].Count < 3)) continue;
            CharacterRuntimeData character;
            if (!dm.CharacterRuntimeStore.TryGet(id, out character) || character == null) continue;
            int count = 0;
            if (character.EquippedSkillIds != null)
                for (int slot = 1; slot < character.EquippedSkillIds.Length; slot++)
                    if (!string.IsNullOrWhiteSpace(character.EquippedSkillIds[slot])) count++;
            roll -= 1f / (1f + count);
            battleOfferCharacterId = id;
            if (roll <= 0f) break;
        }
        if (string.IsNullOrWhiteSpace(battleOfferCharacterId)) return offers;
        List<SkillMasterData> candidates = pools[battleOfferCharacterId];
        if (isBattleDrop && candidates.Count < 3)
            Debug.LogWarning($"[BattleRewardSkillPanelUI] Only {candidates.Count} eligible core memories found for {battleOfferCharacterId}; cannot show three unique cards without enough candidates.");
        BattleMapData dropSettings = null;
        if (isBattleDrop && dm.BattleMapDatabase != null)
        {
            string[] sourceParts = source.Split('|');
            if (sourceParts.Length > 1 && !string.IsNullOrWhiteSpace(sourceParts[1]))
                dropSettings = dm.BattleMapDatabase.GetDropSettings(sourceParts[1]);
        }
        if (isBattleDrop && dropSettings != null)
        {
            offers.AddRange(SkillRewardRoller.RollOffersWithoutReplacement(
                dropSettings,
                candidates,
                3,
                new BattleSkillRewardRandom()));
        }
        else
        {
            while (offers.Count < 3 && candidates.Count > 0)
            {
                int index = BattleRandom.Range(0, candidates.Count);
                offers.Add(candidates[index]);
                candidates.RemoveAt(index);
            }
        }
        return offers;
    }

    private static void BlockSkillAndVariant(HashSet<string> blocked, string skillId)
    {
        if (string.IsNullOrWhiteSpace(skillId)) return;
        string id = skillId.Trim();
        blocked.Add(id);
        if (SkillRarityUtility.TryGetPairedVariantId(id, out string paired)) blocked.Add(paired);
    }

    private string ResolveOwner(SkillMasterData skill)
    {
        if (skill == null) return null;
        var dm = DataManager.Instance;
        if (dm?.PartyRuntimeStore == null || dm.CharacterRuntimeStore == null) return null;
        for (int i = 0; i < 3; i++)
        {
            string id = dm.PartyRuntimeStore.GetCharacterId(i);
            if (string.IsNullOrWhiteSpace(id) || !SkillOwnershipPolicy.CanEquip(skill, id)) continue;
            if (dm.CharacterRuntimeStore.TryGet(id, out CharacterRuntimeData character) && character != null)
                return id;
        }
        return null;
    }

    private static bool HasFreeSlot(string characterId)
    {
        var dm = DataManager.Instance;
        if (dm?.CharacterRuntimeStore == null ||
            !dm.CharacterRuntimeStore.TryGet(characterId, out CharacterRuntimeData character) || character == null)
            return false;
        SkillInventoryEquipService.EnsureEquippedSkillArray(character);
        for (int i = 1; i <= 3 && i < character.EquippedSkillIds.Length; i++)
            if (string.IsNullOrWhiteSpace(character.EquippedSkillIds[i])) return true;
        return false;
    }

    private void ClearRarityVfx(int index)
    {
        if (index < 0 || index >= activeRarityVfx.Length) return;
        ClearRarityIndicator(index);
        if (pendingRarityVfx[index] != null)
        {
            StopCoroutine(pendingRarityVfx[index]);
            pendingRarityVfx[index] = null;
        }
        if (activeRarityVfx[index] == null) return;
        activeRarityVfx[index].SetActive(false);
        Destroy(activeRarityVfx[index]);
        activeRarityVfx[index] = null;
    }

    private void ClearRarityIndicator(int index)
    {
        if (index < 0 || index >= activeRarityIndicators.Length) return;
        GameObject instance = activeRarityIndicators[index];
        activeRarityIndicators[index] = null;
        if (instance == null) return;
        instance.SetActive(false);
        Destroy(instance);
    }

    private Color RarityColor(SkillRarity rarity)
    {
        switch (rarity)
        {
            case SkillRarity.Rare: return rareColor;
            case SkillRarity.Epic: return epicColor;
            case SkillRarity.Unique: return uniqueColor;
            default: return commonColor;
        }
    }
    private SkillCardReferences SkillRef(int index) =>
        skillCards != null && index >= 0 && index < skillCards.Length ? skillCards[index] : null;

    private PartyCardReferences PartyRef(int index) =>
        partyCards != null && index >= 0 && index < partyCards.Length ? partyCards[index] : null;

    private static Transform FindChild(Transform parent, string path)
    {
        if (parent == null || string.IsNullOrEmpty(path)) return null;
        Transform found = parent.Find(path);
        if (found != null) return found;
        // 예전 구조: SkillPanel/Mask/Skill, Mask/Card
        Transform mask = parent.Find("Mask");
        if (mask != null)
        {
            if (path == "Select") return mask.Find("Skill/Select");
            if (path == "Skill" || path == "Card" || path.StartsWith("Skill/") || path.StartsWith("Card/"))
                return mask.Find(path);
            return null;
        }
        // 새 구조: Skill n/(Visual)/memory, explanation
        // "Mask"·"Skill"은 움직임 묶음(Visual)을, 나머지 요소는 memory → explanation 순서로 찾습니다.
        Transform visual = parent.Find(CardVisualRootName);
        Transform host = visual != null ? visual : parent;
        Transform memory = host.Find("memory");
        Transform explanation = host.Find("explanation");
        if (memory == null && explanation == null) return null;
        if (path == "Mask" || path == "Skill") return visual;
        string sub = path.StartsWith("Skill/") ? path.Substring("Skill/".Length) : path;
        if (sub == "Icon/Icon") sub = "Icon";
        found = host.Find(sub);
        if (found == null && memory != null) found = memory.Find(sub);
        if (found == null && explanation != null) found = explanation.Find(sub);
        return found;
    }

    private Image GetImage(Transform root, string path)
    {
        if (root != null)
        {
            Transform skill = FindChild(root, "Skill");
            Transform cardImage = FindChild(root, "Card/Cardimage");
            if (skill != null || cardImage != null)
            {
                Transform nested = path == "Card/Cardimage" ? cardImage : FindChild(root, "Skill/" + path);
                // Both Skill/Icon (Image) and Skill/Icon/Icon are supported.
                if (nested == null && path == "Icon/Icon") nested = FindChild(root, "Skill/Icon");
                if (nested != null)
                {
                    Image image = nested.GetComponent<Image>();
                    if (image != null) return image;
                }
            }
        }
        for (int i = 0; i < 3; i++)
        {
            SkillCardReferences s = SkillRef(i);
            if (s != null && s.root == root)
            {
                switch (path)
                {
                    case "Background/Line2": if (s.rarityLine != null) return s.rarityLine; break;
                    case "Icon/Icon": if (s.skillIcon != null) return s.skillIcon; break;
                    case "Range": case "Range/Icon": if (s.rangeIcon != null) return s.rangeIcon; break;
                    case "Resources/Icon": if (s.resourceIcon != null) return s.resourceIcon; break;
                    case "Character/Icon": if (s.characterSideIcon != null) return s.characterSideIcon; break;
                }
            }
            PartyCardReferences p = PartyRef(i);
            if (p != null && p.root == root && path == "Icon/Mask/Image" && p.characterIcon != null)
                return p.characterIcon;
            if (p != null && p.root != null && root != null && root.IsChildOf(p.root) && path == "Icon")
            {
                Transform slots = p.root.Find("Skill");
                if (slots != null)
                {
                    if (root == slots.Find("Skill01") && p.skill01Icon != null) return p.skill01Icon;
                    if (root == slots.Find("Skill02") && p.skill02Icon != null) return p.skill02Icon;
                    if (root == slots.Find("Skill03") && p.skill03Icon != null) return p.skill03Icon;
                }
            }
        }
        Transform t = FindChild(root, path);
        return t != null ? t.GetComponent<Image>() : null;
    }

    private TMP_Text GetText(Transform root, string path)
    {
        if (root != null && FindChild(root, "Skill") != null)
        {
            Transform nested = FindChild(root, "Skill/" + path);
            if (nested != null)
            {
                TMP_Text label = nested.GetComponent<TMP_Text>();
                return label != null ? label : nested.GetComponentInChildren<TextMeshProUGUI>(true);
            }
        }
        for (int i = 0; i < 3; i++)
        {
            SkillCardReferences s = SkillRef(i);
            if (s != null && s.root == root)
            {
                switch (path)
                {
                    case "Type/Type_text": if (s.typeText != null) return s.typeText; break;
                    case "Name": if (s.skillName != null) return s.skillName; break;
                    case "Detail": if (s.detailText != null) return s.detailText; break;
                    case "Resources/Value": if (s.resourceValue != null) return s.resourceValue; break;
                }
            }
            PartyCardReferences p = PartyRef(i);
            if (p != null && p.root == root && path == "Name" && p.characterName != null)
                return p.characterName;
        }
        Transform target = FindChild(root, path);
        if (target == null) return null;
        TMP_Text direct = target.GetComponent<TMP_Text>();
        return direct != null ? direct : target.GetComponentInChildren<TextMeshProUGUI>(true);
    }

    private void SetDetailText(Transform card, SkillMasterData skill)
    {
        TMP_Text target = GetText(card, "Detail");
        if (target == null) return;
        DisableStaticLocalization(target);
        SkillEffectInlineIconUtility.SetTooltipTextWithoutIcons(target,
            skill != null ? GameDataLocalization.SkillDetails(skill) : string.Empty);
        // Reuse the existing linked-effect hover handler used by Relic_panel.
        // It shows only the hovered effect and follows the cursor instead of
        // stacking every effect beside the whole reward card.
        RelicEffectTooltipAutoBinder.TryBind(target);
    }

    private void SetText(Transform root, string path, string text)
    {
        TMP_Text label = GetText(root, path);
        if (label != null) SetDynamicText(label, text);
        else Debug.LogWarning($"[BattleRewardSkillPanelUI] Missing TMP_Text: {root?.name}/{path}", root);
    }
    // Dynamic reward text is controlled by this panel, not by prefab localization keys.
    private static void DisableStaticLocalization(TMP_Text label)
    {
        if (label == null) return;
        LocalizedTMPText localization = label.GetComponent<LocalizedTMPText>();
        if (localization != null && localization.enabled)
            localization.enabled = false;
    }

    private static void SetDynamicText(TMP_Text label, string value)
    {
        if (label == null) return;
        DisableStaticLocalization(label);
        label.text = value ?? string.Empty;
    }

    private static void SetSprite(Image image, Sprite sprite) { if (image == null) return; image.sprite = sprite; image.enabled = sprite != null; }
}

// 카드의 호버 표시만 담당합니다. 보상 선택은 Button.onClick에서만 실행됩니다.
public sealed class RewardSkillCardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
{
    private Image background;
    private Color normalColor;
    private bool highlighted;
    private BattleRewardSkillPanelUI panel;
    private int cardIndex = -1;
    private float hoverYRotation;
    private Canvas hoverCanvas;

    private Transform selectIndicator;

    public void Configure(Image target, Transform select, BattleRewardSkillPanelUI owner, int index)
    {
        ClearHover();
        background = target;
        selectIndicator = select;
        panel = owner;
        cardIndex = index;
        hoverYRotation = 0f;
    }

    public void ClearHover()
    {
        SetHovered(false);
        SetFocusIndicator(false);
    }

    private void LateUpdate()
    {
        SetFocusIndicator(panel != null && panel.IsCardInteractionReady(cardIndex) &&
            GamepadNavigationRouter.IsGamepadFocused(transform));
    }

    private void SetFocusIndicator(bool visible)
    {
        if (selectIndicator != null && selectIndicator.gameObject.activeSelf != visible)
            selectIndicator.gameObject.SetActive(visible);
    }

    // Refresh both input modes when a card unlocks under an existing pointer or focus.
    public void RefreshPointerAfterUnlock()
    {
        if (GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.UsingGamepadPointer)
        {
            SetHovered(GamepadNavigationRouter.IsGamepadFocused(transform));
            return;
        }

        Canvas canvas = GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera : null;
        bool overCard = transform is RectTransform rect &&
            RectTransformUtility.RectangleContainsScreenPoint(rect, GamepadNavigationRouter.HoverScreenPosition, camera);
        // memory는 카드 영역 밖으로 조금 나가 있을 수 있으므로 함께 검사합니다.
        RectTransform memoryRect = panel != null ? panel.GetCardHoverRotationTarget(cardIndex) as RectTransform : null;
        if (!overCard && memoryRect != null && GetComponent<Image>() == null)
            overCard = RectTransformUtility.RectangleContainsScreenPoint(memoryRect, GamepadNavigationRouter.HoverScreenPosition, camera);
        SetHovered(overCard);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (GetComponent<Image>() == null || GamepadNavigationRouter.Dispatching)
            SetHovered(true);
        else
            OnPointerMove(eventData);
    }

    public void OnPointerMove(PointerEventData eventData)
    {
        // Ignore parts of the animated children extending beyond the card image.
        if (eventData == null || !TryGetComponent(out Image hitArea)) return;
        bool inside = RectTransformUtility.RectangleContainsScreenPoint(
            hitArea.rectTransform, eventData.position, eventData.enterEventCamera);
        if (inside != highlighted)
            SetHovered(inside);
    }

    public void OnPointerExit(PointerEventData eventData) => ClearHover();

    private void OnDisable() => ClearHover();

    // 호버 중에는 마우스의 카드 안 가로 위치(왼쪽 끝 0 ~ 오른쪽 끝 1)에 따라 memory의 Y 회전을
    // 최소~최대 사이 값으로 맞춥니다. 호버가 끝나면 0으로 부드럽게 돌아옵니다.
    private void Update()
    {
        if (panel == null) return;
        Transform target = panel.GetCardHoverRotationTarget(cardIndex);
        if (target == null) { hoverYRotation = 0f; return; }

        float goal = 0f;
        if (highlighted)
        {
            float amount = 0.5f;
            bool pointerMode = !(GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.UsingGamepadPointer);
            RectTransform rect = transform as RectTransform;
            if (pointerMode && rect != null && rect.rect.width > 0.001f)
            {
                if (hoverCanvas == null) hoverCanvas = GetComponentInParent<Canvas>();
                Camera camera = hoverCanvas != null && hoverCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                    ? hoverCanvas.worldCamera : null;
                Vector2 local;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, GamepadNavigationRouter.HoverScreenPosition, camera, out local))
                    amount = Mathf.Clamp01((local.x - rect.rect.xMin) / rect.rect.width);
            }
            goal = Mathf.Lerp(panel.CardBackHoverYMin, panel.CardBackHoverYMax, amount);
        }

        float speed = panel.CardBackHoverRotateSpeed;
        hoverYRotation = speed <= 0f ? goal : Mathf.Lerp(hoverYRotation, goal, 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
        if (Mathf.Abs(hoverYRotation - goal) < 0.01f) hoverYRotation = goal;
        // Overlay Canvas는 원근이 없어 Transform 회전이 거의 보이지 않으므로, memory 안 Image들의 정점에 원근 기울기를 줍니다.
        UIPerspectiveTiltGroup tilt = target.GetComponent<UIPerspectiveTiltGroup>();
        if (tilt == null) tilt = target.gameObject.AddComponent<UIPerspectiveTiltGroup>();
        tilt.FocalDistance = panel.CardBackHoverPerspective;
        tilt.AngleY = hoverYRotation;
    }

    private void SetHovered(bool hovered)
    {
        bool showHighlight = hovered && panel != null && panel.IsCardInteractionReady(cardIndex);
        if (background != null && highlighted != showHighlight)
        {
            if (showHighlight)
            {
                normalColor = background.color;
                Color tint = UIHoverColor.LobbyBackHighlight;
                tint.a = normalColor.a;
                background.color = tint;
            }
            else
            {
                background.color = normalColor;
            }
        }

        highlighted = showHighlight;
        if (panel != null)
            panel.SetCardHovered(cardIndex, showHighlight);
    }
}

// Click an already equipped active memory in Char_content to replace it.
// Passive slot (index 0) is never selectable.
public sealed class RewardSkillEquippedSlotClick : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    private BattleRewardSkillPanelUI panel;
    private string characterId;
    private int equippedIndex = -1;
    private bool occupied;
    private bool pointerInside;
    private bool gamepadFocused;
    private Image backImage;
    private GameObject selectIndicator;
    private Color normalBackColor;
    private bool backHighlighted;
    private string tooltipSkillId;

    internal bool CanReplace => occupied && panel != null && panel.CanShowReplacementHover(characterId, equippedIndex);

    public void Configure(BattleRewardSkillPanelUI owner, string id, int index, bool hasSkill)
    {
        panel = owner;
        characterId = id;
        equippedIndex = index;
        occupied = hasSkill;
        if (backImage == null)
            backImage = transform.Find("Back")?.GetComponent<Image>();
        if (selectIndicator == null)
            selectIndicator = transform.Find("Select")?.gameObject;
        // The old Hover/Text label is no longer used. Keep it hidden.
        Transform oldHover = transform.Find("Hover");
        if (oldHover != null) oldHover.gameObject.SetActive(false);
        RefreshHover();
    }

    public void SetTooltipSkillId(string id) { tooltipSkillId = id; }

    public void RefreshHover()
    {
        bool highlighted = pointerInside && CanReplace;
        if (selectIndicator != null && selectIndicator.activeSelf != (highlighted && gamepadFocused))
            selectIndicator.SetActive(highlighted && gamepadFocused);

        if (backImage != null && backHighlighted != highlighted)
        {
            backHighlighted = highlighted;
            if (highlighted)
            {
                normalBackColor = backImage.color;
                Color color = UIHoverColor.LobbyBackHighlight;
                color.a = normalBackColor.a;
                backImage.color = color;
            }
            else
            {
                backImage.color = normalBackColor;
            }
        }

        panel?.SetReplacementSlotPreview(characterId, equippedIndex, highlighted);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        pointerInside = true;
        gamepadFocused = GamepadNavigationRouter.Dispatching && GamepadNavigationRouter.IsGamepadFocused(transform);
        RefreshTooltip();
        RefreshHover();
    }

    internal bool TryRefreshGamepadTooltip()
    {
        if (!gamepadFocused || !pointerInside)
            return false;

        RefreshTooltip();
        return true;
    }

    private void RefreshTooltip()
    {
        if (panel == null)
            return;

        bool showEffects = !gamepadFocused || panel.ShowingGamepadEffects;
        bool showTooltip = pointerInside && (!gamepadFocused || showEffects);
        panel.OnEquippedSkillHover(transform as RectTransform, tooltipSkillId, showTooltip, showEffects);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        pointerInside = false;
        gamepadFocused = false;
        panel?.OnEquippedSkillHover(null, null, false);
        RefreshHover();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && occupied)
            panel?.OnEquippedSlotClicked(characterId, equippedIndex);
    }

    private void OnDisable()
    {
        pointerInside = false;
        gamepadFocused = false;
        panel?.OnEquippedSkillHover(null, null, false);
        RefreshHover();
    }
}


// 보상 카드 레어도 VFX가 Unscaled Time을 사용해도 메뉴 일시정지 중에는 정지시킵니다.
internal sealed class BattleRewardRarityVfxPauseOnMenu : MonoBehaviour
{
    private ParticleSystem[] particles;
    private Animator[] animators;
    private readonly List<ParticleSystem> pausedParticles = new List<ParticleSystem>();
    private readonly Dictionary<Animator, float> animatorSpeeds = new Dictionary<Animator, float>();
    private bool paused;

    private void Awake()
    {
        particles = GetComponentsInChildren<ParticleSystem>(true);
        animators = GetComponentsInChildren<Animator>(true);
    }

    private void Update()
    {
        bool shouldPause = Time.timeScale <= 0.0001f;
        if (shouldPause && !paused)
            PausePlayback();
        else if (!shouldPause && paused)
            ResumePlayback();
    }

    private void PausePlayback()
    {
        paused = true;
        pausedParticles.Clear();
        animatorSpeeds.Clear();
        foreach (ParticleSystem particle in particles)
        {
            if (particle == null || !particle.isPlaying) continue;
            particle.Pause(false);
            pausedParticles.Add(particle);
        }
        foreach (Animator animator in animators)
        {
            if (animator == null || !animator.enabled) continue;
            animatorSpeeds[animator] = animator.speed;
            animator.speed = 0f;
        }
    }

    private void ResumePlayback()
    {
        foreach (ParticleSystem particle in pausedParticles)
        {
            if (particle != null && particle.isPaused) particle.Play(false);
        }
        pausedParticles.Clear();
        foreach (KeyValuePair<Animator, float> entry in animatorSpeeds)
        {
            if (entry.Key != null) entry.Key.speed = entry.Value;
        }
        animatorSpeeds.Clear();
        paused = false;
    }

    private void OnDisable()
    {
        if (paused) ResumePlayback();
    }
}
