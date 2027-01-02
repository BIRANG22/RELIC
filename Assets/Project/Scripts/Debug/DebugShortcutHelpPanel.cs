using System.Collections.Generic;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
public sealed class DebugShortcutHelpPanel : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [SerializeField] private KeyCode toggleKey = KeyCode.Slash;
    [SerializeField, FormerlySerializedAs("resetQuestKey")] private KeyCode resetIntroKey = KeyCode.Backspace;
#endif
    [SerializeField] private Canvas canvas;
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TMP_Text shortcutText;

    public static DebugShortcutHelpPanel Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (shortcutText != null)
            shortcutText.text = BuildShortcutText();

        if (panelRoot != null)
            panelRoot.SetActive(false);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
            TogglePanel();

        if (IsIntroResetPressed())
            ResetIntroProgress();
    }

    private bool IsIntroResetPressed()
    {
        return Input.GetKeyDown(resetIntroKey) &&
               (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl));
    }

    private void TogglePanel()
    {
        if (panelRoot == null)
        {
            Debug.LogWarning("[DebugShortcutHelpPanel] Scene-placed panel root is missing.", this);
            return;
        }

        panelRoot.SetActive(!panelRoot.activeSelf);
    }

#endif

    private static string BuildShortcutText()
    {
        var lines = new List<string>
        {
            "[전역/디버그]",
            "]  전체 진행 초기화",
            ";  획득 기록 보기",
            "'  전체 기록 공개",
            "L  테스트 아이템·재화·캐릭터 성장 지급 / 회수",
            "Ctrl + Backspace  엘릭 첫 대화 초기화",
            "\\  런타임 데이터 로그 출력",
            ". / ,  로비 기능 잠금 임시 해제 / 진행 상태 적용",
            "",
            "[VFX/애니메이션 디버그]",
            "F9  배틀 이펙트 디버그 창",
            "K  모든 몬스터 처치",
            "J  아군 전체 처치",
            "F8  탐험 종료",
            "1~6, Z  유닛 애니메이션 디버그",
            "F2  VFX 워크벤치 패널",
            "F1  VFX 도움말",
            "Space / Delete / C / R  VFX 재생, 삭제, 반복",
            "[ / ]  이전/다음 VFX",
            "U / Tab / G / F  VFX 유닛, 렌더, 플립, 카메라"
        };

        return string.Join("\n", lines);
    }

    private static void ResetIntroProgress()
    {
        LobbyRuntimeData lobby = DataManager.Instance?.LobbyRuntimeStore?.GetOrCreate();
        if (lobby == null)
        {
            Debug.LogWarning("[DebugShortcutHelpPanel] Lobby runtime data is missing. Intro progress was not reset.");
            return;
        }

        lobby.TutorialProgress = LobbyTutorialProgress.NotStarted;

        if (SaveSystem.Instance != null && !SaveSystem.Instance.SaveCurrentProgress())
        {
            Debug.LogWarning("[DebugShortcutHelpPanel] Failed to save intro reset progress.");
        }

        Debug.Log("[DebugShortcutHelpPanel] Elric intro reset. It plays on the next lobby entrance.");
    }
}
