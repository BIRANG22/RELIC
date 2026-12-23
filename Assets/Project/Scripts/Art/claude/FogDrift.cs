using UnityEngine;

// 배경 안개 판을 좌우로 아주 천천히 흔들어 공기가 흐르는 느낌을 줍니다.
[DisallowMultipleComponent]
public sealed class FogDrift : MonoBehaviour
{
    [Tooltip("좌우로 움직이는 거리(월드 단위)입니다.")]
    [SerializeField] private float amplitude = 1.5f;
    [Tooltip("한 번 왕복하는 데 걸리는 시간(초)입니다.")]
    [SerializeField, Min(0.01f)] private float period = 20f;
    [Tooltip("여러 안개가 같은 타이밍으로 움직이지 않도록 하는 시작 위상(0~1)입니다.")]
    [SerializeField, Range(0f, 1f)] private float phase;

    private Vector3 origin;
    private bool hasOrigin;

    private void OnEnable()
    {
        if (!hasOrigin)
        {
            origin = transform.localPosition;
            hasOrigin = true;
        }
    }

    private void OnDisable()
    {
        if (hasOrigin)
            transform.localPosition = origin;
    }

    private void Update()
    {
        float t = (Time.time / period + phase) * Mathf.PI * 2f;
        transform.localPosition = origin + new Vector3(Mathf.Sin(t) * amplitude, 0f, 0f);
    }
}
