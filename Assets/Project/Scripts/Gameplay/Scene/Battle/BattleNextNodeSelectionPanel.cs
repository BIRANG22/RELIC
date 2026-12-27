using System;
using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using UnityEngine;
using UnityEngine.UI;

public class BattleNextNodeSelectionPanel : MonoBehaviour
{
    [Serializable]
    private class ChoiceLayoutSet
    {
        [Tooltip("해당 선택지 개수에서 NextNodeChoice_1, 2, 3, 4 순서로 적용할 UI 위치입니다.")]
        public Vector2[] anchoredPositions = Array.Empty<Vector2>();

        [Tooltip("해당 선택지 개수에서 NextNodeChoice_1, 2, 3, 4 순서로 적용할 로컬 스케일입니다.")]
        public Vector3[] localScales = Array.Empty<Vector3>();
    }

    [SerializeField] private BattleNextNodeChoiceButton[] choices;
    [SerializeField] private BattleNextNodeChoiceButton choicePrefab;
    [SerializeField, Min(1)] private int maxChoiceCount = 4;

    [Header("Choice Layout - 1개 표시")]
    [SerializeField]
    private ChoiceLayoutSet oneChoiceLayout = new()
    {
        anchoredPositions = new[]
        {
            Vector2.zero
        },
        localScales = new[]
        {
            Vector3.one
        }
    };

    [Header("Choice Layout - 2개 표시")]
    [SerializeField]
    private ChoiceLayoutSet twoChoiceLayout = new()
    {
        anchoredPositions = new[]
        {
            Vector2.zero,
            Vector2.zero
        },
        localScales = new[]
        {
            Vector3.one,
            Vector3.one
        }
    };

    [Header("Choice Layout - 3개 표시")]
    [SerializeField]
    private ChoiceLayoutSet threeChoiceLayout = new()
    {
        anchoredPositions = new[]
        {
            Vector2.zero,
            Vector2.zero,
            Vector2.zero
        },
        localScales = new[]
        {
            Vector3.one,
            Vector3.one,
            Vector3.one
        }
    };

    [Header("Choice Layout - 4개 표시")]
    [SerializeField]
    private ChoiceLayoutSet fourChoiceLayout = new()
    {
        anchoredPositions = new[]
        {
            Vector2.zero,
            Vector2.zero,
            Vector2.zero,
            Vector2.zero
        },
        localScales = new[]
        {
            Vector3.one,
            Vector3.one,
            Vector3.one,
            Vector3.one
        }
    };

    [Header("Choice Hover Scale")]
    [Tooltip("생성된 NextNodeChoice에 마우스를 올렸을 때 기본 스케일에 곱해지는 값입니다. 예: 1.1은 10% 확대됩니다.")]
    [SerializeField] private Vector3 hoverScaleMultiplier = new(1.1f, 1.1f, 1.1f);

    [Header("Map entrance")]
    [Tooltip("선택지가 들어오기 전 시작 X 위치입니다 (화면 오른쪽 밖).")]
    [SerializeField] private float hiddenX = 1600f;
    [Tooltip("선택지가 다 들어왔을 때의 X 위치입니다.")]
    [SerializeField] private float visibleX = 850f;
    [Tooltip("선택지가 화면 밖에서 들어오는 시간(초)입니다. 작을수록 빠릅니다. 들어오기가 끝나야 선택할 수 있습니다.")]
    [SerializeField, Min(0f)] private float entranceDuration = 0.35f;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string entranceSfx = AudioIds.Sfx.LobbyPanelTransitionClose;
    [SerializeField, Min(0f)] private float entranceSfxVolumeMultiplier = 1f;
    private Coroutine entranceRoutine;
    private bool waitingForReveal;

    private readonly List<int> visibleNodeIndices = new();
    private Coroutine layoutApplyRoutine;
    private Action<int, bool> onNodeHoverChanged;
    private CanvasGroup inputCanvasGroup;
    private bool isInputLocked;

    public IReadOnlyList<int> VisibleNodeIndices => visibleNodeIndices;
    public bool IsInputLocked => isInputLocked;

    internal void CollectGamepadChoices(List<GameObject> targets)
    {
        if (!isActiveAndEnabled || isInputLocked || choices == null) return;

        // Bind assigns the visible choices in map order, from top to bottom.
        foreach (var choice in choices)
        {
            if (choice != null && choice.isActiveAndEnabled && GamepadNavigationScope.IsUsable(choice.gameObject))
                targets.Add(choice.gameObject);
        }
    }

    private void Awake()
    {
        EnsureInputCanvasGroup();
        ResolveChoices();
    }

    private void OnDisable()
    {
        ResetEntrance();
        if (layoutApplyRoutine != null)
        {
            StopCoroutine(layoutApplyRoutine);
            layoutApplyRoutine = null;
        }
        ClearChoiceHover();
    }

    public void Open(MapRuntimeData runtime, Action<int> onSelected, Action<int, bool> hoverCallback = null,
        bool waitForReveal = false)
    {
        ResetEntrance();
        waitingForReveal = waitForReveal;
        SetInputLocked(waitForReveal);
        if (!waitForReveal) SetPanelX(visibleX);
        ClearChoiceHover();
        onNodeHoverChanged = hoverCallback;
        ResolveChoices();
        visibleNodeIndices.Clear();

        int capacity = Mathf.Min(maxChoiceCount, choices.Length);
        List<GeneratedMapNodeData> nodes =
            MapRuntimeProgressUtility.CollectSelectableNextNodes(runtime, capacity);

        // 지도에서 실제로 보이는 순서와 NextNodeChoice의 순서를 일치시킵니다.
        // Position.y가 큰 노드가 화면 위쪽에 있으므로 위 -> 아래 순서로 정렬합니다.
        nodes.Sort(CompareNodeTopToBottom);

        int visibleChoiceCount = Mathf.Min(nodes.Count, choices.Length);

        for (int i = 0; i < choices.Length; i++)
        {
            BattleNextNodeChoiceButton choice = choices[i];
            if (choice == null)
                continue;

            if (i < nodes.Count)
            {
                GeneratedMapNodeData node = nodes[i];
                choice.Bind(node, onSelected, OnChoiceNodeHoverChanged);
                visibleNodeIndices.Add(node.NodeIndex);
            }
            else
            {
                choice.Clear();
            }
        }

        // 비활성 상태에서 Transform을 먼저 설정하면 패널 활성화 직후
        // Unity UI 레이아웃 갱신이 위치를 다시 덮어쓸 수 있으므로 먼저 패널을 엽니다.
        gameObject.SetActive(true);

        ApplyChoiceTransforms(visibleChoiceCount);

        if (layoutApplyRoutine != null)
            StopCoroutine(layoutApplyRoutine);

        layoutApplyRoutine = StartCoroutine(ReapplyLayoutAfterUiUpdate(visibleChoiceCount));
    }

    private void SetPanelX(float x)
    {
        RectTransform rect = (RectTransform)transform;
        Vector2 position = rect.anchoredPosition;
        position.x = x;
        rect.anchoredPosition = position;
    }

    private void ResetEntrance()
    {
        if (entranceRoutine != null)
            StopCoroutine(entranceRoutine);
        entranceRoutine = null;
        waitingForReveal = false;
        SetPanelX(hiddenX);
    }

    internal void Reveal()
    {
        if (!waitingForReveal || !isActiveAndEnabled)
            return;

        waitingForReveal = false;
        PlayEntranceSound();
        entranceRoutine = StartCoroutine(SlideIn());
    }

    private void PlayEntranceSound()
    {
        if (string.IsNullOrWhiteSpace(entranceSfx) || AudioManager.Instance == null)
            return;

        AudioManager.Instance.PlaySfx(entranceSfx, entranceSfxVolumeMultiplier);
    }

    private IEnumerator SlideIn()
    {
        float duration = entranceDuration;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float remaining = 1f - elapsed / duration;
            SetPanelX(Mathf.Lerp(visibleX, hiddenX, remaining * remaining * remaining));
            yield return null;
        }
        SetPanelX(visibleX);
        entranceRoutine = null;
        SetInputLocked(false);
    }

    private void OnChoiceNodeHoverChanged(int nodeIndex, bool highlighted)
    {
        onNodeHoverChanged?.Invoke(nodeIndex, highlighted);
    }

    private void ClearChoiceHover()
    {
        if (visibleNodeIndices.Count == 0 || onNodeHoverChanged == null)
            return;

        foreach (int index in visibleNodeIndices)
            onNodeHoverChanged(index, false);
    }

    public void LockInputAfterSelection()
    {
        if (isInputLocked)
            return;

        ClearChoiceHover();
        SetInputLocked(true);
    }

    private void SetInputLocked(bool locked)
    {
        EnsureInputCanvasGroup();
        isInputLocked = locked;
        inputCanvasGroup.interactable = !locked;
        inputCanvasGroup.blocksRaycasts = !locked;
    }

    private void EnsureInputCanvasGroup()
    {
        if (inputCanvasGroup == null)
            inputCanvasGroup = GetComponent<CanvasGroup>();
        if (inputCanvasGroup == null)
            inputCanvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    public void Close()
    {
        ResetEntrance();
        ClearChoiceHover();
        if (layoutApplyRoutine != null)
        {
            StopCoroutine(layoutApplyRoutine);
            layoutApplyRoutine = null;
        }

        gameObject.SetActive(false);
    }

    private void ResolveChoices()
    {
        List<BattleNextNodeChoiceButton> resolved = new(
            GetComponentsInChildren<BattleNextNodeChoiceButton>(true));

        if (choicePrefab != null)
        {
            while (resolved.Count < maxChoiceCount)
            {
                BattleNextNodeChoiceButton choice = Instantiate(choicePrefab, transform);
                choice.name = $"NextNodeChoice_{resolved.Count + 1}";
                resolved.Add(choice);
            }
        }

        // 이름에 붙은 번호를 우선 사용해서 Inspector의 1/2/3/4 설정과
        // 실제 NextNodeChoice_1/2/3/4가 항상 같은 순서로 대응되도록 합니다.
        resolved.Sort(CompareChoiceOrder);

        for (int i = 0; i < resolved.Count; i++)
            EnsureManualLayout(resolved[i]);

        choices = resolved.ToArray();
    }

    private IEnumerator ReapplyLayoutAfterUiUpdate(int visibleChoiceCount)
    {
        // SetActive/Bind 이후 같은 프레임의 LayoutGroup 계산이 끝난 뒤 다시 적용합니다.
        yield return null;

        if (!gameObject.activeInHierarchy)
        {
            layoutApplyRoutine = null;
            yield break;
        }

        ApplyChoiceTransforms(visibleChoiceCount);

        layoutApplyRoutine = null;
    }

    private void ApplyChoiceTransforms(int visibleChoiceCount)
    {
        if (choices == null || choices.Length == 0)
            return;

        ChoiceLayoutSet layoutSet = GetLayoutSet(visibleChoiceCount);
        if (layoutSet == null)
            return;

        int count = Mathf.Min(visibleChoiceCount, choices.Length);

        for (int i = 0; i < count; i++)
        {
            BattleNextNodeChoiceButton choice = choices[i];
            if (choice == null)
                continue;

            EnsureManualLayout(choice);

            RectTransform rectTransform = choice.transform as RectTransform;

            if (layoutSet.anchoredPositions != null &&
                i < layoutSet.anchoredPositions.Length)
            {
                Vector2 targetPosition = layoutSet.anchoredPositions[i];

                if (rectTransform != null)
                {
                    // LayoutGroup의 Driven 값 영향을 받지 않도록 위치를 직접 확정합니다.
                    rectTransform.anchoredPosition = targetPosition;
                }
                else
                {
                    Vector3 localPosition = choice.transform.localPosition;
                    localPosition.x = targetPosition.x;
                    localPosition.y = targetPosition.y;
                    choice.transform.localPosition = localPosition;
                }
            }

            Vector3 baseScale = Vector3.one;

            if (layoutSet.localScales != null && i < layoutSet.localScales.Length)
                baseScale = layoutSet.localScales[i];

            BattleNextNodeChoiceHoverScale hoverScale =
                choice.GetComponent<BattleNextNodeChoiceHoverScale>();

            if (hoverScale == null)
                hoverScale = choice.gameObject.AddComponent<BattleNextNodeChoiceHoverScale>();

            hoverScale.Configure(baseScale, hoverScaleMultiplier);
        }
    }

    private ChoiceLayoutSet GetLayoutSet(int visibleChoiceCount)
    {
        return visibleChoiceCount switch
        {
            1 => oneChoiceLayout,
            2 => twoChoiceLayout,
            3 => threeChoiceLayout,
            4 => fourChoiceLayout,
            _ => fourChoiceLayout
        };
    }

    private static void EnsureManualLayout(BattleNextNodeChoiceButton choice)
    {
        if (choice == null)
            return;

        // VerticalLayoutGroup 등이 Choice의 위치를 자동 제어하지 않도록 제외합니다.
        LayoutElement layoutElement = choice.GetComponent<LayoutElement>();
        if (layoutElement == null)
            layoutElement = choice.gameObject.AddComponent<LayoutElement>();

        layoutElement.ignoreLayout = true;
    }

    private static int CompareNodeTopToBottom(
        GeneratedMapNodeData a,
        GeneratedMapNodeData b)
    {
        if (ReferenceEquals(a, b))
            return 0;

        if (a == null)
            return 1;

        if (b == null)
            return -1;

        int yCompare = b.Position.y.CompareTo(a.Position.y);
        if (yCompare != 0)
            return yCompare;

        // 같은 높이에 있는 경우에도 실행마다 순서가 흔들리지 않도록 고정합니다.
        return a.NodeIndex.CompareTo(b.NodeIndex);
    }

    private static int CompareChoiceOrder(
        BattleNextNodeChoiceButton a,
        BattleNextNodeChoiceButton b)
    {
        if (ReferenceEquals(a, b))
            return 0;

        if (a == null)
            return 1;

        if (b == null)
            return -1;

        int aNumber = GetChoiceNumber(a.name);
        int bNumber = GetChoiceNumber(b.name);

        if (aNumber != bNumber)
            return aNumber.CompareTo(bNumber);

        return a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex());
    }

    private static int GetChoiceNumber(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return int.MaxValue;

        const string prefix = "NextNodeChoice_";
        int prefixIndex = objectName.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
        if (prefixIndex < 0)
            return int.MaxValue;

        string numberText = objectName.Substring(prefixIndex + prefix.Length);
        return int.TryParse(numberText, out int number)
            ? number
            : int.MaxValue;
    }
}
