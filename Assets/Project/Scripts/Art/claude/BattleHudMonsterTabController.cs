using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using UnityEngine;
using UnityEngine.UI;

// 몬스터 클릭 상태를 HUD 탭으로 보여 줍니다.
// - 몬스터를 클릭(월드/타임라인 아이콘)하면 캐릭터 선택이 풀리고, 카메라가 몬스터로 이동하며 monster 탭이 앞으로 나옵니다.
// - battle 탭을 누르면 마지막으로 선택했던 캐릭터를 다시 선택합니다. (캐릭터 선택이 몬스터 선택을 풉니다)
// - 다른 캐릭터를 선택하면 몬스터 선택이 풀리고 battle 탭으로 돌아갑니다. monster 탭은 숨기지 않습니다.
[DisallowMultipleComponent]
public class BattleHudMonsterTabController : MonoBehaviour
{
    [SerializeField] private BattleHudTabGroup tabGroup;

    [Tooltip("monster 탭 창의 내용(이름, 스킬, 상태이상)을 채우는 컴포넌트입니다.")]
    [SerializeField] private BattleHudMonsterTabContent monsterContent;

    [Tooltip("BattleHudTabGroup에서 monster 탭의 번호입니다.")]
    [SerializeField, Min(0)] private int monsterTabIndex = 2;

    [Tooltip("battle 탭 번호입니다. 몬스터 클릭 상태가 끝나면 이 탭으로 돌아가고, 이 탭을 누르면 마지막 캐릭터를 다시 선택합니다.")]
    [SerializeField, Min(0)] private int returnTabIndex = 0;

    [Tooltip("몬스터를 선택했을 때 캐릭터 선택과 같은 방식으로 카메라를 몬스터에 맞춥니다.")]
    [SerializeField] private bool focusCameraOnMonster = true;

    private CharacterRuntimeData lastSelectedCharacter;
    private BattleTimelineController timelineController;
    private Button battleTabButton;

    private void Awake()
    {
        if (tabGroup == null)
            tabGroup = GetComponent<BattleHudTabGroup>();
    }

    private void OnEnable()
    {
        MonsterUnit.MonsterInfoSelectionChanged += HandleMonsterSelectionChanged;
        BattleTimelineController.CharacterSelectionChanged += HandleCharacterSelectionChanged;
    }

    private void OnDisable()
    {
        MonsterUnit.MonsterInfoSelectionChanged -= HandleMonsterSelectionChanged;
        BattleTimelineController.CharacterSelectionChanged -= HandleCharacterSelectionChanged;
        if (battleTabButton != null)
        {
            battleTabButton.onClick.RemoveListener(HandleBattleTabClicked);
            battleTabButton = null;
        }
    }

    private void Start()
    {
        if (tabGroup == null)
            return;

        // monster 탭은 항상 보입니다. (클릭은 탭 설정의 Clickable로 막습니다)
        tabGroup.SetTabVisible(monsterTabIndex, true);

        battleTabButton = tabGroup.GetTabButton(returnTabIndex);
        if (battleTabButton != null)
            battleTabButton.onClick.AddListener(HandleBattleTabClicked);

        EnsureTimelineController();
        if (timelineController != null && timelineController.SelectedCharacter != null)
            lastSelectedCharacter = timelineController.SelectedCharacter;

        if (MonsterUnit.CurrentInfoSelectedMonster != null)
        {
            if (monsterContent != null)
                monsterContent.Bind(MonsterUnit.CurrentInfoSelectedMonster);
            tabGroup.Show(monsterTabIndex);
        }
        else if (monsterContent != null)
        {
            monsterContent.Clear();
        }
    }

    private void HandleMonsterSelectionChanged(MonsterUnit monster)
    {
        if (tabGroup == null)
            return;

        if (monster != null)
        {
            tabGroup.SetTabVisible(monsterTabIndex, true);
            if (monsterContent != null)
                monsterContent.Bind(monster);
            tabGroup.Show(monsterTabIndex);
            FocusCameraOnMonster(monster);
            return;
        }

        if (monsterContent != null)
            monsterContent.Clear();

        if (tabGroup.CurrentIndex == monsterTabIndex)
            tabGroup.Show(returnTabIndex);
    }

    private void HandleCharacterSelectionChanged(CharacterRuntimeData runtime)
    {
        if (runtime == null)
            return;

        lastSelectedCharacter = runtime;

        // 다른 캐릭터를 선택하면 몬스터 클릭 상태를 끝냅니다.
        if (MonsterUnit.CurrentInfoSelectedMonster != null)
            MonsterUnit.ClearMonsterInfoSelection();
        else if (tabGroup != null && tabGroup.CurrentIndex == monsterTabIndex)
            tabGroup.Show(returnTabIndex);
    }

    private void HandleBattleTabClicked()
    {
        if (tabGroup != null && tabGroup.GetComponent<BattleCharacterPanelUI>()?.IsShowingRewardBag == true)
            return;
        EnsureTimelineController();
        if (timelineController == null || timelineController.SelectedCharacter != null)
            return;

        if (lastSelectedCharacter == null || lastSelectedCharacter.IsDead)
            return;

        // 마지막 캐릭터를 다시 선택합니다. 카메라 이동과 몬스터 선택 해제는 캐릭터 선택 흐름이 처리합니다.
        timelineController.SelectCharacter(lastSelectedCharacter);
    }

    private void FocusCameraOnMonster(MonsterUnit monster)
    {
        if (!focusCameraOnMonster || monster == null)
            return;

        BattleCameraController cameraController = BattleCameraController.Instance;
        if (cameraController != null)
            cameraController.FocusOnCharacterSelection(monster.transform, monster.MainGridIndex);
    }

    private void EnsureTimelineController()
    {
        if (timelineController == null)
            timelineController = FindFirstObjectByType<BattleTimelineController>(FindObjectsInactive.Include);
    }
}
