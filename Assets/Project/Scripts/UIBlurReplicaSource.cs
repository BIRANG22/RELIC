using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UIBlurReplicaSource
{
    private const string SettingUpperName = "Setting_upper";

    private readonly Transform sourceRoot;
    private readonly TMP_Text questLabel;
    private string laidOutQuestText;
    private TMP_FontAsset laidOutQuestFont;
    private readonly RectTransform replicaRoot;
    private readonly List<GraphicPair> graphics = new();
    private readonly List<TransformPair> transforms = new();
    private readonly List<MaskSync> masks = new();
    private bool originalRenderingHidden;
    private readonly List<HierarchyNode> hierarchyNodes = new();

    public UIBlurReplicaSource(Transform sourceRoot, RectTransform parent, Camera replicaCamera, int layer)
    {
        this.sourceRoot = sourceRoot;
        if (sourceRoot != null)
            questLabel = sourceRoot.GetComponentInChildren<LobbyQuestPanel>(true)?.QuestText;
        replicaRoot = CloneTransformTree(sourceRoot, parent, replicaCamera, layer, true);
        SyncNow();
        CaptureHierarchy(sourceRoot);
    }

    public GameObject GameObject => replicaRoot != null ? replicaRoot.gameObject : null;

    // Dynamic panel content may add/remove graphics after the replica was built.
    // Transform state and sprite changes are handled by SyncNow; structural changes need a rebuild.
    public bool NeedsRebuild => sourceRoot != null && HasHierarchyChanged();

    private void CaptureHierarchy(Transform root)
    {
        hierarchyNodes.Clear();
        CaptureHierarchyRecursive(root);
    }

    private void CaptureHierarchyRecursive(Transform root)
    {
        if (root == null || root.name == SettingUpperName)
            return;

        hierarchyNodes.Add(new HierarchyNode(root));
        for (int i = 0; i < root.childCount; i++)
            CaptureHierarchyRecursive(root.GetChild(i));
    }

    private bool HasHierarchyChanged()
    {
        for (int i = 0; i < hierarchyNodes.Count; i++)
        {
            if (hierarchyNodes[i].HasChanged())
                return true;
        }

        return false;
    }

    public void SetVisible(bool visible)
    {
        bool wasHidden = originalRenderingHidden;
        if (replicaRoot != null && replicaRoot.gameObject.activeSelf != visible)
            replicaRoot.gameObject.SetActive(visible);

        SetOriginalRenderingHidden(visible);
        if (wasHidden && !visible)
            RefreshSourceTextsAfterUnblur();
    }

    // Restores the current locale font and TMP glyph geometry after the
    // original CanvasRenderers have been hidden for the blur capture.
    private void RefreshSourceTextsAfterUnblur()
    {
        if (sourceRoot == null)
            return;

        var locale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
        var fontDatabase = LocaleFontDatabaseProvider.LoadDefault();
        TMP_Text[] texts = sourceRoot.GetComponentsInChildren<TMP_Text>(true);
        foreach (TMP_Text text in texts)
        {
            if (text == null)
                continue;

            // Only localized TMPs receive the normal locale-wide font change.
            GlobalLocalizedTMPFontApplicator.ApplyToText(text, fontDatabase, locale);
            // Some presenter-controlled texts (e.g. localized character names)
            // have no static localization key. Switch their font only if the
            // existing font cannot render a character actually being displayed.
            EnsureDisplayFontSupportsText(text, fontDatabase, locale);
            text.SetAllDirty();
            // Rebuilding every TMP mesh here used to report missing Japanese
            // glyphs from unrelated, fixed-font UI elements. Unity will rebuild
            // the dirty source when it next renders.
        }
    }

    private static void EnsureDisplayFontSupportsText(
        TMP_Text text, LocaleFontDatabase database,
        UnityEngine.Localization.Locale locale)
    {
        if (text == null || text.font == null || locale == null || database == null)
            return;

        string content = text.text;
        if (string.IsNullOrEmpty(content) || FontCoversDisplayedCharacters(text.font, content))
            return;

        string role = LocaleFontDatabase.BodyRoleId;
        if (database.TryGetRoleIdForSourceFont(text.font, out string detectedRole,
                out bool preserveSourceFont) && !string.IsNullOrEmpty(detectedRole))
            role = detectedRole;

        if (!database.TryResolve(locale.Identifier.Code, role, out TMP_FontAsset replacement) ||
            replacement == null ||
            !FontCoversDisplayedCharacters(replacement, content))
            return;

        LocaleTMPFontGuard.ApplyResolvedFont(text, replacement);
    }

    private static bool FontCoversDisplayedCharacters(TMP_FontAsset font, string content)
    {
        bool insideTag = false;
        for (int i = 0; i < content.Length; i++)
        {
            char c = content[i];
            if (c == '<') { insideTag = true; continue; }
            if (c == '>' && insideTag) { insideTag = false; continue; }
            if (insideTag || c <= 127 || char.IsWhiteSpace(c) ||
                char.IsHighSurrogate(c) || char.IsLowSurrogate(c))
                continue;
            if (!font.HasCharacter(c, false, true))
                return false;
        }
        return true;
    }

    public void SyncNow()
    {
        if (sourceRoot == null || replicaRoot == null)
            return;

        // The source HorizontalLayoutGroup sizes the label after LateUpdate.
        // Resolve it before copying the hierarchy, which has no layout components.
        if (questLabel != null && questLabel.isActiveAndEnabled &&
            (laidOutQuestText != questLabel.text || laidOutQuestFont != questLabel.font ||
             questLabel.rectTransform.rect.height <= 0f) && !CanvasUpdateRegistry.IsRebuildingLayout())
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)questLabel.transform.parent);
            laidOutQuestText = questLabel.text;
            laidOutQuestFont = questLabel.font;
        }

        for (int i = 0; i < transforms.Count; i++)
            transforms[i].Sync();

        for (int i = 0; i < graphics.Count; i++)
            graphics[i].Sync();

        for (int i = 0; i < masks.Count; i++)
            masks[i].Sync();
    }

    public void Destroy()
    {
        RestoreOriginalRendering();

        if (replicaRoot == null)
            return;

        if (Application.isPlaying)
            Object.Destroy(replicaRoot.gameObject);
        else
            Object.DestroyImmediate(replicaRoot.gameObject);
    }

    private RectTransform CloneTransformTree(Transform source, RectTransform parent, Camera replicaCamera, int layer, bool isRoot)
    {
        if (source == null || source.name == SettingUpperName)
            return null;

        GameObject replica = new($"{source.name}_BlurReplica", typeof(RectTransform), typeof(CanvasRenderer));
        replica.layer = layer;
        RectTransform replicaRect = replica.GetComponent<RectTransform>();
        replicaRect.SetParent(parent, false);

        RectTransform sourceRect = source as RectTransform;
        if (sourceRect != null)
            transforms.Add(new TransformPair(source, sourceRect, replicaRect, replicaCamera, isRoot));

        CloneSupportedGraphic(source, replica);
        CloneSupportedMasks(source, replica);

        for (int i = 0; i < source.childCount; i++)
            CloneTransformTree(source.GetChild(i), replicaRect, replicaCamera, layer, false);

        return replicaRect;
    }

    private void CloneSupportedGraphic(Transform source, GameObject replica)
    {
        Image sourceImage = source.GetComponent<Image>();
        if (sourceImage != null)
        {
            Image replicaImage = replica.AddComponent<Image>();
            replicaImage.raycastTarget = false;
            graphics.Add(new ImagePair(sourceImage, replicaImage));
            return;
        }

        RawImage sourceRawImage = source.GetComponent<RawImage>();
        if (sourceRawImage != null)
        {
            RawImage replicaRawImage = replica.AddComponent<RawImage>();
            replicaRawImage.raycastTarget = false;
            graphics.Add(new RawImagePair(sourceRawImage, replicaRawImage));
            return;
        }

        TMP_Text sourceText = source.GetComponent<TMP_Text>();
        if (sourceText != null)
        {
            TMP_Text replicaText = replica.AddComponent<TextMeshProUGUI>();
            replicaText.raycastTarget = false;
            graphics.Add(new TmpTextPair(sourceText, replicaText, sourceText == questLabel));
        }
    }

    private void CloneSupportedMasks(Transform source, GameObject replica)
    {
        Mask sourceMask = source.GetComponent<Mask>();
        if (sourceMask != null)
        {
            Mask replicaMask = replica.AddComponent<Mask>();
            masks.Add(new MaskComponentSync(sourceMask, replicaMask));
        }

        RectMask2D sourceRectMask = source.GetComponent<RectMask2D>();
        if (sourceRectMask != null)
        {
            RectMask2D replicaRectMask = replica.AddComponent<RectMask2D>();
            masks.Add(new RectMaskPair(sourceRectMask, replicaRectMask));
        }
    }

    private void SetOriginalRenderingHidden(bool hidden)
    {
        if (originalRenderingHidden == hidden)
            return;

        for (int i = 0; i < graphics.Count; i++)
            graphics[i].SetOriginalRenderingHidden(hidden);

        // Keep original Mask and RectMask2D enabled. Their clipping must remain
        // active even when the source graphics are hidden for blur rendering.
        // The replica has its own synchronized mask components.
        originalRenderingHidden = hidden;
    }

    private void RestoreOriginalRendering()
    {
        bool wasHidden = originalRenderingHidden;
        SetOriginalRenderingHidden(false);
        if (wasHidden)
            RefreshSourceTextsAfterUnblur();
    }

    private readonly struct TransformPair
    {
        private readonly Transform sourceTransform;
        private readonly RectTransform source;
        private readonly RectTransform replica;
        private readonly RectTransform replicaParent;
        private readonly Camera replicaCamera;
        private readonly bool isRoot;
        private readonly Vector3[] worldCorners;

        public TransformPair(Transform sourceTransform, RectTransform source, RectTransform replica, Camera replicaCamera, bool isRoot)
        {
            this.sourceTransform = sourceTransform;
            this.source = source;
            this.replica = replica;
            replicaParent = replica != null ? replica.parent as RectTransform : null;
            this.replicaCamera = replicaCamera;
            this.isRoot = isRoot;
            worldCorners = new Vector3[4];
        }

        public void Sync()
        {
            if (sourceTransform == null || source == null || replica == null || replicaParent == null)
                return;

            replica.gameObject.SetActive(sourceTransform.gameObject.activeInHierarchy);
            if (!isRoot)
            {
                SyncLocalLayout();
                return;
            }

            source.GetWorldCorners(worldCorners);

            Canvas sourceCanvas = source.GetComponentInParent<Canvas>();
            Camera sourceCamera = sourceCanvas == null || sourceCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : sourceCanvas.worldCamera;

            Vector2 min = new(float.MaxValue, float.MaxValue);
            Vector2 max = new(float.MinValue, float.MinValue);
            for (int i = 0; i < worldCorners.Length; i++)
            {
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(sourceCamera, worldCorners[i]);
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(replicaParent, screen, replicaCamera, out Vector2 local))
                    continue;

                min = Vector2.Min(min, local);
                max = Vector2.Max(max, local);
            }

            if (min.x == float.MaxValue || max.x == float.MinValue)
                return;

            replica.anchorMin = new Vector2(0.5f, 0.5f);
            replica.anchorMax = new Vector2(0.5f, 0.5f);
            replica.pivot = source.pivot;
            Vector2 size = max - min;
            replica.anchoredPosition = min + Vector2.Scale(size, source.pivot);
            replica.sizeDelta = size;
            replica.localRotation = source.localRotation;
            // The root bounds were already converted from the source canvas through
            // screen space into the replica canvas's local coordinates. Reapplying
            // the source root scale here would apply the resolution-dependent canvas
            // scale twice. Child transforms still preserve their authored local scale
            // through SyncLocalLayout().
            replica.localScale = Vector3.one;
        }

        private void SyncLocalLayout()
        {
            replica.anchorMin = source.anchorMin;
            replica.anchorMax = source.anchorMax;
            replica.pivot = source.pivot;
            replica.anchoredPosition = source.anchoredPosition;
            replica.sizeDelta = source.sizeDelta;
            replica.offsetMin = source.offsetMin;
            replica.offsetMax = source.offsetMax;
            replica.localRotation = source.localRotation;
            replica.localScale = source.localScale;
        }
    }

    private abstract class GraphicPair
    {
        protected readonly Graphic Source;
        protected readonly Graphic Replica;
        private readonly CanvasRenderer sourceRenderer;
        private readonly CanvasGroup[][] canvasGroupsByLevel;
        private bool sourceRendererHidden;

        protected GraphicPair(Graphic source, Graphic replica)
        {
            Source = source;
            Replica = replica;
            sourceRenderer = source != null ? source.canvasRenderer : null;
            canvasGroupsByLevel = CacheCanvasGroups(source != null ? source.transform : null);
        }

        public virtual void Sync()
        {
            if (Source == null || Replica == null)
                return;

            Replica.enabled = Source.enabled && Source.gameObject.activeInHierarchy;
            Color color = Source.color;
            if (sourceRenderer != null)
                color *= sourceRenderer.GetColor();
            color.a *= GetEffectiveCanvasGroupAlpha(canvasGroupsByLevel);
            Replica.color = color;
            Replica.material = Source.material;
            Replica.raycastTarget = false;
        }

        public virtual void SetOriginalRenderingHidden(bool hidden)
        {
            if (sourceRenderer == null || sourceRendererHidden == hidden)
                return;

            if (hidden)
                CanvasRendererHideRegistry.Acquire(sourceRenderer);
            else
                CanvasRendererHideRegistry.Release(sourceRenderer);

            sourceRendererHidden = hidden;
            // A source Image can be rebuilt while hidden by the blur replica.
            // Mark its UI geometry/material dirty after releasing the cull so
            // Unity re-evaluates it on the next canvas update.
            if (!hidden && Source != null && Source.isActiveAndEnabled)
                Source.SetAllDirty();
        }

        private static CanvasGroup[][] CacheCanvasGroups(Transform transform)
        {
            List<CanvasGroup[]> levels = new();
            Transform current = transform;
            while (current != null)
            {
                levels.Add(current.GetComponents<CanvasGroup>());
                current = current.parent;
            }
            return levels.ToArray();
        }

        private static float GetEffectiveCanvasGroupAlpha(CanvasGroup[][] levels)
        {
            float alpha = 1f;
            for (int level = 0; level < levels.Length; level++)
            {
                CanvasGroup[] groups = levels[level];
                bool ignoreParents = false;

                for (int i = 0; i < groups.Length; i++)
                {
                    CanvasGroup group = groups[i];
                    if (group == null || !group.enabled)
                        continue;

                    alpha *= group.alpha;
                    if (group.ignoreParentGroups)
                        ignoreParents = true;
                }

                if (alpha <= 0f || ignoreParents)
                    break;
            }

            return Mathf.Clamp01(alpha);
        }
    }

    private sealed class HierarchyNode
    {
        private readonly Transform transform;
        private readonly int[] childIds;

        public HierarchyNode(Transform transform)
        {
            this.transform = transform;
            childIds = new int[transform.childCount];
            for (int i = 0; i < childIds.Length; i++)
                childIds[i] = transform.GetChild(i).GetInstanceID();
        }

        public bool HasChanged()
        {
            if (transform == null || transform.childCount != childIds.Length)
                return true;

            for (int i = 0; i < childIds.Length; i++)
            {
                if (transform.GetChild(i).GetInstanceID() != childIds[i])
                    return true;
            }
            return false;
        }
    }

    private sealed class ImagePair : GraphicPair
    {
        private readonly Image source;
        private readonly Image replica;
        private readonly LobbyReferenceMesh sourceReferenceMesh;
        private readonly LobbyReferenceMesh replicaReferenceMesh;

        public ImagePair(Image source, Image replica) : base(source, replica)
        {
            this.source = source;
            this.replica = replica;
            sourceReferenceMesh = source.GetComponent<LobbyReferenceMesh>();
            if (sourceReferenceMesh != null)
            {
                replicaReferenceMesh = replica.gameObject.AddComponent<LobbyReferenceMesh>();
                sourceReferenceMesh.CopyAppearanceTo(replicaReferenceMesh);
            }
        }

        public override void Sync()
        {
            base.Sync();
            if (source == null || replica == null)
                return;

            replica.sprite = source.sprite;
            replica.type = source.type;
            replica.preserveAspect = source.preserveAspect;
            replica.fillMethod = source.fillMethod;
            replica.fillOrigin = source.fillOrigin;
            replica.fillClockwise = source.fillClockwise;
            replica.fillAmount = source.fillAmount;
            replica.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
            if (sourceReferenceMesh != null)
                sourceReferenceMesh.CopyAppearanceTo(replicaReferenceMesh);
            else if (replicaReferenceMesh != null)
                replicaReferenceMesh.enabled = false;
        }
    }

    private sealed class RawImagePair : GraphicPair
    {
        private readonly RawImage source;
        private readonly RawImage replica;

        public RawImagePair(RawImage source, RawImage replica) : base(source, replica)
        {
            this.source = source;
            this.replica = replica;
        }

        public override void Sync()
        {
            base.Sync();
            if (source == null || replica == null)
                return;

            replica.texture = source.texture;
            replica.uvRect = source.uvRect;
            // VFX RenderTexture Additive materials can write opaque black into the UI blur RT.
            if (source.texture is RenderTexture)
                replica.material = null;
        }
    }

    private sealed class TmpTextPair : GraphicPair
    {
        private readonly TMP_Text source;
        private readonly TMP_Text replica;
        private readonly List<CanvasRenderer> subMeshRenderers = new();
        private readonly List<CanvasRenderer> hiddenSubMeshRenderers = new();
        private bool subMeshesHidden;
        private string checkedContent;
        private TMP_FontAsset checkedFont;
        private UnityEngine.Localization.Locale checkedLocale;
        private LocaleFontDatabase checkedDatabase;
        private bool fontChecked;

        private readonly bool isQuestLabel;

        public TmpTextPair(TMP_Text source, TMP_Text replica, bool isQuestLabel) : base(source, replica)
        {
            this.isQuestLabel = isQuestLabel;
            this.source = source;
            this.replica = replica;
            CacheSubMeshRenderers(source);
        }

        public override void Sync()
        {
            base.Sync();
            if (source == null || replica == null)
                return;

            var currentLocale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
            var currentDatabase = LocaleFontDatabaseProvider.LoadDefault();
            // World-object names can be assigned by presenters without a
            // LocalizedTMPText component. Resolve their font before cloning it.
            if (!fontChecked || checkedContent != source.text || checkedFont != source.font ||
                checkedLocale != currentLocale || checkedDatabase != currentDatabase)
            {
                GlobalLocalizedTMPFontApplicator.ApplyToText(source, currentDatabase, currentLocale);
                EnsureDisplayFontSupportsText(source, currentDatabase, currentLocale);
                checkedContent = source.text;
                checkedFont = source.font;
                checkedLocale = currentLocale;
                checkedDatabase = currentDatabase;
                fontChecked = true;
            }
            if (replica.text != source.text)
                replica.text = source.text;
            if (replica.font != source.font)
                replica.font = source.font;
            // TMP font materials are tied to their atlas. A font switch can
            // leave a source material referencing the previous locale atlas.
            // In that case prefer the selected font's own default material.
            Material sourceMaterial = source.fontSharedMaterial;
            Material fontMaterial = source.font != null ? source.font.material : null;
            Material targetMaterial = sourceMaterial;
            if (fontMaterial != null &&
                (sourceMaterial == null ||
                 sourceMaterial.mainTexture != fontMaterial.mainTexture))
                targetMaterial = fontMaterial;
            if (targetMaterial != null && replica.fontSharedMaterial != targetMaterial)
                replica.fontSharedMaterial = targetMaterial;
            if (replica.fontSize != source.fontSize)
                replica.fontSize = source.fontSize;
            if (replica.fontStyle != source.fontStyle)
                replica.fontStyle = source.fontStyle;
            if (replica.alignment != source.alignment)
                replica.alignment = source.alignment;
            if (replica.enableAutoSizing != source.enableAutoSizing)
                replica.enableAutoSizing = source.enableAutoSizing;
            if (replica.fontSizeMin != source.fontSizeMin)
                replica.fontSizeMin = source.fontSizeMin;
            if (replica.fontSizeMax != source.fontSizeMax)
                replica.fontSizeMax = source.fontSizeMax;
            if (replica.overflowMode != source.overflowMode)
                replica.overflowMode = source.overflowMode;
            if (replica.textWrappingMode != source.textWrappingMode)
                replica.textWrappingMode = source.textWrappingMode;
            Vector4 margin = source.margin;
            if (isQuestLabel && source.transform.parent is RectTransform panel)
            {
                // Keep the middle-aligned baseline and horizontal ellipsis. Give the
                // blur copy the full panel height for fallback glyphs and rounding.
                float extra = Mathf.Max(0f, panel.rect.height - source.rectTransform.rect.height) * 0.5f;
                margin.y -= extra;
                margin.w -= extra;
            }
            if (replica.margin != margin)
                replica.margin = margin;
            if (replica.characterSpacing != source.characterSpacing)
                replica.characterSpacing = source.characterSpacing;
            if (replica.wordSpacing != source.wordSpacing)
                replica.wordSpacing = source.wordSpacing;
            if (replica.lineSpacing != source.lineSpacing)
                replica.lineSpacing = source.lineSpacing;
            if (replica.paragraphSpacing != source.paragraphSpacing)
                replica.paragraphSpacing = source.paragraphSpacing;
            if (replica.richText != source.richText)
                replica.richText = source.richText;
            if (replica.extraPadding != source.extraPadding)
                replica.extraPadding = source.extraPadding;
            if (replica.parseCtrlCharacters != source.parseCtrlCharacters)
                replica.parseCtrlCharacters = source.parseCtrlCharacters;
            if (replica.isRightToLeftText != source.isRightToLeftText)
                replica.isRightToLeftText = source.isRightToLeftText;
            if (replica.horizontalMapping != source.horizontalMapping)
                replica.horizontalMapping = source.horizontalMapping;
            if (replica.verticalMapping != source.verticalMapping)
                replica.verticalMapping = source.verticalMapping;
            if (replica.geometrySortingOrder != source.geometrySortingOrder)
                replica.geometrySortingOrder = source.geometrySortingOrder;
            // The source text may change locale in the same frame that the
            // blur replica syncs. Do not force the replica to rasterize using
            // an outdated or unsupported font (which logs missing glyphs).
            // Normal TMP canvas rebuild will refresh it after sync.
            // Property setters dirty only the geometry/layout that changed.
        }

        public override void SetOriginalRenderingHidden(bool hidden)
        {
            base.SetOriginalRenderingHidden(hidden);
            CacheSubMeshRenderers(source);

            if (hidden)
            {
                for (int i = 0; i < subMeshRenderers.Count; i++)
                {
                    CanvasRenderer renderer = subMeshRenderers[i];
                    if (renderer == null || hiddenSubMeshRenderers.Contains(renderer))
                        continue;

                    CanvasRendererHideRegistry.Acquire(renderer);
                    hiddenSubMeshRenderers.Add(renderer);
                }
            }
            else
            {
                for (int i = hiddenSubMeshRenderers.Count - 1; i >= 0; i--)
                {
                    CanvasRenderer renderer = hiddenSubMeshRenderers[i];
                    if (renderer != null)
                        CanvasRendererHideRegistry.Release(renderer);
                }

                hiddenSubMeshRenderers.Clear();
            }

            subMeshesHidden = hidden;
        }

        private void CacheSubMeshRenderers(TMP_Text text)
        {
            if (text == null)
                return;

            for (int i = subMeshRenderers.Count - 1; i >= 0; i--)
            {
                if (subMeshRenderers[i] == null)
                    subMeshRenderers.RemoveAt(i);
            }

            TMP_SubMeshUI[] subMeshes = text.GetComponentsInChildren<TMP_SubMeshUI>(true);
            for (int i = 0; i < subMeshes.Length; i++)
            {
                TMP_SubMeshUI subMesh = subMeshes[i];
                if (subMesh == null)
                    continue;

                CanvasRenderer renderer = subMesh.canvasRenderer;
                if (renderer == null || subMeshRenderers.Contains(renderer))
                    continue;

                subMeshRenderers.Add(renderer);
                if (subMeshesHidden && !hiddenSubMeshRenderers.Contains(renderer))
                {
                    CanvasRendererHideRegistry.Acquire(renderer);
                    hiddenSubMeshRenderers.Add(renderer);
                }
            }
        }
    }

    private static class CanvasRendererHideRegistry
    {
        private sealed class Entry
        {
            public int Count;
            public bool OriginalCull;
        }

        private static readonly Dictionary<CanvasRenderer, Entry> entries = new();
        private static bool subscribed;

        private static void EnsureSubscription()
        {
            if (subscribed) return;
            Canvas.willRenderCanvases += EnforceHiddenRenderers;
            subscribed = true;
        }

        // RectMask2D and UI rebuilds can reset CanvasRenderer.cull.
        // Reapply culling only. Do not modify CanvasRenderer alpha.
        private static void EnforceHiddenRenderers()
        {
            foreach (KeyValuePair<CanvasRenderer, Entry> item in entries)
            {
                if (item.Key == null || item.Value.Count <= 0) continue;
                item.Key.cull = true;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            entries.Clear();
            if (subscribed)
                Canvas.willRenderCanvases -= EnforceHiddenRenderers;
            subscribed = false;
        }

        public static void Acquire(CanvasRenderer renderer)
        {
            if (renderer == null)
                return;

            EnsureSubscription();
            if (!entries.TryGetValue(renderer, out Entry entry))
            {
                entry = new Entry
                {
                    Count = 0,
                    OriginalCull = renderer.cull
                };
                entries.Add(renderer, entry);
            }

            entry.Count++;
            renderer.cull = true;
        }

        public static void Release(CanvasRenderer renderer)
        {
            if (renderer == null || !entries.TryGetValue(renderer, out Entry entry))
                return;

            entry.Count--;
            if (entry.Count > 0)
            {
                renderer.cull = true;
                return;
            }

            renderer.cull = entry.OriginalCull;
            entries.Remove(renderer);
        }
    }

    private abstract class MaskSync
    {
        public abstract void Sync();
        public abstract void SetOriginalRenderingHidden(bool hidden);
    }

    private sealed class MaskComponentSync : MaskSync
    {
        private readonly Mask source;
        private readonly Mask replica;

        public MaskComponentSync(Mask source, Mask replica)
        {
            this.source = source;
            this.replica = replica;
        }

        public override void Sync()
        {
            if (source == null || replica == null)
                return;

            replica.enabled = BehaviourEnabledHideRegistry.GetOriginalOrCurrentEnabled(source);
            replica.showMaskGraphic = source.showMaskGraphic;
        }

        public override void SetOriginalRenderingHidden(bool hidden)
        {
            if (source == null)
                return;

            if (hidden)
                BehaviourEnabledHideRegistry.Acquire(source);
            else
                BehaviourEnabledHideRegistry.Release(source);
        }
    }

    private sealed class RectMaskPair : MaskSync
    {
        private readonly RectMask2D source;
        private readonly RectMask2D replica;

        public RectMaskPair(RectMask2D source, RectMask2D replica)
        {
            this.source = source;
            this.replica = replica;
        }

        public override void Sync()
        {
            if (source == null || replica == null)
                return;

            replica.enabled = BehaviourEnabledHideRegistry.GetOriginalOrCurrentEnabled(source);
            replica.padding = source.padding;
            replica.softness = source.softness;
        }

        public override void SetOriginalRenderingHidden(bool hidden)
        {
            if (source == null)
                return;

            if (hidden)
                BehaviourEnabledHideRegistry.Acquire(source);
            else
                BehaviourEnabledHideRegistry.Release(source);
        }
    }

    private static class BehaviourEnabledHideRegistry
    {
        private sealed class Entry
        {
            public int Count;
            public bool OriginalEnabled;
        }

        private static readonly Dictionary<Behaviour, Entry> entries = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            entries.Clear();
        }

        public static void Acquire(Behaviour behaviour)
        {
            if (behaviour == null)
                return;

            if (!entries.TryGetValue(behaviour, out Entry entry))
            {
                entry = new Entry
                {
                    Count = 0,
                    OriginalEnabled = behaviour.enabled
                };
                entries.Add(behaviour, entry);
            }

            entry.Count++;
            behaviour.enabled = false;
        }

        public static void Release(Behaviour behaviour)
        {
            if (behaviour == null || !entries.TryGetValue(behaviour, out Entry entry))
                return;

            entry.Count--;
            if (entry.Count > 0)
            {
                behaviour.enabled = false;
                return;
            }

            behaviour.enabled = entry.OriginalEnabled;
            entries.Remove(behaviour);
        }

        public static bool GetOriginalOrCurrentEnabled(Behaviour behaviour)
        {
            if (behaviour == null)
                return false;

            return entries.TryGetValue(behaviour, out Entry entry)
                ? entry.OriginalEnabled
                : behaviour.enabled;
        }
    }
}
