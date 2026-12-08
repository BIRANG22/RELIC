using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasGroup))]
public sealed class LobbyBackgroundChainMotion : MonoBehaviour
{
    [SerializeField] private RawImage[] behindImages;
    [SerializeField] private RawImage[] frontImages;
    [SerializeField, Min(0f)] private float behindScrollSpeed = 18f;
    [SerializeField, Min(0f)] private float frontScrollSpeed = 28f;
    [SerializeField, Min(0f)] private float openDelay = 0.04f;
    [SerializeField, Min(0.01f)] private float openDuration = 0.28f;
    [SerializeField, Range(0f, 0.5f)] private float entrancePadding = 0.14f;
    [SerializeField, Min(0.01f)] private float closeDuration = 0.18f;

    private readonly Vector3[] corners = new Vector3[4];
    private readonly List<ChainImage> chains = new List<ChainImage>();
    private CanvasGroup canvasGroup;
    private bool closing;
    private bool waitingToEnter;
    private float elapsed;
    private int openedFrame;

    private sealed class ChainImage
    {
        public readonly RawImage Image;
        public readonly Vector2 StartPosition;
        public readonly Rect StartUV;
        public readonly float Direction;
        public readonly float ScrollSpeed;
        public Vector2 TransitionStart;
        public Vector2 ExitPosition;

        public ChainImage(RawImage image, float direction, float scrollSpeed)
        {
            Image = image;
            StartPosition = image.rectTransform.anchoredPosition;
            StartUV = image.uvRect;
            Direction = direction;
            ScrollSpeed = scrollSpeed;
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

    private void AddChains(RawImage[] images, float direction, float scrollSpeed)
    {
        if (images == null)
            return;

        foreach (RawImage image in images)
            if (image != null)
                chains.Add(new ChainImage(image, direction, scrollSpeed));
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
            RectTransform rect = chain.Image.rectTransform;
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
            chain.Image.rectTransform.anchoredPosition = chain.StartPosition;
            chain.Image.uvRect = chain.StartUV;
        }
        SetChainVisibility(true);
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
    }

    private void RestoreInteraction()
    {
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;
    }

    private void BeginClose()
    {
        if (closing)
            return;

        closing = true;
        CaptureTransitionStart();
        elapsed = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
    }

    private void LateUpdate()
    {
        if (closing)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float progress = Mathf.Clamp01(elapsed / closeDuration);
            if (!waitingToEnter)
                SetPositions(progress);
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
            return;
        }

        if (elapsed < openDuration)
        {
            elapsed += deltaTime;
            float progress = Mathf.Clamp01(elapsed / openDuration);
            SetPositions(EntranceProgress(progress));
        }

        foreach (ChainImage chain in chains)
            Scroll(chain.Image, -chain.Direction * chain.ScrollSpeed * deltaTime);
    }

    private static float EntranceProgress(float progress)
    {
        // Keep most of the entrance at a constant speed and ease into the UV scroll.
        const float brakeStart = 0.75f;
        const float brakeDuration = 1f - brakeStart;
        const float speed = 1f / (brakeStart + brakeDuration * 0.5f);
        if (progress < brakeStart)
            return speed * progress;

        float remaining = 1f - progress;
        return 1f - speed * remaining * remaining / (2f * brakeDuration);
    }

    private static void Scroll(RawImage image, float distance)
    {
        RectTransform rect = image.rectTransform;
        float width = rect.rect.width * Mathf.Abs(rect.localScale.x);
        Rect uv = image.uvRect;
        uv.x = Mathf.Repeat(uv.x + distance / Mathf.Max(1f, width), 1f);
        image.uvRect = uv;
    }

    private void CaptureTransitionStart()
    {
        foreach (ChainImage chain in chains)
            chain.TransitionStart = chain.Image.rectTransform.anchoredPosition;
    }

    private void SetPositions(float progress)
    {
        foreach (ChainImage chain in chains)
        {
            Vector2 target = closing ? chain.ExitPosition : chain.StartPosition;
            chain.Image.rectTransform.anchoredPosition = Vector2.Lerp(chain.TransitionStart, target, progress);
        }
    }

    private void SetChainVisibility(bool visible)
    {
        foreach (ChainImage chain in chains)
            chain.Image.enabled = visible;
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
