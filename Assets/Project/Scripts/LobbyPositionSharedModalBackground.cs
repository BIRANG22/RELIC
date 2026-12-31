using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PositionPanel �Ʒ��� ���� BackgroundPanel�� ErosionSelectPanel, RelicShopPanel,
/// CultureTankPanel�� �Բ� ����ϵ��� �����մϴ�. Blur�� BackgroundPanel ��ü�� ����մϴ�.
/// ���� BackButton�� ���� ���� �г��� ���� Close ��θ� ȣ���մϴ�.
/// </summary>
[DisallowMultipleComponent]
public sealed class LobbyPositionSharedModalBackground : MonoBehaviour
{
    private const string PositionPanelName = "PositionPanel";
    private const string BackgroundPanelName = "BackgroundPanel";
    private const string InfoPanelName = "Info_Panel";
    private const string BackButtonName = "BackButton";
    private const string BackName = "Back";
    private const string LobbyIconName = "Lobby_Icon";
    private const string MainIconName = "Mainicon";

    private static readonly string[] ReadyConflictingPanelNames =
    {
        "ErosionSelectPanel",
        "RelicShopPanel",
        "CultureTankPanel",
        "StoragePanel",
        "CharacterSettingPanel"
    };

    [Header("Lobby Button Visibility")]
    [SerializeField] private GameObject lobbyButtonRoot;
    [SerializeField] private GameObject lobbyReadyButton;
    [SerializeField] private GameObject lobbyPlayButton;
    private CanvasGroup readyActionGroup;
    private CanvasGroup playActionGroup;
    private bool actionFadeActive;
    [SerializeField] private LobbyEquipPanelUI readyPanelUI;
    [SerializeField] private ReadyTransitionProgressUI readyTransition;
    [SerializeField] private GameObject[] lobbyButtonBlockingPanels = Array.Empty<GameObject>();
    private bool lobbyButtonsHidden;
    private bool lobbyButtonsWereActive;

    [Header("Shared Background")]
    [SerializeField] private GameObject backgroundRoot;
    [SerializeField] private GameObject infoRoot;
    [SerializeField] private Button backButton;
    [SerializeField] private Button infoBackButton;

    [Header("Ready Presentation")]
    [SerializeField] private GameObject readyBackRoot;
    [SerializeField] private GameObject readyLobbyIconRoot;
    [SerializeField] private GameObject readyMainIconRoot;

    [Header("Ready Transition")]
    [SerializeField, Min(0f)] private float readyPanelFadeDuration = 0.15f;

    private object activeOwner;
    private GameObject activePanel;
    private Action activeCloseAction;
    private bool backButtonBound;
    private bool infoBackButtonBound;
    private bool keepBackgroundActiveDuringSwitch;
    private bool readyPresentationActive;
    private bool readyBackWasActive;
    private bool readySharedBackButtonWasActive;
    private bool readyLobbyIconWasActive;
    private bool readyMainIconWasActive;
    private Coroutine readyTransitionCoroutine;

    public bool IsShowing => backgroundRoot != null && backgroundRoot.activeSelf;
    public GameObject ActivePanel => activePanel;

    public static bool IsPanelPresented(GameObject panel)
    {
        if (panel == null)
            return false;

        LobbyPositionSharedModalBackground controller = FindController();
        return controller != null && controller.IsShowing && controller.activePanel == panel;
    }

    private void Awake()
    {
        ResolveReferences();
        ResolveReadyPresentationRoots();
        BindBackButton();
        BindInfoBackButton();

        // Info_Panel�� BackButton�� Ž�� �غ� ȭ�� �����Դϴ�.
        // �Ϲ� PositionPanel ȭ�鿡���� ���� BackgroundPanel/BackButton�� ����մϴ�.
        if (!readyPresentationActive)
            SetActiveIfNeeded(infoBackButton != null ? infoBackButton.gameObject : null, false);
    }

    private void OnEnable()
    {
        ResolveReferences();
        ResolveReadyPresentationRoots();
        BindBackButton();
        BindInfoBackButton();

        if (!readyPresentationActive)
            SetActiveIfNeeded(infoBackButton != null ? infoBackButton.gameObject : null, false);
    }

    private void LateUpdate()
    {
        RefreshLobbyButtonVisibility();
        RefreshLobbyReadyButtonVisibility();
    }

    private void RefreshLobbyReadyButtonVisibility()
    {
        if (lobbyReadyButton == null)
            return;

        bool readyActive = LobbyEquipPanelUI.IsAnyReadyPanelBlockingWorldInput;
        bool maintenanceOpen = IsShowing || (activePanel != null && activePanel.activeInHierarchy);
        bool showReady = !readyActive && !readyPresentationActive && !maintenanceOpen;
        bool showPlay = false;
        bool fading = readyActive && readyTransition != null && readyTransition.IsAnimating &&
            readyPanelUI != null && lobbyPlayButton != null;
        if (fading)
        {
            float progress = readyTransition.ActionButtonProgress;
            // Swap at zero opacity. The icon, label and hold indicator share the root alpha.
            ApplyActionFade(lobbyReadyButton, ref readyActionGroup, 1f - 2f * progress);
            ApplyActionFade(lobbyPlayButton, ref playActionGroup, 2f * progress - 1f);
            return;
        }

        if (readyActive && readyPanelUI != null && lobbyPlayButton != null)
        {
            showPlay = readyPanelUI.IsOpen;
            showReady = !showPlay && (readyPresentationActive || !maintenanceOpen);
        }

        SetActiveIfNeeded(lobbyReadyButton, showReady);
        SetActiveIfNeeded(lobbyPlayButton, showPlay);
        FinishActionFade();
    }

    private void FinishActionFade()
    {
        if (!actionFadeActive) return;
        RestoreActionGroup(readyActionGroup);
        RestoreActionGroup(playActionGroup);
        actionFadeActive = false;
    }

    private void ApplyActionFade(GameObject root, ref CanvasGroup group, float opacity)
    {
        if (group == null && !root.TryGetComponent(out group))
            group = root.AddComponent<CanvasGroup>();

        actionFadeActive = true;
        group.interactable = false;
        group.blocksRaycasts = false;
        group.alpha = Mathf.SmoothStep(0f, 1f, opacity);
        SetActiveIfNeeded(root, opacity > 0f);
    }

    private static void RestoreActionGroup(CanvasGroup group)
    {
        if (group == null) return;
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;
    }

    private void RefreshLobbyButtonVisibility()
    {
        if (lobbyButtonRoot == null) return;
        bool blocked = false;
        foreach (GameObject panel in lobbyButtonBlockingPanels)
            if (panel != null && panel.activeInHierarchy) { blocked = true; break; }
        if (blocked)
        {
            if (!lobbyButtonsHidden) lobbyButtonsWereActive = lobbyButtonRoot.activeSelf;
            lobbyButtonsHidden = true;
            SetActiveIfNeeded(lobbyButtonRoot, false);
        }
        else RestoreLobbyButtons();
    }

    private void RestoreLobbyButtons()
    {
        if (!lobbyButtonsHidden) return;
        lobbyButtonsHidden = false;
        SetActiveIfNeeded(lobbyButtonRoot, lobbyButtonsWereActive);
    }

    private void OnDisable()
    {
        FinishActionFade();
        RestoreLobbyButtons();
    }

    private void OnDestroy()
    {
        UnbindBackButton();
        UnbindInfoBackButton();
    }

    public static void ShowForPanel(GameObject panel, object owner, Action closeAction)
    {
        if (panel == null || owner == null)
            return;

        LobbyPositionSharedModalBackground controller = ResolveController();
        if (controller == null)
        {
            Debug.LogWarning(
                "[LobbyPositionSharedModalBackground] PositionPanel/BackgroundPanel�� ã�� ���߽��ϴ�. " +
                "���� Background ���̾��Ű�� Ȯ���� �ּ���.",
                panel);
            return;
        }

        controller.Show(panel, owner, closeAction);
    }

    internal static void BeginBackgroundCloseForOwner(object owner)
    {
        LobbyPositionSharedModalBackground controller = FindController();
        if (controller != null && ReferenceEquals(controller.activeOwner, owner) && !controller.keepBackgroundActiveDuringSwitch)
            LobbyBackgroundChainMotion.Hide(controller.backgroundRoot);
    }

    public static void HideForOwner(object owner)
    {
        if (owner == null)
            return;

        LobbyPositionSharedModalBackground controller = FindController();
        controller?.Hide(owner);
    }

    /// <summary>
    /// ESC �� ���� �Է¿��� ���� PositionPanel ����� �гκ� Close ��η� �ݽ��ϴ�.
    /// ���� BackButton�� ������ closeAction�� ����մϴ�.
    /// </summary>
    public static bool TryCloseActivePanel()
    {
        LobbyPositionSharedModalBackground controller = FindController();
        if (controller == null || controller.activePanel == null)
            return false;

        controller.HandleBackButtonClicked();
        return true;
    }

    public static void HideForPanel(GameObject panel)
    {
        if (panel == null)
            return;

        LobbyPositionSharedModalBackground controller = FindController();
        controller?.HidePanel(panel);
    }

    /// <summary>
    /// Lobby_Icon shortcut���� �ٸ� PositionPanel ��޷� ��ȯ�ϱ� ����
    /// ���� �г��� ���� Close ��θ� �����մϴ�. ��ȯ �߿��� BackgroundPanel�� �����մϴ�.
    /// ���� �г��� �ݱ⸦ �ź��ϸ� false�� ��ȯ�մϴ�.
    /// </summary>
    public static bool PrepareForPanelSwitch(GameObject targetPanel)
    {
        if (targetPanel == null)
            return false;

        LobbyPositionSharedModalBackground controller = FindController();
        if (controller == null || controller.activePanel == null)
            return true;

        if (controller.activePanel == targetPanel)
            return false;

        GameObject previousPanel = controller.activePanel;
        object previousOwner = controller.activeOwner;
        Action closeAction = controller.activeCloseAction;

        // CharacterSettingPanel�� CanvasGroup ���̵�ƿ� �� ��Ȱ��ȭ�Ǵ� �񵿱� Close�� ����մϴ�.
        // ���� ���ó�� Close ���� activePanel == null�� �˻��ϸ� ��ȯ�� ��ҵǰ�,
        // �ʰ� ���� OnDisable�� �� �г��� ���� Background ���±��� ������ �� �ֽ��ϴ�.
        // ���� CharacterSettingPanel���� �ٸ� Lobby_Icon �гη� �Ѿ ����
        // ���� ���� ��� �����Ǹ� �ѱ� �غ� �ϰ� ���� �г��� ���̵�ƿ��� ���������� �����ϴ�.
        bool asynchronousCharacterSettingClose =
            previousPanel != null &&
            string.Equals(previousPanel.name, "CharacterSettingPanel", StringComparison.Ordinal);

        if (asynchronousCharacterSettingClose)
        {
            // CharacterSettingPanel�� ���̵� �ƿ� ���� GameObject�� ��� Ȱ�� ���·� �����ϴ�.
            // �� Lobby_Icon �г��� ��� Open�� �� �ֵ��� ���� �Է� ���� �����Ǹ� ���� �����մϴ�.
            // ���� �� �г��� Block(...)�� �������Ƿ� �ʰ� ����Ǵ� ���� OnDisable�� Unblock(this)��
            // �� �������� �ǵ帮�� �ʽ��ϴ�.
            LobbyPositionModalInputBlocker.Unblock(previousOwner);

            controller.activeOwner = null;
            controller.activePanel = null;
            controller.activeCloseAction = null;

            controller.keepBackgroundActiveDuringSwitch = true;
            try
            {
                if (closeAction != null)
                    closeAction.Invoke();
                else if (previousPanel.activeSelf)
                    previousPanel.SetActive(false);
            }
            finally
            {
                controller.keepBackgroundActiveDuringSwitch = false;
            }

            return true;
        }

        controller.keepBackgroundActiveDuringSwitch = true;
        try
        {
            if (closeAction != null)
                closeAction.Invoke();
            else
            {
                if (previousPanel != null)
                    previousPanel.SetActive(false);

                controller.HideInternal();
            }
        }
        finally
        {
            controller.keepBackgroundActiveDuringSwitch = false;
        }

        // Close�� ������ �Ϸ�Ǿ��ٸ� activePanel�� ������ϴ�.
        // ���� ���� ������ Close�� �źε� ��쿡�� ���� �г��� �״�� �����ϴ�.
        return controller.activePanel == null;
    }

    /// <summary>
    /// Ž�� �غ� ȭ���� ���� ���� ���� PositionPanel ����� �ε巴�� �����մϴ�.
    /// BackgroundPanel ��ü�� �����ϰ� Back / Lobby_Icon / Mainicon�� ����ϴ�.
    /// ���� �г��� ���̵�ƿ��� ���� �� onPrepared�� ȣ���մϴ�.
    /// </summary>
    public static void PrepareForReadyPanel(GameObject readyPanel, Action onPrepared = null)
    {
        LobbyPositionSharedModalBackground controller = ResolveController();
        if (controller != null)
        {
            controller.PrepareForReadyPanelInternal(readyPanel, onPrepared);
            return;
        }

        DisableReadyConflictingPanels(readyPanel);
        onPrepared?.Invoke();
    }

    /// <summary>
    /// Ž�� �غ� ȭ���� ���� �� ���ܵ� ���� UI ���¸� ������ �� BackgroundPanel ��ü�� ���ϴ�.
    /// </summary>
    public static void HideAfterReadyPanel()
    {
        LobbyPositionSharedModalBackground controller = FindController();
        controller?.HideAfterReadyPanelInternal();
    }

    /// <summary>
    /// ���� ȣ��� ȣȯ���Դϴ�. Ž�� �غ� �ƴ� �Ϲ� ������ �ʿ��� ���� ����մϴ�.
    /// </summary>
    public static void RestoreAfterReadyPanel()
    {
        LobbyPositionSharedModalBackground controller = FindController();
        controller?.RestoreReadyPresentationInternal();
    }

    private void PrepareForReadyPanelInternal(GameObject readyPanel, Action onPrepared)
    {
        ResolveReferences();

        if (readyTransitionCoroutine != null)
        {
            StopCoroutine(readyTransitionCoroutine);
            readyTransitionCoroutine = null;
        }

        readyTransitionCoroutine = StartCoroutine(PrepareForReadyPanelRoutine(readyPanel, onPrepared));
    }

    private IEnumerator PrepareForReadyPanelRoutine(GameObject readyPanel, Action onPrepared)
    {
        GameObject previousPanel = activePanel;
        Action closeAction = activeCloseAction;

        List<GameObject> panelsToFade = CollectReadyConflictingPanels(readyPanel);
        if (previousPanel != null && previousPanel != readyPanel && previousPanel.activeSelf && !panelsToFade.Contains(previousPanel))
            panelsToFade.Add(previousPanel);

        yield return FadeOutPanels(panelsToFade);

        // �гκ� ���� ������ ���̵尡 ���� �� �����մϴ�.
        // �� ���� BackgroundPanel�� �����ؾ� �ϹǷ� ��ȯ �÷��׸� ����մϴ�.
        keepBackgroundActiveDuringSwitch = true;
        try
        {
            if (closeAction != null)
                closeAction.Invoke();
        }
        finally
        {
            keepBackgroundActiveDuringSwitch = false;
        }

        for (int i = 0; i < panelsToFade.Count; i++)
        {
            GameObject panel = panelsToFade[i];
            if (panel != null && panel != readyPanel && panel.activeSelf)
                panel.SetActive(false);
        }

        activeOwner = null;
        activePanel = null;
        activeCloseAction = null;

        ApplyReadyPresentationInternal();
        readyTransitionCoroutine = null;
        onPrepared?.Invoke();
    }

    private IEnumerator FadeOutPanels(List<GameObject> panels)
    {
        if (panels == null || panels.Count == 0)
            yield break;

        List<CanvasGroup> groups = new List<CanvasGroup>();
        List<float> originalAlpha = new List<float>();
        List<bool> originalInteractable = new List<bool>();
        List<bool> originalBlocksRaycasts = new List<bool>();

        for (int i = 0; i < panels.Count; i++)
        {
            GameObject panel = panels[i];
            if (panel == null || !panel.activeSelf)
                continue;

            CanvasGroup group = panel.GetComponent<CanvasGroup>();
            if (group == null)
                group = panel.AddComponent<CanvasGroup>();

            groups.Add(group);
            originalAlpha.Add(group.alpha);
            originalInteractable.Add(group.interactable);
            originalBlocksRaycasts.Add(group.blocksRaycasts);
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        float duration = Mathf.Max(0f, readyPanelFadeDuration);
        if (duration > 0f)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                for (int i = 0; i < groups.Count; i++)
                {
                    CanvasGroup group = groups[i];
                    if (group != null)
                        group.alpha = Mathf.Lerp(originalAlpha[i], 0f, t);
                }
                yield return null;
            }
        }

        for (int i = 0; i < groups.Count; i++)
        {
            CanvasGroup group = groups[i];
            if (group == null)
                continue;

            group.alpha = originalAlpha[i];
            group.interactable = originalInteractable[i];
            group.blocksRaycasts = originalBlocksRaycasts[i];
        }
    }

    private static List<GameObject> CollectReadyConflictingPanels(GameObject readyPanel)
    {
        List<GameObject> result = new List<GameObject>();
        for (int i = 0; i < ReadyConflictingPanelNames.Length; i++)
        {
            GameObject panel = FindSceneObject(ReadyConflictingPanelNames[i]);
            if (panel == null || panel == readyPanel || !panel.activeSelf || result.Contains(panel))
                continue;

            result.Add(panel);
        }
        return result;
    }

    private void HideAfterReadyPanelInternal()
    {
        // Ready close does not toggle the shared background.
        RestoreReadyPresentationInternal();
    }

    private void ApplyReadyPresentationInternal()
    {
        ResolveReferences();
        ResolveReadyPresentationRoots();

        // Ready open does not toggle the shared background.
        if (!readyPresentationActive)
        {
            readyBackWasActive = readyBackRoot != null && readyBackRoot.activeSelf;
            readySharedBackButtonWasActive = backButton != null && backButton.gameObject.activeSelf;
            readyLobbyIconWasActive = readyLobbyIconRoot != null && readyLobbyIconRoot.activeSelf;
            readyMainIconWasActive = readyMainIconRoot != null && readyMainIconRoot.activeSelf;
            readyPresentationActive = true;
        }

        // Ž�� �غ� ȭ�鿡���� �¿� �̵� �гΰ� �Բ� �����̴� Info_Panel/BackButton�� ����մϴ�.
        SetActiveIfNeeded(readyBackRoot, false);
        SetActiveIfNeeded(backButton != null ? backButton.gameObject : null, false);
        SetActiveIfNeeded(infoBackButton != null ? infoBackButton.gameObject : null, true);
        SetActiveIfNeeded(readyLobbyIconRoot, false);
        SetActiveIfNeeded(readyMainIconRoot, false);
    }

    private void RestoreReadyPresentationInternal()
    {
        if (!readyPresentationActive)
            return;

        ResolveReferences();
        ResolveReadyPresentationRoots();

        // Ready restore does not toggle the shared background.
        SetActiveIfNeeded(readyBackRoot, readyBackWasActive);
        SetActiveIfNeeded(backButton != null ? backButton.gameObject : null, readySharedBackButtonWasActive);
        SetActiveIfNeeded(infoBackButton != null ? infoBackButton.gameObject : null, false);
        SetActiveIfNeeded(readyLobbyIconRoot, readyLobbyIconWasActive);
        SetActiveIfNeeded(readyMainIconRoot, readyMainIconWasActive);
        readyPresentationActive = false;
    }

    private void ResolveReadyPresentationRoots()
    {
        if (backgroundRoot == null)
            return;

        if (readyBackRoot == null)
        {
            Transform found = FindChildRecursive(backgroundRoot.transform, BackName);
            if (found != null)
                readyBackRoot = found.gameObject;
        }

        if (readyLobbyIconRoot == null)
        {
            Transform found = FindChildRecursive(backgroundRoot.transform, LobbyIconName);
            if (found != null)
                readyLobbyIconRoot = found.gameObject;
        }

        if (readyMainIconRoot == null)
        {
            Transform found = FindChildRecursive(backgroundRoot.transform, MainIconName);
            if (found != null)
                readyMainIconRoot = found.gameObject;
        }

        if (infoBackButton == null && infoRoot != null)
        {
            Transform found = FindChildRecursive(infoRoot.transform, BackButtonName);
            if (found != null)
                infoBackButton = found.GetComponent<Button>();
        }

        BindInfoBackButton();
    }

    private static void SetActiveIfNeeded(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active)
            target.SetActive(active);
    }

    private static void DisableReadyConflictingPanels(GameObject readyPanel)
    {
        for (int i = 0; i < ReadyConflictingPanelNames.Length; i++)
        {
            GameObject panel = FindSceneObject(ReadyConflictingPanelNames[i]);
            if (panel == null || panel == readyPanel || !panel.activeSelf)
                continue;

            panel.SetActive(false);
        }
    }

    private void Show(GameObject panel, object owner, Action closeAction)
    {
        ResolveReferences();
        BindBackButton();

        activeOwner = owner;
        activePanel = panel;
        activeCloseAction = closeAction;

        if (backgroundRoot == null)
            return;

        UIBlurBackground sharedBlur = backgroundRoot.GetComponent<UIBlurBackground>();
        if (sharedBlur != null)
        {
            // BackgroundPanel/Background�� ���� Blur�� �����Ǿ� ������ ���� �� �г��� Blur ��û�� ���ϴ�.
            UIBlurBackground legacyPanelBlur = panel.GetComponent<UIBlurBackground>();
            if (legacyPanelBlur != null && legacyPanelBlur.enabled)
                legacyPanelBlur.enabled = false;

            LobbyQuestManager.Instance?.ConfigureQuestPanelBlur(sharedBlur);
        }
        else
        {
            Debug.LogWarning(
                "[LobbyPositionSharedModalBackground] BackgroundPanel�� UIBlurBackground�� �����ϴ�. " +
                "���� Blur�� ����Ϸ��� BackgroundPanel ������Ʈ�� UIBlurBackground�� ������ �ּ���.",
                backgroundRoot);
        }

        if (!backgroundRoot.activeSelf)
            backgroundRoot.SetActive(true);
        else if (backgroundRoot.TryGetComponent(out LobbyBackgroundChainMotion chains))
            chains.CancelClose();
        RefreshLobbyReadyButtonVisibility();

        LobbyInfoPanelUI.RefreshAll();

        // �г��� �� ��ο� ������� ���� Shortcut�� Inspector Display Name/Icon����
        // BackgroundPanel�� Mainicon ǥ�ø� ����ȭ�մϴ�.
        LobbyPositionPanelShortcutUI.RefreshForPanel(panel);

        // �г� ���� �� �� ���� �ʱ�ȭ�մϴ�.
        // ���� �����ӿ� �ٽ� �ʱ�ȭ�ϸ� ����ڰ� ��ũ���� ���� ��ġ�� �ǵ��ư�
        // Ŭ���� ������ �� �����Ƿ� ���� �ʱ�ȭ�� ������� �ʽ��ϴ�.
        ResetPanelScrolls(panel);
    }

    private static void ResetPanelScrolls(GameObject panel)
    {
        if (panel == null)
            return;

        ScrollRect[] scrollRects = panel.GetComponentsInChildren<ScrollRect>(true);
        for (int i = 0; i < scrollRects.Length; i++)
        {
            ScrollRect scrollRect = scrollRects[i];
            if (scrollRect == null)
                continue;

            if (scrollRect.vertical)
                scrollRect.verticalNormalizedPosition = 1f;

            if (scrollRect.horizontal)
                scrollRect.horizontalNormalizedPosition = 0f;

            scrollRect.StopMovement();
        }
    }

    private void Hide(object owner)
    {
        if (!ReferenceEquals(activeOwner, owner))
            return;

        HideInternal();
    }

    private void HidePanel(GameObject panel)
    {
        if (activePanel != panel)
            return;

        HideInternal();
    }

    private void HideInternal()
    {
        activeOwner = null;
        activePanel = null;
        activeCloseAction = null;

        if (!keepBackgroundActiveDuringSwitch)
            LobbyBackgroundChainMotion.Hide(backgroundRoot);
    }

    private void HandleBackButtonClicked()
    {
        // Ž�� �غ� ȭ�鿡���� BackgroundPanel�� �ٷ� ���� �ʰ�
        // LobbyEquipPanelUI�� ���� Close ��θ� ����� Info/Ready ���� �����̵带 ����մϴ�.
        if (readyPresentationActive && LobbyEquipPanelUI.TryCloseOpenReadyPanel())
            return;

        Action closeAction = activeCloseAction;
        GameObject panelToClose = activePanel;

        // �гκ� Close���� ���� ���� �� �ݱ� ���� ���� ���� ������ ���� �� �����Ƿ�
        // Close�� ��ϵǾ� ������ ����� ������ ����� �ʰ� �ش� ��θ� �����մϴ�.
        if (closeAction != null)
        {
            closeAction.Invoke();
            return;
        }

        if (panelToClose != null)
            panelToClose.SetActive(false);

        HideInternal();
    }

    private void ResolveReferences()
    {
        if (backgroundRoot == null)
        {
            GameObject positionPanel = FindSceneObject(PositionPanelName);
            if (positionPanel != null)
            {
                Transform backgroundPanel = positionPanel.transform.Find(BackgroundPanelName);
                if (backgroundPanel == null)
                    backgroundPanel = FindChildRecursive(positionPanel.transform, BackgroundPanelName);

                if (backgroundPanel != null)
                    backgroundRoot = backgroundPanel.gameObject;
            }
        }

        if (infoRoot == null)
        {
            GameObject positionPanel = FindSceneObject(PositionPanelName);
            if (positionPanel != null)
            {
                Transform infoPanel = positionPanel.transform.Find(InfoPanelName);
                if (infoPanel == null)
                    infoPanel = FindChildRecursive(positionPanel.transform, InfoPanelName);

                if (infoPanel != null)
                    infoRoot = infoPanel.gameObject;
            }
        }

        if (backButton == null && backgroundRoot != null)
        {
            Transform buttonTransform = FindChildRecursive(backgroundRoot.transform, BackButtonName);
            if (buttonTransform != null)
                backButton = buttonTransform.GetComponent<Button>();
        }
    }

    private void BindBackButton()
    {
        if (backButton == null)
            return;

        backButton.onClick.RemoveListener(HandleBackButtonClicked);
        backButton.onClick.AddListener(HandleBackButtonClicked);
        backButtonBound = true;
    }

    private void UnbindBackButton()
    {
        if (!backButtonBound || backButton == null)
            return;

        backButton.onClick.RemoveListener(HandleBackButtonClicked);
        backButtonBound = false;
    }

    private void BindInfoBackButton()
    {
        if (infoBackButton == null)
            return;

        infoBackButton.onClick.RemoveListener(HandleInfoBackButtonClicked);
        infoBackButton.onClick.AddListener(HandleInfoBackButtonClicked);
        infoBackButtonBound = true;
    }

    private void UnbindInfoBackButton()
    {
        if (!infoBackButtonBound || infoBackButton == null)
            return;

        infoBackButton.onClick.RemoveListener(HandleInfoBackButtonClicked);
        infoBackButtonBound = false;
    }

    private void HandleInfoBackButtonClicked()
    {
        if (!readyPresentationActive)
            return;

        LobbyEquipPanelUI.TryCloseOpenReadyPanel();
    }

    private static LobbyPositionSharedModalBackground ResolveController()
    {
        LobbyPositionSharedModalBackground controller = FindController();
        if (controller != null)
            return controller;

        GameObject positionPanel = FindSceneObject(PositionPanelName);
        if (positionPanel == null)
            return null;

        controller = positionPanel.GetComponent<LobbyPositionSharedModalBackground>();
        if (controller == null)
            controller = positionPanel.AddComponent<LobbyPositionSharedModalBackground>();

        return controller;
    }

    private static LobbyPositionSharedModalBackground FindController()
    {
        return FindFirstObjectByType<LobbyPositionSharedModalBackground>(FindObjectsInactive.Include);
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null || string.IsNullOrWhiteSpace(targetName))
            return null;

        if (root.name == targetName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildRecursive(root.GetChild(i), targetName);
            if (found != null)
                return found;
        }

        return null;
    }

    private static GameObject FindSceneObject(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return null;

        GameObject[] objects = FindObjectsByType<GameObject>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < objects.Length; i++)
        {
            GameObject candidate = objects[i];
            if (candidate != null && candidate.name == objectName)
                return candidate;
        }

        return null;
    }
}
