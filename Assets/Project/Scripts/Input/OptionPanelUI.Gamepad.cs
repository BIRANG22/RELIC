using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

public partial class OptionPanelUI
{
    [Header("Control device selector")]
    [SerializeField] private GamepadControlProfile gamepadProfile;
    [SerializeField] private Button keyboardDeviceButton;
    [SerializeField] private Button gamepadDeviceButton;
    [SerializeField] private TMP_Text keyboardDeviceText;
    [SerializeField] private TMP_Text gamepadDeviceText;
    [SerializeField] private TMP_Text gamepadBindingHelp;
    [SerializeField] private TMP_Text controlDeviceLabel;
    [SerializeField] private TMP_Text controlDeviceValue;
    [Header("Gamepad vibration")]
    [SerializeField] private Button vibrationPreviousButton;
    [SerializeField] private Button vibrationNextButton;
    [SerializeField] private TMP_Text vibrationLabel;
    [SerializeField] private TMP_Text vibrationValue;
    private const int PadBindingRowCount = (int)GamepadControlProfile.Binding.Character3 + 1;
    private const float PadCaptureCancelHoldDuration = 0.5f;
    private const string ControlDevicePreferenceKey = "Option.ControlDevice";

    private enum ControlDeviceMode { KeyboardMouse = 0, Gamepad = 1, Automatic = 2 }

    private ControlDeviceMode controlDeviceMode;
    private bool showPadBindings;
    private float fixedControlWarningUntil;
    private GamepadControlProfile.Binding? capturingPadBinding;
    private float padCaptureDeadline;
    private float padCaptureCancelPressedAt = -1f;
    private bool padCaptureArmed;
    private Gamepad displayedPad;
    private static OptionPanelUI captureOwner;
    private static int captureEndFrame = -10;
    public static bool BlockGamepadNavigation => Time.frameCount <= captureEndFrame + 1 ||
        (captureOwner != null && captureOwner.isActiveAndEnabled &&
         (captureOwner.capturingPadBinding.HasValue || captureOwner.capturingShortcut.HasValue));

    public bool GamepadAdjustRow(GameObject selected, int direction, Action<Button> activate = null)
    {
        if (selected == null || direction == 0) return false;
        Button[] previous = { tutorialPreviousButton, battlePresentationSpeedPreviousButton, languagePreviousButton, keyboardDeviceButton, vibrationPreviousButton,
            resolutionPreviousButton, displayModePreviousButton, frameRatePreviousButton, backgroundAudioPreviousButton };
        Button[] next = { tutorialNextButton, battlePresentationSpeedNextButton, languageNextButton, gamepadDeviceButton, vibrationNextButton,
            resolutionNextButton, displayModeNextButton, frameRateNextButton, backgroundAudioNextButton };
        for (int i = 0; i < previous.Length; i++)
        {
            if ((previous[i] == null || selected != previous[i].gameObject) && (next[i] == null || selected != next[i].gameObject)) continue;
            var button = direction < 0 ? previous[i] : next[i];
            if (button != null && GamepadNavigationScope.IsUsable(button.gameObject))
            {
                if (activate != null) activate(button);
                else button.onClick.Invoke();
            }
            return true;
        }
        return false;
    }
    private void BindControlDeviceSelectors()
    {
        keyboardDeviceButton?.onClick.AddListener(SelectPreviousControlDevice);
        gamepadDeviceButton?.onClick.AddListener(SelectNextControlDevice);
        vibrationPreviousButton?.onClick.AddListener(ToggleVibration);
        vibrationNextButton?.onClick.AddListener(ToggleVibration);
        captureOwner = this;
        GamepadNavigationRouter.InputDeviceChanged += OnInputDeviceChanged;
        int savedMode = PlayerPrefs.GetInt(ControlDevicePreferenceKey, (int)ControlDeviceMode.Automatic);
        ControlDeviceMode mode = Enum.IsDefined(typeof(ControlDeviceMode), savedMode)
            ? (ControlDeviceMode)savedMode
            : ControlDeviceMode.Automatic;
        SelectControlDevice(mode, saveSelection: false);
    }
    private void UnbindControlDeviceSelectors()
    {
        GamepadNavigationRouter.InputDeviceChanged -= OnInputDeviceChanged;
        keyboardDeviceButton?.onClick.RemoveListener(SelectPreviousControlDevice);
        gamepadDeviceButton?.onClick.RemoveListener(SelectNextControlDevice);
        vibrationPreviousButton?.onClick.RemoveListener(ToggleVibration);
        vibrationNextButton?.onClick.RemoveListener(ToggleVibration);
        if (capturingPadBinding.HasValue || capturingShortcut.HasValue) captureEndFrame = Time.frameCount;
        capturingPadBinding = null;
        fixedControlWarningUntil = 0f;
        if (captureOwner == this) captureOwner = null;
    }
    private void SelectPreviousControlDevice() => CycleControlDevice(-1);
    private void SelectNextControlDevice() => CycleControlDevice(1);

    private void CycleControlDevice(int direction)
    {
        ControlDeviceMode current = pendingControlDeviceMode ?? controlDeviceMode;
        const int modeCount = (int)ControlDeviceMode.Automatic + 1;
        var selected = (ControlDeviceMode)(((int)current + modeCount + direction) % modeCount);
        if (selected == ControlDeviceMode.Gamepad && gamepadProfile == null)
            selected = (ControlDeviceMode)(((int)selected + modeCount + direction) % modeCount);

        pendingControlDeviceMode = selected != controlDeviceMode ? selected : null;
        RefreshShortcutRows();
        UpdateSaveOptionsButton();
    }

    private void SelectControlDevice(ControlDeviceMode mode, bool saveSelection = true)
    {
        if (capturingPadBinding.HasValue || capturingShortcut.HasValue) captureEndFrame = Time.frameCount;
        capturingPadBinding = null;
        capturingShortcut = null;
        fixedControlWarningUntil = 0f;
        controlDeviceMode = mode;
        if (saveSelection)
        {
            PlayerPrefs.SetInt(ControlDevicePreferenceKey, (int)mode);
            PlayerPrefs.Save();
        }

        RefreshShortcutRows();
        if (control != null && control.GetComponentInParent<ScrollRect>() is ScrollRect scroll)
            scroll.verticalNormalizedPosition = 1;
    }

    private bool ResolvePadBindings()
    {
        ControlDeviceMode mode = pendingControlDeviceMode ?? controlDeviceMode;
        return gamepadProfile != null && (mode == ControlDeviceMode.Gamepad ||
            (mode == ControlDeviceMode.Automatic && GamepadNavigationRouter.UsingGamepad));
    }

    private void OnInputDeviceChanged()
    {
        if (!isActiveAndEnabled || capturingPadBinding.HasValue || capturingShortcut.HasValue ||
            showPadBindings == ResolvePadBindings())
            return;

        fixedControlWarningUntil = 0f;
        RefreshShortcutRows();
    }
    private void ToggleVibration()
    {
        GamepadBattleHaptics.SetVibrationEnabled(!GamepadBattleHaptics.VibrationEnabled);
        RefreshVibrationLabels();
    }
    private void RefreshVibrationLabels()
    {
        PrepareOptionLocalizedText(vibrationLabel);
        if (vibrationValue != null)
        {
            if (vibrationValue.GetComponent<LocalizationAutoBindingIgnore>() == null)
                vibrationValue.gameObject.AddComponent<LocalizationAutoBindingIgnore>();
            LocalizedTMPText.ProtectDynamicOwnership(vibrationValue);
            vibrationValue.text = GamepadBattleHaptics.VibrationEnabled
                ? LocalizedOptionText("켜기", "On", "オン", "开启", "開啟", "Activado")
                : LocalizedOptionText("끄기", "Off", "オフ", "关闭", "關閉", "Desactivado");
            PrepareOptionLocalizedText(vibrationValue);
        }
    }
    private void RefreshDeviceLabels()
    {
        ControlDeviceMode selectedMode = pendingControlDeviceMode ?? controlDeviceMode;
        RefreshVibrationLabels();
        PrepareOptionLocalizedText(controlDeviceLabel);
        if (controlDeviceValue != null)
        {
            if (controlDeviceValue.GetComponent<LocalizationAutoBindingIgnore>() == null)
                controlDeviceValue.gameObject.AddComponent<LocalizationAutoBindingIgnore>();
            LocalizedTMPText.ProtectDynamicOwnership(controlDeviceValue);
            controlDeviceValue.text = selectedMode switch
            {
                ControlDeviceMode.Automatic => LocalizedOptionText("자동", "Automatic", "自動", "自动", "自動", "Automático"),
                ControlDeviceMode.Gamepad => LocalizedOptionText("패드", "Gamepad", "ゲームパッド", "手柄", "控制器", "Mando"),
                _ => LocalizedOptionText("키보드+마우스", "Keyboard + Mouse", "キーボード＋マウス", "键盘+鼠标", "鍵盤+滑鼠", "Teclado + ratón")
            };
            PrepareOptionLocalizedText(controlDeviceValue);
        }
        if (keyboardDeviceText != null)
        {
            keyboardDeviceText.text = (selectedMode == ControlDeviceMode.KeyboardMouse ? "● " : "○ ") +
                LocalizedOptionText("키보드+마우스", "Keyboard + Mouse", "キーボード＋マウス", "键盘+鼠标", "鍵盤+滑鼠", "Teclado + ratón");
            PrepareOptionLocalizedText(keyboardDeviceText);
        }
        if (gamepadDeviceText != null)
        {
            gamepadDeviceText.text = (selectedMode == ControlDeviceMode.Gamepad ? "● " : "○ ") +
                LocalizedOptionText("패드", "Gamepad", "ゲームパッド", "手柄", "控制器", "Mando");
            PrepareOptionLocalizedText(gamepadDeviceText);
        }
        if (gamepadBindingHelp != null)
            RefreshBindingHelp();
    }

    private void RefreshBindingHelp()
    {
        Gamepad pad = Gamepad.current;
        bool showWarning = fixedControlWarningUntil > Time.unscaledTime;
        bool keyboardCapture = !showPadBindings && IsCapturingKeyboardShortcut;
        LocalizedTMPText.ProtectDynamicOwnership(gamepadBindingHelp);
        bool visible = showWarning || keyboardCapture || (showPadBindings && (pad == null || capturingPadBinding.HasValue));
        gamepadBindingHelp.gameObject.SetActive(visible);
        if (!visible)
            return;

        if (keyboardCapture)
        {
            gamepadBindingHelp.text = LocalizedOptionText(
                "키를 누르세요 · Backspace 취소", "Press a key · Backspace to cancel",
                "キーを押す · Backspace でキャンセル", "按下按键 · Backspace 取消",
                "按下按鍵 · Backspace 取消", "Pulsa una tecla · Retroceso para cancelar");
        }
        else if (showWarning)
        {
            gamepadBindingHelp.text = LocalizedOptionText("이 조작은 변경할 수 없습니다.", "This control cannot be changed.", "この操作は変更できません。", "此操作无法更改。", "此操作無法變更。", "Este control no se puede cambiar.");
        }
        else if (pad == null)
        {
            gamepadBindingHelp.text = LocalizedOptionText("버튼을 변경하려면 패드를 연결하세요.", "Connect a gamepad to change buttons.", "変更するにはゲームパッドを接続してください。", "请连接手柄以修改按钮。", "請連接控制器以修改按鈕。", "Conecta un mando para cambiar los botones.");
        }
        else
        {
            gamepadProfile.ApplyIcons(gamepadBindingHelp, pad);
            string cancelIcon = gamepadProfile.Icon(gamepadProfile.Cancel, pad);
            gamepadBindingHelp.text = string.Format(
                LocalizedOptionText(
                    "버튼을 누르세요 · {0} 길게 눌러 취소 / 10초 후 취소",
                    "Press a button · Hold {0} to cancel / Times out after 10s",
                    "ボタンを押す · {0} 長押しでキャンセル / 10秒で自動キャンセル",
                    "按下按钮 · 长按 {0} 取消 / 10 秒后自动取消",
                    "按下按鈕 · 長按 {0} 取消 / 10 秒後自動取消",
                    "Pulsa un botón · Mantén {0} para cancelar / Se cancela a los 10 s"),
                cancelIcon);
        }

        PrepareOptionLocalizedText(gamepadBindingHelp);
    }
    private void ShowFixedControlWarning()
    {
        fixedControlWarningUntil = Time.unscaledTime + 2f;
        if (gamepadBindingHelp != null)
            RefreshBindingHelp();
    }

    private static string ConfirmOrSelectLabel() =>
        LocalizedOptionText("확인 / 선택", "Confirm / Select", "決定 / 選択", "确认 / 选择", "確認 / 選擇", "Confirmar / Seleccionar");

    private static string CancelControlLabel() =>
        LocalizedOptionText("취소", "Cancel", "キャンセル", "取消", "取消", "Cancelar");

    private static string TimelineChangeLabel() =>
        LocalizedOptionText("타임라인 변경", "Switch timeline slot", "タイムライン切替", "切换时间轴", "切換時間軸", "Cambiar ranura de la cronología");

    private void SetControlGuideRow(ShortcutRow row, string label, string input)
    {
        if (row?.nameText == null || row.keyText == null)
            return;

        LocalizedTMPText.ProtectDynamicOwnership(row.nameText);
        LocalizedTMPText.ProtectDynamicOwnership(row.keyText);
        row.CaptureColors();
        row.nameText.transform.parent.gameObject.SetActive(true);
        row.nameText.text = label;
        if (showPadBindings)
            gamepadProfile.ApplyIcons(row.keyText, Gamepad.current);
        row.keyText.text = input;
        row.keyText.color = row.normalTextColor;
        if (row.keyButton?.image != null)
            row.keyButton.image.color = row.normalButtonColor;
        PrepareOptionLocalizedText(row.nameText);
        PrepareOptionLocalizedText(row.keyText);
    }

    private static bool IsFixedPadRow(int index) =>
        index >= PadBindingRowCount;

    private void BeginPadCapture(BattleShortcutAction action)
    {
        int index = Array.FindIndex(shortcutRows, row => row != null && row.action == action);
        if (IsFixedPadRow(index))
        {
            ShowFixedControlWarning();
            return;
        }

        bool cycle = action == BattleShortcutAction.CycleCharacter;
        if (!cycle && index < 0) return;
        BeginPadBinding(cycle ? GamepadControlProfile.Binding.CycleCharacter : (GamepadControlProfile.Binding)index);
    }

    private void OnConfirmOrLogGuideClicked()
    {
        if (showPadBindings) BeginPadBinding(GamepadControlProfile.Binding.BattleLog);
        else ShowFixedControlWarning();
    }

    private void BeginPadBinding(GamepadControlProfile.Binding binding)
    {
        if (Gamepad.current == null) return;
        fixedControlWarningUntil = 0f;
        capturingShortcut = null;
        captureOwner = this;
        capturingPadBinding = binding;
        padCaptureDeadline = Time.unscaledTime + 10f;
        padCaptureCancelPressedAt = -1f;
        padCaptureArmed = false;
        RefreshPadRows();
    }
    private bool UpdatePadCapture()
    {
        if (fixedControlWarningUntil > 0f && Time.unscaledTime >= fixedControlWarningUntil)
        {
            fixedControlWarningUntil = 0f;
            if (gamepadBindingHelp != null)
                RefreshBindingHelp();
        }

        if (displayedPad != Gamepad.current)
        {
            displayedPad = Gamepad.current;
            padCaptureCancelPressedAt = -1f;
            padCaptureArmed = false;
            if (showPadBindings) RefreshPadRows();
        }
        if (!capturingPadBinding.HasValue) return false;
        var pad = Gamepad.current;
        if (pad == null || controlContent == null || !controlContent.activeInHierarchy ||
            Time.unscaledTime >= padCaptureDeadline || (Keyboard.current?.escapeKey.wasPressedThisFrame ?? false))
        { EndPadCapture(); return true; }
        var captureButtons = capturingPadBinding.Value is GamepadControlProfile.Binding.Character1 or
            GamepadControlProfile.Binding.Character2 or GamepadControlProfile.Binding.Character3 or
            GamepadControlProfile.Binding.CycleCharacter or GamepadControlProfile.Binding.OpenSetup
            ? GamepadControlProfile.PartyButtons : GamepadControlProfile.RebindableButtons;
        if (!padCaptureArmed)
        {
            foreach (var button in captureButtons)
                if (pad[button].isPressed) return true;
            padCaptureArmed = true;
            return true;
        }
        var cancelButton = gamepadProfile.Cancel;
        var cancelControl = pad[cancelButton];
        if (cancelControl.wasPressedThisFrame)
            padCaptureCancelPressedAt = Time.unscaledTime;
        if (padCaptureCancelPressedAt >= 0f)
        {
            if (Time.unscaledTime - padCaptureCancelPressedAt >= PadCaptureCancelHoldDuration)
            {
                EndPadCapture();
            }
            else if (!cancelControl.isPressed)
            {
                ApplyPadBinding(cancelButton);
            }
            return true;
        }

        foreach (var button in captureButtons)
            if (pad[button].wasPressedThisFrame)
            {
                ApplyPadBinding(button);
                break;
            }
        return true;
    }
    private void ApplyPadBinding(GamepadButton button)
    {
        bool changed = gamepadProfile.SetBinding(capturingPadBinding.Value, button);
        EndPadCapture();
        if (!changed) ShowFixedControlWarning();
    }

    private void EndPadCapture()
    {
        capturingPadBinding = null;
        captureEndFrame = Time.frameCount;
        RefreshShortcutRows();
    }
    private bool HasCustomBindingsForSelectedDevice()
    {
        return showPadBindings
            ? gamepadProfile != null && gamepadProfile.HasCustomBindings()
            : BattleKeyboardShortcutBindings.HasCustomBindings();
    }

    private void ResetSelectedDeviceBindings()
    {
        if (!HasCustomBindingsForSelectedDevice())
        {
            ShowOptionWarning(LocalizedOptionText(
                "이미 기본값으로 설정되어 있습니다.", "Controls are already at their defaults.",
                "すでにデフォルト設定です。", "当前已是默认设置。", "目前已是預設設定。",
                "Los controles ya tienen sus valores predeterminados."));
            return;
        }

        capturingPadBinding = null;
        capturingShortcut = null;
        captureEndFrame = Time.frameCount;
        if (showPadBindings) gamepadProfile.ResetBindings();
        else BattleKeyboardShortcutBindings.ResetAll();
        RefreshShortcutRows();
    }
    private static string CharacterControlLabel(int index) =>
        LocalizedOptionText("캐릭터", "Character", "キャラクター", "角色", "角色", "Personaje") + " " + index;

    private static void SetDirectionIcon(ShortcutRow row, Texture2D texture)
    {
        if (row?.keyText == null) return;
        if (row.directionIcon == null && texture != null)
        {
            var image = new GameObject("DirectionIcon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.gameObject.layer = row.keyText.gameObject.layer;
            image.rectTransform.SetParent(row.keyText.transform, false);
            image.rectTransform.sizeDelta = new Vector2(35f, 35f);
            image.raycastTarget = false;
            row.directionIcon = image;
        }
        if (row.directionIcon == null) return;
        row.directionIcon.texture = texture;
        row.directionIcon.gameObject.SetActive(texture != null);
        if (texture != null) row.keyText.text = string.Empty;
    }

    private void RefreshPadRows()
    {
        RefreshDeviceLabels();
        string[] bindingLabels = {
            ConfirmOrSelectLabel(),
            LocalizedOptionText("취소 / 나가기", "Cancel / Back", "キャンセル / 戻る", "取消 / 返回", "取消 / 返回", "Cancelar / Volver"),
            LocalizedOptionText("이전 탭", "Previous tab", "前のタブ", "上个标签", "上個分頁", "Pestaña anterior"),
            LocalizedOptionText("다음 탭", "Next tab", "次のタブ", "下个标签", "下個分頁", "Pestaña siguiente"),
            LocalizedOptionText(
                "주 동작 / 턴 종료(홀드)",
                "Primary action / End turn (hold)",
                "主操作 / ターン終了（長押し）",
                "主要操作 / 结束回合（按住）",
                "主要操作 / 結束回合（按住）",
                "Acción principal / Terminar turno (mantener)"),
            LocalizedOptionText(
                "보조 동작 · 효과 보기 / 상태 효과(홀드)",
                "Secondary · Toggle effects / Status effects (hold)",
                "補助操作 · 効果表示切替 / 状態効果（長押し）",
                "辅助操作 · 切换效果显示 / 状态效果（按住）",
                "輔助操作 · 切換效果顯示 / 狀態效果（按住）",
                "Acción secundaria · Mostrar u ocultar efectos / Estados (mantener)"),
            LocalizedOptionText("영역 전환", "Switch area", "エリア切替", "切换区域", "切換區域", "Cambiar zona"),
            LocalizedOptionText("메뉴", "Menu", "メニュー", "菜单", "選單", "Menú"),
            CharacterControlLabel(1), CharacterControlLabel(2), CharacterControlLabel(3) };
        Gamepad pad = Gamepad.current;
        for (int i = 0; shortcutRows != null && i < Mathf.Min(bindingLabels.Length, shortcutRows.Length); i++)
        {
            var binding = (GamepadControlProfile.Binding)i;
            string icon = capturingPadBinding == binding ? "..." : gamepadProfile.Icon(gamepadProfile.GetBinding(binding), pad);
            bool party = i >= (int)GamepadControlProfile.Binding.Character1;
            SetControlGuideRow(shortcutRows[i], bindingLabels[i], icon);
            if (party)
                SetDirectionIcon(shortcutRows[i], capturingPadBinding == binding ? null :
                    gamepadProfile.PartyDirection(pad, gamepadProfile.PartyDirectionIndex(i - (int)GamepadControlProfile.Binding.Character1)));
        }

        var cycle = GamepadControlProfile.Binding.CycleCharacter;
        var cycleButton = gamepadProfile.GetBinding(cycle);
        SetControlGuideRow(cycleCharacterRow, GetShortcutActionName(BattleShortcutAction.CycleCharacter),
            capturingPadBinding == cycle ? "..." : gamepadProfile.Icon(cycleButton, pad));
        SetDirectionIcon(cycleCharacterRow, capturingPadBinding == cycle ? null :
            gamepadProfile.PartyDirection(pad, GamepadControlProfile.DirectionIndex(cycleButton)));

        string directions = gamepadProfile.LeftStickMovementIcon(pad) + " / " +
            (gamepadProfile.Icons(pad) != null ? "<sprite name=\"Dpad\">" : "D-pad");
        string[] guideLabels = {
            LocalizedOptionText("메뉴 이동", "Navigate menus", "メニュー移動", "菜单导航", "選單導覽", "Navegar por menús"),
            LocalizedOptionText("지도 이동(좌우) / 노드 선택(상하)", "Scroll map (left/right) / Move between nodes (up/down)", "マップ横スクロール / 次のノードを上下移動", "地图左右滚动 / 上下移动节点", "地圖左右捲動 / 上下移動節點", "Desplazar mapa (↔) / Moverse entre nodos (↕)"),
            LocalizedOptionText("커서 이동 / 클릭(R3)", "Move cursor / Click (R3)", "カーソル移動 / クリック(R3)", "移动光标 / 点击(R3)", "移動游標 / 點擊(R3)", "Mover cursor / Clic (R3)"),
            TimelineChangeLabel(),

            LocalizedOptionText("서브 전환", "Switch sub-tabs", "サブ切替", "切换子页", "切換子頁", "Cambiar subpestaña") };
        string[] guideInputs = {
            directions,
            gamepadProfile.LeftStickHorizontalIcon(pad) + " / " + gamepadProfile.LeftStickVerticalIcon(pad),
            gamepadProfile.Icons(pad) != null ? "<sprite name=\"R_2D\">" : "RS",
            gamepadProfile.Icon(GamepadButton.LeftShoulder, pad) + " / " + gamepadProfile.Icon(GamepadButton.RightShoulder, pad),

            gamepadProfile.Icon(GamepadButton.LeftTrigger, pad) + " / " + gamepadProfile.Icon(GamepadButton.RightTrigger, pad) };
        for (int i = 0; shortcutRows != null && i < guideLabels.Length && i + PadBindingRowCount < shortcutRows.Length; i++)
            SetControlGuideRow(shortcutRows[i + PadBindingRowCount], guideLabels[i], guideInputs[i]);

        SetControlGuideRow(confirmOrMenuGuide,
            LocalizedOptionText("전투 로그 열기/닫기", "Toggle battle log", "戦闘ログの表示切替",
                "切换战斗日志", "切換戰鬥紀錄", "Mostrar/ocultar registro de combate"),
            capturingPadBinding == GamepadControlProfile.Binding.BattleLog ? "..." : gamepadProfile.Icon(gamepadProfile.LogAction, pad));
        SetControlGuideRow(panelActionGuide,
            LocalizedOptionText("로그 스크롤", "Scroll log", "ログスクロール", "滚动日志", "捲動紀錄", "Desplazar registro"),
            gamepadProfile.Icon(GamepadButton.LeftTrigger, pad) + " + " + gamepadProfile.LeftStickVerticalIcon(pad));
        SetControlGuideRow(fourthConsumableGuide,
            LocalizedOptionText("세팅 열기", "Open setup", "編成を開く", "打开配置", "開啟配置", "Abrir preparación"),
            capturingPadBinding == GamepadControlProfile.Binding.OpenSetup ? "..." : gamepadProfile.Icon(gamepadProfile.SetupAction, pad));
        SetDirectionIcon(fourthConsumableGuide, capturingPadBinding == GamepadControlProfile.Binding.OpenSetup ? null :
            gamepadProfile.PartyDirection(pad, GamepadControlProfile.DirectionIndex(gamepadProfile.SetupAction)));
        if (shortcutRows != null)
        {
            for (int i = PadBindingRowCount + guideLabels.Length; i < shortcutRows.Length; i++)
                if (shortcutRows[i]?.nameText != null)
                    shortcutRows[i].nameText.transform.parent.gameObject.SetActive(false);
        }
    }
}
