using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using UnityEngine.Video;

// 타이틀에서 시작을 누르면 로비로 가기 전에 오프닝 영상을 재생합니다.
// 영상에는 글자가 없고, 자막은 번역 테이블의 문구를 영상 시간에 맞춰 위에 띄웁니다.
// 한 번 보거나 건너뛰면 설정의 트레일러가 자동으로 꺼집니다. 다시 켜면 다음 시작 때 한 번 더 재생합니다.
[DisallowMultipleComponent]
public sealed class OpeningVideoPlayer : MonoBehaviour
{
    [Serializable]
    private struct Subtitle
    {
        [Tooltip("번역 테이블(Text)의 키입니다.")]
        public string key;
        [Tooltip("나타나기 시작하는 영상 시간(초)입니다.")]
        public float start;
        [Tooltip("완전히 사라지는 영상 시간(초)입니다.")]
        public float end;
    }

    private const string EnabledPrefsKey = "Dustium.PlayOpening";
    private const string SkipHintKey = "ui.opening.skip_hold";
    private const float PrepareTimeout = 8f;
    private const float StallTimeout = 5f;
    private const float BgmFadeDuration = 0.4f;

    [Header("영상")]
    [SerializeField] private VideoPlayer player;
    [SerializeField] private RawImage screen;
    [SerializeField] private CanvasGroup rootGroup;

    [Header("자막")]
    [SerializeField] private TMP_Text subtitleText;
    [Tooltip("자막 뒤에 깔리는 부드러운 그림자입니다.")]
    [SerializeField] private RawImage subtitleShade;
    [Tooltip("자막이 가루처럼 나타나고 사라지는 효과의 머티리얼입니다.")]
    [SerializeField] private Material dissolveMaterial;
    [Tooltip("자막이 나타나고 사라지는 시간(초)입니다.")]
    [SerializeField, Min(0.01f)] private float subtitleFade = 0.3f;
    [SerializeField, Range(0f, 1f)] private float shadeOpacity = 0.6f;
    [SerializeField] private Subtitle[] subtitles = Array.Empty<Subtitle>();

    [Header("건너뛰기")]
    [SerializeField] private CanvasGroup skipGroup;
    [SerializeField] private TMP_Text skipText;
    [SerializeField] private Image skipFill;
    [SerializeField, Min(0.1f)] private float skipHoldDuration = 1f;
    [Tooltip("아무 입력이 없을 때 건너뛰기 안내가 남아 있는 시간(초)입니다.")]
    [SerializeField, Min(0.1f)] private float skipHintDuration = 3f;

    private Material subtitleMaterial;
    private Texture2D shadeTexture;
    private int shownSubtitle = -1;
    private float skipHeld;
    private float skipHintUntil;
    private bool waitForRelease = true;
    private bool failed;
    private bool ended;
    private bool listenerPaused;

    public static bool IsPlaying { get; private set; }

    public static bool Enabled
    {
        get => CloudPreferences.Profile.GetInt(EnabledPrefsKey, 1) != 0;
        set
        {
            CloudPreferences.Profile.SetInt(EnabledPrefsKey, value ? 1 : 0);
            CloudPreferences.Profile.Save();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState() => IsPlaying = false;

    /// <summary>
    /// 트레일러가 켜져 있으면 재생하고 끝날 때까지 기다립니다.
    /// 끝난 뒤에는 검은 화면을 남겨 두어 다음 씬으로 바로 이어집니다. 화면은 타이틀 씬과 함께 사라집니다.
    /// 로비로 가지 못했을 때는 호출한 쪽에서 반환된 화면을 지웁니다.
    /// </summary>
    public static async Task<OpeningVideoPlayer> PlayIfEnabledAsync(OpeningVideoPlayer prefab)
    {
        if (prefab == null || IsPlaying || !Enabled)
            return null;

        OpeningVideoPlayer opening = Instantiate(prefab);
        IsPlaying = true;
        try
        {
            if (await opening.PlayAsync())
                Enabled = false;
        }
        catch (OperationCanceledException)
        {
            // 재생 중에 씬이 바뀌거나 게임이 꺼졌습니다.
        }
        catch (Exception exception)
        {
            // 영상에 문제가 있어도 게임은 시작되어야 합니다.
            Debug.LogException(exception);
        }
        finally
        {
            IsPlaying = false;
            if (opening != null)
                opening.Finish();
        }
        return opening;
    }

    private void Awake()
    {
        rootGroup.alpha = 0f;
        skipGroup.alpha = 0f;
        screen.enabled = false;

        foreach (TMP_Text text in new[] { subtitleText, skipText })
        {
            // 번역과 폰트를 이 스크립트가 직접 정합니다.
            if (!text.TryGetComponent(out LocalizationAutoBindingIgnore binding))
                binding = text.gameObject.AddComponent<LocalizationAutoBindingIgnore>();
            binding.PresenterControlsFont = true;
            LocalizedTMPText.ProtectDynamicOwnership(text);
        }

        subtitleText.text = string.Empty;
        shadeTexture = CreateShadeTexture();
        subtitleShade.texture = shadeTexture;
        ApplyLocale();
        SetSubtitleAlpha(0f);
    }

    private void OnDestroy()
    {
        SetListenerPaused(false);
        if (subtitleMaterial != null) Destroy(subtitleMaterial);
        if (shadeTexture != null) Destroy(shadeTexture);
    }

    // 끝까지 봤거나 건너뛰었으면 true, 영상을 재생하지 못했으면 false를 돌려줍니다.
    private async Task<bool> PlayAsync()
    {
        player.errorReceived += OnVideoError;
        player.loopPointReached += OnVideoEnded;
        player.isLooping = false;
        player.renderMode = VideoRenderMode.APIOnly;
        player.audioOutputMode = VideoAudioOutputMode.Direct;
        player.Prepare();

        // 타이틀을 검게 덮으면서 배경음을 줄입니다.
        AudioManager.Instance?.FadeOutBgm(BgmFadeDuration);
        float elapsed = 0f;
        while (!failed && (elapsed < BgmFadeDuration || !player.isPrepared))
        {
            elapsed += Time.unscaledDeltaTime;
            rootGroup.alpha = Mathf.Clamp01(elapsed / BgmFadeDuration);
            if (elapsed > PrepareTimeout)
            {
                Debug.LogWarning("[OpeningVideoPlayer] 오프닝 영상을 준비하지 못해 건너뜁니다.");
                return false;
            }
            await Awaitable.NextFrameAsync(destroyCancellationToken);
        }
        rootGroup.alpha = 1f;
        if (failed)
            return false;

        SetListenerPaused(true);
        ApplyVolume();
        screen.texture = player.texture;
        player.Play();

        double lastTime = -1d;
        float stalled = 0f;
        while (!ended)
        {
            await Awaitable.NextFrameAsync(destroyCancellationToken);
            if (failed)
                return false;

            // 백그라운드 재생을 끈 유저는 다른 창을 보는 동안 영상도 멈춥니다.
            bool shouldPause = !Application.isFocused && !AudioManager.BackgroundAudioEnabled;
            if (shouldPause)
            {
                if (player.isPlaying) player.Pause();
                continue;
            }
            if (player.isPaused) player.Play();

            double time = player.time;
            stalled = time > lastTime ? 0f : stalled + Time.unscaledDeltaTime;
            lastTime = time;
            if (stalled > StallTimeout)
            {
                Debug.LogWarning("[OpeningVideoPlayer] 오프닝 영상이 멈춰 건너뜁니다.");
                return false;
            }

            if (player.frame >= 0) screen.enabled = true;
            UpdateSubtitle((float)time);
            if (UpdateSkip())
                break;
        }
        return true;
    }

    private void Finish()
    {
        player.errorReceived -= OnVideoError;
        player.loopPointReached -= OnVideoEnded;
        player.Stop();
        screen.enabled = false;
        skipGroup.alpha = 0f;
        SetSubtitleAlpha(0f);
        SetListenerPaused(false);
        Cursor.visible = !GamepadNavigationRouter.UsingGamepad;
    }

    private void LateUpdate()
    {
        if (IsPlaying && Cursor.visible)
            Cursor.visible = false;
    }

    private void OnVideoEnded(VideoPlayer _) => ended = true;

    private void OnVideoError(VideoPlayer _, string message)
    {
        failed = true;
        Debug.LogWarning("[OpeningVideoPlayer] 오프닝 영상을 재생하지 못했습니다: " + message);
    }

    private void ApplyVolume()
    {
        float volume = AudioManager.Instance != null
            ? AudioManager.Instance.GetMasterVolume() * AudioManager.Instance.GetBgmVolume()
            : 1f;
        for (ushort track = 0; track < player.audioTrackCount; track++)
            player.SetDirectAudioVolume(track, volume);
    }

    private void SetListenerPaused(bool paused)
    {
        if (listenerPaused == paused)
            return;
        listenerPaused = paused;
        AudioListener.pause = paused;
    }

    private void ApplyLocale()
    {
        Locale locale = LocalizationSettings.SelectedLocale;
        LocaleFontDatabase database = LocaleFontDatabaseProvider.LoadDefault();
        if (locale != null && database != null &&
            database.TryResolve(locale.Identifier.Code, LocaleFontDatabase.BodyRoleId, out TMP_FontAsset font) && font != null)
        {
            subtitleText.font = font;
            skipText.font = font;
        }

        // 폰트 아틀라스와 글자 설정은 언어별 폰트 것을 쓰고, 셰이더와 가루 모양만 바꿉니다.
        subtitleMaterial = new Material(subtitleText.font.material) { shader = dissolveMaterial.shader };
        foreach (string property in new[] { "_DissolveScaleX", "_DissolveScaleY", "_DissolveSoftness" })
            subtitleMaterial.SetFloat(property, dissolveMaterial.GetFloat(property));
        subtitleText.fontSharedMaterial = subtitleMaterial;
    }

    private void UpdateSubtitle(float time)
    {
        int current = -1;
        for (int i = 0; i < subtitles.Length; i++)
            if (time >= subtitles[i].start && time < subtitles[i].end)
            {
                current = i;
                break;
            }

        if (current < 0)
        {
            SetSubtitleAlpha(0f);
            return;
        }

        Subtitle subtitle = subtitles[current];
        if (current != shownSubtitle)
        {
            shownSubtitle = current;
            subtitleText.text = GameLocalization.Get(subtitle.key);
            subtitleText.ForceMeshUpdate();
            Vector2 size = subtitleText.textBounds.size;
            subtitleShade.rectTransform.sizeDelta = new Vector2(size.x + 320f, size.y + 90f);
        }
        SetSubtitleAlpha(Mathf.Clamp01(Mathf.Min(time - subtitle.start, subtitle.end - time) / subtitleFade));
    }

    // 글자의 알파는 셰이더에서 가루가 모인 정도로 쓰입니다.
    private void SetSubtitleAlpha(float alpha)
    {
        if (!Mathf.Approximately(subtitleText.alpha, alpha))
            subtitleText.alpha = alpha;
        subtitleShade.color = new Color(0f, 0f, 0f, alpha * shadeOpacity);
    }

    private bool UpdateSkip()
    {
        Gamepad pad = Gamepad.current;
        bool holding = IsSkipPressed(pad);
        // 시작 버튼을 누른 입력이 그대로 건너뛰기로 이어지지 않게 합니다.
        if (waitForRelease)
        {
            if (holding) return false;
            waitForRelease = false;
        }

        if (holding || AnyInput(pad))
            skipHintUntil = Time.unscaledTime + skipHintDuration;

        skipHeld = holding ? skipHeld + Time.unscaledDeltaTime : 0f;
        skipFill.fillAmount = Mathf.Clamp01(skipHeld / skipHoldDuration);

        bool visible = Time.unscaledTime < skipHintUntil;
        if (visible) RefreshSkipText(pad);
        skipGroup.alpha = Mathf.MoveTowards(skipGroup.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        return skipHeld >= skipHoldDuration;
    }

    private void RefreshSkipText(Gamepad pad)
    {
        GamepadControlProfile profile = GamepadNavigationRouter.ActiveProfile;
        bool usePad = GamepadNavigationRouter.UsingGamepad && pad != null && profile != null;
        string button = "[Space]";
        if (usePad)
        {
            profile.ApplyIcons(skipText, pad);
            button = profile.Icon(profile.Confirm, pad);
        }
        string value = button + " " + GameLocalization.Get(SkipHintKey);
        if (skipText.text != value) skipText.text = value;
    }

    private static bool IsSkipPressed(Gamepad pad)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.spaceKey.isPressed || keyboard.enterKey.isPressed ||
                                 keyboard.numpadEnterKey.isPressed || keyboard.escapeKey.isPressed))
            return true;
        if (Mouse.current != null && Mouse.current.leftButton.isPressed)
            return true;
        if (pad == null)
            return false;
        GamepadControlProfile profile = GamepadNavigationRouter.ActiveProfile;
        return pad.startButton.isPressed ||
               (profile != null ? pad[profile.Confirm].isPressed || pad[profile.Cancel].isPressed
                                : pad.buttonSouth.isPressed || pad.buttonEast.isPressed);
    }

    private static bool AnyInput(Gamepad pad)
    {
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
            return true;
        if (Mouse.current != null && (Mouse.current.rightButton.wasPressedThisFrame ||
                                      Mouse.current.delta.ReadValue().sqrMagnitude > 4f))
            return true;
        return pad != null && (pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame ||
                               pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame ||
                               pad.dpad.ReadValue().sqrMagnitude > 0.25f || pad.leftStick.ReadValue().sqrMagnitude > 0.25f);
    }

    // 가운데가 진하고 가장자리로 갈수록 옅어지는 그림자입니다.
    private static Texture2D CreateShadeTexture()
    {
        const int width = 64;
        const int height = 32;
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / width * 2f - 1f);
                float v = Mathf.Abs((y + 0.5f) / height * 2f - 1f);
                float alpha = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.4f, 1f, u)) * Mathf.SmoothStep(1f, 0f, v);
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "Opening Subtitle Shade", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
