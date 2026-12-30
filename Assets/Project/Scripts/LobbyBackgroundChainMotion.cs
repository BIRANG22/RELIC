using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasGroup))]
public sealed class LobbyBackgroundChainMotion : MonoBehaviour
{
    [SerializeField] private Image[] behindImages;
    [SerializeField] private Image[] frontImages;
    [SerializeField] private Image[] reverseDirectionImages = System.Array.Empty<Image>();
    [SerializeField, Min(0f)] private float behindScrollSpeed = 18f;
    [SerializeField, Min(0f)] private float frontScrollSpeed = 28f;
    [SerializeField, Min(0f)] private float openDelay = 0.04f;
    [SerializeField, Min(0.01f)] private float openDuration = 0.28f;
    [SerializeField, Range(0f, 0.5f)] private float entrancePadding = 0.14f;
    [SerializeField, Min(0.01f)] private float closeDuration = 0.18f;
    [SerializeField] private CanvasGroup backButtonGroup;

    private readonly Vector3[] corners = new Vector3[4];
    private readonly List<ChainImage> chains = new List<ChainImage>();
    private readonly Dictionary<Texture2D, Texture2D> repeatingOutlineTextures = new Dictionary<Texture2D, Texture2D>();
    private CanvasGroup canvasGroup;
    private bool closing;
    private bool waitingToEnter;
    private float elapsed;
    private int openedFrame;

    private sealed class ChainImage
    {
        private static readonly int FlowId = Shader.PropertyToID("_noiseflow");
        private static readonly int OffsetId = Shader.PropertyToID("_noiseoffset");
        private static readonly int TextureId = Shader.PropertyToID("_Texture2D");

        public readonly RectTransform Root;
        public readonly Vector2 StartPosition;
        public readonly float Direction;
        private readonly Image inline;
        private readonly Image outline;
        private readonly Material inlineSource;
        private readonly Material outlineSource;
        private readonly Material inlineMotion;
        private readonly Material outlineMotion;
        private readonly Vector4 startOffset;
        private readonly float scrollSpeed;
        public Vector2 TransitionStart;
        public Vector2 ExitPosition;

        public ChainImage(Image inline, Image outline, Texture2D outlineTexture, float direction, float scrollSpeed)
        {
            this.inline = inline;
            this.outline = outline;
            Root = outline.rectTransform;
            StartPosition = Root.anchoredPosition;
            Direction = direction;
            this.scrollSpeed = scrollSpeed;

            inlineSource = inline.material;
            outlineSource = outline.material;
            if (!inlineSource.HasProperty(FlowId) || !inlineSource.HasProperty(OffsetId) ||
                !inlineSource.HasProperty(TextureId))
                return;

            inlineMotion = new Material(inlineSource);
            outlineMotion = new Material(inlineSource);
            outlineMotion.SetTexture(TextureId, outlineTexture);
            startOffset = inlineMotion.GetVector(OffsetId);
            ResetScroll();
            inline.material = inlineMotion;
            outline.material = outlineMotion;
        }

        public void SetScrolling(bool scrolling)
        {
            if (inlineMotion == null)
                return;

            float width = Root.rect.width * Mathf.Abs(Root.localScale.x);
            float speed = scrolling ? -Direction * scrollSpeed / Mathf.Max(1f, width) : 0f;
            Vector4 flow = inlineMotion.GetVector(FlowId);
            Vector4 offset = inlineMotion.GetVector(OffsetId);
            // M_chain adds shader time multiplied by flow to the texture offset.
            float time = Time.time;
            offset.x = Mathf.Repeat(offset.x + flow.x * time, 1f) - speed * time;
            flow.x = speed;
            SetScrollParameters(offset, flow);
        }

        public void ResetScroll()
        {
            if (inlineMotion != null)
                SetScrollParameters(startOffset, Vector4.zero);
        }

        private void SetScrollParameters(Vector4 offset, Vector4 flow)
        {
            inlineMotion.SetVector(OffsetId, offset);
            inlineMotion.SetVector(FlowId, flow);
            outlineMotion.SetVector(OffsetId, offset);
            outlineMotion.SetVector(FlowId, flow);
        }

        public void ReleaseMaterials()
        {
            if (inlineMotion == null)
                return;

            if (inline != null)
                inline.material = inlineSource;
            if (outline != null)
                outline.material = outlineSource;
            Object.Destroy(inlineMotion);
            Object.Destroy(outlineMotion);
        }
    }

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        AddChains(behindImages, 1f, behindScrollSpeed);
        AddChains(frontImages, -1f, frontScrollSpeed);
        if (chains.Count == 0)
            enabled = false;
    }

    private void AddChains(Image[] images, float direction, float scrollSpeed)
    {
        if (images == null)
            return;

        foreach (Image image in images)
        {
            if (image == null || image.transform.parent == null ||
                !image.transform.parent.TryGetComponent(out Image outline) || outline.sprite == null)
                continue;

            Texture2D outlineTexture = outline.sprite.texture;
            if (!repeatingOutlineTextures.TryGetValue(outlineTexture, out Texture2D repeatingTexture))
            {
                // Keep the shared sprite's sampling settings for other scenes.
                repeatingTexture = Instantiate(outlineTexture);
                repeatingTexture.wrapModeU = TextureWrapMode.Repeat;
                repeatingOutlineTextures.Add(outlineTexture, repeatingTexture);
            }
            float imageDirection = System.Array.IndexOf(reverseDirectionImages, image) >= 0 ? -direction : direction;
            chains.Add(new ChainImage(image, outline, repeatingTexture, imageDirection, scrollSpeed));
        }
    }

    private void OnEnable()
    {
        Canvas canvas = GetComponentInParent<Canvas>().rootCanvas;
        Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Rect screen = canvas.pixelRect;
        float exitPadding = screen.height * 0.04f;
        float entryPadding = screen.height * entrancePadding;
        foreach (ChainImage chain in chains)
        {
            RectTransform rect = chain.Root;
            chain.ExitPosition = chain.StartPosition +
                CalculateOffscreenOffset(rect, chain.Direction, screen, camera, exitPadding);
            chain.TransitionStart = chain.StartPosition +
                CalculateOffscreenOffset(rect, -chain.Direction, screen, camera, entryPadding);
        }
        openedFrame = Time.frameCount;
        elapsed = 0f;
        waitingToEnter = true;
        SetChainVisibility(false);
        SetPositions(0f);
    }

    private void OnDisable()
    {
        if (chains.Count == 0)
            return;

        closing = false;
        elapsed = 0f;
        RestoreInteraction();
        foreach (ChainImage chain in chains)
        {
            chain.Root.anchoredPosition = chain.StartPosition;
            chain.ResetScroll();
        }
        SetChainVisibility(true);
    }

    private void OnDestroy()
    {
        foreach (ChainImage chain in chains)
            chain.ReleaseMaterials();
        foreach (Texture2D texture in repeatingOutlineTextures.Values)
            Destroy(texture);
    }

    internal static void Hide(GameObject background)
    {
        if (background == null || !background.activeSelf)
            return;

        if (background.TryGetComponent(out LobbyBackgroundChainMotion motion) && motion.isActiveAndEnabled)
            motion.BeginClose();
        else
            background.SetActive(false);
    }

    internal void CancelClose()
    {
        if (!closing)
            return;

        closing = false;
        CaptureTransitionStart();
        elapsed = 0f;
        RestoreInteraction();
        if (!waitingToEnter)
            SetScrolling(true);
    }

    private void RestoreInteraction()
    {
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;
        if (backButtonGroup != null)
        {
            backButtonGroup.alpha = 1f;
            backButtonGroup.interactable = true;
            backButtonGroup.blocksRaycasts = true;
        }
    }

    private void BeginClose()
    {
        if (closing)
            return;

        closing = true;
        CaptureTransitionStart();
        SetScrolling(false);
        elapsed = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
        if (backButtonGroup != null)
        {
            backButtonGroup.interactable = false;
            backButtonGroup.blocksRaycasts = false;
        }
    }

    private void LateUpdate()
    {
        if (closing)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float progress = Mathf.Clamp01(elapsed / closeDuration);
            if (!waitingToEnter)
                SetPositions(progress);
            if (backButtonGroup != null)
                backButtonGroup.alpha = Mathf.SmoothStep(1f, 0f, progress);
            canvasGroup.alpha = 1f - Mathf.InverseLerp(0.7f, 1f, progress);
            if (progress >= 1f)
                gameObject.SetActive(false);
            return;
        }

        if (Time.frameCount == openedFrame)
            return;

        float deltaTime = Time.unscaledDeltaTime;
        if (waitingToEnter)
        {
            elapsed += deltaTime;
            if (elapsed < openDelay)
                return;

            waitingToEnter = false;
            elapsed = 0f;
            SetChainVisibility(true);
            SetScrolling(true);
            return;
        }

        if (elapsed < openDuration)
        {
            elapsed += deltaTime;
            float progress = Mathf.Clamp01(elapsed / openDuration);
            SetPositions(EntranceProgress(progress));
        }
    }

    private static float EntranceProgress(float progress)
    {
        // Keep most of the entrance at a constant speed and ease into the material scroll.
        const float brakeStart = 0.75f;
        const float brakeDuration = 1f - brakeStart;
        const float speed = 1f / (brakeStart + brakeDuration * 0.5f);
        if (progress < brakeStart)
            return speed * progress;

        float remaining = 1f - progress;
        return 1f - speed * remaining * remaining / (2f * brakeDuration);
    }

    private void SetScrolling(bool scrolling)
    {
        foreach (ChainImage chain in chains)
            chain.SetScrolling(scrolling);
    }

    private void CaptureTransitionStart()
    {
        foreach (ChainImage chain in chains)
            chain.TransitionStart = chain.Root.anchoredPosition;
    }

    private void SetPositions(float progress)
    {
        foreach (ChainImage chain in chains)
        {
            Vector2 target = closing ? chain.ExitPosition : chain.StartPosition;
            chain.Root.anchoredPosition = Vector2.Lerp(chain.TransitionStart, target, progress);
        }
    }

    private void SetChainVisibility(bool visible)
    {
        foreach (ChainImage chain in chains)
            chain.Root.gameObject.SetActive(visible);
    }

    private Vector2 CalculateOffscreenOffset(RectTransform chain, float direction, Rect screen, Camera camera, float padding)
    {
        Vector3 axis = chain.localRotation * Vector3.right * direction;
        Vector3 worldAxis = chain.parent.TransformVector(axis);
        Vector2 start = RectTransformUtility.WorldToScreenPoint(camera, chain.position);
        Vector2 screenAxis = RectTransformUtility.WorldToScreenPoint(camera, chain.position + worldAxis) - start;

        chain.GetWorldCorners(corners);
        Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
        Vector2 max = min;
        for (int i = 1; i < corners.Length; i++)
        {
            Vector2 corner = RectTransformUtility.WorldToScreenPoint(camera, corners[i]);
            min = Vector2.Min(min, corner);
            max = Vector2.Max(max, corner);
        }

        float exitX = DistanceToEdge(screenAxis.x, screen.xMin - padding, screen.xMax + padding, min.x, max.x);
        float exitY = DistanceToEdge(screenAxis.y, screen.yMin - padding, screen.yMax + padding, min.y, max.y);
        return (Vector2)axis * Mathf.Max(0f, Mathf.Min(exitX, exitY));
    }

    private static float DistanceToEdge(float axis, float screenMin, float screenMax, float chainMin, float chainMax)
    {
        if (axis > 0.001f)
            return (screenMax - chainMin) / axis;
        if (axis < -0.001f)
            return (screenMin - chainMax) / axis;
        return float.PositiveInfinity;
    }
}
