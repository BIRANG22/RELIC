using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Lets an unavailable button explain why its action cannot run.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class DisabledButtonClickRelay : MonoBehaviour, IPointerUpHandler, IPointerClickHandler
{
    private PointerEventData disabledRelease;

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
            return;

        // Capture the state before Button.onClick can disable the button.
        disabledRelease = !GetComponent<Button>().interactable ? eventData : null;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || !ReferenceEquals(disabledRelease, eventData))
            return;

        disabledRelease = null;
        InvokeIfDisabled();
    }

    private void OnDisable() => disabledRelease = null;

    internal void InvokeIfDisabled()
    {
        Button button = GetComponent<Button>();
        if (isActiveAndEnabled && button.isActiveAndEnabled && !button.interactable)
            button.onClick.Invoke();
    }
}
