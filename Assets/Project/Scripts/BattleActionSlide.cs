using UnityEngine;
using UnityEngine.UI;

// The frame stays active while its action targets are switched by room controllers.
public sealed class BattleActionSlide : MonoBehaviour
{
    [SerializeField] private Button primary;
    [SerializeField] private Button alternative;
    private RectTransform frame;
    private CanvasGroup group;
    private Canvas actionCanvas;
    private BattleNextNodeSelectionPanel nodePanel;
    private Graphic gradation;
    private Color normalLine;
    // Keep ordinary actions below the modal blur at 9000.
    private const int NormalOrder = 8998;
    // Above the node presentation layer, below reward popups (9500) and menu (10000).
    private const int NodeSelectionOrder = 9100;
    private float progress;
    private float hoverProgress;
    private Image line;
    private Button current;
    private ButtonAnimationCoroutine hover;
    private TMPro.TMP_Text caption;

    private void Awake()
    {
        line = transform.Find("Line").GetComponent<Image>();
        normalLine = line.color;
        gradation = transform.parent.Find("Gradation")?.GetComponent<Graphic>();
        frame = (RectTransform)transform;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 1f;
        group.blocksRaycasts = false;
        var root = GetComponentInParent<Canvas>().rootCanvas;
        nodePanel = root.GetComponentInChildren<BattleNextNodeSelectionPanel>(true);
        actionCanvas = gameObject.AddComponent<Canvas>();
        actionCanvas.overrideSorting = true;
        actionCanvas.sortingOrder = NormalOrder;
        gameObject.AddComponent<GraphicRaycaster>();
    }

    private static Color Gray(int value, float alpha)
    {
        float shade = value / 255f;
        return new Color(shade, shade, shade, alpha);
    }

    internal static void ApplySorting(Canvas actionCanvas, BattleNextNodeSelectionPanel nodePanel,
        Graphic gradation, int offset)
    {
        int order = nodePanel != null && nodePanel.isActiveAndEnabled
            ? NodeSelectionOrder : NormalOrder;
        Canvas background = gradation != null ? gradation.canvas : null;
        if (background != null)
        {
            if (actionCanvas.sortingLayerID != background.sortingLayerID)
                actionCanvas.sortingLayerID = background.sortingLayerID;
            order = Mathf.Max(order, background.sortingOrder + 1);
        }
        order += offset;
        if (!actionCanvas.overrideSorting) actionCanvas.overrideSorting = true;
        if (actionCanvas.sortingOrder != order) actionCanvas.sortingOrder = order;
    }

    private void LateUpdate()
    {
        ApplySorting(actionCanvas, nodePanel, gradation, 0);

        Button active = alternative != null && alternative.gameObject.activeSelf ? alternative :
            primary.gameObject.activeSelf ? primary : null;
        if (current != active)
        {
            current = active;
            hover = current != null ? current.GetComponent<ButtonAnimationCoroutine>() : null;
            caption = current != null ? current.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
        }

        bool show = current != null;
        bool available = show && current.isActiveAndEnabled && current.IsInteractable();
        bool highlighted = available && hover != null && hover.IsHovered;
        hoverProgress = Mathf.MoveTowards(hoverProgress, highlighted ? 1f : 0f, Time.unscaledDeltaTime / 0.12f);
        float scale = Mathf.SmoothStep(1f, 1.05f, hoverProgress);
        frame.localScale = new Vector3(scale, scale, 1f);
        line.color = highlighted ? Gray(0xDD, normalLine.a) : normalLine;
        if (caption != null)
            caption.color = Gray(available ? 0xDD : 0x77, caption.color.a);

        progress = Mathf.MoveTowards(progress, show ? 1f : 0f, Time.unscaledDeltaTime / 0.2f);
        Vector2 position = frame.anchoredPosition;
        // Keep the right edge fixed while the frame expands to the left.
        float rightExtension = frame.rect.xMax * (scale - 1f);
        position.x = Mathf.SmoothStep(1030f, 880f, progress) - rightExtension;
        frame.anchoredPosition = position;
        group.blocksRaycasts = show && progress > 0f;
    }
}
