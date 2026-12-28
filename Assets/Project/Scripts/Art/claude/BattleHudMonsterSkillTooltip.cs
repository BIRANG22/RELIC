using Relic.Gameplay.Data;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class BattleHudMonsterSkillTooltip : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private GameObject typeRoot;
    [SerializeField] private TMP_Text typeText;
    [SerializeField] private Image rangeImage;
    [SerializeField] private TMP_Text descriptionText;
    [Tooltip("화면 밖 보정과 호버 판정에 쓰는 배경 영역입니다. 비워 두면 패널 자체를 사용합니다.")]
    [SerializeField] private RectTransform backRect;

    [Header("Layout")]
    [Tooltip("아이콘 위쪽 가운데 기준으로 툴팁 아래쪽 가운데를 얼마나 띄울지 (캔버스 단위)")]
    [SerializeField] private Vector2 offset = new Vector2(0f, 8f);
    [SerializeField] private Vector2 screenPadding = new Vector2(12f, 12f);

    [Header("Timing")]
    [SerializeField] private float fadeInDuration = 0.12f;
    [SerializeField] private float fadeOutDuration = 0.1f;

    private CanvasGroup canvasGroup;
    private RectTransform rectTransform;
    private RectTransform source;
    private bool visible;
    private readonly List<UnitStatusEffectTooltipItemUI> linkedSkillItems = new();

    public RectTransform Source => source;
    internal bool ShowGamepadEffects { get; set; }

    private void Awake()
    {
        EnsureReferences();
        if (!visible && canvasGroup != null)
            canvasGroup.alpha = 0f;
    }

    public void Show(MonsterSkillData skill, RectTransform sourceRect)
    {
        bool padFocus = GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.UsingGamepadPointer;
        if (skill == null || sourceRect == null || (padFocus && !ShowGamepadEffects))
        {
            HideImmediate();
            return;
        }

        EnsureReferences();
        if (!gameObject.activeSelf)
        {
            canvasGroup.alpha = 0f;
            gameObject.SetActive(true);
        }

        transform.SetAsLastSibling();
        source = sourceRect;
        visible = true;
        Fill(skill);
        UpdatePosition();
        var tooltips = UnitStatusEffectTooltipUI.GetOrCreate();
        LobbySlotTooltipPosition.ShowLinkedEffects(rectTransform, GetBackRect(), descriptionText,
            tooltips != null ? tooltips.StatusItemPrefab : null, linkedSkillItems, includeGridEffects: true);
    }

    public void HideFrom(RectTransform sourceRect)
    {
        if (sourceRect != null && sourceRect == source)
            HideImmediate();
    }

    public void HideImmediate()
    {
        visible = false;
        source = null;
        EnsureReferences();
        if (canvasGroup != null)
            canvasGroup.alpha = 0f;
        if (gameObject.activeSelf)
            gameObject.SetActive(false);
    }

    internal void FadeFrom(RectTransform sourceRect)
    {
        if (sourceRect != null && sourceRect == source)
            Hide();
    }

    private void Hide()
    {
        visible = false;
        source = null;
    }

    private void OnDisable()
    {
        visible = false;
        source = null;
    }

    private void Update()
    {
        if (canvasGroup == null)
            return;

        if (visible)
        {
            bool sourceGone = source == null || !source.gameObject.activeInHierarchy;
            // 패드 십자패드 이동 중에는 포커스가 그 아이콘에 있는 동안 유지합니다.
            bool padFocus = GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.UsingGamepadPointer;
            if (sourceGone || !(padFocus ? GamepadNavigationRouter.IsGamepadFocused(source) : IsPointerOver(source)))
                Hide();
        }

        float target = visible ? 1f : 0f;
        float duration = visible ? fadeInDuration : fadeOutDuration;
        canvasGroup.alpha = duration <= 0f
            ? target
            : Mathf.MoveTowards(canvasGroup.alpha, target, Time.unscaledDeltaTime / duration);

        if (!visible && canvasGroup.alpha <= 0f)
            gameObject.SetActive(false);
    }

    private void Fill(MonsterSkillData skill)
    {
        if (nameText != null)
        {
            LocalizedTMPText.ProtectDynamicOwnership(nameText);
            LocaleTMPFontGuard.SetText(nameText, MonsterInfoDataNameResolver.ResolveSkillName(skill));
        }

        string type = GameDataLocalization.MonsterSkillType(skill);
        if (typeRoot != null)
            typeRoot.SetActive(!string.IsNullOrWhiteSpace(type));
        if (typeText != null)
        {
            LocalizedTMPText.ProtectDynamicOwnership(typeText);
            LocaleTMPFontGuard.SetText(typeText, type ?? string.Empty);
        }

        if (rangeImage != null)
        {
            Sprite range = ResolveRangeIcon(skill.RangeId);
            rangeImage.sprite = range;
            rangeImage.enabled = range != null;
        }

        if (descriptionText != null)
        {
            LocalizedTMPText.ProtectDynamicOwnership(descriptionText);
            string description = GameDataLocalization.MonsterSkillDescription(skill);
            string formatted = MonsterSkillDescriptionFormatter.Format(description, skill, true);
            descriptionText.richText = true;
            LocaleTMPFontGuard.SetText(descriptionText, MonsterInfoSkillItemUI.FormatDetailForEffectHover(formatted));

            EffectLinkUnderline.Bind(descriptionText);
            descriptionText.raycastTarget = false;
        }
    }

    private void UpdatePosition()
    {
        if (source == null || rectTransform == null)
            return;

        RectTransform parentRect = rectTransform.parent as RectTransform;
        if (parentRect == null)
            return;

        Camera cam = GetCanvasCamera();
        Canvas.ForceUpdateCanvases();

        Vector3[] corners = new Vector3[4];
        source.GetWorldCorners(corners);
        Vector3 sourceTop = (corners[1] + corners[2]) * 0.5f;

        RectTransform back = GetBackRect();
        back.GetWorldCorners(corners);
        Vector3 backBottom = (corners[0] + corners[3]) * 0.5f;

        Vector2 targetLocal = (Vector2)parentRect.InverseTransformPoint(sourceTop) + offset;
        Vector2 currentLocal = parentRect.InverseTransformPoint(backBottom);
        Vector2 correction = targetLocal - currentLocal;
        rectTransform.localPosition += new Vector3(correction.x, correction.y, 0f);

        // 화면 밖으로 나가지 않게 보정합니다.
        back.GetWorldCorners(corners);
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, corners[i]);
            minX = Mathf.Min(minX, p.x); minY = Mathf.Min(minY, p.y);
            maxX = Mathf.Max(maxX, p.x); maxY = Mathf.Max(maxY, p.y);
        }

        float dx = 0f, dy = 0f;
        if (minX < screenPadding.x) dx = screenPadding.x - minX;
        else if (maxX > Screen.width - screenPadding.x) dx = Screen.width - screenPadding.x - maxX;
        if (minY < screenPadding.y) dy = screenPadding.y - minY;
        else if (maxY > Screen.height - screenPadding.y) dy = Screen.height - screenPadding.y - maxY;

        if (Mathf.Approximately(dx, 0f) && Mathf.Approximately(dy, 0f))
            return;

        Vector2 pivotScreen = RectTransformUtility.WorldToScreenPoint(cam, rectTransform.position);
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(parentRect, pivotScreen + new Vector2(dx, dy), cam, out Vector3 world))
            rectTransform.position = world;
    }

    private bool IsPointerOver(RectTransform rect)
    {
        if (rect == null || !rect.gameObject.activeInHierarchy)
            return false;
        return RectTransformUtility.RectangleContainsScreenPoint(rect, GamepadNavigationRouter.HoverScreenPosition, GetCanvasCamera());
    }

    private RectTransform GetBackRect()
    {
        return backRect != null ? backRect : rectTransform;
    }

    private Camera GetCanvasCamera()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        return canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
    }

    private void EnsureReferences()
    {
        if (rectTransform == null)
            rectTransform = transform as RectTransform;
        if (nameText == null)
            nameText = transform.Find("NameText")?.GetComponent<TMP_Text>();
        if (descriptionText == null)
            descriptionText = transform.Find("DescriptionText")?.GetComponent<TMP_Text>();
        if (rangeImage == null)
            rangeImage = transform.Find("Range")?.GetComponent<Image>();
        if (backRect == null)
            backRect = transform.Find("BackGround/Back") as RectTransform;
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
    }

    private static Sprite ResolveRangeIcon(string rangeId)
    {
        if (string.IsNullOrWhiteSpace(rangeId))
            return null;
        DataManager dataManager = DataManager.Instance;
        if (dataManager == null || dataManager.SkillRangeIconDatabase == null)
            return null;
        return dataManager.SkillRangeIconDatabase.TryGetIcon(rangeId.Trim(), out Sprite icon) ? icon : null;
    }
}
