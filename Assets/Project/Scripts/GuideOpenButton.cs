using UnityEngine;
using UnityEngine.EventSystems;

public sealed class GuideOpenButton : MonoBehaviour, IPointerEnterHandler
{
    [SerializeField] private GuidePanelUI guidePrefab;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string hoverSfx;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string clickSfx;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (UIManager.Instance != null && UIManager.Instance.SuppressModalOpenerHoverSound(gameObject))
            return;
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlaySfx(hoverSfx);
    }

    public void OpenGuide()
    {
        if (UIManager.Instance == null || guidePrefab == null) return;
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlaySfx(clickSfx);
        UIManager.Instance.ShowGuide(guidePrefab, gameObject);
    }
}
