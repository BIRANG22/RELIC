using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 눈 깜빡임(눈꺼풀) 화면 효과를 이 카메라에 적용합니다.
/// 실제 그리기는 렌더러에 추가된 EyeBlinkRendererFeature가 담당하며,
/// 이 컴포넌트가 붙어 있고 Closure가 0보다 큰 카메라에서만 실행됩니다.
/// Screen Space - Overlay UI까지 덮으려면 EyeBlinkUIOverlay가 이 값을 따라 그립니다.
/// PlayBlink()로 "감았다 뜨기"를 한 번 재생합니다.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class EyeBlinkEffect : MonoBehaviour
{
    // ===== 눈꺼풀 모양 =====
    [Header("눈꺼풀 모양")]
    [Tooltip("눈이 감긴 정도입니다. 0이면 완전히 열림, 1이면 완전히 감김입니다.")]
    [Range(0f, 1f)] public float closure = 0f;

    [Tooltip("눈꺼풀이 둥근 정도입니다. 0이면 위아래 직선, 클수록 가운데가 늦게 감기는 눈 모양이 됩니다.")]
    [Range(0f, 1.5f)] public float curvature = 0.35f;

    [Tooltip("눈꺼풀 경계의 부드러움입니다. 클수록 흐릿하게 퍼집니다.")]
    [Range(0.001f, 0.5f)] public float softness = 0.05f;

    [Tooltip("눈꺼풀 색입니다. 알파는 덮는 세기입니다.")]
    public Color lidColor = Color.black;

    // ===== 깜빡임 재생 =====
    [Header("깜빡임 재생")]
    [Tooltip("눈을 감는 데 걸리는 시간(초)입니다.")]
    [Min(0f)] public float closeDuration = 0.15f;

    [Tooltip("완전히 감은 상태를 유지하는 시간(초)입니다.")]
    [Min(0f)] public float holdDuration = 0.1f;

    [Tooltip("눈을 뜨는 데 걸리는 시간(초)입니다.")]
    [Min(0f)] public float openDuration = 0.25f;

    [Tooltip("감을 때의 속도 곡선입니다. 가로 0~1 = 진행, 세로 0~1 = 감긴 정도.")]
    public AnimationCurve closeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Tooltip("뜰 때의 속도 곡선입니다. 가로 0~1 = 진행, 세로 0~1 = 뜬 정도.")]
    public AnimationCurve openCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Tooltip("켜면 게임 속도(타임스케일, 히트스톱)와 상관없이 실제 시간으로 재생합니다.")]
    public bool useUnscaledTime = true;

    [Tooltip("CloseAndHold로 눈을 감은 뒤 PlayBlink가 오지 않으면 이 시간(초) 뒤 자동으로 눈을 뜹니다. 화면이 계속 검게 남지 않게 하는 안전장치입니다. 0이면 자동으로 뜨지 않습니다.")]
    [Min(0f)] public float maxHoldDuration = 3f;

    // ===== Global Light 2D =====
    [Header("Global Light 2D")]
    [Tooltip("켜면 PlayBlink를 dimGlobalLights로 호출한 깜빡임(스킬 패널 열기·닫기)에서 Global Light 2D의 Intensity가 눈과 함께 0까지 내려갔다가 원래 값으로 돌아옵니다.")]
    public bool allowGlobalLightDimming = true;

    [Tooltip("눈이 뜨이기 시작한 순간부터 Global Light 2D가 원래 밝기로 돌아오는 시간(초)입니다. 눈 뜨는 시간(openDuration)보다 길면 눈을 다 뜬 뒤에도 조금 더 밝아집니다.")]
    [Min(0f)] public float globalLightRecoverDuration = 0.8f;

    [Tooltip("Global Light 2D가 밝아지는 속도 곡선입니다. 가로 0~1 = 진행, 세로 0~1 = 밝기(원래 값 대비).")]
    public AnimationCurve globalLightRecoverCurve = new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 2f));

    /// <summary>눈이 뜨이기 시작하는 순간(감긴 유지 시간이 끝난 직후) 호출됩니다.</summary>
    public static event Action<EyeBlinkEffect> OpeningStarted;

    private static readonly List<EyeBlinkEffect> ActiveEffects = new();
    private Camera cachedCamera;
    private Coroutine blinkRoutine;
    private Action pendingClosed;
    private Action pendingOpened;

    public bool IsVisible => isActiveAndEnabled && closure > 0.0001f && lidColor.a > 0.0001f;
    public bool IsBlinking => blinkRoutine != null;
    /// <summary>CloseAndHold로 눈을 감고 기다리는 중인지입니다.</summary>
    public bool IsHoldingClosed => holdingClosed;

    private bool holdingClosed;
    private readonly List<Light2D> dimmedGlobalLights = new List<Light2D>();
    private readonly List<float> dimmedGlobalLightBase = new List<float>();
    private bool globalLightDimActive;
    private bool globalLightRecovering;
    private float globalLightRecoverElapsed;
    private float globalLightRecoverFrom;
    private float globalLightCloseStartFactor = 1f;
    private float globalLightFactor = 1f;

    private void OnEnable()
    {
        cachedCamera = GetComponent<Camera>();
        if (!ActiveEffects.Contains(this))
            ActiveEffects.Add(this);
    }

    private void OnDisable()
    {
        ActiveEffects.Remove(this);
        if (blinkRoutine != null)
        {
            blinkRoutine = null;
            closure = 0f;
        }

        holdingClosed = false;
        EndGlobalLightDim();
        FlushCallbacks();
    }

    /// <summary>
    /// "감았다 뜨기"를 한 번 재생합니다. 재생 중이면 지금 상태에서 다시 시작합니다.
    /// onClosed는 눈이 완전히 감긴 순간, onOpened는 눈이 다 떠진 순간에 호출됩니다.
    /// 재생할 수 없거나 중간에 끊기면 두 콜백을 바로 호출합니다.
    /// holdOverride가 0 이상이면 이번 깜빡임에만 그 값을 감긴 유지 시간으로 씁니다(음수면 holdDuration).
    /// dimGlobalLights면 이번 깜빡임 동안 Global Light 2D의 Intensity를 눈과 함께 내렸다 올립니다.
    /// </summary>
    public void PlayBlink(float delay = 0f, Action onClosed = null, Action onOpened = null, float holdOverride = -1f, bool dimGlobalLights = false)
    {
        if (blinkRoutine != null)
        {
            StopCoroutine(blinkRoutine);
            blinkRoutine = null;
        }

        // 이전 깜빡임의 콜백이 남아 있으면 먼저 끝내 줍니다.
        FlushCallbacks();

        holdingClosed = false;
        pendingClosed = onClosed;
        pendingOpened = onOpened;

        if (!Application.isPlaying || !isActiveAndEnabled)
        {
            FlushCallbacks();
            return;
        }

        if (dimGlobalLights && allowGlobalLightDimming)
            BeginGlobalLightDim();
        else
            EndGlobalLightDim();

        float hold = holdOverride >= 0f ? holdOverride : holdDuration;
        blinkRoutine = StartCoroutine(BlinkRoutine(Mathf.Max(0f, delay), hold));
    }

    /// <summary>재생 중인 깜빡임을 멈추고 눈을 바로 뜹니다.</summary>
    public void StopBlink()
    {
        if (blinkRoutine != null)
        {
            StopCoroutine(blinkRoutine);
            blinkRoutine = null;
        }

        closure = 0f;
        holdingClosed = false;
        EndGlobalLightDim();
        FlushCallbacks();
    }

    /// <summary>
    /// 눈을 감고 감은 채로 기다립니다. 이후 PlayBlink가 호출되면 감긴 상태에서 이어서 눈을 뜹니다.
    /// (예: 선택지를 누른 즉시 눈을 감고, 패널이 열릴 때 뜨기)
    /// </summary>
    public void CloseAndHold()
    {
        if (!Application.isPlaying || !isActiveAndEnabled)
            return;

        if (blinkRoutine != null)
        {
            StopCoroutine(blinkRoutine);
            blinkRoutine = null;
        }

        FlushCallbacks();
        holdingClosed = true;
        blinkRoutine = StartCoroutine(CloseAndHoldRoutine());
    }

    /// <summary>CloseAndHold로 감은 눈을 바로 뜹니다. 감고 기다리는 중이 아니면 아무것도 하지 않습니다.</summary>
    public void ReleaseHold()
    {
        if (!holdingClosed)
            return;

        holdingClosed = false;
        if (blinkRoutine != null)
            StopCoroutine(blinkRoutine);
        blinkRoutine = Application.isPlaying && isActiveAndEnabled ? StartCoroutine(OpenOnlyRoutine()) : null;
        if (blinkRoutine == null)
            closure = 0f;
    }

    // 지금 켜져 있는 Global Light 2D와 원래 Intensity를 저장합니다. 이미 저장 중이면 그대로 둡니다.
    private void BeginGlobalLightDim()
    {
        if (!Application.isPlaying)
            return;

        if (globalLightDimActive)
        {
            // 밝아지는 도중에 다시 깜빡이면, 지금 밝기에서 이어서 어두워집니다. 원래 값은 처음 저장한 값을 유지합니다.
            globalLightRecovering = false;
            globalLightCloseStartFactor = globalLightFactor;
            return;
        }

        globalLightRecovering = false;
        globalLightCloseStartFactor = 1f;
        globalLightFactor = 1f;
        dimmedGlobalLights.Clear();
        dimmedGlobalLightBase.Clear();
        foreach (Light2D light in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
        {
            if (light == null || !light.isActiveAndEnabled || light.lightType != Light2D.LightType.Global)
                continue;
            dimmedGlobalLights.Add(light);
            dimmedGlobalLightBase.Add(light.intensity);
        }

        globalLightDimActive = dimmedGlobalLights.Count > 0;
        ApplyGlobalLightDim();
    }

    // 저장해 둔 원래 Intensity로 정확히 되돌립니다.
    private void EndGlobalLightDim()
    {
        if (!globalLightDimActive)
            return;

        for (int i = 0; i < dimmedGlobalLights.Count; i++)
        {
            if (dimmedGlobalLights[i] != null)
                dimmedGlobalLights[i].intensity = dimmedGlobalLightBase[i];
        }

        dimmedGlobalLights.Clear();
        dimmedGlobalLightBase.Clear();
        globalLightDimActive = false;
        globalLightRecovering = false;
        globalLightFactor = 1f;
    }

    private void ApplyGlobalLightDim()
    {
        float factor = globalLightRecovering ? globalLightFactor : globalLightCloseStartFactor * (1f - Mathf.Clamp01(closure));
        globalLightFactor = factor;
        for (int i = 0; i < dimmedGlobalLights.Count; i++)
        {
            if (dimmedGlobalLights[i] != null)
                dimmedGlobalLights[i].intensity = dimmedGlobalLightBase[i] * factor;
        }
    }

    // 깜빡임 코루틴이 closure를 바꾼 뒤(같은 프레임) 조명을 맞춥니다.
    private void LateUpdate()
    {
        if (!globalLightDimActive)
            return;

        if (globalLightRecovering)
        {
            globalLightRecoverElapsed += DeltaTime;
            float t = globalLightRecoverDuration <= 0f ? 1f : Mathf.Clamp01(globalLightRecoverElapsed / globalLightRecoverDuration);
            float amount = globalLightRecoverCurve != null && globalLightRecoverCurve.length > 0 ? globalLightRecoverCurve.Evaluate(t) : t;
            globalLightFactor = Mathf.LerpUnclamped(globalLightRecoverFrom, 1f, amount);
            if (t >= 1f)
            {
                EndGlobalLightDim();
                return;
            }

            ApplyGlobalLightDim();
            return;
        }

        if (blinkRoutine == null && closure <= 0.0001f)
        {
            EndGlobalLightDim();
            return;
        }

        ApplyGlobalLightDim();
    }

    private void FlushCallbacks()
    {
        Action closed = pendingClosed;
        Action opened = pendingOpened;
        pendingClosed = null;
        pendingOpened = null;
        closed?.Invoke();
        opened?.Invoke();
    }

    private void InvokeClosed()
    {
        Action closed = pendingClosed;
        pendingClosed = null;
        closed?.Invoke();
    }

    private void InvokeOpened()
    {
        Action opened = pendingOpened;
        pendingOpened = null;
        opened?.Invoke();
    }

    private IEnumerator BlinkRoutine(float delay, float hold)
    {
        if (delay > 0f)
            yield return Wait(delay);

        yield return AnimateClose();
        InvokeClosed();

        if (hold > 0f)
            yield return Wait(hold);

        yield return AnimateOpen();
        blinkRoutine = null;
        InvokeOpened();
    }

    private IEnumerator CloseAndHoldRoutine()
    {
        yield return AnimateClose();

        // PlayBlink가 오면 이 루틴은 멈추고, 감긴 상태에서 이어집니다.
        for (float t = 0f; maxHoldDuration <= 0f || t < maxHoldDuration; t += DeltaTime)
            yield return null;

        holdingClosed = false;
        yield return AnimateOpen();
        blinkRoutine = null;
    }

    private IEnumerator OpenOnlyRoutine()
    {
        yield return AnimateOpen();
        blinkRoutine = null;
    }

    // 지금 감긴 정도에서 완전히 감길 때까지 남은 만큼만 시간을 씁니다. 이미 감겨 있으면 바로 끝납니다.
    private IEnumerator AnimateClose()
    {
        float start = Mathf.Clamp01(closure);
        float duration = closeDuration * (1f - start);
        for (float t = 0f; t < duration; t += DeltaTime)
        {
            closure = Mathf.Lerp(start, 1f, Evaluate(closeCurve, t / duration));
            yield return null;
        }

        closure = 1f;
    }

    private IEnumerator AnimateOpen()
    {
        if (globalLightDimActive && !globalLightRecovering)
        {
            // 눈이 뜨이기 시작하면 조명은 별도 시간(globalLightRecoverDuration) 동안 밝아집니다.
            globalLightRecovering = true;
            globalLightRecoverElapsed = 0f;
            globalLightRecoverFrom = globalLightFactor;
        }

        OpeningStarted?.Invoke(this);
        for (float t = 0f; t < openDuration; t += DeltaTime)
        {
            closure = 1f - Evaluate(openCurve, t / openDuration);
            yield return null;
        }

        closure = 0f;
    }

    private IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += DeltaTime)
            yield return null;
    }

    private float DeltaTime => useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

    private static float Evaluate(AnimationCurve curve, float t)
    {
        t = Mathf.Clamp01(t);
        return curve != null && curve.length > 0 ? Mathf.Clamp01(curve.Evaluate(t)) : t;
    }

    /// <summary>이 카메라에 붙은 활성 EyeBlinkEffect를 찾습니다. 없으면 null입니다.</summary>
    public static EyeBlinkEffect Find(Camera camera)
    {
        if (camera == null)
            return null;

        for (int i = 0; i < ActiveEffects.Count; i++)
        {
            EyeBlinkEffect effect = ActiveEffects[i];
            if (effect != null && effect.cachedCamera == camera)
                return effect;
        }

        return null;
    }

    /// <summary>Main Camera의 효과를 우선 찾고, 없으면 처음 켜진 효과를 돌려줍니다.</summary>
    public static EyeBlinkEffect FindDefault()
    {
        EyeBlinkEffect main = Find(Camera.main);
        if (main != null)
            return main;

        for (int i = 0; i < ActiveEffects.Count; i++)
        {
            if (ActiveEffects[i] != null)
                return ActiveEffects[i];
        }

        return null;
    }
}
