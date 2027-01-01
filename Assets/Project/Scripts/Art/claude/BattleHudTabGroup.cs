using System;
using UnityEngine;
using UnityEngine.UI;

// BattleCharacterPanel 안의 battle / bag 그룹을 탭처럼 전환합니다.
// 탭 버튼을 누르면 해당 그룹이 앞으로 나오고, 뒤로 간 그룹은 마우스 입력을 받지 않습니다.
// 탭 버튼 자체는 뒤에 있어도 누를 수 있습니다.
[DisallowMultipleComponent]
public class BattleHudTabGroup : MonoBehaviour
{
    [Serializable]
    public class Tab
    {
        [Tooltip("앞/뒤로 전환할 그룹 루트입니다. 예: battle, bag")]
        public RectTransform root;

        [Tooltip("이 그룹을 앞으로 가져오는 탭 버튼입니다.")]
        public Button button;

        [Tooltip("탭이 앞으로 나올 때 Selected Back Color로 바뀌는 탭 버튼의 Back 이미지입니다.")]
        public Image backImage;

        [Tooltip("탭 버튼의 아이콘 이미지입니다. 선택불가 탭이 뒤에 있을 때 Unclickable Icon Color로 어두워집니다.")]
        public Image iconImage;

        [Tooltip("끄면 이 탭 버튼은 클릭과 마우스 반응을 받지 않습니다. (코드로만 앞으로 나옴)")]
        public bool clickable = true;


        [Tooltip("이 탭이 앞으로 나올 때 켜 줄 오브젝트입니다. (예: 꺼졌을 수 있는 BagPanel)")]
        public GameObject[] activateOnShow = Array.Empty<GameObject>();
    }

    [SerializeField] private Tab[] tabs = Array.Empty<Tab>();

    [Tooltip("시작할 때 앞에 둘 탭 번호입니다.")]
    [SerializeField, Min(0)] private int defaultTabIndex = 0;

    [Tooltip("선택된(앞에 있는) 탭 버튼의 Back 이미지 색입니다. 선택되지 않은 탭은 원래 색으로 돌아갑니다.")]
    [SerializeField] private Color selectedBackColor = new Color32(0x91, 0x86, 0x60, 0xFF);

    [Tooltip("선택불가(Clickable이 꺼진) 탭이 앞에 있지 않을 때의 Back 이미지 색입니다.")]
    [SerializeField] private Color unclickableBackColor = new Color32(0x4C, 0x4C, 0x4C, 0xFF);

    [Tooltip("선택불가(Clickable이 꺼진) 탭이 앞에 있지 않을 때의 아이콘 색입니다. 앞으로 나오면 원래 색으로 돌아갑니다.")]
    [SerializeField] private Color unclickableIconColor = new Color32(0x55, 0x55, 0x55, 0xFF);

    [Tooltip("탭 버튼을 누를 때(마우스/패드) 재생할 소리입니다. 탭이 자동으로 바뀔 때는 재생하지 않습니다.")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string tabClickSfxId = AudioIds.Sfx.NormalButtonClick;

    private CanvasGroup[] rootGroups;
    private CanvasGroup[] buttonGroups;
    private Color[] backOriginalColors;
    private Color[] iconOriginalColors;
    private int currentIndex = -1;

    public int CurrentIndex => currentIndex;

    private bool showingGamepadEffects = true;
    internal static bool ShowingGamepadEffects => Current != null && Current.showingGamepadEffects;

    internal static void ToggleGamepadEffects()
    {
        if (Current != null)
            Current.showingGamepadEffects = !Current.showingGamepadEffects;
    }

    // 잠기면 현재 탭 이외로 전환할 수 없습니다. (전투 보상 중 등)
    public bool Locked { get; set; }

    // 지금 활성화된 탭 그룹 (패드 RT 탭 전환에서 사용)
    public static BattleHudTabGroup Current { get; private set; }

    private void Awake()
    {
        CacheGroups();
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            if (tabs[i] != null && tabs[i].button != null && tabs[i].clickable)
                tabs[i].button.onClick.AddListener(() =>
                {
                    if (Locked && index != currentIndex) return;
                    AudioManager.Instance?.PlaySfx(tabClickSfxId);
                    if (TryGetComponent(out BattleHudMonsterTabController monsters) &&
                        monsters.TryHandleTabClick(index)) return;
                    Show(index);
                });
        }
    }

    private void OnEnable()
    {
        Current = this;
        if (currentIndex < 0)
            Show(Mathf.Clamp(defaultTabIndex, 0, Mathf.Max(0, tabs.Length - 1)));
        else
            Show(currentIndex);
    }

    private void OnDisable()
    {
        if (Current == this)
            Current = null;
    }

    // 다음 클릭 가능한 탭으로 넘깁니다. (패드 RT)
    // Clickable이 꺼졌거나 숨겨진 탭은 건너뛰고, 탭 버튼이 있으면 마우스 클릭과 같은 동작(onClick)을 실행합니다.
    public bool ShowNextClickable()
    {
        if (Locked)
            return false;

        if (tabs == null || tabs.Length == 0)
            return false;

        int start = currentIndex < 0 ? 0 : currentIndex;
        for (int step = 1; step <= tabs.Length; step++)
        {
            int i = (start + step) % tabs.Length;
            if (i == currentIndex)
                break;

            Tab tab = tabs[i];
            if (tab == null || tab.root == null || !tab.clickable || !tab.root.gameObject.activeInHierarchy)
                continue;

            if (tab.button != null && tab.button.isActiveAndEnabled && tab.button.interactable)
                tab.button.onClick.Invoke();
            else
                Show(i);
            return true;
        }

        return false;
    }

    public void Show(int index)
    {
        if (tabs == null || index < 0 || index >= tabs.Length || tabs[index] == null || tabs[index].root == null)
            return;

        if (Locked && index != currentIndex)
            return;

        CacheGroups();
        currentIndex = index;
        if (index == 0)
            GetComponent<BattleCharacterPanelUI>()?.PreviewRewardSkills();

        // 탭 그룹끼리만 순서를 바꿔, 툴팁 등 다른 형제 UI보다 위로 올라가지 않게 합니다.
        int topSibling = -1;
        for (int i = 0; i < tabs.Length; i++)
            if (tabs[i] != null && tabs[i].root != null)
                topSibling = Mathf.Max(topSibling, tabs[i].root.GetSiblingIndex());
        if (topSibling >= 0)
            tabs[index].root.SetSiblingIndex(topSibling);

        for (int i = 0; i < tabs.Length; i++)
        {
            if (tabs[i] == null || tabs[i].root == null)
                continue;

            bool front = i == index;
            CanvasGroup group = rootGroups[i];
            if (group != null)
            {
                group.blocksRaycasts = front;
                group.interactable = front;
            }

            // 탭 버튼은 그룹이 뒤에 있어도 눌릴 수 있게 부모 그룹 설정을 무시합니다.
            CanvasGroup buttonGroup = buttonGroups[i];
            if (buttonGroup != null)
            {
                buttonGroup.ignoreParentGroups = true;
                buttonGroup.blocksRaycasts = tabs[i].clickable;
                buttonGroup.interactable = true;
            }

            Image back = tabs[i].backImage;
            if (back != null)
                back.color = front ? selectedBackColor
                    : !tabs[i].clickable ? unclickableBackColor : backOriginalColors[i];

            Image icon = tabs[i].iconImage;
            if (icon != null && !tabs[i].clickable)
                icon.color = front ? iconOriginalColors[i] : unclickableIconColor;

            if (front && tabs[i].activateOnShow != null)
                foreach (GameObject target in tabs[i].activateOnShow)
                    if (target != null && !target.activeSelf)
                        target.SetActive(true);
        }
    }

    // 탭(그룹과 탭 버튼)을 보이거나 숨깁니다. 앞에 있던 탭을 숨기면 기본 탭으로 돌아갑니다.
    public void SetTabVisible(int index, bool visible)
    {
        if (tabs == null || index < 0 || index >= tabs.Length || tabs[index] == null || tabs[index].root == null)
            return;

        if (tabs[index].root.gameObject.activeSelf != visible)
            tabs[index].root.gameObject.SetActive(visible);

        if (!visible && currentIndex == index)
            Show(Mathf.Clamp(defaultTabIndex, 0, Mathf.Max(0, tabs.Length - 1)));
    }

    public Button GetTabButton(int index) =>
        tabs != null && index >= 0 && index < tabs.Length && tabs[index] != null ? tabs[index].button : null;

    public bool IsTabVisible(int index) =>
        tabs != null && index >= 0 && index < tabs.Length && tabs[index] != null &&
        tabs[index].root != null && tabs[index].root.gameObject.activeSelf;

    private void CacheGroups()
    {
        if (rootGroups != null && rootGroups.Length == tabs.Length)
            return;

        rootGroups = new CanvasGroup[tabs.Length];
        buttonGroups = new CanvasGroup[tabs.Length];
        backOriginalColors = new Color[tabs.Length];
        iconOriginalColors = new Color[tabs.Length];
        for (int i = 0; i < tabs.Length; i++)
        {
            if (tabs[i] == null)
                continue;
            rootGroups[i] = GetOrAdd(tabs[i].root != null ? tabs[i].root.gameObject : null);
            buttonGroups[i] = GetOrAdd(tabs[i].button != null ? tabs[i].button.gameObject : null);
            backOriginalColors[i] = tabs[i].backImage != null ? tabs[i].backImage.color : Color.white;
            iconOriginalColors[i] = tabs[i].iconImage != null ? tabs[i].iconImage.color : Color.white;
        }
    }

    private static CanvasGroup GetOrAdd(GameObject target)
    {
        if (target == null)
            return null;
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        return group != null ? group : target.AddComponent<CanvasGroup>();
    }
}
