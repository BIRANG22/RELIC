using UnityEngine;

/// <summary>
/// ���� ĳ������ ���콺 ������ Character Resources UI�� �����մϴ�.
/// </summary>
public sealed class BattleMapCharacterResourceHover : MonoBehaviour
{
    private static BattleMapCharacterResourceHover hoveredCharacter;
    private BattleCharacterResourcesUI resourcesUI;

    internal bool CanShowPointerHover => isActiveAndEnabled && resourcesUI != null && resourcesUI.isActiveAndEnabled &&
        !TutorialGuideController.IsModalOpen && !UIPanelButton.IsMenuPanelOpen &&
        UIManager.Instance?.IsConfirmDialogOpen != true;
    private int partySlotIndex = -1;
    private Transform worldAnchor;
    private BattleCharacterResourcesUI.AnchorMode anchorMode;

    public void Configure(
        BattleCharacterResourcesUI targetUI,
        int slotIndex,
        Transform targetWorldAnchor,
        BattleCharacterResourcesUI.AnchorMode targetAnchorMode)
    {
        resourcesUI = targetUI;
        partySlotIndex = slotIndex;
        worldAnchor = targetWorldAnchor;
        anchorMode = targetAnchorMode;
    }

    private void OnMouseEnter()
    {
        if (!GamepadNavigationRouter.UsingGamepad && CanShowPointerHover)
            SetPointerHover(this);
    }

    private void OnMouseOver() => OnMouseEnter();

    private void OnMouseExit()
    {
        if (!GamepadNavigationRouter.UsingGamepad && hoveredCharacter == this)
            SetPointerHover(null);
    }

    private void OnDisable()
    {
        if (hoveredCharacter == this)
            SetPointerHover(null);
    }

    internal static void SetPointerHover(BattleMapCharacterResourceHover target)
    {
        if (hoveredCharacter == target)
        {
            if (target != null && !target.resourcesUI.IsShowingForPartySlot(target.partySlotIndex))
                target.resourcesUI.ShowForPartySlot(target.partySlotIndex, target.worldAnchor, target.anchorMode);
            return;
        }

        BattleMapCharacterResourceHover previous = hoveredCharacter;
        hoveredCharacter = target;
        if (previous != null && previous.resourcesUI != null)
            previous.resourcesUI.HideForPartySlot(previous.partySlotIndex);

        if (target != null)
            target.resourcesUI.ShowForPartySlot(target.partySlotIndex, target.worldAnchor, target.anchorMode);
    }
}
