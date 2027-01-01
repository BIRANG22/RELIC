using System;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

[Serializable]
public sealed class LoadingIndicatorSettings
{
    public Texture2D image; // Spins like a coin. Without it, a plain ring is drawn.
    [Min(8)] public float diameter = 64f;
    [Min(1)] public float fontSize = 36f;
    public Vector2 bottomRightMargin = new Vector2(48f, 48f);
    public Color track = new Color32(51, 51, 51, 255);
    public Color arc = Color.white;
    [Range(0.01f, 1f)] public float arcFraction = 0.1f;
    [Min(0.01f)] public float secondsPerTurn = 1f;
    [Min(0)] public float fadeSeconds = 0.15f;
}

public sealed class SceneLoadingIndicator : MonoBehaviour
{
    private const string LabelKey = "ui.loading";
    private const string Dots = "...";

    private static SceneLoadingIndicator instance;
    private LoadingIndicatorSettings settings;
    private RawImage ring;
    private TextMeshProUGUI label;
    private float labelWidth; // At font size 1, with every dot.
    private Texture2D texture;
    private CanvasGroup startupCover;
    private Image logoImage;
    private int startupFrame;
    private float logoFadeInElapsed;
    private float revealElapsed;
    private int releaseFrame;
    private int requests;
    private float opacity;
    private float angle;

    // Bootstrap and the first scene load overlap. Each caller releases only its own request.
    private sealed class Request : IDisposable
    {
        private SceneLoadingIndicator owner;
        public Request(SceneLoadingIndicator indicator) => owner = indicator;
        public void Dispose()
        {
            if (owner != null && --owner.requests == 0 && owner.startupCover != null)
                owner.releaseFrame = Time.frameCount;
            owner = null;
        }
    }

    internal static IDisposable Show(LoadingIndicatorSettings options = null, Sprite startupLogo = null)
    {
        if (instance == null)
        {
            var root = new GameObject("Scene Loading Indicator", typeof(RectTransform),
                typeof(Canvas), typeof(ResolutionCanvasFitOptOut));
            DontDestroyOnLoad(root);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32761; // Above the transition canvas (maximum 32760).
            instance = root.AddComponent<SceneLoadingIndicator>();
            instance.Build(options ?? new LoadingIndicatorSettings());
        }

        if (options != null)
        {
            instance.settings = options;
            instance.ApplyTexture();
        }
        // Keep Bootstrap settings but suppress the overlapping first scene load in Play Mode.
        if (Application.isEditor && instance.requests == 0)
            instance.ring.gameObject.SetActive(options == null);
        if (!Application.isEditor && startupLogo != null && instance.startupCover == null)
            instance.ShowStartupLogo(startupLogo);

        // Give the first rendered frame a visible arc even before the first Update.
        if (instance.opacity == 0f)
            instance.opacity = instance.settings.fadeSeconds <= 0f ? 1f : Mathf.Clamp01(1f / (60f * instance.settings.fadeSeconds));
        instance.requests++;
        instance.gameObject.SetActive(true);
        if (instance.startupCover == null)
        {
            instance.RefreshLabel(options == null);
            instance.Draw();
        }
        return new Request(instance);
    }

    private void Build(LoadingIndicatorSettings options)
    {
        settings = options;
        var child = new GameObject("Ring", typeof(RectTransform), typeof(RawImage));
        child.transform.SetParent(transform, false);
        ring = child.GetComponent<RawImage>();
        ring.raycastTarget = false;
        ring.rectTransform.anchorMin = ring.rectTransform.anchorMax = Vector2.right;
        ApplyTexture();
    }

    private void ApplyTexture()
    {
        if (settings.image == null && texture == null) texture = MakeRing(settings);
        ring.texture = settings.image != null ? settings.image : texture;
    }

    // Bootstrap shows the indicator before the language is ready, so only scene loads show the label.
    private void RefreshLabel(bool isSceneLoad)
    {
        bool visible = isSceneLoad && ring.gameObject.activeSelf &&
            LocalizationSettings.InitializationOperation.IsDone;
        if (label != null) label.gameObject.SetActive(visible);
        if (!visible) return;

        if (label == null)
        {
            var child = new GameObject("Label", typeof(RectTransform));
            child.transform.SetParent(transform, false);
            // This script sets the text and the font itself.
            child.AddComponent<LocalizationAutoBindingIgnore>().PresenterControlsFont = true;
            label = child.AddComponent<TextMeshProUGUI>();
            LocalizedTMPText.ProtectDynamicOwnership(label);
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = Vector2.right;
            label.rectTransform.pivot = new Vector2(1f, 0.5f);
        }

        var locale = LocalizationSettings.SelectedLocale;
        var fonts = LocaleFontDatabaseProvider.LoadDefault();
        if (locale != null && fonts != null && fonts.TryResolve(locale.Identifier.Code,
                LocaleFontDatabase.BodyRoleId, out TMP_FontAsset font) && font != null)
            label.font = font;
        label.fontSize = settings.fontSize;
        label.text = GameLocalization.Get(LabelKey);
        labelWidth = label.GetPreferredValues(label.text).x / settings.fontSize;
    }

    // Bake the rounded arc and its track once. Only the transform rotates during loading.
    private static Texture2D MakeRing(LoadingIndicatorSettings options)
    {
        const int size = 128;
        const float radius = 56f;
        const float halfWidth = 6.5f;
        float halfAngle = Mathf.Max(0f, options.arcFraction * Mathf.PI - halfWidth / radius);
        var end = new Vector2(Mathf.Cos(halfAngle), Mathf.Sin(halfAngle)) * radius;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            var point = new Vector2(x + 0.5f - size / 2f, Mathf.Abs(y + 0.5f - size / 2f));
            float distance = Mathf.Abs(point.magnitude - radius);
            float arcDistance = Mathf.Atan2(point.y, point.x) <= halfAngle
                ? distance : (point - end).magnitude;
            Color color = Color.Lerp(options.track, options.arc, halfWidth + 0.5f - arcDistance);
            color.a *= Mathf.Clamp01(halfWidth + 0.5f - distance);
            pixels[y * size + x] = color;
        }
        var result = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = "Loading Ring", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
        };
        result.SetPixels32(pixels);
        result.Apply(true, true);
        return result;
    }

    private void ShowStartupLogo(Sprite sprite)
    {
        ring.gameObject.SetActive(false);
        var background = CreateFullScreenImage("Startup Cover", transform);
        background.color = Color.black;
        startupCover = background.gameObject.AddComponent<CanvasGroup>();
        logoImage = CreateFullScreenImage("Team Anchor", background.transform);
        logoImage.sprite = sprite;
        logoImage.preserveAspect = true;
        logoImage.rectTransform.localScale = Vector3.one * 0.32f;
        logoImage.canvasRenderer.SetAlpha(0f);
        startupFrame = Time.frameCount;
        logoFadeInElapsed = 0f;
        revealElapsed = 0f;
        opacity = 1f;
    }

    private static Image CreateFullScreenImage(string name, Transform parent)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        RectTransform rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        image.raycastTarget = false;
        return image;
    }

    private void Update()
    {
        if (startupCover != null)
        {
            // Render a black first frame. Do not let a fast load or a slow frame skip the fade-in.
            if (Time.frameCount == startupFrame) return;
            const float fadeInDuration = 0.75f;
            float step = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (logoFadeInElapsed < fadeInDuration)
            {
                logoFadeInElapsed += step;
                logoImage.canvasRenderer.SetAlpha(Mathf.SmoothStep(0f, 1f, logoFadeInElapsed / fadeInDuration));
                return;
            }

            // Let the title render behind the cover before revealing it.
            if (requests > 0 || Time.frameCount <= releaseFrame + 1) return;
            const float logoFade = 0.75f;
            const float titleFade = 0.45f;
            revealElapsed += step;
            // Keep black fully opaque until the logo is gone, then reveal the ready title.
            logoImage.canvasRenderer.SetAlpha(Mathf.SmoothStep(1f, 0f, revealElapsed / logoFade));
            startupCover.alpha = Mathf.SmoothStep(1f, 0f, (revealElapsed - logoFade) / titleFade);
            if (revealElapsed >= logoFade + titleFade)
            {
                opacity = 0f;
                logoImage = null;
                Destroy(startupCover.gameObject);
                startupCover = null;
                gameObject.SetActive(false);
                ring.gameObject.SetActive(true);
            }
            return;
        }

        float dt = Time.unscaledDeltaTime;
        angle = Mathf.Repeat(angle + 360f * dt / Mathf.Max(0.01f, settings.secondsPerTurn), 360f);
        opacity = Mathf.MoveTowards(opacity, requests > 0 ? 1f : 0f,
            settings.fadeSeconds > 0f ? dt / settings.fadeSeconds : 1f);
        if (requests == 0 && opacity <= 0f)
        {
            gameObject.SetActive(false);
            return;
        }
        Draw();
    }

    private void Draw()
    {
        var resolution = ResolutionManager.CurrentResolution;
        Rect viewport = ResolutionManager.CalculateLetterboxRect(Screen.width, Screen.height,
            resolution.Width, resolution.Height);
        float scale = Mathf.Min(Screen.width * viewport.width / 1920f, Screen.height * viewport.height / 1080f);
        Vector2 inset = (settings.bottomRightMargin + Vector2.one * (settings.diameter / 2f)) * scale;
        RectTransform rect = ring.rectTransform;
        rect.sizeDelta = Vector2.one * (settings.diameter * scale);
        rect.anchoredPosition = new Vector2((viewport.xMax - 1f) * Screen.width - inset.x,
            viewport.yMin * Screen.height + inset.y);
        rect.localRotation = settings.image != null
            ? Quaternion.Euler(0f, angle, 0f) : Quaternion.Euler(0f, 0f, -angle);
        ring.canvasRenderer.SetAlpha(opacity);

        if (label == null || !label.gameObject.activeSelf) return;
        label.fontSize = settings.fontSize * scale;
        label.rectTransform.sizeDelta = new Vector2(labelWidth, 1.5f) * label.fontSize;
        label.rectTransform.anchoredPosition = rect.anchoredPosition + Vector2.left * (rect.sizeDelta.x / 2f);
        label.alpha = opacity;
        // One to three dots per turn. Hidden dots keep their space, so the text stays still.
        int hidden = label.text.EndsWith(Dots) ? 2 - Mathf.Min(2, (int)(angle / 120f)) : 0;
        label.maxVisibleCharacters = label.text.Length - hidden;
    }

    private void OnDestroy()
    {
        if (texture != null) Destroy(texture);
        if (instance == this) instance = null;
    }
}
