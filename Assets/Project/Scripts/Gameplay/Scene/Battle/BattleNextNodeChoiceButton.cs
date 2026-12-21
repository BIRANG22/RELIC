using System;
using Relic.Gameplay.Data;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class BattleNextNodeChoiceButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("UI")]
    [SerializeField] private Button button;
    [SerializeField] private Image iconImage;

    [Header("Animation")]
    [SerializeField] private Animator animator;

    [SerializeField] private AnimationClip eventClip;
    [SerializeField] private AnimationClip shopClip;
    [SerializeField] private AnimationClip restClip;
    [SerializeField] private AnimationClip battleClip;
    [SerializeField] private AnimationClip eliteBattleClip;
    [SerializeField] private AnimationClip bossBattleClip;

    private int nodeIndex = -1;
    private Action<int> onSelected;
    private Action<int, bool> onNodeHoverChanged;
    private bool pointerHovered;

    private AnimationClip boundClip;
    private bool playPending;
    private BattleNextNodeChoiceHoverScale hoverScale;

    private void Awake()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (iconImage == null)
            iconImage = transform.Find("NodeIcon")?.GetComponent<Image>();

        if (animator == null && iconImage != null)
            animator = iconImage.GetComponent<Animator>();

        hoverScale = GetComponent<BattleNextNodeChoiceHoverScale>();

        if (button != null)
        {
            button.onClick.RemoveListener(Select);
            button.onClick.AddListener(Select);
        }
    }

    private void OnEnable()
    {
        playPending = boundClip != null;
    }

    private void Update()
    {
        // The child Animator may not have awakened when its parent was enabled.
        if (!playPending || animator == null || !animator.isActiveAndEnabled || !animator.isInitialized)
            return;

        playPending = false;
        // Each flag_animator state has the same name as its sprite clip.
        int state = Animator.StringToHash("Base Layer." + boundClip.name);
        if (!animator.HasState(0, state))
        {
            Debug.LogWarning($"Missing NodeIcon animator state for {boundClip.name}", this);
            return;
        }

        animator.Play(state, 0, 0f);
        animator.Update(0f);
    }

    public void ConfigureGeneratedUi(Image generatedIcon)
    {
        iconImage = generatedIcon;
        animator = iconImage != null ? iconImage.GetComponent<Animator>() : null;

        playPending = boundClip != null;
    }

    public void Bind(
        GeneratedMapNodeData node,
        Action<int> selectionCallback,
        Action<int, bool> hoverCallback = null)
    {
        ResetNodeHover();
        nodeIndex = node != null ? node.NodeIndex : -1;
        onSelected = selectionCallback;
        onNodeHoverChanged = hoverCallback;

        if (hoverScale == null)
            hoverScale = GetComponent<BattleNextNodeChoiceHoverScale>();

        hoverScale?.SetSelected(false);
        boundClip = GetNodeAnimationClip(node);
        playPending = boundClip != null;
        gameObject.SetActive(node != null);
    }

    private AnimationClip GetNodeAnimationClip(
        GeneratedMapNodeData node)
    {
        if (node == null)
            return null;

        return node.Type switch
        {
            "Special" => eventClip,
            "Shop" => shopClip,
            "Rest" => restClip,
            "Common" => battleClip,
            "Elite" => eliteBattleClip,
            "Boss" => bossBattleClip,
            _ => null
        };
    }

    public void Clear()
    {
        ResetNodeHover();
        onNodeHoverChanged = null;
        nodeIndex = -1;
        onSelected = null;
        boundClip = null;
        playPending = false;

        if (hoverScale == null)
            hoverScale = GetComponent<BattleNextNodeChoiceHoverScale>();

        hoverScale?.SetSelected(false);
        gameObject.SetActive(false);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (nodeIndex < 0 || UIPanelButton.IsMenuPanelOpen)
            return;

        pointerHovered = true;
        onNodeHoverChanged?.Invoke(nodeIndex, true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        ResetNodeHover();
    }

    private void OnDisable()
    {
        ResetNodeHover();
    }

    private void ResetNodeHover()
    {
        if (!pointerHovered)
            return;

        pointerHovered = false;
        if (nodeIndex >= 0)
            onNodeHoverChanged?.Invoke(nodeIndex, false);
    }

    public void Select()
    {
        if (nodeIndex < 0 || UIPanelButton.IsMenuPanelOpen)
            return;

        if (!CanBeginSelection(() => SteamBattleStateSynchronizer.TryBlockSharedBattleStateEdit()))
            return;

        if (hoverScale == null)
            hoverScale = GetComponent<BattleNextNodeChoiceHoverScale>();

        hoverScale?.SetSelected(true);
        onSelected?.Invoke(nodeIndex);
    }

    public static bool CanBeginSelection(Func<bool> tryBlockSharedStateEdit)
    {
        return tryBlockSharedStateEdit == null || !tryBlockSharedStateEdit();
    }
}
