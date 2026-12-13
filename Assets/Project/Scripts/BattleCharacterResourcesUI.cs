using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Relic.Gameplay.Data;

/// <summary>
/// ����/�̺�Ʈ/�޽Ĺ��� ���� ĳ���Ϳ� ���콺�� �÷��� �� �ش� ĳ������ HP�� ǥ���մϴ�.
/// Character Resources �Ʒ� Char1~3�� ��Ƽ ���� 0~2�� �����մϴ�.
/// </summary>
public sealed class BattleCharacterResourcesUI : MonoBehaviour
{
    public enum AnchorMode
    {
        MapEvent,
        Rest,
        MapCharacter
    }

    private const int PartySlotCount = 3;

    [Header("Character Panels")]
    [Tooltip("Char1, Char2, Char3. ����θ� �ڽ� �̸����� �ڵ� �����մϴ�.")]
    [SerializeField] private GameObject[] characterPanels = new GameObject[PartySlotCount];

    [Header("World Anchor Offset")]
    [Tooltip("����/�̺�Ʈ���� EventAllyPoint0~2 �������� ���� UI ��ġ �������Դϴ�.")]
    [SerializeField] private Vector2[] mapEventOffsets = new Vector2[PartySlotCount];
    [Tooltip("Canvas offset relative to the hovered map character, after horizontally centering the HP bar.")]
    [SerializeField] private Vector2 mapCharacterOffset = new Vector2(0f, -20f);
    [Tooltip("�޽Ĺ濡�� AllySpawnPoint_01~03 �������� ���� UI ��ġ �������Դϴ�.")]
    [SerializeField] private Vector2[] restOffsets = new Vector2[PartySlotCount];

    [Header("World Camera")]
    [Tooltip("����θ� Main Camera�� ����մϴ�.")]
    [SerializeField] private Camera worldCamera;

    private readonly SlotView[] slotViews = new SlotView[PartySlotCount];
    private int visibleSlot = -1;
    private Transform visibleWorldAnchor;
    private AnchorMode visibleAnchorMode;
    private Canvas parentCanvas;
    private Coroutine forcedRecoveryRoutine;
    private bool forcedRecoveryVisible;

    [Header("Panel Fade")]
    [Tooltip("Character Resources�� ��Ÿ���� ���̵� �ð�(��)�Դϴ�.")]
    [SerializeField, Min(0f)] private float panelFadeInDuration = 0.2f;
    [Tooltip("Character Resources�� ������� ���̵� �ð�(��)�Դϴ�.")]
    [SerializeField, Min(0f)] private float panelFadeOutDuration = 0.2f;


    private sealed class SlotView
    {
        public GameObject Root;
        public RectTransform Rect;
        public RectTransform BarBackground;
        public Image HpFill;
        public TMP_Text HpValue;
        public CanvasGroup CanvasGroup;
        public float TargetAlpha;
    }

    private void Awake()
    {
        ResolveReferences();
        HideAllImmediate();
    }

    private void OnEnable()
    {
        ResolveReferences();
        HideAllImmediate();
    }

    private void LateUpdate()
    {
        UpdatePanelFades();
        if (forcedRecoveryVisible)
            return;
        if (visibleSlot < 0)
            return;

        if (IsCharacterResourceHoverBlocked())
        {
            HideAll();
            return;
        }

        RefreshSlot(visibleSlot);
        UpdateVisiblePanelPosition();
    }

    internal bool IsShowingForPartySlot(int slotIndex) => visibleSlot == slotIndex;

    public void ShowForPartySlot(int slotIndex, Transform worldAnchor, AnchorMode anchorMode)
    {
        if (slotIndex < 0 || slotIndex >= PartySlotCount || worldAnchor == null)
            return;

        ResolveReferences();

        if (IsCharacterResourceHoverBlocked())
        {
            HideAll();
            return;
        }

        if (!TryGetCharacterRuntime(slotIndex, out CharacterRuntimeData runtime, out CharacterMasterData master))
        {
            HideAll();
            return;
        }

        for (int i = 0; i < slotViews.Length; i++)
        {
            SlotView view = slotViews[i];
            SetPanelVisible(view, i == slotIndex);
        }

        visibleSlot = slotIndex;
        visibleWorldAnchor = worldAnchor;
        visibleAnchorMode = anchorMode;

        Bind(slotViews[slotIndex], runtime, master);
        UpdateVisiblePanelPosition();
    }

    public void HideForPartySlot(int slotIndex)
    {
        if (visibleSlot != slotIndex)
            return;

        HideAll();
    }

    // Event healing temporarily reveals all three HP panels, independently of mouse hover.
    public void ShowEventRecoveryAll(Transform[] worldAnchors, int[] beforeHp, float duration = 1.2f, bool useRestPositions = false)
    {
        ResolveReferences();
        if (forcedRecoveryRoutine != null)
            StopCoroutine(forcedRecoveryRoutine);
        forcedRecoveryVisible = true;
        visibleSlot = -1;
        visibleWorldAnchor = null;
        forcedRecoveryRoutine = StartCoroutine(AnimateEventRecoveryAll(worldAnchors, beforeHp, duration, -1, useRestPositions));
    }

    // Reveal and animate only the character selected by Event_08.
    public void ShowEventRecoveryForSlot(int slotIndex, Transform worldAnchor, int beforeHp, float duration = 1.2f)
    {
        if (slotIndex < 0 || slotIndex >= PartySlotCount)
            return;
        ResolveReferences();
        if (forcedRecoveryRoutine != null)
            StopCoroutine(forcedRecoveryRoutine);
        forcedRecoveryVisible = true;
        visibleSlot = -1;
        visibleWorldAnchor = null;
        Transform[] anchors = new Transform[PartySlotCount];
        anchors[slotIndex] = worldAnchor;
        int[] previousHp = new int[PartySlotCount];
        previousHp[slotIndex] = beforeHp;
        forcedRecoveryRoutine = StartCoroutine(AnimateEventRecoveryAll(anchors, previousHp, duration, slotIndex));
    }

    // Shared display animation for event damage and healing.
    public void ShowEventHealthChangeAll(Transform[] worldAnchors, int[] beforeHp, float duration = 1.2f, bool useRestPositions = false)
    {
        ShowEventRecoveryAll(worldAnchors, beforeHp, duration, useRestPositions);
    }

    private IEnumerator AnimateEventRecoveryAll(Transform[] anchors, int[] beforeHp, float duration, int onlySlot = -1, bool useRestPositions = false)
    {
        CharacterRuntimeData[] runtimes = new CharacterRuntimeData[PartySlotCount];
        CharacterMasterData[] masters = new CharacterMasterData[PartySlotCount];
        int[] starting = new int[PartySlotCount];
        int[] targets = new int[PartySlotCount];
        int[] maximums = new int[PartySlotCount];

        for (int i = 0; i < PartySlotCount; i++)
        {
            SlotView view = slotViews[i];
            // A missing world anchor must not hide a valid party member's HP panel.
            bool available = (onlySlot < 0 || i == onlySlot) && view?.Root != null &&
                             TryGetCharacterRuntime(i, out runtimes[i], out masters[i]);
            SetPanelVisible(view, available);
            if (!available)
                continue;
            maximums[i] = Mathf.Max(1, BattleEquipmentEffectService.GetEffectiveMaxHP(runtimes[i], masters[i]));
            targets[i] = Mathf.Clamp(runtimes[i].CurrentHP, 0, maximums[i]);
            starting[i] = Mathf.Clamp(beforeHp != null && i < beforeHp.Length ? beforeHp[i] : targets[i], 0, maximums[i]);
            if (anchors != null && i < anchors.Length && anchors[i] != null)
                UpdateEventRecoveryPosition(i, anchors[i], useRestPositions ? AnchorMode.Rest : AnchorMode.MapEvent);
        }

        // ���� HUD�� ������ ��Ÿ������ ��ٸ� �� ���� HP Fill�� �����Դϴ�.
        for (int i = 0; i < PartySlotCount; i++)
        {
            SlotView view = slotViews[i];
            if (view?.Root == null || !view.Root.activeSelf || maximums[i] <= 0)
                continue;
            if (view.HpFill != null)
                view.HpFill.fillAmount = Mathf.Clamp01(starting[i] / (float)maximums[i]);
            if (view.HpValue != null)
                view.HpValue.text = $"{starting[i]}/{maximums[i]}";
        }

        // Fade�� ���� LateUpdate/UpdatePanelFades�� ó���մϴ�.
        if (panelFadeInDuration > 0f)
            yield return new WaitForSecondsRealtime(panelFadeInDuration);

        float changeDuration = Mathf.Max(0.01f, duration);
        float elapsed = 0f;
        while (elapsed < changeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / changeDuration));
            for (int i = 0; i < PartySlotCount; i++)
            {
                SlotView view = slotViews[i];
                if (view?.Root == null || !view.Root.activeSelf || maximums[i] <= 0)
                    continue;
                float hp = Mathf.Lerp(starting[i], targets[i], t);
                if (view.HpFill != null)
                    view.HpFill.fillAmount = Mathf.Clamp01(hp / maximums[i]);
                if (view.HpValue != null)
                    view.HpValue.text = $"{Mathf.RoundToInt(hp)}/{maximums[i]}";
                if (anchors != null && i < anchors.Length && anchors[i] != null)
                    UpdateEventRecoveryPosition(i, anchors[i], useRestPositions ? AnchorMode.Rest : AnchorMode.MapEvent);
            }
            yield return null;
        }
        for (int i = 0; i < PartySlotCount; i++)
        {
            if (slotViews[i]?.Root != null && slotViews[i].Root.activeSelf)
                Bind(slotViews[i], runtimes[i], masters[i]);
        }
        yield return new WaitForSecondsRealtime(0.3f);
        forcedRecoveryRoutine = null;
        forcedRecoveryVisible = false;
        HideAll();
    }

    private void UpdateEventRecoveryPosition(int slotIndex, Transform anchor, AnchorMode mode)
    {
        SlotView view = slotViews[slotIndex];
        if (view?.Rect == null || anchor == null)
            return;
        RectTransform parent = view.Rect.parent as RectTransform;
        Camera camera = worldCamera != null ? worldCamera : Camera.main;
        if (parent == null || camera == null)
            return;
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(camera, anchor.position);
        Camera uiCamera = parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? (parentCanvas.worldCamera != null ? parentCanvas.worldCamera : camera) : null;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPoint, uiCamera, out Vector2 localPoint))
            return;
        Vector2 offset = GetOffset(slotIndex, mode);
        Vector3 current = view.Rect.localPosition;
        view.Rect.localPosition = new Vector3(localPoint.x + offset.x, localPoint.y + offset.y, current.z);
    }

    public void HideAll()
    {
        visibleSlot = -1;
        visibleWorldAnchor = null;

        ResolveReferences();
        for (int i = 0; i < slotViews.Length; i++)
            SetPanelVisible(slotViews[i], false);
    }

    private void HideAllImmediate()
    {
        visibleSlot = -1;
        visibleWorldAnchor = null;
        for (int i = 0; i < slotViews.Length; i++)
        {
            SlotView view = slotViews[i];
            if (view?.Root == null) continue;
            view.TargetAlpha = 0f;
            if (view.CanvasGroup != null) view.CanvasGroup.alpha = 0f;
            view.Root.SetActive(false);
        }
    }

    private static void SetPanelVisible(SlotView view, bool visible)
    {
        if (view?.Root == null) return;
        view.TargetAlpha = visible ? 1f : 0f;
        if (visible && !view.Root.activeSelf)
        {
            if (view.CanvasGroup != null) view.CanvasGroup.alpha = 0f;
            view.Root.SetActive(true);
        }
    }

    private void UpdatePanelFades()
    {
        for (int i = 0; i < slotViews.Length; i++)
        {
            SlotView view = slotViews[i];
            if (view?.Root == null || !view.Root.activeSelf || view.CanvasGroup == null)
                continue;
            float duration = view.TargetAlpha > view.CanvasGroup.alpha ? panelFadeInDuration : panelFadeOutDuration;
            if (duration <= 0f)
                view.CanvasGroup.alpha = view.TargetAlpha;
            else
                view.CanvasGroup.alpha = Mathf.MoveTowards(view.CanvasGroup.alpha, view.TargetAlpha,
                    Time.unscaledDeltaTime / duration);
            if (view.TargetAlpha <= 0f && view.CanvasGroup.alpha <= 0.001f)
                view.Root.SetActive(false);
        }
    }

    private void RefreshSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= slotViews.Length)
            return;

        if (!TryGetCharacterRuntime(slotIndex, out CharacterRuntimeData runtime, out CharacterMasterData master))
        {
            HideAll();
            return;
        }

        Bind(slotViews[slotIndex], runtime, master);
    }

    private static bool TryGetCharacterRuntime(
        int slotIndex,
        out CharacterRuntimeData runtime,
        out CharacterMasterData master)
    {
        runtime = null;
        master = null;

        DataManager dataManager = DataManager.Instance;
        if (dataManager == null || dataManager.PartyRuntimeStore == null || dataManager.CharacterRuntimeStore == null)
            return false;

        string characterId = dataManager.PartyRuntimeStore.GetCharacterId(slotIndex);
        if (string.IsNullOrWhiteSpace(characterId))
            return false;

        runtime = dataManager.CharacterRuntimeStore.Get(characterId);
        if (runtime == null)
            return false;

        dataManager.CharacterDatabase?.TryGet(characterId, out master);
        return true;
    }

    private static void Bind(SlotView view, CharacterRuntimeData runtime, CharacterMasterData master)
    {
        if (view == null || runtime == null)
            return;

        int maxHp = Mathf.Max(1, BattleEquipmentEffectService.GetEffectiveMaxHP(runtime, master));
        int currentHp = Mathf.Clamp(runtime.CurrentHP, 0, maxHp);

        if (view.HpFill != null)
            view.HpFill.fillAmount = Mathf.Clamp01(currentHp / (float)maxHp);

        if (view.HpValue != null)
            view.HpValue.text = $"{currentHp}/{maxHp}";
    }

    private void UpdateVisiblePanelPosition()
    {
        if (visibleSlot < 0 || visibleSlot >= slotViews.Length || visibleWorldAnchor == null)
            return;

        SlotView view = slotViews[visibleSlot];
        if (view?.Rect == null)
            return;

        RectTransform parentRect = view.Rect.parent as RectTransform;
        if (parentRect == null)
            return;

        Camera camera = worldCamera != null ? worldCamera : Camera.main;
        if (camera == null)
            return;

        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(camera, visibleWorldAnchor.position);

        Camera uiCamera = null;
        if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            uiCamera = parentCanvas.worldCamera != null ? parentCanvas.worldCamera : camera;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenPoint, uiCamera, out Vector2 localPoint))
            return;

        Vector2 offset = GetOffset(visibleSlot, visibleAnchorMode);
        Vector3 currentLocal = view.Rect.localPosition;
        float x = localPoint.x + offset.x;
        if (visibleAnchorMode == AnchorMode.MapCharacter && view.BarBackground != null)
        {
            Vector3 barCenter = view.BarBackground.TransformPoint(view.BarBackground.rect.center);
            x -= parentRect.InverseTransformPoint(barCenter).x - currentLocal.x;
        }

        view.Rect.localPosition = new Vector3(x, localPoint.y + offset.y, currentLocal.z);
    }

    private Vector2 GetOffset(int slotIndex, AnchorMode mode)
    {
        if (mode == AnchorMode.MapCharacter)
            return mapCharacterOffset;

        Vector2[] offsets = mode == AnchorMode.Rest ? restOffsets : mapEventOffsets;
        if (offsets == null || slotIndex < 0 || slotIndex >= offsets.Length)
            return Vector2.zero;

        return offsets[slotIndex];
    }

    private bool IsCharacterResourceHoverBlocked()
    {
        // The gamepad router checks UI occlusion using the virtual pointer's raycast.
        if (GamepadNavigationRouter.UsingGamepad)
            return !GamepadNavigationRouter.UsingGamepadPointer;

        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return false;

        PointerEventData pointerData = new PointerEventData(eventSystem)
        {
            position = Input.mousePosition
        };

        List<RaycastResult> raycastResults = new List<RaycastResult>();
        eventSystem.RaycastAll(pointerData, raycastResults);

        for (int i = 0; i < raycastResults.Count; i++)
        {
            RaycastResult result = raycastResults[i];
            if (result.gameObject == null)
                continue;

            // ���� PhysicsRaycaster ����� �����ϰ� ���� UI GraphicRaycaster ����� Ȯ���մϴ�.
            if (!(result.module is GraphicRaycaster))
                continue;

            Transform hitTransform = result.gameObject.transform;

            // Character Resources �ڽ��� Back/Fill/Value�� �ڱ� �ڽ��� �������� �ʽ��ϴ�.
            if (hitTransform == transform || hitTransform.IsChildOf(transform))
                continue;

            // ���콺 ��ġ�� �ٸ� UI�� �ϳ��� ������ ���� ĳ���� ȣ�� UI�� ǥ������ �ʽ��ϴ�.
            return true;
        }

        return false;
    }

    private void ResolveReferences()
    {
        if (parentCanvas == null)
            parentCanvas = GetComponentInParent<Canvas>();

        if (characterPanels == null || characterPanels.Length != PartySlotCount)
            characterPanels = new GameObject[PartySlotCount];

        EnsureOffsetArray(ref mapEventOffsets);
        EnsureOffsetArray(ref restOffsets);

        for (int i = 0; i < PartySlotCount; i++)
        {
            if (characterPanels[i] == null)
            {
                Transform panel = FindChildRecursive(transform, $"Char{i + 1}");
                if (panel != null)
                    characterPanels[i] = panel.gameObject;
            }

            GameObject root = characterPanels[i];
            if (root == null)
                continue;

            SlotView view = slotViews[i] ??= new SlotView();
            view.Root = root;
            view.Rect = root.GetComponent<RectTransform>();
            view.CanvasGroup = root.GetComponent<CanvasGroup>();
            if (view.CanvasGroup == null)
                view.CanvasGroup = root.AddComponent<CanvasGroup>();
            view.CanvasGroup.interactable = false;
            view.CanvasGroup.blocksRaycasts = false;

            Transform hp = FindChildRecursive(root.transform, "Hp");
            view.HpFill = GetImage(hp, "Fill");
            view.HpValue = GetText(hp, "Value");
            view.BarBackground = root.transform.Find("Back") as RectTransform
                ?? GetImage(hp, "Back")?.rectTransform
                ?? view.HpFill?.rectTransform;
        }
    }

    private static void EnsureOffsetArray(ref Vector2[] offsets)
    {
        if (offsets != null && offsets.Length == PartySlotCount)
            return;

        Vector2[] resized = new Vector2[PartySlotCount];
        if (offsets != null)
        {
            int copyCount = Mathf.Min(offsets.Length, resized.Length);
            for (int i = 0; i < copyCount; i++)
                resized[i] = offsets[i];
        }

        offsets = resized;
    }

    private static Image GetImage(Transform root, string childName)
    {
        Transform child = FindChildRecursive(root, childName);
        return child != null ? child.GetComponent<Image>() : null;
    }

    private static TMP_Text GetText(Transform root, string childName)
    {
        Transform child = FindChildRecursive(root, childName);
        return child != null ? child.GetComponent<TMP_Text>() : null;
    }

    private static Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildRecursive(root.GetChild(i), childName);
            if (found != null)
                return found;
        }

        return null;
    }
}
