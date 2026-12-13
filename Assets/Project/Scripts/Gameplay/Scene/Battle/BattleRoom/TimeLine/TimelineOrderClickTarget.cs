using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class TimelineOrderClickTarget : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, ICanvasRaycastFilter
{
    [SerializeField, Min(1f)] private float hoverScaleMultiplier = 1.1f;
    [SerializeField, Min(0f)] private float hoverScaleDuration = 0.12f;

    private BattleTimelineGroupUI owner;
    private int orderIndex;
    public bool HasAction => owner != null && owner.HasOrderEntry(orderIndex);
    internal int OrderIndex => orderIndex;
    internal int ContentRevision => owner != null ? owner.OrderContentRevision : 0;
    private Vector3 baseScale;
    private bool baseScaleCached;
    private Coroutine scaleRoutine;
    private TimelineSkillIconHoverUI gamepadHoveredSkill;
    private BattleTimelineMonsterHoverTarget gamepadHoveredMonster;
    private bool hasGamepadFocus;
    private GameObject focusedSkillSelect;

    private void Awake()
    {
        CacheBaseScale();
    }

    private void LateUpdate()
    {
        if (hasGamepadFocus) RefreshGamepadSelect();
    }

    private void OnDisable()
    {
        SetGamepadFocus(false);
        ClearGamepadSkillHover(null);
        ResetScaleImmediate();
    }

    public void Init(BattleTimelineGroupUI owner, int orderIndex)
    {
        this.owner = owner;
        this.orderIndex = orderIndex;
        CacheBaseScale();
    }

    // When two order graphics overlap, the later monster order must not intercept
    // a click on the earlier player's action (including child Image raycasts).
    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        return owner == null || !owner.IsEarlierPlayerOrderAtPosition(orderIndex, screenPoint, eventCamera);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (BattleBossCinematicInputGate.IsBlocked) return;
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
            return;

        if (owner != null)
            owner.OnOrderClicked(orderIndex);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (BattleBossCinematicInputGate.IsBlocked) return;
        if (owner != null && owner.HasOrderEntry(orderIndex))
        {
            AnimateScale(true);
            // Pad focus lands on the order root, while mouse hover hits its skill child.
            if (GamepadNavigationRouter.Dispatching)
            {
                SetGamepadFocus(true);
                gamepadHoveredSkill = owner.GetOrderGamepadSkillHover(orderIndex);
                if (gamepadHoveredSkill != null && gamepadHoveredSkill.gameObject != gameObject)
                {
                    gamepadHoveredSkill.OnPointerEnter(eventData);
                    if (gamepadHoveredSkill.TryGetComponent(out gamepadHoveredMonster))
                        gamepadHoveredMonster.OnPointerEnter(eventData);
                }
                else
                    gamepadHoveredSkill = null;
            }
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (hasGamepadFocus && !GamepadNavigationRouter.Dispatching) return;
        if (GamepadNavigationRouter.Dispatching) SetGamepadFocus(false);
        ClearGamepadSkillHover(eventData);
        AnimateScale(false);
    }

    private void SetGamepadFocus(bool focused)
    {
        hasGamepadFocus = focused;
        RefreshGamepadSelect();
    }

    private void RefreshGamepadSelect()
    {
        GameObject next = hasGamepadFocus && GamepadNavigationRouter.UsingGamepad &&
            !GamepadNavigationRouter.UsingGamepadPointer && owner != null
            ? owner.GetOrderGamepadSelect(orderIndex)
            : null;

        if (focusedSkillSelect != next)
        {
            if (focusedSkillSelect != null) focusedSkillSelect.SetActive(false);
            focusedSkillSelect = next;
        }

        if (focusedSkillSelect != null && !focusedSkillSelect.activeSelf)
            focusedSkillSelect.SetActive(true);
    }

    private void ClearGamepadSkillHover(PointerEventData eventData)
    {
        if (gamepadHoveredSkill != null)
            gamepadHoveredSkill.OnPointerExit(eventData);
        gamepadHoveredSkill = null;
        if (gamepadHoveredMonster != null)
            gamepadHoveredMonster.OnPointerExit(eventData);
        gamepadHoveredMonster = null;
    }

    private void CacheBaseScale()
    {
        if (baseScaleCached)
            return;

        baseScale = transform.localScale;
        baseScaleCached = true;
    }

    private void AnimateScale(bool hovered)
    {
        CacheBaseScale();

        if (scaleRoutine != null)
            StopCoroutine(scaleRoutine);

        Vector3 targetScale = hovered
            ? Vector3.Scale(baseScale, Vector3.one * hoverScaleMultiplier)
            : baseScale;

        scaleRoutine = StartCoroutine(AnimateScaleRoutine(targetScale));
    }

    private IEnumerator AnimateScaleRoutine(Vector3 targetScale)
    {
        Vector3 startScale = transform.localScale;
        float duration = Mathf.Max(0f, hoverScaleDuration);

        if (duration <= 0f)
        {
            transform.localScale = targetScale;
            scaleRoutine = null;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            transform.localScale = Vector3.LerpUnclamped(startScale, targetScale, t);
            yield return null;
        }

        transform.localScale = targetScale;
        scaleRoutine = null;
    }

    private void ResetScaleImmediate()
    {
        if (scaleRoutine != null)
        {
            StopCoroutine(scaleRoutine);
            scaleRoutine = null;
        }

        if (baseScaleCached)
            transform.localScale = baseScale;
    }
}
