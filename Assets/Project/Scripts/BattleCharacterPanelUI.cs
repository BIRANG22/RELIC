using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Serialization;
using UnityEngine.UI;

public enum BattleShortcutAction
{
    Move, Flip, Compound, Undo, Redo, Skill01, Skill02, Skill03, Skill04,
    Character01, Character02, Character03, TimelineLeft, TimelineRight, LegacyTimelineSlot05, EndTurn,
    Consumable01, Consumable02, Consumable03, Consumable04, CancelReservation, CycleCharacter
}

public static class BattleKeyboardShortcutBindings
{
    private const string PreferencePrefix = "BattleShortcut.";
    private static readonly Dictionary<BattleShortcutAction, KeyCode> Defaults =
        new Dictionary<BattleShortcutAction, KeyCode>
        {
            { BattleShortcutAction.Move, KeyCode.F },
            { BattleShortcutAction.Flip, KeyCode.G },
            { BattleShortcutAction.Undo, KeyCode.Z },
            { BattleShortcutAction.CancelReservation, KeyCode.Mouse1 },
            { BattleShortcutAction.Skill01, KeyCode.Q },
            { BattleShortcutAction.Skill02, KeyCode.W },
            { BattleShortcutAction.Skill03, KeyCode.E },
            { BattleShortcutAction.Skill04, KeyCode.R },
            { BattleShortcutAction.CycleCharacter, KeyCode.None },
            { BattleShortcutAction.Character01, KeyCode.Alpha1 },
            { BattleShortcutAction.Character02, KeyCode.Alpha2 },
            { BattleShortcutAction.Character03, KeyCode.Alpha3 },
            { BattleShortcutAction.TimelineLeft, KeyCode.A },
            { BattleShortcutAction.TimelineRight, KeyCode.D },
            { BattleShortcutAction.EndTurn, KeyCode.Space },
            { BattleShortcutAction.Consumable01, KeyCode.F1 },
            { BattleShortcutAction.Consumable02, KeyCode.F2 },
            { BattleShortcutAction.Consumable03, KeyCode.F3 },
            { BattleShortcutAction.Consumable04, KeyCode.F4 }
        };

    public static event System.Action<BattleShortcutAction> Changed;
    public static KeyCode Move => Get(BattleShortcutAction.Move);
    public static KeyCode Flip => Get(BattleShortcutAction.Flip);
    public static KeyCode Undo => Get(BattleShortcutAction.Undo);
    public static KeyCode Skill01 => Get(BattleShortcutAction.Skill01);
    public static KeyCode Skill02 => Get(BattleShortcutAction.Skill02);
    public static KeyCode Skill03 => Get(BattleShortcutAction.Skill03);
    public static KeyCode Skill04 => Get(BattleShortcutAction.Skill04);
    public static KeyCode TimelineLeft => Get(BattleShortcutAction.TimelineLeft);
    public static KeyCode TimelineRight => Get(BattleShortcutAction.TimelineRight);
    public static KeyCode EndTurn => Get(BattleShortcutAction.EndTurn);

    public static BattleShortcutAction GetCharacterAction(int index) =>
        (BattleShortcutAction)((int)BattleShortcutAction.Character01 + index);

    public static KeyCode GetCharacterKey(int index) => Get(GetCharacterAction(index));

    public static KeyCode GetEventChoiceKey(int index)
    {
        if (index < 0 || index >= 5)
            return KeyCode.None;

        KeyCode defaultKey = KeyCode.Alpha1 + index;
        int stored = PlayerPrefs.GetInt(PreferencePrefix + $"TimelineSlot{index + 1:00}", (int)defaultKey);
        return System.Enum.IsDefined(typeof(KeyCode), stored) ? (KeyCode)stored : defaultKey;
    }

    public static KeyCode Get(BattleShortcutAction action)
    {
        if (!Defaults.TryGetValue(action, out KeyCode defaultKey))
            return KeyCode.None;

        int stored = PlayerPrefs.GetInt(GetPreferenceKey(action), (int)defaultKey);
        return System.Enum.IsDefined(typeof(KeyCode), stored) ? (KeyCode)stored : defaultKey;
    }

    public static KeyCode GetDefault(BattleShortcutAction action) => Defaults.TryGetValue(action, out KeyCode key) ? key : KeyCode.None;

    internal static bool HasCustomBindings()
    {
        foreach (var binding in Defaults)
        {
            if (Get(binding.Key) != binding.Value)
                return true;
        }

        return false;
    }

    public static void Set(BattleShortcutAction action, KeyCode key)
    {
        if (!Defaults.ContainsKey(action)) return;

        PlayerPrefs.SetInt(GetPreferenceKey(action), (int)key);
        PlayerPrefs.Save();
        Changed?.Invoke(action);
    }

    public static void ResetAll()
    {
        foreach (BattleShortcutAction action in System.Enum.GetValues(typeof(BattleShortcutAction)))
            PlayerPrefs.DeleteKey(GetPreferenceKey(action));
        PlayerPrefs.Save();
        foreach (BattleShortcutAction action in System.Enum.GetValues(typeof(BattleShortcutAction)))
            Changed?.Invoke(action);
    }

    public static bool IsDuplicate(BattleShortcutAction action)
    {
        KeyCode key = Get(action);
        if (key == KeyCode.None) return false;
        foreach (BattleShortcutAction candidate in Defaults.Keys)
            if (candidate != action && Get(candidate) == key) return true;
        return false;
    }

    public static string GetDisplayName(BattleShortcutAction action) => FormatKey(Get(action));
    public static string FormatKey(KeyCode key)
    {
        if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9) return ((int)key - (int)KeyCode.Alpha0).ToString();
        if (key >= KeyCode.Keypad0 && key <= KeyCode.Keypad9) return "Num " + ((int)key - (int)KeyCode.Keypad0);
        switch (key)
        {
            case KeyCode.None: return string.Empty;
            case KeyCode.LeftControl: return "L Ctrl";
            case KeyCode.RightControl: return "R Ctrl";
            case KeyCode.LeftShift: return "L Shift";
            case KeyCode.RightShift: return "R Shift";
            case KeyCode.LeftAlt: return "L Alt";
            case KeyCode.RightAlt: return "R Alt";
            case KeyCode.Return: return "Enter";
            default: return key.ToString();
        }
    }

    public static string GetPreferenceKey(BattleShortcutAction action) => action switch
    {
        BattleShortcutAction.Flip or BattleShortcutAction.Undo => PreferencePrefix + "BattleHud.v3." + action,
        BattleShortcutAction.Redo => PreferencePrefix + "HistoryUnbound.v2." + action,
        _ => PreferencePrefix + action
    };
}
/// <summary>
/// BattleCharacterPanel의 Char01~03 상시 정보, Char_Select 선택, Active 영역과 패널/BattleSlot 이동을 관리합니다.
/// Char_Select는 HUDPortraitImage / HUDSelectedPortraitImage를 사용하며 선택 상태에서는 1.25 스케일을 유지합니다.
/// </summary>
public class BattleCharacterPanelUI : MonoBehaviour
{

    [Header("Placeholder Interaction SFX")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string moveFlipClickSfxId = AudioIds.Sfx.BattleMoveFlipClick;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string resetCancelSfxId = AudioIds.Sfx.BattleSkillResetCancel;

    private const int PartySlotCount = 3;
    [SerializeField] private Image[] partyChoiceImages = new Image[PartySlotCount];
    private static readonly Color32 PartyKarmaOnColor = new Color32(0xFF, 0xFF, 0xFF, 0xFF);
    private static readonly Color32 PartyKarmaOffColor = new Color32(0x77, 0x77, 0x77, 0xFF);
    private static readonly Color32 HistoryButtonDisabledColor = new Color32(0x55, 0x55, 0x55, 0xFF);
    private readonly Dictionary<Graphic, Color> historyButtonOriginalColors = new();
    private readonly Dictionary<TMP_Text, BattleShortcutAction> shortcutKeyLabels = new();
    private readonly List<int> pressedSkillSlots = new(4);
    private readonly List<Button> pressedSkillButtons = new(4);
    private BattleTimelineController subscribedHistoryController;

    private sealed class PartySlotView
    {
        public Transform Root;
        public Vector3 NormalScale;
        public Vector3 ScaleStart;
        public Vector3 ScaleTarget;
        public float ScaleTransitionStartedAt;
        public Image CharacterIcon;
        public Image PortraitLine;
        public bool PortraitHovered;
        public bool PortraitSelected;
        public TMP_Text ChoiceStatus;
        public Image ChoiceLine;
        public RectTransform CharacterMask;
        public GameObject SelectionVfx;
        public CanvasGroup SelectionVfxCanvasGroup;
        public Coroutine SelectionVfxFadeCoroutine;
        public Image PassiveIcon;
        public Image HpFill;
        public Image HpFillBefore;
        public float HpFillTarget;
        public float HpFillBeforeTarget;
        public float CostFillTarget;
        public float CostFillBeforeTarget;
        public bool HasFillTargets;
        public Image HpBack;
        public TMP_Text HpValue;
        public Image CostFill;
        public Image CostFillBefore;
        public TMP_Text CostValue;
        public TMP_Text NameText;
        public readonly (Image Background, GameObject FirstHalf, GameObject SecondHalf)[] Karma =
            new (Image, GameObject, GameObject)[5];
        public Transform StatusContent;
        public RectTransform StatusBack;
        public readonly List<StatusEffectRuntimeData> StatusTooltipEffects = new();
        public readonly List<UnitStatusEffectTooltipItemUI> StatusTooltipCards = new();
        public RectTransform RuneRoot;
        public CanvasGroup RuneCanvasGroup;
        public Vector2 RuneVisiblePosition;
        public bool RunePositionCaptured;
        public readonly Image[] Runes = new Image[6];
        public readonly Image[] Artifacts = new Image[6];
        public readonly Image[] ArtifactLines = new Image[6];
        public CharacterRuntimeData Runtime;
        public int LastHash = int.MinValue;
        public readonly List<StatusEffectIcon> SpawnedStatusIcons = new();
    }

    private bool showingPartyStatusPreview;

    [Header("CharHUD Selection")]
    [SerializeField, Min(0f)] private float partySlotScaleTransitionDuration = 0.18f;
    [Tooltip("대기 중인(선택되지 않은) 캐릭터의 CharHUD 아이콘(Char0N/Icon/Mask/Image) 밝기(HSV의 V, 0~1)입니다. 0.5 = V 50. 색상·채도·알파는 원래 값을 유지합니다.")]
    [SerializeField, Range(0f, 1f)] private float unselectedPortraitBrightness = 0.5f;

    [Header("CharHUD Portrait Line")]
    [Tooltip("CharHUD/Char0N의 얼굴 라인 이미지(Line, 없으면 Image (1)) 기본 색입니다.")]
    [SerializeField] private Color portraitLineNormalColor = new Color32(0x4C, 0x4C, 0x4C, 0xFF);
    [Tooltip("선택되지 않은 캐릭터 얼굴에 마우스를 올렸을 때의 라인 색입니다.")]
    [SerializeField] private Color portraitLineHoverColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);
    [Tooltip("선택(조작 중)된 캐릭터의 라인 색입니다.")]
    [SerializeField] private Color portraitLineSelectedColor = new Color32(0x91, 0x86, 0x60, 0xFF);

    [Header("CharHUD Hp Back")]
    [Tooltip("방어도가 없을 때 CharHUD/Char0N/Resources/Hp/Back 색입니다.")]
    [SerializeField] private Color hpBackNormalColor = new Color32(0x14, 0x14, 0x14, 0xFF);
    [Tooltip("방어도가 있을 때 CharHUD/Char0N/Resources/Hp/Back 색입니다.")]
    [SerializeField] private Color hpBackShieldColor = new Color32(0xFF, 0xFF, 0xFF, 0xFF);

    [Header("CharHUD Resource Fill Animation")]
    [Tooltip("HP와 Cost의 Fill 및 FillBefore가 목표 값으로 부드럽게 이동하는 시간입니다.")]
    [SerializeField, Min(0f)] private float partyResourceFillSmoothTime = 0.2f;

    [Header("Selected Character VFX")]
    [Tooltip("선택된 캐릭터의 CharHUD/Char01~03 위치에 표시할 UI VFX 프리팹입니다. Screen Space Overlay에서는 UI 호환 VFX를 사용하세요.")]
    [SerializeField] private GameObject selectedCharacterVfxPrefab;
    [Tooltip("각 Char 루트 중심 기준 VFX 위치 보정값입니다.")]
    [SerializeField] private Vector2 selectedCharacterVfxOffset = Vector2.zero;
    [Tooltip("VFX 크기 배율입니다.")]
    [SerializeField, Min(0f)] private float selectedCharacterVfxScale = 1f;
    [Tooltip("선택 변경 시 VFX의 파티클을 처음부터 재생합니다.")]
    [SerializeField] private bool restartSelectedCharacterVfx = true;
    [Tooltip("선택 VFX가 투명도 0에서 1로 나타나는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float selectedCharacterVfxFadeInDuration = 0.25f;

    [SerializeField] private Transform battleHudRoot;
    [SerializeField] private Transform mapHudRoot;
    [SerializeField] private Transform restHudRoot;
    private Transform boundHudRoot;
    private readonly PartySlotView[] battleHudSlots = new PartySlotView[PartySlotCount];
    private readonly PartySlotView[] mapHudSlots = new PartySlotView[PartySlotCount];
    private readonly PartySlotView[] restHudSlots = new PartySlotView[PartySlotCount];
    private PartySlotView[] partySlots = new PartySlotView[PartySlotCount];
    private bool partyHudDirty;
    private readonly CharacterRuntimeData[] partyRuntimes = new CharacterRuntimeData[PartySlotCount];
    private readonly BattleCharacterSelectTarget[] partySelectTargets = new BattleCharacterSelectTarget[PartySlotCount];
    private readonly Image[] partySelectIcons = new Image[PartySlotCount];
    private readonly Image[] partySelectIconColorSources = new Image[PartySlotCount];
    private readonly Color[] partySelectIconOriginalColors = new Color[PartySlotCount];
    private readonly GameObject[] partySelectNoneIcons = new GameObject[PartySlotCount];
    private BattleRoomLoader partyRoomLoader;

    [Header("Selected Character Rune Animation")]
    [SerializeField, Min(0f)] private float selectedRuneSlideDistance = 90f;
    [SerializeField, Min(0f)] private float selectedRuneSlideDuration = 0.25f;
    private readonly Coroutine[] runeSlideCoroutines = new Coroutine[PartySlotCount];
    private readonly bool?[] runeSelectionStates = new bool?[PartySlotCount];


    private const float DefaultSkillCostFontSize = 40f;
    private const float MoveSkillCostFontSize = 25f;
    private static readonly Color32 ManaResourceColor = new Color32(0x33, 0x6F, 0xC5, 0xFF);
    private static readonly Color32 HpResourceColor = new Color32(0xD0, 0x36, 0x36, 0xFF);

    // 도감의 레어도 구분처럼 BattleCharacterPanel에서도 기본적으로 서로 다른 색이 보이도록 하는 fallback입니다.
    // Inspector에서 색을 별도로 지정했다면 그 값을 우선 사용합니다.

    [Header("Selection Content")]
    [Tooltip("캐릭터가 선택되었을 때 활성화되는 Character 루트입니다.")]
    private GameObject characterRoot;

    [Tooltip("몬스터가 선택되었을 때 활성화되는 Monster 루트입니다.")]
    private GameObject monsterRoot;

    private BattleMonsterInfoPanelUI monsterInfoPanelUI;

    [Header("Character")]
    private Image portraitImage;
    private TMP_Text characterNameText;

    [Header("Passive Skill")]
    private Image passiveIconImage;

    [Header("Passive Hover Info")]
    [Tooltip("패시브 아이콘에 마우스를 올렸을 때 표시되는 PassiveBack 오브젝트입니다.")]
    private GameObject passiveBack;

    [Tooltip("PassiveBack 안의 설명 텍스트입니다. 첫째 줄은 Regeneration, 둘째 줄은 패시브 Details를 표시합니다.")]
    private TMP_Text passiveText;

    [Header("Passive Hover Fade")]
    [Tooltip("PassiveBack이 나타나고 사라지는 데 걸리는 시간입니다.")]
    private float passiveHoverFadeDuration = 0.1f;

    private CanvasGroup passiveBackCanvasGroup;
    private Coroutine passiveHoverFadeCoroutine;

    [Header("HP")]
    private Image hpIconImage;
    private TMP_Text hpValueText;

    [Header("Cost")]
    private Image costIconImage;
    private TMP_Text costValueText;

    [Header("Armor")]
    private Image armorIconImage;
    private TMP_Text armorValueText;

    [Header("Cost Recovery")]
    private Image recoveryIconImage;
    private TMP_Text recoveryValueText;

    [System.Serializable]
    private class ActiveSkillDetail
    {
        public GameObject back;
        public Image icon;
        public TMP_Text amount;
        public GameObject entry01, entry02, entry03;
    }

    [SerializeField, Tooltip("Skill01, Skill02, Skill03, Ultimate 순서")]
    private ActiveSkillDetail[] activeSkillDetails = new ActiveSkillDetail[4];

    [Header("Skill List")]
    private Button skill01Button;
    private Image skill01IconImage;
    private TMP_Text skill01NameText;
    private Button skill02Button;
    private Image skill02IconImage;
    private TMP_Text skill02NameText;
    private Button skill03Button;
    private Image skill03IconImage;
    private TMP_Text skill03NameText;
    private Button skill04Button;
    private Image skill04IconImage;
    private TMP_Text skill04NameText;

    [Header("Battle Action Controllers")]
    [Tooltip("스킬 선택과 범위 미리보기를 처리하는 전투 타임라인 컨트롤러입니다.")]
    [SerializeField] private BattleTimelineController battleTimelineController;

    [Header("Keyboard Skill Range Preview")]
    [Tooltip("단축키로 즉시 예약한 스킬의 확정 범위를 표시하는 시간입니다.")]
    [SerializeField, Min(0f)] private float keyboardSkillRangePreviewDuration = 0.25f;

    [Tooltip("액티브 유물의 대상 선택을 처리하는 컨트롤러입니다.")]
    [SerializeField] private ActiveRelicTargetingController activeRelicTargetingController;
    [SerializeField] private BattleConsumablePanelUI consumablePanel;

    [Tooltip("플레이어 입력 가능 여부를 확인하는 전투 실행 컨트롤러입니다.")]
    [SerializeField] private BattleTurnExecutor turnExecutor;

    [Header("Move Button")]
    private Button moveButton;
    internal GameObject MoveFocusTarget => moveButton != null ? moveButton.gameObject : null;
    private Image moveIconImage;
    private TMP_Text moveNameText;

    [Header("Battle Utility Buttons")]
    [Tooltip("현재 선택 캐릭터의 방향을 반전해 현재 타임라인 슬롯에 예약합니다. 비어 있으면 Active/Flip을 자동 탐색합니다.")]
    [SerializeField] private Button flipButton;
    [SerializeField] private Button endButton;

    [Tooltip("마지막 플레이어 예약 행동을 취소합니다. 비어 있으면 BattleCharacterPanel/CancelButton을 탐색합니다.")]
    [SerializeField] private Button cancelButton;


    [Header("Item Button")]
    private Button itemButton;
    private Image itemIconImage;
    private Image itemBackImage;
    private Image itemLineImage;
    private TMP_Text itemValueText;

    [Header("Rune List")]
    private Image rune01Image;
    private Image rune02Image;
    private Image rune03Image;
    private Image rune04Image;
    private Image rune05Image;
    private Image rune06Image;

    [Header("Passive Relic List")]
    private Image relic01Image;
    private Image relic02Image;
    private Image relic03Image;
    private Image relic04Image;
    private Image relic05Image;
    private Image relic06Image;

    [Header("Erosion Relic Lock")]
    [SerializeField] private Sprite lockedRelicSlotSprite;
    [SerializeField] private Color lockedRelicSlotColor = new Color(0.72f, 0.72f, 0.78f, 1f);

    [Header("Skill Slot Visual")]
    [SerializeField] private Color skillNameColor = Color.white;
    [SerializeField] private Color emptySkillNameColor = new Color32(0x77, 0x77, 0x77, 0xFF);
    [SerializeField] private Color unavailableSkillColor = new Color32(0x55, 0x55, 0x55, 0xFF);
    [SerializeField] private string emptySkillName = "스킬 없음";

    private readonly Dictionary<Image, Color> skillSlotOriginalImageColors =
        new Dictionary<Image, Color>();
    private readonly Dictionary<TMP_Text, Color> skillSlotOriginalTextColors =
        new Dictionary<TMP_Text, Color>();

    [Header("Skill Info")]
    private Image skillInfoIconImage;
    private Image skillInfoRangeImage;
    private TMP_Text skillInfoNameText;

    [Header("Skill Info Rarity")]
    private Image skillInfoRarityImage;
    private TMP_Text skillInfoRarityText;
    [SerializeField] private Color commonRarityColor = Color.white;
    [SerializeField] private Color rareRarityColor = Color.white;
    [SerializeField] private Color epicRarityColor = Color.white;
    [SerializeField] private Color uniqueRarityColor = Color.white;
    [SerializeField] private Color exclusiveRarityColor = new Color(1f, 0.82f, 0.2f, 1f);

    [Header("Skill Info Cost")]
    private Image skillInfoCostIconImage;
    private TMP_Text skillInfoCostNameText;
    private TMP_Text skillInfoCostValueText;
    [SerializeField] private Sprite costResourceIcon;
    [SerializeField] private Sprite hpResourceIcon;
    [SerializeField] private Sprite uniqueResourceIcon;
    [SerializeField] private Sprite moveResourceIcon;
    // 씬에 배치된 이동 버튼 기본 아이콘. 캐릭터가 선택되지 않았을 때 표시합니다.
    private Sprite defaultMoveIcon;

    [Header("Skill Info Details")]
    private TMP_Text skillInfoTypeText;
    private TMP_Text skillInfoDetailsText;

    [Header("Skill Info Effects")]
    private GameObject skillEffect01;
    private TMP_Text skillEffect01Text;
    private TMP_Text skillEffect01Value;
    private GameObject skillEffect02;
    private TMP_Text skillEffect02Text;
    private TMP_Text skillEffect02Value;
    private GameObject skillEffect03;
    private TMP_Text skillEffect03Text;
    private TMP_Text skillEffect03Value;

    [Header("Skill Tooltip")]
    [SerializeField] private GameObject skillTooltipPrefab;
    [SerializeField] private GameObject skillTooltipPanel;
    [SerializeField] private GameObject gridEffectTooltipPrefab;
    internal GameObject GridEffectTooltipPrefab => gridEffectTooltipPrefab;
    [SerializeField] private TMP_Text skillTooltipNameText;
    [SerializeField] private TMP_Text skillTooltipTypeText;
    [SerializeField] private TMP_Text skillTooltipDetailText;
    [SerializeField] private Image skillTooltipRangeImage;
    [SerializeField] private Image skillTooltipResourceIconImage;
    [SerializeField] private TMP_Text skillTooltipResourceValueText;
    private TMP_Text skillTooltipDurationText;
    private TMP_Text skillTooltipResourceValueOriginalText;
    private float skillTooltipResourceValueOriginalFontSize;
    private bool skillTooltipResourceValueOriginalAutoSizing;
    private bool skillTooltipResourceValueStyleCaptured;
    [SerializeField] private Image skillTooltipLineImage;
    private readonly Image[] skillTooltipEntryBackImages = new Image[3];
    private static readonly Color32 SkillTooltipEntryUsedColor = new Color32(0xEE, 0xEE, 0xEE, 0xFF);
    private static readonly Color32 SkillTooltipEntryUnusedColor = new Color32(0x11, 0x11, 0x11, 0xFF);

    [Header("Skill Tooltip Resource Color")]
    [Tooltip("TooltipPanel의 Resources_Icon이 마나(Cost)를 사용할 때 적용할 색입니다. 알파값은 기존 값을 유지합니다.")]
    [SerializeField] private Color skillTooltipManaResourceColor = new Color32(0x33, 0x6F, 0xC5, 0xFF);
    [Tooltip("TooltipPanel의 Resources_Icon이 생명력(HP)을 사용할 때 적용할 색입니다. 알파값은 기존 값을 유지합니다.")]
    [SerializeField] private Color skillTooltipHpResourceColor = new Color32(0xD0, 0x36, 0x36, 0xFF);
    [Tooltip("마나/생명력 이외의 자원을 사용할 때 Resources_Icon에 적용할 색입니다. 알파값은 기존 값을 유지합니다.")]
    [SerializeField] private Color skillTooltipDefaultResourceColor = Color.white;

    [Header("Skill Tooltip Rarity Line Color")]
    [Tooltip("일반(Common) 스킬의 TooltipPanel/Background/Line 색입니다. 알파값은 기존 값을 유지합니다.")]
    [SerializeField] private Color skillTooltipCommonLineColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);
    [Tooltip("레어(Rare) 스킬의 TooltipPanel/Background/Line 색입니다. 알파값은 기존 값을 유지합니다.")]
    [SerializeField] private Color skillTooltipRareLineColor = Color.white;
    [Tooltip("에픽(Epic) 스킬의 TooltipPanel/Background/Line 색입니다. 알파값은 기존 값을 유지합니다.")]
    [SerializeField] private Color skillTooltipEpicLineColor = Color.white;
    [Tooltip("유니크(Unique) 스킬의 TooltipPanel/Background/Line 색입니다. 알파값은 기존 값을 유지합니다.")]
    [SerializeField] private Color skillTooltipUniqueLineColor = Color.white;
    [Tooltip("전용(Exclusive) 스킬의 TooltipPanel/Background/Line 색입니다. 알파값은 기존 값을 유지합니다.")]
    [SerializeField] private Color skillTooltipExclusiveLineColor = Color.white;
    [Tooltip("이동(Move) 스킬의 TooltipPanel/Background/Line 색입니다. 알파값은 기존 값을 유지합니다.")]
    [SerializeField] private Color skillTooltipMoveLineColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);

    [Header("Skill Tooltip Position")]
    [Tooltip("스킬 버튼을 찾을 수 없을 때 사용하는 툴팁 기준입니다. 비어 있으면 BattleCharacterPanel/Active를 사용합니다.")]
    [SerializeField] private RectTransform skillTooltipActiveAnchor;
    [Tooltip("현재 호버 중인 Skill01~03 또는 Ultimate 버튼의 중앙 상단에 적용할 X/Y 오프셋입니다.")]
    [FormerlySerializedAs("skillTooltipFixedPosition")]
    [SerializeField] private Vector2 skillTooltipActiveOffset = Vector2.zero;
    [Tooltip("각 캐릭터 Passive 슬롯의 오른쪽 위 모서리를 기준으로 하는 X/Y 오프셋입니다.")]
    [FormerlySerializedAs("skillTooltipButtonOffset")]
    [FormerlySerializedAs("skillTooltipCursorOffset")]
    [SerializeField] private Vector2 passiveTooltipButtonOffset = Vector2.zero;
    [Tooltip("TooltipPanel이 화면 밖으로 빠지지 않도록 확보할 X/Y 여백입니다.")]
    [SerializeField] private Vector2 skillTooltipScreenPadding = new Vector2(8f, 8f);

    [Header("Skill Effect Tooltip Position")]
    [Tooltip("스킬 효과 카드의 기준점입니다. 비어 있으면 스킬 툴팁 배경을 사용합니다.")]
    [SerializeField] private RectTransform skillEffectTooltipAnchor;
    [Tooltip("스킬 툴팁 배경의 오른쪽 위 모서리에 적용할 X/Y 오프셋입니다.")]
    [SerializeField] private Vector2 skillEffectTooltipOffset = Vector2.zero;
    [Tooltip("스킬/패시브 효과 툴팁 사이와 TooltipPanel 사이의 세로 간격입니다.")]
    [SerializeField, Min(0f)] private float skillEffectTooltipVerticalSpacing = 8f;

    [Header("Skill Tooltip Fade")]
    [Tooltip("TooltipPanel 페이드인 시간입니다.")]
    [SerializeField, Min(0f)] private float skillTooltipFadeInDuration = 0.12f;
    [Tooltip("TooltipPanel 페이드아웃 시간입니다.")]
    [SerializeField, Min(0f)] private float skillTooltipFadeOutDuration = 0.05f;

    private RectTransform skillTooltipRectTransform;
    private CanvasGroup skillTooltipCanvasGroup;
    private Coroutine skillTooltipFadeCoroutine;
    [Header("Skill Reservation Tooltip Feedback")]
    [Tooltip("스킬이 타임라인에 등록된 뒤 툴팁을 잠시 숨기는 시간입니다.")]
    [SerializeField, Min(0f)] private float skillReservationTooltipPause = 0.09f;
    private Coroutine skillReservationTooltipCoroutine;
    private bool skillReservationTooltipRestarting;
    private int pendingSkillReservationVersion = -1;
    private float pendingSkillReservationUntil;
    private Button pendingSkillReservationButton;
    private bool reservationResultReceived;
    private bool isSkillTooltipVisible;
    // TooltipPanel/Detail: effecticon links are hoverable descriptions.
    private UnitStatusEffectTooltipUI detailEffectTooltip;
    private readonly List<StatusEffectRuntimeData> detailEffectPreview = new List<StatusEffectRuntimeData>(1);

    // TooltipPanel은 실제 Back 영역과 버튼-패널 사이의 이동 경로로만 유지합니다.
    // 시간 기반 유예는 사용하지 않습니다.
    private RectTransform skillTooltipAnchor;
    private bool isPassiveSkillTooltip;
    private Button hoveredActiveSkillButton;

    [SerializeField] private GameObject hudArtifactTooltipPrefab;
    private RectTransform hudArtifactTooltip;
    private RectTransform hudArtifactFrame;
    private RectTransform hudArtifactOwner;
    private TMP_Text hudArtifactTitle;
    private TMP_Text hudArtifactDetail;
    private readonly List<UnitStatusEffectTooltipItemUI> hudArtifactEffects = new();

    [Header("Rune / Artifact Tooltip")]
    [Tooltip("BattleCharacterPanel/TooltipUI를 자동 탐색합니다.")]
    [SerializeField] private GameObject equipmentTooltipUI;
    [SerializeField] private UnitStatusEffectTooltipItemUI compoundEffectItemPrefab;
    private readonly List<UnitStatusEffectTooltipItemUI> compoundEffectItems = new();
    [SerializeField] private TMP_Text equipmentTooltipNameText;
    [SerializeField] private TMP_Text equipmentTooltipDetailText;
    [SerializeField] private Image equipmentTooltipLineImage;

    [Header("Rune / Artifact Tooltip Position")]
    [Tooltip("마우스를 올린 Move/Flip/Compound/유물/룬 버튼의 오른쪽 끝(세로 중앙)을 기준으로 한 TooltipUI의 X/Y 위치 오프셋입니다.")]
    [FormerlySerializedAs("equipmentTooltipCursorOffset")]
    [SerializeField] private Vector2 equipmentTooltipButtonOffset = new Vector2(40f, -40f);
    [Tooltip("TooltipUI가 화면 밖으로 빠지지 않도록 확보할 X/Y 여백입니다. TooltipPanel과 별도로 조절됩니다.")]
    [SerializeField] private Vector2 equipmentTooltipScreenPadding = new Vector2(8f, 8f);

    private RectTransform equipmentTooltipRectTransform;
    private CanvasGroup equipmentTooltipCanvasGroup;
    private Coroutine equipmentTooltipFadeCoroutine;
    private bool isEquipmentTooltipVisible;
    private RectTransform equipmentTooltipAnchor;
    private RectTransform topAlignedEquipmentTooltipAnchor;
    private RectTransform equipmentTooltipBackgroundRect;

    [Header("Panel Position Animation")]
    [Tooltip("전투 진행 중 패널이 내려가 있을 Y 위치입니다.")]
    [SerializeField] private float executionPositionY = BattleSceneController.HiddenPanelY;

    [Tooltip("플레이어가 행동을 예약할 때 패널이 올라올 Y 위치입니다.")]
    [SerializeField] private float reservationPositionY = BattleSceneController.VisiblePanelY;

    [Tooltip("켜면 패널과 BattleSlot이 기본적으로 예약 위치(위)에 있고, 턴엔드로 전투가 실행될 때만 내려갑니다. 끄면 기존처럼 기본 위치가 아래입니다.")]
    [SerializeField] private bool lowerOnlyDuringBattleExecution = true;

    [Header("Battle Slot Position Animation")]
    [Tooltip("BattleSlot 오브젝트의 RectTransform입니다.")]
    [SerializeField] private RectTransform battleSlotRectTransform;
    [SerializeField] private CanvasGroup[] timelineArrowGroups = Array.Empty<CanvasGroup>();
    private float timelineArrowAlpha;

    [Tooltip("전투방에 처음 입장했을 때 BattleSlot이 대기하는 Y 위치입니다.")]
    [SerializeField] private float battleSlotDefaultPositionY = 75f;

    [Tooltip("전투 진행 중 BattleSlot이 표시되는 Y 위치입니다.")]
    [SerializeField] private float battleSlotExecutionPositionY = 75f;

    [Tooltip("플레이어가 행동을 예약할 때 BattleSlot이 올라올 Y 위치입니다.")]
    [SerializeField] private float battleSlotReservationPositionY = 450f;

    [Tooltip("이벤트, 상점, 휴식, 지도, 보상에서 장식으로 표시되는 BattleSlot의 Y 위치입니다.")]
    [SerializeField] private float battleSlotDecorationPositionY = 425f;

    [Tooltip("전투방 입장 및 예약 단계에서 사용하는 BattleSlot 크기입니다.")]
    [SerializeField, Min(0f)] private float battleSlotNormalScale = 1f;

    [Tooltip("패널 위치가 이동하는 데 걸리는 시간입니다.")]
    [SerializeField, Min(0f)] private float panelMoveDuration = 0.25f;

    [SerializeField] private bool useUnscaledTimeForPanelMove = true;

    [Header("Battle Slot Move SFX")]
    [Tooltip("전투 종료 후 BattleSlot이 행동 예약 위치로 올라갈 때 SFX를 재생합니다.")]
    [SerializeField] private bool playBattleSlotUpSfx = true;

    [Tooltip("BattleSlot이 행동 예약 위치로 올라갈 때 재생할 SFX입니다.")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string battleSlotUpSfxId;

    [Tooltip("BattleSlot 상승 SFX 볼륨 배율입니다.")]
    [SerializeField, Range(0f, 1f)] private float battleSlotUpSfxVolume = 1f;

    [Tooltip("전투 진행 시작 시 BattleSlot이 실행 위치로 내려갈 때 SFX를 재생합니다.")]
    [SerializeField] private bool playBattleSlotDownSfx = true;

    [Tooltip("BattleSlot이 실행 위치로 내려갈 때 재생할 SFX입니다.")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string battleSlotDownSfxId;

    [Tooltip("BattleSlot 하강 SFX 볼륨 배율입니다.")]
    [SerializeField, Range(0f, 1f)] private float battleSlotDownSfxVolume = 1f;

    [Header("Battle Slot SFX Duplicate Prevention")]
    [Tooltip("동일한 SFX ID를 다시 재생할 수 있기까지의 최소 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float battleSlotSfxCooldown = 1f;
    private readonly Dictionary<string, float> lastBattleSlotSfxPlayTimes = new(StringComparer.Ordinal);


    [Header("Number Change Animation")]
    [Tooltip("현재 표시값에서 변경된 값까지 숫자가 변하는 시간입니다.")]
    private float numberChangeDuration = 0.2f;

    [Header("Status Effects")]
    [Tooltip("상태효과 아이콘이 생성될 부모 오브젝트입니다.")]
    private RectTransform statusEffectListRoot;

    [Tooltip("기존 StatusEffectIcon 프리팹입니다.")]
    [SerializeField] private StatusEffectIcon statusEffectIconPrefab;

    public StatusEffectIcon StatusEffectIconPrefab => statusEffectIconPrefab;

    [Tooltip("한 줄에 표시할 상태효과 아이콘 수입니다.")]
    private int statusEffectColumnCount = 6;

    [Tooltip("상태효과 아이콘 한 칸의 크기입니다.")]
    private Vector2 statusEffectCellSize = new Vector2(40f, 40f);

    [Tooltip("상태효과 아이콘 사이 간격입니다.")]
    private Vector2 statusEffectSpacing = new Vector2(4f, 4f);

    [Header("Unique Resource Slots")]
    [Tooltip("Resource01 오브젝트")]
    private GameObject resource01;

    [Tooltip("Resource02 오브젝트")]
    private GameObject resource02;

    [Tooltip("Resource03 오브젝트")]
    private GameObject resource03;

    [Tooltip("Resource04 오브젝트")]
    private GameObject resource04;

    [Tooltip("Resource05 오브젝트")]
    private GameObject resource05;

    private CharacterRuntimeData boundRuntime;
    private CharacterMasterData boundMaster;
    private ActiveRelicService activeRelicService;
    private readonly List<StatusEffectIcon> spawnedStatusEffectIcons = new();

    private Coroutine numberChangeCoroutine;
    private Coroutine panelMoveCoroutine;
    private Coroutine selectionPanelRefreshCoroutine;
    private bool isBattleExecutionInProgress;
    private bool isMonsterInfoSelectionActive;
    private bool restoreHudAfterMonsterInfoClosed;
    private RectTransform panelRectTransform;
    [SerializeField] private RectTransform battleSectionRect;
    private bool hasDisplayedStats;
    private int displayedHp;
    private int displayedCost;
    private int displayedArmor;
    private int displayedRecovery;
    private int displayedResource;

    private int lastPreviewHp = int.MinValue;
    private int lastPreviewCost = int.MinValue;
    private int lastPreviewShield = int.MinValue;
    private int lastPreviewResource = int.MinValue;
    private int lastPreviewTimelineSlotIndex = int.MinValue;
    private int lastPreviewReservationVersion = int.MinValue;
    private SkillMasterData displayedSkillInfoData;
    private SkillDetailNumericLinkHandler skillDetailsNumericLinkHandler;
    private string hoveredSkillDetailsLinkId = string.Empty;
    private int lastMaxHp = int.MinValue;
    private int lastMaxCost = int.MinValue;
    private int lastMaxResource = int.MinValue;
    private int lastRecovery = int.MinValue;
    private int lastStatusEffectHash = int.MinValue;
    private int lastSkillLoadoutHash = int.MinValue;
    private int lastRuneLoadoutHash = int.MinValue;
    private int lastPassiveRelicLoadoutHash = int.MinValue;

    private bool hasSkillInfoRarityDefaultColors;
    private Color skillInfoRarityDefaultTextColor = Color.white;
    private Color skillInfoRarityDefaultImageColor = Color.white;

    public CharacterRuntimeData BoundRuntime => boundRuntime;

    /// <summary>
    /// 캐릭터 행동 예약 패널이 예약 위치까지 완전히 올라온 상태인지 반환합니다.
    /// 이동 스킬 자동 선택은 이 값이 true가 된 뒤에만 진행합니다.
    /// </summary>
    public bool IsAtReservationPosition
    {
        get
        {
            if (panelRectTransform == null)
                panelRectTransform = battleSectionRect;

            if (panelRectTransform == null)
                return false;

            return panelMoveCoroutine == null &&
                   Mathf.Abs(panelRectTransform.anchoredPosition.y - reservationPositionY) <= 0.01f;
        }
    }

    /// <summary>
    /// 캐릭터 선택이 해제되어 BattleCharacterPanel과 BattleSlot이 모두
    /// 아래쪽 기본 위치까지 이동을 완료했는지 반환합니다.
    /// 몬스터 정보 패널은 이 값이 true가 된 뒤에 표시됩니다.
    /// </summary>
    public bool IsAtDefaultPosition
    {
        get
        {
            if (panelRectTransform == null)
                panelRectTransform = battleSectionRect;

            if (panelRectTransform == null || panelMoveCoroutine != null)
                return false;

            bool panelAtDefault =
                Mathf.Abs(panelRectTransform.anchoredPosition.y - executionPositionY) <= 0.01f;

            bool battleSlotAtDefault = battleSlotRectTransform == null ||
                Mathf.Abs(battleSlotRectTransform.anchoredPosition.y - battleSlotDefaultPositionY) <= 0.01f;

            return panelAtDefault && battleSlotAtDefault;
        }
    }

    private void Awake()
    {
        // Keep the shared MainPanel fixed. Battle owns the combat movement.
        if (battleSlotRectTransform == null)
            battleSlotRectTransform = transform.Find("BattleSlot") as RectTransform;
        if (battleSectionRect == null)
            battleSectionRect = transform.Find("Battle") as RectTransform;
        if (battleHudRoot == null) battleHudRoot = transform.Find("Battle/CharHUD") ?? transform.Find("CharHUD");
        if (mapHudRoot == null) mapHudRoot = transform.Find("Map/MapSelect/CharHUD") ?? transform.Find("Map/CharHUD");
        if (restHudRoot == null) restHudRoot = transform.Find("Rest/CharHUD");
        panelRectTransform = battleSectionRect;
        ResolveSelectionContentReferences();
        ResolvePartyReferences();
        RefreshPartyFromRuntimeStore();
        RegisterSkillButtonListeners();
        RegisterMoveAndItemButtonListeners();
        EnsureSkillButtonHoverEffects();
        EnsureMoveAndItemButtonHoverEffects();
        EnsureTimelineSkillDragSources();
        ResolveSkillTooltipReferences();
        ResolveEquipmentTooltipReferences();
        HideSkillTooltip();
        HideEquipmentTooltipImmediate();
        BindReservationHistoryButtons();
    }

    private void OnEnable()
    {
        BattleTurnExecutor.BattleExecutionStarted -= HandleBattleExecutionStarted;
        BattleTurnExecutor.BattleExecutionStarted += HandleBattleExecutionStarted;
        BattleTurnExecutor.PlayerTurnReturned -= HandlePlayerTurnReturned;
        BattleTurnExecutor.PlayerTurnReturned += HandlePlayerTurnReturned;
        BattleResultChecker.BattleFinished -= HandleBattleFinished;
        BattleResultChecker.BattleFinished += HandleBattleFinished;
        BattleTimelineController.CharacterSelectionChanged -= HandleCharacterSelectionChanged;
        BattleTimelineController.CharacterSelectionChanged += HandleCharacterSelectionChanged;
        MonsterUnit.MonsterInfoSelectionChanged -= HandleMonsterInfoSelectionChanged;
        MonsterUnit.MonsterInfoSelectionChanged += HandleMonsterInfoSelectionChanged;
        BattleSceneController.BattleRoomIntroStarted -= HandleBattleRoomIntroStarted;
        BattleSceneController.BattleRoomIntroStarted += HandleBattleRoomIntroStarted;
        BattleTimelineController.CharacterSelectionLocked = showingRewardBag;
        BattleSceneController.BattleRoomIntroCompleted -= HandleBattleRoomIntroCompleted;
        BattleSceneController.BattleRoomIntroCompleted += HandleBattleRoomIntroCompleted;
        BattleMapIntroText.IntroStarted -= HandleBattleMapIntroStarted;
        BattleMapIntroText.IntroStarted += HandleBattleMapIntroStarted;
        BattleMapIntroText.IntroCompleted -= HandleBattleMapIntroCompleted;
        BattleMapIntroText.IntroCompleted += HandleBattleMapIntroCompleted;
        SkillDetailNumericLinkHandler.DetailedModeChanged -= HandleSkillDetailsDetailedModeChanged;
        SkillDetailNumericLinkHandler.DetailedModeChanged += HandleSkillDetailsDetailedModeChanged;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= HandleLocaleTableReady;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady += HandleLocaleTableReady;
        BattleKeyboardShortcutBindings.Changed -= HandleShortcutBindingChanged;
        BattleKeyboardShortcutBindings.Changed += HandleShortcutBindingChanged;

        ResolvePartyReferences();
        RefreshPartyFromRuntimeStore();
        // A disabled HUD may have missed LocaleTableReady with the same party.
        RefreshPartyNames();
        RefreshPartySelectPortraits(battleTimelineController != null ? battleTimelineController.SelectedCharacter : null);
        ApplyCurrentBattlePhasePositionImmediate();
        BindReservationHistoryButtons();
        ResolveShortcutKeyLabels();
        RefreshShortcutKeyLabels();
        RefreshActionButtonLabels();
    }

    private void OnDestroy()
    {
        UnregisterSkillButtonListeners();
        UnregisterMoveAndItemButtonListeners();
        UnbindReservationHistoryButtons();
    }

    private void OnDisable()
    {
        SetGamepadStatusPreview(false);
        UnbindReservationHistoryButtons();
        if (skillReservationTooltipCoroutine != null)
            StopCoroutine(skillReservationTooltipCoroutine);
        skillReservationTooltipCoroutine = null;
        skillReservationTooltipRestarting = false;
        pendingSkillReservationVersion = -1;
        pendingSkillReservationButton = null;
        skillEffectTooltipReadyFrame = -1;
        HideSkillDetailEffectHover();
        isSkillTooltipVisible = false; for (int i = 0; i < PartySlotCount; i++)
        {
            if (runeSlideCoroutines[i] != null)
            {
                StopCoroutine(runeSlideCoroutines[i]);
                runeSlideCoroutines[i] = null;
            }
            runeSelectionStates[i] = null;
            PartySlotView slot = partySlots[i];
            if (slot != null)
            {
                if (slot.Root != null)
                    slot.Root.localScale = slot.NormalScale;
                slot.ScaleTarget = slot.NormalScale;
                if (slot.SelectionVfxFadeCoroutine != null)
                {
                    StopCoroutine(slot.SelectionVfxFadeCoroutine);
                    slot.SelectionVfxFadeCoroutine = null;
                }
                if (slot.SelectionVfxCanvasGroup != null)
                    slot.SelectionVfxCanvasGroup.alpha = 0f;
                if (slot.SelectionVfx != null)
                    slot.SelectionVfx.SetActive(false);
            }
        }
        isSkillTooltipVisible = false;
        if (skillTooltipFadeCoroutine != null)
        {
            StopCoroutine(skillTooltipFadeCoroutine);
            skillTooltipFadeCoroutine = null;
        }
        if (skillTooltipCanvasGroup != null)
            skillTooltipCanvasGroup.alpha = 0f;
        if (skillTooltipPanel != null)
            skillTooltipPanel.SetActive(false);

        isEquipmentTooltipVisible = false;
        if (equipmentTooltipFadeCoroutine != null)
        {
            StopCoroutine(equipmentTooltipFadeCoroutine);
            equipmentTooltipFadeCoroutine = null;
        }
        if (equipmentTooltipCanvasGroup != null)
            equipmentTooltipCanvasGroup.alpha = 0f;
        if (equipmentTooltipUI != null)
            equipmentTooltipUI.SetActive(false);

        if (selectionPanelRefreshCoroutine != null)
        {
            StopCoroutine(selectionPanelRefreshCoroutine);
            selectionPanelRefreshCoroutine = null;
        }

        BattleTurnExecutor.BattleExecutionStarted -= HandleBattleExecutionStarted;
        BattleTurnExecutor.PlayerTurnReturned -= HandlePlayerTurnReturned;
        BattleResultChecker.BattleFinished -= HandleBattleFinished;
        BattleTimelineController.CharacterSelectionChanged -= HandleCharacterSelectionChanged;
        MonsterUnit.MonsterInfoSelectionChanged -= HandleMonsterInfoSelectionChanged;
        BattleSceneController.BattleRoomIntroStarted -= HandleBattleRoomIntroStarted;
        BattleSceneController.BattleRoomIntroCompleted -= HandleBattleRoomIntroCompleted;
        BattleTimelineController.CharacterSelectionLocked = false;
        BattleMapIntroText.IntroStarted -= HandleBattleMapIntroStarted;
        BattleMapIntroText.IntroCompleted -= HandleBattleMapIntroCompleted;
        SkillDetailNumericLinkHandler.DetailedModeChanged -= HandleSkillDetailsDetailedModeChanged;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= HandleLocaleTableReady;
        BattleKeyboardShortcutBindings.Changed -= HandleShortcutBindingChanged;

        StopNumberChangeCoroutine();
        StopPanelMoveCoroutine();
        SetTimelineArrowVisibility(0f, false);
        hasDisplayedStats = false;
    }

    private void HandleShortcutBindingChanged(BattleShortcutAction _) => RefreshShortcutKeyLabels();

    private void ResolveShortcutKeyLabels()
    {
        shortcutKeyLabels.Clear();
        BindShortcutKeyLabel(moveButton?.transform, BattleShortcutAction.Move);
        BindShortcutKeyLabel(flipButton?.transform, BattleShortcutAction.Flip);
        itemButton?.transform.Find("Key")?.gameObject.SetActive(false);
        BindShortcutKeyLabel(cancelButton?.transform, BattleShortcutAction.Undo);
        BindShortcutKeyLabel(endButton?.transform, BattleShortcutAction.EndTurn);
        BindShortcutKeyLabel(skill01Button?.transform, BattleShortcutAction.Skill01);
        BindShortcutKeyLabel(skill02Button?.transform, BattleShortcutAction.Skill02);
        BindShortcutKeyLabel(skill03Button?.transform, BattleShortcutAction.Skill03);
        BindShortcutKeyLabel(skill04Button?.transform, BattleShortcutAction.Skill04);
        BindShortcutKeyLabel(battleSlotRectTransform?.Find("Button_L"), BattleShortcutAction.TimelineLeft);
        BindShortcutKeyLabel(battleSlotRectTransform?.Find("Button_R"), BattleShortcutAction.TimelineRight);

        for (int i = 0; i < PartySlotCount && i < partyChoiceImages.Length; i++)
            BindShortcutKeyLabel(partyChoiceImages[i]?.transform, BattleKeyboardShortcutBindings.GetCharacterAction(i));

        // 지도와 휴식 HUD로 전환해도 전투 단축키는 전투 HUD에 연결해 둔다.
        for (int i = 0; i < PartySlotCount; i++)
        {
            Transform choice = battleHudRoot?.Find($"Char0{i + 1}/Choice") ?? FindPath(partySlots[i]?.Root, "Choice");
            BindShortcutKeyLabel(choice, BattleKeyboardShortcutBindings.GetCharacterAction(i));
        }
    }

    private void BindShortcutKeyLabel(Transform root, BattleShortcutAction action)
    {
        TMP_Text label = root?.Find("Key/KeyText")?.GetComponent<TMP_Text>();
        if (label != null)
            shortcutKeyLabels[label] = action;
    }

    private void RefreshShortcutKeyLabels()
    {
        hintsDuringExecution = isBattleExecutionInProgress;
        bool usingGamepad = GamepadNavigationRouter.UsingGamepad;
        bool hideGamepadHints = usingGamepad && GamepadNavigationRouter.AreControlHintsSuppressed;
        var pad = UnityEngine.InputSystem.Gamepad.current;
        var profile = GamepadNavigationRouter.ActiveProfile;
        foreach (KeyValuePair<TMP_Text, BattleShortcutAction> pair in shortcutKeyLabels)
        {
            if (pair.Key == null) continue;
            LocalizedTMPText.ProtectDynamicOwnership(pair.Key);
            bool timelineLeft = pair.Value == BattleShortcutAction.TimelineLeft;
            bool timelineArrow = timelineLeft || pair.Value == BattleShortcutAction.TimelineRight;
            bool showKey = !isBattleExecutionInProgress && !hideGamepadHints &&
                (pair.Value != BattleShortcutAction.EndTurn || !usingGamepad);
            GameObject keyGroup = pair.Key.transform.parent.gameObject;
            if (keyGroup.activeSelf != showKey) keyGroup.SetActive(showKey);

            string label = usingGamepad ? string.Empty : BattleKeyboardShortcutBindings.GetDisplayName(pair.Value);
            int partyIndex = (int)pair.Value - (int)BattleShortcutAction.Character01;
            if (partyIndex >= 0 && partyIndex < PartySlotCount)
            {
                Texture2D texture = usingGamepad && profile != null ? profile.PartyDirection(pad, profile.PartyDirectionIndex(partyIndex)) : null;
                Transform icon = keyGroup.transform.Find("PartyDirection");
                if (texture != null && icon == null)
                {
                    var image = new GameObject("PartyDirection", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                    image.gameObject.layer = pair.Key.gameObject.layer;
                    image.raycastTarget = false;
                    image.rectTransform.SetParent(keyGroup.transform, false);
                    image.rectTransform.anchoredPosition = pair.Key.rectTransform.localPosition;
                    image.rectTransform.sizeDelta = new Vector2(26f, 26f);
                    icon = image.transform;
                }
                if (icon != null)
                {
                    icon.gameObject.SetActive(texture != null);
                    if (texture != null) icon.GetComponent<RawImage>().texture = texture;
                }
                if (usingGamepad && texture == null && profile != null)
                {
                    profile.ApplyIcons(pair.Key, pad);
                    var binding = profile.PartyButton(partyIndex);
                    label = binding == GamepadControlProfile.Unassigned ? string.Empty : profile.Icon(binding, pad);
                }
            }
            if (usingGamepad && timelineArrow)
            {
                GamepadButton button = timelineLeft ? GamepadButton.LeftShoulder : GamepadButton.RightShoulder;
                if (profile != null) profile.ApplyIcons(pair.Key, pad);
                label = profile != null ? profile.Icon(button, pad) : timelineLeft ? "LB" : "RB";
            }
            if (pair.Key.text == label) continue;
            pair.Key.text = label;
            pair.Key.ForceMeshUpdate();
        }
    }

    private void HandleBattleExecutionStarted()
    {
        battleSlotLoweredByExecution = true;
        isBattleExecutionInProgress = true;
        RefreshShortcutKeyLabels();
        MovePanelToY(executionPositionY);
    }

    private void HandlePlayerTurnReturned()
    {
        if (battleFinished) return;
        isBattleExecutionInProgress = false;
        RefreshShortcutKeyLabels();

        if (IsIntroBlockingPanel())
            return;

        if (BattleResultChecker.Instance != null && BattleResultChecker.Instance.BattleEnded)
        {
            SetPanelAndBattleSlotDefaultImmediate();
            return;
        }

        EnsureBattleTimelineController();

        if (!HasAnyInfoSelection())
        {
            MovePanelAndBattleSlotToDefault();
            return;
        }

        MoveBattleSlotToDefaultThenReservation();
    }

    private bool battleSlotLoweredByExecution;
    private bool battleFinished;
    private bool showingRewardBag;
    private bool endButtonWasActive;
    private CharacterRuntimeData rewardPreview;
    internal bool IsShowingRewardBag => showingRewardBag;

    internal void PreviewRewardSkills()
    {
        if (!showingRewardBag) return;
        RefreshPartyFromRuntimeStore();
        if (rewardPreview == null)
            rewardPreview = Array.Find(partyRuntimes, member => member != null && !member.IsDead)
                ?? Array.Find(partyRuntimes, member => member != null);
        Bind(rewardPreview);
        RefreshPartySelectPortraits(rewardPreview);
    }

    internal void SetRewardBagVisible(bool visible)
    {
        if (showingRewardBag == visible) return;
        showingRewardBag = visible;
        rewardPreview = null;
        BattleTimelineController.CharacterSelectionLocked = visible;
        if (endButton != null)
        {
            if (visible) endButtonWasActive = endButton.gameObject.activeSelf;
            endButton.gameObject.SetActive(!visible && endButtonWasActive);
        }
        StopSelectionPanelPositionRefresh();
        StopPanelMoveCoroutine();
        isBattleExecutionInProgress = false;
        if (visible)
        {
            EnsureBattleTimelineController();
            battleTimelineController?.ClearCharacterSelection();
            RefreshPartySelectPortraits(null);
        }

        BattleHudTabGroup tabs = GetComponent<BattleHudTabGroup>();
        if (tabs != null)
        {
            // The battle HUD uses the same tab order as the gamepad controls.
            tabs.Locked = false;
            if (visible) tabs.SetTabVisible(1, true);
            tabs.Show(visible ? 1 : 0);
        }
        if (visible)
            BattleBagPanelUI.RefreshAll();
    }

    private void HandleBattleFinished()
    {
        // Rewards can open several seconds after the final action.
        battleSlotLoweredByExecution = false;
        battleFinished = true;
        isBattleExecutionInProgress = false;
        StopSelectionPanelPositionRefresh();
        SetTimelineArrowVisibility(0f, false);
        if (battleSlotRectTransform != null)
            battleSlotRectTransform.GetComponentInChildren<BattleTimelineBarUI>(true)?.SetCombatSlotsVisible(false);
        MovePanelToY(reservationPositionY);
    }

    private void HandleCharacterSelectionChanged(CharacterRuntimeData runtimeData)
    {
        ResolveSelectionContentReferences();

        if (runtimeData != null)
        {
            if (boundRuntime != runtimeData)
                Bind(runtimeData);
            else
                Refresh();
        }

        RefreshPartySelectPortraits(runtimeData);
        ScheduleSelectionPanelPositionRefresh();
    }

    private void HandleMonsterInfoSelectionChanged(MonsterUnit monster)
    {
        // 몬스터 클릭 상태는 HUD의 monster 탭으로 보여 주므로, 몬스터 선택으로 HUD 위치를 바꾸지 않습니다.
        isMonsterInfoSelectionActive = false;
        restoreHudAfterMonsterInfoClosed = false;
        return;
#pragma warning disable CS0162 // 예전 몬스터 정보 HUD 이동 코드는 참고용으로 남겨 둡니다.
        isMonsterInfoSelectionActive = monster != null;
        StopSelectionPanelPositionRefresh();

        if (isMonsterInfoSelectionActive)
        {
            restoreHudAfterMonsterInfoClosed = false;
            ApplyMonsterInfoHudPosition(monsterInfoOpen: true);
            return;
        }

        restoreHudAfterMonsterInfoClosed = true;
        ScheduleSelectionPanelPositionRefresh();
    }
#pragma warning restore CS0162

    private void StopSelectionPanelPositionRefresh()
    {
        if (selectionPanelRefreshCoroutine == null)
            return;

        StopCoroutine(selectionPanelRefreshCoroutine);
        selectionPanelRefreshCoroutine = null;
    }

    private void ScheduleSelectionPanelPositionRefresh()
    {
        if (battleFinished || showingRewardBag) return;
        if (!isActiveAndEnabled)
            return;

        if (selectionPanelRefreshCoroutine != null)
            return;

        selectionPanelRefreshCoroutine = StartCoroutine(RefreshSelectionPanelPositionNextFrame());
    }

    private IEnumerator RefreshSelectionPanelPositionNextFrame()
    {
        // 캐릭터 <-> 몬스터 전환 시 같은 클릭에서 선택 해제/선택 이벤트가 연속으로 발생할 수 있습니다.
        // 한 프레임 뒤 최종 선택 상태만 보고 패널 위치를 결정해 중간에 내려갔다 올라오는 움직임을 막습니다.
        yield return null;
        selectionPanelRefreshCoroutine = null;
        RefreshSelectionPanelPosition();
    }

    private void RefreshSelectionPanelPosition()
    {
        if (isMonsterInfoSelectionActive)
            return;

        if (restoreHudAfterMonsterInfoClosed)
        {
            restoreHudAfterMonsterInfoClosed = false;
            ApplyMonsterInfoHudPosition(monsterInfoOpen: false);
            return;
        }

        if (isBattleExecutionInProgress || IsIntroBlockingPanel())
            return;

        if (BattleResultChecker.Instance != null && BattleResultChecker.Instance.BattleEnded)
        {
            SetPanelAndBattleSlotDefaultImmediate();
            return;
        }

        if (!HasAnyInfoSelection())
        {
            // 캐릭터 선택 해제만으로 BattleCharacterPanel/BattleSlot을 내리지 않습니다.
            // 실제 전투 실행 또는 턴 전환에서만 패널 위치를 변경합니다.
            return;
        }

        EnsureTurnExecutor();

        if (turnExecutor != null && turnExecutor.CanAcceptPlayerInput)
            MovePanelToY(reservationPositionY);
    }

    private void ApplyMonsterInfoHudPosition(bool monsterInfoOpen)
    {
        EnsureTurnExecutor();

        BattleHudMonsterInfoPosition target = BattleMonsterInfoHudPositionPolicy.Resolve(
            monsterInfoOpen,
            turnExecutor != null && turnExecutor.CanAcceptPlayerInput,
            IsIntroBlockingPanel(),
            BattleResultChecker.Instance != null && BattleResultChecker.Instance.BattleEnded);

        if (target == BattleHudMonsterInfoPosition.Up)
            MovePanelToY(reservationPositionY);
        else
            MovePanelAndBattleSlotToDefault(returnCameraToDefault: !monsterInfoOpen);
    }

    private bool HasAnyInfoSelection()
    {
        EnsureBattleTimelineController();

        // BattleCharacterPanel/BattleSlot은 오직 플레이어 캐릭터가 선택되어 있을 때만
        // 예약 위치로 올라옵니다. 몬스터 정보 선택은 별도의 MonsterInfoPanel에서
        // 처리하므로 캐릭터 선택으로 취급하지 않습니다.
        return battleTimelineController != null &&
               battleTimelineController.SelectedCharacter != null;
    }

    private void ResolveSelectionContentReferences()
    {
        // 기존 Character/Monster 루트는 제거되었습니다.
        // 현재 BattleCharacterPanel은 Char01~03/Char_Select와 Active만 사용합니다.
        ResolveNewActiveReferences();
        ResolveSkillTooltipReferences();
        ResolveEquipmentTooltipReferences();
    }

    private void ResolveEquipmentTooltipReferences()
    {
        if (equipmentTooltipUI == null)
        {
            Transform tooltip = FindDirectChild(transform, "TooltipUI");
            if (tooltip != null)
                equipmentTooltipUI = tooltip.gameObject;
        }

        if (equipmentTooltipUI == null)
            return;

        Transform tooltipRoot = equipmentTooltipUI.transform;
        if (equipmentTooltipNameText == null)
            equipmentTooltipNameText = FindChildComponent<TMP_Text>(tooltipRoot, "Name");
        if (equipmentTooltipDetailText == null)
            equipmentTooltipDetailText = FindChildComponent<TMP_Text>(tooltipRoot, "Detail");

        if (equipmentTooltipBackgroundRect == null)
            equipmentTooltipBackgroundRect = FindDirectChild(tooltipRoot, "Background") as RectTransform;

        if (equipmentTooltipLineImage == null)
        {
            Transform line = equipmentTooltipBackgroundRect != null
                ? FindDirectChild(equipmentTooltipBackgroundRect, "Line")
                : null;
            if (line != null)
                equipmentTooltipLineImage = line.GetComponent<Image>();
        }

        if (equipmentTooltipRectTransform == null)
            equipmentTooltipRectTransform = equipmentTooltipUI.GetComponent<RectTransform>();

        if (equipmentTooltipCanvasGroup == null)
            equipmentTooltipCanvasGroup = equipmentTooltipUI.GetComponent<CanvasGroup>();
        if (equipmentTooltipCanvasGroup == null)
            equipmentTooltipCanvasGroup = equipmentTooltipUI.AddComponent<CanvasGroup>();

        equipmentTooltipCanvasGroup.interactable = false;
        equipmentTooltipCanvasGroup.blocksRaycasts = false;
    }

    private void ResolveSkillTooltipReferences()
    {
        if (skillTooltipPanel == null)
        {
            if (skillTooltipPrefab != null && Application.isPlaying)
            {
                skillTooltipPanel = Instantiate(skillTooltipPrefab, transform, false);
                skillTooltipPanel.SetActive(false);
            }
            Transform tooltip = skillTooltipPanel == null ? FindDirectChild(transform, "TooltipPanel") : null;
            if (tooltip != null)
                skillTooltipPanel = tooltip.gameObject;
        }

        if (skillTooltipPanel == null)
            return;

        Transform tooltipRoot = skillTooltipPanel.transform;

        // Entry_Slot의 Back 이미지를 탐색합니다. 세 칸 모두 표시하고 색상만 변경합니다.
        Transform entryRoot = FindDirectChild(tooltipRoot, "Entry_Slot");
        for (int i = 0; i < skillTooltipEntryBackImages.Length; i++)
        {
            Transform entry = entryRoot != null ? FindDirectChild(entryRoot, "Entry0" + (i + 1)) : null;
            Transform back = entry != null ? FindDirectChild(entry, "Back") : null;
            skillTooltipEntryBackImages[i] = back != null ? back.GetComponent<Image>() : null;
        }

        if (skillTooltipNameText == null)
            skillTooltipNameText = FindChildComponent<TMP_Text>(tooltipRoot, "NameText")
                ?? FindChildComponent<TMP_Text>(tooltipRoot, "Name");

        if (skillTooltipTypeText == null)
        {
            Transform typeRoot = FindDirectChild(tooltipRoot, "Type");
            if (typeRoot != null)
                skillTooltipTypeText = FindChildComponent<TMP_Text>(typeRoot, "Type_text");
        }

        if (skillTooltipDetailText == null)
            skillTooltipDetailText = FindChildComponent<TMP_Text>(tooltipRoot, "DescriptionText")
                ?? FindChildComponent<TMP_Text>(tooltipRoot, "Detail");

        LocalizedTMPText.ProtectDynamicOwnership(skillTooltipNameText);
        LocalizedTMPText.ProtectDynamicOwnership(skillTooltipTypeText);

        LocalizedTMPText.ProtectDynamicOwnership(skillTooltipDetailText);

        if (skillTooltipRangeImage == null)
        {
            Transform range = FindDirectChild(tooltipRoot, "Range");
            if (range != null)
                skillTooltipRangeImage = range.GetComponent<Image>();
        }

        if (skillTooltipResourceIconImage == null)
        {
            Transform resourceIcon = FindDirectChild(tooltipRoot, "Resources_Image")
                ?? FindDirectChild(tooltipRoot, "Resources_Icon");
            if (resourceIcon != null)
                skillTooltipResourceIconImage = resourceIcon.GetComponent<Image>();
        }

        if (skillTooltipResourceValueText == null)
            skillTooltipResourceValueText = FindChildComponent<TMP_Text>(tooltipRoot, "Resources_Text")
                ?? FindChildComponent<TMP_Text>(tooltipRoot, "Resources_Value");

        if (skillTooltipDurationText == null)
            skillTooltipDurationText = FindChildComponent<TMP_Text>(tooltipRoot, "Duration_Text");

        LocalizedTMPText.ProtectDynamicOwnership(skillTooltipResourceValueText);
        LocalizedTMPText.ProtectDynamicOwnership(skillTooltipDurationText);

        // 일반 스킬에서 사용할 기본 글자 크기와 자동 크기 설정을 보존합니다.
        if (skillTooltipResourceValueText != null &&
            (!skillTooltipResourceValueStyleCaptured ||
             skillTooltipResourceValueOriginalText != skillTooltipResourceValueText))
        {
            skillTooltipResourceValueOriginalText = skillTooltipResourceValueText;
            skillTooltipResourceValueOriginalFontSize = skillTooltipResourceValueText.fontSize;
            skillTooltipResourceValueOriginalAutoSizing = skillTooltipResourceValueText.enableAutoSizing;
            skillTooltipResourceValueStyleCaptured = true;
        }

        if (skillTooltipLineImage == null)
        {
            Transform backgroundRoot = FindDirectChild(tooltipRoot, "Background");
            if (backgroundRoot != null)
            {
                Transform line = FindDirectChild(backgroundRoot, "Line");
                if (line != null)
                    skillTooltipLineImage = line.GetComponent<Image>();
            }
        }

        if (skillTooltipRectTransform == null)
            skillTooltipRectTransform = skillTooltipPanel.GetComponent<RectTransform>();

        EnsureSkillTooltipCanvasGroup();
    }

    private void ResolveNewActiveReferences()
    {
        // These buttons are direct children of BattleCharacterPanel (NOT children of Active).
        // Prefer the current hierarchy over a stale serialized reference; keep legacy names as fallback.
        Transform undoRoot = FindDirectChild(transform, "CancelButton");
        if (undoRoot != null) cancelButton = EnsureButton(undoRoot);

        Transform active = FindActiveRoot();
        if (active == null)
            return;

        // A clicked Selectable must not keep the hover tint after pointer exit.
        // Preserve normal, hover and disabled colors; use the hover tint while pressed.
        foreach (Button actionButton in active.GetComponentsInChildren<Button>(true))
        {
            if (actionButton.transition != Selectable.Transition.ColorTint)
                continue;

            ColorBlock colors = actionButton.colors;
            colors.pressedColor = colors.highlightedColor;
            colors.selectedColor = colors.normalColor;
            actionButton.colors = colors;
        }

        Transform move = FindDirectChild(active, "Move");
        Transform flip = FindDirectChild(active, "Flip");
        Transform compound = FindDirectChild(active, "Compound");
        Transform skill01 = FindDirectChild(active, "Skill01");
        Transform skill02 = FindDirectChild(active, "Skill02");
        Transform skill03 = FindDirectChild(active, "Skill03");
        Transform ultimate = FindDirectChild(active, "Ultimate");

        if (moveButton == null) moveButton = EnsureButton(move);
        if (undoRoot == null)
        {
            Transform cancel = FindDirectChild(active, "Cancel");
            if (cancel != null) cancelButton = EnsureButton(cancel);
        }
        if (flip != null) flipButton = EnsureButton(flip);
        // Flip/EndButton도 다른 버튼처럼 Line을 호버 색 대상으로 둡니다. (Back은 거의 검은색이라 틴트가 보이지 않음)
        Transform end = battleSectionRect?.Find("EndButton") ?? FindDirectChild(active, "EndButton");
        if (end != null) endButton = EnsureButton(end);
        if (itemButton == null) itemButton = EnsureButton(compound);
        if (skill01Button == null) skill01Button = EnsureButton(skill01);
        if (skill02Button == null) skill02Button = EnsureButton(skill02);
        if (skill03Button == null) skill03Button = EnsureButton(skill03);
        if (skill04Button == null) skill04Button = EnsureButton(ultimate);
        SetWhiteHoverTint(moveButton);
        SetWhiteHoverTint(flipButton);
        SetWhiteHoverTint(cancelButton);
        SetWhiteHoverTint(skill01Button);
        SetWhiteHoverTint(skill02Button);
        SetWhiteHoverTint(skill03Button);
        SetWhiteHoverTint(skill04Button);

        if (moveIconImage == null) moveIconImage = FindIconImage(move);
        if (defaultMoveIcon == null && moveIconImage != null) defaultMoveIcon = moveIconImage.sprite;
        if (moveNameText == null) moveNameText = FindChildComponent<TMP_Text>(move, "Text");
        if (itemIconImage == null) itemIconImage = FindChildImage(compound, "Icon") ?? FindIconImage(compound);
        if (itemBackImage == null) itemBackImage = FindChildImage(compound, "Back");
        if (itemLineImage == null) itemLineImage = FindChildImage(compound, "Line");
        if (itemValueText == null) itemValueText = FindChildComponent<TMP_Text>(compound, "Compound");
        if (skill01IconImage == null) skill01IconImage = FindIconImage(skill01);
        if (skill02IconImage == null) skill02IconImage = FindIconImage(skill02);
        if (skill03IconImage == null) skill03IconImage = FindIconImage(skill03);
        if (skill04IconImage == null) skill04IconImage = FindIconImage(ultimate);
        RefreshActionButtonLabels();
    }

    // 기억·이동·방향 전환·취소 버튼은 호버하면 흰색 Line을 표시합니다. (파란색은 성공했을 때만 사용)
    private static void SetWhiteHoverTint(Button button)
    {
        if (button == null)
            return;

        ColorBlock colors = button.colors;
        colors.highlightedColor = Color.white;
        colors.pressedColor = Color.white;
        colors.selectedColor = colors.normalColor;
        button.colors = colors;
    }

    private static Button EnsureButton(Transform root)
    {
        if (root == null)
            return null;

        Button button = root.GetComponent<Button>();
        if (button != null)
            return button;

        button = root.gameObject.AddComponent<Button>();
        Graphic target = root.GetComponent<Graphic>();
        if (target == null)
        {
            Transform back = FindDirectChild(root, "Back");
            if (back != null)
                target = back.GetComponent<Graphic>();
        }
        button.targetGraphic = target;
        return button;
    }

    private static Image FindIconImage(Transform root)
    {
        if (root == null)
            return null;

        Transform icon = FindDirectChild(root, "Icon");
        if (icon != null)
            return icon.GetComponent<Image>();

        return root.GetComponent<Image>();
    }

    public CharacterRuntimeData GetPartyRuntime(int index)
    {
        return index >= 0 && index < partyRuntimes.Length ? partyRuntimes[index] : null;
    }

    public void SetParty(IReadOnlyList<CharacterRuntimeData> runtimes)
    {
        ResolvePartyReferences();

        for (int i = 0; i < PartySlotCount; i++)
        {
            CharacterRuntimeData runtime = runtimes != null && i < runtimes.Count ? runtimes[i] : null;
            partyRuntimes[i] = runtime;
            if (partySlots[i] != null)
            {
                partySlots[i].Runtime = runtime;
                partySlots[i].HasFillTargets = false;
            }
            RefreshPartySlot(i);
        }

        RefreshPartySelectPortraits(battleTimelineController != null ? battleTimelineController.SelectedCharacter : null);
    }

    // 패드 LT / RT 대상 선택에서 씁니다. CharHUD 클릭과 같은 선택 경로(SelectPartyIndex)를 거칩니다.
    internal bool SelectPartyCharacter(CharacterRuntimeData runtime)
    {
        if (runtime == null || runtime.IsDead ||
            !SteamBattleStateSynchronizer.CanLocalPlayerControlCharacter(runtime.CharacterId))
            return false;
        int index = Array.FindIndex(partyRuntimes, candidate =>
            candidate != null && candidate.CharacterId == runtime.CharacterId);
        return index >= 0 && SelectPartyIndex(index);
    }

    internal bool SelectNextPartyCharacter()
    {
        ResolvePartyControllers();
        return SelectNextPartyCharacter(battleTimelineController?.SelectedCharacter ?? boundRuntime);
    }

    internal bool SelectNextPartyCharacter(CharacterRuntimeData selected)
    {
        int currentIndex = Array.FindIndex(partyRuntimes, runtime =>
            runtime != null && runtime.CharacterId == selected?.CharacterId);

        for (int offset = 1; offset <= partyRuntimes.Length; offset++)
        {
            int nextIndex = (currentIndex + offset) % partyRuntimes.Length;
            if (nextIndex == currentIndex) return false;

            CharacterRuntimeData candidate = partyRuntimes[nextIndex];
            if (candidate == null || candidate.IsDead ||
                !SteamBattleStateSynchronizer.CanLocalPlayerControlCharacter(candidate.CharacterId))
                continue;

            return SelectPartyIndex(nextIndex);
        }
        return false;
    }

    public bool SelectPartyIndex(int index)
    {
        if (battleSectionRect != null && !battleSectionRect.gameObject.activeInHierarchy)
            return false;
        if (UIPanelButton.IsMenuPanelOpen || TutorialGuideController.IsModalOpen ||
            UIManager.Instance?.IsConfirmDialogOpen == true || BattleBossCinematicInputGate.IsBlocked)
            return false;

        // 보상 화면의 선택은 타임라인과 카메라를 변경하지 않습니다.
        if (showingRewardBag)
        {
            RefreshPartyFromRuntimeStore();
            if (index < 0 || index >= partyRuntimes.Length || partyRuntimes[index] == null)
                return false;

            rewardPreview = partyRuntimes[index];
            Bind(rewardPreview);
            RefreshPartySelectPortraits(rewardPreview);
            return true;
        }

        // 행동 실행 중에는 캐릭터 선택을 막습니다.
        BattleTurnExecutor activeExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);
        if (activeExecutor == null || !activeExecutor.CanAcceptPlayerInput)
            return false;

        if (index < 0 || index >= partyRuntimes.Length)
            return false;

        CharacterRuntimeData runtime = partyRuntimes[index];
        if (runtime == null || runtime.IsDead)
            return false;

        if (!SteamBattleStateSynchronizer.CanLocalPlayerControlCharacter(runtime.CharacterId))
        {
            BattleWarningUI.ShowMessage(GameLocalization.Get("battle.other_player_character", "다른 플레이어의 캐릭터입니다."));
            return false;
        }

        ResolvePartyControllers();

        if (partyRoomLoader != null)
        {
            partyRoomLoader.OnPlayerCharacterClicked(runtime);
            return true;
        }

        Bind(runtime);
        battleTimelineController?.SelectCharacter(runtime);
        return true;
    }

    private Transform ActivePartyHud()
    {
        if (mapHudRoot != null && mapHudRoot.gameObject.activeInHierarchy) return mapHudRoot;
        if (restHudRoot != null && restHudRoot.gameObject.activeInHierarchy) return restHudRoot;
        return battleHudRoot;
    }

    private void ResolvePartyReferences()
    {
        Transform charHudRoot = ActivePartyHud();
        if (boundHudRoot != charHudRoot)
        {
            boundHudRoot = charHudRoot;
            partySlots = charHudRoot == battleHudRoot ? battleHudSlots :
                charHudRoot == mapHudRoot ? mapHudSlots : restHudSlots;
            partyHudDirty = true;
            foreach (PartySlotView view in partySlots)
                if (view != null) view.HasFillTargets = false;
        }

        for (int i = 0; i < PartySlotCount; i++)
        {
            if (partySlots[i] == null)
            {
                Transform slotRoot = charHudRoot != null
                    ? FindDirectChild(charHudRoot, $"Char0{i + 1}")
                    : null;
                if (slotRoot == null)
                    slotRoot = FindDirectChild(transform, $"Char0{i + 1}");

                partySlots[i] = BuildPartySlotView(slotRoot);
            }

            PartySlotView slot = partySlots[i];
            Image choiceImage = null;
            if (slot?.Root != null)
            {
                slot.Root.GetComponent<DBAudioSource>()?.SetClickSoundEnabled(false);
                choiceImage = slot.Root.Find("Choice/Image")?.GetComponent<Image>();
                if (choiceImage == null && boundHudRoot == battleHudRoot && i < partyChoiceImages.Length)
                    choiceImage = partyChoiceImages[i];
                // 선택 영역: Char0N 카드 전체. background/Back이 카드 영역을 덮어 클릭·호버를 받고,
                // 그 위의 HP·코스트 막대, 이름, 패시브 등을 눌러도 Char0N으로 전달되어 캐릭터를 선택합니다. (툴팁은 그대로 동작)
                Transform selectionAreaRoot = FindPath(slot.Root, "background/Back") ?? FindPath(slot.Root, "Background/Back") ?? FindDirectChild(slot.Root, "Back");
                Image selectionArea = GetImage(selectionAreaRoot);
                if (selectionArea != null)
                    selectionArea.raycastTarget = true;
                BindPartySelectionRoot(slot.Root, i, choiceImage);
                if (choiceImage != null)
                {
                    Transform choice = choiceImage.transform;
                    slot.ChoiceStatus = choice.Find("Text (TMP)")?.GetComponent<TMP_Text>();
                    if (slot.ChoiceStatus != null)
                        LocalizedTMPText.ProtectDynamicOwnership(slot.ChoiceStatus);
                    slot.ChoiceLine = choice.Find("Line")?.GetComponent<Image>();
                    BindPartySelectionClick(choiceImage, i, choiceImage);
                }
            }

            Transform selectRoot = FindPath(transform, $"Char_Select/Char0{i + 1}");
            if (selectRoot == null)
                continue;

            BattleCharacterSelectTarget target = selectRoot.GetComponent<BattleCharacterSelectTarget>();
            if (target == null)
                target = selectRoot.gameObject.AddComponent<BattleCharacterSelectTarget>();

            target.Configure(this, i);
            target.enabled = choiceImage == null;
            partySelectTargets[i] = target;

            // Char_Select/Char0X/Mask/Icon 구조에서 HUD 초상화를 찾습니다.
            // 이전 Char0X/Icon 구조도 호환을 위해 fallback으로 유지합니다.
            Transform selectIcon = FindPath(selectRoot, "Mask/Icon");
            if (selectIcon == null)
                selectIcon = FindDirectChild(selectRoot, "Icon");
            partySelectIcons[i] = GetImage(selectIcon);

            Transform noneIcon = FindDirectChild(selectRoot, "NoneIcon");
            partySelectNoneIcons[i] = noneIcon != null ? noneIcon.gameObject : null;
        }

        ResolvePartyControllers();
    }

    private void BindPartySelectionClick(Image image, int index, Image hoverImage)
    {
        if (image == null)
            return;

        image.raycastTarget = true;
        BattlePartyHudClickTarget target = image.GetComponent<BattlePartyHudClickTarget>();
        if (target == null)
            target = image.gameObject.AddComponent<BattlePartyHudClickTarget>();
        target.Configure(this, index, hoverImage);
    }

    // 카드 루트(Char0N)에 클릭·호버 처리를 둡니다. 자식 그래픽에서 받은 포인터 이벤트가 루트까지 올라옵니다.
    private void BindPartySelectionRoot(Transform root, int index, Image hoverImage)
    {
        if (root == null)
            return;

        BattlePartyHudClickTarget target = root.GetComponent<BattlePartyHudClickTarget>();
        if (target == null)
            target = root.gameObject.AddComponent<BattlePartyHudClickTarget>();
        target.Configure(this, index, hoverImage);
    }

    private void ResolvePartyControllers()
    {
        if (partyRoomLoader == null)
            partyRoomLoader = FindFirstObjectByType<BattleRoomLoader>(FindObjectsInactive.Include);
        EnsureBattleTimelineController();
    }

    private PartySlotView BuildPartySlotView(Transform root)
    {
        if (root == null)
            return null;

        PartySlotView view = new PartySlotView
        {
            Root = root,
            NormalScale = root.localScale,
            ScaleTarget = root.localScale
        };
        view.CharacterIcon = GetImage(FindPath(root, "Icon/Mask/Image"));
        view.CharacterMask = FindPath(root, "Icon/Mask") as RectTransform;
        // 얼굴 라인(호버/선택 색): background/Back을 먼저 쓰고, 없으면 예전 Line / Image (1)을 씁니다.
        view.PortraitLine = GetImage(FindPath(root, "background/Back"))
            ?? GetImage(FindPath(root, "Background/Back"))
            ?? GetImage(FindDirectChild(root, "Line"))
            ?? GetImage(FindDirectChild(root, "Image (1)"));
        view.PassiveIcon = GetImage(FindPath(root, "Passive/Icon"));
        view.HpFill = GetImage(FindPath(root, "Resources/Hp/Fill"));
        view.HpFillBefore = GetImage(FindPath(root, "Resources/Hp/FillBefore"));
        view.HpBack = GetImage(FindPath(root, "Resources/Hp/Back"));
        view.HpValue = FindPath(root, "Resources/Hp/Value")?.GetComponent<TMP_Text>();
        view.CostFill = GetImage(FindPath(root, "Resources/Cost/Fill"));
        view.CostFillBefore = GetImage(FindPath(root, "Resources/Cost/FillBefore"));
        view.CostValue = FindPath(root, "Resources/Cost/Value")?.GetComponent<TMP_Text>();
        // Name이 Resources 밖(Char0N/Name)으로 옮겨진 구조를 먼저 찾고, 예전 경로도 계속 지원합니다.
        view.NameText = FindPath(root, "Name/Nametext")?.GetComponent<TMP_Text>()
            ?? FindPath(root, "Name/NameText")?.GetComponent<TMP_Text>()
            ?? FindPath(root, "Resources/Name/Nametext")?.GetComponent<TMP_Text>()
            ?? FindPath(root, "Resources/Name/NameText")?.GetComponent<TMP_Text>();
        view.StatusContent = FindPath(root, "Resources/StatusEffect/Content");
        view.StatusBack = (FindDirectChild(root, "Background") ?? FindDirectChild(root, "Back")) as RectTransform;
        Transform runeRoot = FindDirectChild(root, "Rune");
        view.RuneRoot = runeRoot as RectTransform;
        view.RuneCanvasGroup = runeRoot != null ? runeRoot.GetComponent<CanvasGroup>() : null;
        if (view.RuneRoot != null)
        {
            view.RuneVisiblePosition = view.RuneRoot.anchoredPosition;
            view.RunePositionCaptured = true;
        }

        for (int i = 0; i < view.Karma.Length; i++)
        {
            view.Karma[i] = BindKarmaSlot(FindPath(root, $"Resources/Karma/Karma0{i + 1}"));
        }
        for (int i = 0; i < view.Runes.Length; i++)
            view.Runes[i] = GetImage(FindPath(root, $"Rune/Rune0{i + 1}/Icon"));
        for (int i = 0; i < view.Artifacts.Length; i++)
        {
            Transform artifact = FindPath(root, $"Artifact/Content/Artifact0{i + 1}")
                ?? FindPath(root, $"Artifact/Artifact0{i + 1}");
            view.Artifacts[i] = GetImage(artifact?.Find("Icon"));
            view.ArtifactLines[i] = GetImage(artifact?.Find("Line"));
        }

        return view;
    }

    private void RefreshPartyFromRuntimeStore()
    {
        if (DataManager.Instance == null)
            return;

        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;
        if (partyStore == null || DataManager.Instance.CharacterRuntimeStore == null)
            return;

        bool changed = partyHudDirty;
        partyHudDirty = false;
        for (int i = 0; i < PartySlotCount; i++)
        {
            CharacterRuntimeData runtime = null;
            string characterId = partyStore.GetCharacterId(i);
            if (!string.IsNullOrWhiteSpace(characterId))
                DataManager.Instance.CharacterRuntimeStore.TryGet(characterId, out runtime);

            if (ReferenceEquals(partyRuntimes[i], runtime))
                continue;

            partyRuntimes[i] = runtime;
            if (partySlots[i] != null)
                partySlots[i].Runtime = runtime;
            changed = true;
        }

        if (!changed)
            return;

        for (int i = 0; i < PartySlotCount; i++)
            RefreshPartySlot(i);

        RefreshPartySelectPortraits(battleTimelineController != null ? battleTimelineController.SelectedCharacter : null);
    }

    // 방어도가 소멸한 즉시 +0 표시를 제거하고 HP 배경색을 원래대로 돌립니다.
    // 다른 HUD 값의 변경 여부와 무관하게 실제 방어도 수치를 확인합니다.
    private void UpdatePartyHpShieldVisual(PartySlotView slot, CharacterRuntimeData runtime)
    {
        if (slot == null || runtime == null)
            return;

        int maxHp = ResolvePartyMaxHP(runtime);
        int currentHp = maxHp > 0 ? Mathf.Clamp(runtime.PreviewHP, 0, maxHp) : 0;
        int shield = Mathf.Max(0, runtime.PreviewShield);
        Color targetBackColor = shield > 0 ? hpBackShieldColor : hpBackNormalColor;
        string targetHpText = shield > 0
            ? $"{currentHp}/{maxHp} +{shield}"
            : $"{currentHp}/{maxHp}";

        if (slot.HpBack != null && slot.HpBack.color != targetBackColor)
            slot.HpBack.color = targetBackColor;
        if (slot.HpValue != null && slot.HpValue.text != targetHpText)
            slot.HpValue.text = targetHpText;
    }

    private void RefreshChangedPartySlots()
    {
        for (int i = 0; i < partySlots.Length; i++)
        {
            PartySlotView slot = partySlots[i];
            if (slot == null || slot.Runtime == null)
                continue;

            UpdatePartyHpShieldVisual(slot, slot.Runtime);
            int hash = CalculatePartyRuntimeHash(slot.Runtime);
            if (hash != slot.LastHash)
                RefreshPartySlot(i);
        }
    }

    private static void SetPartyFillImmediately(PartySlotView slot)
    {
        if (slot.HpFill != null) slot.HpFill.fillAmount = slot.HpFillTarget;
        if (slot.HpFillBefore != null) slot.HpFillBefore.fillAmount = slot.HpFillBeforeTarget;
        if (slot.CostFill != null) slot.CostFill.fillAmount = slot.CostFillTarget;
        if (slot.CostFillBefore != null) slot.CostFillBefore.fillAmount = slot.CostFillBeforeTarget;
    }

    private void AnimatePartySlotScales()
    {
        foreach (PartySlotView slot in partySlots)
        {
            if (slot?.Root == null || slot.Root.localScale.Equals(slot.ScaleTarget))
                continue;

            float progress = partySlotScaleTransitionDuration > 0f
                ? Mathf.Clamp01((Time.unscaledTime - slot.ScaleTransitionStartedAt) / partySlotScaleTransitionDuration)
                : 1f;
            float easedProgress = Mathf.SmoothStep(0f, 1f, progress);
            slot.Root.localScale = progress >= 1f
                ? slot.ScaleTarget
                : Vector3.LerpUnclamped(slot.ScaleStart, slot.ScaleTarget, easedProgress);
        }
    }

    private void AnimatePartyResourceFills()
    {
        float duration = Mathf.Max(0f, partyResourceFillSmoothTime);
        float blend = duration <= 0f ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f / duration);
        for (int i = 0; i < partySlots.Length; i++)
        {
            PartySlotView slot = partySlots[i];
            if (slot == null || slot.Runtime == null || !slot.HasFillTargets)
                continue;

            AnimateFill(slot.HpFill, slot.HpFillTarget, blend);
            AnimateFill(slot.HpFillBefore, slot.HpFillBeforeTarget, blend);
            AnimateFill(slot.CostFill, slot.CostFillTarget, blend);
            AnimateFill(slot.CostFillBefore, slot.CostFillBeforeTarget, blend);
        }
    }

    private static void AnimateFill(Image image, float target, float blend)
    {
        if (image == null)
            return;
        float next = Mathf.Lerp(image.fillAmount, target, blend);
        image.fillAmount = Mathf.Abs(next - target) < 0.0005f ? target : next;
    }

    private void RefreshPartySlot(int index)
    {
        if (index < 0 || index >= partySlots.Length)
            return;

        PartySlotView slot = partySlots[index];
        if (slot == null)
            return;

        CharacterRuntimeData runtime = partyRuntimes[index];
        slot.Runtime = runtime;
        slot.Root.gameObject.SetActive(runtime != null);

        if (runtime == null)
        {
            ClearPartyStatusIcons(slot);
            slot.HasFillTargets = false;
            slot.LastHash = 0;
            return;
        }

        CharacterMasterData master = null;
        if (DataManager.Instance != null && DataManager.Instance.CharacterDatabase != null)
            DataManager.Instance.CharacterDatabase.TryGet(runtime.CharacterId, out master);

        // CharHUD 캐릭터 이미지는 CharacterIconDatabase의 Side Image를 우선 사용합니다.
        // Side Image가 없으면 기존처럼 마스터 Icon → DB Icon 순서로 대체합니다.
        Sprite characterIcon = null;
        if (DataManager.Instance?.CharacterIconDatabase != null)
            DataManager.Instance.CharacterIconDatabase.TryGetSideImage(runtime.CharacterId, out characterIcon);
        if (characterIcon == null && master != null)
            characterIcon = master.Icon;
        if (characterIcon == null && DataManager.Instance?.CharacterIconDatabase != null)
            DataManager.Instance.CharacterIconDatabase.TryGetIcon(runtime.CharacterId, out characterIcon);
        ApplyPartySprite(slot.CharacterIcon, characterIcon);

        SetPartyName(slot.NameText, runtime, master);

        Sprite passiveIcon = null;
        if (!string.IsNullOrWhiteSpace(runtime.PassiveSkillId) && DataManager.Instance?.SkillIconDatabase != null)
            DataManager.Instance.SkillIconDatabase.TryGetIcon(runtime.PassiveSkillId, out passiveIcon);
        ApplyPartySprite(slot.PassiveIcon, passiveIcon);
        ConfigurePartyPassiveSkillTooltip(slot);

        int maxHp = ResolvePartyMaxHP(runtime);
        int maxCost = ResolvePartyMaxCost(runtime);
        int currentHp = maxHp > 0 ? Mathf.Clamp(runtime.PreviewHP, 0, maxHp) : 0;
        int currentCost = maxCost > 0 ? Mathf.Clamp(runtime.PreviewCost, 0, maxCost) : 0;

        // Fill은 예약된 예상 자원, FillBefore는 실제 자원을 따로 추적합니다.
        // 목표값만 갱신하고 화면의 Fill은 LateUpdate에서 부드럽게 이동시킵니다.
        slot.HpFillTarget = maxHp > 0 ? Mathf.Clamp01((float)currentHp / maxHp) : 0f;
        slot.HpFillBeforeTarget = maxHp > 0
            ? Mathf.Clamp01((float)runtime.CurrentHP / maxHp) : 0f;
        slot.CostFillTarget = maxCost > 0 ? Mathf.Clamp01((float)currentCost / maxCost) : 0f;
        slot.CostFillBeforeTarget = maxCost > 0
            ? Mathf.Clamp01((float)runtime.CurrentCost / maxCost) : 0f;
        if (!slot.HasFillTargets)
        {
            // 최초 표시에서는 비어 있는 Fill에서 시작하지 않고 현재 값으로 초기화합니다.
            SetPartyFillImmediately(slot);
            slot.HasFillTargets = true;
        }
        UpdatePartyHpShieldVisual(slot, runtime);
        if (slot.CostValue != null)
            slot.CostValue.text = $"{currentCost}/{maxCost}";

        bool isKarma = UniqueResourceRuntimeUtility.IsKarma(runtime);
        int karma = Mathf.Clamp(KarmaFixedPoint.GetPreviewDisplayFloor(runtime, isKarma), 0, slot.Karma.Length);
        bool hasHalf = KarmaFixedPoint.PreviewHasHalf(runtime, isKarma) &&
            runtime.CurrentResource > KarmaFixedPoint.ToInternal(runtime.ReservedResourceCost, isKarma);
        UpdateKarmaSlots(slot.Karma, karma, hasHalf);

        for (int i = 0; i < slot.Runes.Length; i++)
        {
            string id = runtime.EquippedRuneIds != null && i < runtime.EquippedRuneIds.Length
                ? runtime.EquippedRuneIds[i]
                : null;
            Sprite icon = null;
            if (!string.IsNullOrWhiteSpace(id) && DataManager.Instance?.RuneIconDatabase != null)
                DataManager.Instance.RuneIconDatabase.TryGetIcon(id, out icon);
            ApplyPartySprite(slot.Runes[i], icon);
            ConfigurePartyEquipmentTooltip(slot.Runes[i], id, true);
        }

        // EquippedRelicIds[0]은 액티브 유물 슬롯이므로 상시 HUD에는 1~6번 아티팩트를 표시합니다.
        for (int i = 0; i < slot.Artifacts.Length; i++)
        {
            int relicIndex = i + 1;
            bool isLocked = BattleErosionEffectService.IsRelicSlotLocked(relicIndex);
            string id = runtime.EquippedRelicIds != null && relicIndex < runtime.EquippedRelicIds.Length
                ? runtime.EquippedRelicIds[relicIndex]
                : null;
            Sprite icon = null;
            if (isLocked)
                icon = lockedRelicSlotSprite;
            else if (!string.IsNullOrWhiteSpace(id) && DataManager.Instance?.RelicIconDatabase != null)
                DataManager.Instance.RelicIconDatabase.TryGetIcon(id, out icon);
            if (slot.Artifacts[i] != null)
                slot.Artifacts[i].gameObject.SetActive(icon != null);
            ApplyPartySprite(slot.Artifacts[i], icon);
            if (slot.ArtifactLines[i] != null)
                slot.ArtifactLines[i].color = isLocked || string.IsNullOrWhiteSpace(id)
                    ? new Color32(0x77, 0x77, 0x77, 0xFF)
                    : new Color32(0xA9, 0xB1, 0xBE, 0xFF);
            if (slot.Artifacts[i] != null)
                slot.Artifacts[i].color = isLocked ? lockedRelicSlotColor : Color.white;
            if (partySlots == mapHudSlots || partySlots == restHudSlots)
                ConfigureHudArtifact(slot.Artifacts[i], isLocked ? null : id);
            else
                ConfigurePartyEquipmentTooltip(slot.Artifacts[i], isLocked ? null : id, false);
        }

        RebuildPartyStatusIcons(slot, runtime.StatusEffects);
        slot.LastHash = CalculatePartyRuntimeHash(runtime);
    }

    private void ConfigureHudArtifact(Image icon, string id)
    {
        if (icon == null || icon.transform.parent is not RectTransform slot) return;
        bool available = !string.IsNullOrWhiteSpace(id) && icon.enabled && icon.sprite != null;
        icon.raycastTarget = available;
        if (slot.Find("Back") is Transform back && back.TryGetComponent<Image>(out var background))
            background.raycastTarget = available;
        if (!slot.TryGetComponent<BattleEquipmentIconHoverTarget>(out var hover))
            hover = slot.gameObject.AddComponent<BattleEquipmentIconHoverTarget>();
        hover.Configure(available ? () => ShowHudArtifact(slot, id) : null,
            () => HideHudArtifact(slot), slot, available);
        if (!available) HideHudArtifact(slot);
    }

    private void ShowHudArtifact(RectTransform slot, string id)
    {
        if (hudArtifactTooltipPrefab == null || DataManager.Instance?.RelicDatabase == null ||
            !DataManager.Instance.RelicDatabase.TryGet(id, out RelicData relic) || relic == null)
            return;

        ShowHudSlotTooltip(slot, GameDataLocalization.RelicName(relic),
            GameDataLocalization.RelicEffectDescription(relic), false);
    }

    private void ShowHudSlotTooltip(RectTransform slot, string title, string detail, bool above)
    {
        if (hudArtifactTooltip == null)
        {
            var view = Instantiate(hudArtifactTooltipPrefab, transform, false);
            hudArtifactTooltip = (RectTransform)view.transform;
            hudArtifactFrame = view.transform.Find("Background/Back") as RectTransform ?? hudArtifactTooltip;
            hudArtifactTitle = view.transform.Find("NameText").GetComponent<TMP_Text>();
            hudArtifactDetail = view.transform.Find("DescriptionText").GetComponent<TMP_Text>();
            LocalizedTMPText.ProtectDynamicOwnership(hudArtifactTitle);
            LocalizedTMPText.ProtectDynamicOwnership(hudArtifactDetail);
            if (!view.TryGetComponent<CanvasGroup>(out var group))
                group = view.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        hudArtifactOwner = slot;
        hudArtifactTooltip.SetAsLastSibling();
        hudArtifactTooltip.gameObject.SetActive(true);
        LocaleTMPFontGuard.SetText(hudArtifactTitle, title);
        if (above)
            SkillEffectInlineIconUtility.SetTooltipTextWithoutIcons(hudArtifactDetail, detail);
        else
            RelicDescriptionPresenter.Set(hudArtifactDetail, detail);
        if (hudArtifactDetail.TryGetComponent<RelicEffectTooltipText>(out var autoHover))
            autoHover.enabled = false;
        LayoutRebuilder.ForceRebuildLayoutImmediate(hudArtifactTooltip);
        if (above)
            BattleBagPanelUI.PlaceAboveSlot(slot, hudArtifactTooltip, hudArtifactFrame);
        else
        {
            Vector3 right = slot.TransformPoint(new Vector2(slot.rect.xMax, slot.rect.yMax));
            Vector3 left = hudArtifactFrame.TransformPoint(new Vector2(hudArtifactFrame.rect.xMin, hudArtifactFrame.rect.yMax));
            hudArtifactTooltip.position += right - left + transform.TransformVector(Vector3.right * 10f);
        }
        LobbySlotTooltipPosition.ShowLinkedEffects(hudArtifactTooltip, hudArtifactFrame,
            hudArtifactDetail, compoundEffectItemPrefab, hudArtifactEffects);
    }

    private void HideHudArtifact(RectTransform slot)
    {
        if (hudArtifactOwner != slot) return;
        hudArtifactOwner = null;
        if (hudArtifactTooltip != null) hudArtifactTooltip.gameObject.SetActive(false);
    }

    private void ConfigurePartyEquipmentTooltip(Image iconImage, string dataId, bool isRune)
    {
        if (iconImage == null)
            return;

        bool hasData = !string.IsNullOrWhiteSpace(dataId) && iconImage.sprite != null && iconImage.enabled;
        iconImage.raycastTarget = hasData;

        BattleEquipmentIconHoverTarget hoverTarget = iconImage.GetComponent<BattleEquipmentIconHoverTarget>();
        if (hoverTarget == null)
            hoverTarget = iconImage.gameObject.AddComponent<BattleEquipmentIconHoverTarget>();

        string capturedId = dataId;
        hoverTarget.Configure(
            hasData
                ? (isRune
                    ? () => { equipmentTooltipAnchor = iconImage.rectTransform; ShowPartyRuneTooltip(capturedId); }
                    : () =>
                    {
                        equipmentTooltipAnchor = iconImage.transform.parent as RectTransform ?? iconImage.rectTransform;
                        topAlignedEquipmentTooltipAnchor = equipmentTooltipAnchor;
                        ShowPartyArtifactTooltip(capturedId);
                    })
                : null,
            HideEquipmentTooltip,
            iconImage.transform.parent,
            hasData);
    }

    private void ShowPartyRuneTooltip(string runeId)
    {
        ResolveEquipmentTooltipReferences();
        if (equipmentTooltipUI == null ||
            string.IsNullOrWhiteSpace(runeId) ||
            DataManager.Instance?.RuneDatabase == null ||
            !DataManager.Instance.RuneDatabase.TryGet(runeId, out RuneData runeData) ||
            runeData == null)
        {
            HideEquipmentTooltip();
            return;
        }

        string displayName = GameDataLocalization.RuneName(runeData);
        string description = GameDataLocalization.RuneEffectDescription(runeData);

        ShowEquipmentTooltip(displayName, description, runeData.Rarity);
    }

    private void ShowPartyArtifactTooltip(string relicId)
    {
        ResolveEquipmentTooltipReferences();
        if (equipmentTooltipUI == null ||
            string.IsNullOrWhiteSpace(relicId) ||
            DataManager.Instance?.RelicDatabase == null ||
            !DataManager.Instance.RelicDatabase.TryGet(relicId, out RelicData relicData) ||
            relicData == null)
        {
            HideEquipmentTooltip();
            return;
        }

        ShowEquipmentTooltip(
            GameDataLocalization.RelicName(relicData),
            GameDataLocalization.RelicEffectDescription(relicData),
            relicData.Rarity);
    }

    internal bool TryShowConsumableTooltip(RectTransform anchor, CompoundData compound)
    {
        if (!isActiveAndEnabled || anchor == null || compound == null)
            return false;

        if (hudArtifactTooltipPrefab == null) return false;
        ShowHudSlotTooltip(anchor, GameDataLocalization.CompoundName(compound),
            GameDataLocalization.CompoundEffectDescription(compound), true);
        return hudArtifactOwner == anchor;
    }

    internal void HideConsumableTooltip(RectTransform anchor)
    {
        HideHudArtifact(anchor);
    }

    private void ShowCompoundTooltip(CompoundData compound)
    {
        ShowEquipmentTooltip(
            GameDataLocalization.CompoundName(compound),
            GameDataLocalization.CompoundEffectDescription(compound),
            compound.Rarity, isCompound: true);
    }

    // The simple button tooltips share TooltipUI with rune and artifact tooltips.
    // Localization keys can be added to the UI string table; Korean is the fallback.
    private void ShowActionButtonTooltip(int action)
    {
        string name;
        string detail;
        switch (action)
        {
            case 0:
                name = GameLocalization.Get("common.move", "이동");
                detail = GameLocalization.Get("battle.action.move.detail", "캐릭터의 이동 행동을 예약합니다.");
                break;
            case 1:
                name = GameLocalization.Get("battle.action.flip.name", "전환");
                detail = GameLocalization.Get("battle.action.flip.detail", "캐릭터가 바라보는 방향을 전환합니다.");
                break;
            default:
                // Read the equipped compound for the currently selected character.
                // Availability can exist even when the compound has no remaining uses.
                ActiveRelicAvailability availability = GetActiveRelicAvailability();
                CompoundData compound = availability?.RelicData as CompoundData;
                if (compound == null)
                {
                    HideEquipmentTooltip();
                    return;
                }
                ShowCompoundTooltip(compound);
                return;
        }
        ShowEquipmentTooltip(name, detail, string.Empty);
        if (equipmentTooltipLineImage != null)
            SetImageColorPreserveAlpha(equipmentTooltipLineImage, skillTooltipCommonLineColor);
    }

    private void ShowEquipmentTooltip(string displayName, string description, string rarity, bool isCompound = false)
    {
        ResolveEquipmentTooltipReferences();
        if (equipmentTooltipUI == null)
            return;

        if (equipmentTooltipFadeCoroutine != null)
        {
            StopCoroutine(equipmentTooltipFadeCoroutine);
            equipmentTooltipFadeCoroutine = null;
        }

        equipmentTooltipUI.SetActive(true);

        if (equipmentTooltipNameText != null)
            LocaleTMPFontGuard.SetText(equipmentTooltipNameText, displayName ?? string.Empty);
        if (equipmentTooltipDetailText != null)
            RelicDescriptionPresenter.Set(equipmentTooltipDetailText, description ?? string.Empty);

        if (equipmentTooltipLineImage != null)
        {
            Color targetColor = equipmentTooltipLineImage.color;
            if (RecordPanelUI.TryGetCachedRarityDisplayColor(rarity, out Color rarityColor))
                targetColor = rarityColor;
            else
                targetColor = ResolveEquipmentRarityFallbackColor(rarity, targetColor);
            SetImageColorPreserveAlpha(equipmentTooltipLineImage, targetColor);
        }

        isEquipmentTooltipVisible = true;
        UpdateEquipmentTooltipPosition();
        LobbySlotTooltipPosition.ShowLinkedEffects(equipmentTooltipRectTransform,
            equipmentTooltipBackgroundRect != null ? equipmentTooltipBackgroundRect : equipmentTooltipRectTransform,
            isCompound ? equipmentTooltipDetailText : null, compoundEffectItemPrefab, compoundEffectItems);
        StartEquipmentTooltipFade(1f, skillTooltipFadeInDuration, false);
    }

    private Color ResolveEquipmentRarityFallbackColor(string rarity, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(rarity))
            return fallback;

        string value = rarity.Trim().ToLowerInvariant();
        if (value.Contains("unique") || value.Contains("유니크"))
            return skillTooltipUniqueLineColor;
        if (value.Contains("epic") || value.Contains("에픽"))
            return skillTooltipEpicLineColor;
        if (value.Contains("rare") || value.Contains("레어") || value.Contains("uncommon") || value.Contains("언커먼"))
            return skillTooltipRareLineColor;
        if (value.Contains("common") || value.Contains("커먼"))
            return skillTooltipCommonLineColor;
        return fallback;
    }

    private void HideEquipmentTooltip()
    {
        isEquipmentTooltipVisible = false;
        if (equipmentTooltipUI == null)
            return;

        ResolveEquipmentTooltipReferences();

        // Play 종료/씬 전환 등으로 BattleCharacterPanel이 비활성화되는 동안에는
        // 코루틴을 시작할 수 없으므로 즉시 숨긴다.
        if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
        {
            HideEquipmentTooltipImmediate();
            return;
        }

        StartEquipmentTooltipFade(0f, skillTooltipFadeOutDuration, true);
    }

    private void HideEquipmentTooltipImmediate()
    {
        isEquipmentTooltipVisible = false;
        ResolveEquipmentTooltipReferences();
        if (equipmentTooltipFadeCoroutine != null)
        {
            StopCoroutine(equipmentTooltipFadeCoroutine);
            equipmentTooltipFadeCoroutine = null;
        }
        if (equipmentTooltipCanvasGroup != null)
            equipmentTooltipCanvasGroup.alpha = 0f;
        if (equipmentTooltipUI != null)
            equipmentTooltipUI.SetActive(false);
    }

    private void StartEquipmentTooltipFade(float targetAlpha, float duration, bool deactivateWhenFinished)
    {
        ResolveEquipmentTooltipReferences();
        if (equipmentTooltipCanvasGroup == null)
            return;

        // 비활성 GameObject에서는 StartCoroutine을 호출하지 않는다.
        // 종료/씬 전환 중 호출되면 목표 상태를 즉시 반영한다.
        if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
        {
            equipmentTooltipFadeCoroutine = null;
            equipmentTooltipCanvasGroup.alpha = targetAlpha;
            if (deactivateWhenFinished && equipmentTooltipUI != null)
                equipmentTooltipUI.SetActive(false);
            return;
        }

        if (equipmentTooltipFadeCoroutine != null)
        {
            StopCoroutine(equipmentTooltipFadeCoroutine);
            equipmentTooltipFadeCoroutine = null;
        }

        if (duration <= 0f)
        {
            equipmentTooltipCanvasGroup.alpha = targetAlpha;
            if (deactivateWhenFinished && equipmentTooltipUI != null)
                equipmentTooltipUI.SetActive(false);
            return;
        }

        equipmentTooltipFadeCoroutine = StartCoroutine(
            FadeEquipmentTooltipRoutine(targetAlpha, duration, deactivateWhenFinished));
    }

    private IEnumerator FadeEquipmentTooltipRoutine(float targetAlpha, float duration, bool deactivateWhenFinished)
    {
        if (equipmentTooltipCanvasGroup == null)
            yield break;

        float startAlpha = equipmentTooltipCanvasGroup.alpha;
        float elapsed = 0f;
        float safeDuration = Mathf.Max(0.0001f, duration);
        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            equipmentTooltipCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        equipmentTooltipCanvasGroup.alpha = targetAlpha;
        if (deactivateWhenFinished && !isEquipmentTooltipVisible && equipmentTooltipUI != null)
            equipmentTooltipUI.SetActive(false);
        equipmentTooltipFadeCoroutine = null;
    }

    // 버튼의 기준점을 툴팁 부모의 로컬 좌표로 변환합니다.
    // 커서 좌표는 위치 계산에 사용하지 않습니다.
    private static bool TryGetTooltipAnchorPoint(RectTransform anchor, RectTransform parentRect,
        Camera canvasCamera, out Vector2 anchorLocalPoint, bool useRightEdge = false, bool useTopEdge = false)
    {
        anchorLocalPoint = Vector2.zero;
        if (anchor == null || !anchor.gameObject.activeInHierarchy || parentRect == null)
            return false;

        Rect anchorBounds = anchor.rect;
        Vector2 pointOnButton = new Vector2(
            useRightEdge ? anchorBounds.xMax : anchorBounds.center.x,
            useTopEdge ? anchorBounds.yMax : anchorBounds.center.y);
        Vector3 worldCenter = anchor.TransformPoint(pointOnButton);
        Vector2 screenCenter = RectTransformUtility.WorldToScreenPoint(canvasCamera, worldCenter);
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRect, screenCenter, canvasCamera, out anchorLocalPoint);
    }

    private void UpdateEquipmentTooltipPosition()
    {
        if (!isEquipmentTooltipVisible || equipmentTooltipUI == null || !equipmentTooltipUI.activeSelf)
            return;

        if (equipmentTooltipRectTransform == null)
            equipmentTooltipRectTransform = equipmentTooltipUI.GetComponent<RectTransform>();
        if (equipmentTooltipRectTransform == null)
            return;

        RectTransform parentRect = equipmentTooltipRectTransform.parent as RectTransform;
        if (parentRect == null)
            return;

        Canvas canvas = equipmentTooltipRectTransform.GetComponentInParent<Canvas>();
        Camera canvasCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;

        bool alignToSlotTop = topAlignedEquipmentTooltipAnchor != null && equipmentTooltipAnchor == topAlignedEquipmentTooltipAnchor;
        if (!TryGetTooltipAnchorPoint(equipmentTooltipAnchor, parentRect, canvasCamera,
                out Vector2 anchorLocalPoint, useRightEdge: true, useTopEdge: alignToSlotTop))
            return;

        if (alignToSlotTop)
        {
            AlignEquipmentTooltipTopLeft(parentRect, anchorLocalPoint);
            return;
        }

        Vector2 desiredLocalPoint = anchorLocalPoint + equipmentTooltipButtonOffset;
        Vector3 localPosition = equipmentTooltipRectTransform.localPosition;
        localPosition.x = desiredLocalPoint.x;
        localPosition.y = desiredLocalPoint.y;
        equipmentTooltipRectTransform.localPosition = localPosition;

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(equipmentTooltipRectTransform);

        // TooltipUI의 실제 외곽을 부모 RectTransform의 로컬 좌표로 변환하여
        // 화면 밖으로 나간 만큼 UI 좌표계에서 보정합니다.
        Vector3[] worldCorners = new Vector3[4];
        equipmentTooltipRectTransform.GetWorldCorners(worldCorners);

        float minLocalX = float.MaxValue;
        float minLocalY = float.MaxValue;
        float maxLocalX = float.MinValue;
        float maxLocalY = float.MinValue;

        for (int i = 0; i < worldCorners.Length; i++)
        {
            Vector3 cornerLocal3 = parentRect.InverseTransformPoint(worldCorners[i]);
            minLocalX = Mathf.Min(minLocalX, cornerLocal3.x);
            minLocalY = Mathf.Min(minLocalY, cornerLocal3.y);
            maxLocalX = Mathf.Max(maxLocalX, cornerLocal3.x);
            maxLocalY = Mathf.Max(maxLocalY, cornerLocal3.y);
        }

        Rect parentBounds = parentRect.rect;
        float paddingX = Mathf.Max(0f, equipmentTooltipScreenPadding.x);
        float paddingY = Mathf.Max(0f, equipmentTooltipScreenPadding.y);

        float allowedMinX = parentBounds.xMin + paddingX;
        float allowedMaxX = parentBounds.xMax - paddingX;
        float allowedMinY = parentBounds.yMin + paddingY;
        float allowedMaxY = parentBounds.yMax - paddingY;

        float deltaLocalX = 0f;
        float deltaLocalY = 0f;

        if (minLocalX < allowedMinX)
            deltaLocalX = allowedMinX - minLocalX;
        else if (maxLocalX > allowedMaxX)
            deltaLocalX = allowedMaxX - maxLocalX;

        if (minLocalY < allowedMinY)
            deltaLocalY = allowedMinY - minLocalY;
        else if (maxLocalY > allowedMaxY)
            deltaLocalY = allowedMaxY - maxLocalY;

        if (Mathf.Approximately(deltaLocalX, 0f) && Mathf.Approximately(deltaLocalY, 0f))
            return;

        localPosition = equipmentTooltipRectTransform.localPosition;
        localPosition.x += deltaLocalX;
        localPosition.y += deltaLocalY;
        equipmentTooltipRectTransform.localPosition = localPosition;
    }

    private void AlignEquipmentTooltipTopLeft(RectTransform parentRect, Vector2 slotTopRight)
    {
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(equipmentTooltipRectTransform);

        RectTransform bounds = equipmentTooltipBackgroundRect != null
            ? equipmentTooltipBackgroundRect
            : equipmentTooltipRectTransform;
        Rect rect = bounds.rect;
        Vector3 worldTopLeft = bounds.TransformPoint(new Vector3(rect.xMin, rect.yMax));
        Vector2 tooltipTopLeft = parentRect.InverseTransformPoint(worldTopLeft);
        Vector2 correction = slotTopRight - tooltipTopLeft;
        equipmentTooltipRectTransform.localPosition += new Vector3(correction.x, correction.y);
    }

    // The battle loader selects the first character while player input is still locked.
    // Refresh the selection visuals explicitly before the tutorial dialogue.
    public void RefreshTutorialInitialSelectionHighlight()
    {
        ResolvePartyReferences();
        if (battleTimelineController == null)
            battleTimelineController = FindFirstObjectByType<BattleTimelineController>(FindObjectsInactive.Exclude);
        RefreshPartySelectPortraits(battleTimelineController != null ? battleTimelineController.SelectedCharacter : null);
    }

    // The initial tutorial dialogue must wait until the selection feedback is visible.
    // This is a read-only query; normal selection and animation behavior are unchanged.
    public bool IsCharacterSelectionHighlightVisible(string characterId)
    {
        if (string.IsNullOrEmpty(characterId) || !isActiveAndEnabled || !gameObject.activeInHierarchy)
            return false;

        for (int i = 0; i < partySlots.Length; i++)
        {
            PartySlotView slot = partySlots[i];
            if (slot == null || slot.Runtime == null || slot.Runtime.CharacterId != characterId)
                continue;
            if (slot.Root == null || !slot.Root.gameObject.activeInHierarchy)
                return false;
            if (selectedCharacterVfxPrefab == null)
                return true;
            return slot.SelectionVfx != null && slot.SelectionVfx.activeInHierarchy &&
                   slot.SelectionVfxCanvasGroup != null &&
                   slot.SelectionVfxCanvasGroup.alpha >= 0.99f;
        }
        return false;
    }

    private void RefreshPartySelectPortraits(CharacterRuntimeData selectedRuntime)
    {
        CharacterIconDatabase iconDatabase = DataManager.Instance?.CharacterIconDatabase;
        if (showingRewardBag) selectedRuntime = rewardPreview;
        if (boundHudRoot != battleHudRoot) selectedRuntime = null;
        string selectedCharacterId = selectedRuntime != null ? selectedRuntime.CharacterId : null;
        bool isTutorialBattle = IsTutorialBattleRun();

        for (int i = 0; i < PartySlotCount; i++)
        {
            Image iconImage = partySelectIcons[i];
            CharacterRuntimeData runtime = partyRuntimes[i];
            bool selected = runtime != null &&
                            !string.IsNullOrWhiteSpace(selectedCharacterId) &&
                            string.Equals(runtime.CharacterId, selectedCharacterId, StringComparison.Ordinal);

            PartySlotView slot = partySlots[i];
            if (slot?.Root != null)
            {
                // 캐릭터 슬롯은 선택과 관계없이 원래 크기를 유지합니다. (선택 확대 제거)
                Vector3 targetScale = slot.NormalScale;
                if (!slot.ScaleTarget.Equals(targetScale))
                {
                    slot.ScaleStart = slot.Root.localScale;
                    slot.ScaleTarget = targetScale;
                    slot.ScaleTransitionStartedAt = Time.unscaledTime;
                }
            }
            if (slot?.ChoiceStatus != null)
                slot.ChoiceStatus.text = selected ? "조작" : "대기";
            if (slot?.ChoiceLine != null)
                slot.ChoiceLine.color = selected ? PartyKarmaOnColor : PartyKarmaOffColor;

            // 선택 VFX는 사용하지 않습니다. (false로 호출해 이미 생성된 VFX도 꺼 둡니다.)
            UpdateSelectedCharacterVfx(i, false);
            // 룬 슬롯(Rune)의 표시 여부는 코드에서 바꾸지 않고 씬 설정을 따릅니다. (강제 표시 제거)
            // CharHUD/Char0N/Icon/Mask/Image: 대기 중인 캐릭터는 어둡게, 조작 중인 캐릭터는 원래 색으로 표시합니다.
            if (boundHudRoot == battleHudRoot)
                ApplyPartySelectPortraitBrightness(i, slot?.CharacterIcon, selected);
            if (slot != null)
            {
                slot.PortraitSelected = selected && runtime != null;
                ApplyPartyPortraitLineColor(slot);
            }

            partySelectTargets[i]?.SetAvailable(runtime != null);
            partySelectTargets[i]?.SetSelected(selected);

            // 일반 전투에서는 NoneIcon을 사용하지 않습니다.
            // 튜토리얼 전투에서 아직 캐릭터가 없는 슬롯만 NoneIcon을 표시합니다.
            if (partySelectNoneIcons[i] != null)
                partySelectNoneIcons[i].SetActive(isTutorialBattle && runtime == null);

            if (iconImage == null)
                continue;

            if (runtime == null || iconDatabase == null)
            {
                iconImage.sprite = null;
                iconImage.enabled = false;
                continue;
            }

            Sprite portrait = null;
            if (selected)
                iconDatabase.TryGetHUDSelectedPortraitImage(runtime.CharacterId, out portrait);
            else
                iconDatabase.TryGetHUDPortraitImage(runtime.CharacterId, out portrait);

            ApplyPartySprite(iconImage, portrait);
        }
    }

    // 대기 중인(선택되지 않은) 캐릭터 초상화는 HSV의 V만 낮추고, 선택된 캐릭터는 원래 색으로 되돌립니다.
    private void ApplyPartySelectPortraitBrightness(int index, Image iconImage, bool selected)
    {
        if (iconImage == null)
            return;

        if (partySelectIconColorSources[index] != iconImage)
        {
            partySelectIconColorSources[index] = iconImage;
            partySelectIconOriginalColors[index] = iconImage.color;
        }

        Color original = partySelectIconOriginalColors[index];
        if (selected)
        {
            iconImage.color = original;
            return;
        }

        Color.RGBToHSV(original, out float hue, out float saturation, out _);
        Color dimmed = Color.HSVToRGB(hue, saturation, Mathf.Clamp01(unselectedPortraitBrightness));
        dimmed.a = original.a;
        iconImage.color = dimmed;
    }

    // CharHUD 얼굴에 마우스가 올라가거나 빠질 때 BattlePartyHudClickTarget이 알려 줍니다.
    internal void SetPartyPortraitHovered(int index, bool hovered)
    {
        // Rest와 Map은 선택 표시만 유지하고 Back의 호버 색상은 변경하지 않습니다.
        if (partySlots == restHudSlots || partySlots == mapHudSlots)
            return;

        if (index < 0 || index >= partySlots.Length)
            return;
        PartySlotView slot = partySlots[index];
        if (slot == null)
            return;
        slot.PortraitHovered = hovered;
        ApplyPartyPortraitLineColor(slot);
    }

    // 얼굴 라인 색: 선택 > 호버 > 기본
    private void ApplyPartyPortraitLineColor(PartySlotView slot)
    {
        if (slot == null || slot.PortraitLine == null)
            return;
        slot.PortraitLine.color = slot.PortraitSelected
            ? portraitLineSelectedColor
            : (slot.PortraitHovered && slot.Runtime != null ? portraitLineHoverColor : portraitLineNormalColor);
    }

    // 각 Char01~03을 기준으로 생성하고, 항상 해당 Char의 첫 번째 자식에 배치합니다.
    // Mask 하위에 두지 않아 마스킹에 의해 효과가 잘리지 않습니다.
    private void UpdateSelectedCharacterVfx(int index, bool selected)
    {
        PartySlotView slot = partySlots[index];
        if (slot == null || slot.Root == null)
            return;

        bool shouldShow = selected && slot.Runtime != null && !slot.Runtime.IsDead &&
                          selectedCharacterVfxPrefab != null;
        if (!shouldShow)
        {
            if (slot.SelectionVfxFadeCoroutine != null)
            {
                StopCoroutine(slot.SelectionVfxFadeCoroutine);
                slot.SelectionVfxFadeCoroutine = null;
            }
            if (slot.SelectionVfxCanvasGroup != null)
                slot.SelectionVfxCanvasGroup.alpha = 0f;
            if (slot.SelectionVfx != null)
                slot.SelectionVfx.SetActive(false);
            return;
        }

        if (slot.SelectionVfx == null)
        {
            slot.SelectionVfx = Instantiate(selectedCharacterVfxPrefab, slot.Root, false);
            slot.SelectionVfx.name = "SelectionVFX";
            foreach (Graphic graphic in slot.SelectionVfx.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
        }

        // 첫 번째 자식으로 배치해 Char 내부의 다른 UI보다 뒤에 렌더링합니다.
        slot.SelectionVfx.transform.SetAsFirstSibling();
        if (slot.SelectionVfxCanvasGroup == null)
        {
            slot.SelectionVfxCanvasGroup = slot.SelectionVfx.GetComponent<CanvasGroup>();
            if (slot.SelectionVfxCanvasGroup == null)
                slot.SelectionVfxCanvasGroup = slot.SelectionVfx.AddComponent<CanvasGroup>();
        }
        slot.SelectionVfxCanvasGroup.interactable = false;
        slot.SelectionVfxCanvasGroup.blocksRaycasts = false;

        RectTransform charRect = slot.Root as RectTransform;
        RectTransform effectRect = slot.SelectionVfx.transform as RectTransform;
        if (effectRect != null)
        {
            effectRect.anchorMin = new Vector2(0.5f, 0.5f);
            effectRect.anchorMax = new Vector2(0.5f, 0.5f);
            effectRect.pivot = new Vector2(0.5f, 0.5f);
            effectRect.anchoredPosition = selectedCharacterVfxOffset;
            if (charRect != null)
                effectRect.sizeDelta = charRect.rect.size;
            effectRect.localRotation = Quaternion.identity;
            effectRect.localScale = Vector3.one * selectedCharacterVfxScale;
        }
        else
        {
            Vector3 center = charRect != null ? (Vector3)charRect.rect.center : Vector3.zero;
            slot.SelectionVfx.transform.localPosition = center + (Vector3)selectedCharacterVfxOffset;
            slot.SelectionVfx.transform.localRotation = Quaternion.identity;
            slot.SelectionVfx.transform.localScale = Vector3.one * selectedCharacterVfxScale;
        }

        bool wasActive = slot.SelectionVfx.activeSelf;
        if (!wasActive)
        {
            if (slot.SelectionVfxFadeCoroutine != null)
            {
                StopCoroutine(slot.SelectionVfxFadeCoroutine);
                slot.SelectionVfxFadeCoroutine = null;
            }
            slot.SelectionVfxCanvasGroup.alpha = selectedCharacterVfxFadeInDuration > 0f ? 0f : 1f;
            slot.SelectionVfx.SetActive(true);
            if (restartSelectedCharacterVfx)
                foreach (ParticleSystem particle in slot.SelectionVfx.GetComponentsInChildren<ParticleSystem>(true))
                {
                    particle.Clear(true);
                    particle.Play(true);
                }
            if (selectedCharacterVfxFadeInDuration > 0f && isActiveAndEnabled)
                slot.SelectionVfxFadeCoroutine = StartCoroutine(FadeInSelectedCharacterVfx(slot));
        }
    }

    private IEnumerator FadeInSelectedCharacterVfx(PartySlotView slot)
    {
        float elapsed = 0f;
        float duration = Mathf.Max(0.0001f, selectedCharacterVfxFadeInDuration);
        while (elapsed < duration)
        {
            if (slot.SelectionVfx == null || !slot.SelectionVfx.activeSelf)
                yield break;
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            slot.SelectionVfxCanvasGroup.alpha = t * t * (3f - 2f * t);
            yield return null;
        }
        slot.SelectionVfxCanvasGroup.alpha = 1f;
        slot.SelectionVfxFadeCoroutine = null;
    }

    // 선택된 캐릭터의 Rune만 오른쪽에서 등장하고, 해제 시 오른쪽으로 퇴장합니다.
    // 룬 아이콘과 툴팁 오브젝트는 재생성하지 않습니다.
    private void UpdateSelectedRuneVisual(int index, bool selected)
    {
        PartySlotView slot = partySlots[index];
        if (slot == null || slot.RuneRoot == null || slot.RuneCanvasGroup == null)
            return;

        if (!slot.RunePositionCaptured)
        {
            slot.RuneVisiblePosition = slot.RuneRoot.anchoredPosition;
            slot.RunePositionCaptured = true;
        }

        if (runeSelectionStates[index].HasValue && runeSelectionStates[index].Value == selected)
            return;

        bool firstUpdate = !runeSelectionStates[index].HasValue;
        runeSelectionStates[index] = selected;

        if (runeSlideCoroutines[index] != null)
        {
            StopCoroutine(runeSlideCoroutines[index]);
            runeSlideCoroutines[index] = null;
        }

        if (firstUpdate)
            SetRuneVisualImmediate(slot, false);

        // 처음 표시될 때는 슬라이드 없이 바로 제자리에 둡니다.
        if (firstUpdate || !isActiveAndEnabled || selectedRuneSlideDuration <= 0f)
        {
            SetRuneVisualImmediate(slot, selected);
            return;
        }

        // Keep Rune behind Icon throughout both slide-in and slide-out.
        SetRuneSiblingOrder(slot, false);
        slot.RuneRoot.gameObject.SetActive(true);
        runeSlideCoroutines[index] = StartCoroutine(AnimateSelectedRune(index, slot, selected));
    }

    // Only change Rune's order relative to its sibling Icon; preserve other HUD children.
    private static void SetRuneSiblingOrder(PartySlotView slot, bool inFrontOfIcon)
    {
        if (slot == null || slot.RuneRoot == null || slot.Root == null)
            return;

        Transform icon = FindDirectChild(slot.Root, "Icon");
        if (icon == null || icon.parent != slot.RuneRoot.parent)
            return;

        // Moving Rune to the Icon index puts it directly before Icon (behind).
        // Moving it to Icon index + 1 puts it directly after Icon (in front).
        int iconIndex = icon.GetSiblingIndex();
        slot.RuneRoot.SetSiblingIndex(iconIndex + (inFrontOfIcon ? 1 : 0));
    }

    private void SetRuneVisualImmediate(PartySlotView slot, bool selected)
    {
        SetRuneSiblingOrder(slot, selected);
        slot.RuneRoot.anchoredPosition = slot.RuneVisiblePosition +
            (selected ? Vector2.zero : Vector2.right * selectedRuneSlideDistance);
        slot.RuneCanvasGroup.alpha = selected ? 1f : 0f;
        slot.RuneCanvasGroup.blocksRaycasts = selected;
        slot.RuneCanvasGroup.interactable = selected;
        slot.RuneRoot.gameObject.SetActive(selected);
    }

    private IEnumerator AnimateSelectedRune(int index, PartySlotView slot, bool selected)
    {
        RectTransform rect = slot.RuneRoot;
        CanvasGroup group = slot.RuneCanvasGroup;
        Vector2 from = rect.anchoredPosition;
        Vector2 to = slot.RuneVisiblePosition +
            (selected ? Vector2.zero : Vector2.right * selectedRuneSlideDistance);
        float fromAlpha = group.alpha;
        float toAlpha = selected ? 1f : 0f;
        // 슬라이드 중에는 룬 아이콘이 포인터를 받지 않도록 합니다.
        // 등장/퇴장 애니메이션이 끝난 뒤 선택된 룬만 호버를 허용합니다.
        group.blocksRaycasts = false;
        group.interactable = false;

        float elapsed = 0f;
        float duration = Mathf.Max(0.0001f, selectedRuneSlideDuration);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            rect.anchoredPosition = Vector2.LerpUnclamped(from, to, t);
            group.alpha = Mathf.Lerp(fromAlpha, toAlpha, t);
            yield return null;
        }

        rect.anchoredPosition = to;
        group.alpha = toAlpha;
        // After arrival Rune comes in front of Icon; on exit it stays behind.
        SetRuneSiblingOrder(slot, selected);
        group.blocksRaycasts = selected;
        group.interactable = selected;
        if (!selected)
            rect.gameObject.SetActive(false);
        runeSlideCoroutines[index] = null;
    }

    private static bool IsTutorialBattleRun()
    {
        BattleRuntimeData battleRuntime = DataManager.Instance?.BattleRuntimeStore?.Get();
        return battleRuntime?.IsTutorialBattle == true;
    }

    internal void SetGamepadStatusPreview(bool visible)
    {
        if (showingPartyStatusPreview == visible) return;
        showingPartyStatusPreview = visible;

        foreach (PartySlotView slot in partySlots)
        {
            if (slot != null) RefreshPartyStatusTooltips(slot);
        }
        if (visible) LayoutPartyStatusTooltips();
    }

    private void RefreshPartyStatusTooltips(PartySlotView slot)
    {
        Transform cardParent = slot.Root.parent;
        int count = showingPartyStatusPreview && slot.Root.gameObject.activeInHierarchy &&
            slot.StatusBack != null && cardParent != null && slot.Runtime != null && !slot.Runtime.IsDead
            ? slot.StatusTooltipEffects.Count
            : 0;

        if (count > 0 && slot.StatusTooltipCards.Count < count)
        {
            UnitStatusEffectTooltipUI source = UnitStatusEffectTooltipUI.GetOrCreate();
            while (source != null && slot.StatusTooltipCards.Count < count)
            {
                UnitStatusEffectTooltipItemUI card = source.CreateStatusTooltipCard(cardParent);
                if (card == null) break;
                slot.StatusTooltipCards.Add(card);
            }
        }

        count = Mathf.Min(count, slot.StatusTooltipCards.Count);
        for (int i = count; i < slot.StatusTooltipCards.Count; i++)
            slot.StatusTooltipCards[i].gameObject.SetActive(false);
        for (int i = 0; i < count; i++)
        {
            UnitStatusEffectTooltipItemUI card = slot.StatusTooltipCards[i];
            RectTransform rect = (RectTransform)card.transform;
            rect.localScale = Vector3.one;
            card.Set(slot.StatusTooltipEffects[i]);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }

    }

    private void LayoutPartyStatusTooltips()
    {
        float topLine = float.NegativeInfinity;
        Transform hud = null;
        foreach (PartySlotView slot in partySlots)
        {
            if (slot?.StatusBack == null || !slot.Root.gameObject.activeInHierarchy) continue;
            if (hud == null) hud = slot.Root.parent;
            if (hud == null) continue;

            topLine = Mathf.Max(topLine, GetStatusBackTop(slot, hud).y);
        }

        if (hud == null) return;
        foreach (PartySlotView slot in partySlots)
            LayoutPartyStatusTooltips(slot, hud, topLine);
    }

    private static Vector3 GetStatusBackTop(PartySlotView slot, Transform hud)
    {
        Rect back = slot.StatusBack.rect;
        return hud.InverseTransformPoint(slot.StatusBack.TransformPoint(new Vector3(back.center.x, back.yMax, 0f)));
    }

    private static void LayoutPartyStatusTooltips(PartySlotView slot, Transform hud, float topLine)
    {
        if (slot?.StatusBack == null || slot.StatusTooltipCards.Count == 0)
            return;

        if (!slot.Root.gameObject.activeInHierarchy)
        {
            foreach (UnitStatusEffectTooltipItemUI card in slot.StatusTooltipCards)
                card.gameObject.SetActive(false);
            return;
        }

        const float gap = 6f;
        Vector3 worldGap = hud.TransformVector(Vector3.up * gap);
        Vector3 anchor = GetStatusBackTop(slot, hud);
        anchor.y = topLine + gap;
        Vector3 nextBottom = hud.TransformPoint(anchor);
        foreach (UnitStatusEffectTooltipItemUI card in slot.StatusTooltipCards)
        {
            if (!card.gameObject.activeSelf) break;

            RectTransform background = card.BackgroundRect;
            Rect bounds = background.rect;
            Vector3 bottomCenter = background.TransformPoint(new Vector3(bounds.center.x, bounds.yMin, 0f));
            card.transform.position += nextBottom - bottomCenter;
            nextBottom = background.TransformPoint(new Vector3(bounds.center.x, bounds.yMax, 0f)) + worldGap;
        }
    }

    private void RebuildPartyStatusIcons(PartySlotView slot, List<StatusEffectRuntimeData> source)
    {
        if (slot.StatusContent == null || statusEffectIconPrefab == null)
            return;

        Dictionary<string, StatusEffectRuntimeData> merged = new(StringComparer.Ordinal);
        if (source != null)
        {
            for (int i = 0; i < source.Count; i++)
            {
                StatusEffectRuntimeData effect = source[i];
                if (effect == null || string.IsNullOrWhiteSpace(effect.EffectId))
                    continue;

                if (merged.TryGetValue(effect.EffectId, out StatusEffectRuntimeData existing))
                {
                    existing.Stack += effect.Stack;
                    existing.TurnCount = Mathf.Max(existing.TurnCount, effect.TurnCount);
                }
                else
                {
                    merged.Add(effect.EffectId, new StatusEffectRuntimeData
                    {
                        EffectId = effect.EffectId,
                        Stack = effect.Stack,
                        TurnCount = effect.TurnCount,
                        IsPassive = effect.IsPassive,
                        SourceSkillId = effect.SourceSkillId
                    });
                }
            }
        }

        // HP/마나/카르마 등의 HUD 값이 갱신될 때마다 상태효과 아이콘을 Destroy/Instantiate하면
        // 마우스가 올라가 있던 StatusEffectIcon 자체가 사라지면서 툴팁이 Hide/Show를 반복합니다.
        // 같은 EffectId의 아이콘은 그대로 재사용하고 실제로 추가/제거된 효과만 생성/삭제합니다.
        Dictionary<string, StatusEffectIcon> existingIcons = new(StringComparer.Ordinal);
        for (int i = slot.SpawnedStatusIcons.Count - 1; i >= 0; i--)
        {
            StatusEffectIcon icon = slot.SpawnedStatusIcons[i];
            if (icon == null)
            {
                slot.SpawnedStatusIcons.RemoveAt(i);
                continue;
            }

            string objectName = icon.gameObject.name;
            const string prefix = "StatusEffect_";
            string effectId = objectName.StartsWith(prefix, StringComparison.Ordinal)
                ? objectName.Substring(prefix.Length)
                : string.Empty;

            if (string.IsNullOrWhiteSpace(effectId) || existingIcons.ContainsKey(effectId))
            {
                slot.SpawnedStatusIcons.RemoveAt(i);
                Destroy(icon.gameObject);
                continue;
            }

            existingIcons.Add(effectId, icon);
        }

        List<StatusEffectIcon> refreshedIcons = new();
        slot.StatusTooltipEffects.Clear();
        int siblingIndex = 0;

        foreach (KeyValuePair<string, StatusEffectRuntimeData> pair in merged)
        {
            string effectId = pair.Key;
            StatusEffectRuntimeData effect = pair.Value;
            if (effect.IsValid()) slot.StatusTooltipEffects.Add(effect);

            if (!existingIcons.TryGetValue(effectId, out StatusEffectIcon icon) || icon == null)
            {
                icon = Instantiate(statusEffectIconPrefab, slot.StatusContent);
                icon.gameObject.name = $"StatusEffect_{effectId}";
                icon.SetTooltipAnchor(icon.transform as RectTransform);
            }
            else
            {
                existingIcons.Remove(effectId);
            }

            icon.Set(effect);
            icon.transform.SetSiblingIndex(siblingIndex++);
            refreshedIcons.Add(icon);
        }

        foreach (StatusEffectIcon unusedIcon in existingIcons.Values)
        {
            if (unusedIcon != null)
                Destroy(unusedIcon.gameObject);
        }

        slot.SpawnedStatusIcons.Clear();
        slot.SpawnedStatusIcons.AddRange(refreshedIcons);
        if (showingPartyStatusPreview) RefreshPartyStatusTooltips(slot);
    }

    private static int CalculatePartyRuntimeHash(CharacterRuntimeData runtime)
    {
        if (runtime == null)
            return 0;

        unchecked
        {
            int hash = 17;
            hash = hash * 31 + runtime.PreviewHP;
            hash = hash * 31 + runtime.CurrentHP;
            hash = hash * 31 + runtime.PreviewShield;
            hash = hash * 31 + runtime.PreviewCost;
            hash = hash * 31 + runtime.CurrentCost;
            hash = hash * 31 + runtime.PreviewResource;
            hash = hash * 31 + runtime.CurrentResource;
            hash = hash * 31 + ResolvePartyMaxHP(runtime);
            hash = hash * 31 + ResolvePartyMaxCost(runtime);
            hash = hash * 31 + (runtime.PassiveSkillId ?? string.Empty).GetHashCode();
            hash = hash * 31 + (BattleErosionEffectService.IsLastRelicSlotLocked ? 1 : 0);

            if (runtime.EquippedRuneIds != null)
                for (int i = 0; i < runtime.EquippedRuneIds.Length; i++)
                    hash = hash * 31 + (runtime.EquippedRuneIds[i] ?? string.Empty).GetHashCode();
            if (runtime.EquippedRelicIds != null)
                for (int i = 0; i < runtime.EquippedRelicIds.Length; i++)
                    hash = hash * 31 + (runtime.EquippedRelicIds[i] ?? string.Empty).GetHashCode();
            if (runtime.StatusEffects != null)
            {
                for (int i = 0; i < runtime.StatusEffects.Count; i++)
                {
                    StatusEffectRuntimeData effect = runtime.StatusEffects[i];
                    if (effect == null)
                        continue;
                    hash = hash * 31 + (effect.EffectId ?? string.Empty).GetHashCode();
                    hash = hash * 31 + effect.Stack;
                    hash = hash * 31 + effect.TurnCount;
                }
            }

            return hash;
        }
    }

    private static void ClearPartyStatusIcons(PartySlotView slot)
    {
        if (slot == null)
            return;

        for (int i = slot.SpawnedStatusIcons.Count - 1; i >= 0; i--)
        {
            if (slot.SpawnedStatusIcons[i] != null)
                Destroy(slot.SpawnedStatusIcons[i].gameObject);
        }
        slot.SpawnedStatusIcons.Clear();
        slot.StatusTooltipEffects.Clear();
        foreach (UnitStatusEffectTooltipItemUI card in slot.StatusTooltipCards)
            if (card != null) card.gameObject.SetActive(false);
    }


    private void ConfigurePartyPassiveSkillTooltip(PartySlotView slot)
    {
        if (slot == null || slot.PassiveIcon == null)
            return;

        slot.PassiveIcon.raycastTarget = true;

        BattlePassiveIconHoverTarget hoverTarget =
            slot.PassiveIcon.GetComponent<BattlePassiveIconHoverTarget>();

        if (hoverTarget == null)
            hoverTarget = slot.PassiveIcon.gameObject.AddComponent<BattlePassiveIconHoverTarget>();

        hoverTarget.Configure(
            () => ShowPartyPassiveSkillTooltip(slot),
            HideSkillTooltip);
    }

    private void ShowPartyPassiveSkillTooltip(PartySlotView slot)
    {
        if (slot == null || slot.Runtime == null || string.IsNullOrWhiteSpace(slot.Runtime.PassiveSkillId))
        {
            HideSkillTooltip();
            return;
        }

        SkillMasterData passiveSkillData = ResolveSkillData(slot.Runtime.PassiveSkillId);
        if (passiveSkillData == null)
        {
            HideSkillTooltip();
            return;
        }

        skillTooltipAnchor = slot.PassiveIcon != null ? slot.PassiveIcon.rectTransform : null;
        isPassiveSkillTooltip = true;
        ShowSkillTooltip(passiveSkillData);
    }

    private static void ApplyPartySprite(Image image, Sprite sprite)
    {
        if (image == null)
            return;

        image.sprite = sprite;
        image.enabled = sprite != null;
        image.preserveAspect = true;
    }

    internal static (Image Background, GameObject FirstHalf, GameObject SecondHalf) BindKarmaSlot(Transform root) =>
        (GetImage(root), root?.Find("Icon1")?.gameObject, root?.Find("Icon2")?.gameObject);

    internal static void UpdateKarmaSlots(
        (Image Background, GameObject FirstHalf, GameObject SecondHalf)[] slots, int karma, bool hasHalf)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            var (background, firstHalf, secondHalf) = slots[i];
            bool full = i < karma;
            bool half = i == karma && hasHalf;
            if (firstHalf != null && secondHalf != null)
            {
                if (firstHalf.activeSelf != (full || half)) firstHalf.SetActive(full || half);
                if (secondHalf.activeSelf != full) secondHalf.SetActive(full);
            }
            else if (background != null)
            {
                background.color = full ? PartyKarmaOnColor :
                    half ? Color.Lerp(PartyKarmaOffColor, PartyKarmaOnColor, 0.5f) : PartyKarmaOffColor;
            }
        }
    }

    private static Image GetImage(Transform target)
    {
        return target != null ? target.GetComponent<Image>() : null;
    }

    private static Transform FindPath(Transform root, string path)
    {
        if (root == null || string.IsNullOrWhiteSpace(path))
            return null;

        Transform current = root;
        string[] parts = path.Split('/');
        for (int i = 0; i < parts.Length; i++)
        {
            current = FindDirectChild(current, parts[i]);
            if (current == null)
                return null;
        }

        return current;
    }

    private void ShowCharacterContent()
    {
        // 새 BattleCharacterPanel은 Char01~03과 Active를 상시 사용합니다.
        // 기존 Character/Monster 루트 전환은 더 이상 하지 않습니다.
    }

    public void SelectMonsterSkillFromTimeline(MonsterUnit monster, string skillId)
    {
        // 몬스터 정보 패널은 현재 제거된 상태입니다. 새 몬스터 UI 작업 전까지 아무 동작도 하지 않습니다.
    }

    // Active는 예전엔 패널 바로 아래에 있었고, 지금은 battle 탭 그룹(battle/Active) 안에 있습니다.
    private Transform FindActiveRoot()
    {
        Transform active = FindDirectChild(transform, "Active");
        if (active != null)
            return active;

        Transform battleGroup = battleSectionRect?.Find("Battle") ?? FindDirectChild(transform, "battle");
        return battleGroup != null ? FindDirectChild(battleGroup, "Active") : null;
    }

    private static Transform FindDirectChild(Transform root, string objectName)
    {
        if (root == null || string.IsNullOrWhiteSpace(objectName))
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child != null && child.name == objectName)
                return child;
        }

        return null;
    }

    private static Transform FindChildRecursive(Transform root, string objectName)
    {
        if (root == null || string.IsNullOrWhiteSpace(objectName))
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child == null)
                continue;

            if (child.name == objectName)
                return child;

            Transform nested = FindChildRecursive(child, objectName);
            if (nested != null)
                return nested;
        }

        return null;
    }

    private void MovePanelAndBattleSlotToDefault(bool returnCameraToDefault = true)
    {
        if (showingRewardBag) return;
        // 보스 입장 연출 중에는 전투 실행 중처럼 패널을 내려 둡니다.
        if (lowerOnlyDuringBattleExecution && !BattleBossCinematicInputGate.IsIntroPlaying)
        {
            // 기본 위치가 위이므로 내려가지 않고 예약 위치를 유지합니다.
            MovePanelToY(reservationPositionY);
            return;
        }

        if (panelRectTransform == null)
            panelRectTransform = battleSectionRect;

        StopPanelMoveCoroutine();
        if (returnCameraToDefault)
            ReturnCameraToDefaultForPanelDown();

        if (!isActiveAndEnabled || panelMoveDuration <= 0f)
        {
            SetPanelAndBattleSlotDefaultImmediate(returnCameraToDefault);
            return;
        }

        panelMoveCoroutine = StartCoroutine(MovePanelAndBattleSlotToDefaultRoutine());
    }

    private IEnumerator MovePanelAndBattleSlotToDefaultRoutine()
    {
        yield return AnimatePanelAndBattleSlotRoutine(
            executionPositionY,
            battleSlotDefaultPositionY,
            battleSlotNormalScale
        );

        panelMoveCoroutine = null;
    }


    private void MoveBattleSlotToDefaultThenReservation()
    {
        if (showingRewardBag) return;
        if (panelRectTransform == null)
            panelRectTransform = battleSectionRect;

        StopPanelMoveCoroutine();

        // 이 메서드가 호출되는 시점에는 BattleTurnExecutor가 이미
        // 카메라를 Panel Down Y(1)까지 복귀시킨 뒤 살아있는 캐릭터를
        // 실제로 선택한 상태입니다. 선택 이벤트가 시작한 기존 캐릭터 카메라 연출은
        // 건드리지 않고 패널/BattleSlot만 예약 위치로 올립니다.
        if (!isActiveAndEnabled || panelMoveDuration <= 0f)
        {
            SetPanelPositionYImmediate(reservationPositionY);
            return;
        }

        panelMoveCoroutine = StartCoroutine(MoveBattleSlotToDefaultThenReservationRoutine());
    }

    private IEnumerator MoveBattleSlotToDefaultThenReservationRoutine()
    {
        // Y 1 복귀 완료 후 발생한 캐릭터 선택 카메라 연출과 동시에
        // 패널/BattleSlot을 예약 위치로 올립니다. 카메라를 다시 1로 되돌리거나
        // 별도의 강제 리포커스를 호출하지 않습니다.
        yield return AnimatePanelAndBattleSlotRoutine(
            reservationPositionY,
            RaisedBattleSlotY,
            battleSlotNormalScale
        );

        panelMoveCoroutine = null;
    }

    private void HandleBattleRoomIntroStarted()
    {
        battleSlotLoweredByExecution = false;
        battleFinished = false;
        // 새 전투방 입장 인트로는 이전 전투 진행 상태를 종료하고
        // BattleSlot을 기본 위치와 크기로 초기화합니다.
        isBattleExecutionInProgress = false;
        ReturnCameraToDefaultForPanelDown();
        SetPanelAndBattleSlotDefaultImmediate();
    }

    private void HandleBattleRoomIntroCompleted()
    {
        TryMovePanelToReservationPositionAfterIntro();
    }

    private void HandleBattleMapIntroStarted()
    {
        // 전투 진행 중 표시되는 일반 인트로 텍스트는 BattleSlot 상태를
        // 초기화하지 않습니다. TimelineBar가 진행되는 동안에는
        // Y 250, Scale 1.3 상태를 계속 유지해야 합니다.
        if (isBattleExecutionInProgress)
            return;

        ReturnCameraToDefaultForPanelDown();
        SetPanelAndBattleSlotDefaultImmediate();
    }

    private void HandleBattleMapIntroCompleted()
    {
        TryMovePanelToReservationPositionAfterIntro();
    }

    private void TryMovePanelToReservationPositionAfterIntro()
    {
        if (isBattleExecutionInProgress || IsIntroBlockingPanel())
            return;

        EnsureTurnExecutor();
        EnsureBattleTimelineController();

        if (turnExecutor != null &&
            turnExecutor.CanAcceptPlayerInput &&
            HasAnyInfoSelection())
        {
            MovePanelToY(reservationPositionY);
        }
        else
        {
            MovePanelAndBattleSlotToDefault();
        }
    }

    private static bool IsIntroBlockingPanel()
    {
        return BattleSceneController.IsBattleRoomIntroPlaying ||
               BattleMapIntroText.IsAnyPlayingOrVisible();
    }

    /// <summary>
    /// BattleCharacterPanel이 실제로 내려가는 경우에만 카메라를 기본 위치로 복귀시킵니다.
    /// 패널이 올라와 있는 동안의 스킬/패턴 선택은 카메라 위치에 영향을 주지 않습니다.
    /// </summary>
    private static void ReturnCameraToDefaultForPanelDown()
    {
        BattleCameraController cameraController = BattleCameraController.Instance;
        if (cameraController == null)
            return;

        cameraController.StartReturnPanelDown();
    }

    private void ApplyCurrentBattlePhasePositionImmediate()
    {
        if (showingRewardBag) return;
        EnsureTurnExecutor();

        EnsureBattleTimelineController();

        bool canShowReservationPosition =
            !isBattleExecutionInProgress &&
            !IsIntroBlockingPanel() &&
            turnExecutor != null &&
            turnExecutor.CanAcceptPlayerInput &&
            HasAnyInfoSelection();

        if (IsIntroBlockingPanel())
        {
            SetPanelAndBattleSlotDefaultImmediate();
            return;
        }

        float targetY = canShowReservationPosition
            ? reservationPositionY
            : isBattleExecutionInProgress || !lowerOnlyDuringBattleExecution || BattleBossCinematicInputGate.IsIntroPlaying
                ? executionPositionY
                : reservationPositionY;

        SetPanelPositionYImmediate(targetY);
    }

    /// <summary>
    /// 튜토리얼 최초 예약 진입 시 입력 잠금 상태에서도 패널을 예약 위치로 이동합니다.
    /// </summary>
    public void BeginTutorialReservationPanelMove()
    {
        if (!isActiveAndEnabled || isBattleExecutionInProgress || IsIntroBlockingPanel())
            return;

        MovePanelToY(reservationPositionY);
    }

    private void MovePanelToY(float targetY)
    {
        if (showingRewardBag) return;
        if (panelRectTransform == null)
            panelRectTransform = battleSectionRect;

        if (panelRectTransform == null)
            return;

        StopPanelMoveCoroutine();

        if (Mathf.Approximately(targetY, executionPositionY))
            ReturnCameraToDefaultForPanelDown();

        if (!isActiveAndEnabled || panelMoveDuration <= 0f)
        {
            SetPanelPositionYImmediate(targetY);
            return;
        }

        panelMoveCoroutine = StartCoroutine(MovePanelRoutine(targetY));
    }

    private IEnumerator MovePanelRoutine(float targetY)
    {
        yield return AnimatePanelAndBattleSlotRoutine(
            targetY,
            ResolveBattleSlotTargetY(targetY),
            ResolveBattleSlotTargetScale(targetY)
        );

        panelMoveCoroutine = null;
    }

    private IEnumerator AnimatePanelAndBattleSlotRoutine(
        float panelTargetY,
        float battleSlotTargetY,
        float battleSlotTargetScaleValue)
    {
        Vector2 panelStartPosition = panelRectTransform != null
            ? panelRectTransform.anchoredPosition
            : Vector2.zero;
        Vector2 panelTargetPosition = new Vector2(panelStartPosition.x, panelTargetY);

        Vector2 battleSlotStartPosition = battleSlotRectTransform != null
            ? battleSlotRectTransform.anchoredPosition
            : Vector2.zero;
        Vector2 battleSlotTargetPosition = battleSlotRectTransform != null
            ? new Vector2(battleSlotStartPosition.x, battleSlotTargetY)
            : Vector2.zero;
        Vector3 battleSlotStartScale = battleSlotRectTransform != null
            ? battleSlotRectTransform.localScale
            : Vector3.one;
        Vector3 battleSlotTargetScale = Vector3.one * battleSlotTargetScaleValue;

        bool showTimelineArrows = ShouldShowTimelineArrows(panelTargetY);
        float startArrowAlpha = timelineArrowAlpha;
        float targetArrowAlpha = showTimelineArrows ? 1f : 0f;
        bool keepArrowsInteractable = showTimelineArrows && Mathf.Approximately(startArrowAlpha, 1f);
        SetTimelineArrowVisibility(startArrowAlpha, keepArrowsInteractable);

        // 실제 BattleSlot 이동이 시작되는 지점에서만 SFX를 판정합니다.
        // 이벤트 발생 여부가 아니라 현재 위치와 목표 위치를 기준으로 하므로
        // 전투 실행/예약 복귀의 실제 UI 이동과 정확히 동기화됩니다.
        PlayBattleSlotMovementSfxIfNeeded(
            battleSlotStartPosition.y,
            battleSlotTargetY);

        float elapsed = 0f;
        float duration = Mathf.Max(0.0001f, panelMoveDuration);

        while (elapsed < duration)
        {
            elapsed += useUnscaledTimeForPanelMove
                ? Time.unscaledDeltaTime
                : Time.deltaTime;

            float normalizedTime = Mathf.Clamp01(elapsed / duration);
            float smoothTime = normalizedTime * normalizedTime * (3f - 2f * normalizedTime);
            SetTimelineArrowVisibility(Mathf.Lerp(startArrowAlpha, targetArrowAlpha, smoothTime), keepArrowsInteractable);

            if (panelRectTransform != null)
            {
                panelRectTransform.anchoredPosition = Vector2.LerpUnclamped(
                    panelStartPosition,
                    panelTargetPosition,
                    smoothTime
                );
            }

            if (battleSlotRectTransform != null)
            {
                battleSlotRectTransform.anchoredPosition = Vector2.LerpUnclamped(
                    battleSlotStartPosition,
                    battleSlotTargetPosition,
                    smoothTime
                );
                battleSlotRectTransform.localScale = Vector3.LerpUnclamped(
                    battleSlotStartScale,
                    battleSlotTargetScale,
                    smoothTime
                );
            }

            yield return null;
        }

        SetTimelineArrowVisibility(targetArrowAlpha, showTimelineArrows);
        if (panelRectTransform != null)
            panelRectTransform.anchoredPosition = panelTargetPosition;

        if (battleSlotRectTransform != null)
        {
            battleSlotRectTransform.anchoredPosition = battleSlotTargetPosition;
            battleSlotRectTransform.localScale = battleSlotTargetScale;
        }
    }

    private bool ShouldShowTimelineArrows(float targetY) =>
        !battleFinished && !showingRewardBag && !isBattleExecutionInProgress && Mathf.Approximately(targetY, reservationPositionY);

    private void SetTimelineArrowVisibility(float alpha, bool interactable)
    {
        timelineArrowAlpha = alpha;
        foreach (CanvasGroup group in timelineArrowGroups)
        {
            if (group == null)
                continue;

            group.alpha = alpha;
            if (group.interactable != interactable)
                group.interactable = interactable;
            if (group.blocksRaycasts != interactable)
                group.blocksRaycasts = interactable;
        }
    }

    private void SetPanelPositionYImmediate(float targetY)
    {
        bool showTimelineArrows = ShouldShowTimelineArrows(targetY);
        SetTimelineArrowVisibility(showTimelineArrows ? 1f : 0f, showTimelineArrows);
        if (Mathf.Approximately(targetY, executionPositionY))
            ReturnCameraToDefaultForPanelDown();

        if (panelRectTransform == null)
            panelRectTransform = battleSectionRect;

        if (panelRectTransform == null)
            return;

        Vector2 position = panelRectTransform.anchoredPosition;
        position.y = targetY;
        panelRectTransform.anchoredPosition = position;

        if (battleSlotRectTransform != null)
        {
            Vector2 battleSlotPosition = battleSlotRectTransform.anchoredPosition;
            battleSlotPosition.y = ResolveBattleSlotTargetY(targetY);
            battleSlotRectTransform.anchoredPosition = battleSlotPosition;
            battleSlotRectTransform.localScale = Vector3.one * ResolveBattleSlotTargetScale(targetY);
        }
    }

    private void SetPanelAndBattleSlotDefaultImmediate(bool returnCameraToDefault = true)
    {
        if (showingRewardBag) return;
        StopPanelMoveCoroutine();
        if (lowerOnlyDuringBattleExecution && !BattleBossCinematicInputGate.IsIntroPlaying)
        {
            SetPanelPositionYImmediate(reservationPositionY);
            return;
        }

        SetTimelineArrowVisibility(0f, false);
        if (returnCameraToDefault)
            ReturnCameraToDefaultForPanelDown();

        if (panelRectTransform == null)
            panelRectTransform = battleSectionRect;

        if (panelRectTransform != null)
        {
            Vector2 panelPosition = panelRectTransform.anchoredPosition;
            panelPosition.y = executionPositionY;
            panelRectTransform.anchoredPosition = panelPosition;
        }

        if (battleSlotRectTransform != null)
        {
            Vector2 battleSlotPosition = battleSlotRectTransform.anchoredPosition;
            battleSlotPosition.y = battleSlotDefaultPositionY;
            battleSlotRectTransform.anchoredPosition = battleSlotPosition;
            battleSlotRectTransform.localScale = Vector3.one * battleSlotNormalScale;
        }
    }

    private float ResolveBattleSlotTargetY(float panelTargetY)
    {
        return Mathf.Approximately(panelTargetY, reservationPositionY)
            ? RaisedBattleSlotY
            : battleSlotExecutionPositionY;
    }

    private float ResolveBattleSlotTargetScale(float panelTargetY)
    {
        return battleSlotNormalScale;
    }

    private void PlayBattleSlotMovementSfxIfNeeded(float startY, float targetY)
    {
        if (Mathf.Approximately(startY, targetY))
            return;

        bool isMovingToReservation =
            Mathf.Approximately(targetY, battleSlotReservationPositionY) &&
            targetY > startY;

        bool isLeavingReservationDownward =
            Mathf.Approximately(startY, battleSlotReservationPositionY) &&
            targetY < startY;

        if (isMovingToReservation)
        {
            // 전투 입장이나 보스 등장 연출 뒤의 상승이 아니라, 전투 실행으로 내려갔다가 복귀할 때만 재생합니다.
            if (!battleSlotLoweredByExecution)
                return;

            battleSlotLoweredByExecution = false;
            PlayBattleSlotMoveSfx(
                playBattleSlotUpSfx,
                battleSlotUpSfxId,
                battleSlotUpSfxVolume);
            return;
        }

        if (isLeavingReservationDownward)
        {
            PlayBattleSlotMoveSfx(
                playBattleSlotDownSfx,
                battleSlotDownSfxId,
                battleSlotDownSfxVolume);
        }
    }

    private void PlayBattleSlotMoveSfx(bool play, string sfxId, float volume)
    {
        if (!play || string.IsNullOrWhiteSpace(sfxId))
            return;

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
        {
            Debug.LogWarning(
                $"[{nameof(BattleCharacterPanelUI)}] BattleSlot SFX를 재생할 AudioManager.Instance가 없습니다.",
                this);
            return;
        }

        if (!audioManager.TryGetSfxData(sfxId, out _))
        {
            Debug.LogWarning(
                $"[{nameof(BattleCharacterPanelUI)}] BattleSlot SFX ID를 찾을 수 없습니다: {sfxId}",
                this);
            return;
        }

        // 같은 ID가 짧은 시간 안에 다시 호출되더라도 중복 재생하지 않습니다.
        // unscaledTime을 사용해 게임 일시정지/배속 상태와 무관하게 실제 시간 기준으로 처리합니다.
        float now = Time.unscaledTime;
        if (battleSlotSfxCooldown > 0f &&
            lastBattleSlotSfxPlayTimes.TryGetValue(sfxId, out float lastPlayedAt) &&
            now - lastPlayedAt < battleSlotSfxCooldown)
            return;

        audioManager.PlaySfx(sfxId, Mathf.Clamp01(volume));
        lastBattleSlotSfxPlayTimes[sfxId] = now;
    }

    private void StopPanelMoveCoroutine()
    {
        if (panelMoveCoroutine == null)
            return;

        StopCoroutine(panelMoveCoroutine);
        panelMoveCoroutine = null;
    }

    private bool hintsUsingGamepad;
    private bool hintsDuringExecution;
    private GamepadControlProfile hintProfile;
    private bool gamepadHintsSuppressed;
    private UnityEngine.InputSystem.Gamepad hintGamepad;

    private void Update()
    {
        if (battleSectionRect == null || !battleSectionRect.gameObject.activeInHierarchy) return;
        if (!showingRewardBag)
        {
            HandleBattleKeyboardShortcuts();
            return;
        }
        if (IsTypingInputFieldSelected() || TutorialBattleSequence.IsPresentationRunning) return;
        for (int i = 0; i < PartySlotCount; i++)
        {
            KeyCode key = BattleKeyboardShortcutBindings.GetCharacterKey(i);
            if (Input.GetKeyDown(key) || (key == KeyCode.Alpha1 + i && Input.GetKeyDown(KeyCode.Keypad1 + i)))
                SelectPartyIndex(i);
        }
    }

    private void RefreshShortcutHintsIfChanged()
    {
        bool usingGamepad = GamepadNavigationRouter.UsingGamepad;
        bool suppressed = usingGamepad && GamepadNavigationRouter.AreControlHintsSuppressed;
        var pad = usingGamepad ? UnityEngine.InputSystem.Gamepad.current : null;
        var profile = usingGamepad ? GamepadNavigationRouter.ActiveProfile : null;
        if (hintsUsingGamepad == usingGamepad && gamepadHintsSuppressed == suppressed && hintGamepad == pad &&
            hintsDuringExecution == isBattleExecutionInProgress && hintProfile == profile)
            return;

        hintProfile = profile;
        hintsUsingGamepad = usingGamepad;
        gamepadHintsSuppressed = suppressed;
        hintGamepad = pad;
        RefreshShortcutKeyLabels();
    }

    private void HandleBattleKeyboardShortcuts()
    {
        if (BattleBossCinematicInputGate.IsBlocked) return;
        if (TutorialGuideController.IsModalOpen) return;
        if (UIPanelButton.IsMenuPanelOpen)
            return;

        if (!isActiveAndEnabled || IsTypingInputFieldSelected() || UIManager.Instance?.IsConfirmDialogOpen == true)
            return;

        EnsureTurnExecutor();
        if (turnExecutor != null && !turnExecutor.CanAcceptPlayerInput)
            return;

        // 첫 전투 데이터 기반 튜토리얼은 안내 단계에서 허용한 단축키만 실행합니다.
        if (TutorialBattleSequence.IsPresentationRunning)
        {
            if (TutorialBattleSequence.IsShortcutAllowed(BattleKeyboardShortcutBindings.Move) && Input.GetKeyDown(BattleKeyboardShortcutBindings.Move))
            {
                OnMoveButtonClicked();
            }
            if (TutorialBattleSequence.IsShortcutAllowed(BattleKeyboardShortcutBindings.Skill01) && Input.GetKeyDown(BattleKeyboardShortcutBindings.Skill01))
            {
                StartKeyboardSkillWithRangePreview(0, skill01Button);
            }
            // Sheet-driven tutorial steps decide whether the Flip shortcut is allowed.
            // IsFinalTutorialRunning is a retired compatibility flag and is always false.
            if (TutorialBattleSequence.IsShortcutAllowed(BattleKeyboardShortcutBindings.Flip) && Input.GetKeyDown(BattleKeyboardShortcutBindings.Flip))
            {
                OnFlipButtonClicked();
            }
            if (TutorialFocusGuideRunner.IsRunning)
            {

                if (TutorialBattleSequence.IsShortcutAllowed(BattleKeyboardShortcutBindings.Skill04) && Input.GetKeyDown(BattleKeyboardShortcutBindings.Skill04))
                {
                    StartKeyboardSkillWithRangePreview(3, skill04Button);
                }
            }
            return;
        }

        if (BattleFirstTutorialController.IsInputRestricted)
        {
            if (Input.GetKeyDown(BattleKeyboardShortcutBindings.Move) && BattleFirstTutorialController.CanSelectMove)
            {
                OnMoveButtonClicked();
            }

            if (Input.GetKeyDown(BattleKeyboardShortcutBindings.Skill01) && BattleFirstTutorialController.CanSelectSkill01)
            {
                StartKeyboardSkillWithRangePreview(0, skill01Button);
            }

            return;
        }

        if (Input.GetKeyDown(BattleKeyboardShortcutBindings.Undo) &&
            UIManager.Instance?.IsOptionPanelOpen != true && UIManager.Instance?.IsRecordPanelOpen != true &&
            !UIManager.WasModalPanelClosedByBackInputThisFrame &&
            (BattleKeyboardShortcutBindings.Undo != KeyCode.Mouse1 || !BattleMonsterInfoCanvasUI.TryHandleRightClickIfOpen()))
            OnCancelButtonClicked();

        if (Input.GetKeyDown(BattleKeyboardShortcutBindings.Move))
        {
            OnMoveButtonClicked();
        }

        if (Input.GetKeyDown(BattleKeyboardShortcutBindings.Flip))
        {
            OnFlipButtonClicked();
        }


        pressedSkillSlots.Clear();
        pressedSkillButtons.Clear();
        CollectPressedSkill(BattleKeyboardShortcutBindings.Skill01, 0, skill01Button, pressedSkillSlots, pressedSkillButtons);
        CollectPressedSkill(BattleKeyboardShortcutBindings.Skill02, 1, skill02Button, pressedSkillSlots, pressedSkillButtons);
        CollectPressedSkill(BattleKeyboardShortcutBindings.Skill03, 2, skill03Button, pressedSkillSlots, pressedSkillButtons);
        CollectPressedSkill(BattleKeyboardShortcutBindings.Skill04, 3, skill04Button, pressedSkillSlots, pressedSkillButtons);
        for (int i = 0; i < pressedSkillSlots.Count; i++)
            StartKeyboardSkillWithRangePreview(pressedSkillSlots[i], pressedSkillButtons[i]);
    }

    private void StartKeyboardSkillWithRangePreview(int displaySlotIndex, Button sourceButton)
    {
        UseSkillSlot(displaySlotIndex, sourceButton, keyboardSkillRangePreviewDuration);
    }

    private static void CollectPressedSkill(
        KeyCode key,
        int displaySlotIndex,
        Button sourceButton,
        List<int> slots,
        List<Button> buttons)
    {
        if (!Input.GetKeyDown(key)) return;
        slots.Add(displaySlotIndex);
        buttons.Add(sourceButton);
    }

    private static bool IsTypingInputFieldSelected()
    {
        if (EventSystem.current == null)
            return false;

        GameObject selectedObject = EventSystem.current.currentSelectedGameObject;
        if (selectedObject == null)
            return false;

        return selectedObject.GetComponent<TMP_InputField>() != null;
    }

    // 보스 입장 연출 동안에는 신호 순서와 상관없이 패널/BattleSlot을 전투 실행 중처럼 내려 둡니다.
    // 카메라는 건드리지 않아 인트로 카메라와 충돌하지 않습니다. 인트로가 끝나면 기존 흐름대로 올라옵니다.
    private void EnforceBossIntroPanelDown()
    {
        if (!lowerOnlyDuringBattleExecution || showingRewardBag || !BattleBossCinematicInputGate.IsIntroPlaying)
            return;

        if (panelRectTransform == null)
            panelRectTransform = battleSectionRect;
        if (panelRectTransform == null || !panelRectTransform.gameObject.activeInHierarchy)
            return;

        if (Mathf.Abs(panelRectTransform.anchoredPosition.y - executionPositionY) <= 0.01f)
            return;

        SetPanelAndBattleSlotDefaultImmediate(returnCameraToDefault: false);
    }

    private void LateUpdate()
    {
        EnforceBossIntroPanelDown();

        if (boundHudRoot != ActivePartyHud())
        {
            ResolvePartyReferences();
            ResolveShortcutKeyLabels();
            RefreshShortcutKeyLabels();
        }
        RefreshShortcutHintsIfChanged();
        UpdateSkillTooltipHoverRetention();
        if (isSkillTooltipVisible)
            UpdateSkillTooltipPosition();
        UpdateAllSkillEffectTooltips();
        if (isEquipmentTooltipVisible)
            UpdateEquipmentTooltipPosition();

        RefreshPartyFromRuntimeStore();
        RefreshChangedPartySlots();
        AnimatePartyResourceFills();
        AnimatePartySlotScales();
        if (showingPartyStatusPreview) LayoutPartyStatusTooltips();

        // 다른 UI 갱신이나 레이아웃 처리로 BattleSlot의 위치만 되돌아가는 경우를 막습니다.
        // 전투 진행 중에는 이동 애니메이션이 끝난 뒤 Y 위치만 고정하고 BattleSlot 크기는 기본 크기를 유지합니다.
        if (isBattleExecutionInProgress && panelMoveCoroutine == null && !showingRewardBag &&
            battleSectionRect != null && battleSectionRect.gameObject.activeInHierarchy)
            EnforceBattleSlotExecutionState();

        if (boundRuntime == null)
            return;

        int activeSlotIndex = battleTimelineController != null
            ? battleTimelineController.ActiveSlotIndex
            : -1;
        int reservationVersion = battleTimelineController != null
            ? battleTimelineController.ReservationVersion
            : -1;
        if (pendingSkillReservationVersion >= 0)
        {
            if (reservationVersion != pendingSkillReservationVersion)
            {
                Button registeredButton = pendingSkillReservationButton;
                pendingSkillReservationVersion = -1;
                pendingSkillReservationButton = null;
                RestartSkillTooltipAfterReservation(registeredButton);
            }
            else if (Time.unscaledTime >= pendingSkillReservationUntil)
            {
                pendingSkillReservationVersion = -1;
                pendingSkillReservationButton = null;
            }
        }

        if (activeSlotIndex != lastPreviewTimelineSlotIndex ||
            reservationVersion != lastPreviewReservationVersion)
        {
            lastPreviewTimelineSlotIndex = activeSlotIndex;
            lastPreviewReservationVersion = reservationVersion;
            RefreshSkillList();
            RefreshMoveButton();

            if (displayedSkillInfoData != null)
                ShowSkillInfo(displayedSkillInfoData);
        }

        if (HasRuntimeDisplayChanged())
            Refresh();
    }

    private float RaisedBattleSlotY => battleFinished || showingRewardBag
        ? battleSlotDecorationPositionY : battleSlotReservationPositionY;

    internal void SyncBattleSlotWithBackground(float backgroundY, bool battleSectionVisible)
    {
        if (battleSlotRectTransform == null) return;
        Vector2 position = battleSlotRectTransform.anchoredPosition;
        float progress = Mathf.InverseLerp(BattleSceneController.HiddenPanelY,
            BattleSceneController.VisiblePanelY, backgroundY);
        float targetY = battleSectionVisible
            ? RaisedBattleSlotY
            : battleSlotDecorationPositionY;
        float y = Mathf.Lerp(battleSlotDefaultPositionY, targetY, progress);
        if (Mathf.Approximately(position.y, y)) return;
        position.y = y;
        battleSlotRectTransform.anchoredPosition = position;
    }

    private void EnforceBattleSlotExecutionState()
    {
        if (battleSlotRectTransform == null)
            return;

        Vector2 position = battleSlotRectTransform.anchoredPosition;
        position.y = battleSlotExecutionPositionY;
        battleSlotRectTransform.anchoredPosition = position;
        battleSlotRectTransform.localScale = Vector3.one * battleSlotNormalScale;
    }

    public void Bind(CharacterRuntimeData runtimeData)
    {
        ResolveSelectionContentReferences();

        StopNumberChangeCoroutine();
        hasDisplayedStats = false;
        boundRuntime = runtimeData;
        consumablePanel ??= GetComponentInChildren<BattleConsumablePanelUI>(true);
        consumablePanel?.Refresh();
        boundMaster = null;
        displayedSkillInfoData = null;
        lastPreviewTimelineSlotIndex = battleTimelineController != null
            ? battleTimelineController.ActiveSlotIndex
            : -1;
        lastPreviewReservationVersion = battleTimelineController != null
            ? battleTimelineController.ReservationVersion
            : -1;

        if (boundRuntime != null && DataManager.Instance != null &&
            DataManager.Instance.CharacterDatabase != null)
        {
            DataManager.Instance.CharacterDatabase.TryGet(
                boundRuntime.CharacterId,
                out boundMaster
            );
        }

        Refresh();
        ScheduleSelectionPanelPositionRefresh();
    }

    private void ShowDefaultSkillInfo()
    {
        SkillMasterData moveSkillData = ResolveSkillData(
            boundRuntime != null ? boundRuntime.MoveSkillId : string.Empty
        );

        if (moveSkillData != null)
            ShowSkillInfo(moveSkillData);
    }

    public void Refresh()
    {
        if (boundRuntime == null)
        {
            Clear();
            return;
        }

        // Char01~03 / Char_Select / Active를 모두 이 컴포넌트에서 갱신합니다.
        RefreshPartyFromRuntimeStore();
        for (int i = 0; i < partySlots.Length; i++)
            RefreshPartySlot(i);
        RefreshSkillList();
        RefreshMoveButton();
        consumablePanel?.Refresh();
        CaptureRuntimeDisplayState();
        RefreshHoveredSkillTooltip();
    }

    private void RefreshHoveredSkillTooltip()
    {
        if (skillReservationTooltipRestarting)
            return;

        if (!isSkillTooltipVisible || isPassiveSkillTooltip || hoveredActiveSkillButton == null)
            return;

        Button button = hoveredActiveSkillButton;
        int slot = button == skill01Button ? 0 : button == skill02Button ? 1 :
                   button == skill03Button ? 2 : button == skill04Button ? 3 : -1;
        if (slot < 0 || boundRuntime == null)
        {
            HideSkillTooltip();
            return;
        }

        SkillMasterData currentSkill = ResolveSkillData(GetSkillIdForDisplaySlot(slot));
        if (currentSkill == null)
        {
            HideSkillTooltip();
            return;
        }

        skillTooltipAnchor = null;
        isPassiveSkillTooltip = false;
        ShowSkillTooltip(currentSkill);
    }

    private void ShowHoveredActiveSkillTooltip(Button button, SkillMasterData skillData)
    {
        hoveredActiveSkillButton = button;
        skillTooltipAnchor = null;
        isPassiveSkillTooltip = false;
        ShowSkillTooltip(skillData);
    }

    private bool HasRuntimeDisplayChanged()
    {
        int maxHp = ResolveMaxHp();
        int maxCost = ResolveMaxCost();
        int maxResource = ResolveMaxResource();
        int recovery = ResolveRecovery();
        int statusEffectHash = CalculateStatusEffectHash();
        int skillLoadoutHash = CalculateSkillLoadoutHash();
        int runeLoadoutHash = CalculateRuneLoadoutHash();
        int passiveRelicLoadoutHash = CalculatePassiveRelicLoadoutHash();

        return lastPreviewHp != boundRuntime.PreviewHP ||
               lastPreviewCost != boundRuntime.PreviewCost ||
               lastPreviewShield != boundRuntime.PreviewShield ||
               lastPreviewResource != boundRuntime.PreviewResource ||
               lastMaxHp != maxHp ||
               lastMaxCost != maxCost ||
               lastMaxResource != maxResource ||
               lastRecovery != recovery ||
               lastStatusEffectHash != statusEffectHash ||
               lastSkillLoadoutHash != skillLoadoutHash ||
               lastRuneLoadoutHash != runeLoadoutHash ||
               lastPassiveRelicLoadoutHash != passiveRelicLoadoutHash;
    }

    private void CaptureRuntimeDisplayState()
    {
        if (boundRuntime == null)
        {
            ResetRuntimeDisplayState();
            return;
        }

        lastPreviewHp = boundRuntime.PreviewHP;
        lastPreviewCost = boundRuntime.PreviewCost;
        lastPreviewShield = boundRuntime.PreviewShield;
        lastPreviewResource = boundRuntime.PreviewResource;
        lastMaxHp = ResolveMaxHp();
        lastMaxCost = ResolveMaxCost();
        lastMaxResource = ResolveMaxResource();
        lastRecovery = ResolveRecovery();
        lastStatusEffectHash = CalculateStatusEffectHash();
        lastSkillLoadoutHash = CalculateSkillLoadoutHash();
        lastRuneLoadoutHash = CalculateRuneLoadoutHash();
        lastPassiveRelicLoadoutHash = CalculatePassiveRelicLoadoutHash();
    }

    private void ResetRuntimeDisplayState()
    {
        lastPreviewHp = int.MinValue;
        lastPreviewCost = int.MinValue;
        lastPreviewShield = int.MinValue;
        lastPreviewResource = int.MinValue;
        lastPreviewReservationVersion = int.MinValue;
        lastMaxHp = int.MinValue;
        lastMaxCost = int.MinValue;
        lastMaxResource = int.MinValue;
        lastRecovery = int.MinValue;
        lastStatusEffectHash = int.MinValue;
        lastSkillLoadoutHash = int.MinValue;
        lastRuneLoadoutHash = int.MinValue;
        lastPassiveRelicLoadoutHash = int.MinValue;
    }

    private int CalculateSkillLoadoutHash()
    {
        if (boundRuntime == null)
            return 0;

        unchecked
        {
            int hash = 17;
            hash = hash * 31 + GetSkillIdForDisplaySlot(0).GetHashCode();
            hash = hash * 31 + GetSkillIdForDisplaySlot(1).GetHashCode();
            hash = hash * 31 + GetSkillIdForDisplaySlot(2).GetHashCode();
            hash = hash * 31 + GetSkillIdForDisplaySlot(3).GetHashCode();
            hash = hash * 31 + (boundRuntime.MoveSkillId ?? string.Empty).GetHashCode();
            hash = hash * 31 + (boundRuntime.PassiveSkillId ?? string.Empty).GetHashCode();

            string activeRelicId = ActiveRelicRuntimeUtility.GetActiveRelicId(boundRuntime);
            hash = hash * 31 + (activeRelicId ?? string.Empty).GetHashCode();


            return hash;
        }
    }

    private int CalculateRuneLoadoutHash()
    {
        if (boundRuntime == null || boundRuntime.EquippedRuneIds == null)
            return 0;

        unchecked
        {
            int hash = 17;
            int slotCount = Mathf.Min(6, boundRuntime.EquippedRuneIds.Length);

            for (int i = 0; i < slotCount; i++)
            {
                string runeId = boundRuntime.EquippedRuneIds[i] ?? string.Empty;
                hash = hash * 31 + runeId.GetHashCode();
            }

            return hash;
        }
    }

    private int CalculatePassiveRelicLoadoutHash()
    {
        if (boundRuntime == null || boundRuntime.EquippedRelicIds == null)
            return 0;

        unchecked
        {
            int hash = 17;

            for (int passiveSlotIndex = 0; passiveSlotIndex < 6; passiveSlotIndex++)
            {
                string relicId = GetEquippedPassiveRelicId(passiveSlotIndex);
                hash = hash * 31 + relicId.GetHashCode();
            }

            return hash;
        }
    }

    private int CalculateStatusEffectHash()
    {
        if (boundRuntime == null || boundRuntime.StatusEffects == null)
            return 0;

        unchecked
        {
            int hash = 17;
            hash = hash * 31 + boundRuntime.StatusEffects.Count;

            for (int i = 0; i < boundRuntime.StatusEffects.Count; i++)
            {
                StatusEffectRuntimeData effect = boundRuntime.StatusEffects[i];
                if (effect == null)
                {
                    hash = hash * 31;
                    continue;
                }

                hash = hash * 31 + (effect.EffectId != null ? effect.EffectId.GetHashCode() : 0);
                hash = hash * 31 + effect.Stack;
                hash = hash * 31 + effect.TurnCount;
                hash = hash * 31 + (effect.IsPassive ? 1 : 0);
                hash = hash * 31 + (effect.SourceSkillId != null ? effect.SourceSkillId.GetHashCode() : 0);
            }

            return hash;
        }
    }

    private void RefreshPortrait()
    {
        if (portraitImage == null)
            return;

        Sprite portrait = null;

        if (DataManager.Instance != null &&
            DataManager.Instance.CharacterIconDatabase != null)
        {
            DataManager.Instance.CharacterIconDatabase.TryGetPortrait(
                boundRuntime.CharacterId,
                out portrait
            );
        }

        portraitImage.sprite = portrait;
        portraitImage.enabled = portrait != null;
        portraitImage.preserveAspect = true;
    }

    private void RefreshCharacterName()
    {
        if (characterNameText == null)
            return;

        characterNameText.text = boundMaster != null &&
                                 !string.IsNullOrWhiteSpace(boundMaster.Name)
            ? GameDataLocalization.CharacterName(boundMaster)
            : boundRuntime.CharacterId;
    }


    private void EnsurePassiveIconHoverTarget()
    {
        if (passiveIconImage == null)
            return;

        passiveIconImage.raycastTarget = true;

        BattlePassiveIconHoverTarget hoverTarget =
            passiveIconImage.GetComponent<BattlePassiveIconHoverTarget>();

        if (hoverTarget == null)
            hoverTarget = passiveIconImage.gameObject.AddComponent<BattlePassiveIconHoverTarget>();

        hoverTarget.Configure(ShowPassiveHoverInfo, HidePassiveHoverInfo);
    }

    private void ShowPassiveHoverInfo()
    {
        ResolveSelectionContentReferences();

        if (passiveBack == null || passiveText == null || boundRuntime == null || boundMaster == null)
        {
            HidePassiveHoverInfo();
            return;
        }

        string passiveSkillId = boundRuntime.PassiveSkillId;
        SkillMasterData passiveSkillData = ResolveSkillData(passiveSkillId);

        if (passiveSkillData == null)
        {
            HidePassiveHoverInfo();
            return;
        }

        string regeneration = (boundMaster.Regeneration ?? string.Empty)
            .Replace("\r\n", " ")
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Trim();
        string details = SkillDescriptionFormatter.Format(passiveSkillData)
            .Replace("\r\n", " ")
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Trim();

        SkillEffectInlineIconUtility.SetText(passiveText, regeneration + "\n" + details);
        ShowPassiveHoverInfoWithFade();
    }

    private void HidePassiveHoverInfo()
    {
        if (passiveBack == null)
            return;

        EnsurePassiveBackCanvasGroup();

        if (passiveHoverFadeCoroutine != null)
            StopCoroutine(passiveHoverFadeCoroutine);

        if (!passiveBack.activeSelf)
        {
            if (passiveBackCanvasGroup != null)
                passiveBackCanvasGroup.alpha = 0f;
            return;
        }

        passiveHoverFadeCoroutine = StartCoroutine(FadePassiveBackRoutine(0f, true));
    }

    private void ShowPassiveHoverInfoWithFade()
    {
        if (passiveBack == null)
            return;

        EnsurePassiveBackCanvasGroup();

        if (passiveHoverFadeCoroutine != null)
            StopCoroutine(passiveHoverFadeCoroutine);

        if (!passiveBack.activeSelf)
        {
            passiveBack.SetActive(true);
            if (passiveBackCanvasGroup != null)
                passiveBackCanvasGroup.alpha = 0f;
        }

        passiveHoverFadeCoroutine = StartCoroutine(FadePassiveBackRoutine(1f, false));
    }

    private void EnsurePassiveBackCanvasGroup()
    {
        if (passiveBack == null)
            return;

        if (passiveBackCanvasGroup == null)
            passiveBackCanvasGroup = passiveBack.GetComponent<CanvasGroup>();

        if (passiveBackCanvasGroup == null)
            passiveBackCanvasGroup = passiveBack.AddComponent<CanvasGroup>();

        passiveBackCanvasGroup.interactable = false;
        passiveBackCanvasGroup.blocksRaycasts = false;
    }

    private IEnumerator FadePassiveBackRoutine(float targetAlpha, bool deactivateWhenFinished)
    {
        EnsurePassiveBackCanvasGroup();

        if (passiveBackCanvasGroup == null)
        {
            if (deactivateWhenFinished && passiveBack != null)
                passiveBack.SetActive(false);
            passiveHoverFadeCoroutine = null;
            yield break;
        }

        float startAlpha = passiveBackCanvasGroup.alpha;
        float duration = Mathf.Max(0f, passiveHoverFadeDuration);

        if (duration <= 0f)
        {
            passiveBackCanvasGroup.alpha = targetAlpha;
        }
        else
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                passiveBackCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
                yield return null;
            }

            passiveBackCanvasGroup.alpha = targetAlpha;
        }

        if (deactivateWhenFinished && passiveBack != null)
            passiveBack.SetActive(false);

        passiveHoverFadeCoroutine = null;
    }

    private void RefreshPassiveSkill()
    {
        string passiveSkillId = boundRuntime != null
            ? boundRuntime.PassiveSkillId
            : string.Empty;

        SkillMasterData passiveSkillData = ResolveSkillData(passiveSkillId);
        Sprite passiveIcon = ResolveSkillIcon(passiveSkillId, passiveSkillData);
        bool hasPassive = passiveSkillData != null;

        if (passiveIconImage != null)
        {
            passiveIconImage.sprite = passiveIcon;
            passiveIconImage.enabled = passiveIcon != null;
            passiveIconImage.gameObject.SetActive(passiveIcon != null);
            passiveIconImage.preserveAspect = true;
        }

    }

    private void ClearPassiveSkill()
    {
        if (passiveIconImage != null)
        {
            passiveIconImage.sprite = null;
            passiveIconImage.enabled = false;
            passiveIconImage.gameObject.SetActive(false);
        }

    }

    private void RefreshSkillList()
    {
        RefreshSkillSlot(skill01Button, skill01IconImage, skill01NameText, GetSkillIdForDisplaySlot(0));
        RefreshSkillSlot(skill02Button, skill02IconImage, skill02NameText, GetSkillIdForDisplaySlot(1));
        RefreshSkillSlot(skill03Button, skill03IconImage, skill03NameText, GetSkillIdForDisplaySlot(2));
        RefreshSkillSlot(skill04Button, skill04IconImage, skill04NameText, GetSkillIdForDisplaySlot(3));
    }


    private void RefreshRuneList()
    {
        RefreshRuneSlot(rune01Image, GetEquippedRuneId(0));
        RefreshRuneSlot(rune02Image, GetEquippedRuneId(1));
        RefreshRuneSlot(rune03Image, GetEquippedRuneId(2));
        RefreshRuneSlot(rune04Image, GetEquippedRuneId(3));
        RefreshRuneSlot(rune05Image, GetEquippedRuneId(4));
        RefreshRuneSlot(rune06Image, GetEquippedRuneId(5));
    }

    private string GetEquippedRuneId(int slotIndex)
    {
        if (boundRuntime == null ||
            boundRuntime.EquippedRuneIds == null ||
            slotIndex < 0 ||
            slotIndex >= boundRuntime.EquippedRuneIds.Length)
        {
            return string.Empty;
        }

        return boundRuntime.EquippedRuneIds[slotIndex] ?? string.Empty;
    }

    private void RefreshRuneSlot(Image runeImage, string runeId)
    {
        if (runeImage == null)
            return;

        Sprite runeIcon = null;
        bool hasRune = !string.IsNullOrWhiteSpace(runeId);

        if (hasRune &&
            DataManager.Instance != null &&
            DataManager.Instance.RuneIconDatabase != null)
        {
            DataManager.Instance.RuneIconDatabase.TryGetIcon(runeId, out runeIcon);
        }

        bool showImage = hasRune && runeIcon != null;
        runeImage.sprite = runeIcon;
        runeImage.enabled = showImage;
        runeImage.gameObject.SetActive(showImage);
        runeImage.preserveAspect = true;
        runeImage.raycastTarget = showImage;

        SetEquipmentSlotEmptyTextVisible(runeImage, !hasRune);
        EnsureEquipmentIconHoverTarget(
            runeImage,
            showImage ? () => ShowRuneHoverInfo(runeId) : null);
    }

    private void ClearRuneList()
    {
        RefreshRuneSlot(rune01Image, string.Empty);
        RefreshRuneSlot(rune02Image, string.Empty);
        RefreshRuneSlot(rune03Image, string.Empty);
        RefreshRuneSlot(rune04Image, string.Empty);
        RefreshRuneSlot(rune05Image, string.Empty);
        RefreshRuneSlot(rune06Image, string.Empty);
    }

    private void RefreshPassiveRelicList()
    {
        RefreshPassiveRelicSlot(relic01Image, GetEquippedPassiveRelicId(0));
        RefreshPassiveRelicSlot(relic02Image, GetEquippedPassiveRelicId(1));
        RefreshPassiveRelicSlot(relic03Image, GetEquippedPassiveRelicId(2));
        RefreshPassiveRelicSlot(relic04Image, GetEquippedPassiveRelicId(3));
        RefreshPassiveRelicSlot(relic05Image, GetEquippedPassiveRelicId(4));
        RefreshPassiveRelicSlot(
            relic06Image,
            GetEquippedPassiveRelicId(5),
            BattleErosionEffectService.IsRelicSlotLocked(BattleErosionEffectService.LastRelicSlotIndex));
    }

    private string GetEquippedPassiveRelicId(int passiveSlotIndex)
    {
        int equippedRelicIndex = passiveSlotIndex + 1;

        if (boundRuntime == null ||
            boundRuntime.EquippedRelicIds == null ||
            passiveSlotIndex < 0 ||
            equippedRelicIndex >= boundRuntime.EquippedRelicIds.Length)
        {
            return string.Empty;
        }

        return boundRuntime.EquippedRelicIds[equippedRelicIndex] ?? string.Empty;
    }

    private void RefreshPassiveRelicSlot(Image relicImage, string relicId, bool isLocked = false)
    {
        if (relicImage == null)
            return;

        Sprite relicIcon = null;
        bool hasRelic = !string.IsNullOrWhiteSpace(relicId);

        if (isLocked)
        {
            relicIcon = lockedRelicSlotSprite;
        }
        else if (hasRelic &&
            DataManager.Instance != null &&
            DataManager.Instance.RelicIconDatabase != null)
        {
            DataManager.Instance.RelicIconDatabase.TryGetIcon(relicId, out relicIcon);
        }

        bool showImage = (isLocked || hasRelic) && relicIcon != null;
        relicImage.sprite = relicIcon;
        relicImage.color = isLocked ? lockedRelicSlotColor : Color.white;
        relicImage.enabled = showImage;
        relicImage.gameObject.SetActive(showImage);
        relicImage.preserveAspect = true;
        relicImage.raycastTarget = showImage;

        SetEquipmentSlotEmptyTextVisible(relicImage, !hasRelic && !isLocked);
        EnsureEquipmentIconHoverTarget(
            relicImage,
            showImage && !isLocked ? () => ShowRelicHoverInfo(relicId) : null);
    }

    private void ClearPassiveRelicList()
    {
        RefreshPassiveRelicSlot(relic01Image, string.Empty);
        RefreshPassiveRelicSlot(relic02Image, string.Empty);
        RefreshPassiveRelicSlot(relic03Image, string.Empty);
        RefreshPassiveRelicSlot(relic04Image, string.Empty);
        RefreshPassiveRelicSlot(relic05Image, string.Empty);
        RefreshPassiveRelicSlot(relic06Image, string.Empty);
    }

    private void EnsureEquipmentIconHoverTarget(Image iconImage, Action onPointerEnter)
    {
        if (iconImage == null)
            return;

        BattleEquipmentIconHoverTarget hoverTarget =
            iconImage.GetComponent<BattleEquipmentIconHoverTarget>();

        if (hoverTarget == null)
            hoverTarget = iconImage.gameObject.AddComponent<BattleEquipmentIconHoverTarget>();

        hoverTarget.Configure(
            onPointerEnter,
            HidePassiveHoverInfo,
            iconImage.transform.parent,
            onPointerEnter != null);
    }

    private static void SetEquipmentSlotEmptyTextVisible(Image iconImage, bool visible)
    {
        if (iconImage == null || iconImage.transform.parent == null)
            return;

        Transform textTransform = iconImage.transform.parent.Find("Text (TMP)");
        if (textTransform == null)
            return;

        textTransform.gameObject.SetActive(visible);
    }

    private void ShowRuneHoverInfo(string runeId)
    {
        ResolveSelectionContentReferences();

        if (passiveBack == null || passiveText == null ||
            string.IsNullOrWhiteSpace(runeId) ||
            DataManager.Instance == null ||
            DataManager.Instance.RuneDatabase == null ||
            !DataManager.Instance.RuneDatabase.TryGet(runeId, out RuneData runeData) ||
            runeData == null)
        {
            HidePassiveHoverInfo();
            return;
        }

        string name = NormalizeHoverInfoLine(GameDataLocalization.RuneName(runeData));
        string details = NormalizeHoverInfoLine(GameDataLocalization.RuneEffectDescription(runeData));

        passiveText.text = name + "\n" + details;
        ShowPassiveHoverInfoWithFade();
    }

    private void ShowRelicHoverInfo(string relicId)
    {
        ResolveSelectionContentReferences();

        if (passiveBack == null || passiveText == null ||
            string.IsNullOrWhiteSpace(relicId) ||
            DataManager.Instance == null ||
            DataManager.Instance.RelicDatabase == null ||
            !DataManager.Instance.RelicDatabase.TryGet(relicId, out RelicData relicData) ||
            relicData == null)
        {
            HidePassiveHoverInfo();
            return;
        }

        string name = NormalizeHoverInfoLine(GameDataLocalization.RelicName(relicData));
        string details = NormalizeHoverInfoLine(GameDataLocalization.RelicEffectDescription(relicData));

        passiveText.text = name + "\n" + details;
        ShowPassiveHoverInfoWithFade();
    }

    private static string NormalizeHoverInfoLine(string value)
    {
        return (value ?? string.Empty)
            .Replace("\r\n", " ")
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Trim();
    }

    // 전환 버튼은 캐릭터가 선택되어 있을 때만 활성화합니다.
    private void ApplyFlipButtonAvailability(bool available)
    {
        if (flipButton == null)
            return;

        flipButton.interactable = available;
        ApplyActionGraphicAvailability(FindChildComponent<Image>(flipButton.transform, "Icon"), available);
        Graphic label = FindChildComponent<TMP_Text>(flipButton.transform, "Text");
        if (label == null) label = FindChildComponent<Text>(flipButton.transform, "Text");
        ApplyActionGraphicAvailability(label, available);
    }

    private void RefreshMoveButton()
    {
        ApplyFlipButtonAvailability(boundRuntime != null);
        string moveSkillId = boundRuntime != null
            ? boundRuntime.MoveSkillId
            : string.Empty;

        SkillMasterData moveSkillData = ResolveSkillData(moveSkillId);
        // 이동 버튼은 플립/취소처럼 캐릭터와 상관없이 고정 아이콘과 이름을 사용합니다.
        Sprite moveIcon = defaultMoveIcon;
        bool hasMoveSkill = moveSkillData != null;

        if (moveButton != null)
        {
            moveButton.interactable = hasMoveSkill && CanUseSkillWithPreviewResource(moveSkillData);
            ApplyActionGraphicAvailability(moveIconImage, moveButton.interactable);
            ApplyActionGraphicAvailability(moveNameText, moveButton.interactable);
            Graphic label = FindChildComponent<TMP_Text>(moveButton.transform, "Text");
            if (label == null) label = FindChildComponent<Text>(moveButton.transform, "Text");
            ApplyActionGraphicAvailability(label, moveButton.interactable);
        }

        if (moveIconImage != null)
        {
            moveIconImage.sprite = moveIcon;
            moveIconImage.enabled = moveIcon != null;
            moveIconImage.preserveAspect = true;
        }

        if (moveNameText != null)
        {
            // 정적 번역기가 덮어쓰지 않도록 보호하고, 캐릭터가 없을 때는 공통 '이동' 번역을 표시합니다.
            LocalizedTMPText.ProtectDynamicOwnership(moveNameText);
            moveNameText.text = GameLocalization.Get("common.move", "이동");
        }

        ConfigureButtonHover(moveButton, "Background", "Background2", moveSkillData);
    }

    private void RefreshItemButton()
    {
        ActiveRelicAvailability availability = GetActiveRelicAvailability();
        bool hasRelic = availability != null && availability.RelicData != null;
        bool canUse = hasRelic && availability.CanUse && availability.RemainingUses > 0;

        if (itemButton != null)
        {
            itemButton.interactable = canUse;
        }

        if (itemIconImage != null)
        {
            Sprite relicIcon = ResolveRelicIcon(availability?.RelicId);
            itemIconImage.sprite = relicIcon;
            itemIconImage.enabled = relicIcon != null;
            itemIconImage.preserveAspect = true;
        }

        if (itemValueText != null)
        {
            int remaining = hasRelic ? Mathf.Max(0, availability.RemainingUses) : 0;
            int maxUses = hasRelic ? Mathf.Max(0, availability.MaxUses) : 0;
            itemValueText.text = $"{remaining}/{maxUses}";
        }

        ApplyItemButtonEquippedVisual(hasRelic, canUse);
        ConfigureButtonHover(
            itemButton,
            null,
            "Back2",
            null,
            BattleCharacterSkillLineFeedbackMode.PersistentExternal,
            () => activeRelicTargetingController != null && activeRelicTargetingController.IsTargeting);
    }

    private void ApplyItemButtonEquippedVisual(bool hasActiveRelic, bool canUse)
    {
        // 실제 프리팹 구조: Active/Compound/{Back, Icon, Compound, Line, Key}
        // 인스펙터 연결 없이 이름으로 자동 탐색합니다.
        Image backgroundImage = itemBackImage != null
            ? itemBackImage
            : (itemButton != null ? FindChildImage(itemButton.transform, "Back") : null);
        Image lineImage = itemLineImage != null
            ? itemLineImage
            : (itemButton != null ? FindChildImage(itemButton.transform, "Line") : null);

        itemBackImage = backgroundImage;
        itemLineImage = lineImage;

        CaptureSkillSlotOriginalColor(backgroundImage);
        CaptureSkillSlotOriginalColor(lineImage);
        CaptureSkillSlotOriginalColor(itemIconImage);
        CaptureSkillSlotOriginalColor(itemValueText);

        if (!hasActiveRelic)
        {
            RestoreSkillSlotOriginalRgb(backgroundImage);
            SetImageRgbPreserveAlpha(lineImage, 0x77, 0x77, 0x77);
            SetImageRgbPreserveAlpha(itemIconImage, 0x77, 0x77, 0x77);
            SetTextRgbPreserveAlpha(itemValueText, 0x77, 0x77, 0x77);
            return;
        }

        RestoreSkillSlotOriginalRgb(backgroundImage);
        if (canUse)
            RestoreSkillSlotOriginalRgb(itemValueText);
        else
            SetTextRgbPreserveAlpha(itemValueText, 0x77, 0x77, 0x77);
        SetImageRgbPreserveAlpha(lineImage, 0xA9, 0xB1, 0xBE);
        SetImageRgbPreserveAlpha(
            itemIconImage,
            canUse ? (byte)0xFF : (byte)0x77,
            canUse ? (byte)0xFF : (byte)0x77,
            canUse ? (byte)0xFF : (byte)0x77);
    }

    private ActiveRelicAvailability GetActiveRelicAvailability()
    {
        if (boundRuntime == null ||
            DataManager.Instance == null ||
            DataManager.Instance.CompoundDatabase == null)
        {
            return null;
        }

        activeRelicService ??= new ActiveRelicService(DataManager.Instance.CompoundDatabase);
        return activeRelicService.GetAvailability(boundRuntime);
    }

    private static SkillMasterData ResolveSkillData(string skillId)
    {
        if (string.IsNullOrWhiteSpace(skillId) ||
            DataManager.Instance == null ||
            DataManager.Instance.SkillDatabase == null)
        {
            return null;
        }

        DataManager.Instance.SkillDatabase.TryGet(skillId, out SkillMasterData skillData);
        return skillData;
    }

    private static Sprite ResolveSkillIcon(string skillId, SkillMasterData skillData)
    {
        if (skillData != null && skillData.Icon != null)
            return skillData.Icon;

        if (string.IsNullOrWhiteSpace(skillId) ||
            DataManager.Instance == null ||
            DataManager.Instance.SkillIconDatabase == null)
        {
            return null;
        }

        return DataManager.Instance.SkillIconDatabase.TryGetIcon(skillId, out Sprite icon)
            ? icon
            : null;
    }

    private static Sprite ResolveRelicIcon(string relicId)
    {
        if (string.IsNullOrWhiteSpace(relicId) ||
            DataManager.Instance == null ||
            DataManager.Instance.RelicIconDatabase == null)
        {
            return null;
        }

        return DataManager.Instance.RelicIconDatabase.TryGetIcon(relicId, out Sprite icon)
            ? icon
            : null;
    }

    private void EnsureMoveAndItemButtonHoverEffects()
    {
        ConfigureButtonHover(
            moveButton,
            "Background",
            "Background2",
            ResolveSkillData(boundRuntime?.MoveSkillId));

        ConfigureButtonHover(
            itemButton,
            null,
            "Back2",
            null,
            BattleCharacterSkillLineFeedbackMode.PersistentExternal,
            () => activeRelicTargetingController != null && activeRelicTargetingController.IsTargeting);

        ConfigureButtonHover(
            flipButton,
            null,
            null,
            null,
            BattleCharacterSkillLineFeedbackMode.Instant);

        ConfigureButtonHover(
            cancelButton,
            null,
            null,
            null,
            BattleCharacterSkillLineFeedbackMode.Instant);

        ConfigureButtonHover(
            endButton,
            null,
            null,
            null,
            BattleCharacterSkillLineFeedbackMode.Instant);
    }

    private void ConfigureButtonHover(
        Button button,
        string normalBackgroundName,
        string hoverBackgroundName,
        SkillMasterData previewSkillData,
        BattleCharacterSkillLineFeedbackMode lineFeedbackMode = BattleCharacterSkillLineFeedbackMode.AutoSkill,
        Func<bool> persistentSelectionProvider = null)
    {
        if (button == null)
            return;

        BattleCharacterSkillHoverUI hover =
            button.GetComponent<BattleCharacterSkillHoverUI>();

        if (hover == null)
            hover = button.gameObject.AddComponent<BattleCharacterSkillHoverUI>();

        Image normalBackground = FindChildImage(button.transform, normalBackgroundName);
        Image hoverBackground = FindChildImage(button.transform, hoverBackgroundName);

        // Only Compound uses the simple action TooltipUI.
        bool isCompound = button == itemButton;
        hover.Configure(
            normalBackground,
            hoverBackground,
            button.GetComponent<RectTransform>(),
            previewSkillData,
            boundRuntime,
            data =>
            {
                if (!isCompound) return;
                equipmentTooltipAnchor = button.GetComponent<RectTransform>();
                ShowActionButtonTooltip(2);
            },
            isCompound ? (Action)HideEquipmentTooltip : null
        );

        hover.AllowDisabledHover = button == cancelButton || button == moveButton || button == flipButton;
        hover.SetLineFeedbackMode(lineFeedbackMode, persistentSelectionProvider);
    }

    private static Image FindChildImage(Transform root, string childName)
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
            return null;

        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child != null && child.name == childName)
                return child.GetComponent<Image>();
        }

        return null;
    }

    private void EnsureSkillButtonHoverEffects()
    {
        EnsureSkillButtonHoverEffect(skill01Button);
        EnsureSkillButtonHoverEffect(skill02Button);
        EnsureSkillButtonHoverEffect(skill03Button);
        EnsureSkillButtonHoverEffect(skill04Button);
    }

    private void EnsureTimelineSkillDragSources()
    {
        // 이동과 전환은 드래그로 등록하지 않습니다. (클릭/단축키 등록은 그대로) 스킬만 드래그 소스를 붙입니다.
        ConfigureTimelineSkillDragSource(skill01Button, skill01IconImage, 0);
        ConfigureTimelineSkillDragSource(skill02Button, skill02IconImage, 1);
        ConfigureTimelineSkillDragSource(skill03Button, skill03IconImage, 2);
        ConfigureTimelineSkillDragSource(skill04Button, skill04IconImage, 3);
    }

    private void ConfigureTimelineSkillDragSource(Button button, Image icon, int displaySlotIndex)
    {
        if (button == null)
            return;

        BattleCharacterSkillDragSource source =
            button.GetComponent<BattleCharacterSkillDragSource>();
        if (source == null)
            source = button.gameObject.AddComponent<BattleCharacterSkillDragSource>();
        source.Configure(this, displaySlotIndex, icon);
    }

    private void ConfigureTimelineFacingFlipDragSource(Button button, Image icon)
    {
        if (button == null)
            return;

        BattleCharacterSkillDragSource source =
            button.GetComponent<BattleCharacterSkillDragSource>();
        if (source == null)
            source = button.gameObject.AddComponent<BattleCharacterSkillDragSource>();
        source.ConfigureFacingFlip(this, icon);
    }

    public bool TryBeginTimelineSkillDrag(
        int displaySlotIndex,
        Image icon,
        PointerEventData eventData)
    {
        if (showingRewardBag) return false;
        if (boundRuntime == null || TimelineReservationDragContext.Active != null)
            return false;

        string skillId = displaySlotIndex < 0
            ? boundRuntime.MoveSkillId
            : GetSkillIdForDisplaySlot(displaySlotIndex);
        SkillMasterData skillData = ResolveSkillData(skillId);
        if (skillData == null)
            return false;

        if (displaySlotIndex < 0 && !BattleFirstTutorialController.CanSelectMove)
            return false;
        if (displaySlotIndex >= 0 && BattleFirstTutorialController.IsInputRestricted &&
            (displaySlotIndex != 0 || !BattleFirstTutorialController.CanSelectSkill01))
        {
            return false;
        }

        EnsureTurnExecutor();
        bool canAcceptInput = turnExecutor == null || turnExecutor.CanAcceptPlayerInput;
        bool hasPreviewResources = CanUseSkillWithPreviewResource(skillData);
        if (!CanBeginNewSkillDrag(canAcceptInput, hasPreviewResources))
            return false;

        TimelineReservationDragContext.BeginNewSkill(
            boundRuntime,
            skillData,
            icon != null ? icon.sprite : null,
            eventData);
        return TimelineReservationDragContext.Active != null;
    }

    public static bool CanBeginNewSkillDrag(
        bool canAcceptInput,
        bool hasPreviewResources)
    {
        return canAcceptInput && hasPreviewResources;
    }

    public bool TryBeginTimelineFacingFlipDrag(
        Image icon,
        PointerEventData eventData)
    {
        if (showingRewardBag) return false;
        if (boundRuntime == null || boundRuntime.IsDead ||
            TimelineReservationDragContext.Active != null)
        {
            return false;
        }

        SkillMasterData moveSkillData = ResolveSkillData(boundRuntime.MoveSkillId);
        if (moveSkillData == null)
            return false;

        EnsureTurnExecutor();
        if (turnExecutor != null && !turnExecutor.CanAcceptPlayerInput)
            return false;

        TimelineReservationDragContext.BeginNewFacingFlip(
            boundRuntime,
            moveSkillData,
            icon != null ? icon.sprite : null,
            eventData);
        return TimelineReservationDragContext.Active != null;
    }

    private void EnsureSkillButtonHoverEffect(Button button)
    {
        if (button == null)
            return;

        BattleCharacterSkillHoverUI hover =
            button.GetComponent<BattleCharacterSkillHoverUI>();

        if (hover == null)
            hover = button.gameObject.AddComponent<BattleCharacterSkillHoverUI>();

        Image normalBackground = null;
        Image hoverBackground = null;

        Transform normalBackgroundTransform = button.transform.Find("Skill_Background");
        Transform hoverBackgroundTransform = button.transform.Find("Skill_Background2");

        if (normalBackgroundTransform != null)
            normalBackground = normalBackgroundTransform.GetComponent<Image>();

        if (hoverBackgroundTransform != null)
            hoverBackground = hoverBackgroundTransform.GetComponent<Image>();

        ActiveSkillDetail detail = GetActiveSkillDetail(button);
        if (detail != null)
            hover.ConfigureSkillScale(button.transform, detail.back?.transform, detail.icon?.transform,
                detail.amount?.transform, detail.entry01?.transform.parent as RectTransform);

        hover.Configure(
            normalBackground,
            hoverBackground,
            button.GetComponent<RectTransform>(),
            null,
            boundRuntime,
            data => ShowHoveredActiveSkillTooltip(button, data),
            HideSkillTooltip
        );
    }

    private void RegisterSkillButtonListeners()
    {
        if (skill01Button != null)
            skill01Button.onClick.AddListener(OnSkill01Clicked);

        if (skill02Button != null)
            skill02Button.onClick.AddListener(OnSkill02Clicked);

        if (skill03Button != null)
            skill03Button.onClick.AddListener(OnSkill03Clicked);

        if (skill04Button != null)
            skill04Button.onClick.AddListener(OnSkill04Clicked);
    }

    private void UnregisterSkillButtonListeners()
    {
        if (skill01Button != null)
            skill01Button.onClick.RemoveListener(OnSkill01Clicked);

        if (skill02Button != null)
            skill02Button.onClick.RemoveListener(OnSkill02Clicked);

        if (skill03Button != null)
            skill03Button.onClick.RemoveListener(OnSkill03Clicked);

        if (skill04Button != null)
            skill04Button.onClick.RemoveListener(OnSkill04Clicked);
    }

    private void RegisterMoveAndItemButtonListeners()
    {
        if (endButton != null)
            endButton.onClick.AddListener(OnEndButtonFeedback);

        if (moveButton != null)
            moveButton.onClick.AddListener(OnMoveButtonClicked);

        if (flipButton != null)
            flipButton.onClick.AddListener(OnFlipButtonClicked);

        if (cancelButton != null)
            cancelButton.onClick.AddListener(OnCancelButtonClicked);


        if (itemButton != null)
            itemButton.onClick.AddListener(OnItemButtonClicked);
    }

    private void UnregisterMoveAndItemButtonListeners()
    {
        if (endButton != null)
            endButton.onClick.RemoveListener(OnEndButtonFeedback);

        if (moveButton != null)
            moveButton.onClick.RemoveListener(OnMoveButtonClicked);

        if (flipButton != null)
            flipButton.onClick.RemoveListener(OnFlipButtonClicked);

        if (cancelButton != null)
            cancelButton.onClick.RemoveListener(OnCancelButtonClicked);


        if (itemButton != null)
            itemButton.onClick.RemoveListener(OnItemButtonClicked);
    }

    private void OnEndButtonFeedback()
    {
        endButton?.GetComponent<BattleCharacterSkillHoverUI>()?.ShowClickSelectionFeedback();
    }

    private void OnMoveButtonClicked()
    {
        if (showingRewardBag) return;
        if (!BattleFirstTutorialController.CanSelectMove)
            return;

        if (!CanUseSkillWithPreviewResource(ResolveSkillData(boundRuntime?.MoveSkillId)))
        {
            ShowActionResult(moveButton, false);
            return;
        }

        SelectSkillDirectly(
            boundRuntime != null ? boundRuntime.MoveSkillId : string.Empty,
            moveButton,
            true);
        AudioManager.Instance?.PlaySfx(moveFlipClickSfxId);
    }

    private void OnFlipButtonClicked()
    {
        if (showingRewardBag) return;
        if (boundRuntime == null)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.CharacterNotSelected));
            return;
        }

        EnsureTurnExecutor();
        if (turnExecutor != null && !turnExecutor.CanAcceptPlayerInput)
            return;

        SkillMasterData moveSkillData = ResolveSkillData(boundRuntime.MoveSkillId);
        if (moveSkillData == null)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.SkillDataNotFound));
            return;
        }

        EnsureBattleTimelineController();
        if (battleTimelineController == null)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.TimelineControllerMissing));
            return;
        }

        flipButton?.GetComponent<BattleCharacterSkillHoverUI>()?.ShowClickSelectionFeedback();

        battleTimelineController.CancelSkillReservationPreviewFromSkillList(boundRuntime);
        ShowActionResult(flipButton, battleTimelineController.TryReserveFacingFlip(boundRuntime, moveSkillData));
        battleTimelineController.RefocusCurrentSelectedCharacterWhenInputReady();
        AudioManager.Instance?.PlaySfx(moveFlipClickSfxId);
    }

    private void OnCancelButtonClicked()
    {
        if (showingRewardBag) return;
        if (!CanUseReservationHistoryButtons(
                UIPanelButton.IsMenuPanelOpen,
                TutorialBattleSequence.IsPresentationRunning))
        {
            return;
        }

        EnsureTurnExecutor();
        if (turnExecutor != null && !turnExecutor.CanAcceptPlayerInput)
            return;

        EnsureBattleTimelineController();
        if (battleTimelineController == null)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.TimelineControllerMissing));
            return;
        }

        if (battleTimelineController.CancelLatestPlayerReservation())
        {
            cancelButton?.GetComponent<BattleCharacterSkillHoverUI>()?.ShowClickSelectionFeedback();
            ShowActionResult(cancelButton, true);
            AudioManager.Instance?.PlaySfx(resetCancelSfxId);
        }
        else
        {
            ShowActionResult(cancelButton, false);
        }
    }

    private static void ShowActionResult(Button button, bool succeeded)
    {
        if (button != null)
            button.GetComponent<BattleCharacterSkillHoverUI>()?.ShowReservationResult(succeeded);
    }

    private void BindReservationHistoryButtons()
    {
        EnsureBattleTimelineController();
        if (subscribedHistoryController == battleTimelineController)
        {
            RefreshReservationHistoryButtons();
            return;
        }

        UnbindReservationHistoryButtons();
        subscribedHistoryController = battleTimelineController;
        if (subscribedHistoryController != null)
        {
            subscribedHistoryController.PlayerReservationHistoryChanged += RefreshReservationHistoryButtons;
            subscribedHistoryController.PlayerReservationResolved += OnPlayerReservationResolved;
        }
        RefreshReservationHistoryButtons();
    }

    private void UnbindReservationHistoryButtons()
    {
        if (subscribedHistoryController == null)
            return;
        subscribedHistoryController.PlayerReservationHistoryChanged -= RefreshReservationHistoryButtons;
        subscribedHistoryController.PlayerReservationResolved -= OnPlayerReservationResolved;
        subscribedHistoryController = null;
    }

    // 장착에 성공하면 파란색, 거부되면 빨간색으로 해당 버튼의 Line을 표시합니다.
    private void OnPlayerReservationResolved(
        CharacterRuntimeData runtime,
        SkillMasterData skillData,
        bool isFlip,
        bool registered)
    {
        reservationResultReceived = true;
        if (runtime == null || skillData == null || boundRuntime == null ||
            runtime.CharacterId != boundRuntime.CharacterId)
            return;

        if (isFlip || skillData.Category == Category.Move)
        {
            ShowActionResult(isFlip ? flipButton : moveButton, registered);
            return;
        }

        Button[] buttons = { skill01Button, skill02Button, skill03Button, skill04Button };
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null || GetSkillIdForDisplaySlot(i)?.Trim() != skillData.SkillId)
                continue;

            ShowActionResult(buttons[i], registered);
            return;
        }
    }

    private void RefreshReservationHistoryButtons()
    {
        ApplyReservationHistoryButtonState(cancelButton,
            battleTimelineController != null && battleTimelineController.CanCancelLatestPlayerReservation);
    }

    private void ApplyReservationHistoryButtonState(Button button, bool available)
    {
        if (button == null)
            return;

        button.interactable = available;
        ApplyActionGraphicAvailability(FindChildImage(button.transform, "Icon"), available);
        Graphic label = FindChildComponent<TMP_Text>(button.transform, "Text");
        if (label == null)
            label = FindChildComponent<Text>(button.transform, "Text");
        ApplyActionGraphicAvailability(label, available);
    }

    private void ApplyActionGraphicAvailability(Graphic graphic, bool available)
    {
        if (graphic == null)
            return;

        if (!historyButtonOriginalColors.ContainsKey(graphic))
            historyButtonOriginalColors.Add(graphic, graphic.color);

        Color original = historyButtonOriginalColors[graphic];
        Color disabled = HistoryButtonDisabledColor;
        disabled.a = original.a;
        graphic.color = available ? original : disabled;
    }

    public static bool CanUseReservationHistoryButtons(
        bool menuPanelOpen,
        bool tutorialPresentationRunning)
    {
        return !menuPanelOpen && !tutorialPresentationRunning;
    }

    private void OnItemButtonClicked()
    {
        if (showingRewardBag) return;
        itemButton?.GetComponent<BattleCharacterSkillHoverUI>()?.ShowClickSelectionFeedback();
        UseActiveRelicDirectly();
    }

    private void OnSkill01Clicked() => UseSkillSlot(0, skill01Button);
    private void OnSkill02Clicked() => UseSkillSlot(1, skill02Button);
    private void OnSkill03Clicked() => UseSkillSlot(2, skill03Button);
    private void OnSkill04Clicked() => UseSkillSlot(3, skill04Button);

    private void UseSkillSlot(int displaySlotIndex, Button sourceButton, float previewSeconds = 0f)
    {
        if (showingRewardBag) return;
        if (BattleFirstTutorialController.IsInputRestricted)
        {
            if (displaySlotIndex != 0 || !BattleFirstTutorialController.CanSelectSkill01)
                return;
        }

        SelectSkillDirectly(GetSkillIdForDisplaySlot(displaySlotIndex), sourceButton, previewSeconds: previewSeconds);
    }

    private void SelectSkillDirectly(
        string skillId,
        Button sourceButton = null,
        bool toggleMoveSelection = false,
        float previewSeconds = 0f)
    {
        if (boundRuntime == null)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.CharacterNotSelected));
            return;
        }

        if (string.IsNullOrWhiteSpace(skillId))
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.NoRegisteredSkill));
            return;
        }

        if (DataManager.Instance == null || DataManager.Instance.SkillDatabase == null ||
            !DataManager.Instance.SkillDatabase.TryGet(skillId, out SkillMasterData skillData) ||
            skillData == null)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.SkillDataNotFound));
            return;
        }

        EnsureBattleTimelineController();
        if (battleTimelineController == null)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.TimelineControllerMissing));
            return;
        }

        if (!toggleMoveSelection && sourceButton != null)
        {
            pendingSkillReservationVersion = battleTimelineController.ReservationVersion;
            pendingSkillReservationUntil = Time.unscaledTime + 8f;
            pendingSkillReservationButton = sourceButton;
        }

        BattleCharacterSkillHoverUI clickedHover =
            sourceButton != null ? sourceButton.GetComponent<BattleCharacterSkillHoverUI>() : null;
        clickedHover?.ShowClickSelectionFeedback();

        if (subscribedHistoryController != battleTimelineController)
            BindReservationHistoryButtons();

        reservationResultReceived = false;
        bool selectionSucceeded = true;
        if (toggleMoveSelection)
        {
            selectionSucceeded = battleTimelineController.ToggleMoveSkillSelection(
                boundRuntime,
                skillData,
                allowDeselect: !TutorialBattleSequence.IsPresentationRunning);
        }
        else
        {
            battleTimelineController.SelectCharacter(boundRuntime);
            battleTimelineController.SelectSkill(skillData, previewSeconds);
        }

        // 대상 칸을 고르는 중이 아닌데 결과도 없으면 장착되지 않은 것입니다. (타임라인 슬롯 미선택 등)
        // 이동 버튼을 다시 눌러 선택을 해제한 경우(selectionSucceeded == false)는 실패로 보지 않습니다.
        if (selectionSucceeded && !reservationResultReceived &&
            !battleTimelineController.IsSelectingGridFor(boundRuntime, skillData))
            clickedHover?.ShowReservationResult(false);

        // BattleCharacterPanel의 스킬 버튼을 눌러도 현재 선택 캐릭터의
        // 카메라 포커스가 기본 위치로 풀리지 않도록 다시 고정합니다.
        battleTimelineController.RefocusCurrentSelectedCharacterWhenInputReady();

        if (toggleMoveSelection && selectionSucceeded)
            BattleFirstTutorialController.NotifyMoveSelected();
        else if (sourceButton == skill01Button)
            BattleFirstTutorialController.NotifySkill01Selected();
    }

    private void UseActiveRelicDirectly()
    {
        if (boundRuntime == null)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.CharacterNotSelected));
            return;
        }

        EnsureTurnExecutor();
        if (turnExecutor != null && !turnExecutor.CanAcceptPlayerInput)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.RelicUnavailableNow));
            return;
        }

        ActiveRelicAvailability availability = GetActiveRelicAvailability();
        if (availability == null || !availability.CanUse)
        {
            ShowBattleWarning(availability != null
                ? availability.Message
                : GameLocalization.Get(LocalizationKeys.Warning.RelicUnavailableNow));
            RefreshItemButton();
            return;
        }

        EnsureBattleTimelineController();
        battleTimelineController?.CancelSkillReservationPreviewFromSkillList(boundRuntime);

        if (!availability.RequiresTarget)
        {
            ActiveRelicUseResult result = activeRelicService.TryUseImmediate(boundRuntime);
            if (!result.Succeeded)
                ShowBattleWarning(result.Message);
            else if (boundRuntime.CharacterId == "Char_03")
                TutorialBattleSequence.NotifyFinalTutorialCompoundUsed();

            Refresh();
            return;
        }

        EnsureActiveRelicTargetingController();
        if (activeRelicTargetingController == null ||
            !activeRelicTargetingController.BeginTargeting(
                activeRelicService,
                boundRuntime,
                availability,
                Refresh))
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.TargetSelectionUnavailable));
        }
    }

    private void EnsureBattleTimelineController()
    {
        if (battleTimelineController == null)
            battleTimelineController = FindFirstObjectByType<BattleTimelineController>(FindObjectsInactive.Include);
    }

    private void EnsureTurnExecutor()
    {
        if (turnExecutor == null)
            turnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);
    }

    private void EnsureActiveRelicTargetingController()
    {
        if (activeRelicTargetingController == null)
            activeRelicTargetingController = FindFirstObjectByType<ActiveRelicTargetingController>(FindObjectsInactive.Include);

        if (activeRelicTargetingController == null)
            activeRelicTargetingController = gameObject.AddComponent<ActiveRelicTargetingController>();
    }

    private static void ShowBattleWarning(string message)
    {
        BattleWarningUI.ShowMessage(message);
    }

    private string GetSkillIdForDisplaySlot(int displaySlotIndex)
    {
        if (boundRuntime == null)
            return string.Empty;

        switch (displaySlotIndex)
        {
            case 0:
                return boundRuntime.AbilitySkillId ?? string.Empty;

            case 1:
                return GetEquippedSkillId(2);

            case 2:
                return GetEquippedSkillId(3);

            case 3:
                return boundRuntime.UniqueSkillId ?? string.Empty;

            default:
                return string.Empty;
        }
    }

    private string GetEquippedSkillId(int equippedIndex)
    {
        if (boundRuntime == null ||
            boundRuntime.EquippedSkillIds == null ||
            equippedIndex < 0 ||
            equippedIndex >= boundRuntime.EquippedSkillIds.Length)
        {
            return string.Empty;
        }

        return boundRuntime.EquippedSkillIds[equippedIndex] ?? string.Empty;
    }

    private void RefreshSkillSlot(
        Button button,
        Image iconImage,
        TMP_Text nameText,
        string skillId)
    {
        string normalizedSkillId = string.IsNullOrWhiteSpace(skillId)
            ? string.Empty
            : skillId.Trim();

        SkillMasterData skillData = null;
        Sprite skillIcon = null;

        if (!string.IsNullOrEmpty(normalizedSkillId) &&
            DataManager.Instance != null)
        {
            if (DataManager.Instance.SkillDatabase != null)
            {
                DataManager.Instance.SkillDatabase.TryGet(
                    normalizedSkillId,
                    out skillData
                );
            }

            if (DataManager.Instance.SkillIconDatabase != null)
            {
                DataManager.Instance.SkillIconDatabase.TryGetIcon(
                    normalizedSkillId,
                    out skillIcon
                );
            }
        }

        bool hasSkill = skillData != null;
        bool isResourceUnavailable = hasSkill && !CanUseSkillWithPreviewResource(skillData);

        RefreshSkillSlotChildren(
            button,
            hasSkill,
            isResourceUnavailable,
            skillData,
            iconImage,
            skillIcon);

        if (button != null)
        {
            BattleCharacterSkillHoverUI hover =
                button.GetComponent<BattleCharacterSkillHoverUI>();

            if (hover != null)
            {
                hover.SetExternalLineFeedback(!hasSkill);
                hover.AllowDisabledHover = hasSkill;
                hover.ResourceUnavailable = isResourceUnavailable;
                hover.SetSkillRangePreview(skillData);
                hover.SetPreviewCharacter(boundRuntime);
                hover.SetSkillInfoHandler(data => ShowHoveredActiveSkillTooltip(button, data), HideSkillTooltip);
            }
        }

        if (button != null)
        {
            // Button Transition이 Skill_Background를 숨기지 않도록
            // 스킬 슬롯의 시각 효과는 전용 호버 스크립트에서만 처리합니다.
            button.interactable = hasSkill;
            SetSkillBackgroundAlwaysVisible(button);
        }

        if (iconImage != null)
        {
            iconImage.sprite = skillIcon;
            iconImage.enabled = hasSkill && skillIcon != null;
            iconImage.gameObject.SetActive(hasSkill && skillIcon != null);
            iconImage.preserveAspect = true;
            SkillUpgradeMarkStyle.ApplyShared(iconImage, hasSkill ? skillData : null);
        }

        if (nameText != null)
        {
            nameText.text = hasSkill && !string.IsNullOrWhiteSpace(skillData.Name)
                ? GameDataLocalization.SkillName(skillData)
                : emptySkillName;
            nameText.color = !hasSkill
                ? emptySkillNameColor
                : isResourceUnavailable
                    ? unavailableSkillColor
                    : skillNameColor;
        }

        ApplySkillSlotAvailabilityVisual(button, iconImage, hasSkill, isResourceUnavailable);
    }

    private void ApplySkillSlotAvailabilityVisual(
        Button button,
        Image iconImage,
        bool hasSkill,
        bool isResourceUnavailable)
    {
        if (button == null)
            return;

        Image lineImage = FindChildImage(button.transform, "Line");
        if (lineImage != null)
        {
            if (!hasSkill)
                SetImageRgbPreserveAlpha(lineImage, 0x90, 0x90, 0x90);
            else if (!isResourceUnavailable)
                SetImageRgbPreserveAlpha(lineImage, 0xA9, 0xB1, 0xBE);
            else
                SetImageRgbPreserveAlpha(lineImage, 0x77, 0x77, 0x77);
        }

        if (iconImage != null && hasSkill)
        {
            if (isResourceUnavailable)
                SetImageRgbPreserveAlpha(iconImage, 0x77, 0x77, 0x77);
            else
                SetImageRgbPreserveAlpha(iconImage, 0xFF, 0xFF, 0xFF);
        }
    }

    private ActiveSkillDetail GetActiveSkillDetail(Button button)
    {
        int index = button == skill01Button ? 0 : button == skill02Button ? 1 :
            button == skill03Button ? 2 : button == skill04Button ? 3 : -1;
        if (index < 0 || activeSkillDetails == null || index >= activeSkillDetails.Length)
            return null;

        return activeSkillDetails[index];
    }

    private void RefreshActiveSkillDetail(Button button, SkillMasterData data)
    {
        ActiveSkillDetail detail = GetActiveSkillDetail(button);
        if (detail == null)
            return;

        int count = data?.Entry ?? 0;
        if (detail.entry01 != null) detail.entry01.SetActive(count >= 1);
        if (detail.entry02 != null) detail.entry02.SetActive(count >= 2);
        if (detail.entry03 != null) detail.entry03.SetActive(count >= 3);

        if (detail.back != null) detail.back.SetActive(data != null);
        if (detail.amount != null)
        {
            detail.amount.text = GetSkillCostDisplayText(data);
            detail.amount.gameObject.SetActive(data != null);
        }

        Image icon = detail.icon;
        if (icon == null)
            return;

        icon.sprite = data != null ? GetResourceIcon(data.ReferenceResource) : null;
        icon.gameObject.SetActive(icon.sprite != null);
        if (icon.sprite == null)
            return;

        SetImageColorPreserveAlpha(icon, GetSkillResourceColor(data.ReferenceResource));
        icon.rectTransform.sizeDelta = data.ReferenceResource switch
        {
            ReferenceResource.Cost => new Vector2(30, 30),
            ReferenceResource.UniqueResource => new Vector2(25, 30),
            _ => new Vector2(25, 25)
        };
    }

    private void RefreshSkillSlotChildren(
        Button button,
        bool hasSkill,
        bool isResourceUnavailable,
        SkillMasterData skillData,
        Image assignedIconImage,
        Sprite skillIcon)
    {
        if (button == null)
            return;

        RefreshActiveSkillDetail(button, skillData);
        Image backgroundImage = FindChildImage(button.transform, "Skill_Background");
        Image hoverBackgroundImage = FindChildImage(button.transform, "Skill_Background2");
        TMP_Text noneText = FindChildComponent<TMP_Text>(button.transform, "Skill_None");
        Image iconImage = assignedIconImage != null
            ? assignedIconImage
            : FindChildImage(button.transform, "Skill_Icon");
        Image costImage = FindChildImage(button.transform, "Skill_Cost");
        TMP_Text valueText = FindChildComponent<TMP_Text>(button.transform, "Skill_Value");

        CaptureSkillSlotOriginalColor(backgroundImage);
        CaptureSkillSlotOriginalColor(costImage);
        CaptureSkillSlotOriginalColor(noneText);
        CaptureSkillSlotOriginalColor(valueText);

        if (hoverBackgroundImage != null && !hasSkill)
            hoverBackgroundImage.gameObject.SetActive(false);

        if (noneText != null)
        {
            noneText.gameObject.SetActive(!hasSkill);
            if (!hasSkill)
                SetTextRgbPreserveAlpha(noneText, 0x77, 0x77, 0x77);
            else
                RestoreSkillSlotOriginalRgb(noneText);
        }

        if (backgroundImage != null)
        {
            backgroundImage.gameObject.SetActive(true);
            backgroundImage.enabled = true;

            if (!hasSkill)
                SetImageRgbPreserveAlpha(backgroundImage, 0x77, 0x77, 0x77);
            else
                RestoreSkillSlotOriginalRgb(backgroundImage);
        }

        if (iconImage != null)
        {
            iconImage.sprite = hasSkill ? skillIcon : null;
            iconImage.enabled = hasSkill && skillIcon != null;
            iconImage.gameObject.SetActive(hasSkill && skillIcon != null);
            SkillUpgradeMarkStyle.ApplyShared(iconImage, hasSkill ? skillData : null);
        }

        if (costImage != null)
        {
            Sprite resourceIcon = hasSkill ? GetResourceIcon(skillData.ReferenceResource) : null;
            costImage.sprite = resourceIcon;
            costImage.enabled = hasSkill && resourceIcon != null;
            costImage.gameObject.SetActive(hasSkill && resourceIcon != null);
            costImage.preserveAspect = true;
        }

        if (valueText != null)
        {
            valueText.text = hasSkill
                ? GetSkillCostDisplayText(skillData)
                : string.Empty;
            valueText.fontSize = hasSkill && skillData.Category == Category.Move
                ? MoveSkillCostFontSize
                : DefaultSkillCostFontSize;
            valueText.gameObject.SetActive(hasSkill);
        }

        ApplySkillResourceVisualColor(costImage, valueText, skillData, isResourceUnavailable);
    }

    private static T FindChildComponent<T>(Transform root, string childName)
        where T : Component
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
            return null;

        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child == null || child.name != childName)
                continue;

            T component = child.GetComponent<T>();
            if (component != null)
                return component;
        }

        return null;
    }

    private void CaptureSkillSlotOriginalColor(Image image)
    {
        if (image != null && !skillSlotOriginalImageColors.ContainsKey(image))
            skillSlotOriginalImageColors.Add(image, image.color);
    }

    private void CaptureSkillSlotOriginalColor(TMP_Text text)
    {
        if (text != null && !skillSlotOriginalTextColors.ContainsKey(text))
            skillSlotOriginalTextColors.Add(text, text.color);
    }

    private void RestoreSkillSlotOriginalRgb(Image image)
    {
        if (image == null || !skillSlotOriginalImageColors.TryGetValue(image, out Color original))
            return;

        Color current = image.color;
        image.color = new Color(original.r, original.g, original.b, current.a);
    }

    private void RestoreSkillSlotOriginalRgb(TMP_Text text)
    {
        if (text == null || !skillSlotOriginalTextColors.TryGetValue(text, out Color original))
            return;

        Color current = text.color;
        text.color = new Color(original.r, original.g, original.b, current.a);
    }

    private void ApplySkillResourceVisualColor(
        Image costImage,
        TMP_Text valueText,
        SkillMasterData skillData,
        bool isResourceUnavailable)
    {
        CaptureSkillSlotOriginalColor(costImage);
        CaptureSkillSlotOriginalColor(valueText);

        if (isResourceUnavailable)
        {
            SetImageRgbPreserveAlpha(costImage, 0x55, 0x55, 0x55);
            SetTextRgbPreserveAlpha(valueText, 0x55, 0x55, 0x55);
            return;
        }

        if (skillData == null)
        {
            RestoreSkillSlotOriginalRgb(costImage);
            RestoreSkillSlotOriginalRgb(valueText);
            return;
        }

        switch (skillData.ReferenceResource)
        {
            case ReferenceResource.Cost:
                SetImageRgbPreserveAlpha(
                    costImage,
                    ManaResourceColor.r,
                    ManaResourceColor.g,
                    ManaResourceColor.b);
                SetTextRgbPreserveAlpha(
                    valueText,
                    ManaResourceColor.r,
                    ManaResourceColor.g,
                    ManaResourceColor.b);
                break;

            case ReferenceResource.HP:
                SetImageRgbPreserveAlpha(
                    costImage,
                    HpResourceColor.r,
                    HpResourceColor.g,
                    HpResourceColor.b);
                SetTextRgbPreserveAlpha(
                    valueText,
                    HpResourceColor.r,
                    HpResourceColor.g,
                    HpResourceColor.b);
                break;

            default:
                RestoreSkillSlotOriginalRgb(costImage);
                RestoreSkillSlotOriginalRgb(valueText);
                break;
        }
    }

    private static void SetImageRgbPreserveAlpha(Image image, byte r, byte g, byte b)
    {
        if (image == null)
            return;

        Color32 current = image.color;
        image.color = new Color32(r, g, b, current.a);
    }

    private static void SetTextRgbPreserveAlpha(TMP_Text text, byte r, byte g, byte b)
    {
        if (text == null)
            return;

        Color32 current = text.color;
        text.color = new Color32(r, g, b, current.a);
    }

    private bool CanUseSkillWithPreviewResource(SkillMasterData skillData)
    {
        if (boundRuntime == null || skillData == null || boundRuntime.IsDead)
            return false;

        BattlePlayerSkillPreview preview = GetSkillPreview(skillData);
        if (preview?.Command != null && !preview.Command.IsSkillCostResolved)
            return false;

        if (preview?.Command != null)
        {
            return CanAffordPreviewCosts(
                boundRuntime.PreviewHP,
                boundRuntime.PreviewCost,
                boundRuntime.PreviewResource,
                boundRuntime.PreviewShield,
                preview.Command.HPCost,
                preview.Command.Cost,
                preview.Command.ResourceCost,
                preview.Command.ShieldCost);
        }

        int requiredAmount = preview != null
            ? preview.PayAmount
            : Mathf.Max(0, skillData.ResourceCostValue);

        switch (skillData.ReferenceResource)
        {
            case ReferenceResource.HP:
                // 체력 소모 스킬은 사용 후 체력이 최소 1 이상 남아야 합니다.
                return requiredAmount <= 0 || boundRuntime.PreviewHP > requiredAmount;

            case ReferenceResource.UniqueResource:
                return requiredAmount <= 0 || boundRuntime.PreviewResource >= requiredAmount;

            case ReferenceResource.MovePoint:
            case ReferenceResource.Cost:
            default:
                return requiredAmount <= 0 || boundRuntime.PreviewCost >= requiredAmount;
        }
    }

    public static bool CanAffordPreviewCosts(
        int previewHP,
        int previewCost,
        int previewResource,
        int previewShield,
        int hpCost,
        int cost,
        int resourceCost,
        int shieldCost)
    {
        return previewHP > Mathf.Max(0, hpCost) &&
               previewCost >= Mathf.Max(0, cost) &&
               previewResource >= Mathf.Max(0, resourceCost) &&
               previewShield >= Mathf.Max(0, shieldCost);
    }

    private static void SetSkillBackgroundAlwaysVisible(Button button)
    {
        if (button == null)
            return;

        Transform backgroundTransform = button.transform.Find("Skill_Background");
        if (backgroundTransform == null)
            return;

        backgroundTransform.gameObject.SetActive(true);

        Image backgroundImage = backgroundTransform.GetComponent<Image>();
        if (backgroundImage != null)
            backgroundImage.enabled = true;
    }

    private void ClearSkillList()
    {
        RefreshSkillSlot(skill01Button, skill01IconImage, skill01NameText, string.Empty);
        RefreshSkillSlot(skill02Button, skill02IconImage, skill02NameText, string.Empty);
        RefreshSkillSlot(skill03Button, skill03IconImage, skill03NameText, string.Empty);
        RefreshSkillSlot(skill04Button, skill04IconImage, skill04NameText, string.Empty);
    }

    private void ClearMoveAndItemButtons()
    {
        ApplyFlipButtonAvailability(false);
        if (moveButton != null)
            moveButton.interactable = false;
        ApplyActionGraphicAvailability(moveIconImage, false);
        ApplyActionGraphicAvailability(moveNameText, false);

        // 캐릭터가 선택되지 않았을 때도 기본 이동 아이콘과 공통 '이동' 번역을 표시합니다.
        if (moveIconImage != null)
        {
            moveIconImage.sprite = defaultMoveIcon;
            moveIconImage.enabled = defaultMoveIcon != null;
            moveIconImage.preserveAspect = true;
        }

        if (moveNameText != null)
        {
            LocalizedTMPText.ProtectDynamicOwnership(moveNameText);
            moveNameText.text = GameLocalization.Get("common.move", "이동");
        }

        if (itemButton != null)
            itemButton.interactable = false;

        if (itemIconImage != null)
        {
            itemIconImage.sprite = null;
            itemIconImage.enabled = false;
        }

        if (itemValueText != null)
            itemValueText.text = "0/0";

        ApplyItemButtonEquippedVisual(false, false);
    }

    private void EnsureSkillDetailsNumericInteraction()
    {
        if (skillInfoDetailsText == null)
            return;

        skillInfoDetailsText.richText = true;
        skillInfoDetailsText.raycastTarget = true;

        skillDetailsNumericLinkHandler = skillInfoDetailsText.GetComponent<SkillDetailNumericLinkHandler>();
        if (skillDetailsNumericLinkHandler == null)
            skillDetailsNumericLinkHandler = skillInfoDetailsText.gameObject.AddComponent<SkillDetailNumericLinkHandler>();

        skillDetailsNumericLinkHandler.Configure(
            skillInfoDetailsText,
            HandleSkillDetailsHoveredLinkChanged);
    }

    private void HandleSkillDetailsHoveredLinkChanged(string linkId)
    {
        string normalized = linkId ?? string.Empty;
        if (hoveredSkillDetailsLinkId == normalized)
            return;

        hoveredSkillDetailsLinkId = normalized;
        if (displayedSkillInfoData != null)
            ShowSkillInfo(displayedSkillInfoData);
    }

    private void HandleSkillDetailsDetailedModeChanged(bool detailedMode)
    {
        // 어느 스킬의 숫자를 눌러도 동일한 전역 상세 보기 상태를 사용합니다.
        if (displayedSkillInfoData != null)
            ShowSkillInfo(displayedSkillInfoData);
    }

    private void RestartSkillTooltipAfterReservation(Button sourceButton)
    {
        if (!isActiveAndEnabled || !isSkillTooltipVisible || isPassiveSkillTooltip ||
            skillTooltipPanel == null || sourceButton == null ||
            hoveredActiveSkillButton != sourceButton)
            return;

        if (skillReservationTooltipCoroutine != null)
            StopCoroutine(skillReservationTooltipCoroutine);
        skillReservationTooltipCoroutine = StartCoroutine(RestartSkillTooltipAfterReservationRoutine(sourceButton));
    }

    private IEnumerator RestartSkillTooltipAfterReservationRoutine(Button sourceButton)
    {
        skillReservationTooltipRestarting = true;
        skillEffectTooltipReadyFrame = -1;
        if (skillTooltipFadeCoroutine != null)
        {
            StopCoroutine(skillTooltipFadeCoroutine);
            skillTooltipFadeCoroutine = null;
        }
        EnsureSkillTooltipCanvasGroup();
        HideSkillDetailEffectHover();
        if (skillTooltipCanvasGroup != null)
            skillTooltipCanvasGroup.alpha = 0f;
        if (skillTooltipPanel != null)
            skillTooltipPanel.SetActive(false);

        yield return new WaitForSecondsRealtime(Mathf.Max(0f, skillReservationTooltipPause));
        skillReservationTooltipRestarting = false;
        skillReservationTooltipCoroutine = null;

        if (!isActiveAndEnabled || sourceButton == null ||
            hoveredActiveSkillButton != sourceButton || !isSkillTooltipVisible)
            yield break;

        int slot = sourceButton == skill01Button ? 0 : sourceButton == skill02Button ? 1 :
            sourceButton == skill03Button ? 2 : sourceButton == skill04Button ? 3 : -1;
        if (slot < 0)
            yield break;
        SkillMasterData currentSkill = ResolveSkillData(GetSkillIdForDisplaySlot(slot));
        if (currentSkill != null)
            ShowSkillTooltip(currentSkill);
    }

    private void ShowSkillTooltip(SkillMasterData skillData)
    {
        if (skillReservationTooltipRestarting)
            return;

        if (skillData == null)
        {
            HideSkillTooltip();
            return;
        }

        ResolveSkillTooltipReferences();
        if (skillTooltipPanel == null)
            return;

        // 비활성 상태에서 텍스트를 먼저 넣으면 TooltipPanel이 활성화되는 순간
        // Name 오브젝트의 OnEnable/로컬라이즈 처리에 의해 이전 문자열로 덮어써질 수 있습니다.
        // 먼저 패널을 활성화한 뒤 현재 호버 중인 스킬 정보를 적용합니다.
        if (!skillTooltipPanel.activeSelf)
            skillTooltipPanel.SetActive(true);

        // SkillMaster.Entry에 따라 사용 칸은 #EEEEEE, 나머지는 #111111로 표시합니다.
        int occupiedEntries = Mathf.Clamp(skillData.Entry, 0, 3);
        for (int i = 0; i < skillTooltipEntryBackImages.Length; i++)
        {
            Image back = skillTooltipEntryBackImages[i];
            if (back == null)
                continue;

            if (!back.gameObject.activeSelf)
                back.gameObject.SetActive(true);
            back.color = i < occupiedEntries ? SkillTooltipEntryUsedColor : SkillTooltipEntryUnusedColor;
        }

        // 기존 SkillInfo 데이터도 함께 최신 상태로 유지합니다.
        ShowSkillInfo(skillData);

        if (skillTooltipNameText != null)
        {
            string localizedSkillName = !string.IsNullOrWhiteSpace(skillData.Name)
                ? GameDataLocalization.SkillName(skillData)
                : skillData.SkillId;

            LocaleTMPFontGuard.SetText(skillTooltipNameText, localizedSkillName);
        }

        if (skillTooltipTypeText != null)
            LocaleTMPFontGuard.SetText(skillTooltipTypeText, GetSkillTooltipTypeDisplayName(skillData));

        if (skillTooltipDetailText != null)
        {
            BattlePlayerSkillPreview preview = GetSkillPreview(skillData);
            string tooltipDetail = !string.IsNullOrWhiteSpace(skillData.Details)
                ? BattlePlayerSkillPreviewCalculator.FormatDescription(
                    skillData,
                    GameDataLocalization.SkillDetailsTemplate(skillData),
                    preview,
                    SkillDetailNumericLinkHandler.DetailedMode,
                    string.Empty)
                : string.Empty;

            // Keep the BattleCharacterPanel tooltip consistent with the actual preview cost.
            int resolvedTooltipCost = Mathf.Max(0, preview != null
                ? preview.PayAmount : skillData.ResourceCostValue);
            tooltipDetail = (tooltipDetail ?? string.Empty).Replace(
                "{ResourceCostValue}", SkillDescriptionFormatter.FormatDisplayNumbers(resolvedTooltipCost.ToString()));

            SkillEffectInlineIconUtility.SetTooltipTextWithoutIcons(skillTooltipDetailText, tooltipDetail);
            HideSkillDetailEffectHover();
        }

        SetSkillInfoImage(skillTooltipRangeImage, ResolveSkillRangeIcon(skillData.RangeId));
        bool isPassiveTooltipSkill = isPassiveSkillTooltip || skillData.Category == Category.Passive;
        if (isPassiveTooltipSkill)
        {
            if (skillTooltipResourceIconImage != null)
                skillTooltipResourceIconImage.gameObject.SetActive(false);
        }
        else
        {
            if (skillTooltipResourceIconImage != null)
                skillTooltipResourceIconImage.gameObject.SetActive(true);
            SetSkillInfoImage(skillTooltipResourceIconImage, GetResourceIcon(skillData.ReferenceResource));
            ApplySkillTooltipResourceIconColor(skillData.ReferenceResource);
        }
        ApplySkillTooltipRarityLineColor(skillData);

        if (skillTooltipResourceValueText != null)
        {
            if (isPassiveTooltipSkill && skillTooltipDurationText == null)
            {
                skillTooltipResourceValueText.enableAutoSizing = false;
                skillTooltipResourceValueText.fontSize = 20f;
            }
            else if (skillTooltipResourceValueStyleCaptured)
            {
                skillTooltipResourceValueText.fontSize = skillTooltipResourceValueOriginalFontSize;
                skillTooltipResourceValueText.enableAutoSizing = skillTooltipResourceValueOriginalAutoSizing;
            }
        }

        BattlePlayerSkillPreview resourcePreview = GetSkillPreview(skillData);
        SetSkillTooltipResourceLabels(
            skillTooltipResourceValueText, skillTooltipDurationText, isPassiveTooltipSkill,
            Mathf.Max(0, resourcePreview != null ? resourcePreview.PayAmount : skillData.ResourceCostValue));

        EnsureSkillTooltipCanvasGroup();
        isSkillTooltipVisible = true;

        // 첫 프레임부터 호버한 버튼의 중심을 기준으로 위치를 배치합니다.
        UpdateSkillTooltipPosition();
        skillEffectTooltipReadyFrame = Time.frameCount + 1;
        StartSkillTooltipFade(1f, skillTooltipFadeInDuration, false);
    }

    internal static void SetSkillTooltipResourceLabels(
        TMP_Text resourceText, TMP_Text durationText, bool passive, int resourceCost)
    {
        bool useDurationText = passive && durationText != null && durationText != resourceText;
        TMP_Text label = useDurationText ? durationText : resourceText;
        if (label != null)
        {
            LocalizedTMPText.ProtectDynamicOwnership(label);
            LocaleTMPFontGuard.SetText(label, passive ? GameLocalization.Get("battle.skill.passive_duration", "지속") : resourceCost.ToString());
        }

        if (durationText != null && durationText != resourceText)
            durationText.gameObject.SetActive(useDurationText);
        if (resourceText != null)
            resourceText.gameObject.SetActive(!useDurationText);
    }

    private void HideSkillTooltip()
    {
        // Only the original skill/passive slot can keep this tooltip open.
        if (IsPointerOverSkillTooltipSource())
            return;

        HideSkillTooltipNow();
    }

    private void UpdateSkillTooltipHoverRetention()
    {
        if (skillReservationTooltipRestarting)
            return;

        if (!isSkillTooltipVisible || skillTooltipPanel == null || !skillTooltipPanel.activeInHierarchy)
            return;

        if (!IsPointerInSkillTooltipHoverArea())
            HideSkillTooltipNow();
    }

    private bool IsPointerInSkillTooltipHoverArea()
    {
        return isSkillTooltipVisible && IsPointerOverSkillTooltipSource();
    }

    private RectTransform GetSkillTooltipSourceRect()
    {
        return isPassiveSkillTooltip ? skillTooltipAnchor :
            hoveredActiveSkillButton != null ? hoveredActiveSkillButton.GetComponent<RectTransform>() : null;
    }

    private RectTransform GetSkillTooltipBackRect()
    {
        if (skillTooltipPanel == null)
            return null;
        Transform back = skillTooltipPanel.transform.Find("Background/Back")
            ?? skillTooltipPanel.transform.Find("BackGround/Back");
        return back != null ? back as RectTransform : skillTooltipRectTransform;
    }

    private bool IsPointerOverSkillTooltip()
    {
        RectTransform back = GetSkillTooltipBackRect();
        if (back == null || !back.gameObject.activeInHierarchy)
            return false;
        Canvas canvas = back.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        return RectTransformUtility.RectangleContainsScreenPoint(back, GamepadNavigationRouter.HoverScreenPosition, camera);
    }

    // 두 UI 사이의 빈 공간 중 직접 연결되는 부분만 통과 영역으로 허용합니다.
    // 타이머 대신 실제 커서 위치를 검사하므로 다른 방향으로 나가면 즉시 닫힙니다.
    private static bool IsPointerInsideTooltipBridge(RectTransform source, RectTransform target, Vector2 pointer)
    {
        Rect a = GetRectOnScreen(source);
        Rect b = GetRectOnScreen(target);
        if (a.width <= 0f || a.height <= 0f || b.width <= 0f || b.height <= 0f)
            return false;

        Vector2 p0, p1, p2, p3;
        if (a.xMax <= b.xMin)
        {
            p0 = new Vector2(a.xMax, a.yMin); p1 = new Vector2(a.xMax, a.yMax);
            p2 = new Vector2(b.xMin, b.yMax); p3 = new Vector2(b.xMin, b.yMin);
        }
        else if (b.xMax <= a.xMin)
        {
            p0 = new Vector2(b.xMax, b.yMin); p1 = new Vector2(b.xMax, b.yMax);
            p2 = new Vector2(a.xMin, a.yMax); p3 = new Vector2(a.xMin, a.yMin);
        }
        else if (a.yMax <= b.yMin)
        {
            p0 = new Vector2(a.xMin, a.yMax); p1 = new Vector2(a.xMax, a.yMax);
            p2 = new Vector2(b.xMax, b.yMin); p3 = new Vector2(b.xMin, b.yMin);
        }
        else if (b.yMax <= a.yMin)
        {
            p0 = new Vector2(b.xMin, b.yMax); p1 = new Vector2(b.xMax, b.yMax);
            p2 = new Vector2(a.xMax, a.yMin); p3 = new Vector2(a.xMin, a.yMin);
        }
        else
        {
            return false; // 겹치는 경우 두 Rect 자체로 판정합니다.
        }
        return PointInTriangle(pointer, p0, p1, p2) || PointInTriangle(pointer, p0, p2, p3);
    }

    private static Rect GetRectOnScreen(RectTransform rect)
    {
        Canvas canvas = rect.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        Vector3[] corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        for (int i = 0; i < corners.Length; i++)
        {
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, corners[i]);
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float ab = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
        float bc = (c.x - b.x) * (p.y - b.y) - (c.y - b.y) * (p.x - b.x);
        float ca = (a.x - c.x) * (p.y - c.y) - (a.y - c.y) * (p.x - c.x);
        return (ab >= 0f && bc >= 0f && ca >= 0f) || (ab <= 0f && bc <= 0f && ca <= 0f);
    }

    private bool IsPointerOverSkillTooltipSource()
    {
        RectTransform source = GetSkillTooltipSourceRect();
        if (source == null || !source.gameObject.activeInHierarchy)
            return false;

        if (GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.UsingGamepadPointer)
        {
            if (source.TryGetComponent(out BattleCharacterSkillHoverUI hover))
                return hover.KeepsGamepadTooltip;
            return GamepadNavigationRouter.IsGamepadFocused(source);
        }

        Canvas canvas = source.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        return RectTransformUtility.RectangleContainsScreenPoint(source, GamepadNavigationRouter.HoverScreenPosition, camera);
    }

    // Each effect link is anchored to its own rendered text and icon, not the whole panel.
    private Vector2 GetSkillDetailEffectTooltipScreenPosition(int linkIndex)
    {
        TMP_Text text = skillTooltipDetailText;
        if (text == null)
            return GamepadNavigationRouter.HoverScreenPosition;

        LocaleTMPFontGuard.Prepare(text);
        text.ForceMeshUpdate();
        TMP_TextInfo info = text.textInfo;
        if (linkIndex < 0 || linkIndex >= info.linkCount)
            return GamepadNavigationRouter.HoverScreenPosition;

        TMP_LinkInfo link = info.linkInfo[linkIndex];
        float right = float.NegativeInfinity;
        float top = float.NegativeInfinity;
        float bottom = float.PositiveInfinity;
        for (int i = link.linkTextfirstCharacterIndex;
             i < link.linkTextfirstCharacterIndex + link.linkTextLength && i < info.characterCount; i++)
        {
            TMP_CharacterInfo ch = info.characterInfo[i];
            right = Mathf.Max(right, ch.topRight.x);
            top = Mathf.Max(top, ch.ascender);
            bottom = Mathf.Min(bottom, ch.descender);
        }

        // The icon is a separate UI Image, positioned by SkillEffectInlineIconRenderer.
        string iconName = "EffectIcon_" + link.GetLinkID().Substring("effecticon:".Length);
        RectTransform iconRect = FindSkillDetailEffectIcon(iconName);
        if (iconRect != null)
        {
            Vector3[] corners = new Vector3[4];
            iconRect.GetWorldCorners(corners);
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 local = text.rectTransform.InverseTransformPoint(corners[i]);
                right = Mathf.Max(right, local.x);
                top = Mathf.Max(top, local.y);
                bottom = Mathf.Min(bottom, local.y);
            }
        }

        if (float.IsNegativeInfinity(right))
            return GamepadNavigationRouter.HoverScreenPosition;

        Canvas canvas = text.canvas;
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? (canvas.worldCamera != null ? canvas.worldCamera : Camera.main) : null;
        // Convert the actual effect boundary into screen coordinates first.
        // Applying a UI-space offset here would scale it by the Detail text canvas,
        // which can differ from the status tooltip canvas after resolution changes.
        Vector3 localAnchor = new Vector3(right, (top + bottom) * 0.5f, 0f);
        return RectTransformUtility.WorldToScreenPoint(camera, text.rectTransform.TransformPoint(localAnchor));
    }

    private RectTransform FindSkillDetailEffectIcon(string iconName)
    {
        if (skillTooltipDetailText == null)
            return null;
        RectTransform root = skillTooltipDetailText.rectTransform;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == iconName)
                return child as RectTransform;
        }
        return null;
    }

    private string activeSkillEffectSignature;
    private int skillEffectTooltipReadyFrame = -1;

    public static bool IsSkillEffectTooltipLayoutReady(int currentFrame, int readyFrame)
    {
        return readyFrame >= 0 && currentFrame >= readyFrame;
    }

    // Display all distinct linked effects at once; no hover over the detail text is needed.
    private void UpdateAllSkillEffectTooltips()
    {
        if (!isSkillTooltipVisible || skillReservationTooltipRestarting ||
            !IsSkillEffectTooltipLayoutReady(Time.frameCount, skillEffectTooltipReadyFrame) ||
            !IsPointerOverSkillTooltipSource() || skillTooltipDetailText == null ||
            !skillTooltipDetailText.gameObject.activeInHierarchy)
        {
            HideSkillDetailEffectHover();
            return;
        }

        List<string> ids = SkillDescriptionFormatter.ExtractLinkedEffectIds(
            skillTooltipDetailText.text);

        if (ids.Count == 0)
        {
            HideSkillDetailEffectHover();
            return;
        }
        if (detailEffectTooltip == null)
            detailEffectTooltip = UnitStatusEffectTooltipUI.GetOrCreate();
        if (detailEffectTooltip == null)
            return;

        string signature = string.Join("|", ids);
        if (skillTooltipRectTransform == null && skillTooltipPanel != null)
            skillTooltipRectTransform = skillTooltipPanel.GetComponent<RectTransform>();
        if (skillTooltipRectTransform == null)
            return;

        RectTransform effectAnchor = skillEffectTooltipAnchor != null
            ? skillEffectTooltipAnchor
            : GetSkillTooltipBackRect();
        if (activeSkillEffectSignature == signature)
        {
            detailEffectTooltip.UpdateSkillEffectListPosition(
                this,
                skillTooltipRectTransform,
                effectAnchor,
                skillEffectTooltipOffset,
                skillEffectTooltipVerticalSpacing,
                SkillEffectTooltipPlacement.AboveRight);
            return;
        }

        detailEffectPreview.Clear();
        DataManager manager = DataManager.Instance;
        foreach (string id in ids)
        {
            if (manager != null && manager.EffectDatabase != null &&
                manager.EffectDatabase.TryGet(id, out EffectMasterData effect) && effect != null)
                detailEffectPreview.Add(new StatusEffectRuntimeData(id, 1));
        }
        detailEffectTooltip.ShowSkillEffectList(
            this, detailEffectPreview, skillTooltipRectTransform, effectAnchor,
            skillEffectTooltipOffset, skillEffectTooltipVerticalSpacing,
            skillTooltipFadeInDuration, skillTooltipFadeOutDuration,
            SkillEffectTooltipPlacement.AboveRight);
        activeSkillEffectSignature = signature;
    }

    private void HideSkillDetailEffectHover()
    {
        activeSkillEffectSignature = null;
        if (detailEffectTooltip != null)
            detailEffectTooltip.HideSkillEffectList(this);
    }

    private void HideSkillTooltipNow()
    {
        if (skillReservationTooltipCoroutine != null)
            StopCoroutine(skillReservationTooltipCoroutine);
        skillReservationTooltipCoroutine = null;
        skillReservationTooltipRestarting = false;
        HideSkillDetailEffectHover();
        skillEffectTooltipReadyFrame = -1;
        isSkillTooltipVisible = false;
        hoveredActiveSkillButton = null;

        if (skillTooltipPanel == null)
            return;

        EnsureSkillTooltipCanvasGroup();

        if (!skillTooltipPanel.activeSelf)
        {
            if (skillTooltipCanvasGroup != null)
                skillTooltipCanvasGroup.alpha = 0f;
            return;
        }

        StartSkillTooltipFade(0f, skillTooltipFadeOutDuration, true);
    }

    private void EnsureSkillTooltipCanvasGroup()
    {
        if (skillTooltipPanel == null)
            return;

        if (skillTooltipCanvasGroup == null)
            skillTooltipCanvasGroup = skillTooltipPanel.GetComponent<CanvasGroup>();

        if (skillTooltipCanvasGroup == null)
            skillTooltipCanvasGroup = skillTooltipPanel.AddComponent<CanvasGroup>();

        // 효과 아이콘의 링크/호버 이벤트를 받을 수 있도록 Raycast를 허용합니다.
        skillTooltipCanvasGroup.interactable = true;
        skillTooltipCanvasGroup.blocksRaycasts = true;
        EnsureSkillTooltipRaycastPriority();
    }

    // TooltipPanel 뒤에 겹치는 Char_Select 등의 버튼으로 클릭이 통과하지 않도록
    // TooltipPanel에 별도의 최상위 UI Raycaster를 둡니다.
    private void EnsureSkillTooltipRaycastPriority()
    {
        if (skillTooltipPanel == null)
            return;

        Canvas tooltipCanvas = skillTooltipPanel.GetComponent<Canvas>();
        if (tooltipCanvas == null)
            tooltipCanvas = skillTooltipPanel.AddComponent<Canvas>();

        Canvas parentCanvas = skillTooltipPanel.transform.parent != null
            ? skillTooltipPanel.transform.parent.GetComponentInParent<Canvas>() : null;
        tooltipCanvas.overrideSorting = true;
        if (parentCanvas != null)
        {
            tooltipCanvas.sortingLayerID = parentCanvas.sortingLayerID;
            tooltipCanvas.sortingOrder = Mathf.Min(32767, parentCanvas.sortingOrder + 1);
        }
        else
        {
            tooltipCanvas.sortingOrder = 1;
        }

        if (skillTooltipPanel.GetComponent<GraphicRaycaster>() == null)
            skillTooltipPanel.AddComponent<GraphicRaycaster>();

        // Back이 패널 전체 크기를 담당하며, Detail은 별도의 효과 호버에 사용합니다.
        Transform backTransform = skillTooltipPanel.transform.Find("Background/Back");
        if (backTransform != null)
        {
            Graphic backGraphic = backTransform.GetComponent<Graphic>();
            if (backGraphic != null)
                backGraphic.raycastTarget = true;
        }
        if (skillTooltipDetailText != null)
            skillTooltipDetailText.raycastTarget = true;
    }

    private void StartSkillTooltipFade(float targetAlpha, float duration, bool deactivateWhenFinished)
    {
        EnsureSkillTooltipCanvasGroup();
        if (skillTooltipCanvasGroup == null)
            return;

        if (skillTooltipFadeCoroutine != null)
        {
            StopCoroutine(skillTooltipFadeCoroutine);
            skillTooltipFadeCoroutine = null;
        }

        if (duration <= 0f)
        {
            skillTooltipCanvasGroup.alpha = targetAlpha;
            if (deactivateWhenFinished && skillTooltipPanel != null)
                skillTooltipPanel.SetActive(false);
            return;
        }

        skillTooltipFadeCoroutine = StartCoroutine(
            FadeSkillTooltipRoutine(targetAlpha, duration, deactivateWhenFinished));
    }

    private IEnumerator FadeSkillTooltipRoutine(
        float targetAlpha,
        float duration,
        bool deactivateWhenFinished)
    {
        if (skillTooltipCanvasGroup == null)
            yield break;

        float startAlpha = skillTooltipCanvasGroup.alpha;
        float elapsed = 0f;
        float safeDuration = Mathf.Max(0.0001f, duration);

        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            skillTooltipCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        skillTooltipCanvasGroup.alpha = targetAlpha;

        if (deactivateWhenFinished && !isSkillTooltipVisible && skillTooltipPanel != null)
            skillTooltipPanel.SetActive(false);

        skillTooltipFadeCoroutine = null;
    }

    private void UpdateSkillTooltipPosition()
    {
        if (!isSkillTooltipVisible || skillTooltipPanel == null || !skillTooltipPanel.activeSelf)
            return;

        if (skillTooltipRectTransform == null)
            skillTooltipRectTransform = skillTooltipPanel.GetComponent<RectTransform>();

        if (skillTooltipRectTransform == null)
            return;

        RectTransform parentRect = skillTooltipRectTransform.parent as RectTransform;
        if (parentRect == null)
            return;

        Canvas canvas = skillTooltipRectTransform.GetComponentInParent<Canvas>();
        Camera canvasCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;

        if (skillTooltipActiveAnchor == null)
            skillTooltipActiveAnchor = FindActiveRoot() as RectTransform;

        RectTransform sourceAnchor = isPassiveSkillTooltip
            ? (skillTooltipAnchor?.parent as RectTransform ?? skillTooltipAnchor)
            : GetSkillTooltipSourceRect() ?? skillTooltipActiveAnchor;
        if (sourceAnchor == null || !sourceAnchor.gameObject.activeInHierarchy)
            return;

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(skillTooltipRectTransform);

        Vector2 targetLocalPoint;
        if (isPassiveSkillTooltip)
        {
            if (!TryGetTooltipAnchorPoint(sourceAnchor, parentRect, canvasCamera,
                    out Vector2 point, useRightEdge: true, useTopEdge: true))
                return;
            targetLocalPoint = point + passiveTooltipButtonOffset;
        }
        else
        {
            // Measure both edges in MainPanel space, including the raised selection marker.
            Vector2 SlotTop(RectTransform rect) => parentRect.InverseTransformPoint(
                rect.TransformPoint(new Vector2(rect.rect.center.x, rect.rect.yMax)));
            targetLocalPoint = SlotTop(sourceAnchor);
            if (sourceAnchor.Find("Select") is RectTransform marker && marker.gameObject.activeInHierarchy)
                targetLocalPoint.y = Mathf.Max(targetLocalPoint.y, SlotTop(marker).y);
            targetLocalPoint.x += skillTooltipActiveOffset.x;
            targetLocalPoint.y += Mathf.Max(10f, skillTooltipActiveOffset.y);
        }

        RectTransform tooltipBack = GetSkillTooltipBackRect() ?? skillTooltipRectTransform;
        Vector3[] worldCorners = new Vector3[4];
        tooltipBack.GetWorldCorners(worldCorners);
        Vector3 worldAlignmentPoint = isPassiveSkillTooltip
            ? worldCorners[1]
            : (worldCorners[0] + worldCorners[3]) * 0.5f;
        Vector2 currentLocalPoint = parentRect.InverseTransformPoint(worldAlignmentPoint);
        Vector2 correction = targetLocalPoint - currentLocalPoint;
        skillTooltipRectTransform.localPosition += new Vector3(correction.x, correction.y);
        tooltipBack.GetWorldCorners(worldCorners);

        float minScreenX = float.MaxValue;
        float minScreenY = float.MaxValue;
        float maxScreenX = float.MinValue;
        float maxScreenY = float.MinValue;

        for (int i = 0; i < worldCorners.Length; i++)
        {
            Vector2 cornerScreen = RectTransformUtility.WorldToScreenPoint(canvasCamera, worldCorners[i]);
            minScreenX = Mathf.Min(minScreenX, cornerScreen.x);
            minScreenY = Mathf.Min(minScreenY, cornerScreen.y);
            maxScreenX = Mathf.Max(maxScreenX, cornerScreen.x);
            maxScreenY = Mathf.Max(maxScreenY, cornerScreen.y);
        }

        float paddingX = Mathf.Max(0f, skillTooltipScreenPadding.x);
        float paddingY = Mathf.Max(0f, skillTooltipScreenPadding.y);
        float deltaScreenX = 0f;
        float deltaScreenY = 0f;

        if (minScreenX < paddingX)
            deltaScreenX = paddingX - minScreenX;
        else if (maxScreenX > Screen.width - paddingX)
            deltaScreenX = (Screen.width - paddingX) - maxScreenX;

        if (minScreenY < paddingY)
            deltaScreenY = paddingY - minScreenY;
        else if (maxScreenY > Screen.height - paddingY)
            deltaScreenY = (Screen.height - paddingY) - maxScreenY;

        if (!isPassiveSkillTooltip)
            deltaScreenY = Mathf.Max(0f, deltaScreenY);
        if (Mathf.Approximately(deltaScreenX, 0f) && Mathf.Approximately(deltaScreenY, 0f))
            return;

        Vector2 currentScreenPivot = RectTransformUtility.WorldToScreenPoint(
            canvasCamera,
            skillTooltipRectTransform.position);
        Vector2 correctedScreenPivot = currentScreenPivot + new Vector2(deltaScreenX, deltaScreenY);

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parentRect,
                correctedScreenPivot,
                canvasCamera,
                out Vector2 correctedLocalPoint))
        {
            return;
        }

        Vector3 localPosition = skillTooltipRectTransform.localPosition;
        localPosition.x = correctedLocalPoint.x;
        localPosition.y = correctedLocalPoint.y;
        skillTooltipRectTransform.localPosition = localPosition;
    }

    private void ApplySkillTooltipResourceIconColor(ReferenceResource resource)
    {
        if (skillTooltipResourceIconImage == null)
            return;

        SetImageColorPreserveAlpha(skillTooltipResourceIconImage, GetSkillResourceColor(resource));
    }

    private Color GetSkillResourceColor(ReferenceResource resource)
    {
        return resource switch
        {
            ReferenceResource.HP => skillTooltipHpResourceColor,
            ReferenceResource.Cost => skillTooltipManaResourceColor,
            _ => skillTooltipDefaultResourceColor
        };
    }

    private void ApplySkillTooltipRarityLineColor(SkillMasterData skillData)
    {
        if (skillTooltipLineImage == null || skillData == null)
            return;

        Color targetColor;

        if (skillData.Category == Category.Move || skillData.Rarity == SkillRarity.Move)
        {
            targetColor = skillTooltipMoveLineColor;
        }
        else
        {
            targetColor = skillData.Rarity switch
            {
                SkillRarity.Rare => skillTooltipRareLineColor,
                SkillRarity.Epic => skillTooltipEpicLineColor,
                SkillRarity.Unique => skillTooltipUniqueLineColor,
                SkillRarity.Exclusive => skillTooltipExclusiveLineColor,
                _ => skillTooltipCommonLineColor
            };
        }

        SetImageColorPreserveAlpha(skillTooltipLineImage, targetColor);
    }

    private static void SetImageColorPreserveAlpha(Image image, Color color)
    {
        if (image == null)
            return;

        Color current = image.color;
        image.color = new Color(color.r, color.g, color.b, current.a);
    }

    private static string GetSkillTooltipTypeDisplayName(SkillMasterData skillData)
    {
        if (skillData == null)
            return string.Empty;

        if (skillData.Category == Category.Move || skillData.Rarity == SkillRarity.Move)
            return GameLocalization.Get("common.move");

        if (skillData.Category == Category.Passive)
            return GameLocalization.Get("common.passive");

        if (skillData.IsFastSkill == 1)
            return GameLocalization.Get("ui.record.fast_skill");

        return skillData.SkillType switch
        {
            SkillType.Buff => GameLocalization.Get("common.buff"),
            SkillType.Debuff => GameLocalization.Get("common.debuff"),
            SkillType.Attack => GameLocalization.Get("common.attack"),
            _ => string.Empty
        };
    }

    private void RefreshActionButtonLabels()
    {
        ApplyActionButtonLabel(moveButton, "common.move", "이동");
        ApplyActionButtonLabel(flipButton, "battle.action.flip.name", "전환");
        ApplyActionButtonLabel(cancelButton, "common.cancel", "취소");
    }

    private static void ApplyActionButtonLabel(Button button, string key, string fallback)
    {
        if (button == null) return;
        TMP_Text label = FindChildComponent<TMP_Text>(button.transform, "Text");
        if (label != null)
        {
            LocalizedTMPText.ProtectDynamicOwnership(label);
            LocaleTMPFontGuard.SetText(label, GameLocalization.Get(key, fallback));
            return;
        }
        Text legacyLabel = FindChildComponent<Text>(button.transform, "Text");
        if (legacyLabel != null)
            legacyLabel.text = GameLocalization.Get(key, fallback);
    }

    private static void SetPartyName(TMP_Text label, CharacterRuntimeData runtime, CharacterMasterData master)
    {
        if (label == null) return;
        LocaleTMPFontGuard.SetText(label, master != null && !string.IsNullOrWhiteSpace(master.Name)
            ? GameDataLocalization.CharacterName(master)
            : runtime.CharacterId);
    }

    private void RefreshPartyNames()
    {
        var database = DataManager.Instance?.CharacterDatabase;
        if (database == null) return;
        for (int i = 0; i < partySlots.Length; i++)
        {
            var runtime = partyRuntimes[i];
            var label = partySlots[i]?.NameText;
            if (runtime == null || label == null) continue;
            database.TryGet(runtime.CharacterId, out var master);
            SetPartyName(label, runtime, master);
        }
    }

    private void HandleLocaleTableReady(UnityEngine.Localization.Locale _)
    {
        RefreshPartyNames();
        RefreshActionButtonLabels();
        if (isEquipmentTooltipVisible && equipmentTooltipAnchor != null &&
            itemButton != null && equipmentTooltipAnchor == itemButton.GetComponent<RectTransform>())
            ShowActionButtonTooltip(2);

        if (displayedSkillInfoData == null)
            return;

        if (isSkillTooltipVisible)
            ShowSkillTooltip(displayedSkillInfoData);
        else
            ShowSkillInfo(displayedSkillInfoData);
    }

    private void ShowSkillInfo(SkillMasterData skillData)
    {
        if (skillData == null)
            return;

        displayedSkillInfoData = skillData;
        BattlePlayerSkillPreview preview = GetSkillPreview(skillData);

        SetSkillInfoImage(skillInfoIconImage, ResolveSkillIcon(skillData.SkillId, skillData));
        SkillUpgradeMarkStyle.ApplyShared(skillInfoIconImage, skillData);
        SetSkillInfoImage(skillInfoRangeImage, ResolveSkillRangeIcon(skillData.RangeId));

        if (skillInfoNameText != null)
        {
            skillInfoNameText.text = !string.IsNullOrWhiteSpace(skillData.Name)
                ? GameDataLocalization.SkillName(skillData)
                : skillData.SkillId;
        }

        RefreshSkillInfoRarity(skillData);
        RefreshSkillInfoCost(skillData);

        if (skillInfoTypeText != null)
            skillInfoTypeText.text = GetSkillTypeDisplayName(skillData);

        if (skillInfoDetailsText != null)
        {
            skillInfoDetailsText.text = !string.IsNullOrWhiteSpace(skillData.Details)
                ? BattlePlayerSkillPreviewCalculator.FormatDescription(
                    skillData,
                    GameDataLocalization.SkillDetailsTemplate(skillData),
                    preview,
                    SkillDetailNumericLinkHandler.DetailedMode,
                    hoveredSkillDetailsLinkId)
                : string.Empty;
        }

        RefreshSkillInfoEffects(skillData);
    }

    private void RefreshSkillInfoRarity(SkillMasterData skillData)
    {
        CaptureSkillInfoRarityDefaultColors();

        if (skillInfoRarityText != null)
            LocaleTMPFontGuard.SetText(skillInfoRarityText, GetSkillRarityDisplayName(skillData));

        if (skillData == null)
        {
            RestoreSkillInfoRarityDefaultColors();
            return;
        }

        if (skillData != null && (skillData.Category == Category.Move || skillData.Rarity == SkillRarity.Move))
        {
            RestoreSkillInfoRarityDefaultColors();
            return;
        }

        Color rarityColor = GetSkillInfoRarityColor(skillData.Rarity);

        if (skillInfoRarityText != null)
            skillInfoRarityText.color = rarityColor;

        if (skillInfoRarityImage != null)
            skillInfoRarityImage.color = rarityColor;
    }

    private void CaptureSkillInfoRarityDefaultColors()
    {
        if (hasSkillInfoRarityDefaultColors)
            return;

        if (skillInfoRarityText == null && skillInfoRarityImage == null)
            return;

        if (skillInfoRarityText != null)
            skillInfoRarityDefaultTextColor = skillInfoRarityText.color;

        if (skillInfoRarityImage != null)
            skillInfoRarityDefaultImageColor = skillInfoRarityImage.color;

        hasSkillInfoRarityDefaultColors = true;
    }

    private void RestoreSkillInfoRarityDefaultColors()
    {
        CaptureSkillInfoRarityDefaultColors();

        if (skillInfoRarityText != null)
            skillInfoRarityText.color = skillInfoRarityDefaultTextColor;

        if (skillInfoRarityImage != null)
            skillInfoRarityImage.color = skillInfoRarityDefaultImageColor;
    }

    private void RefreshSkillInfoCost(SkillMasterData skillData)
    {
        if (skillData == null)
            return;

        if (skillInfoCostNameText != null)
            LocaleTMPFontGuard.SetText(skillInfoCostNameText, GetResourceDisplayName(skillData.ReferenceResource));

        if (skillInfoCostValueText != null)
        {
            skillInfoCostValueText.text = GetSkillCostDisplayText(skillData);
            skillInfoCostValueText.fontSize = skillData.Category == Category.Move
                ? MoveSkillCostFontSize
                : DefaultSkillCostFontSize;
        }

        SetSkillInfoImage(
            skillInfoCostIconImage,
            GetResourceIcon(skillData.ReferenceResource)
        );

        bool isResourceUnavailable = !CanUseSkillWithPreviewResource(skillData);
        ApplySkillResourceVisualColor(
            skillInfoCostIconImage,
            skillInfoCostValueText,
            skillData,
            isResourceUnavailable);
    }

    private string GetSkillCostDisplayText(SkillMasterData skillData)
    {
        if (skillData == null)
            return string.Empty;

        if (skillData.Category == Category.Move)
            return GameLocalization.Get("battle.skill.move_distance");

        BattlePlayerSkillPreview preview = GetSkillPreview(skillData);
        int cost = preview != null
            ? preview.PayAmount
            : Mathf.Max(0, skillData.ResourceCostValue);
        return cost.ToString();
    }

    private BattlePlayerSkillPreview GetSkillPreview(SkillMasterData skillData)
    {
        int slotIndex = battleTimelineController != null
            ? battleTimelineController.ActiveSlotIndex
            : -1;

        return BattlePlayerSkillPreviewCalculator.CreatePreview(
            boundRuntime,
            skillData,
            slotIndex,
            battleTimelineController);
    }

    private void RefreshSkillInfoEffects(SkillMasterData skillData)
    {
        List<SkillEffectEntry> entries = skillData.EffectEntries;

        if ((entries == null || entries.Count == 0) && DataManager.Instance != null)
        {
            entries = SkillEffectParser.Parse(
                skillData,
                DataManager.Instance.EffectDatabase
            );
        }

        SetSkillEffectSlot(0, entries != null && entries.Count > 0 ? entries[0] : null);
        SetSkillEffectSlot(1, entries != null && entries.Count > 1 ? entries[1] : null);
        SetSkillEffectSlot(2, entries != null && entries.Count > 2 ? entries[2] : null);
    }

    private void SetSkillEffectSlot(int index, SkillEffectEntry entry)
    {
        GameObject root;
        TMP_Text effectText;
        TMP_Text effectValue;

        switch (index)
        {
            case 0:
                root = skillEffect01;
                effectText = skillEffect01Text;
                effectValue = skillEffect01Value;
                break;

            case 1:
                root = skillEffect02;
                effectText = skillEffect02Text;
                effectValue = skillEffect02Value;
                break;

            default:
                root = skillEffect03;
                effectText = skillEffect03Text;
                effectValue = skillEffect03Value;
                break;
        }

        bool visible = entry != null && !string.IsNullOrWhiteSpace(entry.EffectId);

        if (root != null)
            root.SetActive(visible);

        if (!visible)
            return;

        if (effectText != null)
            LocaleTMPFontGuard.SetText(effectText, GetEffectDisplayName(entry));

        if (effectValue != null)
            effectValue.text = GetEffectDisplayValue(entry).ToString();
    }

    private static int GetEffectDisplayValue(SkillEffectEntry entry)
    {
        if (entry == null)
            return 0;

        return entry.ValueAmount != 0
            ? entry.ValueAmount
            : entry.CountAmount;
    }

    private static string GetEffectDisplayName(SkillEffectEntry entry)
    {
        if (entry == null)
            return string.Empty;

        string effectName = entry.EffectData != null &&
                            !string.IsNullOrWhiteSpace(entry.EffectData.Name)
            ? GameDataLocalization.EffectName(entry.EffectData)
            : entry.EffectId;

        string normalized = effectName.Replace(" ", string.Empty).ToLowerInvariant();

        if (normalized.Contains("타격") || normalized.Contains("strike"))
            return GameLocalization.Get("common.damage");

        return effectName;
    }

    private static string GetSkillTypeDisplayName(SkillMasterData skillData)
    {
        if (skillData == null)
            return string.Empty;

        // 이동 스킬을 포함해 Range_All을 사용하는 스킬은 RangeType과 관계없이
        // UI에서 '전체'로 표시합니다.
        if (BattleRangeCalculator.IsAllRangeId(skillData.RangeId))
            return GameLocalization.Get("battle.skill_type.all");

        // Range_Self는 RangeType과 관계없이 자기 자신을 대상으로 하는 범위이므로
        // UI에서 '개인'으로 표시합니다.
        if (string.Equals(skillData.RangeId, "Range_Self", StringComparison.OrdinalIgnoreCase))
            return GameLocalization.Get("battle.skill_type.self");

        switch (skillData.RangeType)
        {
            case RangeType.Selection:
                return GameLocalization.Get("battle.skill_type.ranged");

            case RangeType.Direction:
                return GameLocalization.Get("battle.skill_type.melee");

            default:
                return string.Empty;
        }
    }

    private string GetSkillRarityDisplayName(SkillMasterData skillData)
    {
        if (skillData == null)
            return string.Empty;

        switch (skillData.Category)
        {
            case Category.Unique:
                return GameLocalization.Get("battle.skill_rarity.unique_memory");

            case Category.Ability:
                return GameLocalization.Get("battle.skill_rarity.ability_memory");

            case Category.Passive:
                return GameLocalization.Get("battle.skill_rarity.passive_memory");

            case Category.Move:
                return GameLocalization.Get("battle.skill_rarity.move");

            default:
                return skillData.Rarity switch
                {
                    SkillRarity.Common => GameLocalization.Get("battle.skill_rarity.common_memory"),
                    SkillRarity.Rare => GameLocalization.Get("battle.skill_rarity.rare_memory"),
                    SkillRarity.Epic => GameLocalization.Get("battle.skill_rarity.epic_memory"),
                    SkillRarity.Unique => GameLocalization.Get("battle.skill_rarity.unique"),
                    SkillRarity.Exclusive => GameLocalization.Get("battle.skill_rarity.exclusive"),
                    SkillRarity.Move => GameLocalization.Get("battle.skill_rarity.move"),
                    _ => string.Empty
                };
        }
    }

    private Color GetSkillInfoRarityColor(SkillRarity rarity)
    {
        string canonicalRarity = SkillRarityUtility.GetCanonicalName(rarity);
        if (RecordPanelUI.TryGetCachedRarityDisplayColor(canonicalRarity, out Color recordColor))
            return recordColor;

        switch (rarity)
        {
            case SkillRarity.Exclusive:
                return exclusiveRarityColor;
            case SkillRarity.Rare:
                return rareRarityColor;
            case SkillRarity.Epic:
                return epicRarityColor;
            case SkillRarity.Unique:
                return uniqueRarityColor;
            default:
                return commonRarityColor;
        }
    }

    private string GetResourceDisplayName(ReferenceResource resource)
    {
        switch (resource)
        {
            case ReferenceResource.HP:
                return GameLocalization.Get("common.hp");

            case ReferenceResource.UniqueResource:
                return boundMaster != null
                    ? GetUniqueResourceDisplayName(boundMaster.ResourceType)
                    : GameLocalization.Get("resource.unique");

            case ReferenceResource.MovePoint:
                return GameLocalization.Get("common.move");

            case ReferenceResource.Cost:
            default:
                return GameLocalization.Get("common.cost");
        }
    }

    private static string GetUniqueResourceDisplayName(ResourceType resourceType)
    {
        switch (resourceType)
        {
            case ResourceType.Rage: return GameLocalization.Get("resource.rage");
            case ResourceType.Momentum: return GameLocalization.Get("resource.momentum");
            case ResourceType.Aether: return GameLocalization.Get("resource.aether");
            case ResourceType.Faith: return GameLocalization.Get("resource.faith");
            case ResourceType.Blood: return GameLocalization.Get("resource.blood");
            default: return GameLocalization.Get("resource.unique");
        }
    }

    public Sprite GetResourceIcon(ReferenceResource resource)
    {
        switch (resource)
        {
            case ReferenceResource.HP:
                return hpResourceIcon;

            case ReferenceResource.UniqueResource:
                return uniqueResourceIcon;

            case ReferenceResource.MovePoint:
                return moveResourceIcon;

            case ReferenceResource.Cost:
            default:
                return costResourceIcon;
        }
    }

    private static Sprite ResolveSkillRangeIcon(string rangeId)
    {
        if (string.IsNullOrWhiteSpace(rangeId) ||
            DataManager.Instance == null ||
            DataManager.Instance.SkillRangeIconDatabase == null)
        {
            return null;
        }

        return DataManager.Instance.SkillRangeIconDatabase.TryGetIcon(rangeId, out Sprite icon)
            ? icon
            : null;
    }

    private static void SetSkillInfoImage(Image image, Sprite sprite)
    {
        if (image == null)
            return;

        image.sprite = sprite;
        image.enabled = sprite != null;
        image.gameObject.SetActive(sprite != null);
        image.preserveAspect = true;
    }

    private void RefreshAnimatedStats(
        int targetHp,
        int maxHp,
        int targetCost,
        int maxCost,
        int targetArmor,
        int targetRecovery,
        int targetResource,
        int maxResource)
    {
        if (!hasDisplayedStats)
        {
            StopNumberChangeCoroutine();
            displayedHp = targetHp;
            displayedCost = targetCost;
            displayedArmor = targetArmor;
            displayedRecovery = targetRecovery;
            displayedResource = targetResource;
            hasDisplayedStats = true;
            ApplyDisplayedStats(maxHp, maxCost, maxResource);
            return;
        }

        bool unchanged = displayedHp == targetHp &&
                         displayedCost == targetCost &&
                         displayedArmor == targetArmor &&
                         displayedRecovery == targetRecovery &&
                         displayedResource == targetResource;

        if (unchanged)
        {
            StopNumberChangeCoroutine();
            ApplyDisplayedStats(maxHp, maxCost, maxResource);
            return;
        }

        StopNumberChangeCoroutine();
        numberChangeCoroutine = StartCoroutine(
            AnimateNumberChanges(
                targetHp,
                maxHp,
                targetCost,
                maxCost,
                targetArmor,
                targetRecovery,
                targetResource,
                maxResource
            )
        );
    }

    private IEnumerator AnimateNumberChanges(
        int targetHp,
        int maxHp,
        int targetCost,
        int maxCost,
        int targetArmor,
        int targetRecovery,
        int targetResource,
        int maxResource)
    {
        int startHp = displayedHp;
        int startCost = displayedCost;
        int startArmor = displayedArmor;
        int startRecovery = displayedRecovery;
        int startResource = displayedResource;

        if (numberChangeDuration <= 0f)
        {
            displayedHp = targetHp;
            displayedCost = targetCost;
            displayedArmor = targetArmor;
            displayedRecovery = targetRecovery;
            displayedResource = targetResource;
            ApplyDisplayedStats(maxHp, maxCost, maxResource);
            numberChangeCoroutine = null;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < numberChangeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / numberChangeDuration);

            displayedHp = Mathf.RoundToInt(Mathf.Lerp(startHp, targetHp, progress));
            displayedCost = Mathf.RoundToInt(Mathf.Lerp(startCost, targetCost, progress));
            displayedArmor = Mathf.RoundToInt(Mathf.Lerp(startArmor, targetArmor, progress));
            displayedRecovery = Mathf.RoundToInt(Mathf.Lerp(startRecovery, targetRecovery, progress));
            displayedResource = Mathf.RoundToInt(Mathf.Lerp(startResource, targetResource, progress));

            ApplyDisplayedStats(maxHp, maxCost, maxResource);
            yield return null;
        }

        displayedHp = targetHp;
        displayedCost = targetCost;
        displayedArmor = targetArmor;
        displayedRecovery = targetRecovery;
        displayedResource = targetResource;
        ApplyDisplayedStats(maxHp, maxCost, maxResource);
        numberChangeCoroutine = null;
    }

    private void ApplyDisplayedStats(int maxHp, int maxCost, int maxResource)
    {
        RefreshCurrentAndMaxText(hpValueText, displayedHp, maxHp);
        RefreshCurrentAndMaxText(costValueText, displayedCost, maxCost, false);

        if (armorValueText != null)
            armorValueText.text = Mathf.Max(0, displayedArmor).ToString();

        if (recoveryValueText != null)
            recoveryValueText.text = Mathf.Max(0, displayedRecovery).ToString();

        RefreshUniqueResource(maxResource, displayedResource);
    }

    private void StopNumberChangeCoroutine()
    {
        if (numberChangeCoroutine == null)
            return;

        StopCoroutine(numberChangeCoroutine);
        numberChangeCoroutine = null;
    }

    private void RefreshUniqueResource(int maxResource, int currentResource)
    {
        GameObject[] slots = GetResourceSlots();
        currentResource = Mathf.Clamp(
            currentResource,
            0,
            Mathf.Max(0, maxResource)
        );

        bool useThreeSlotLayout = maxResource <= 3;

        for (int i = 0; i < slots.Length; i++)
        {
            GameObject slot = slots[i];
            if (slot == null)
                continue;

            bool slotVisible = !useThreeSlotLayout || (i >= 1 && i <= 3);
            slot.SetActive(slotVisible);

            if (!slotVisible)
                continue;

            int visibleSlotIndex = useThreeSlotLayout ? i - 1 : i;
            SetChildImageEnabled(slot, visibleSlotIndex < currentResource);
        }
    }

    private GameObject[] GetResourceSlots()
    {
        return new[]
        {
            resource01,
            resource02,
            resource03,
            resource04,
            resource05
        };
    }

    private static void SetChildImageEnabled(GameObject slot, bool enabled)
    {
        if (slot == null)
            return;

        Transform imageTransform = slot.transform.Find("Image");
        if (imageTransform == null)
            return;

        imageTransform.gameObject.SetActive(enabled);
    }


    private void RefreshStatusEffects()
    {
        ConfigureStatusEffectLayout();

        if (statusEffectListRoot == null ||
            statusEffectIconPrefab == null ||
            boundRuntime == null ||
            boundRuntime.StatusEffects == null)
        {
            ClearStatusEffectIcons();
            return;
        }

        Dictionary<string, StatusEffectRuntimeData> mergedStatusEffects =
            new Dictionary<string, StatusEffectRuntimeData>(StringComparer.Ordinal);

        for (int i = 0; i < boundRuntime.StatusEffects.Count; i++)
        {
            StatusEffectRuntimeData statusEffect = boundRuntime.StatusEffects[i];
            if (statusEffect == null || !statusEffect.IsValid())
                continue;

            if (mergedStatusEffects.TryGetValue(statusEffect.EffectId, out StatusEffectRuntimeData existing))
            {
                existing.Stack += statusEffect.Stack;
                existing.TurnCount = Mathf.Max(existing.TurnCount, statusEffect.TurnCount);
                continue;
            }

            mergedStatusEffects.Add(
                statusEffect.EffectId,
                new StatusEffectRuntimeData
                {
                    EffectId = statusEffect.EffectId,
                    Stack = statusEffect.Stack,
                    TurnCount = statusEffect.TurnCount,
                    IsPassive = statusEffect.IsPassive,
                    SourceSkillId = statusEffect.SourceSkillId
                });
        }

        // 현재 선택 캐릭터의 상태효과 아이콘도 Party 슬롯과 동일하게 재사용합니다.
        // 기존 코드는 RefreshStatusEffects가 호출될 때마다 전부 Destroy/Instantiate해서
        // 마우스가 같은 아이콘 위에 있어도 OnDisable/OnDestroy -> Hide가 반복되었습니다.
        Dictionary<string, StatusEffectIcon> existingIcons =
            new Dictionary<string, StatusEffectIcon>(StringComparer.Ordinal);

        for (int i = spawnedStatusEffectIcons.Count - 1; i >= 0; i--)
        {
            StatusEffectIcon icon = spawnedStatusEffectIcons[i];
            if (icon == null)
            {
                spawnedStatusEffectIcons.RemoveAt(i);
                continue;
            }

            string objectName = icon.gameObject.name;
            const string prefix = "StatusEffect_";
            string effectId = objectName.StartsWith(prefix, StringComparison.Ordinal)
                ? objectName.Substring(prefix.Length)
                : string.Empty;

            if (string.IsNullOrWhiteSpace(effectId) || existingIcons.ContainsKey(effectId))
            {
                spawnedStatusEffectIcons.RemoveAt(i);
                Destroy(icon.gameObject);
                continue;
            }

            existingIcons.Add(effectId, icon);
        }

        List<StatusEffectIcon> refreshedIcons = new List<StatusEffectIcon>();
        int siblingIndex = 0;

        foreach (KeyValuePair<string, StatusEffectRuntimeData> pair in mergedStatusEffects)
        {
            string effectId = pair.Key;
            StatusEffectRuntimeData statusEffect = pair.Value;

            if (!existingIcons.TryGetValue(effectId, out StatusEffectIcon icon) || icon == null)
            {
                icon = Instantiate(statusEffectIconPrefab, statusEffectListRoot);
                icon.gameObject.name = $"StatusEffect_{effectId}";
            }
            else
            {
                existingIcons.Remove(effectId);
            }

            icon.Set(statusEffect);
            icon.transform.SetSiblingIndex(siblingIndex++);
            refreshedIcons.Add(icon);
        }

        foreach (StatusEffectIcon unusedIcon in existingIcons.Values)
        {
            if (unusedIcon != null)
                Destroy(unusedIcon.gameObject);
        }

        spawnedStatusEffectIcons.Clear();
        spawnedStatusEffectIcons.AddRange(refreshedIcons);

        LayoutRebuilder.ForceRebuildLayoutImmediate(statusEffectListRoot);
    }

    private void ConfigureStatusEffectLayout()
    {
        if (statusEffectListRoot == null)
            return;

        GridLayoutGroup grid = statusEffectListRoot.GetComponent<GridLayoutGroup>();
        if (grid == null)
            grid = statusEffectListRoot.gameObject.AddComponent<GridLayoutGroup>();

        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Mathf.Max(1, statusEffectColumnCount);
        grid.cellSize = statusEffectCellSize;
        grid.spacing = statusEffectSpacing;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.childAlignment = TextAnchor.UpperLeft;

        ContentSizeFitter fitter = statusEffectListRoot.GetComponent<ContentSizeFitter>();
        if (fitter == null)
            fitter = statusEffectListRoot.gameObject.AddComponent<ContentSizeFitter>();

        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private void ClearStatusEffectIcons()
    {
        for (int i = spawnedStatusEffectIcons.Count - 1; i >= 0; i--)
        {
            StatusEffectIcon icon = spawnedStatusEffectIcons[i];
            if (icon != null)
                Destroy(icon.gameObject);
        }

        spawnedStatusEffectIcons.Clear();

        if (statusEffectListRoot == null)
            return;

        for (int i = statusEffectListRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = statusEffectListRoot.GetChild(i);
            if (child != null && child.GetComponent<StatusEffectIcon>() != null)
                Destroy(child.gameObject);
        }
    }


    private int ResolveRecovery()
    {
        if (boundRuntime == null)
            return 0;

        int recovery = BattleEquipmentEffectService.GetEffectiveCostRecovery(
            boundRuntime,
            boundMaster
        );

        return Mathf.Max(0, recovery);
    }

    private int ResolveMaxHp()
    {
        if (boundRuntime.MaxHP > 0)
            return boundRuntime.MaxHP;

        if (boundMaster != null && boundMaster.MaxHP > 0)
            return boundMaster.MaxHP;

        return Mathf.Max(1, boundRuntime.CurrentHP);
    }

    public static int ResolvePartyMaxHP(CharacterRuntimeData runtime)
    {
        return runtime != null ? Mathf.Max(0, runtime.MaxHP) : 0;
    }

    public static int ResolvePartyMaxCost(CharacterRuntimeData runtime)
    {
        return runtime != null ? Mathf.Max(0, runtime.MaxCost) : 0;
    }

    private int ResolveMaxCost()
    {
        if (boundRuntime.MaxCost > 0)
            return boundRuntime.MaxCost;

        if (boundMaster != null && boundMaster.MaxCost > 0)
            return boundMaster.MaxCost;

        return Mathf.Max(1, boundRuntime.CurrentCost);
    }

    private int ResolveMaxResource()
    {
        if (boundMaster != null)
            return Mathf.Max(0, boundMaster.MaxResource);

        return UniqueResourceRuntimeUtility.GetDisplayCurrent(boundRuntime);
    }

    private static void RefreshCurrentAndMaxText(
        TMP_Text valueText,
        int current,
        int max,
        bool clampCurrentToMax = true)
    {
        if (valueText == null)
            return;

        max = Mathf.Max(0, max);
        current = clampCurrentToMax
            ? Mathf.Clamp(current, 0, max)
            : Mathf.Max(0, current);

        valueText.text = $"{current}/{max}";
    }

    private void Clear()
    {
        ClearSkillList();
        ClearMoveAndItemButtons();
        StopNumberChangeCoroutine();
        hasDisplayedStats = false;
        ResetRuntimeDisplayState();
    }

    private static void SetStatVisualActive(
        Image iconImage,
        TMP_Text valueText,
        bool active)
    {
        if (iconImage != null)
            iconImage.gameObject.SetActive(active);

        if (valueText != null)
            valueText.gameObject.SetActive(active);
    }

    private static void SetText(TMP_Text target, string value)
    {
        if (target != null)
            target.text = value;
    }
}

public sealed class BattlePassiveIconHoverTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private Action onPointerEnter;
    private Action onPointerExit;

    public void Configure(Action pointerEnter, Action pointerExit)
    {
        onPointerEnter = pointerEnter;
        onPointerExit = pointerExit;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!GamepadNavigationRouter.SuppressBattleFocusTooltip) onPointerEnter?.Invoke();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        onPointerExit?.Invoke();
    }

    private void OnDisable()
    {
        onPointerExit?.Invoke();
    }
}

public sealed class BattleEquipmentIconHoverTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const float EquipmentHoverScale = 1.1f;

    private Action onPointerEnter;
    private Action onPointerExit;
    private Transform scaleTarget;
    private bool hoverEnabled;

    public void Configure(
        Action pointerEnter,
        Action pointerExit,
        Transform target,
        bool enableHover)
    {
        if (scaleTarget != null && scaleTarget != target)
            scaleTarget.localScale = Vector3.one;

        onPointerEnter = pointerEnter;
        onPointerExit = pointerExit;
        scaleTarget = target;
        hoverEnabled = enableHover;

        if (!hoverEnabled)
            ResetScale();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!hoverEnabled)
            return;

        if (scaleTarget != null)
            scaleTarget.localScale = Vector3.one * EquipmentHoverScale;

        if (!GamepadNavigationRouter.SuppressBattleFocusTooltip) onPointerEnter?.Invoke();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        ResetScale();
        onPointerExit?.Invoke();
    }

    private void OnDisable()
    {
        ResetScale();
        onPointerExit?.Invoke();
    }

    private void ResetScale()
    {
        if (scaleTarget != null)
            scaleTarget.localScale = Vector3.one;
    }
}

public sealed class BattleCharacterSelectTarget : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    private const float HoverScale = 1.25f;
    private const float ScaleLerpSpeed = 14f;
    private static readonly Color32 SelectedLineColor = new Color32(0x4E, 0x66, 0xDF, 0xFF);
    private static readonly Color32 DefaultLineColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);

    private BattleCharacterPanelUI owner;
    private int index;
    private Vector3 normalScale = Vector3.one;
    private bool scaleCaptured;
    private bool isPointerOver;
    private bool isSelected;
    private bool isAvailable = true;
    private Image lineImage;

    public void Configure(BattleCharacterPanelUI panel, int partyIndex)
    {
        owner = panel;
        index = partyIndex;
        CaptureNormalScale();

        // Char_Select는 BattleCharacterSelectTarget이 스케일을 전담합니다.
        // 기존에 BattleCharacterSkillHoverUI가 붙어 있으면 두 Update가 서로 다른
        // 목표 스케일을 적용해 1.05 부근에서 흔들리는 현상이 생기므로 비활성화합니다.
        BattleCharacterSkillHoverUI skillHover = GetComponent<BattleCharacterSkillHoverUI>();
        if (skillHover != null)
            skillHover.enabled = false;

        if (lineImage == null)
        {
            Transform line = transform.Find("Line");
            if (line != null)
                lineImage = line.GetComponent<Image>();
        }
        ApplyLineColor();

        Graphic graphic = GetComponent<Graphic>();
        if (graphic != null)
            graphic.raycastTarget = true;
    }

    public void SetAvailable(bool available)
    {
        isAvailable = available;

        if (!isAvailable)
        {
            isPointerOver = false;
            isSelected = false;
        }

        ApplyScale(!isAvailable);
        ApplyLineColor();
    }

    public void SetSelected(bool selected)
    {
        isSelected = isAvailable && selected;
        ApplyScale(false);
        ApplyLineColor();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!isAvailable)
            return;

        isPointerOver = true;
        ApplyScale(false);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isPointerOver = false;
        ApplyScale(false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!isAvailable || eventData.button != PointerEventData.InputButton.Left)
            return;

        owner?.SelectPartyIndex(index);
    }

    private void Update()
    {
        ApplyScale(false);
    }

    private void OnDisable()
    {
        isPointerOver = false;
        ApplyScale(true);
    }

    private void CaptureNormalScale()
    {
        if (scaleCaptured)
            return;

        normalScale = transform.localScale;
        scaleCaptured = true;
    }

    private void ApplyLineColor()
    {
        if (lineImage == null)
            return;

        Color32 target = isSelected ? SelectedLineColor : DefaultLineColor;
        Color32 current = lineImage.color;
        target.a = current.a;
        lineImage.color = target;
    }

    private void ApplyScale(bool instant)
    {
        CaptureNormalScale();

        bool enlarged = isAvailable && (isPointerOver || isSelected);
        Vector3 targetScale = normalScale * (enlarged ? HoverScale : 1f);

        if (instant || ScaleLerpSpeed <= 0f)
        {
            transform.localScale = targetScale;
            return;
        }

        float t = 1f - Mathf.Exp(-ScaleLerpSpeed * Time.unscaledDeltaTime);
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, t);
    }
}



/// <summary>
/// CharHUD의 Back과 Choice/Image 클릭을 파티 캐릭터 선택에 전달합니다.
/// </summary>
public sealed class BattlePartyHudClickTarget : MonoBehaviour,
    IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    private static readonly Color32 HoverColor = new Color32(0x19, 0x2B, 0x46, 0xFF);

    private BattleCharacterPanelUI owner;
    private int partyIndex;
    private Image hoverImage;
    private Color normalColor;

    public void Configure(BattleCharacterPanelUI panel, int index, Image image)
    {
        owner = panel;
        partyIndex = index;

        if (hoverImage == image)
            return;

        RestoreColor();
        hoverImage = image;
        if (hoverImage != null)
            normalColor = hoverImage.color;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (hoverImage != null)
            hoverImage.color = HoverColor;
        owner?.SetPartyPortraitHovered(partyIndex, true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        RestoreColor();
        owner?.SetPartyPortraitHovered(partyIndex, false);
    }

    private void OnDisable()
    {
        RestoreColor();
        owner?.SetPartyPortraitHovered(partyIndex, false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
            return;

        RestoreColor();
        owner?.SelectPartyIndex(partyIndex);
    }

    private void RestoreColor()
    {
        if (hoverImage != null)
            hoverImage.color = normalColor;
    }
}
