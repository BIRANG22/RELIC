using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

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
        public VideoClip clip;
    }

    [SerializeField] private Tab[] tabs;
    [SerializeField] private Image[] dots;
    [SerializeField] private Button leftButton;
    [SerializeField] private Button rightButton;
    [SerializeField] private VideoPlayer player;
    [SerializeField] private RawImage screen;
    [SerializeField] private CanvasGroup description;
    [SerializeField, Min(0)] private float fadeSeconds = 0.12f;

    public int TabIndex { get; private set; }
    public int PageIndex { get; private set; }
    private int PageCount => Mathf.Min(tabs[TabIndex].pages.childCount, dots.Length);
    private Coroutine transition;
    private VideoClip activeClip;

    private void Awake()
    {
        foreach (Tab tab in tabs)
            tab.originalColors = tab.button.colors;

        player.renderMode = VideoRenderMode.APIOnly;
        player.audioOutputMode = VideoAudioOutputMode.None;
        player.isLooping = true;
    }

    private void OnEnable()
    {
        TabIndex = PageIndex = 0;
        RefreshTabColors();
        ApplySelection();
        description.alpha = 1;
        screen.color = Color.white;
    }

    private void OnDisable()
    {
        if (transition != null) StopCoroutine(transition);
        transition = null;
        player.Stop();
        activeClip = null;
        screen.texture = null;
        screen.enabled = false;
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
        PageIndex = (PageIndex + count + direction) % count;
        Refresh();
    }

    private void Refresh()
    {
        if (transition != null) StopCoroutine(transition);
        transition = StartCoroutine(Transition());
    }

    private IEnumerator Transition()
    {
        bool changeVideo = activeClip != tabs[TabIndex].clip;
        yield return Fade(0, changeVideo);
        ApplySelection();
        yield return Fade(1, true);
        transition = null;
    }

    private IEnumerator Fade(float target, bool includeVideo)
    {
        float start = description.alpha;
        Color color = screen.color;
        float videoStart = color.a;
        for (float elapsed = 0; ; elapsed += Time.unscaledDeltaTime)
        {
            float t = fadeSeconds > 0 ? Mathf.SmoothStep(0, 1, elapsed / fadeSeconds) : 1;
            description.alpha = Mathf.Lerp(start, target, t);
            if (includeVideo)
            {
                color.a = Mathf.Lerp(videoStart, target, t);
                screen.color = color;
            }
            if (t >= 1) yield break;
            yield return null;
        }
    }

    private void ApplySelection()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            Transform root = tabs[i].pages;
            if (i == TabIndex)
                for (int j = 0; j < root.childCount; j++)
                    root.GetChild(j).gameObject.SetActive(j == PageIndex);
            root.gameObject.SetActive(i == TabIndex);
        }

        VideoClip clip = tabs[TabIndex].clip;
        if (activeClip != clip)
        {
            player.Stop();
            activeClip = clip;
            player.clip = clip;
            screen.texture = null;
            screen.enabled = false;
            if (clip != null) player.Play();
        }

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

    private void LateUpdate()
    {
        if (!player.isPrepared || player.texture == null) return;
        if (screen.texture != player.texture) screen.texture = player.texture;
        screen.enabled = true;
    }
}
