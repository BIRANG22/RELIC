using System.Collections;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public sealed class GuidePanelUI : MonoBehaviour
{
    [System.Serializable]
    private class Tab
    {
        public string title;
        public Button button;
        [System.NonSerialized] public ColorBlock originalColors;
        [Tooltip("직계 자식 하나가 한 페이지입니다. 순서대로 최대 4개까지 표시합니다.")]
        public Transform pages;
        [System.NonSerialized] public readonly System.Collections.Generic.List<GuidePageData> rows = new();
    }

    [System.Serializable]
    private sealed class InlineIcon
    {
        public TMP_Text label;
        public Image image;
        public string[] terms;

        // Reserve a single non-breaking glyph so TMP handles wrapping and auto-sizing.
        private const string Prefix = "<mspace=1.15em><color=#00000000>";
        private const string Marker = Prefix + "0</color></mspace>";

        public string Substitute(string text)
        {
            if (image == null) return text;
            image.enabled = false;
            if (image.sprite == null || terms == null) return text;
            foreach (string term in terms)
            {
                if (string.IsNullOrEmpty(term)) continue;
                int index = text.IndexOf(term, System.StringComparison.OrdinalIgnoreCase);
                if (index < 0) continue;
                image.enabled = true;
                return text.Remove(index, term.Length).Insert(index, Marker);
            }
            return text;
        }

        public void Place(TMP_TextInfo info)
        {
            if (image == null || !image.enabled) return;
            int start = label.text.IndexOf(Marker, System.StringComparison.Ordinal);
            if (start < 0) return;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo glyph = info.characterInfo[i];
                if (glyph.index != start + Prefix.Length) continue;
                RectTransform rect = image.rectTransform;
                rect.localPosition = (glyph.bottomLeft + glyph.topRight) * 0.5f;
                rect.localScale = Vector3.one * (glyph.pointSize / label.fontSizeMax);
                return;
            }
        }
    }

    [SerializeField] private InlineIcon[] inlineIcons = System.Array.Empty<InlineIcon>();

    [SerializeField] private Tab[] tabs;
    [SerializeField] private Image[] dots;
    [SerializeField] private Button leftButton;
    [SerializeField] private Button rightButton;
    [SerializeField] private TMP_Text previousPageHint;
    [SerializeField] private TMP_Text nextPageHint;
    internal TMP_Text PreviousPageHint => previousPageHint;
    internal TMP_Text NextPageHint => nextPageHint;
    internal bool HasMultiplePages => PageCount > 1;
    [SerializeField] private CanvasGroup description;
    [SerializeField, Min(0)] private float fadeSeconds = 0.12f;

    public int TabIndex { get; private set; }
    public int PageIndex { get; private set; }
    private bool hasGuideData;
    private int PageCount => Mathf.Min(hasGuideData ? tabs[TabIndex].rows.Count : tabs[TabIndex].pages.childCount, dots.Length);
    private Coroutine transition;

    private void Awake()
    {
        foreach (Tab tab in tabs)
            tab.originalColors = tab.button.colors;
    }

    private void OnEnable()
    {
        foreach (InlineIcon icon in inlineIcons)
            if (icon.label != null) icon.label.OnPreRenderText += icon.Place;
        BindPages();
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady += RefreshPageText;
        TabIndex = PageIndex = 0;
        RefreshTabColors();
        ApplySelection();
        description.alpha = 1;
    }

    private void BindPages()
    {
        var pages = DataManager.Instance?.GuidePages;
        hasGuideData = pages != null && pages.Count > 0;
        if (!hasGuideData) return;

        foreach (Tab tab in tabs)
        {
            tab.rows.Clear();
            foreach (GuidePageData row in pages)
            {
                if (!string.Equals(tab.title, row.Tab, System.StringComparison.OrdinalIgnoreCase)) continue;
                tab.rows.Add(row);
                // New pages reuse the layout, but must not inherit the first page's video.
                while (tab.pages.childCount < row.Page)
                {
                    Transform copy = Instantiate(tab.pages.GetChild(0), tab.pages, false);
                    copy.name = $"Page{tab.pages.childCount:00}";
                    copy.gameObject.SetActive(false);
                    copy.GetComponent<GuidePageVideo>()?.ClearClip();
                }
            }
        }
    }

    // Guide descriptions only. Preserve authored TMP colors and skip tag attributes.
    private static readonly Regex GuideTokens = new Regex(
        @"<noparse>.*?</noparse>|<color=[^>]*>.*?</color>|<#[0-9a-f]{6,8}>.*?</color>|<[^>]+>|" +
        @"(?<number>[0-9]+(?:[.,][0-9]+)?|[Ⅰ-Ⅴ])|" +
        @"(?<mutant>변이체|变异体|變異體|変異体|\b(?:mutants?|mutantes?)\b)|" +
        @"(?<mercenary>용병|佣兵|傭兵|\b(?:mercenary|mercenaries|mercenarios?)\b)|" +
        @"(?<term>타임라인|슬롯|마나|이동(?=을 누른)|그리드|전환|" +
        @"최단 경로|드래그|이동 경로|실행 순서|행동 순서|취소|변경|턴 종료|" +
        @"선행 기억|기억|카르마|패시브|강화 및 약화 효과|강화 효과|약화 효과|상태 효과|발동 조건|소멸 시점|" +
        @"时间轴|時間軸|行动槽|行動槽|法力|" +
        @"移动(?=”)|移動(?=」)|格子|转向|轉向|最短路线|最短路線|拖动|拖曳|移动路线|移動路線|路线|路線|" +
        @"执行顺序|執行順序|行动顺序|行動順序|取消|更改|變更|结束回合|結束回合|" +
        @"先行记忆|先行記憶|记忆|記憶|业力|業力|被动效果|被動效果|" +
        @"强化|強化|弱化|状态效果|狀態效果|触发条件|觸發條件|消失时机|消失時機|" +
        @"タイムライン|スロット|マナ|マス|方向転換|" +
        @"最短経路|ドラッグ|移動経路|経路|実行順|行動順|取り消し|変更|" +
        @"ターン終了|ターンを終了|カルマ|パッシブ|弱体|状態効果|発動条件|解除のタイミング|" +
        @"\b(?:timeline|" +
        @"slots?|cells?|mana|move|tiles?|flip|" +
        @"shortest path|drag|paths?|action order|cancel|change|end turn|turn end|" +
        @"fast memories|memor(?:y|ies)|karma|passives?|buffs?|debuffs?|status effects?|trigger conditions|expiration timing|" +
        @"línea temporal|espacios?|casillas?|" +
        @"maná|mover|cambiar de dirección|trayecto más corto|arrastra|rutas?|" +
        @"orden de las acciones|cancelar|cambiar|terminar el turno|terminar turno|" +
        @"recuerdos?|veloz|pasivas|mejoras|debilitaciones|efectos de estado|condiciones de activación|duración)\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);

    private static string HighlightGuideText(string text)
    {
        return GuideTokens.Replace(text, match =>
        {
            if (match.Groups["number"].Success) return $"<color=#FFC978>{match.Value}</color>";
            if (match.Groups["mutant"].Success) return $"<color=#E45A5A>{match.Value}</color>";
            if (match.Groups["mercenary"].Success) return $"<color=#528BDB>{match.Value}</color>";
            if (match.Groups["term"].Success) return $"<color=#FFFFFF>{match.Value}</color>";
            return match.Value;
        });
    }


    private void RefreshPageText(Locale locale)
    {
        if (!hasGuideData || PageIndex >= PageCount) return;
        Tab tab = tabs[TabIndex];
        GuidePageData row = tab.rows[PageIndex];
        Transform page = tab.pages.GetChild(row.Page - 1);
        TMP_Text number = page.Find("PageNumber")?.GetComponent<TMP_Text>();
        if (number != null) number.text = (PageIndex + 1).ToString("D2");
        SetText("Title", "title", row.Title);
        SetText("Detail01", "detail1", row.Detail1);
        SetText("Detail02", "detail2", row.Detail2);
        SetText("Detail03", "detail3", row.Detail3);

        void SetText(string child, string field, string source)
        {
            TMP_Text label = page.Find(child)?.GetComponent<TMP_Text>();
            if (label == null) return;
            LocalizedTMPText.ProtectDynamicOwnership(label);
            string value = source ?? string.Empty;
            if (value.Length > 0 && locale != null && !locale.Identifier.Code.StartsWith("ko", System.StringComparison.OrdinalIgnoreCase))
                value = GameLocalization.GetForLocale(GuidePageData.Key(row.Tab, row.Page, field), value, locale);
            if (field != "title" && !string.IsNullOrWhiteSpace(value))
            {
                foreach (InlineIcon icon in inlineIcons)
                    if (icon.label == label) value = icon.Substitute(value);
                value = HighlightGuideText(value);
                value = "•<indent=1em>" + value + "</indent>";
            }
            LocaleTMPFontGuard.PrepareLocalized(label, locale, value);
            label.text = value;
            if (field == "detail3")
                label.gameObject.SetActive(!string.IsNullOrWhiteSpace(value));
        }
    }

    private void OnDisable()
    {
        foreach (InlineIcon icon in inlineIcons)
            if (icon.label != null) icon.label.OnPreRenderText -= icon.Place;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= RefreshPageText;
        if (transition != null) StopCoroutine(transition);
        transition = null;
    }

    public void SelectTab(int index)
    {
        if (index < 0 || index >= tabs.Length) return;
        TabIndex = index;
        RefreshTabColors();
        PageIndex = 0;
        Refresh();
    }

    private void RefreshTabColors()
    {
        // Keep the current tab highlighted when focus moves to a page arrow.
        for (int i = 0; i < tabs.Length; i++)
        {
            Tab tab = tabs[i];
            ColorBlock colors = tab.originalColors;
            if (i == TabIndex)
                colors.normalColor = colors.highlightedColor = colors.pressedColor = colors.selectedColor;
            else
                colors.selectedColor = colors.normalColor;

            tab.button.colors = colors;
            if (tab.button.targetGraphic != null)
                tab.button.targetGraphic.CrossFadeColor(colors.normalColor * colors.colorMultiplier, 0f, true, true);
        }
    }

    public void ShowPreviousTab() => SelectTab((TabIndex + tabs.Length - 1) % tabs.Length);
    public void ShowNextTab() => SelectTab((TabIndex + 1) % tabs.Length);
    public void ShowPreviousPage() => MovePage(-1);
    public void ShowNextPage() => MovePage(1);
    public void Close() => gameObject.SetActive(false);

    private void MovePage(int direction)
    {
        int count = PageCount;
        if (count < 2) return;
        PageIndex = StepPage(PageIndex, count, direction);
        Refresh();
    }

    internal static int StepPage(int index, int count, int direction) =>
        count < 2 ? 0 : (index + count + direction) % count;

    private void Refresh()
    {
        if (transition != null) StopCoroutine(transition);
        transition = StartCoroutine(Transition());
    }

    private IEnumerator Transition()
    {
        yield return Fade(0);
        ApplySelection();
        yield return Fade(1);
        transition = null;
    }

    private IEnumerator Fade(float target)
    {
        float start = description.alpha;
        for (float elapsed = 0; ; elapsed += Time.unscaledDeltaTime)
        {
            float t = fadeSeconds > 0 ? Mathf.SmoothStep(0, 1, elapsed / fadeSeconds) : 1;
            description.alpha = Mathf.Lerp(start, target, t);
            if (t >= 1) yield break;
            yield return null;
        }
    }

    private void ApplySelection()
    {
        int selected = !hasGuideData ? PageIndex : PageCount > 0 ? tabs[TabIndex].rows[PageIndex].Page - 1 : -1;
        RefreshPageText(LocalizationSettings.SelectedLocale);
        for (int i = 0; i < tabs.Length; i++)
        {
            Transform root = tabs[i].pages;
            if (i == TabIndex)
                for (int j = 0; j < root.childCount; j++)
                    root.GetChild(j).gameObject.SetActive(j == selected);
            root.gameObject.SetActive(i == TabIndex);
        }

        if (selected >= 0)
            tabs[TabIndex].pages.GetChild(selected).GetComponent<GuidePageVideo>()?.Play();

        int count = PageCount;
        leftButton.gameObject.SetActive(count > 1);
        rightButton.gameObject.SetActive(count > 1);
        for (int i = 0; i < dots.Length; i++)
        {
            Image dot = dots[i];
            dot.gameObject.SetActive(i < count);
            Color color = dot.color;
            color.a = i == PageIndex ? 1f : 50f / 255f;
            dot.color = color;
        }
    }
}
