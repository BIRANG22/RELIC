using Relic.Gameplay.Data;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TimedObjectRevealSequence : MonoBehaviour, IBattleRoomIntroSequence
{
    [Serializable]
    public class RevealTarget
    {
        [Tooltip("지정한 시간에 나타날 오브젝트")]
        public GameObject targetObject;

        [Tooltip("연출 시작 후 오브젝트가 나타나는 시간")]
        [Min(0f)]
        public float revealTime = 0f;

        [Header("등장 후 이동")]
        [Tooltip("등장한 뒤 지정한 로컬 위치로 이동합니다.")]
        public bool useMoveAfterReveal = false;

        [Tooltip("오브젝트가 등장한 뒤 이동을 시작하기 전까지의 대기 시간")]
        [Min(0f)]
        public float moveDelay = 0f;

        [Tooltip("이동이 끝났을 때의 Local Position")]
        public Vector3 moveTargetLocalPosition;

        [Tooltip("목표 위치까지 이동하는 데 걸리는 시간")]
        [Min(0f)]
        public float moveDuration = 1f;

        [Header("등장 효과음")]
        [Tooltip("오브젝트가 등장할 때 재생할 효과음")]
        [SoundId(SoundCategory.Sfx)]
        public string revealSoundId;

        [Min(0f)]
        [Tooltip("SoundDatabase entry volume multiplier.")]
        public float soundVolumeMultiplier = 1f;

        [Header("등장 시 카메라 흔들림")]
        [Tooltip("이 오브젝트가 나타날 때 카메라를 흔듭니다.")]
        public bool useCameraShake = true;

        [Tooltip("카메라 흔들림 지속 시간")]
        [Min(0f)]
        public float shakeDuration = 0.2f;

        [Tooltip("카메라 흔들림 세기")]
        [Min(0f)]
        public float shakeStrength = 0.15f;

        [Tooltip("카메라 흔들림 속도")]
        [Min(0f)]
        public float shakeFrequency = 30f;
    }

    [Header("순차 등장 오브젝트")]
    [Tooltip("각 오브젝트와 등장 시간을 설정합니다.")]
    [SerializeField]
    private List<RevealTarget> revealTargets = new();


    [Header("카메라 흔들림")]
    [Tooltip("메인 카메라의 CameraShakeController")]
    [SerializeField]
    private CameraShakeController cameraShakeController;

    [Header("연출 종료 후 활성화")]
    [Tooltip("전체 연출이 끝난 뒤 활성화할 오브젝트들")]
    [SerializeField]
    private List<GameObject> objectsToActivateAfterFinish = new();

    [Tooltip("게임 시작 시 종료 후 활성화할 오브젝트들을 숨김")]
    [SerializeField]
    private bool hideFinishObjectsOnAwake = true;

    [Tooltip("연출을 실행할 때 종료 후 활성화할 오브젝트들을 다시 숨김")]
    [SerializeField]
    private bool hideFinishObjectsOnPlay = true;

    [Header("종료 설정")]
    [Tooltip("모든 등장 오브젝트가 나타난 뒤 유지되는 시간")]
    [Min(0f)]
    [SerializeField]
    private float finalHoldTime = 1f;

    [Tooltip("유지 시간이 끝나면 등장 오브젝트들을 모두 숨김")]
    [SerializeField]
    private bool hideRevealTargetsAfterFinish = true;

    [Tooltip("연출 종료 후 이 스크립트가 붙은 오브젝트를 비활성화")]
    [SerializeField]
    private bool disableSequenceObjectAfterFinish = false;

    [Header("실행 설정")]
    [Tooltip("게임 시작 시 등장 오브젝트들을 모두 숨김")]
    [SerializeField]
    private bool hideRevealTargetsOnAwake = true;

    [Tooltip("이 오브젝트가 활성화될 때 자동 실행")]
    [SerializeField]
    private bool playOnEnable = false;

    [Tooltip("Time Scale이 0이어도 연출을 진행")]
    [SerializeField]
    private bool useUnscaledTime = false;

    private bool suppressAutoplayOnResume;
    private Coroutine sequenceCoroutine;
    private readonly List<Coroutine> activeMovementCoroutines = new();
    private int activeMovementCount;

    public bool IsPlaying => sequenceCoroutine != null;
    public bool IsCompleted { get; private set; } = true;
    public event Action Completed;

    private void Awake()
    {
        if (hideRevealTargetsOnAwake)
        {
            SetRevealTargetsActive(false);
        }

        if (hideFinishObjectsOnAwake)
        {
            SetFinishObjectsActive(false);
        }
    }

    private void OnEnable()
    {
        if (playOnEnable && !suppressAutoplayOnResume)
        {
            MapRuntimeData map = DataManager.Instance?.MapRuntimeStore?.Get();
            bool resumedBoss = map != null &&
                SaveSystem.Instance != null &&
                SaveSystem.Instance.WasBossIntroStartedForNode(map.CurrentNodeIndex, map.CurrentMapId);
            if (!resumedBoss)
                Play();
        }
    }

    internal bool TryPlayBossIntro()
    {
        // Both the scene sequence and per-boss clones live under Intro/BossIntroduceUI.
        Transform container = transform.parent;
        if (container != null && container.name == "BossIntroduceUI")
            BattleUiGroups.Show(container.gameObject);
        BattleUiGroups.Show(gameObject);
        if (!isActiveAndEnabled)
        {
            SkipToCompletedState();
            return false;
        }
        if (!IsPlaying || IsCompleted)
            Play();
        return true;
    }

    public void Play()
    {
        suppressAutoplayOnResume = false;
        StopSequence();
        IsCompleted = false;

        SetRevealTargetsActive(false);

        if (hideFinishObjectsOnPlay)
        {
            SetFinishObjectsActive(false);
        }

        sequenceCoroutine = StartCoroutine(SequenceRoutine());
    }

    private IEnumerator SequenceRoutine()
    {
        if (revealTargets == null ||
            revealTargets.Count == 0)
        {
            Debug.LogWarning(
                "[TimedObjectRevealSequence] " +
                "Reveal Targets가 지정되지 않았습니다.",
                this
            );

            SetFinishObjectsActive(true);
            sequenceCoroutine = null;
            MarkCompleted();
            yield break;
        }

        List<RevealTarget> sortedTargets =
            new List<RevealTarget>(revealTargets);

        sortedTargets.Sort(CompareRevealTime);

        float elapsedTime = 0f;
        int nextTargetIndex = 0;

        while (nextTargetIndex < sortedTargets.Count)
        {
            RevealTarget revealTarget =
                sortedTargets[nextTargetIndex];

            if (revealTarget == null ||
                revealTarget.targetObject == null)
            {
                nextTargetIndex++;
                continue;
            }

            float targetRevealTime =
                Mathf.Max(0f, revealTarget.revealTime);

            while (elapsedTime < targetRevealTime)
            {
                elapsedTime += GetDeltaTime();
                yield return null;
            }

            // 오브젝트 등장
            revealTarget.targetObject.SetActive(true);

            // 등장 효과음 재생
            PlayRevealSound(revealTarget);

            // 등장 카메라 흔들림
            PlayCameraShake(revealTarget);

            // 등장 후 지정 위치로 이동
            StartMoveAfterReveal(revealTarget);

            nextTargetIndex++;
        }

        // 모든 오브젝트의 이동이 끝난 뒤 종료 유지 시간을 시작합니다.
        while (activeMovementCount > 0)
        {
            yield return null;
        }

        activeMovementCoroutines.Clear();

        if (finalHoldTime > 0f)
        {
            yield return WaitRoutine(finalHoldTime);
        }

        if (hideRevealTargetsAfterFinish)
        {
            SetRevealTargetsActive(false);
        }

        SetFinishObjectsActive(true);

        sequenceCoroutine = null;
        MarkCompleted();

        if (disableSequenceObjectAfterFinish)
        {
            gameObject.SetActive(false);
        }
    }

    private void StartMoveAfterReveal(RevealTarget revealTarget)
    {
        if (revealTarget == null ||
            revealTarget.targetObject == null ||
            !revealTarget.useMoveAfterReveal)
        {
            return;
        }

        activeMovementCount++;
        Coroutine movementCoroutine =
            StartCoroutine(MoveAfterRevealRoutine(revealTarget));

        if (movementCoroutine != null)
        {
            activeMovementCoroutines.Add(movementCoroutine);
        }
    }

    private IEnumerator MoveAfterRevealRoutine(RevealTarget revealTarget)
    {
        Transform targetTransform = revealTarget.targetObject.transform;

        float delay = Mathf.Max(0f, revealTarget.moveDelay);
        if (delay > 0f)
        {
            yield return WaitRoutine(delay);
        }

        if (targetTransform == null)
        {
            activeMovementCount = Mathf.Max(0, activeMovementCount - 1);
            yield break;
        }

        Vector3 startLocalPosition = targetTransform.localPosition;
        Vector3 targetLocalPosition = revealTarget.moveTargetLocalPosition;
        float duration = Mathf.Max(0f, revealTarget.moveDuration);

        if (duration <= 0f)
        {
            targetTransform.localPosition = targetLocalPosition;
            activeMovementCount = Mathf.Max(0, activeMovementCount - 1);
            yield break;
        }

        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            if (targetTransform == null)
            {
                activeMovementCount = Mathf.Max(0, activeMovementCount - 1);
                yield break;
            }

            elapsedTime += GetDeltaTime();
            float t = Mathf.Clamp01(elapsedTime / duration);
            targetTransform.localPosition =
                Vector3.Lerp(startLocalPosition, targetLocalPosition, t);

            yield return null;
        }

        if (targetTransform != null)
        {
            targetTransform.localPosition = targetLocalPosition;
        }

        activeMovementCount = Mathf.Max(0, activeMovementCount - 1);
    }

    private void PlayRevealSound(RevealTarget revealTarget)
    {
        if (string.IsNullOrWhiteSpace(revealTarget.revealSoundId))
            return;

        if (AudioManager.Instance == null)
        {
            Debug.LogWarning(
                "[TimedObjectRevealSequence] " +
                "AudioManager is not available.",
                this
            );

            return;
        }

        AudioManager.Instance.PlaySfx(
            revealTarget.revealSoundId,
            revealTarget.soundVolumeMultiplier
        );
    }

    private void PlayCameraShake(RevealTarget revealTarget)
    {
        if (!revealTarget.useCameraShake)
            return;

        if (cameraShakeController == null)
            return;

        cameraShakeController.Shake(
            revealTarget.shakeDuration,
            revealTarget.shakeStrength,
            revealTarget.shakeFrequency
        );
    }

    private int CompareRevealTime(
        RevealTarget first,
        RevealTarget second)
    {
        float firstTime =
            first != null ? first.revealTime : 0f;

        float secondTime =
            second != null ? second.revealTime : 0f;

        return firstTime.CompareTo(secondTime);
    }

    private IEnumerator WaitRoutine(float duration)
    {
        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime += GetDeltaTime();
            yield return null;
        }
    }

    private float GetDeltaTime()
    {
        return useUnscaledTime
            ? Time.unscaledDeltaTime
            : Time.deltaTime;
    }

    private void SetRevealTargetsActive(bool isActive)
    {
        if (revealTargets == null)
            return;

        for (int i = 0; i < revealTargets.Count; i++)
        {
            RevealTarget revealTarget = revealTargets[i];

            if (revealTarget == null ||
                revealTarget.targetObject == null)
            {
                continue;
            }

            revealTarget.targetObject.SetActive(isActive);
        }
    }

    private void SetFinishObjectsActive(bool isActive)
    {
        if (objectsToActivateAfterFinish == null)
            return;

        for (int i = 0;
             i < objectsToActivateAfterFinish.Count;
             i++)
        {
            GameObject target =
                objectsToActivateAfterFinish[i];

            if (target != null)
            {
                target.SetActive(isActive);
            }
        }
    }

    // Resume the finished encounter without reveal VFX, movement, SFX or camera shake.
    public void SkipToCompletedState()
    {
        suppressAutoplayOnResume = true;
        StopSequence();
        SetRevealTargetsActive(false);
        SetFinishObjectsActive(true);
        IsCompleted = true;
    }

    public void StopSequence()
    {
        if (sequenceCoroutine != null)
        {
            StopCoroutine(sequenceCoroutine);
            sequenceCoroutine = null;
        }

        StopMovementCoroutines();
    }

    private void StopMovementCoroutines()
    {
        for (int i = 0; i < activeMovementCoroutines.Count; i++)
        {
            Coroutine movementCoroutine = activeMovementCoroutines[i];

            if (movementCoroutine != null)
            {
                StopCoroutine(movementCoroutine);
            }
        }

        activeMovementCoroutines.Clear();
        activeMovementCount = 0;
    }

    public void ResetSequence()
    {
        StopSequence();
        IsCompleted = true;

        SetRevealTargetsActive(false);
        SetFinishObjectsActive(false);
    }

    public void ActivateFinishObjectsImmediately()
    {
        SetFinishObjectsActive(true);
        MarkCompleted();
    }

    // Copies scene-only references (camera shake, finish objects) from the scene sequence
    // into a sequence spawned at runtime from a prefab (e.g. a boss introduce UI).
    public void CopySceneBindingsFrom(TimedObjectRevealSequence source)
    {
        if (source == null || source == this)
            return;

        if (cameraShakeController == null)
            cameraShakeController = source.cameraShakeController;

        if (source.objectsToActivateAfterFinish == null)
            return;

        objectsToActivateAfterFinish ??= new List<GameObject>();
        for (int i = 0; i < source.objectsToActivateAfterFinish.Count; i++)
        {
            GameObject target = source.objectsToActivateAfterFinish[i];
            if (target != null && !objectsToActivateAfterFinish.Contains(target))
                objectsToActivateAfterFinish.Add(target);
        }
    }

    public void HideFinishObjectsImmediately()
    {
        SetFinishObjectsActive(false);
    }

    private void MarkCompleted()
    {
        if (IsCompleted)
            return;

        IsCompleted = true;
        Completed?.Invoke();
    }
}