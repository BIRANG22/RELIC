using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public class UIHoverColor : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler
{
    internal static readonly Color32 LobbyBackHighlight = new Color32(0x19, 0x2B, 0x46, 0xFF);

    [Header("Target")]
    [SerializeField] private Image targetImage;

    [Header("Colors")]
    [SerializeField] private Color hoverColor = Color.white;

    private Color originalColor;
    private bool isHovered;

    private void Awake()
    {
        if (targetImage == null)
            targetImage = GetComponent<Image>();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (targetImage == null || isHovered)
            return;

        originalColor = targetImage.color;
        isHovered = true;
        targetImage.color = hoverColor;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        RestoreColor();
    }

    private void OnDisable()
    {
        RestoreColor();
    }

    private void RestoreColor()
    {
        if (isHovered && targetImage != null)
            targetImage.color = originalColor;

        isHovered = false;
    }
}
