using System;
using System.Collections;
using Relic.Gameplay.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 로비에서 제작과 공명이 해금되는 순간의 카메라, 등장 연출, 효과음을 재생합니다.
/// 재생 중에는 로비 입력을 모두 막고, 카메라가 제자리로 돌아오면 입력을 되돌립니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class LobbyUnlockCinematic : MonoBehaviour
{
    [Header("카메라")]
    [SerializeField] private Camera targetCamera;
    [Tooltip("확대 배율입니다. 1.2는 20% 확대입니다.")]
    [SerializeField, Range(1f, 2f)] private float zoomScale = 1.2f;
    [SerializeField, Min(0f)] private float zoomInDuration = 0.6f;
    [SerializeField, Min(0f)] private float zoomOutDuration = 0.5f;
    [Tooltip("모두 나타난 뒤 카메라가 돌아가기 전까지 머무는 시간입니다.")]
    [SerializeField, Min(0f)] private float holdDuration = 0.45f;

    [Header("제작")]
    [SerializeField] private LobbyFeatureUnlockVisual craftingVisual;
    [SerializeField] private Transform craftingFocus;
    [Tooltip("마스크와 물건 묶음의 부모입니다. 연출 중에만 켜집니다.")]
    [SerializeField] private GameObject craftingItemRoot;
    [Tooltip("나타나는 순서대로 넣습니다. 각 물건은 마스크 아래에서 제자리로 올라옵니다.")]
    [SerializeField] private SpriteRenderer[] craftingItems = Array.Empty<SpriteRenderer>();
    [SerializeField, Min(0.01f)] private float itemSlideDuration = 0.35f;
    [SerializeField, Min(0f)] private float itemInterval = 0.12f;

    [Header("공명")]
    [SerializeField] private LobbyFeatureUnlockVisual resonanceVisual;
    [SerializeField] private Transform resonanceFocus;
    [Tooltip("받침의 파란 광석이 켜진 그림입니다. 잠긴 그림 위에 겹쳐 서서히 보입니다.")]
    [SerializeField] private SpriteRenderer resonanceGemOverlay;
    [SerializeField, Min(0.01f)] private float gemFadeDuration = 0.45f;
    [SerializeField] private GameObject resonanceVfxPrefab;
    [SerializeField] private Transform resonanceVfxAnchor;
    [SerializeField, Min(0f)] private float resonanceVfxLifetime = 3f;
    [Tooltip("떠 있는 광석입니다. UIVerticalFloat의 흔들림은 유지한 채 아래에서 올라옵니다.")]
    [SerializeField] private SpriteRenderer resonanceCrystal;
    [Tooltip("받침 아래로 내려간 부분을 가리는 마스크입니다. 연출 중에만 켜집니다.")]
    [SerializeField] private GameObject resonanceCrystalMask;
    [SerializeField, Min(0f)] private float crystalRiseDistance = 1.1f;
    [SerializeField, Min(0.01f)] private float crystalRiseDuration = 1.1f;

    [Header("효과음")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string cameraSoundId = "lobby.unlock.camera";
    [SerializeField, SoundId(SoundCategory.Sfx)] private string itemSoundId = "lobby.unlock.craft.item";
    [SerializeField, SoundId(SoundCategory.Sfx)] private string craftingCompleteSoundId = "lobby.unlock.craft.complete";
    [SerializeField, SoundId(SoundCategory.Sfx)] private string resonanceBurstSoundId = "lobby.unlock.resonance.burst";
    [SerializeField, SoundId(SoundCategory.Sfx)] private string resonanceRiseSoundId = "lobby.unlock.resonance.rise";

    // 연출이 멈추더라도 입력이 계속 막혀 있지 않도록 하는 한계 시간입니다.
    private const float SceneRevealTimeout = 15f;
    private const float PlayTimeout = 12f;
    private const int InputBlockerSortingOrder = 20000;

    private static LobbyUnlockCinematic instance;

    private LobbyFeature playing = LobbyFeature.None;
    private bool craftingRevealed;
    private Action finished;
    private float deadline;

    private GameObject inputBlocker;
    private bool cameraCaptured;
    private Vector2 zoomCenter;
    private GameObject spawnedVfx;
    private Vector3 crystalOffset;
    private SpriteMaskInteraction crystalMaskInteraction;
    private Vector3[] itemRestPositions = Array.Empty<Vector3>();

    public static bool IsPlaying => instance != null && instance.playing != LobbyFeature.None;

    /// <summary>해금은 되었지만 아직 등장 연출을 보여 주지 않았으면 true입니다.</summary>
    public static bool IsRevealPending(LobbyFeature feature)
    {
        if (instance == null)
            return false;
        if (instance.playing == feature && feature != LobbyFeature.None)
            return true;
        if (feature != LobbyFeature.Crafting || instance.craftingRevealed)
            return false;

        LobbyRuntimeData lobby = DataManager.Instance?.LobbyRuntimeStore?.Get();
        return lobby != null && (lobby.PendingCoreDebrief || lobby.PendingCraftingNotice);
    }

    /// <summary>연출을 시작합니다. 시작할 수 없으면 false를 반환하며 onFinished는 호출하지 않습니다.</summary>
    public static bool TryPlay(LobbyFeature feature, Action onFinished = null)
    {
        return instance != null && instance.Begin(feature, onFinished);
    }

    private void Awake()
    {
        itemRestPositions = new Vector3[craftingItems.Length];
        for (int i = 0; i < craftingItems.Length; i++)
            if (craftingItems[i] != null)
                itemRestPositions[i] = craftingItems[i].transform.localPosition;
        HideProps();
    }

    private void OnEnable()
    {
        instance = this;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        Cleanup();
        if (instance == this)
            instance = null;
    }

    private void Update()
    {
        if (playing != LobbyFeature.None && Time.unscaledTime > deadline)
        {
            Debug.LogWarning("[LobbyUnlockCinematic] The cinematic took too long and was ended.", this);
            StopAllCoroutines();
            Finish();
        }
    }

    private bool Begin(LobbyFeature feature, Action onFinished)
    {
        if (playing != LobbyFeature.None || !isActiveAndEnabled)
            return false;
        if (feature != LobbyFeature.Crafting && feature != LobbyFeature.Resonance)
            return false;
        if (targetCamera == null)
            targetCamera = Camera.main;
        if (targetCamera == null)
            return false;

        playing = feature;
        finished = onFinished;
        deadline = Time.unscaledTime + SceneRevealTimeout + PlayTimeout;
        LobbyPositionModalInputBlocker.Block(this);
        CameraMouseParallaxController.BeginUiPanelPause();
        ShowInputBlocker();
        StartCoroutine(PlayRoutine());
        return true;
    }

    private IEnumerator PlayRoutine()
    {
        // 장면 전환 화면이 완전히 열린 다음에 시작합니다.
        yield return null;
        while (IsSceneHidden())
            yield return null;
        deadline = Time.unscaledTime + PlayTimeout;

        bool crafting = playing == LobbyFeature.Crafting;
        CaptureCamera(crafting ? craftingFocus : resonanceFocus);
        if (crafting)
            PrepareCrafting();
        else
            PrepareResonance();
        yield return new WaitForSecondsRealtime(0.25f);

        PlaySfx(cameraSoundId);
        yield return MoveCamera(0f, 1f, zoomInDuration);

        if (crafting)
            yield return RevealItems();
        else
            yield return RevealResonance();

        yield return new WaitForSecondsRealtime(holdDuration);
        yield return MoveCamera(1f, 0f, zoomOutDuration);
        Finish();
    }

    private static bool IsSceneHidden()
    {
        return (SceneFlowManager.Instance != null && SceneFlowManager.Instance.IsLoading) ||
               (CanvasMaterialSceneTransition.Instance != null && CanvasMaterialSceneTransition.Instance.IsPlaying);
    }

    // 확대한 화면이 원래 화면 밖을 비추지 않는 범위에서 대상 쪽으로 중심을 옮깁니다.
    private void CaptureCamera(Transform focus)
    {
        Vector3 viewport = focus != null
            ? targetCamera.WorldToViewportPoint(focus.position)
            : new Vector3(0.5f, 0.5f, 0f);
        float limit = 1f - 1f / zoomScale;
        zoomCenter = new Vector2(
            Mathf.Clamp(viewport.x * 2f - 1f, -limit, limit),
            Mathf.Clamp(viewport.y * 2f - 1f, -limit, limit));
        cameraCaptured = true;
    }

    private IEnumerator MoveCamera(float from, float to, float duration)
    {
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            ApplyCamera(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration)));
            yield return null;
        }

        ApplyCamera(to);
    }

    // 카메라를 옮기거나 돌리면 깊이가 다른 배경 그림끼리 어긋나므로,
    // 카메라는 그대로 두고 완성된 화면을 확대하듯 투영만 바꿉니다.
    private void ApplyCamera(float ratio)
    {
        targetCamera.ResetProjectionMatrix();
        if (ratio <= 0f)
            return;

        float scale = Mathf.Lerp(1f, zoomScale, ratio);
        // 확대 도중에도 가장자리가 보이지 않도록 중심 이동을 배율에 맞춥니다.
        float limit = zoomScale > 1f ? (1f - 1f / scale) / (1f - 1f / zoomScale) : 0f;
        Matrix4x4 zoom = Matrix4x4.identity;
        zoom.m00 = scale;
        zoom.m11 = scale;
        zoom.m03 = -scale * zoomCenter.x * limit;
        zoom.m13 = -scale * zoomCenter.y * limit;
        targetCamera.projectionMatrix = zoom * targetCamera.projectionMatrix;
    }

    private void PrepareCrafting()
    {
        for (int i = 0; i < craftingItems.Length; i++)
            SetItemSlide(i, 0f);
        if (craftingItemRoot != null)
            craftingItemRoot.SetActive(true);
    }

    private IEnumerator RevealItems()
    {
        float total = itemInterval * Mathf.Max(0, craftingItems.Length - 1) + itemSlideDuration;
        int landed = 0;
        for (float elapsed = 0f; landed < craftingItems.Length; elapsed += Time.unscaledDeltaTime)
        {
            for (int i = landed; i < craftingItems.Length; i++)
            {
                float ratio = (Mathf.Min(elapsed, total) - itemInterval * i) / itemSlideDuration;
                SetItemSlide(i, ratio);
                if (i == landed && ratio >= 0.999f)
                {
                    landed++;
                    PlaySfx(itemSoundId);
                }
            }
            yield return null;
        }

        PlaySfx(craftingCompleteSoundId);
    }

    // ratio 0은 마스크 바로 아래, 1은 제자리입니다.
    private void SetItemSlide(int index, float ratio)
    {
        SpriteRenderer item = craftingItems[index];
        if (item == null || item.sprite == null)
            return;

        float eased = 1f - Mathf.Pow(1f - Mathf.Clamp01(ratio), 3f);
        float height = item.sprite.bounds.size.y * item.transform.localScale.y;
        item.transform.localPosition = itemRestPositions[index] + Vector3.down * (height * (1f - eased));
    }

    private void PrepareResonance()
    {
        SetOverlayAlpha(0f);
        if (resonanceGemOverlay != null)
            resonanceGemOverlay.enabled = true;
    }

    private IEnumerator RevealResonance()
    {
        PlaySfx(resonanceBurstSoundId);
        if (resonanceVfxPrefab != null && resonanceVfxAnchor != null)
        {
            spawnedVfx = Instantiate(resonanceVfxPrefab, resonanceVfxAnchor);
            Destroy(spawnedVfx, resonanceVfxLifetime);
        }

        for (float elapsed = 0f; elapsed < gemFadeDuration; elapsed += Time.unscaledDeltaTime)
        {
            SetOverlayAlpha(elapsed / gemFadeDuration);
            yield return null;
        }
        SetOverlayAlpha(1f);

        if (resonanceCrystal == null)
            yield break;

        PlaySfx(resonanceRiseSoundId);
        crystalMaskInteraction = resonanceCrystal.maskInteraction;
        if (resonanceCrystalMask != null)
        {
            resonanceCrystalMask.SetActive(true);
            resonanceCrystal.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        }
        SetCrystalOffset(Vector3.down * crystalRiseDistance);
        resonanceCrystal.enabled = true;

        for (float elapsed = 0f; elapsed < crystalRiseDuration; elapsed += Time.unscaledDeltaTime)
        {
            float remaining = Mathf.Pow(1f - elapsed / crystalRiseDuration, 3f);
            SetCrystalOffset(Vector3.down * (crystalRiseDistance * remaining));
            yield return null;
        }
        ReleaseCrystal();
    }

    // UIVerticalFloat도 같은 위치를 움직이므로 절대 좌표 대신 변화량만 더합니다.
    private void SetCrystalOffset(Vector3 offset)
    {
        resonanceCrystal.transform.localPosition += offset - crystalOffset;
        crystalOffset = offset;
    }

    private void ReleaseCrystal()
    {
        if (resonanceCrystalMask == null || !resonanceCrystalMask.activeSelf)
        {
            if (resonanceCrystal != null && crystalOffset != Vector3.zero)
                SetCrystalOffset(Vector3.zero);
            return;
        }

        SetCrystalOffset(Vector3.zero);
        resonanceCrystal.maskInteraction = crystalMaskInteraction;
        resonanceCrystalMask.SetActive(false);
    }

    private void SetOverlayAlpha(float alpha)
    {
        if (resonanceGemOverlay == null)
            return;

        Color color = resonanceGemOverlay.color;
        color.a = Mathf.Clamp01(alpha);
        resonanceGemOverlay.color = color;
    }

    private void Finish()
    {
        Action callback = finished;
        Cleanup();
        callback?.Invoke();
    }

    private void Cleanup()
    {
        if (playing == LobbyFeature.None)
            return;

        LobbyFeature completed = playing;
        playing = LobbyFeature.None;
        finished = null;

        if (cameraCaptured && targetCamera != null)
            ApplyCamera(0f);
        cameraCaptured = false;

        if (completed == LobbyFeature.Crafting)
            craftingRevealed = true;
        else
            ReleaseCrystal();

        // 평소 모습을 먼저 해금 상태로 바꾼 뒤 연출용 그림을 숨겨 깜빡임을 막습니다.
        LobbyFeatureUnlockVisual visual = completed == LobbyFeature.Crafting ? craftingVisual : resonanceVisual;
        if (visual != null)
            visual.ApplyImmediately();
        HideProps();

        if (inputBlocker != null)
            inputBlocker.SetActive(false);
        CameraMouseParallaxController.EndUiPanelPause();
        LobbyPositionModalInputBlocker.Unblock(this);
    }

    private void HideProps()
    {
        if (craftingItemRoot != null)
            craftingItemRoot.SetActive(false);
        if (resonanceGemOverlay != null)
            resonanceGemOverlay.enabled = false;
        if (resonanceCrystalMask != null)
            resonanceCrystalMask.SetActive(false);
    }

    private void ShowInputBlocker()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        if (inputBlocker == null)
        {
            inputBlocker = new GameObject("UnlockCinematicInputBlocker",
                typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
            inputBlocker.transform.SetParent(transform, false);
            Canvas canvas = inputBlocker.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = InputBlockerSortingOrder;
            inputBlocker.GetComponent<Image>().color = Color.clear;
        }

        inputBlocker.SetActive(true);
    }

    private static void PlaySfx(string soundId)
    {
        if (!string.IsNullOrWhiteSpace(soundId) && AudioManager.Instance != null)
            AudioManager.Instance.PlaySfx(soundId);
    }
}
