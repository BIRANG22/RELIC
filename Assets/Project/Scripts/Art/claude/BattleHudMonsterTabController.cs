using System.Collections.Generic;
using TMPro;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
﻿using Relic.Gameplay.Data;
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

    [SerializeField] private BattleRoomLoader room;
    [SerializeField] private RectTransform typeRoot;
    [SerializeField] private RectTransform typeContent;
    [SerializeField] private Button typeButtonPrefab;

    private static readonly Color SelectedLine = new Color32(0x7E, 0x23, 0x23, 0xFF);
    private readonly List<(MonsterUnit unit, Button button, TMP_Text label, Image line, Color normal, float nameAlpha)> typeButtons = new();
    private float typeProgress;
    internal static MonsterUnit FocusedMonster { get; private set; }
    [SerializeField] private TMP_Text previousHint;
    [SerializeField] private TMP_Text nextHint;

    internal void StepMonster(int step)
    {
        if (tabGroup == null || tabGroup.Locked || tabGroup.CurrentIndex != monsterTabIndex) return;
        RefreshTypeButtons();
        int count = typeButtons.Count;
        if (count < 2) return;
        int index = typeButtons.FindIndex(item => item.unit == MonsterUnit.CurrentInfoSelectedMonster);
        int target = index < 0 ? 0 : (index + step + count) % count;
        typeButtons[target].unit.SelectForInfoFromTimeline();
    }

    private void RefreshTriggerHints(bool visible)
    {
        if (previousHint == null || nextHint == null) return;
        var profile = GamepadNavigationRouter.ActiveProfile;
        var pad = UnityEngine.InputSystem.Gamepad.current;
        bool show = visible && typeButtons.Count > 1 && !tabGroup.Locked && profile != null && pad != null &&
            GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.AreControlHintsSuppressed &&
            !UIPanelButton.IsMenuPanelOpen && UIManager.Instance?.IsConfirmDialogOpen != true;
        previousHint.gameObject.SetActive(show);
        nextHint.gameObject.SetActive(show);
        if (!show) return;
        var layout = typeContent.GetComponent<HorizontalLayoutGroup>();
        float spacing = layout != null ? layout.spacing : 0f;
        float width = ((RectTransform)typeButtons[0].button.transform).rect.width;
        float x = (width * typeButtons.Count + spacing * (typeButtons.Count - 1)) * 0.5f + 26f;
        previousHint.rectTransform.anchoredPosition = new Vector2(-x, 0f);
        nextHint.rectTransform.anchoredPosition = new Vector2(x, 0f);
        profile.ApplyIcons(previousHint, pad);
        profile.ApplyIcons(nextHint, pad);
        previousHint.text = profile.Icon(UnityEngine.InputSystem.LowLevel.GamepadButton.LeftTrigger, pad);
        nextHint.text = profile.Icon(UnityEngine.InputSystem.LowLevel.GamepadButton.RightTrigger, pad);
    }

    internal bool TryHandleTabClick(int index)
    {
        if (index != monsterTabIndex || room == null || typeButtonPrefab == null) return false;
        RefreshTypeButtons();
        if (typeButtons.Count > 0)
            typeButtons[0].unit.SelectForInfoFromTimeline(playSound: false); // 탭 버튼이 이미 클릭음을 냅니다.
        return true;
    }

    private void RefreshTypeButtons()
    {
        if (room == null || typeContent == null || typeButtonPrefab == null) return;
        bool changed = false;
        int count = 0;
        var units = room.SpawnedMonsterUnits;
        for (int i = 0; i < units.Count; i++)
        {
            MonsterUnit unit = units[i];
            if (unit == null || !unit.isActiveAndEnabled || unit.RuntimeData == null || unit.RuntimeData.IsDead)
                continue;
            if (count >= typeButtons.Count || typeButtons[count].unit != unit)
            {
                RemoveButtonsFrom(count);
                Button button = Instantiate(typeButtonPrefab, typeContent, false);
                TMP_Text label = button.transform.Find("Name").GetComponent<TMP_Text>();
                label.enableAutoSizing = true;
                label.fontSizeMax = label.fontSize;
                label.fontSizeMin = label.fontSizeMax * 0.5f;
                button.onClick.AddListener(() =>
                {
                    if (unit != null && unit.isActiveAndEnabled && !tabGroup.Locked &&
                        tabGroup.CurrentIndex == monsterTabIndex)
                        unit.SelectForInfoFromTimeline();
                });
                Image line = button.transform.Find("Line").GetComponent<Image>();
                typeButtons.Add((unit, button, label, line, line.color, label.alpha));
                changed = true;
            }
            count++;
        }
        changed |= count != typeButtons.Count;
        RemoveButtonsFrom(count);
        if (changed) RefreshTypeNames(null);
    }

    private static void SetTypeName(MonsterUnit unit, TMP_Text label)
    {
        var runtime = unit.RuntimeData;
        if (runtime == null) return;
        string display = runtime.GetDisplayName();
        label.text = !string.IsNullOrWhiteSpace(display) ? display :
            !string.IsNullOrWhiteSpace(runtime.Name) ? runtime.Name : runtime.MonsterId;
    }

    private void RefreshTypeNames(Locale locale)
    {
        foreach (var item in typeButtons)
            if (item.unit != null) SetTypeName(item.unit, item.label);
    }

    private void RemoveButtonsFrom(int first)
    {
        for (int i = typeButtons.Count - 1; i >= first; i--)
        {
            var button = typeButtons[i].button;
            typeButtons.RemoveAt(i);
            button.gameObject.SetActive(false);
            Destroy(button.gameObject);
        }
    }

    private void LateUpdate()
    {
        FocusedMonster = null;
        if (tabGroup == null) return;
        if (tabGroup.CurrentIndex == monsterTabIndex)
        {
            FocusedMonster = monsterContent != null ? monsterContent.BoundMonster : null;
            if (FocusedMonster == null) FocusedMonster = MonsterUnit.CurrentInfoSelectedMonster;
        }
        if (typeRoot == null) return;
        bool inBattle = tabGroup.GetTabButton(monsterTabIndex) is Button tab && tab.gameObject.activeInHierarchy;
        if (inBattle) RefreshTypeButtons();
        else if (typeButtons.Count > 0) RemoveButtonsFrom(0);
        bool visible = inBattle && tabGroup.CurrentIndex == monsterTabIndex && typeButtons.Count > 0;
        RefreshTriggerHints(visible);
        typeProgress = Mathf.MoveTowards(typeProgress, visible ? 1f : 0f, Time.unscaledDeltaTime / 0.2f);
        Vector2 position = typeRoot.anchoredPosition;
        position.y = Mathf.SmoothStep(165f, 185f, typeProgress);
        typeRoot.anchoredPosition = position;
        MonsterUnit selected = visible ? FocusedMonster : null;
        foreach (var item in typeButtons)
        {
            item.line.color = item.unit == selected ? SelectedLine : item.normal;
            float alpha = visible ? item.nameAlpha : 0f;
            if (item.label.alpha != alpha) item.label.alpha = alpha;
        }
    }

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
        LocalizationSettings.SelectedLocaleChanged += RefreshTypeNames;
        MonsterUnit.MonsterInfoSelectionChanged += HandleMonsterSelectionChanged;
        BattleTimelineController.CharacterSelectionChanged += HandleCharacterSelectionChanged;
    }

    private void OnDisable()
    {
        FocusedMonster = null;
        LocalizationSettings.SelectedLocaleChanged -= RefreshTypeNames;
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
        // 탭 버튼이 이미 클릭음을 내므로 선택 소리는 내지 않습니다.
        timelineController.SelectCharacter(lastSelectedCharacter, playSound: false);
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
