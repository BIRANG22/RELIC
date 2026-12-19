using Relic.Gameplay.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// HUD 몬스터 탭의 스킬 아이콘 한 칸입니다. (monsterSkillslot 프리팹 루트)
// - 마우스를 올리면 BattleHudMonsterSkillTooltip에 이 스킬을 띄웁니다.
// - 호버 시 살짝 커지고 라인 색이 바뀝니다.
// 캐릭터용 BattleCharacterSkillHoverUI는 꺼질 때/호버가 끝날 때 공용 범위 표시를 지우므로
// 몬스터 슬롯에서는 쓰지 않고, 필요한 호버 연출만 여기서 처리합니다. (전장 범위 표시는 건드리지 않음)
[DisallowMultipleComponent]
public class BattleHudMonsterSkillIcon : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private Image iconImage;

    [Header("Hover")]
    [Tooltip("비워 두면 자식 Line 이미지를 찾습니다.")]
    [SerializeField] private Image lineImage;
    [SerializeField] private bool changeLineColorOnHover = true;
    [SerializeField] private Color hoverLineColor = new Color32(0x44, 0x68, 0x9F, 0xFF);
    [SerializeField, Min(1f)] private float hoverScale = 1.05f;
    [SerializeField, Min(0f)] private float scaleLerpSpeed = 14f;

    private MonsterSkillData skill;
    private BattleHudMonsterSkillTooltip tooltip;
    private bool hovered;
    private bool baseCaptured;
    private Vector3 normalScale = Vector3.one;
    private Color normalLineColor = Color.white;

    public MonsterSkillData Skill => skill;

    private void Awake()
    {
        ResolveReferences();
        CaptureBase();
    }

    public void Bind(MonsterSkillData skillData, BattleHudMonsterSkillTooltip skillTooltip)
    {
        ResolveReferences();
        CaptureBase();

        skill = skillData;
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

        if (tooltip != null && tooltip.Source == transform as RectTransform)
            tooltip.Show(skill, transform as RectTransform);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        ApplyLineColor();
        if (tooltip != null && skill != null)
            tooltip.Show(skill, transform as RectTransform);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        ApplyLineColor();
    }

    private void Update()
    {
        if (!baseCaptured)
            return;
        Vector3 target = hovered ? normalScale * hoverScale : normalScale;
        transform.localScale = scaleLerpSpeed <= 0f
            ? target
            : Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-scaleLerpSpeed * Time.unscaledDeltaTime));
    }

    private void OnDisable()
    {
        hovered = false;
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
