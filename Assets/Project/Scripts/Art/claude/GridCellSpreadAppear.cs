using UnityEngine;

// 이동 범위 칸이 캐릭터 칸에서부터 퍼져 나오듯 나타나게 하는 연출입니다.
// RangePreview가 실행 중에 각 칸의 Highlight 오브젝트에 자동으로 붙입니다.
[DisallowMultipleComponent]
public class GridCellSpreadAppear : MonoBehaviour
{
    private Vector3 baseScale;
    private bool hasBaseScale;
    private float delay;
    private float duration;
    private float elapsed;
    private bool playing;

    // delay초 기다린 뒤 duration초 동안 크기 0에서 원래 크기로 살짝 튕기듯 커집니다.
    public void Play(float startDelay, float appearDuration)
    {
        CacheBaseScale();
        delay = Mathf.Max(0f, startDelay);
        duration = Mathf.Max(0.0001f, appearDuration);
        elapsed = 0f;
        playing = true;
        transform.localScale = Vector3.zero;
    }

    public void Stop()
    {
        playing = false;

        if (hasBaseScale)
            transform.localScale = baseScale;
    }

    private void CacheBaseScale()
    {
        if (hasBaseScale)
            return;

        baseScale = transform.localScale;
        hasBaseScale = true;
    }

    private void Update()
    {
        if (!playing)
            return;

        elapsed += Time.unscaledDeltaTime;
        float t = (elapsed - delay) / duration;

        if (t <= 0f)
        {
            transform.localScale = Vector3.zero;
            return;
        }

        if (t >= 1f)
        {
            Stop();
            return;
        }

        transform.localScale = baseScale * EaseOutBack(t);
    }

    // 칸이 꺼지면 다음에 켜질 때를 위해 원래 크기로 돌려놓습니다.
    private void OnDisable()
    {
        Stop();
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }
}
