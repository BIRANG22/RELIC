using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// ?? ??? ??? ???? ? ?????. ?? ? ???? ????????.
/// ???? ?? ??? ?? ??? ???? ??+??????,
/// ?? ?? ? ?? ??? ??+?????? ? ???????.
/// </summary>
public class ActivateObjectsOnClick : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("???? ????")]
    [SerializeField] private GameObject[] targetObjects;

    [Header("??? ??")]
    [SerializeField] private bool activateOnClick = true;
    [SerializeField] private bool activateOnHover = true;
    [SerializeField] private bool mouseOnly;

    [Header("??? ??")]
    [SerializeField, Min(0f)] private float fadeInDuration = 0.2f;
    [SerializeField, Min(0f)] private float fadeOutDuration = 0.2f;
    [SerializeField] private bool useUnscaledTime = true;

    [Header("?? ?? ?? (?? ?? ??)")]
    [SerializeField] private bool moveOnHover = true;
    [SerializeField] private Vector3 hoverMoveOffset = new Vector3(0f, 30f, 0f);
    [SerializeField] private AnimationCurve moveCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [SerializeField] private bool resetTargetsOnDisable;
    private Button button;
    private bool pointerInside;
    private bool selectionHidden;
    private bool featureLocked;
    private readonly HashSet<GameObject> clickedTargets = new HashSet<GameObject>();
    private readonly Dictionary<GameObject, Coroutine> runningTransitions = new Dictionary<GameObject, Coroutine>();
    private readonly Dictionary<GameObject, Vector3> originalLocalPositions = new Dictionary<GameObject, Vector3>();

    private void Awake()
    {
        button = GetComponent<Button>();
        if (targetObjects == null) return;
        foreach (GameObject target in targetObjects)
            RememberOriginalPosition(target);
    }

    private void OnEnable()
    {
        if (button == null) button = GetComponent<Button>();
        if (button != null) button.onClick.AddListener(OnButtonClicked);
        if (mouseOnly)
        {
            GamepadNavigationRouter.InputDeviceChanged += HideTargetsInGamepadMode;
            HideTargetsInGamepadMode();
        }
    }

    private void OnDisable()
    {
        if (button != null) button.onClick.RemoveListener(OnButtonClicked);
        GamepadNavigationRouter.InputDeviceChanged -= HideTargetsInGamepadMode;
        pointerInside = false;
        selectionHidden = false;
        StopTransitions();
        if (resetTargetsOnDisable || mouseOnly)
            ResetTargets();
    }

    private void HideTargetsInGamepadMode()
    {
        if (!GamepadNavigationRouter.UsingGamepad)
            return;

        pointerInside = false;
        StopTransitions();
        ResetTargets();
    }

    private void StopTransitions()
    {
        foreach (var pair in runningTransitions)
            if (pair.Value != null) StopCoroutine(pair.Value);
        runningTransitions.Clear();
    }

    private void ResetTargets()
    {
        if (targetObjects == null) return;
        clickedTargets.Clear();
        foreach (var target in targetObjects)
        {
            if (target == null || target == gameObject) continue;
            target.transform.localPosition = OriginalPosition(target);
            var group = target.GetComponent<CanvasGroup>();
            if (group != null) { group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false; }
            target.SetActive(false);
        }
    }

    private void RememberOriginalPosition(GameObject target)
    {
        if (target != null && target != gameObject && !originalLocalPositions.ContainsKey(target))
            originalLocalPositions[target] = target.transform.localPosition;
    }

    private Vector3 OriginalPosition(GameObject target)
    {
        RememberOriginalPosition(target);
        return originalLocalPositions.TryGetValue(target, out Vector3 position)
            ? position : target.transform.localPosition;
    }

    private bool CanInteract()
    {
        return !featureLocked && (button == null || (button.IsActive() && button.IsInteractable()));
    }

    private void OnButtonClicked()
    {
        if (!isActiveAndEnabled || !activateOnClick || selectionHidden || !CanInteract() || targetObjects == null) return;

        // ?? ? ???? ?? ??? ????. ?? ??? ???? ????? ????.
        if (activateOnHover && pointerInside)
        {
            foreach (GameObject target in targetObjects)
            {
                if (target == null || target == gameObject) continue;
                clickedTargets.Remove(target);
                TransitionTarget(target, false, true);
            }
            return;
        }

        foreach (GameObject target in targetObjects)
        {
            if (target == null || target == gameObject) continue;
            clickedTargets.Add(target);
            TransitionTarget(target, true, false);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.UsingGamepadPointer &&
            (mouseOnly || !GamepadNavigationRouter.Dispatching))
            return;

        pointerInside = true;
        if (activateOnHover && !selectionHidden && CanInteract()) ActivateObjects();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.UsingGamepadPointer &&
            !GamepadNavigationRouter.Dispatching)
            return;

        ClearPointerHover();
    }

    internal void ClearPointerHover()
    {
        pointerInside = false;
        if (!activateOnHover || selectionHidden || targetObjects == null) return;
        foreach (GameObject target in targetObjects)
        {
            if (target != null && target != gameObject && !clickedTargets.Contains(target))
                TransitionTarget(target, false, true);
        }
    }

    internal void SetSelectionHidden(bool hidden, bool locked = false)
    {
        if (featureLocked == locked && selectionHidden == hidden)
            return;

        featureLocked = locked;
        if (locked)
        {
            selectionHidden = false;
            StopTransitions();
            ResetTargets();
            return;
        }
        if (!isActiveAndEnabled) return;
        selectionHidden = hidden;
        if (!hidden)
        {
            if (activateOnHover && pointerInside && CanInteract())
                ActivateObjects();
            return;
        }

        if (targetObjects == null)
            return;

        foreach (GameObject target in targetObjects)
        {
            if (target != null && target != gameObject && !clickedTargets.Contains(target))
                TransitionTarget(target, false, true);
        }
    }

    // ?? ?? ?? ??: ??? ????? ??????.
    public void ActivateObjects()
    {
        if (featureLocked || selectionHidden || targetObjects == null) return;
        foreach (GameObject target in targetObjects)
        {
            if (target == null || target == gameObject || clickedTargets.Contains(target)) continue;
            TransitionTarget(target, true, true);
        }
    }

    private void TransitionTarget(GameObject target, bool show, bool hoverTransition)
    {
        if (target == null || (show && mouseOnly && GamepadNavigationRouter.UsingGamepad &&
            !GamepadNavigationRouter.UsingGamepadPointer)) return;
        Vector3 original = OriginalPosition(target);
        if (runningTransitions.TryGetValue(target, out Coroutine old) && old != null)
            StopCoroutine(old);
        runningTransitions.Remove(target);

        if (!show && !target.activeSelf) return;
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        if (group == null) group = target.AddComponent<CanvasGroup>();
        if (show && !target.activeSelf)
        {
            group.alpha = 0f;
            target.SetActive(true);
        }
        group.interactable = show;
        group.blocksRaycasts = show;

        Vector3 destination = hoverTransition && show && moveOnHover
            ? original + hoverMoveOffset : original;
        float duration = show ? fadeInDuration : fadeOutDuration;
        runningTransitions[target] = StartCoroutine(TransitionRoutine(target, group, show, destination, duration));
    }

    private IEnumerator TransitionRoutine(GameObject target, CanvasGroup group, bool show, Vector3 destination, float duration)
    {
        float fromAlpha = group.alpha;
        Vector3 fromPosition = target.transform.localPosition;
        float toAlpha = show ? 1f : 0f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (target == null || group == null) yield break;
            group.alpha = Mathf.Lerp(fromAlpha, toAlpha, t);
            target.transform.localPosition = Vector3.LerpUnclamped(fromPosition, destination,
                moveCurve != null ? moveCurve.Evaluate(t) : t);
            yield return null;
        }
        if (target != null && group != null)
        {
            group.alpha = toAlpha;
            target.transform.localPosition = destination;
            if (!show) target.SetActive(false);
        }
        runningTransitions.Remove(target);
    }
}
