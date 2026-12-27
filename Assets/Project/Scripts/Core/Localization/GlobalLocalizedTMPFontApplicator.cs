using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;

/// <summary>
/// Applies the shared locale font database to every TMP text. Explicit
/// LocalizedTMPFont components keep ownership of their configured role.
/// </summary>
public static class GlobalLocalizedTMPFontApplicator
{
    private static readonly HashSet<int> ProcessingTextIds = new();
    private static readonly HashSet<TMP_Text> PendingTexts = new();
    private static readonly List<TMP_Text> PendingBatch = new();
    private static readonly List<TMP_Text> FirstMeshBatch = new();
    private sealed class TrackedText
    {
        public TMP_Text Text;
        public int Id;
        public string Content;
        public TMP_FontAsset Font;
        public Material Material;

        public bool HasChanged => Text.text != Content || Text.font != Font ||
                                  Text.fontSharedMaterial != Material;

        public void Capture()
        {
            Content = Text.text;
            Font = Text.font;
            Material = Text.fontSharedMaterial;
        }
    }

    private static readonly Dictionary<int, TrackedText> TrackedById = new();
    private static readonly List<TrackedText> TrackedTexts = new();
    private static LocaleFontDatabase defaultDatabase;
    private static readonly Dictionary<int, string> SourceRoleByTextId = new();
    private static readonly Dictionary<int, TMP_FontAsset> OriginalFonts = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Unsubscribe();
        ProcessingTextIds.Clear();
        PendingTexts.Clear();
        PendingBatch.Clear();
        FirstMeshBatch.Clear();
        TrackedById.Clear();
        TrackedTexts.Clear();
        defaultDatabase = null;
        SourceRoleByTextId.Clear();
        OriginalFonts.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        Unsubscribe();
        SceneManager.sceneLoaded += OnSceneLoaded;
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
        Canvas.preWillRenderCanvases += OnCanvasPreRender;
        // Register after the UI layout/graphics pass, even when the first scene has no UI yet.
        _ = UnityEngine.UI.CanvasUpdateRegistry.instance;
        Canvas.willRenderCanvases += FitNewMeshes;

        RefreshAll(LocalizationSettings.SelectedLocale);
    }

    public static bool ShouldProcessRuntimeCallback(bool isPlaying) => isPlaying;

    internal static void PrepareAutoSize(TMP_Text text, string value)
    {
        if (Application.isPlaying && text is TextMeshProUGUI && !text.enableAutoSizing &&
            text.fontSize > 0f && !string.IsNullOrWhiteSpace(value) &&
            !IsFixedNonLocalizedLabel(value) && !text.GetComponentInParent<TMP_InputField>(true))
        {
            // Capture the authored size once. TMP retries the maximum when the text or bounds change.
            float maximum = text.fontSize;
            text.fontSizeMax = maximum;
            text.fontSizeMin = Mathf.Min(maximum, Mathf.Max(9f, maximum * 0.5f));
            text.enableAutoSizing = true;
        }
    }

    public static bool ApplyToText(TMP_Text text, LocaleFontDatabase database, Locale locale)
    {
        if (text == null || locale == null || LocaleTMPFontGuard.IsFixedTimelineTurnFont(text))
            return false;

        if (text.TryGetComponent<LocalizationAutoBindingIgnore>(out var binding) && binding.PresenterControlsFont)
            return false;

        // A language selector shows multiple languages at once. Let its
        // DirectTemplateDropdown assign a font per option; never overwrite it
        // with the selected locale's global font.
        DirectTemplateDropdown selector = text.GetComponentInParent<DirectTemplateDropdown>(true);
        if (selector != null && selector.OwnsFont(text))
            return false;

        if (IsBlurReplica(text.transform))
            return false;

        PrepareAutoSize(text, text.text);

        int textId = text.GetInstanceID();
        if (!TrackedById.ContainsKey(textId))
        {
            var tracked = new TrackedText { Text = text, Id = textId };
            TrackedById.Add(textId, tracked);
            TrackedTexts.Add(tracked);
        }
        if (!OriginalFonts.ContainsKey(textId))
            OriginalFonts[textId] = text.font;

        LocalizedTMPFont explicitOwner = text.GetComponent<LocalizedTMPFont>();
        if (explicitOwner != null)
        {
            explicitOwner.RefreshForLocale(locale);
            return true;
        }

        if (!SourceRoleByTextId.TryGetValue(textId, out string sourceRoleId))
        {
            sourceRoleId = LocaleFontDatabase.BodyRoleId;

            TMP_FontAsset sourceFont = OriginalFonts.TryGetValue(textId, out TMP_FontAsset original)
                ? original
                : text.font;
            if (database != null &&
                database.TryGetRoleIdForSourceFont(sourceFont, out string sourceRole, out bool preserveSourceFont))
            {
                if (!string.IsNullOrEmpty(sourceRole))
                    sourceRoleId = sourceRole;
                if (preserveSourceFont)
                    return true;
            }
            SourceRoleByTextId[textId] = sourceRoleId;
        }

        string roleId = IsFixedNonLocalizedLabel(text.text)
            ? LocaleFontDatabase.NumberRoleId
            : sourceRoleId;

        if (database == null ||
            !database.TryResolve(locale.Identifier.Code, roleId, out TMP_FontAsset font) ||
            font == null)
        {
            return false;
        }

        LocaleTMPFontGuard.ApplyResolvedFont(text, font);

        return true;
    }

    public static void RefreshAll(Locale locale)
    {
        if (locale == null)
            return;

        LocaleFontDatabase database = GetDefaultDatabase();
        TMP_Text[] texts = Object.FindObjectsByType<TMP_Text>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        RemoveDestroyedTexts();
        for (int i = 0; i < texts.Length; i++)
        {
            ApplySafely(texts[i], database, locale);
        }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (ShouldProcessRuntimeCallback(Application.isPlaying) && scene.IsValid())
            RefreshAll(LocalizationSettings.SelectedLocale);
    }

    private static void OnLocaleChanged(Locale locale)
    {
        if (ShouldProcessRuntimeCallback(Application.isPlaying) &&
            locale == LocalizationSettings.SelectedLocale)
            RefreshAll(locale);
    }

    private static void OnTextChanged(Object changedObject)
    {
        if (changedObject is not TMP_Text text ||
            !ShouldProcessRuntimeCallback(Application.isPlaying))
            return;

        PendingTexts.Add(text);
    }

    // Unity renders TMP UI through Canvas events. Apply the locale font before
    // TMP generates its mesh, including texts changed on an existing object.
    private static void OnCanvasPreRender()
    {
        if (!Application.isPlaying || UnityEngine.UI.CanvasUpdateRegistry.IsRebuildingGraphics())
            return;

        PendingBatch.Clear();
        PendingBatch.AddRange(PendingTexts);
        PendingTexts.Clear();
        foreach (TMP_Text text in PendingBatch)
            if (text != null)
                ApplySafely(text, GetDefaultDatabase(), LocalizationSettings.SelectedLocale);
        PendingBatch.Clear();
        RefreshExistingTexts();
    }

    // Direct TMP writes on runtime clones may first be reported during the graphics pass.
    // Snapshot candidates because ForceMeshUpdate raises another text-changed event.
    private static void FitNewMeshes()
    {
        if (!Application.isPlaying || PendingTexts.Count == 0 || FirstMeshBatch.Count != 0 ||
            UnityEngine.UI.CanvasUpdateRegistry.IsRebuildingGraphics() ||
            UnityEngine.UI.CanvasUpdateRegistry.IsRebuildingLayout())
            return;

        foreach (TMP_Text text in PendingTexts)
            if (text is TextMeshProUGUI && text != null && text.isActiveAndEnabled &&
                !text.enableAutoSizing && !string.IsNullOrWhiteSpace(text.text) &&
                !IsFixedNonLocalizedLabel(text.text))
                FirstMeshBatch.Add(text);

        try
        {
            foreach (TMP_Text text in FirstMeshBatch)
            {
                if (text == null || !text.isActiveAndEnabled || text.enableAutoSizing)
                    continue;
                ApplySafely(text, GetDefaultDatabase(), LocalizationSettings.SelectedLocale);
                if (text != null && text.enableAutoSizing && text.isActiveAndEnabled)
                    text.ForceMeshUpdate();
            }
        }
        finally
        {
            FirstMeshBatch.Clear();
        }
    }

    private static void RefreshExistingTexts()
    {
        if (!ShouldProcessRuntimeCallback(Application.isPlaying))
            return;

        RemoveDestroyedTexts();
        Locale locale = LocalizationSettings.SelectedLocale;
        LocaleFontDatabase database = GetDefaultDatabase();
        // No scene-wide discovery or temporary collections in the render path.
        // TMP events register new runtime labels; localized writers still prepare
        // their font explicitly before generating geometry.
        for (int i = 0; i < TrackedTexts.Count; i++)
        {
            TrackedText tracked = TrackedTexts[i];
            if (tracked.Text != null && tracked.Text.isActiveAndEnabled && tracked.HasChanged)
                ApplySafely(tracked.Text, database, locale);
        }
    }

    private static void RemoveDestroyedTexts()
    {
        for (int i = TrackedTexts.Count - 1; i >= 0; i--)
        {
            TrackedText tracked = TrackedTexts[i];
            if (tracked.Text != null)
                continue;

            TrackedById.Remove(tracked.Id);
            SourceRoleByTextId.Remove(tracked.Id);
            OriginalFonts.Remove(tracked.Id);
            TrackedTexts.RemoveAt(i);
        }
    }

    private static LocaleFontDatabase GetDefaultDatabase()
    {
        if (defaultDatabase == null)
            defaultDatabase = LocaleFontDatabaseProvider.LoadDefault();
        return defaultDatabase;
    }

    private static void Unsubscribe()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);
        Canvas.preWillRenderCanvases -= OnCanvasPreRender;
        Canvas.willRenderCanvases -= FitNewMeshes;
    }

    // Fixed numeric/shortcut labels are not translation targets. In particular,
    // rune unlock labels such as "LV.2" must never inherit a locale font.
    public static bool IsFixedNonLocalizedLabel(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        string trimmed = value.Trim();
        if (trimmed.StartsWith("LV.", System.StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("LV ", System.StringComparison.OrdinalIgnoreCase))
        {
            string digits = trimmed.Substring(3).Trim();
            if (digits.Length > 0)
            {
                bool allDigits = true;
                for (int i = 0; i < digits.Length; i++)
                    allDigits &= char.IsDigit(digits[i]);
                if (allDigits) return true;
            }
        }

        // Standalone values, percentages, fractions and common keyboard hints.
        bool numericOnly = true;
        bool containsDigit = false;
        for (int i = 0; i < trimmed.Length; i++)
        {
            char ch = trimmed[i];
            if (char.IsDigit(ch)) containsDigit = true;
            else if (!char.IsWhiteSpace(ch) && "./:%+-×".IndexOf(ch) < 0)
                numericOnly = false;
        }
        return numericOnly && containsDigit;
    }

    internal static bool IsBlurReplica(Transform transform)
    {
        for (Transform current = transform; current != null; current = current.parent)
        {
            if (current.name == "BlurReplicaRoot")
                return true;
        }

        return false;
    }

    private static void ApplySafely(TMP_Text text, LocaleFontDatabase database, Locale locale)
    {
        if (text == null)
            return;

        int instanceId = text.GetInstanceID();
        if (!ProcessingTextIds.Add(instanceId))
            return;

        try
        {
            ApplyToText(text, database, locale);
            if (text != null && TrackedById.TryGetValue(instanceId, out TrackedText tracked))
                tracked.Capture();
        }
        finally
        {
            ProcessingTextIds.Remove(instanceId);
        }
    }
}
