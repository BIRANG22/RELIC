using System.Collections;
using UnityEngine;

public static class BattleVfxAudioUtility
{
    public static void PlaySkillSfx(GameObject emitter, string skillId, bool monster, bool firstHit = true)
    {
        AudioManager manager = AudioManager.Instance;
        if (manager == null || emitter == null || string.IsNullOrWhiteSpace(skillId) ||
            !manager.TryGetSkillSfx((monster ? "Monster:" : "Character:") + skillId, out SkillSoundData data) ||
            data.cues == null) return;
        foreach (var cue in data.cues)
            if (cue != null && cue.clip != null && (firstHit || !cue.playOncePerAction))
                manager.StartCoroutine(PlaySkillCue(manager, emitter, cue, data.loopDuration));
    }
    private static IEnumerator PlaySkillCue(AudioManager manager, GameObject emitter, VfxSoundCue cue, float loopDuration)
    {
        if (cue.delay > 0)
            yield return new WaitForSeconds(BattlePresentationSpeedSettings.ScaleDuration(cue.delay));
        if (manager == null || emitter == null || !emitter.activeInHierarchy) yield break;
        AudioSource source = manager.PlayVfxSfxCue(cue, emitter.transform.position, emitter.transform.rotation);
        if (source != null && cue.loop)
        {
            yield return new WaitForSeconds(BattlePresentationSpeedSettings.ScaleDuration(Mathf.Max(.01f, loopDuration)));
            if (manager != null && source != null) manager.StopRoutedSfxSource(source);
        }
    }
    public static float CalculatePlaybackPitch(float cuePitch, float presentationSpeed)
    {
        return ResolveVfxPlaybackPitch(cuePitch, presentationSpeed);
    }

    public static float ResolveVfxPlaybackPitch(float cuePitch, float presentationSpeed)
    {
        // 전투 표시 배속은 재생 시점만 앞당기며 음원의 고유 피치는 변경하지 않는다.
        return SoundData.ClampPlaybackPitch(cuePitch);
    }

    public static void PlayAndStripEmbeddedAudioSources(
        GameObject vfx,
        GameObject sourcePrefab,
        MonoBehaviour coroutineHost,
        bool allowPlayOncePerActionCues = true,
        bool playSfx = true)
    {
        if (playSfx)
        {
            PlayDatabaseVfxSfx(
                vfx,
                sourcePrefab,
                coroutineHost,
                allowPlayOncePerActionCues);
        }

        if (vfx == null)
            return;

        AudioSource[] sources = vfx.GetComponentsInChildren<AudioSource>(true);
        RemoveEmbeddedAudioSources(sources);
    }

    private static void PlayDatabaseVfxSfx(
        GameObject vfx,
        GameObject sourcePrefab,
        MonoBehaviour coroutineHost,
        bool allowPlayOncePerActionCues)
    {
        if (AudioManager.Instance == null || sourcePrefab == null)
            return;

        if (!AudioManager.Instance.TryGetSkillVfxSfx(sourcePrefab, out VfxSoundData data) ||
            data == null ||
            data.Cues == null)
        {
            return;
        }

        for (int i = 0; i < data.Cues.Count; i++)
        {
            VfxSoundCue cue = data.Cues[i];

            if (cue == null)
                continue;

            if (cue.playOncePerAction && !allowPlayOncePerActionCues)
                continue;

            PlayDatabaseVfxSfxCue(vfx, cue, coroutineHost);
        }
    }

    private static void PlayDatabaseVfxSfxCue(
        GameObject vfx,
        VfxSoundCue cue,
        MonoBehaviour coroutineHost)
    {
        if (cue == null || cue.clip == null)
            return;

        float delay = Mathf.Max(0f, cue.delay);
        if (delay > 0f && coroutineHost != null && coroutineHost.isActiveAndEnabled)
        {
            coroutineHost.StartCoroutine(PlayDatabaseVfxSfxDelayed(
                vfx,
                cue,
                delay));
            return;
        }

        PlayDatabaseVfxSfxNow(vfx, cue);
    }

    private static IEnumerator PlayDatabaseVfxSfxDelayed(
        GameObject vfx,
        VfxSoundCue cue,
        float delay)
    {
        yield return new WaitForSeconds(
            BattlePresentationSpeedSettings.ScaleDuration(Mathf.Max(0f, delay)));
        PlayDatabaseVfxSfxNow(vfx, cue);
    }

    private static void PlayDatabaseVfxSfxNow(
        GameObject vfx,
        VfxSoundCue cue)
    {
        if (AudioManager.Instance == null || cue == null || cue.clip == null)
            return;

        Transform vfxTransform = vfx != null ? vfx.transform : null;
        AudioSource routedSource = AudioManager.Instance.PlayVfxSfxCue(
            cue,
            vfxTransform != null ? vfxTransform.position : Vector3.zero,
            vfxTransform != null ? vfxTransform.rotation : Quaternion.identity,
            1f,
            BattlePresentationSpeedSettings.CurrentMultiplier);

        if (routedSource != null && routedSource.loop)
            TrackLoopedRoutedAudioSource(vfx, routedSource);
    }

    private static void TrackLoopedRoutedAudioSource(GameObject vfx, AudioSource routedSource)
    {
        if (vfx == null || routedSource == null)
            return;

        BattleVfxRoutedAudioCleanup cleanup =
            vfx.GetComponent<BattleVfxRoutedAudioCleanup>();

        if (cleanup == null)
            cleanup = vfx.AddComponent<BattleVfxRoutedAudioCleanup>();

        cleanup.Track(routedSource);
    }

    private static void RemoveEmbeddedAudioSources(AudioSource[] sources)
    {
        if (sources == null)
            return;

        for (int i = sources.Length - 1; i >= 0; i--)
        {
            AudioSource source = sources[i];

            if (source == null)
                continue;

            source.Stop();
            source.enabled = false;
            DestroyUnityObject(source);
        }
    }

    private static void DestroyUnityObject(Object target)
    {
        if (target == null)
            return;

        if (Application.isPlaying)
            Object.Destroy(target);
        else
            Object.DestroyImmediate(target);
    }
}

public sealed class BattleVfxRoutedAudioCleanup : MonoBehaviour
{
    private readonly System.Collections.Generic.List<AudioSource> routedSources = new();

    public void Track(AudioSource source)
    {
        if (source != null && !routedSources.Contains(source))
            routedSources.Add(source);
    }

    private void OnDestroy()
    {
        for (int i = routedSources.Count - 1; i >= 0; i--)
        {
            AudioSource source = routedSources[i];

            if (source == null)
                continue;

            if (AudioManager.Instance != null)
                AudioManager.Instance.StopRoutedSfxSource(source);
            else
                Destroy(source.gameObject);
        }

        routedSources.Clear();
    }
}
