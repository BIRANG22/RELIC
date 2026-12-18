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

        [Tooltip("이 탭이 앞으로 나올 때 켜 줄 오브젝트입니다. (예: 꺼졌을 수 있는 BagPanel)")]
        public GameObject[] activateOnShow = Array.Empty<GameObject>();
    }

    [SerializeField] private Tab[] tabs = Array.Empty<Tab>();

    [Tooltip("시작할 때 앞에 둘 탭 번호입니다.")]
    [SerializeField, Min(0)] private int defaultTabIndex = 0;

    [Tooltip("선택된(앞에 있는) 탭 버튼의 Back 이미지 색입니다. 선택되지 않은 탭은 원래 색으로 돌아갑니다.")]
    [SerializeField] private Color selectedBackColor = new Color32(0x91, 0x86, 0x60, 0xFF);

    private CanvasGroup[] rootGroups;
    private CanvasGroup[] buttonGroups;
    private Color[] backOriginalColors;
    private int currentIndex = -1;

    public int CurrentIndex => currentIndex;

    private void Awake()
    {
        CacheGroups();
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            if (tabs[i] != null && tabs[i].button != null)
                tabs[i].button.onClick.AddListener(() => Show(index));
        }
    }

    private void OnEnable()
    {
        if (currentIndex < 0)
            Show(Mathf.Clamp(defaultTabIndex, 0, Mathf.Max(0, tabs.Length - 1)));
        else
            Show(currentIndex);
    }

    public void Show(int index)
    {
        if (tabs == null || index < 0 || index >= tabs.Length || tabs[index] == null || tabs[index].root == null)
            return;

        CacheGroups();
        currentIndex = index;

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
                buttonGroup.blocksRaycasts = true;
                buttonGroup.interactable = true;
            }

            Image back = tabs[i].backImage;
            if (back != null)
                back.color = front ? selectedBackColor : backOriginalColors[i];

            if (front && tabs[i].activateOnShow != null)
                foreach (GameObject target in tabs[i].activateOnShow)
                    if (target != null && !target.activeSelf)
                        target.SetActive(true);
        }
    }

    private void CacheGroups()
    {
        if (rootGroups != null && rootGroups.Length == tabs.Length)
            return;

        rootGroups = new CanvasGroup[tabs.Length];
        buttonGroups = new CanvasGroup[tabs.Length];
        backOriginalColors = new Color[tabs.Length];
        for (int i = 0; i < tabs.Length; i++)
        {
            if (tabs[i] == null)
                continue;
            rootGroups[i] = GetOrAdd(tabs[i].root != null ? tabs[i].root.gameObject : null);
            buttonGroups[i] = GetOrAdd(tabs[i].button != null ? tabs[i].button.gameObject : null);
            backOriginalColors[i] = tabs[i].backImage != null ? tabs[i].backImage.color : Color.white;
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
