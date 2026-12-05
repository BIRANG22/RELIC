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
    private bool showPadBindings;
    private GamepadControlProfile.Binding? capturingPadBinding;
    private float padCaptureDeadline;
    private bool padCaptureArmed;
    private Gamepad displayedPad;
    private static OptionPanelUI captureOwner;
    private static int captureEndFrame = -10;
    public static bool BlockGamepadNavigation => Time.frameCount <= captureEndFrame + 1 ||
        (captureOwner != null && captureOwner.isActiveAndEnabled &&
         (captureOwner.capturingPadBinding.HasValue || captureOwner.capturingShortcut.HasValue));

    public bool GamepadAdjustRow(GameObject selected, int direction)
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
            if (button != null && GamepadNavigationScope.IsUsable(button.gameObject)) button.onClick.Invoke();
            return true;
        }
        return false;
    }
    private void BindControlDeviceSelectors()
    {
        keyboardDeviceButton?.onClick.AddListener(ShowKeyboardBindings);
        gamepadDeviceButton?.onClick.AddListener(ShowGamepadBindings);
        vibrationPreviousButton?.onClick.AddListener(ToggleVibration);
        vibrationNextButton?.onClick.AddListener(ToggleVibration);
        captureOwner = this;
        SelectControlDevice(PlayerPrefs.GetInt("Option.ControlDevice", 0) == 1);
    }
    private void UnbindControlDeviceSelectors()
    {
        keyboardDeviceButton?.onClick.RemoveListener(ShowKeyboardBindings);
        gamepadDeviceButton?.onClick.RemoveListener(ShowGamepadBindings);
        vibrationPreviousButton?.onClick.RemoveListener(ToggleVibration);
        vibrationNextButton?.onClick.RemoveListener(ToggleVibration);
        if (capturingPadBinding.HasValue || capturingShortcut.HasValue) captureEndFrame = Time.frameCount;
        capturingPadBinding = null;
        if (captureOwner == this) captureOwner = null;
    }
    private void ShowKeyboardBindings() => SelectControlDevice(!showPadBindings);
    private void ShowGamepadBindings() => SelectControlDevice(!showPadBindings);
    private void SelectControlDevice(bool pad)
    {
        if (capturingPadBinding.HasValue || capturingShortcut.HasValue) captureEndFrame = Time.frameCount;
        capturingPadBinding = null;
        capturingShortcut = null;
        showPadBindings = pad && gamepadProfile != null;
        PlayerPrefs.SetInt("Option.ControlDevice", showPadBindings ? 1 : 0);
        PlayerPrefs.Save();
        RefreshShortcutRows();
        RefreshDeviceLabels();
        if (control != null && control.GetComponentInParent<ScrollRect>() is ScrollRect scroll)
            scroll.verticalNormalizedPosition = 1;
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
            vibrationValue.text = GamepadBattleHaptics.VibrationEnabled
                ? LocalizedOptionText("켜기", "On", "オン", "开启", "開啟", "Activado")
                : LocalizedOptionText("끄기", "Off", "オフ", "关闭", "關閉", "Desactivado");
            PrepareOptionLocalizedText(vibrationValue);
        }
    }
    private void RefreshDeviceLabels()
    {
        RefreshVibrationLabels();
        if (controlDeviceLabel != null)
        {
            controlDeviceLabel.text = LocalizedOptionText("컨트롤러", "Controller", "コントローラー", "控制方式", "控制方式", "Controlador");
            PrepareOptionLocalizedText(controlDeviceLabel);
        }
        if (controlDeviceValue != null)
        {
            controlDeviceValue.text = showPadBindings
                ? LocalizedOptionText("패드", "Gamepad", "ゲームパッド", "手柄", "控制器", "Mando")
                : LocalizedOptionText("키보드+마우스", "Keyboard + Mouse", "キーボード＋マウス", "键盘+鼠标", "鍵盤+滑鼠", "Teclado + ratón");
            PrepareOptionLocalizedText(controlDeviceValue);
        }
        if (keyboardDeviceText != null)
        {
            keyboardDeviceText.text = (showPadBindings ? "○ " : "● ") +
                LocalizedOptionText("키보드+마우스", "Keyboard + Mouse", "キーボード＋マウス", "键盘+鼠标", "鍵盤+滑鼠", "Teclado + ratón");
            PrepareOptionLocalizedText(keyboardDeviceText);
        }
        if (gamepadDeviceText != null)
        {
            gamepadDeviceText.text = (showPadBindings ? "● " : "○ ") +
                LocalizedOptionText("패드", "Gamepad", "ゲームパッド", "手柄", "控制器", "Mando");
            PrepareOptionLocalizedText(gamepadDeviceText);
        }
        if (gamepadBindingHelp != null)
        {
            gamepadBindingHelp.gameObject.SetActive(showPadBindings);
            gamepadBindingHelp.text = capturingPadBinding.HasValue
                ? LocalizedOptionText("버튼을 누르세요 · Esc 취소 / 10초 후 취소", "Press a button · Esc / 10s to cancel", "ボタン入力 · Esc / 10秒で取消", "按下按钮 · Esc / 10秒后取消", "按下按鈕 · Esc / 10秒後取消", "Pulsa un botón · Esc / 10 s para cancelar")
                : LocalizedOptionText("이동: 십자키/왼쪽 스틱 · 지도: 오른쪽 스틱\n중복 버튼은 서로 교환됩니다.", "Move: D-pad / left stick · Map: right stick\nAssigned buttons swap automatically.", "移動: 十字キー/左スティック · マップ: 右スティック\n重複するボタンは入れ替わります。", "移动: 方向键/左摇杆 · 地图: 右摇杆\n重复按钮会互换。", "移動: 方向鍵/左搖桿 · 地圖: 右搖桿\n重複按鈕會互換。", "Mover: cruceta / stick izquierdo · Mapa: derecho\nLos botones asignados se intercambian.");
            PrepareOptionLocalizedText(gamepadBindingHelp);
            if (Gamepad.current == null)
                gamepadBindingHelp.text = LocalizedOptionText("버튼을 변경하려면 패드를 연결하세요.", "Connect a gamepad to change buttons.", "変更するにはゲームパッドを接続してください。", "请连接手柄以修改按钮。", "請連接控制器以修改按鈕。", "Conecta un mando para cambiar los botones.");
        }
    }
    private void SetShortcutRowsVisible(bool pad)
    {
        if (shortcutRows == null) return;
        for (int i = 0; i < shortcutRows.Length; i++)
            if (shortcutRows[i]?.nameText != null)
                shortcutRows[i].nameText.transform.parent.gameObject.SetActive(!pad || i < 9);
    }
    private void BeginPadCapture(BattleShortcutAction action)
    {
        int index = Array.FindIndex(shortcutRows, row => row != null && row.action == action);
        if (index < 0 || index >= 9 || Gamepad.current == null) return;
        capturingShortcut = null;
        captureOwner = this;
        capturingPadBinding = (GamepadControlProfile.Binding)index;
        padCaptureDeadline = Time.unscaledTime + 10f;
        padCaptureArmed = false;
        RefreshPadRows();
    }
    private bool UpdatePadCapture()
    {
        if (displayedPad != Gamepad.current)
        {
            displayedPad = Gamepad.current;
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
    private void ResetSelectedDeviceBindings()
    {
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
            LocalizedOptionText("일시정지 / 설정", "Pause / Settings", "一時停止 / 設定", "暂停 / 设置", "暫停 / 設定", "Pausa / Ajustes") };
        for (int i = 0; shortcutRows != null && i < Mathf.Min(9, shortcutRows.Length); i++)
        {
            var row = shortcutRows[i];
            if (row?.nameText == null || row.keyText == null) continue;
            row.nameText.text = names[i];
            gamepadProfile.ApplyIcons(row.keyText, Gamepad.current);
            row.keyText.text = capturingPadBinding == (GamepadControlProfile.Binding)i ? "..." :
                gamepadProfile.Icon(gamepadProfile.GetBinding((GamepadControlProfile.Binding)i), Gamepad.current);
            row.keyText.color = row.normalTextColor;
            if (row.keyButton?.image != null) row.keyButton.image.color = row.normalButtonColor;
            PrepareOptionLocalizedText(row.nameText);
            PrepareOptionLocalizedText(row.keyText);
        }
    }
}
