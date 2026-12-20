using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Relic.Gameplay.Monster;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleDamageTextPopupUI : MonoBehaviour
{
    public enum PopupType
    {
        Damage,
        CostRecovery,
        ArmorGain,
        PoisonDamage,
        UniqueResource,
        HealthRecovery,
        HealthLoss,
        StatusChange,
        RelicActivation
    }
    private const string AutoInstanceName = "BattleDamageTextPopupUI_Auto";
    private const float QueuedChangeFadeDuration = 0.12f;

    [Header("Canvas")]
    [SerializeField] private Canvas targetCanvas;
    [SerializeField] private RectTransform canvasRect;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private Camera uiCamera;
    private Canvas battleOverlayCanvas;

    [Header("Popup Position")]
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 1.15f, 0f);
    [SerializeField] private Vector2 randomScreenOffset = new Vector2(26f, 12f);
    [SerializeField] private Vector2 randomDisappearCanvasOffset = new Vector2(12f, 8f);
    [SerializeField] private float holdDuration = 0.3f;
    [SerializeField] private float duration = 0.55f;
    [SerializeField] private float upwardCanvasMove = 18f;
    [SerializeField, Min(0f)] private float screenEdgePadding = 12f;
    [SerializeField, Min(0f)] private float hudPopupGap = 8f;

    [Header("Popup Timing")]
    [Tooltip("HUD가 먼저 보인 뒤 팝업이 시작되기까지의 지연 시간입니다.")]
    [SerializeField, Min(0f)] private float popupStartDelay = 0.12f;
    [Tooltip("자원 및 상태효과 팝업의 최소 표시 시작 간격입니다.")]
    [SerializeField, Min(0f)] private float recoveryPopupInterval = 0.3f;
    [Tooltip("전투 중 자원 및 상태효과 획득·소모 팝업 전체에 적용할 크기 배율입니다.")]
    [SerializeField, Min(0.01f)] private float effectChangePopupScale = 0.8f;

    [Header("Popup Movement")]
    [SerializeField] private Vector2 horizontalCanvasMoveRange = new Vector2(-34f, 34f);
    [SerializeField] private float arcCanvasHeight = 20f;

    [Header("Digit Images")]
    [Tooltip("Assign digit sprites in order. Element 0 = digit 0, Element 1 = digit 1, ... Element 9 = digit 9.")]
    [SerializeField] private Sprite[] digitSprites = new Sprite[10];
    [SerializeField] private Vector2 digitSize = new Vector2(52f, 72f);
    [SerializeField] private float digitVisualScaleMultiplier = 1.5f;
    [SerializeField] private float digitSpacing = -4f;
    [SerializeField] private Color digitColor = new Color32(187, 187, 187, 255);
    [SerializeField] private bool preserveDigitAspect = true;
    [SerializeField] private bool useNativeDigitSize = false;
    [SerializeField] private float startScale = 1f;
    [SerializeField] private float endScale = 0.68f;

    [Header("Recovery Icons")]
    [Tooltip("체력 회복 숫자 앞에 표시할 아이콘입니다.")]
    [SerializeField] private Sprite healthRecoveryIcon;
    [Tooltip("마나 회복 숫자 앞에 표시할 아이콘입니다.")]
    [SerializeField] private Sprite costRecoveryIcon;
    [Tooltip("카르마 회복 숫자 앞에 표시할 아이콘입니다.")]
    [SerializeField] private Sprite uniqueResourceIcon;
    [Tooltip("방어도 획득 숫자 앞에 표시할 아이콘입니다.")]
    [SerializeField] private Sprite armorGainIcon;
    [SerializeField] private Vector2 recoveryIconSize = new Vector2(52f, 52f);
    [SerializeField] private float recoveryPrefixSpacing = 2f;

    [Header("Text Fallback")]
    [Tooltip("Use temporary text popup when one or more digit sprites are missing.")]
    [SerializeField] private bool useTextFallbackWhenDigitMissing = true;
    [SerializeField] private float startFontSize = 72f;
    [SerializeField] private float endFontSize = 38f;
    [SerializeField] private Color damageColor = new Color32(0xB5, 0x3D, 0x45, 0xFF);
    [SerializeField] private Color costRecoveryColor = new Color32(50, 111, 197, 255);
    [SerializeField] private Color armorGainColor = new Color32(255, 255, 255, 255);
    [SerializeField] private Color poisonDamageColor = new Color32(25, 197, 36, 255);
    [SerializeField] private Color uniqueResourceColor = new Color32(255, 255, 255, 255);
    [SerializeField] private Color healthRecoveryColor = new Color32(208, 53, 53, 255);
    [SerializeField] private float straightUpCanvasMove = 30f;
    [SerializeField] private float armorUpCanvasMove = 16f;
    [SerializeField] private float poisonDownCanvasMove = 28f;
    [SerializeField] private bool useBoldText = true;

    private sealed class RecoveryPopupRequest
    {
        public string Value;
        public PopupType PopupType;
        public Sprite Icon;
        public Color? IconTint;
        public SharedRecoveryGroup SharedGroup;
    }

    private sealed class TargetPopupQueue
    {
        public readonly Queue<RecoveryPopupRequest> Requests = new();
        public Coroutine Playback;
    }

    private sealed class SharedRecoveryGroup
    {
        public int RemainingTargets;
        public int PlaybackFrame;
    }

    public static event System.Action<Transform, int> DamageFeedbackRequested;
    public static event System.Action PresentationCleared;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetFeedbackEvents()
    {
        DamageFeedbackRequested = null;
        PresentationCleared = null;
    }

    private static BattleDamageTextPopupUI instance;
    private readonly Dictionary<Transform, TargetPopupQueue> recoveryPopupQueues = new();
    private readonly HashSet<GameObject> activePopupObjects = new();
    private bool recoverySequenceHeld;

    private void Awake()
    {
        if (instance != null && instance != this)
            return;

        instance = this;
        EnsureReferences();
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    public static void ClearBattlePresentation(bool preserveQueuedChanges = false)
    {
        PresentationCleared?.Invoke();
        if (instance == null)
            return;

        if (preserveQueuedChanges)
        {
            EndRecoveryPopupSequence();
            return;
        }

        instance.StopAllCoroutines();
        instance.recoveryPopupQueues.Clear();
        instance.recoverySequenceHeld = false;

        foreach (GameObject popupObject in instance.activePopupObjects)
        {
            if (popupObject != null)
                Destroy(popupObject);
        }

        instance.activePopupObjects.Clear();
        instance.UseBattleCanvas();
    }

    public static IEnumerator WaitForQueuedChanges()
    {
        while (instance != null && instance.recoveryPopupQueues.Count > 0)
            yield return null;
    }

    public static void Show(Transform target, int damage, bool showPopup = true)
    {
        if (target == null || damage < 0)
            return;

        if (damage > 0) DamageFeedbackRequested?.Invoke(target, damage);
        if (!showPopup)
            return;

        BattleDamageTextPopupUI popup = GetOrCreateInstance();

        if (popup == null)
            return;

        popup.UseBattleCanvas();
        popup.ShowAfterDelay(target, damage, PopupType.Damage);
    }

    internal static void ShowDamageWithArmorLoss(Transform target, int hpDamage, int armorLoss, bool showPopup = true)
    {
        ShowArmorLoss(target, armorLoss, playDamageFeedback: hpDamage == 0);
        if (hpDamage > 0 || armorLoss == 0)
            Show(target, hpDamage, showPopup);
    }

    public static void ShowCostRecovery(Transform target, int value)
    {
        ShowTyped(target, value, PopupType.CostRecovery);
    }

    public static void ShowPartyCostRecovery(IReadOnlyDictionary<string, int> increases)
    {
        if (increases.Count == 0)
            return;

        BattleDamageTextPopupUI popup = GetOrCreateInstance();
        if (popup == null)
            return;

        popup.UseBattleCanvas();
        var group = new SharedRecoveryGroup();
        foreach (BattleCharacter character in FindObjectsByType<BattleCharacter>(FindObjectsSortMode.None))
        {
            if (character == null || string.IsNullOrEmpty(character.CharacterId) ||
                !increases.TryGetValue(character.CharacterId, out int amount) || amount <= 0)
                continue;

            group.RemainingTargets++;
            popup.QueueRecoveryPopup(character.transform, amount.ToString(CultureInfo.InvariantCulture),
                PopupType.CostRecovery, null, group);
        }
    }

    public static void ShowArmorGain(Transform target, int value)
    {
        ShowTyped(target, value, PopupType.ArmorGain);
    }

    public static void ShowArmorGain(string characterId, int value)
    {
        if (value > 0)
            ShowArmorGain(FindCharacterTarget(characterId), value);
    }

    public static void ShowPoisonDamage(Transform target, int value)
    {
        ShowTyped(target, value, PopupType.PoisonDamage);
    }

    public static void ShowHealthRecovery(Transform target, int value)
    {
        ShowTyped(target, value, PopupType.HealthRecovery);
    }

    public static void ShowHealthLoss(Transform target, int value)
    {
        ShowTyped(target, value, PopupType.HealthLoss);
    }


    public static void ShowEventHealthRecovery(Transform target, int value, Canvas preferredCanvas, float fontSize)
    {
        if (target == null || value <= 0)
            return;

        BattleDamageTextPopupUI popup = GetOrCreateInstance();
        if (popup == null)
            return;

        popup.UsePreferredCanvas(preferredCanvas);
        popup.ShowCustomTextInternal(target, GameLocalization.Get("common.hp", "생명력") + " +" + value, PopupType.HealthRecovery, fontSize);
    }

    // Rest room: use the character prefab origin rather than collider/renderer bounds.
    // The offset is expressed in world units and can be adjusted in RestRoomController.
    public static void ShowRestHealthRecovery(Transform character, int value, Canvas preferredCanvas,
        float fontSize, Vector3 worldOffsetFromCharacter)
    {
        if (character == null || value <= 0)
            return;

        BattleDamageTextPopupUI popup = GetOrCreateInstance();
        if (popup == null)
            return;

        popup.UsePreferredCanvas(preferredCanvas);
        popup.EnsureReferences();
        if (popup.canvasRect == null)
            return;

        if (popup.worldCamera == null)
            popup.worldCamera = Camera.main;
        if (popup.worldCamera == null)
            return;

        Vector3 worldPosition = character.position + worldOffsetFromCharacter;
        Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(popup.worldCamera, worldPosition);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                popup.canvasRect, screenPosition, popup.uiCamera, out Vector2 canvasPosition))
            return;

        // Do not follow collider bounds while animating; the position is fixed
        // at the character prefab's authored origin plus the configured offset.
        popup.ShowCustomTextPopup(null, Vector2.zero, canvasPosition,
            GameLocalization.Get("common.hp", "생명력") + " +" + value, PopupType.HealthRecovery, fontSize);
    }

    public static void ShowEventHealthLoss(Transform target, int value, Canvas preferredCanvas, float fontSize)
    {
        if (target == null || value <= 0)
            return;

        BattleDamageTextPopupUI popup = GetOrCreateInstance();
        if (popup == null)
            return;

        popup.UsePreferredCanvas(preferredCanvas);
        popup.ShowCustomTextInternal(target, GameLocalization.Get("common.hp", "생명력") + " -" + value, PopupType.Damage, fontSize);
    }

    public static void ShowEventManaRegenGain(Transform target, int value, Canvas preferredCanvas, float fontSize)
    {
        if (target == null || value <= 0)
            return;

        BattleDamageTextPopupUI popup = GetOrCreateInstance();
        if (popup == null)
            return;

        popup.UsePreferredCanvas(preferredCanvas);
        popup.ShowCustomTextInternal(target, GameLocalization.Get("common.recovery", "마나재생량") + " +" + value, PopupType.CostRecovery, fontSize);
    }

    public static void ShowEventMaxHealthGain(Transform target, int value, Canvas preferredCanvas, float fontSize)
    {
        if (target == null || value <= 0)
            return;

        BattleDamageTextPopupUI popup = GetOrCreateInstance();
        if (popup == null)
            return;

        popup.UsePreferredCanvas(preferredCanvas);
        popup.ShowCustomTextInternal(target, GameLocalization.Get("data.effect.e_max_hp.name", "최대 HP") + " +" + value, PopupType.HealthRecovery, fontSize);
    }

    private static string GetLocalizedMaxManaLabel()
    {
        string mana = GameLocalization.Get("common.mana", "마나");
        string localeCode = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale?.Identifier.Code;
        return string.Equals(localeCode, "ko", System.StringComparison.OrdinalIgnoreCase)
            ? "최대 " + mana : "Max " + mana;
    }

    public static void ShowEventMaxManaGain(Transform target, int value, Canvas preferredCanvas, float fontSize)
    {
        if (target == null || value <= 0)
            return;

        BattleDamageTextPopupUI popup = GetOrCreateInstance();
        if (popup == null)
            return;

        popup.UsePreferredCanvas(preferredCanvas);
        popup.ShowCustomTextInternal(target, GetLocalizedMaxManaLabel() + " +" + value, PopupType.CostRecovery, fontSize);
    }

    public static void ShowUniqueResource(Transform target, string resourceName, int value)
    {
        // resourceName은 기존 호출부 호환을 위해 유지합니다.
        // 전투 팝업에는 명칭을 쓰지 않고 아이콘 + "+숫자"만 표시합니다.
        ShowTyped(target, value, PopupType.UniqueResource);
    }

    public static void ShowUniqueResource(Transform target, string resourceName, float value)
    {
        if (value > 0f)
            QueueBattleChange(target, value.ToString("0.#", CultureInfo.InvariantCulture), PopupType.UniqueResource);
    }

    public static void ShowCostRecovery(string characterId, int value)
    {
        if (value > 0)
            ShowCostRecovery(FindCharacterTarget(characterId), value);
    }

    public static void ShowArmorLoss(Transform target, int amount, bool playDamageFeedback = false)
    {
        if (target == null || amount <= 0)
            return;

        if (playDamageFeedback)
            DamageFeedbackRequested?.Invoke(target, amount);

        ShowSignedChange(target, -amount, PopupType.ArmorGain);
    }

    public static void ShowKarmaRecovery(string characterId, float amount)
    {
        if (amount > 0f)
            ShowUniqueResource(FindCharacterTarget(characterId), null, amount);
    }

    public static void ShowStatusChange(Transform target, string effectId, int delta)
        => TryShowStatusChange(target, effectId, delta);

    public static bool TryShowStatusChange(Transform target, string effectId, int delta)
    {
        if (target == null || delta == 0 ||
            string.IsNullOrWhiteSpace(effectId))
            return false;

        DataManager manager = DataManager.Instance;
        var iconDatabase = manager?.StatusEffectIconDatabase;
        if (iconDatabase == null ||
            (!iconDatabase.TryGetIcon(effectId, out Sprite icon) &&
             !iconDatabase.TryGetTypeIcon(effectId, manager.EffectDatabase, out icon)))
            return false;

        Color iconTint = iconDatabase.GetIconColor(effectId, manager.EffectDatabase, isMonsterInnateTrait: false);
        return ShowSignedChange(target, delta, PopupType.StatusChange, icon, iconTint);
    }

    public static void ShowRelicActivation(string characterId, Sprite icon)
    {
        if (icon != null)
            QueueBattleChange(FindCharacterTarget(characterId), string.Empty, PopupType.RelicActivation, icon);
    }

    public static void ShowCharacterStatusChange(string characterId, string effectId, int delta)
    {
        if (delta != 0)
            ShowStatusChange(FindCharacterTarget(characterId), effectId, delta);
    }

    public static void ShowMonsterStatusChange(string runtimeId, string effectId, int delta)
    {
        if (delta == 0 || string.IsNullOrWhiteSpace(runtimeId))
            return;

        foreach (MonsterUnit monster in FindObjectsByType<MonsterUnit>(FindObjectsSortMode.None))
        {
            if (monster != null && monster.RuntimeData?.RuntimeId == runtimeId)
            {
                ShowStatusChange(monster.transform, effectId, delta);
                return;
            }
        }
    }

    private static Transform FindCharacterTarget(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            return null;

        foreach (BattleCharacter character in FindObjectsByType<BattleCharacter>(FindObjectsSortMode.None))
        {
            if (character != null && character.CharacterId == characterId)
                return character.transform;
        }

        return null;
    }

    private static bool ShowSignedChange(Transform target, int delta, PopupType popupType,
        Sprite icon = null, Color? iconTint = null)
    {
        return delta != 0 &&
               QueueBattleChange(target, delta.ToString(CultureInfo.InvariantCulture), popupType, icon, iconTint);
    }

    private static bool QueueBattleChange(Transform target, string value, PopupType popupType,
        Sprite icon = null, Color? iconTint = null)
    {
        if (target == null)
            return false;

        BattleDamageTextPopupUI popup = GetOrCreateInstance();
        if (popup == null)
            return false;

        popup.UseBattleCanvas();
        popup.QueueRecoveryPopup(target, value, popupType, icon, iconTint: iconTint);
        return true;
    }

    private static void ShowTyped(Transform target, int value, PopupType popupType)
    {
        if (target == null || value <= 0)
            return;

        if (popupType != PopupType.PoisonDamage)
        {
            ShowSignedChange(target, value, popupType);
            return;
        }

        BattleDamageTextPopupUI popup = GetOrCreateInstance();
        if (popup == null)
            return;

        popup.UseBattleCanvas();
        popup.ShowAfterDelay(target, value, popupType);
    }

    public static void BeginRecoveryPopupSequence()
    {
        BattleDamageTextPopupUI popup = GetOrCreateInstance();
        if (popup == null)
            return;

        popup.recoverySequenceHeld = true;
    }

    public static void EndRecoveryPopupSequence()
    {
        if (instance == null)
            return;

        instance.recoverySequenceHeld = false;
        foreach (var entry in instance.recoveryPopupQueues)
            instance.StartRecoveryQueueIfNeeded(entry.Key, entry.Value);
    }

    private void ShowAfterDelay(Transform target, int value, PopupType popupType)
    {
        ShowTargetHudImmediately(target);
        StartCoroutine(ShowAfterDelayRoutine(target, value, popupType));
    }

    private IEnumerator ShowAfterDelayRoutine(Transform target, int value, PopupType popupType)
    {
        if (popupStartDelay > 0f)
            yield return new WaitForSecondsRealtime(popupStartDelay);

        if (target != null)
            ShowInternal(target, value, popupType);
    }

    public static void PrepareTargetHud(Transform target)
    {
        ShowTargetHudImmediately(target);
    }

    private static void ShowTargetHudImmediately(Transform target)
    {
        if (target == null)
            return;

        BattleCharacter player = target.GetComponentInParent<BattleCharacter>();
        if (player != null)
        {
            BattleCharacterHUDController controller = BattleCharacterHUDController.Instance;
            if (controller != null)
                controller.ShowCharacterHudForEffect(player);

            return;
        }

        MonsterUnit monster = target.GetComponentInParent<MonsterUnit>();
        if (monster != null)
            monster.ShowTemporaryHUDForEffect();
    }

    private void QueueRecoveryPopup(Transform target, string value, PopupType popupType, Sprite icon,
        SharedRecoveryGroup sharedGroup = null, Color? iconTint = null)
    {
        if (!recoveryPopupQueues.TryGetValue(target, out TargetPopupQueue queue))
        {
            queue = new TargetPopupQueue();
            recoveryPopupQueues.Add(target, queue);
        }

        queue.Requests.Enqueue(new RecoveryPopupRequest
        {
            Value = value,
            PopupType = popupType,
            Icon = icon,
            IconTint = iconTint,
            SharedGroup = sharedGroup
        });
        StartRecoveryQueueIfNeeded(target, queue);
    }

    private void StartRecoveryQueueIfNeeded(Transform target, TargetPopupQueue queue)
    {
        if (recoverySequenceHeld || queue.Playback != null || queue.Requests.Count == 0)
            return;

        queue.Playback = StartCoroutine(PlayRecoveryPopupQueueRoutine(target, queue));
    }

    private IEnumerator PlayRecoveryPopupQueueRoutine(Transform target, TargetPopupQueue queue)
    {
        // Let all results from the current combat frame join their queues before playback.
        yield return null;

        while (!recoverySequenceHeld && queue.Requests.Count > 0)
        {
            RecoveryPopupRequest request = queue.Requests.Dequeue();
            if (target != null)
            {
                ShowTargetHudImmediately(target);
                if (popupStartDelay > 0f)
                    yield return new WaitForSecondsRealtime(popupStartDelay);
            }

            if (request.SharedGroup != null)
            {
                yield return WaitForSharedRecoveryGroup(request.SharedGroup);
                ShowTargetHudImmediately(target);
            }

            if (target == null)
                continue;

            ShowInternal(target, request.Value, request.PopupType, request.Icon, request.IconTint);

            float interval = Mathf.Max(recoveryPopupInterval, holdDuration + Mathf.Min(duration, QueuedChangeFadeDuration));
            if (interval > 0f)
                yield return new WaitForSecondsRealtime(interval);
            else
                yield return null;
        }

        queue.Playback = null;
        if (queue.Requests.Count == 0)
            recoveryPopupQueues.Remove(target);
    }

    private static IEnumerator WaitForSharedRecoveryGroup(SharedRecoveryGroup group)
    {
        // Each participant reaches the shared recovery after its own older results.
        group.RemainingTargets--;
        if (group.RemainingTargets == 0)
            group.PlaybackFrame = Time.frameCount + 1;

        while (group.RemainingTargets > 0 || Time.frameCount < group.PlaybackFrame)
            yield return null;
    }

    private void ShowCustomTextInternal(Transform target, string message, PopupType popupType, float fontSize = -1f)
    {
        EnsureReferences();

        if (targetCanvas == null || canvasRect == null || string.IsNullOrWhiteSpace(message))
            return;

        Vector2 screenOffset = GetRandomScreenOffset();

        if (!TryGetCanvasPosition(target, screenOffset, out Vector2 anchoredPosition))
            return;

        ShowCustomTextPopup(target, screenOffset, anchoredPosition, message, popupType, fontSize);
    }

    private static BattleDamageTextPopupUI GetOrCreateInstance()
    {
        if (instance != null && instance.gameObject.activeInHierarchy)
            return instance;

        instance = FindFirstObjectByType<BattleDamageTextPopupUI>(FindObjectsInactive.Include);

        if (instance != null)
        {
            BattleUiGroups.Show(instance.gameObject);
            instance.EnsureReferences();
            return instance;
        }

        GameObject go = new GameObject(AutoInstanceName);
        instance = go.AddComponent<BattleDamageTextPopupUI>();
        instance.EnsureReferences();
        return instance;
    }

    private void UsePreferredCanvas(Canvas preferredCanvas)
    {
        if (preferredCanvas == null || !preferredCanvas.gameObject.activeInHierarchy)
        {
            EnsureReferences();
            return;
        }

        targetCanvas = preferredCanvas;
        canvasRect = targetCanvas.GetComponent<RectTransform>();
        uiCamera = targetCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : targetCanvas.worldCamera;
    }

    private void UseBattleCanvas()
    {
        Canvas battleCanvas = FindBattleCanvas();
        battleOverlayCanvas = GetOrCreateBattleOverlayCanvas(battleCanvas);

        if (battleOverlayCanvas == null)
        {
            EnsureReferences();
            return;
        }

        targetCanvas = battleOverlayCanvas;
        canvasRect = targetCanvas.GetComponent<RectTransform>();
        uiCamera = null;
    }

    private Canvas GetOrCreateBattleOverlayCanvas(Canvas sourceCanvas)
    {
        if (battleOverlayCanvas != null)
            return battleOverlayCanvas;

        GameObject existing = GameObject.Find("BattleDamageTextOverlayCanvas");
        if (existing != null)
        {
            battleOverlayCanvas = existing.GetComponent<Canvas>();
            if (battleOverlayCanvas != null)
                return battleOverlayCanvas;
        }

        GameObject go = new GameObject("BattleDamageTextOverlayCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 30000;

        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        CanvasScaler sourceScaler = sourceCanvas != null
            ? sourceCanvas.GetComponent<CanvasScaler>()
            : null;

        if (sourceScaler != null)
        {
            scaler.uiScaleMode = sourceScaler.uiScaleMode;
            scaler.referenceResolution = sourceScaler.referenceResolution;
            scaler.screenMatchMode = sourceScaler.screenMatchMode;
            scaler.matchWidthOrHeight = sourceScaler.matchWidthOrHeight;
            scaler.referencePixelsPerUnit = sourceScaler.referencePixelsPerUnit;
        }
        else
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        battleOverlayCanvas = canvas;
        return battleOverlayCanvas;
    }

    private void EnsureReferences()
    {
        if (worldCamera == null)
            worldCamera = Camera.main;

        if (targetCanvas == null || !targetCanvas.gameObject.activeInHierarchy)
            targetCanvas = FindBattleCanvas();

        if (targetCanvas == null)
            targetCanvas = CreateFallbackCanvas();

        if (targetCanvas != null && canvasRect != targetCanvas.GetComponent<RectTransform>())
            canvasRect = targetCanvas.GetComponent<RectTransform>();

        if (targetCanvas != null && targetCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            uiCamera = null;
        else if (uiCamera == null && targetCanvas != null)
            uiCamera = targetCanvas.worldCamera;
    }

    private Canvas FindBattleCanvas()
    {
        Canvas owner = GetComponentInParent<Canvas>();
        if (owner != null && owner.isActiveAndEnabled)
            return owner.rootCanvas;

        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        for (int i = 0; i < canvases.Length; i++)
        {
            if (canvases[i] == null)
                continue;

            if (canvases[i].name == "BattleHUDCanvas")
                return canvases[i];
        }

        for (int i = 0; i < canvases.Length; i++)
        {
            if (canvases[i] == null)
                continue;

            if (canvases[i].name.Contains("BattleHUD") || canvases[i].name.Contains("HUDCanvas"))
                return canvases[i];
        }

        if (canvases.Length > 0)
            return canvases[0];

        return null;
    }

    private Canvas CreateFallbackCanvas()
    {
        GameObject go = new GameObject("BattleDamageTextCanvas_Auto");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;

        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    private void ShowInternal(Transform target, int damage, PopupType popupType)
    {
        ShowInternal(target, damage.ToString(CultureInfo.InvariantCulture), popupType);
    }

    private void ShowInternal(Transform target, string value, PopupType popupType,
        Sprite icon = null, Color? iconTint = null)
    {
        EnsureReferences();

        if (targetCanvas == null || canvasRect == null)
            return;

        Vector2 screenOffset = IsHudPopup(popupType) ? Vector2.zero : GetRandomScreenOffset();

        if (!TryGetCanvasPosition(target, screenOffset, out Vector2 anchoredPosition))
            return;

        if (IsHudPopup(popupType) || CanUseDigitSprites(value))
            ShowDigitPopup(target, screenOffset, anchoredPosition, value, popupType, icon, iconTint);
        else if (useTextFallbackWhenDigitMissing)
            ShowTextFallbackPopup(target, screenOffset, anchoredPosition, value, popupType);
    }

    private bool CanUseDigitSprites(string value)
    {
        foreach (char character in value)
        {
            if (!HasDigitSprite(character))
                return false;
        }

        return true;
    }

    private bool HasDigitSprite(char character)
    {
        int digit = character - '0';
        return digit >= 0 && digit <= 9 && digitSprites != null &&
               digit < digitSprites.Length && digitSprites[digit] != null;
    }

    private void ShowDigitPopup(Transform target, Vector2 screenOffset, Vector2 anchoredPosition,
        string value, PopupType popupType, Sprite icon, Color? iconTint)
    {
        bool negative = value.Length > 0 && value[0] == '-';
        if (negative)
            value = value.Substring(1);

        bool showPrefix = ShouldShowRecoveryPrefix(popupType);
        icon ??= GetRecoveryIcon(popupType);

        GameObject rootObject = new GameObject("DamageDigit_" + value);
        activePopupObjects.Add(rootObject);
        rootObject.transform.SetParent(canvasRect, false);

        RectTransform rect = rootObject.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = GetDigitPopupSize(value, showPrefix, icon);
        HUDSlot hud = IsHudPopup(popupType) ? GetTargetHud(target) : null;
        float popupScale = GetEffectChangePopupScale(popupType);
        rect.localScale = Vector3.one * (startScale * popupScale);
        anchoredPosition = RefreshTargetCanvasPosition(target, screenOffset, anchoredPosition, hud,
            rect.rect.height * rect.localScale.y);
        rect.anchoredPosition = ClampPopupPosition(rect, anchoredPosition);

        HorizontalLayoutGroup layoutGroup = rootObject.AddComponent<HorizontalLayoutGroup>();
        layoutGroup.childAlignment = TextAnchor.MiddleCenter;
        layoutGroup.spacing = digitSpacing;
        layoutGroup.padding = new RectOffset(0, 0, 0, 0);
        layoutGroup.childControlWidth = false;
        layoutGroup.childControlHeight = false;
        layoutGroup.childForceExpandWidth = false;
        layoutGroup.childForceExpandHeight = false;

        Color popupColor = GetPopupColor(popupType);
        int siblingIndex = 0;

        if (icon != null && (showPrefix || popupType == PopupType.RelicActivation))
            CreateRecoveryIcon(rect, icon, siblingIndex++, iconTint ?? popupColor);

        if (showPrefix)
            CreatePopupGlyph(rect, siblingIndex++, popupColor, negative ? "-" : "+", 0.55f);

        foreach (char character in value)
        {
            if (HasDigitSprite(character))
                CreateDigitImage(rect, character - '0', siblingIndex, popupColor);
            else
                CreatePopupGlyph(rect, siblingIndex, popupColor, character.ToString(), GetGlyphWidth(character));
            siblingIndex++;
        }

        CanvasGroup canvasGroup = rootObject.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        StartCoroutine(AnimateAndDestroy(rect, canvasGroup, target, screenOffset, popupType, hud, popupScale));
    }

    private Vector2 GetEffectiveDigitSize()
    {
        float scale = Mathf.Max(0.01f, digitVisualScaleMultiplier);
        return digitSize * scale;
    }

    private Vector2 GetDigitPopupSize(string value, bool showPrefix, Sprite icon)
    {
        Vector2 digitSize = GetEffectiveDigitSize();
        float width = digitSpacing * Mathf.Max(0, value.Length - 1);
        foreach (char character in value)
            width += digitSize.x * GetGlyphWidth(character);

        if (showPrefix)
            width += digitSize.x * 0.55f + recoveryPrefixSpacing;
        if (icon != null)
            width += recoveryIconSize.x + recoveryPrefixSpacing;

        return new Vector2(Mathf.Max(digitSize.x, width),
            icon != null ? Mathf.Max(digitSize.y, recoveryIconSize.y) : digitSize.y);
    }

    private static float GetGlyphWidth(char character) => character == '.' ? 0.28f : 1f;

    private bool IsHudPopup(PopupType popupType)
    {
        return ShouldShowRecoveryPrefix(popupType) || popupType == PopupType.RelicActivation;
    }

    private float GetEffectChangePopupScale(PopupType popupType)
    {
        return IsHudPopup(popupType) || popupType == PopupType.HealthLoss ? effectChangePopupScale : 1f;
    }

    private bool ShouldShowRecoveryPrefix(PopupType popupType)
    {
        return popupType == PopupType.ArmorGain ||
               popupType == PopupType.CostRecovery ||
               popupType == PopupType.UniqueResource ||
               popupType == PopupType.HealthRecovery ||
               popupType == PopupType.StatusChange;
    }

    private Sprite GetRecoveryIcon(PopupType popupType)
    {
        return popupType switch
        {
            PopupType.ArmorGain => armorGainIcon,
            PopupType.CostRecovery => costRecoveryIcon,
            PopupType.UniqueResource => uniqueResourceIcon,
            PopupType.HealthRecovery => healthRecoveryIcon,
            PopupType.HealthLoss => healthRecoveryIcon,
            _ => null
        };
    }

    private void CreateRecoveryIcon(RectTransform parent, Sprite iconSprite, int order, Color popupColor)
    {
        GameObject imageObject = new GameObject("RecoveryIcon");
        imageObject.transform.SetParent(parent, false);

        Image image = imageObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.sprite = iconSprite;
        image.color = popupColor;
        image.preserveAspect = true;

        RectTransform imageRect = image.GetComponent<RectTransform>();
        imageRect.sizeDelta = recoveryIconSize;
        imageRect.SetSiblingIndex(order);

        LayoutElement layoutElement = imageObject.AddComponent<LayoutElement>();
        layoutElement.preferredWidth = recoveryIconSize.x;
        layoutElement.preferredHeight = recoveryIconSize.y;
        layoutElement.minWidth = recoveryIconSize.x;
        layoutElement.minHeight = recoveryIconSize.y;
    }

    private void CreatePopupGlyph(RectTransform parent, int order, Color popupColor, string glyph, float widthScale)
    {
        Vector2 effectiveDigitSize = GetEffectiveDigitSize();
        float glyphWidth = effectiveDigitSize.x * widthScale;

        GameObject plusObject = new GameObject("PopupGlyph");
        plusObject.transform.SetParent(parent, false);

        TextMeshProUGUI plusText = plusObject.AddComponent<TextMeshProUGUI>();
        plusText.raycastTarget = false;
        plusText.alignment = TextAlignmentOptions.Center;
        plusText.textWrappingMode = TextWrappingModes.NoWrap;
        plusText.color = popupColor;
        plusText.fontSize = GetEffectiveStartFontSize();
        LocaleTMPFontGuard.SetText(plusText, glyph);

        if (useBoldText)
            plusText.fontStyle = FontStyles.Bold;

        RectTransform plusRect = plusText.GetComponent<RectTransform>();
        plusRect.sizeDelta = new Vector2(glyphWidth, effectiveDigitSize.y);
        plusRect.SetSiblingIndex(order);

        LayoutElement layoutElement = plusObject.AddComponent<LayoutElement>();
        layoutElement.preferredWidth = glyphWidth + recoveryPrefixSpacing;
        layoutElement.preferredHeight = effectiveDigitSize.y;
        layoutElement.minWidth = glyphWidth + recoveryPrefixSpacing;
        layoutElement.minHeight = effectiveDigitSize.y;
    }

    private void CreateDigitImage(RectTransform parent, int digit, int order, Color popupColor)
    {
        GameObject imageObject = new GameObject("Digit_" + digit);
        imageObject.transform.SetParent(parent, false);

        Image image = imageObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.sprite = digitSprites[digit];
        image.color = popupColor;
        image.preserveAspect = preserveDigitAspect;

        RectTransform imageRect = image.GetComponent<RectTransform>();

        if (imageRect != null)
        {
            imageRect.anchorMin = new Vector2(0.5f, 0.5f);
            imageRect.anchorMax = new Vector2(0.5f, 0.5f);
            imageRect.pivot = new Vector2(0.5f, 0.5f);
            imageRect.sizeDelta = GetEffectiveDigitSize();
            imageRect.localScale = Vector3.one;
            imageRect.SetSiblingIndex(order);
        }

        LayoutElement layoutElement = image.GetComponent<LayoutElement>();

        if (layoutElement == null)
            layoutElement = image.gameObject.AddComponent<LayoutElement>();

        Vector2 effectiveDigitSize = GetEffectiveDigitSize();
        layoutElement.preferredWidth = effectiveDigitSize.x;
        layoutElement.preferredHeight = effectiveDigitSize.y;
        layoutElement.minWidth = effectiveDigitSize.x;
        layoutElement.minHeight = effectiveDigitSize.y;

        if (useNativeDigitSize && image.sprite != null)
        {
            image.SetNativeSize();

            if (imageRect != null)
            {
                layoutElement.preferredWidth = imageRect.sizeDelta.x;
                layoutElement.preferredHeight = imageRect.sizeDelta.y;
                layoutElement.minWidth = imageRect.sizeDelta.x;
                layoutElement.minHeight = imageRect.sizeDelta.y;
            }
        }
    }

    private float GetEffectiveStartFontSize()
    {
        return startFontSize * Mathf.Max(0.01f, digitVisualScaleMultiplier);
    }

    private float GetEffectiveEndFontSize()
    {
        return endFontSize * Mathf.Max(0.01f, digitVisualScaleMultiplier);
    }

    private void ShowTextFallbackPopup(Transform target, Vector2 screenOffset, Vector2 anchoredPosition, string damage, PopupType popupType)
    {
        GameObject textObject = new GameObject("DamageText_" + damage);
        activePopupObjects.Add(textObject);
        textObject.transform.SetParent(canvasRect, false);

        RectTransform rect = textObject.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(330f, 165f);
        rect.localScale = Vector3.one * GetEffectChangePopupScale(popupType);
        rect.anchoredPosition = ClampPopupPosition(rect, anchoredPosition);

        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.raycastTarget = false;
        text.alignment = TextAlignmentOptions.Center;
        text.color = GetPopupColor(popupType);
        text.fontSize = GetEffectiveStartFontSize();
        LocaleTMPFontGuard.SetText(text, damage);

        if (useBoldText)
            text.fontStyle = FontStyles.Bold;

        CanvasGroup canvasGroup = textObject.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        StartCoroutine(AnimateTextFallbackAndDestroy(rect, text, canvasGroup, target, screenOffset, popupType));
    }


    private void ShowCustomTextPopup(Transform target, Vector2 screenOffset, Vector2 anchoredPosition, string message, PopupType popupType, float fontSize = -1f)
    {
        GameObject textObject = new GameObject("BattlePopupText_" + message);
        activePopupObjects.Add(textObject);
        textObject.transform.SetParent(canvasRect, false);

        RectTransform rect = textObject.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(420f, 165f);
        rect.anchoredPosition = ClampPopupPosition(rect, anchoredPosition);
        rect.localScale = Vector3.one;

        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.raycastTarget = false;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.color = popupType == PopupType.Damage ? digitColor : GetPopupColor(popupType);
        float popupStartFontSize = fontSize > 0f ? fontSize : GetEffectiveStartFontSize();
        float defaultStartFontSize = Mathf.Max(1f, GetEffectiveStartFontSize());
        float popupEndFontSize = fontSize > 0f
            ? fontSize * (GetEffectiveEndFontSize() / defaultStartFontSize)
            : GetEffectiveEndFontSize();
        text.fontSize = popupStartFontSize;
        LocaleTMPFontGuard.SetText(text, message);

        if (useBoldText)
            text.fontStyle = FontStyles.Bold;

        CanvasGroup canvasGroup = textObject.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        StartCoroutine(AnimateCustomTextAndDestroy(rect, text, canvasGroup, target, screenOffset, popupType, popupStartFontSize, popupEndFontSize));
    }

    private IEnumerator AnimateCustomTextAndDestroy(
        RectTransform rect,
        TMP_Text text,
        CanvasGroup canvasGroup,
        Transform target,
        Vector2 screenOffset,
        PopupType popupType,
        float popupStartFontSize,
        float popupEndFontSize)
    {
        if (rect == null || text == null || canvasGroup == null)
            yield break;

        float holdElapsed = 0f;
        Vector2 targetCanvasPosition = rect.anchoredPosition;
        Vector2 endOffset = GetEndOffset(popupType);

        text.fontSize = popupStartFontSize;
        canvasGroup.alpha = 1f;

        while (holdElapsed < holdDuration)
        {
            holdElapsed += Time.unscaledDeltaTime;
            targetCanvasPosition = RefreshTargetCanvasPosition(target, screenOffset, targetCanvasPosition);
            rect.anchoredPosition = ClampPopupPosition(rect, targetCanvasPosition);
            yield return null;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            targetCanvasPosition = RefreshTargetCanvasPosition(target, screenOffset, targetCanvasPosition);
            text.fontSize = Mathf.Lerp(popupStartFontSize, popupEndFontSize, eased);
            rect.anchoredPosition = ClampPopupPosition(rect, targetCanvasPosition + GetAnimatedOffset(endOffset, eased, popupType));
            canvasGroup.alpha = Mathf.Lerp(1f, 0f, t);
            yield return null;
        }

        activePopupObjects.Remove(rect.gameObject);
        Destroy(rect.gameObject);
    }

    private Vector2 ClampPopupPosition(RectTransform popupRect, Vector2 position)
    {
        if (popupRect == null || canvasRect == null)
            return position;

        Rect canvasBounds = canvasRect.rect;
        Vector3 scale = popupRect.localScale;
        float halfWidth = popupRect.rect.width * Mathf.Abs(scale.x) * 0.5f;
        float halfHeight = popupRect.rect.height * Mathf.Abs(scale.y) * 0.5f;
        float padding = Mathf.Max(0f, screenEdgePadding);

        float minX = canvasBounds.xMin + halfWidth + padding;
        float maxX = canvasBounds.xMax - halfWidth - padding;
        float minY = canvasBounds.yMin + halfHeight + padding;
        float maxY = canvasBounds.yMax - halfHeight - padding;

        if (minX > maxX)
            position.x = canvasBounds.center.x;
        else
            position.x = Mathf.Clamp(position.x, minX, maxX);

        if (minY > maxY)
            position.y = canvasBounds.center.y;
        else
            position.y = Mathf.Clamp(position.y, minY, maxY);

        return position;
    }

    private Vector2 GetRandomScreenOffset()
    {
        return new Vector2(
            Random.Range(-randomScreenOffset.x, randomScreenOffset.x),
            Random.Range(-randomScreenOffset.y, randomScreenOffset.y));
    }

    private bool TryGetCanvasPosition(Transform target, Vector2 screenOffset, out Vector2 anchoredPosition)
    {
        anchoredPosition = Vector2.zero;

        if (target == null)
            return false;

        if (worldCamera == null)
            worldCamera = Camera.main;

        if (worldCamera == null || canvasRect == null)
            return false;

        Vector3 worldPosition = GetTargetWorldPosition(target);
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(worldCamera, worldPosition);
        screenPoint += screenOffset;

        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            screenPoint,
            uiCamera,
            out anchoredPosition);
    }

    private Vector3 GetTargetWorldPosition(Transform target)
    {
        Collider2D collider2D = target.GetComponentInChildren<Collider2D>();

        if (collider2D != null)
        {
            Bounds bounds = collider2D.bounds;
            return new Vector3(bounds.center.x, bounds.max.y, target.position.z) + worldOffset;
        }

        Renderer renderer = target.GetComponentInChildren<Renderer>();

        if (renderer != null)
        {
            Bounds bounds = renderer.bounds;
            return new Vector3(bounds.center.x, bounds.max.y, target.position.z) + worldOffset;
        }

        return target.position + worldOffset;
    }

    private Vector2 GetDisappearEndOffset()
    {
        float minX = Mathf.Min(horizontalCanvasMoveRange.x, horizontalCanvasMoveRange.y);
        float maxX = Mathf.Max(horizontalCanvasMoveRange.x, horizontalCanvasMoveRange.y);
        float horizontalMove = Random.Range(minX, maxX);

        return new Vector2(horizontalMove, upwardCanvasMove);
    }

    private Vector2 GetCurvedOffset(Vector2 endOffset, float t)
    {
        Vector2 position = Vector2.Lerp(Vector2.zero, endOffset, t);

        if (Mathf.Abs(arcCanvasHeight) <= 0.001f)
            return position;

        float arc = Mathf.Sin(t * Mathf.PI) * arcCanvasHeight;
        return position + Vector2.up * arc;
    }


    private Color GetPopupColor(PopupType popupType)
    {
        return popupType switch
        {
            PopupType.CostRecovery => costRecoveryColor,
            PopupType.ArmorGain => armorGainColor,
            PopupType.PoisonDamage => poisonDamageColor,
            PopupType.UniqueResource => uniqueResourceColor,
            PopupType.HealthRecovery => healthRecoveryColor,
            PopupType.HealthLoss => healthRecoveryColor,
            PopupType.RelicActivation => Color.white,
            PopupType.Damage => damageColor,
            _ => digitColor
        };
    }

    private Vector2 GetEndOffset(PopupType popupType)
    {
        Vector2 baseOffset = popupType switch
        {
            PopupType.CostRecovery => Vector2.up * straightUpCanvasMove,
            PopupType.ArmorGain => Vector2.up * armorUpCanvasMove,
            PopupType.PoisonDamage => Vector2.down * poisonDownCanvasMove,
            PopupType.UniqueResource => Vector2.up * armorUpCanvasMove,
            PopupType.HealthRecovery => Vector2.up * armorUpCanvasMove,
            PopupType.HealthLoss => Vector2.up * armorUpCanvasMove,
            PopupType.StatusChange => Vector2.up * armorUpCanvasMove,
            PopupType.RelicActivation => Vector2.up * armorUpCanvasMove,
            _ => GetDisappearEndOffset()
        };

        return baseOffset + GetRandomDisappearOffset();
    }

    private Vector2 GetRandomDisappearOffset()
    {
        return new Vector2(
            Random.Range(-randomDisappearCanvasOffset.x, randomDisappearCanvasOffset.x),
            Random.Range(-randomDisappearCanvasOffset.y, randomDisappearCanvasOffset.y));
    }

    private Vector2 GetAnimatedOffset(Vector2 endOffset, float t, PopupType popupType)
    {
        return popupType == PopupType.Damage
            ? GetCurvedOffset(endOffset, t)
            : Vector2.Lerp(Vector2.zero, endOffset, t);
    }

    private static HUDSlot GetTargetHud(Transform target)
    {
        if (target.TryGetComponent(out BattleCharacter character))
            return character.WorldHUD;
        return target.TryGetComponent(out MonsterUnit monster) ? monster.WorldHUD : null;
    }

    private Vector2 RefreshTargetCanvasPosition(Transform target, Vector2 screenOffset, Vector2 fallbackPosition,
        HUDSlot hud = null, float popupHeight = 0f)
    {
        if (hud != null && hud.TryGetBattlePopupScreenAnchor(out Vector2 screenAnchor) &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenAnchor,
                uiCamera, out Vector2 hudPosition))
        {
            return hudPosition + Vector2.up * (hudPopupGap + popupHeight * 0.5f);
        }

        return TryGetCanvasPosition(target, screenOffset, out Vector2 currentPosition)
            ? currentPosition
            : fallbackPosition;
    }

    private IEnumerator AnimateAndDestroy(
        RectTransform rect,
        CanvasGroup canvasGroup,
        Transform target,
        Vector2 screenOffset,
        PopupType popupType,
        HUDSlot hud,
        float popupScale)
    {
        if (rect == null || canvasGroup == null)
            yield break;

        float holdElapsed = 0f;
        Vector2 targetCanvasPosition = rect.anchoredPosition;
        Vector2 endOffset = GetEndOffset(popupType);
        Vector3 startScaleVector = Vector3.one * (startScale * popupScale);
        Vector3 endScaleVector = Vector3.one * (endScale * popupScale);

        rect.localScale = startScaleVector;
        canvasGroup.alpha = 1f;

        while (holdElapsed < holdDuration)
        {
            holdElapsed += Time.unscaledDeltaTime;
            targetCanvasPosition = RefreshTargetCanvasPosition(target, screenOffset, targetCanvasPosition, hud,
                rect.rect.height * rect.localScale.y);
            rect.anchoredPosition = ClampPopupPosition(rect, targetCanvasPosition);
            yield return null;
        }

        float fadeDuration = IsHudPopup(popupType)
            ? Mathf.Min(duration, QueuedChangeFadeDuration)
            : duration;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            rect.localScale = Vector3.Lerp(startScaleVector, endScaleVector, eased);
            targetCanvasPosition = RefreshTargetCanvasPosition(target, screenOffset, targetCanvasPosition, hud,
                rect.rect.height * rect.localScale.y);
            rect.anchoredPosition = ClampPopupPosition(rect, targetCanvasPosition + GetAnimatedOffset(endOffset, eased, popupType));
            canvasGroup.alpha = Mathf.Lerp(1f, 0f, t);

            yield return null;
        }

        activePopupObjects.Remove(rect.gameObject);
        Destroy(rect.gameObject);
    }

    private IEnumerator AnimateTextFallbackAndDestroy(
        RectTransform rect,
        TMP_Text text,
        CanvasGroup canvasGroup,
        Transform target,
        Vector2 screenOffset,
        PopupType popupType)
    {
        if (rect == null || text == null || canvasGroup == null)
            yield break;

        float holdElapsed = 0f;
        Vector2 targetCanvasPosition = rect.anchoredPosition;
        Vector2 endOffset = GetEndOffset(popupType);

        text.fontSize = GetEffectiveStartFontSize();
        canvasGroup.alpha = 1f;

        while (holdElapsed < holdDuration)
        {
            holdElapsed += Time.unscaledDeltaTime;
            targetCanvasPosition = RefreshTargetCanvasPosition(target, screenOffset, targetCanvasPosition);
            rect.anchoredPosition = ClampPopupPosition(rect, targetCanvasPosition);
            yield return null;
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            targetCanvasPosition = RefreshTargetCanvasPosition(target, screenOffset, targetCanvasPosition);
            text.fontSize = Mathf.Lerp(GetEffectiveStartFontSize(), GetEffectiveEndFontSize(), eased);
            rect.anchoredPosition = ClampPopupPosition(rect, targetCanvasPosition + GetAnimatedOffset(endOffset, eased, popupType));
            canvasGroup.alpha = Mathf.Lerp(1f, 0f, t);

            yield return null;
        }

        activePopupObjects.Remove(rect.gameObject);
        Destroy(rect.gameObject);
    }

}
