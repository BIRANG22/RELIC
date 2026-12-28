using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class EventDiceRollPresenter : MonoBehaviour
{
    private enum InteractiveState
    {
        Hidden,
        ReadyToRoll,
        Rolling,
        ReadyToConfirm,
        Closing
    }

    [Header("Dice")]
    [SerializeField] private Image[] diceImages = new Image[3];
    [SerializeField] private Sprite[] faceSprites = new Sprite[6];

    [Header("Result UI")]
    [SerializeField] private Button rollButton;
    [SerializeField] private TMP_Text valueText;
    [SerializeField] private TMP_Text detailText;
    [SerializeField] private TMP_Text rollButtonText;
    private readonly System.Random displayRandom = new System.Random();

    [Header("Auto Close After Result")]
    [SerializeField, Min(0f)] private float resultAutoCloseDelay = 0.5f;

    [Header("Presenter Fade")]
    [SerializeField, Min(0.01f)] private float presenterFadeDuration = 0.2f;

    [Header("Animation")]
    [SerializeField] private Animator animator;
    [SerializeField] private string rollTriggerName = "Roll";
    [SerializeField] private string rollStateName = "Roll";
    [SerializeField, Min(0f)] private float rollDuration = 0.8f;
    [SerializeField] private bool hideOnAwake = true;

    [Header("Sound")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string rollSfxId = AudioIds.Sfx.BattleEventDiceRoll;
    [SerializeField, Min(0f)] private float rollSfxVolumeMultiplier = 1f;

    private Coroutine rollRoutine;
    private Coroutine presenterFadeRoutine;
    // RollButton을 제외한 직계 자식의 원래 위치와 크기. 등장/퇴장 스케일 연출에만 쓴다.
    private List<(Transform target, Vector3 position, Vector3 scale)> scaledChildren;
    [SerializeField, Range(0.5f, 1f)] private float hiddenScaleRatio = 0.85f;
    private CanvasGroup rollButtonCanvasGroup;
    private CanvasGroup presenterCanvasGroup;
    private InteractiveState interactiveState = InteractiveState.Hidden;
    private int[] pendingDiceFaces = Array.Empty<int>();
    private string pendingDetailText = string.Empty;
    private Action pendingConfirmAction;
    private Action pendingRollStartedAction;
    private bool buttonListenerBound;

    private void Awake()
    {
        EnsureReferences();
        ProtectDynamicTexts();
        BindRollButton();

        if (hideOnAwake)
            gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnLocaleTableReady;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady += OnLocaleTableReady;
        ProtectDynamicTexts();
        RefreshRollButtonLabel();
    }

    private void OnDisable()
    {
        HideRollAction();
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnLocaleTableReady;
    }

    private void OnDestroy()
    {
        if (presenterFadeRoutine != null)
        {
            StopCoroutine(presenterFadeRoutine);
            presenterFadeRoutine = null;
        }

        UnbindRollButton();
    }

    public bool IsReady =>
        diceImages != null &&
        diceImages.Length > 0 &&
        rollButton != null;

    public void PrepareForInteractiveUse()
    {
        EnsureParentHierarchyActive();
        gameObject.SetActive(true);
        EnsureReferences();
        EnsurePresenterCanvasGroup();
        NormalizeDiceImageLayout();
        ForceLayoutRefresh();
        SetPresenterVisibility(0f);
        BindRollButton();
        EnsureRollButtonCanvasGroup();
        // 비활성 Presenter가 Continue에서 처음 켜지면 Awake의 hideOnAwake가 다시 끌 수 있다.
        // 참조 초기화가 끝난 뒤 최종 활성 상태를 보장한다.
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);
    }

    public void ShowInteractive(
        IReadOnlyList<int> diceFaces,
        string resultDetailText,
        Action confirmed,
        Action rollStarted = null)
    {
        PrepareForInteractiveUse();
        BeginPresenterFadeIn();
        BindRollButton();

        if (rollRoutine != null)
        {
            StopCoroutine(rollRoutine);
            rollRoutine = null;
        }

        pendingDiceFaces = CopyDiceFaces(diceFaces);
        pendingDetailText = resultDetailText ?? string.Empty;
        pendingConfirmAction = confirmed;
        pendingRollStartedAction = rollStarted;
        interactiveState = InteractiveState.ReadyToRoll;

        StopRollAnimation();
        ClearResultTexts();
        RefreshRollButtonLabel();
        ShowRollButton();
        SetRollButtonInteractable(true);
    }

    // Continue 복원 전용: 이미 확정된 주사위 결과를 애니메이션/재굴림 없이 표시한다.
    public void ShowResolved(
        IReadOnlyList<int> diceFaces,
        string resultDetailText,
        Action confirmed,
        Action rollStarted = null)
    {
        PrepareForInteractiveUse();
        BeginPresenterFadeIn();
        BindRollButton();

        if (rollRoutine != null)
        {
            StopCoroutine(rollRoutine);
            rollRoutine = null;
        }

        pendingDiceFaces = CopyDiceFaces(diceFaces);
        pendingDetailText = resultDetailText ?? string.Empty;
        pendingConfirmAction = confirmed;
        StopRollAnimation();
        ApplyDiceFaces(pendingDiceFaces);

        if (valueText != null)
            valueText.text = SumDiceFaces(pendingDiceFaces).ToString("D2");
        if (detailText != null)
            detailText.text = pendingDetailText;

        // 이어하기 복원 시에도 확인 버튼 없이 결과를 잠시 보여준 뒤 자동으로 종료합니다.
        interactiveState = InteractiveState.Closing;
        ShowRollButton();
        SetRollButtonInteractable(false);
        rollRoutine = StartCoroutine(AutoCloseAfterResultRoutine());
    }
    public void Play(IReadOnlyList<int> diceFaces, Action completed)
    {
        PrepareForPlay();

        if (rollRoutine != null)
            StopCoroutine(rollRoutine);

        rollRoutine = StartCoroutine(PlayRoutine(diceFaces, completed));
    }

    public IEnumerator PlayFromHost(IReadOnlyList<int> diceFaces, Action completed)
    {
        PrepareForPlay();

        if (rollRoutine != null)
        {
            StopCoroutine(rollRoutine);
            rollRoutine = null;
        }

        yield return PlayRoutine(diceFaces, completed);
    }

    public void HideImmediate()
    {
        if (presenterFadeRoutine != null)
        {
            StopCoroutine(presenterFadeRoutine);
            presenterFadeRoutine = null;
        }

        if (rollRoutine != null)
        {
            StopCoroutine(rollRoutine);
            rollRoutine = null;
        }

        StopRollAnimation();
        pendingDiceFaces = Array.Empty<int>();
        pendingDetailText = string.Empty;
        pendingConfirmAction = null;
        pendingRollStartedAction = null;
        HideRollAction();
        interactiveState = InteractiveState.Hidden;
        SetPresenterVisibility(0f);
        gameObject.SetActive(false);
    }

    public void ConfigureForTest(Image[] images, Sprite[] sprites, float duration)
    {
        diceImages = images;
        faceSprites = sprites;
        rollDuration = Mathf.Max(0f, duration);
        NormalizeDiceImageLayout();
    }

    private void OnRollButtonClicked()
    {
        if (rollRoutine != null)
            return;

        if (interactiveState == InteractiveState.ReadyToRoll)
        {
            Action rollStarted = pendingRollStartedAction;
            pendingRollStartedAction = null;
            rollStarted?.Invoke();
            rollRoutine = StartCoroutine(RollInteractiveRoutine());
            return;
        }

    }

    private IEnumerator RollInteractiveRoutine()
    {
        interactiveState = InteractiveState.Rolling;
        SetRollButtonInteractable(false);
        yield return AnimateRollValue();

        // Roll 애니메이션이 끝나면 0번 자세로 즉시 복귀한 뒤 Animator를 멈춥니다.
        // 그 직후에만 최종 Face Sprite를 넣어서 회전 프레임과 결과 눈이 섞이지 않게 합니다.
        ResetRollAnimationToStartPose();
        ApplyDiceFaces(pendingDiceFaces);

        int total = SumDiceFaces(pendingDiceFaces);
        if (valueText != null)
            valueText.text = total.ToString("D2");
        if (detailText != null)
            detailText.text = pendingDetailText;

        // 결과 표시 직후부터 0.5초 대기하고 확인 클릭 없이 패널을 닫습니다.
        interactiveState = InteractiveState.Closing;
        yield return AutoCloseAfterResultRoutine();
    }

    private IEnumerator AutoCloseAfterResultRoutine()
    {
        if (presenterFadeRoutine != null)
            yield return presenterFadeRoutine;

        if (resultAutoCloseDelay > 0f)
            yield return new WaitForSecondsRealtime(resultAutoCloseDelay);

        yield return FadePresenter(1f, 0f);

        Action confirmed = pendingConfirmAction;
        pendingConfirmAction = null;
        pendingDiceFaces = Array.Empty<int>();
        pendingDetailText = string.Empty;
        interactiveState = InteractiveState.Hidden;
        rollRoutine = null;

        SetPresenterVisibility(0f);
        gameObject.SetActive(false);
        confirmed?.Invoke();
    }

    private IEnumerator AnimateRollValue()
    {
        float duration = Mathf.Max(0f, rollDuration);
        PlayRollAnimation(duration);
        if (duration <= 0f)
        {
            yield return null;
            yield break;
        }

        // Cosmetic rolls must not advance the gameplay random sequence.
        int previous = 0;
        float nextChange = 0f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            if (valueText != null && elapsed >= nextChange)
            {
                int value = displayRandom.Next(18);
                if (value >= previous) value++;
                previous = value;
                valueText.text = value.ToString("D2");
                nextChange = elapsed + 0.05f;
            }
            yield return null;
        }
    }

    private IEnumerator PlayRoutine(IReadOnlyList<int> diceFaces, Action completed)
    {
        ShowRollButton();
        SetRollButtonInteractable(false);
        ClearResultTexts();
        yield return AnimateRollValue();
        ResetRollAnimationToStartPose();
        ApplyDiceFaces(diceFaces);
        if (valueText != null)
            valueText.text = SumDiceFaces(diceFaces).ToString("D2");
        completed?.Invoke();
        rollRoutine = null;
    }


    private void SetDieFace(int dieIndex, int face)
    {
        if (diceImages == null || dieIndex < 0 || dieIndex >= diceImages.Length)
            return;

        Image image = diceImages[dieIndex];
        if (image == null)
            return;

        Sprite sprite = GetFaceSprite(face);
        image.sprite = sprite;
        image.enabled = sprite != null;
    }

    private void ApplyDiceFaces(IReadOnlyList<int> diceFaces)
    {
        if (diceImages == null || diceFaces == null)
            return;

        int count = Mathf.Min(diceImages.Length, diceFaces.Count);
        for (int i = 0; i < count; i++)
        {
            Image image = diceImages[i];
            if (image == null)
                continue;

            Sprite sprite = GetFaceSprite(diceFaces[i]);
            image.sprite = sprite;
            image.enabled = sprite != null;
        }
    }

    private void ApplyRandomDiceFaces()
    {
        if (diceImages == null)
            return;

        for (int i = 0; i < diceImages.Length; i++)
        {
            Image image = diceImages[i];
            if (image == null)
                continue;

            Sprite sprite = GetFaceSprite(UnityEngine.Random.Range(1, 7));
            image.sprite = sprite;
            image.enabled = sprite != null;
        }
    }

    private Sprite GetFaceSprite(int face)
    {
        int index = Mathf.Clamp(face, 1, 6) - 1;
        if (faceSprites == null || index < 0 || index >= faceSprites.Length)
            return null;

        return faceSprites[index];
    }

    private void PlayRollAnimation(float targetDuration)
    {
        if (animator == null)
        {
            PlayRollSound();
            return;
        }

        EnsureAnimatorHierarchyActive();
        animator.enabled = true;
        animator.speed = 1f;

        if (!animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
        {
            PlayRollSound();
            return;
        }

        float clipLength = GetRollClipLength();
        if (clipLength > 0f && targetDuration > 0f)
        {
            animator.speed = clipLength / targetDuration;
        }

        if (!string.IsNullOrWhiteSpace(rollTriggerName) &&
            HasAnimatorParameter(animator, rollTriggerName, AnimatorControllerParameterType.Trigger))
        {
            animator.ResetTrigger(rollTriggerName);
            animator.SetTrigger(rollTriggerName);
            PlayRollSound();
            return;
        }

        if (!string.IsNullOrWhiteSpace(rollStateName))
        {
            if (!HasAnimatorState(animator, rollStateName))
            {
                PlayRollSound();
                return;
            }

            animator.Play(rollStateName, 0, 0f);
            animator.Update(0f);
            PlayRollSound();
        }
    }


    private float GetRollClipLength()
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return 0f;

        AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
        if (clips == null || clips.Length == 0)
            return 0f;

        if (!string.IsNullOrWhiteSpace(rollStateName))
        {
            for (int i = 0; i < clips.Length; i++)
            {
                AnimationClip clip = clips[i];
                if (clip != null &&
                    string.Equals(clip.name, rollStateName, StringComparison.OrdinalIgnoreCase))
                {
                    return clip.length;
                }
            }
        }

        // Controller에 단일 Roll 클립만 있는 경우에는 해당 길이를 사용합니다.
        if (clips.Length == 1 && clips[0] != null)
            return clips[0].length;

        return 0f;
    }

    private void PlayRollSound()
    {
        if (AudioManager.Instance == null || string.IsNullOrWhiteSpace(rollSfxId))
            return;

        AudioManager.Instance.PlaySfx(rollSfxId, rollSfxVolumeMultiplier);
    }

    private void ResetRollAnimationToStartPose()
    {
        if (animator == null)
            return;

        animator.speed = 1f;
        animator.enabled = true;

        if (animator.runtimeAnimatorController != null &&
            !string.IsNullOrWhiteSpace(rollStateName) &&
            HasAnimatorState(animator, rollStateName))
        {
            animator.Play(rollStateName, 0, 0f);
            animator.Update(0f);
        }

        animator.enabled = false;
    }

    private void StopRollAnimation()
    {
        if (animator == null)
            return;

        animator.speed = 1f;
        animator.enabled = false;
    }

    private void EnsureAnimatorHierarchyActive()
    {
        if (animator == null)
            return;

        Transform current = animator.transform;
        while (current != null && current != transform.parent)
        {
            if (!current.gameObject.activeSelf)
                current.gameObject.SetActive(true);

            current = current.parent;
        }
    }

    private static bool HasAnimatorParameter(
        Animator targetAnimator,
        string parameterName,
        AnimatorControllerParameterType parameterType)
    {
        if (targetAnimator == null || string.IsNullOrWhiteSpace(parameterName))
            return false;

        AnimatorControllerParameter[] parameters = targetAnimator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter parameter = parameters[i];
            if (parameter != null &&
                parameter.type == parameterType &&
                string.Equals(parameter.name, parameterName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasAnimatorState(Animator targetAnimator, string stateName)
    {
        if (targetAnimator == null || string.IsNullOrWhiteSpace(stateName))
            return false;

        int shortStateHash = Animator.StringToHash(stateName);
        if (targetAnimator.HasState(0, shortStateHash))
            return true;

        int fullStateHash = Animator.StringToHash("Base Layer." + stateName);
        return targetAnimator.HasState(0, fullStateHash);
    }

    private void EnsureReferences()
    {
        if (animator == null)
            animator = GetComponent<Animator>();

        if (diceImages == null || diceImages.Length == 0)
            diceImages = GetComponentsInChildren<Image>(true);

        if (rollButton == null)
        {
            Transform buttonTransform = FindChildRecursive(transform, "RollButton");
            if (buttonTransform != null)
                rollButton = buttonTransform.GetComponent<Button>();
        }

        if (valueText == null)
        {
            Transform valueTransform = FindChildRecursive(transform, "Valuetext");
            if (valueTransform == null)
                valueTransform = FindChildRecursive(transform, "ValueText");
            if (valueTransform != null)
                valueText = valueTransform.GetComponent<TMP_Text>();
        }

        if (detailText == null)
        {
            Transform detailTransform = FindChildRecursive(transform, "Detailtext");
            if (detailTransform == null)
                detailTransform = FindChildRecursive(transform, "DetailText");
            if (detailTransform != null)
                detailText = detailTransform.GetComponent<TMP_Text>();
        }

        if (rollButtonText == null && rollButton != null)
            rollButtonText = rollButton.GetComponentInChildren<TMP_Text>(true);

        EnsureRollButtonCanvasGroup();
    }

    private void BindRollButton()
    {
        EnsureReferences();
        if (rollButton == null || buttonListenerBound)
            return;

        rollButton.onClick.AddListener(OnRollButtonClicked);
        buttonListenerBound = true;
    }

    private void UnbindRollButton()
    {
        if (rollButton == null || !buttonListenerBound)
            return;

        rollButton.onClick.RemoveListener(OnRollButtonClicked);
        buttonListenerBound = false;
    }

    private void EnsureRollButtonCanvasGroup()
    {
        if (rollButton == null)
            return;

        if (rollButtonCanvasGroup == null)
            rollButtonCanvasGroup = rollButton.GetComponent<CanvasGroup>();

        if (rollButtonCanvasGroup == null)
            rollButtonCanvasGroup = rollButton.gameObject.AddComponent<CanvasGroup>();
    }

    private void PrepareForPlay()
    {
        EnsureParentHierarchyActive();
        gameObject.SetActive(true);
        EnsureReferences();
        EnsurePresenterCanvasGroup();
        NormalizeDiceImageLayout();
        ForceLayoutRefresh();
        BeginPresenterFadeIn();
    }

    private void EnsurePresenterCanvasGroup()
    {
        if (presenterCanvasGroup == null)
            presenterCanvasGroup = GetComponent<CanvasGroup>();

        if (presenterCanvasGroup == null)
            presenterCanvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    private void BeginPresenterFadeIn()
    {
        EnsurePresenterCanvasGroup();
        if (presenterCanvasGroup == null)
            return;

        if (presenterFadeRoutine != null)
        {
            StopCoroutine(presenterFadeRoutine);
            presenterFadeRoutine = null;
        }

        SetPresenterVisibility(0f);
        presenterFadeRoutine = StartCoroutine(FadePresenter(0f, 1f));
    }

    private IEnumerator FadePresenter(float from, float to)
    {
        float duration = Mathf.Max(0.01f, presenterFadeDuration);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            SetPresenterVisibility(Mathf.SmoothStep(from, to, elapsed / duration));
            yield return null;
        }

        SetPresenterVisibility(to);
        presenterFadeRoutine = null;
    }

    private void SetPresenterVisibility(float alpha)
    {
        EnsurePresenterCanvasGroup();
        if (presenterCanvasGroup == null)
            return;

        presenterCanvasGroup.alpha = Mathf.Clamp01(alpha);
        ApplyContentScale(Mathf.Lerp(hiddenScaleRatio, 1f, alpha));
    }

    // 패널 중심을 기준으로 내용만 확대/축소하고, RollButton은 제자리에 둔다.
    private void ApplyContentScale(float ratio)
    {
        // 비활성 패널은 Awake 전에 HideImmediate가 호출될 수 있다.
        if (scaledChildren == null)
        {
            EnsureReferences();
            scaledChildren = new List<(Transform target, Vector3 position, Vector3 scale)>();
            foreach (Transform child in transform)
            {
                if (rollButton != null && rollButton.transform.IsChildOf(child))
                    continue;

                scaledChildren.Add((child, child.localPosition, child.localScale));
            }
        }

        foreach ((Transform target, Vector3 position, Vector3 scale) in scaledChildren)
        {
            if (target == null)
                continue;

            target.localPosition = position * ratio;
            target.localScale = scale * ratio;
        }
    }

    private void EnsureParentHierarchyActive()
    {
        Transform current = transform.parent;
        while (current != null)
        {
            if (!current.gameObject.activeSelf)
                current.gameObject.SetActive(true);

            current = current.parent;
        }
    }

    private void NormalizeDiceImageLayout()
    {
        if (diceImages == null)
            return;

        for (int i = 0; i < diceImages.Length; i++)
        {
            Image image = diceImages[i];
            if (image == null)
                continue;

            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.fillCenter = true;
        }
    }

    private void ForceLayoutRefresh()
    {
        RectTransform rectTransform = transform as RectTransform;
        if (rectTransform != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
    }

    private void ClearResultTexts()
    {
        if (valueText != null)
            valueText.text = "00";
        if (detailText != null)
            detailText.text = string.Empty;
    }

    private void SetRollButtonLabel(string label)
    {
        if (rollButtonText != null)
            rollButtonText.text = label ?? string.Empty;
    }

    private void OnLocaleTableReady(UnityEngine.Localization.Locale _)
    {
        RefreshRollButtonLabel();
    }

    private void RefreshRollButtonLabel()
    {
        string key = interactiveState == InteractiveState.ReadyToConfirm
            ? "common.confirm"
            : "ui.assets.project.scripts.gameplay.scene.battle.eventroom.eventdicerollpresenter.text";
        SetRollButtonLabel(GameLocalization.Get(key));
    }

    private void ProtectDynamicTexts()
    {
        ProtectDynamicText(rollButtonText);
        ProtectDynamicText(detailText);
        // Dice totals are numeric output, not localized text. Keep the
        // Inspector font and prevent automatic static bindings from taking over.
        ProtectDynamicText(valueText);
        if (valueText != null)
        {
            LocalizedTMPFont fontOwner = valueText.GetComponent<LocalizedTMPFont>();
            if (fontOwner != null)
                fontOwner.RefreshForLocale(UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale);
        }
    }

    private static void ProtectDynamicText(TMP_Text text)
    {
        if (text == null)
            return;

        if (text.GetComponent<LocalizationIgnore>() == null)
            text.gameObject.AddComponent<LocalizationIgnore>();
        if (text.GetComponent<LocalizationAutoBindingIgnore>() == null)
            text.gameObject.AddComponent<LocalizationAutoBindingIgnore>();

        LocalizedTMPText staticWriter = text.GetComponent<LocalizedTMPText>();
        if (staticWriter != null)
            staticWriter.enabled = false;
        DynamicLocalizedTMPText dynamicWriter = text.GetComponent<DynamicLocalizedTMPText>();
        if (dynamicWriter != null)
            dynamicWriter.enabled = false;
    }

    private void SetRollButtonInteractable(bool interactable)
    {
        if (rollButton != null)
            rollButton.interactable = interactable;

        if (rollButtonCanvasGroup != null)
        {
            rollButtonCanvasGroup.interactable = interactable;
            rollButtonCanvasGroup.blocksRaycasts = interactable;
        }
    }

    private void HideRollAction()
    {
        if (rollButton != null) rollButton.gameObject.SetActive(false);
    }

    private void ShowRollButton()
    {
        if (rollButton == null)
            return;

        rollButton.gameObject.SetActive(true);
        EnsureRollButtonCanvasGroup();
        if (rollButtonCanvasGroup != null)
            rollButtonCanvasGroup.alpha = 1f;
    }

    private static int[] CopyDiceFaces(IReadOnlyList<int> diceFaces)
    {
        if (diceFaces == null || diceFaces.Count == 0)
            return Array.Empty<int>();

        int[] copy = new int[diceFaces.Count];
        for (int i = 0; i < diceFaces.Count; i++)
            copy[i] = Mathf.Clamp(diceFaces[i], 1, 6);
        return copy;
    }

    private static int SumDiceFaces(IReadOnlyList<int> diceFaces)
    {
        if (diceFaces == null)
            return 0;

        int total = 0;
        for (int i = 0; i < diceFaces.Count; i++)
            total += Mathf.Clamp(diceFaces[i], 1, 6);
        return total;
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null || string.IsNullOrWhiteSpace(targetName))
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == targetName)
                return child;

            Transform nested = FindChildRecursive(child, targetName);
            if (nested != null)
                return nested;
        }

        return null;
    }
}
