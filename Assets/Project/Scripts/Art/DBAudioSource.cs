using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// AudioSource처럼 오브젝트에 붙여 사용하되,
/// AudioClip을 직접 참조하지 않고 AudioManager에 등록된 SFX ID를 재생합니다.
/// 필요하면 오브젝트 활성화 / 호버 / 클릭 시 DB SFX를 각각 재생할 수 있습니다.
///
/// SoundDatabase에서 Loop가 활성화된 SFX는 이 컴포넌트가 재생한 AudioSource를 추적하며,
/// 오브젝트가 비활성화되거나 제거될 때 함께 정지합니다.
/// </summary>
public class DBAudioSource : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    [Header("Sound")]
    [SerializeField, SoundId(SoundCategory.Sfx)]
    private string soundId = string.Empty;

    [SerializeField, Range(0f, 1f)]
    private float volume = 1f;

    [Header("Playback")]
    [Tooltip("사운드를 재생하기 전 대기 시간입니다. 0이면 즉시 재생합니다.")]
    [SerializeField, Min(0f)]
    private float playDelay = 0f;

    [Tooltip("켜면 재생 전 대기 시간이 전투 배속을 따릅니다. 전투 VFX 프리팹에서 파티클과 소리 시점을 맞출 때 사용합니다.")]
    [SerializeField]
    private bool followBattleSpeed = false;

    [Tooltip("오브젝트가 활성화될 때 기본 Sound의 사운드를 자동으로 재생합니다.")]
    [SerializeField]
    private bool playOnEnable = true;

    [Header("Hover Sound")]
    [Tooltip("이 오브젝트에 포인터가 올라왔을 때 사운드를 재생합니다.")]
    [SerializeField]
    private bool playOnHover = false;

    [SerializeField, SoundId(SoundCategory.Sfx)]
    private string hoverSoundId = AudioIds.Sfx.NormalButtonClick;

    [SerializeField, Range(0f, 1f)]
    private float hoverVolume = 1f;

    [Header("Click Sound")]
    [Tooltip("이 오브젝트를 클릭했을 때 사운드를 재생합니다.")]
    [SerializeField]
    private bool playOnClick = false;


    [SerializeField, SoundId(SoundCategory.Sfx)]
    private string clickSoundId = AudioIds.Sfx.NormalButtonClick;

    [SerializeField, Range(0f, 1f)]
    private float clickVolume = 1f;

    [Header("Disable Sound")]
    [Tooltip("오브젝트 또는 이 컴포넌트가 비활성화될 때 SFX를 재생합니다.")]
    [SerializeField] private bool playOnDisable = false;

    [Tooltip("Let the button report the result of a press. Use Disable Sound for a rejected press.")]
    [SerializeField] private bool playDisableSoundOnRejectedPress;

    [SerializeField, SoundId(SoundCategory.Sfx)]
    private string disableSoundId = AudioIds.Sfx.NormalButtonClick;

    [SerializeField, Range(0f, 1f)]
    private float disableVolume = 1f;

    private bool interactionEnabled = true;

    public void SetInteractionEnabled(bool allow)
    {
        interactionEnabled = allow;
        if (!allow)
        {
            CancelDelayedPlay();
            StopLoopSounds();
        }
    }

    public void SetClickSoundId(string id)
    {
        clickSoundId = id;
    }

    public void SetClickSoundEnabled(bool enabled)
    {
        playOnClick = enabled;
    }

    private Coroutine delayedPlayCoroutine;
    private readonly List<AudioSource> activeLoopSources = new();

    private void OnEnable()
    {
        // 씬을 불러오는 중(scene.isLoaded == false)에 켜진 오브젝트는 처음부터 켜져 있던 것이므로 재생하지 않습니다.
        if (playOnEnable && gameObject.scene.isLoaded)
            Play();
    }

    private void OnDisable()
    {
        CancelDelayedPlay();
        StopLoopSounds();

        // 비활성화된 MonoBehaviour에서는 코루틴을 사용할 수 없으므로 즉시 재생합니다.
        // 오브젝트와 독립된 AudioManager를 통해 재생하여 오브젝트가 꺼져도 소리가 유지됩니다.
        if (Application.isPlaying && playOnDisable && !playDisableSoundOnRejectedPress)
            PlayDisableSound();
    }

    internal void PlayRejectedPressSound()
    {
        if (isActiveAndEnabled && interactionEnabled && playOnDisable && playDisableSoundOnRejectedPress)
            PlayDisableSound();
    }

    private void PlayDisableSound()
    {
        if (string.IsNullOrWhiteSpace(disableSoundId))
            return;

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null ||
            !audioManager.TryGetSfxData(disableSoundId, out SoundData soundData))
            return;

        // 비활성화 시 재생되는 SFX는 추적하여 정지할 수 없으므로 Loop는 재생하지 않습니다.
        if (soundData.loop)
        {
            Debug.LogWarning($"[{nameof(DBAudioSource)}] Disable Sound에는 Loop SFX를 사용할 수 없습니다: {disableSoundId}", this);
            return;
        }

        audioManager.PlaySfx(disableSoundId, Mathf.Clamp01(disableVolume));
    }

    private void OnDestroy()
    {
        StopLoopSounds();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!interactionEnabled || !playOnHover)
            return;

        if (UIManager.Instance != null && UIManager.Instance.SuppressModalOpenerHoverSound(gameObject))
            return;

        PlaySound(hoverSoundId, hoverVolume);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        PlayClickSound();
    }

    internal void PlayClickSound(bool pressAccepted = false)
    {
        if (!isActiveAndEnabled || !interactionEnabled || !playOnClick ||
            (playDisableSoundOnRejectedPress && !pressAccepted))
            return;

        PlaySound(clickSoundId, clickVolume);
    }

    /// <summary>
    /// 인스펙터에 설정된 기본 볼륨으로 기본 SFX를 재생합니다.
    /// UnityEvent에서도 직접 호출할 수 있습니다.
    /// </summary>
    public void Play()
    {
        Play(1f);
    }

    /// <summary>
    /// 기본 볼륨에 추가 배율을 곱해 기본 SFX를 재생합니다.
    /// </summary>
    public void Play(float volumeMultiplier)
    {
        PlaySound(soundId, Mathf.Clamp01(volume) * Mathf.Clamp01(volumeMultiplier));
    }

    /// <summary>
    /// 이 DBAudioSource가 현재 재생 중인 모든 Loop SFX를 정지합니다.
    /// UnityEvent에서도 직접 호출할 수 있습니다.
    /// </summary>
    public void StopLoopSounds()
    {
        if (activeLoopSources.Count <= 0)
            return;

        AudioManager audioManager = AudioManager.Instance;

        for (int i = activeLoopSources.Count - 1; i >= 0; i--)
        {
            AudioSource source = activeLoopSources[i];

            if (source == null)
                continue;

            if (audioManager != null)
            {
                audioManager.StopRoutedSfxSource(source);
            }
            else
            {
                source.Stop();

                if (Application.isPlaying)
                    Destroy(source.gameObject);
                else
                    DestroyImmediate(source.gameObject);
            }
        }

        activeLoopSources.Clear();
    }

    private void PlaySound(string targetSoundId, float targetVolume)
    {
        if (!interactionEnabled || string.IsNullOrWhiteSpace(targetSoundId))
            return;

        if (playDelay <= 0f)
        {
            PlayImmediate(targetSoundId, targetVolume);
            return;
        }

        CancelDelayedPlay();
        delayedPlayCoroutine = StartCoroutine(PlayDelayedRoutine(targetSoundId, targetVolume));
    }

    private IEnumerator PlayDelayedRoutine(string targetSoundId, float targetVolume)
    {
        // 파티클과 애니메이터는 배속이 적용된 게임 시간으로 재생되므로 같은 기준으로 기다립니다.
        if (followBattleSpeed)
            yield return new WaitForSeconds(BattleConsecutiveActionPresentationContext.ScaleDuration(playDelay));
        else
            yield return new WaitForSecondsRealtime(playDelay);
        delayedPlayCoroutine = null;
        if (interactionEnabled) PlayImmediate(targetSoundId, targetVolume);
    }

    private void PlayImmediate(string targetSoundId, float targetVolume)
    {
        AudioManager audioManager = AudioManager.Instance;

        if (audioManager == null)
        {
            Debug.LogWarning($"[{nameof(DBAudioSource)}] AudioManager.Instance를 찾지 못했습니다. Object: {name}", this);
            return;
        }

        float clampedVolume = Mathf.Clamp01(targetVolume);

        if (!audioManager.TryGetSfxData(targetSoundId, out SoundData soundData))
            return;

        // 일반 SFX는 기존 재생 방식을 그대로 유지합니다.
        if (!soundData.loop)
        {
            audioManager.PlaySfx(targetSoundId, clampedVolume);
            return;
        }

        // 같은 DBAudioSource에서 Loop를 다시 시작하면 기존 Loop가 겹쳐 쌓이지 않도록 정리합니다.
        StopLoopSounds();

        AudioSource loopSource = audioManager.PlaySfxSource(
            targetSoundId,
            transform.position,
            transform.rotation,
            clampedVolume);

        if (loopSource != null)
            activeLoopSources.Add(loopSource);
    }

    private void CancelDelayedPlay()
    {
        if (delayedPlayCoroutine == null)
            return;

        StopCoroutine(delayedPlayCoroutine);
        delayedPlayCoroutine = null;
    }

    /// <summary>
    /// 런타임에서 기본 재생용 DB 사운드 ID를 교체합니다.
    /// </summary>
    public void SetSoundId(string id)
    {
        soundId = id;
    }

    /// <summary>
    /// 런타임에서 기본 볼륨을 변경합니다.
    /// </summary>
    public void SetVolume(float value)
    {
        volume = Mathf.Clamp01(value);
    }
}
