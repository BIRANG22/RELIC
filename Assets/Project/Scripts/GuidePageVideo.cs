using System;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using UnityEngine.Video;

[DisallowMultipleComponent]
public sealed class GuidePageVideo : MonoBehaviour
{
    [SerializeField] private VideoPlayer player;
    [SerializeField] private RawImage screen;
    [Tooltip("글자가 나오는 영상만 언어별로 넣습니다. 맞는 언어가 없으면 VideoPlayer에 넣은 영상을 재생합니다.")]
    [SerializeField] private LocaleClip[] localeClips = Array.Empty<LocaleClip>();

    private VideoClip defaultClip;

    [Serializable]
    private struct LocaleClip
    {
        public string locale;
        public VideoClip clip;
    }

    private void Awake()
    {
        defaultClip = player.clip;
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
    }

    public void ClearClip()
    {
        player.clip = defaultClip = null;
        localeClips = Array.Empty<LocaleClip>();
    }

    private void HandleLocaleChanged(Locale locale)
    {
        if (ClipFor(locale) == player.clip) return;
        player.Stop();
        screen.texture = null;
        screen.enabled = false;
        Play();
    }

    private VideoClip ClipFor(Locale locale)
    {
        if (locale != null)
            foreach (LocaleClip entry in localeClips)
                if (entry.clip != null && string.Equals(entry.locale, locale.Identifier.Code, StringComparison.OrdinalIgnoreCase))
                    return entry.clip;
        return defaultClip;
    }

    public void Play()
    {
        if (player.isPlaying) return;
        if (localeClips.Length > 0) player.clip = ClipFor(LocalizationSettings.SelectedLocale);
        if (player.clip == null) return;

        player.renderMode = VideoRenderMode.APIOnly;
        player.audioOutputMode = VideoAudioOutputMode.None;
        player.isLooping = true;
        player.Play();
    }

    private void LateUpdate()
    {
        if (!player.isPrepared || player.texture == null) return;
        if (screen.texture != player.texture) screen.texture = player.texture;
        screen.enabled = true;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
        player.Stop();
        screen.texture = null;
        screen.enabled = false;
    }
}
