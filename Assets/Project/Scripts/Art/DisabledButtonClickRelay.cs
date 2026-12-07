using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Lets an unavailable button explain why its action cannot run.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class DisabledButtonClickRelay : MonoBehaviour, IPointerClickHandler
{
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            InvokeIfDisabled();
    }

    internal void InvokeIfDisabled()
    {
        Button button = GetComponent<Button>();
        if (isActiveAndEnabled && button.isActiveAndEnabled && !button.interactable)
            button.onClick.Invoke();
    }
}
