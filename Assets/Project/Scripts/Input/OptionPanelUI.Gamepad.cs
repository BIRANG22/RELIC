using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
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
    private const int MenuMovementRow = (int)GamepadControlProfile.Binding.Menu + 1;
    private const int MapMovementRow = MenuMovementRow + 1;
    private const float PadCaptureCancelHoldDuration = 0.5f;
    private const string ControlDevicePreferenceKey = "Option.ControlDevice";

    private enum ControlDeviceMode { KeyboardMouse = 0, Gamepad = 1, Automatic = 2 }

    private ControlDeviceMode controlDeviceMode;
    private bool showPadBindings;
    private float fixedPadBindingWarningUntil;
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
            resolutionPreviousButton, displayModePreviousButton, backgroundAudioPreviousButton };
        Button[] next = { tutorialNextButton, battlePresentationSpeedNextButton, languageNextButton, gamepadDeviceButton, vibrationNextButton,
            resolutionNextButton, displayModeNextButton, backgroundAudioNextButton };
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
        fixedPadBindingWarningUntil = 0f;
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
        RefreshDeviceLabels();
        UpdateSaveOptionsButton();
    }

    private void SelectControlDevice(ControlDeviceMode mode, bool saveSelection = true)
    {
        if (capturingPadBinding.HasValue || capturingShortcut.HasValue) captureEndFrame = Time.frameCount;
        capturingPadBinding = null;
        capturingShortcut = null;
        fixedPadBindingWarningUntil = 0f;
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

    private bool ResolvePadBindings() => gamepadProfile != null &&
        (controlDeviceMode == ControlDeviceMode.Gamepad ||
         (controlDeviceMode == ControlDeviceMode.Automatic && GamepadNavigationRouter.UsingGamepad));

    private void OnInputDeviceChanged()
    {
        if (!isActiveAndEnabled || capturingPadBinding.HasValue || capturingShortcut.HasValue ||
            showPadBindings == ResolvePadBindings())
            return;

        fixedPadBindingWarningUntil = 0f;
        RefreshShortcutRows();
    }
    private void ToggleVibration()
    {
        GamepadBattleHaptics.SetVibrationEnabled(!GamepadBattleHaptics.VibrationEnabled);
        RefreshVibrationLabels();
    }
    private void RefreshVibrationLabels()
    {
        if (vibrationLabel != null)
        {
            vibrationLabel.text = LocalizedOptionText("패드 진동", "Gamepad vibration", "ゲームパッド振動", "手柄振动", "控制器震動", "Vibración del mando");
            PrepareOptionLocalizedText(vibrationLabel);
        }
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
        if (controlDeviceLabel != null)
        {
            controlDeviceLabel.text = LocalizedOptionText("컨트롤러", "Controller", "コントローラー", "控制方式", "控制方式", "Controlador");
            PrepareOptionLocalizedText(controlDeviceLabel);
        }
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
        bool showWarning = fixedPadBindingWarningUntil > Time.unscaledTime;
        bool keyboardCapture = !showPadBindings && IsCapturingKeyboardShortcut;
        bool visible = keyboardCapture || (showPadBindings && (showWarning || pad == null || capturingPadBinding.HasValue));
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
    private void SetShortcutRowsVisible(bool pad)
    {
        if (shortcutRows == null) return;
        for (int i = 0; i < shortcutRows.Length; i++)
            if (shortcutRows[i]?.nameText != null)
                shortcutRows[i].nameText.transform.parent.gameObject.SetActive(!pad || i <= MapMovementRow);
    }
    private void BeginPadCapture(BattleShortcutAction action)
    {
        int index = Array.FindIndex(shortcutRows, row => row != null && row.action == action);
        if (index == MenuMovementRow || index == MapMovementRow)
        {
            fixedPadBindingWarningUntil = Time.unscaledTime + 2f;
            if (gamepadBindingHelp != null)
                RefreshBindingHelp();
            return;
        }

        if (index < 0 || index >= MenuMovementRow || Gamepad.current == null) return;
        fixedPadBindingWarningUntil = 0f;
        capturingShortcut = null;
        captureOwner = this;
        capturingPadBinding = (GamepadControlProfile.Binding)index;
        padCaptureDeadline = Time.unscaledTime + 10f;
        padCaptureCancelPressedAt = -1f;
        padCaptureArmed = false;
        RefreshPadRows();
    }
    private bool UpdatePadCapture()
    {
        if (fixedPadBindingWarningUntil > 0f && Time.unscaledTime >= fixedPadBindingWarningUntil)
        {
            fixedPadBindingWarningUntil = 0f;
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
        if (!padCaptureArmed)
        {
            foreach (var button in GamepadControlProfile.RebindableButtons)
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
                gamepadProfile.SetBinding(capturingPadBinding.Value, cancelButton);
                EndPadCapture();
            }
            return true;
        }

        foreach (var button in GamepadControlProfile.RebindableButtons)
            if (pad[button].wasPressedThisFrame)
            {
                gamepadProfile.SetBinding(capturingPadBinding.Value, button);
                EndPadCapture();
                break;
            }
        return true;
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
    private void RefreshPadRows()
    {
        SetShortcutRowsVisible(true);
        RefreshDeviceLabels();
        string[] names = {
            LocalizedOptionText("확인", "Confirm", "決定", "确认", "確認", "Confirmar"),
            LocalizedOptionText("취소 / 뒤로", "Cancel / Back", "戻る", "取消 / 返回", "取消 / 返回", "Cancelar / Volver"),
            LocalizedOptionText("이전 탭 / 캐릭터", "Previous tab / character", "前のタブ / キャラ", "上个标签 / 角色", "上個分頁 / 角色", "Pestaña / personaje anterior"),
            LocalizedOptionText("다음 탭 / 캐릭터", "Next tab / character", "次のタブ / キャラ", "下个标签 / 角色", "下個分頁 / 角色", "Pestaña / personaje siguiente"),
            LocalizedOptionText("보조 동작 / 조합: 캐릭터", "Secondary / Combo: Character", "補助 / 組合: キャラ", "辅助 / 组合: 角色", "輔助 / 組合: 角色", "Secundario / Combo: personaje"),
            LocalizedOptionText("제작·탐사 / 조합: 가방", "Craft / Explore / Combo: Bag", "製作・探索 / 組合: バッグ", "制作·探索 / 组合: 背包", "製作·探索 / 組合: 背包", "Crear / Explorar / Combo: bolsa"),
            LocalizedOptionText("조합 버튼 (누르고 있기)", "Combo modifier (hold)", "組合ボタン (長押し)", "组合按钮 (按住)", "組合按鈕 (按住)", "Modificador (mantener)"),
            LocalizedOptionText("전투 조작 영역 전환", "Switch battle area", "戦闘操作エリア切替", "切换战斗区域", "切換戰鬥區域", "Cambiar área de combate"),
            LocalizedOptionText("일시정지 / 설정", "Pause / Settings", "一時停止 / 設定", "暂停 / 设置", "暫停 / 設定", "Pausa / Ajustes"),
            LocalizedOptionText("메뉴 조작", "Menu controls", "メニュー操作", "菜单操作", "選單操作", "Controles del menú"),
            LocalizedOptionText("지도 이동", "Move map", "マップ移動", "移动地图", "移動地圖", "Mover mapa") };
        Gamepad pad = Gamepad.current;
        for (int i = 0; shortcutRows != null && i < Mathf.Min(names.Length, shortcutRows.Length); i++)
        {
            var row = shortcutRows[i];
            if (row?.nameText == null || row.keyText == null) continue;
            row.nameText.text = names[i];
            gamepadProfile.ApplyIcons(row.keyText, pad);
            row.keyText.text = i switch
            {
                MenuMovementRow => "<sprite name=\"Dpad\"> / <sprite name=\"L_2D\">",
                MapMovementRow => "<sprite name=\"R_2D\">",
                _ => capturingPadBinding == (GamepadControlProfile.Binding)i ? "..." :
                    gamepadProfile.Icon(gamepadProfile.GetBinding((GamepadControlProfile.Binding)i), pad)
            };
            row.keyText.color = row.normalTextColor;
            if (row.keyButton?.image != null) row.keyButton.image.color = row.normalButtonColor;
            PrepareOptionLocalizedText(row.nameText);
            PrepareOptionLocalizedText(row.keyText);
        }
    }
}
