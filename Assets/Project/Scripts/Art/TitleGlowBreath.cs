using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent, RequireComponent(typeof(Image))]
public sealed class TitleGlowBreath : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float cycleSeconds = 4f;
    private Image glow;
    private float phase;

    private void OnEnable()
    {
        glow = GetComponent<Image>();
        phase = 0f;
        SetBrightness(0f);
    }

    private void Update()
    {
        phase = Mathf.Repeat(phase + Time.unscaledDeltaTime / Mathf.Max(0.1f, cycleSeconds), 1f);
        SetBrightness((1f - Mathf.Cos(phase * 2f * Mathf.PI)) * 0.5f);
    }

    private void SetBrightness(float amount)
    {
        float value = amount * (0x44 / 255f);
        glow.color = new Color(value, value, value, glow.color.a);
    }

    private void OnDisable()
    {
        if (glow != null) SetBrightness(0f);
    }
}
