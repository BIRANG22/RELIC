using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 유닛 스프라이트의 현재 그림에 맞춰 VFX 위치를 옮깁니다.
/// 스프라이트에 그려진 소품(예: 아라벨라의 해골)을 VFX가 따라가게 할 때 사용합니다.
/// 목록에 없는 그림에서는 VFX가 원래 위치에 있습니다.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(500)]
public sealed class SpriteFrameVfxFollower : MonoBehaviour
{
    [Serializable]
    public struct FrameOffset
    {
        [Tooltip("스프라이트 이름")]
        public string spriteName;
        [Tooltip("원래 위치에서 옮길 거리 (스프라이트 픽셀 기준)")]
        public Vector2 pixelOffset;
    }

    private const float SettledSqrDistance = 0.01f;

    [Tooltip("움직일 VFX입니다.")]
    [SerializeField] private Transform target;
    [Tooltip("새 위치까지 부드럽게 따라가는 시간(초). 0이면 바로 옮깁니다.")]
    [Min(0f)] [SerializeField] private float followTime = 0.1f;
    [Tooltip("그림별 이동 거리")]
    [SerializeField] private List<FrameOffset> frames = new List<FrameOffset>();

    private readonly Dictionary<string, Vector2> offsetsByName = new Dictionary<string, Vector2>();
    private SpriteRenderer spriteRenderer;
    private Sprite currentSprite;
    private Vector3 baseLocalPosition;
    private Vector2 currentOffset;
    private Vector2 targetOffset;
    private Vector2 velocity;

    private void Awake()
    {
        if (target != null)
            baseLocalPosition = target.localPosition;

        for (int i = 0; i < frames.Count; i++)
        {
            if (!string.IsNullOrEmpty(frames[i].spriteName))
                offsetsByName[frames[i].spriteName] = frames[i].pixelOffset;
        }
    }

    private void OnEnable()
    {
        spriteRenderer = FindUnitSpriteRenderer();
        currentSprite = null;
        velocity = Vector2.zero;
        RefreshTargetOffset();
        currentOffset = targetOffset;
    }

    private void OnDisable()
    {
        if (target != null)
            target.localPosition = baseLocalPosition;
    }

    private void LateUpdate()
    {
        if (target == null || spriteRenderer == null)
            return;

        RefreshTargetOffset();

        if ((targetOffset - currentOffset).sqrMagnitude <= SettledSqrDistance || followTime <= 0f)
        {
            currentOffset = targetOffset;
            velocity = Vector2.zero;
        }
        else
        {
            // SmoothDamp는 smoothTime의 약 2배 시간에 거의 도착합니다.
            currentOffset = Vector2.SmoothDamp(currentOffset, targetOffset, ref velocity, followTime * 0.5f);
        }

        target.localPosition = baseLocalPosition;
        if (currentOffset == Vector2.zero || currentSprite == null)
            return;

        // SpriteRoot 기준으로 변환해 좌우 반전과 크기를 그대로 따릅니다.
        Vector3 localOffset = currentOffset / currentSprite.pixelsPerUnit;
        target.position += spriteRenderer.transform.TransformVector(localOffset);
    }

    private void RefreshTargetOffset()
    {
        Sprite sprite = spriteRenderer != null ? spriteRenderer.sprite : null;
        if (sprite == currentSprite)
            return;

        // 이름 조회는 메모리를 할당하므로 그림이 바뀔 때만 합니다.
        currentSprite = sprite;
        if (sprite == null || !offsetsByName.TryGetValue(sprite.name, out targetOffset))
            targetOffset = Vector2.zero;
    }

    private SpriteRenderer FindUnitSpriteRenderer()
    {
        BattleUnitAnimator unit = GetComponentInParent<BattleUnitAnimator>();
        if (unit == null)
            return null;

        Animator unitAnimator = unit.GetComponentInChildren<Animator>();
        return unitAnimator != null ? unitAnimator.GetComponent<SpriteRenderer>() : null;
    }
}
