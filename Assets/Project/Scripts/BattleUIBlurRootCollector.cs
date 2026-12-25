using System;
using System.Collections.Generic;
using UnityEngine;

public static class BattleUIBlurRootCollector
{
    private const string MenuRootName = "MenuRoot";
    private const string MenuPanelName = "MenuPanel";
    private const string SettingButtonName = "SettingButton";
    private const string TutorialModeName = "TutorialMode";
    private const string TutorialFocusTooltipForegroundName = "__TutorialFocusTooltipForeground";
    private const string RelicTutorialDialogueOverlayName = "__RelicTutorialDialogueOverlay";

    public static void ConfigureForPanel(GameObject panelRoot)
    {
        if (panelRoot == null)
            return;

        UIBlurBackground[] blurBackgrounds =
            panelRoot.GetComponentsInChildren<UIBlurBackground>(true);
        if (blurBackgrounds == null || blurBackgrounds.Length == 0)
            return;

        List<GameObject> roots = Collect(panelRoot.transform);
        if (UIBlurBackgroundManager.HasInstance)
        {
            for (int i = 0; i < roots.Count; i++)
                UIBlurBackgroundManager.Instance.InvalidateReplicaSource(roots[i]);
        }

        for (int i = 0; i < blurBackgrounds.Length; i++)
        {
            UIBlurBackground blurBackground = blurBackgrounds[i];
            if (blurBackground == null)
                continue;

            blurBackground.SetRuntimeBlurredUiRoots(roots);
        }
    }

    public static void ConfigureForMenuPanel(GameObject menuPanel)
    {
        UIBlurBackground blurBackground = UIBlurBackground.EnsureForPanel(menuPanel);
        if (blurBackground == null)
            return;

        List<GameObject> roots = Collect(menuPanel.transform);
        AddMenuSettingButton(roots, menuPanel.transform);
        AddTutorialPresentationRoots(roots, menuPanel.transform);
        // Include the active tutorial guide in the menu background blur capture.
        AddActivePanelRoots<TutorialGuideController>(roots, menuPanel.transform);
        // Rebuilding the list replaces runtime registrations, including the persistent quest UI.
        if (menuPanel.scene.name == SceneName.Lobby)
            AddUniqueRoot(roots, LobbyQuestManager.Instance?.QuestBlurRoot, menuPanel.transform);
        blurBackground.SetRuntimeBlurredUiRoots(roots);
    }

    public static bool IsTutorialPresentationRootName(string objectName)
    {
        return string.Equals(objectName, TutorialModeName, StringComparison.Ordinal) ||
               string.Equals(objectName, TutorialFocusTooltipForegroundName, StringComparison.Ordinal) ||
               string.Equals(objectName, RelicTutorialDialogueOverlayName, StringComparison.Ordinal);
    }

    private static void AddTutorialPresentationRoots(List<GameObject> roots, Transform menuPanelTransform)
    {
        GameObject[] activeObjects = UnityEngine.Object.FindObjectsByType<GameObject>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        for (int i = 0; i < activeObjects.Length; i++)
        {
            GameObject candidate = activeObjects[i];
            if (candidate == null || !IsTutorialPresentationRootName(candidate.name))
                continue;

            if (menuPanelTransform != null && candidate.scene != menuPanelTransform.gameObject.scene)
                continue;

            AddUniqueRoot(roots, candidate, menuPanelTransform);
        }
    }

    private static void AddMenuSettingButton(List<GameObject> roots, Transform menuPanelTransform)
    {
        GameObject[] activeObjects = UnityEngine.Object.FindObjectsByType<GameObject>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        for (int i = 0; i < activeObjects.Length; i++)
        {
            GameObject candidate = activeObjects[i];
            if (candidate == null || !string.Equals(candidate.name, SettingButtonName, StringComparison.Ordinal))
                continue;

            if (menuPanelTransform != null && candidate.scene != menuPanelTransform.gameObject.scene)
                continue;

            Transform candidateTransform = candidate.transform;
            if (IsSelfOrChildOf(menuPanelTransform, candidateTransform))
                continue;

            if (!roots.Contains(candidate))
                roots.Add(candidate);
        }
    }

    private static List<GameObject> Collect(Transform ownerTransform)
    {
        List<GameObject> roots = new();

        AddExplicitBlurRoots(roots, ownerTransform);
        AddActivePanelRoots<BattleRewardPanelUI>(roots, ownerTransform);

        return roots;
    }

    private static void AddExplicitBlurRoots(List<GameObject> roots, Transform ownerTransform)
    {
        UIBlurInclude[] includes = UnityEngine.Object.FindObjectsByType<UIBlurInclude>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        for (int i = 0; i < includes.Length; i++)
        {
            UIBlurInclude include = includes[i];
            if (include == null || !include.gameObject.activeInHierarchy)
                continue;

            AddUniqueRoot(roots, include.gameObject, ownerTransform);
        }
    }

    private static void AddActivePanelRoots<T>(List<GameObject> roots, Transform ownerTransform)
        where T : Component
    {
        T[] panels = UnityEngine.Object.FindObjectsByType<T>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        for (int i = 0; i < panels.Length; i++)
        {
            T panel = panels[i];
            if (panel == null || !panel.gameObject.activeInHierarchy)
                continue;

            AddUniqueRoot(roots, panel.gameObject, ownerTransform);
        }
    }

    private static void AddUniqueRoot(List<GameObject> roots, GameObject root, Transform ownerTransform)
    {
        if (roots == null || root == null)
            return;

        Transform rootTransform = root.transform;
        if (IsSelfOrChildOf(ownerTransform, rootTransform))
            return;

        if (IsMenuRootOrChild(rootTransform) || string.Equals(root.name, MenuPanelName, StringComparison.Ordinal))
            return;

        for (int i = roots.Count - 1; i >= 0; i--)
        {
            GameObject existing = roots[i];
            if (existing == null)
            {
                roots.RemoveAt(i);
                continue;
            }

            Transform existingTransform = existing.transform;
            if (existingTransform == rootTransform)
                return;

            if (existingTransform.IsChildOf(rootTransform))
                roots.RemoveAt(i);
            else if (rootTransform.IsChildOf(existingTransform))
                return;
        }

        roots.Add(root);
    }

    private static bool IsSelfOrChildOf(Transform ownerTransform, Transform target)
    {
        return ownerTransform != null &&
               target != null &&
               (target == ownerTransform || target.IsChildOf(ownerTransform));
    }

    private static bool IsMenuRootOrChild(Transform transform)
    {
        Transform current = transform;
        while (current != null)
        {
            if (string.Equals(current.name, MenuRootName, StringComparison.Ordinal))
                return true;

            current = current.parent;
        }

        return false;
    }
}
