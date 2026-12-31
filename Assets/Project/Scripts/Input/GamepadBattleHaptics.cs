using System;
using Relic.Gameplay.Monster;
using UnityEngine;
using UnityEngine.InputSystem;

// Local presentation only. Damage results are observed, never calculated here.
public sealed class GamepadBattleHaptics : MonoBehaviour
{
    public const string PreferenceKey = "Option.GamepadVibration";
    private static bool SavedVibration => CloudPreferences.Options.GetInt(PreferenceKey, 1) != 0;
    internal static bool? PreviewVibration { get; private set; }
    public static bool VibrationEnabled => PreviewVibration ?? SavedVibration;
    private static event Action SettingsChanged;

    [Header("Enemy hit")]
    [SerializeField, Range(0f, 1f)] private float enemyHitLow = 0.18f;
    [SerializeField, Range(0f, 1f)] private float enemyHitHigh = 0.35f;
    [SerializeField, Min(0f)] private float enemyHitDuration = 0.09f;
    [Header("Ally damaged")]
    [SerializeField, Range(0f, 1f)] private float allyHitLow = 0.55f;
    [SerializeField, Range(0f, 1f)] private float allyHitHigh = 0.7f;
    [SerializeField, Min(0f)] private float allyHitDuration = 0.16f;
    [Header("Overlapping hits")]
    [SerializeField, Min(0.01f)] private float maximumBurstDuration = 0.3f;
    [SerializeField, Min(0f)] private float burstRestDuration = 0.04f;

    private Gamepad activePad;
    private float pulseStarted, pulseEnds, nextPulseAt;
    private float lowMotor, highMotor;
    private bool applicationPaused;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SettingsChanged = null;
        PreviewVibration = null;
    }

    internal static void Preview(bool enabled)
    {
        PreviewVibration = enabled == SavedVibration ? null : enabled;
        SettingsChanged?.Invoke();
    }

    internal static void CancelPreview()
    {
        if (!PreviewVibration.HasValue) return;
        PreviewVibration = null;
        SettingsChanged?.Invoke();
    }

    public static void SetVibrationEnabled(bool value)
    {
        CloudPreferences.Options.SetInt(PreferenceKey, value ? 1 : 0);
        PreviewVibration = null;
        CloudPreferences.Options.Save();
        SettingsChanged?.Invoke();
    }

    private void OnEnable()
    {
        BattleDamageTextPopupUI.DamageFeedbackRequested += OnDamageFeedback;
        BattleDamageTextPopupUI.PresentationCleared += StopVibration;
        SettingsChanged += OnSettingsChanged;
        InputSystem.onDeviceChange += OnDeviceChange;
    }

    private void OnDisable()
    {
        BattleDamageTextPopupUI.DamageFeedbackRequested -= OnDamageFeedback;
        BattleDamageTextPopupUI.PresentationCleared -= StopVibration;
        SettingsChanged -= OnSettingsChanged;
        InputSystem.onDeviceChange -= OnDeviceChange;
        StopVibration();
    }

    private bool CanPlay => VibrationEnabled && GamepadNavigationRouter.UsingGamepad &&
        Application.isFocused && !applicationPaused && Time.timeScale > 0f &&
        !UIPanelButton.IsMenuPanelOpen &&
        (BattleResultChecker.Instance == null || !BattleResultChecker.Instance.BattleEnded);

    private void Update()
    {
        if (activePad == null) return;
        if (!CanPlay || activePad != Gamepad.current || !activePad.added || !activePad.enabled)
        { StopVibration(); return; }
        AdvancePulse(Time.unscaledTime);
    }

    private void OnDamageFeedback(Transform target, int damage)
    {
        if (target == null || damage <= 0 || !CanPlay || Gamepad.current == null) return;
        if (target.GetComponentInParent<BattleCharacter>() != null)
            PlayPulse(Gamepad.current, allyHitLow, allyHitHigh, allyHitDuration, Time.unscaledTime);
        else if (target.GetComponentInParent<MonsterUnit>() != null)
            PlayPulse(Gamepad.current, enemyHitLow, enemyHitHigh, enemyHitDuration, Time.unscaledTime);
    }

    private void PlayPulse(Gamepad pad, float low, float high, float duration, float now)
    {
        if (pad == null || !pad.added || !pad.enabled || duration <= 0f) return;
        if (activePad != null && activePad != pad) StopVibration();
        AdvancePulse(now);
        if (now < nextPulseAt) return;
        if (activePad == null)
        {
            activePad = pad; pulseStarted = now; pulseEnds = now;
            lowMotor = highMotor = 0f;
        }
        lowMotor = Mathf.Max(lowMotor, Mathf.Clamp01(low));
        highMotor = Mathf.Max(highMotor, Mathf.Clamp01(high));
        pulseEnds = Mathf.Min(pulseStarted + Mathf.Max(0.01f, maximumBurstDuration),
            Mathf.Max(pulseEnds, now + duration));
        activePad.SetMotorSpeeds(lowMotor, highMotor);
    }

    private void AdvancePulse(float now)
    {
        if (activePad == null || now < pulseEnds) return;
        StopVibration();
        nextPulseAt = now + Mathf.Max(0f, burstRestDuration);
    }

    public void StopVibration()
    {
        if (activePad != null && activePad.added) activePad.ResetHaptics();
        activePad = null;
        lowMotor = highMotor = 0f;
        pulseStarted = pulseEnds = nextPulseAt = 0f;
    }

    private void OnSettingsChanged() { if (!VibrationEnabled) StopVibration(); }
    private void OnDeviceChange(InputDevice device, InputDeviceChange change)
    {
        if (device == activePad && (change == InputDeviceChange.Disconnected ||
            change == InputDeviceChange.Removed || change == InputDeviceChange.Disabled)) StopVibration();
    }
    private void OnApplicationFocus(bool focused) { if (!focused) StopVibration(); }
    private void OnApplicationPause(bool paused) { applicationPaused = paused; if (paused) StopVibration(); }
    private void OnApplicationQuit() => StopVibration();
}
