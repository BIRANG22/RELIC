using UnityEngine;

public sealed class GamepadFocusIndicator : MonoBehaviour
{
    [SerializeField] private GameObject indicator;

    private void LateUpdate()
    {
        SetVisible(GamepadNavigationRouter.IsGamepadFocused(transform));
    }

    private void OnDisable()
    {
        SetVisible(false);
    }

    private void SetVisible(bool visible)
    {
        if (indicator != null && indicator.activeSelf != visible)
            indicator.SetActive(visible);
    }
}
