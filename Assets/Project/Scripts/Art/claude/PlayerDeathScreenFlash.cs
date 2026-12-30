using UnityEngine;

/// <summary>
/// 플레이어 캐릭터가 쓰러질 때 화면 가장자리를 붉게 한 번 번쩍이게 합니다.
/// 전멸 연출(BattleDefeatPresentation)에서 쓰는 Vfx_fail을 그대로 재생합니다.
/// BattleUnitAnimator.PlayDead()에서 몬스터가 아닐 때 호출하며, 이 컴포넌트가 없는 씬에서는 아무 일도 하지 않습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerDeathScreenFlash : MonoBehaviour
{
    [Tooltip("재생할 화면 가장자리 이펙트입니다. (vfxcanvas/Vfx_fail)")]
    [SerializeField] private GameObject flashVfx;

    private static PlayerDeathScreenFlash instance;

    private ParticleSystem[] particles;

    /// <summary>붉은 가장자리 이펙트를 처음부터 한 번 재생합니다.</summary>
    public static void Play()
    {
        if (instance != null)
            instance.PlayFlash();
    }

    private void OnEnable()
    {
        instance = this;
    }

    private void OnDisable()
    {
        if (instance == this)
            instance = null;
    }

    private void PlayFlash()
    {
        if (flashVfx == null)
            return;

        if (!flashVfx.activeSelf)
            flashVfx.SetActive(true);

        if (particles == null)
            particles = flashVfx.GetComponentsInChildren<ParticleSystem>(true);

        foreach (ParticleSystem particle in particles)
        {
            if (particle == null || !particle.gameObject.activeInHierarchy)
                continue;

            particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            particle.Play(false);
        }
    }
}
