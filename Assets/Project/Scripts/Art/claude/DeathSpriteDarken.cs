using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 몬스터가 사망할 때 Dead 애니메이션 동안 스프라이트 색(RGB)을 서서히 검게 만듭니다.
/// 알파는 건드리지 않으므로 반투명 처리(BattleActorOcclusionFader 등)와 함께 동작합니다.
/// 디졸브 셰이더(SG_SpriteDustDissolve)가 SpriteRenderer 색을 곱하므로 디졸브 중에도 검게 유지됩니다.
/// BattleUnitAnimator.PlayDead()에서 몬스터일 때 자동으로 붙고 재생되며, PlayRevived()에서 원래 색으로 돌아갑니다.
/// 몬스터 프리팹에 미리 붙여 두면 인스펙터 값으로 조절할 수 있습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class DeathSpriteDarken : MonoBehaviour
{
    [Tooltip("사망 시 바뀔 색입니다. 알파는 무시하고 RGB만 씁니다.")]
    public Color targetColor = Color.black;

    [Tooltip("켜면 BattleUnitAnimator의 Dead 애니메이션 길이(deadAnimationDuration) 동안 바뀝니다.")]
    public bool useDeadAnimationDuration = true;

    [Tooltip("검게 바뀌는 시간(초)입니다. 위 옵션이 꺼져 있을 때 씁니다. 0이면 즉시 바뀝니다.")]
    [Min(0f)] public float duration = 0.6f;

    [Tooltip("색이 바뀌는 속도 곡선입니다. 가로 0~1 = 진행, 세로 0~1 = 검은 정도.")]
    public AnimationCurve curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Tooltip("이 레이어의 렌더러는 색을 바꾸지 않습니다. (VFX, 그림자 등)")]
    public string[] excludedLayerNames = { "VFX", "shadow" };

    private readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
    private readonly List<Color> originalColors = new List<Color>();
    private bool playing;
    private float elapsed;
    private float activeDuration;

    /// <summary>지정한 몬스터의 사망 색 변화를 시작합니다.</summary>
    public static void Play(GameObject unit, float deadAnimationDuration)
    {
        if (unit == null || !Application.isPlaying)
            return;

        DeathSpriteDarken darken = unit.GetComponent<DeathSpriteDarken>();
        if (darken == null)
            darken = unit.AddComponent<DeathSpriteDarken>();

        darken.Begin(darken.useDeadAnimationDuration ? deadAnimationDuration : darken.duration);
    }

    /// <summary>원래 색으로 되돌립니다. (부활 등)</summary>
    public static void Restore(GameObject unit)
    {
        DeathSpriteDarken darken = unit != null ? unit.GetComponent<DeathSpriteDarken>() : null;
        if (darken != null)
            darken.RestoreColors();
    }

    private void Begin(float seconds)
    {
        RestoreColors();
        CollectRenderers();
        activeDuration = Mathf.Max(0f, seconds);
        elapsed = 0f;
        playing = renderers.Count > 0;
        Apply();
    }

    private void CollectRenderers()
    {
        renderers.Clear();
        originalColors.Clear();

        int excludedMask = 0;
        if (excludedLayerNames != null)
        {
            foreach (string layerName in excludedLayerNames)
            {
                int layer = string.IsNullOrEmpty(layerName) ? -1 : LayerMask.NameToLayer(layerName);
                if (layer >= 0)
                    excludedMask |= 1 << layer;
            }
        }

        foreach (SpriteRenderer sprite in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sprite == null || (excludedMask & (1 << sprite.gameObject.layer)) != 0)
                continue;

            renderers.Add(sprite);
            originalColors.Add(sprite.color);
        }
    }

    // 다른 스크립트가 알파를 바꿔도 RGB는 계속 검게 유지되도록 매 프레임 적용합니다.
    private void LateUpdate()
    {
        if (!playing)
            return;

        elapsed += Time.deltaTime;
        Apply();
    }

    private void Apply()
    {
        float t = activeDuration <= 0f ? 1f : Mathf.Clamp01(elapsed / activeDuration);
        float amount = curve != null && curve.length > 0 ? Mathf.Clamp01(curve.Evaluate(t)) : t;

        for (int i = 0; i < renderers.Count; i++)
        {
            SpriteRenderer sprite = renderers[i];
            if (sprite == null)
                continue;

            Color original = originalColors[i];
            Color current = sprite.color;
            current.r = Mathf.Lerp(original.r, targetColor.r, amount);
            current.g = Mathf.Lerp(original.g, targetColor.g, amount);
            current.b = Mathf.Lerp(original.b, targetColor.b, amount);
            sprite.color = current;
        }
    }

    private void RestoreColors()
    {
        if (playing)
        {
            for (int i = 0; i < renderers.Count; i++)
            {
                SpriteRenderer sprite = renderers[i];
                if (sprite == null)
                    continue;

                Color original = originalColors[i];
                Color current = sprite.color;
                current.r = original.r;
                current.g = original.g;
                current.b = original.b;
                sprite.color = current;
            }
        }

        playing = false;
        renderers.Clear();
        originalColors.Clear();
    }
}
