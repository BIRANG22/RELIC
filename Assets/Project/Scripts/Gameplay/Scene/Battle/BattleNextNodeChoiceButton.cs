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

    private AnimatorOverrideController overrideController;
    private AnimationClip originalClip;
    private AnimationClip pendingClip;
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

    private void Update()
    {
        // The parent button can be enabled before the child Animator has awakened.
        if (pendingClip != null && animator != null && animator.isActiveAndEnabled && animator.isInitialized)
            TryPlayPendingClip();
    }

    private bool EnsureOverrideController()
    {
        if (animator == null)
            return false;

        if (!animator.isActiveAndEnabled || !animator.gameObject.activeInHierarchy)
            return false;

        if (overrideController != null && originalClip != null)
        {
            if (animator.runtimeAnimatorController != overrideController)
                animator.runtimeAnimatorController = overrideController;

            return true;
        }

        RuntimeAnimatorController controller = animator.runtimeAnimatorController;
        if (controller == null)
            return false;

        overrideController = new AnimatorOverrideController(controller);

        AnimationClip[] clips = overrideController.animationClips;
        if (clips == null || clips.Length == 0)
        {
            overrideController = null;
            return false;
        }

        originalClip = clips[0];
        animator.runtimeAnimatorController = overrideController;
        return true;
    }

    public void ConfigureGeneratedUi(Image generatedIcon)
    {
        iconImage = generatedIcon;
        animator = iconImage != null ? iconImage.GetComponent<Animator>() : null;

        overrideController = null;
        originalClip = null;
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
        gameObject.SetActive(node != null);

        if (node == null)
        {
            pendingClip = null;
            return;
        }

        pendingClip = GetNodeAnimationClip(node);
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

    private void TryPlayPendingClip()
    {
        if (pendingClip == null || animator == null)
            return;

        if (!animator.isActiveAndEnabled || !animator.gameObject.activeInHierarchy)
            return;

        if (!EnsureOverrideController() || originalClip == null)
            return;

        AnimationClip clip = pendingClip;
        pendingClip = null;

        overrideController[originalClip] = clip;

        animator.Rebind();
        animator.Update(0f);
        animator.Play(0, 0, 0f);
    }

    public void Clear()
    {
        ResetNodeHover();
        onNodeHoverChanged = null;
        nodeIndex = -1;
        onSelected = null;
        pendingClip = null;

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
