using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// HUD 몬스터 탭의 스킬 아이콘 한 칸입니다. (monsterSkillslot 프리팹 루트)
// - 마우스를 올리면 BattleHudMonsterSkillTooltip에 이 스킬을 띄웁니다.
// - 호버 시 살짝 커지고 라인 색이 바뀝니다.
[DisallowMultipleComponent]
public class BattleHudMonsterSkillIcon : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    [SerializeField] private Image iconImage;

    [Header("Hover")]
    [Tooltip("비워 두면 자식 Line 이미지를 찾습니다.")]
    [SerializeField] private Image lineImage;
    [SerializeField] private bool changeLineColorOnHover = true;
    [SerializeField] private Color hoverLineColor = Color.white;
    [SerializeField, Min(1f)] private float hoverScale = 1.05f;
    [SerializeField, Min(0f)] private float scaleLerpSpeed = 14f;

    private MonsterSkillData skill;
    private BattleHudMonsterSkillTooltip tooltip;
    private MonsterUnit monster;
    private bool pointerInside;
    private bool focused;
    private GameObject selectIndicator;
    private bool hovered;
    private bool baseCaptured;
    private Vector3 normalScale = Vector3.one;
    private Color normalLineColor = Color.white;

    public MonsterSkillData Skill => skill;

    private void Awake()
    {
        ResolveReferences();
        selectIndicator = transform.Find("Select")?.gameObject;
        RefreshHover();
        CaptureBase();
    }

    public void Bind(MonsterSkillData skillData, BattleHudMonsterSkillTooltip skillTooltip, MonsterUnit owner = null)
    {
        ResolveReferences();
        CaptureBase();

        bool changed = monster != owner || skill != skillData;
        if (hovered && changed && monster != null)
            monster.HideAttackRangePreviewFromTimeline();
        monster = owner;
        skill = skillData;
        if (hovered && changed && monster != null)
            monster.ShowSkillPreview(skill);
        tooltip = skillTooltip;

        Sprite sprite = ResolveSkillIcon(skillData);
        if (iconImage != null)
        {
            iconImage.sprite = sprite;
            iconImage.preserveAspect = true;
            // 아이콘이 없어도 호버는 되도록 투명하게만 둡니다.
            Color c = iconImage.color;
            c.a = sprite != null ? 1f : 0f;
            iconImage.color = c;
            iconImage.raycastTarget = true;
        }

        if (tooltip != null && (tooltip.Source == transform as RectTransform ||
            (changed && hovered && GamepadNavigationRouter.IsGamepadFocused(transform))))
            tooltip.Show(skill, transform as RectTransform);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        pointerInside = true;
        RefreshHover();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        pointerInside = false;
        RefreshHover();
    }

    public void OnSelect(BaseEventData eventData)
    {
        focused = true;
        RefreshHover();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        focused = false;
        RefreshHover();
    }

    private void RefreshHover()
    {
        bool gamepadFocus = focused && GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.UsingGamepadPointer;
        if (selectIndicator != null && selectIndicator.activeSelf != gamepadFocus)
            selectIndicator.SetActive(gamepadFocus);
        bool active = pointerInside || gamepadFocus;
        if (hovered == active) return;
        hovered = active;
        ApplyLineColor();
        if (hovered)
        {
            if (monster != null) monster.ShowSkillPreview(skill);
            if (tooltip != null && skill != null)
                tooltip.Show(skill, transform as RectTransform);
        }
        else
        {
            if (tooltip != null) tooltip.FadeFrom(transform as RectTransform);
            if (monster != null) monster.HideAttackRangePreviewFromTimeline();
        }
    }
    private void Update()
    {
        if (focused) RefreshHover();
        if (!baseCaptured)
            return;
        Vector3 target = hovered ? normalScale * hoverScale : normalScale;
        transform.localScale = scaleLerpSpeed <= 0f
            ? target
            : Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-scaleLerpSpeed * Time.unscaledDeltaTime));
    }

    private void OnDisable()
    {
        pointerInside = focused = false;
        RefreshHover();
        if (baseCaptured)
            transform.localScale = normalScale;
        ApplyLineColor();
        if (tooltip != null)
            tooltip.HideFrom(transform as RectTransform);
    }

    private void ApplyLineColor()
    {
        if (!changeLineColorOnHover || lineImage == null || !baseCaptured)
            return;
        lineImage.color = hovered ? hoverLineColor : normalLineColor;
    }

    private void CaptureBase()
    {
        if (baseCaptured)
            return;
        normalScale = transform.localScale;
        if (lineImage != null)
            normalLineColor = lineImage.color;
        baseCaptured = true;
    }

    private void ResolveReferences()
    {
        if (iconImage == null)
        {
            // monsterSkillslot 프리팹처럼 Icon 자식이 있으면 그 이미지에 아이콘을 넣습니다.
            Transform iconChild = transform.Find("Icon");
            iconImage = iconChild != null ? iconChild.GetComponent<Image>() : GetComponent<Image>();
        }

        if (lineImage == null)
        {
            Transform lineChild = transform.Find("Line");
            if (lineChild != null)
                lineImage = lineChild.GetComponent<Image>();
        }
    }

    private static Sprite ResolveSkillIcon(MonsterSkillData skillData)
    {
        if (skillData == null)
            return null;
        DataManager dataManager = DataManager.Instance;
        if (dataManager == null || dataManager.MonsterSkillIconDatabase == null)
            return null;
        return dataManager.MonsterSkillIconDatabase.TryGetSkillIcon(skillData.SkillId, skillData.SkillIcon, out Sprite icon) ? icon : null;
    }
}
