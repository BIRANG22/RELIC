using Relic.Gameplay.Data;
using System;
using System.Collections.Generic;
using UnityEngine;

public class StageBackgroundController : MonoBehaviour
{
    [Serializable]
    public sealed class BackgroundRange
    {
        [Min(1)]
        [SerializeField] private int minRow = 1;

        [Min(1)]
        [SerializeField] private int maxRow = 1;

        [Tooltip("�� Map ID������ ���̾� �������� �� ����� �켱 ����մϴ�.")]
        [SerializeField] private string mapId;

        [SerializeField] private GameObject prefab;

        public int MinRow => minRow;
        public int MaxRow => maxRow;
        public string MapId => mapId;
        public GameObject Prefab => prefab;

        public BackgroundRange(
            int minRow,
            int maxRow,
            GameObject prefab)
            : this(minRow, maxRow, string.Empty, prefab)
        {
        }

        public BackgroundRange(
            int minRow,
            int maxRow,
            string mapId,
            GameObject prefab)
        {
            this.minRow = minRow;
            this.maxRow = maxRow;
            this.mapId = mapId;
            this.prefab = prefab;
        }

        public bool Contains(int row)
        {
            return minRow <= maxRow
                   && row >= minRow
                   && row <= maxRow;
        }

        public bool MatchesMapId(string targetMapId)
        {
            return !string.IsNullOrWhiteSpace(mapId) &&
                   !string.IsNullOrWhiteSpace(targetMapId) &&
                   string.Equals(mapId.Trim(), targetMapId.Trim(), StringComparison.Ordinal);
        }

        public bool HasMapIdOverride => !string.IsNullOrWhiteSpace(mapId);
    }

    [Header("��� ���� ����")]
    [Tooltip("��� �������� ������ �θ� ������Ʈ")]
    [SerializeField] private Transform spawnRoot;

    [Tooltip("�� �������� ������ ��� ������")]
    [SerializeField]
    private List<BackgroundRange> backgroundRanges = new();

    [Header("St1 Boss ���� ����")]
    [Tooltip("���� �������� �����Ǵ� St1_boss ������")]
    [SerializeField] private GameObject st1BossPrefab;

    [Tooltip("St1_boss�� ������ �� ������ ���� ���� ����")]
    [SerializeField]
    private TimedObjectRevealSequence timedObjectRevealSequence;

    [Tooltip("���� ��ũ��Ʈ ������Ʈ�� ���� ������ �ڵ����� Ȱ��ȭ")]
    [SerializeField] private bool activateSequenceObject = true;

    [Header("Tutorial Background")]
    [Tooltip("Ʃ�丮�� �������� �׻� ����� ����Դϴ�. ����θ� ��� ��Ͽ��� St1_00�� �ڵ����� ã���ϴ�.")]
    [SerializeField] private GameObject tutorialBackgroundPrefab;

    private const string TutorialBackgroundPrefabName = "St1_00";

    private static bool IsTutorialBattle()
    {
        return DataManager.Instance?.BattleRuntimeStore?.Get()?.IsTutorialBattle == true;
    }

    private GameObject ResolveTutorialBackground()
    {
        // Ignore a previously assigned St1_01 prefab left in the Inspector.
        // Tutorials must always use St1_00.
        if (tutorialBackgroundPrefab != null &&
            string.Equals(tutorialBackgroundPrefab.name, TutorialBackgroundPrefabName, StringComparison.OrdinalIgnoreCase))
            return tutorialBackgroundPrefab;

        if (backgroundRanges == null)
            return null;

        foreach (BackgroundRange range in backgroundRanges)
        {
            if (range?.Prefab != null &&
                string.Equals(range.Prefab.name, TutorialBackgroundPrefabName, StringComparison.OrdinalIgnoreCase))
                return range.Prefab;
        }

        return null;
    }

    [SerializeField] private BattleBoardPresentation boardPresentation;

    private GameObject currentPrefab;
    private GameObject currentInstance;

    public IBattleRoomIntroSequence CurrentBattleRoomIntroSequence =>
        st1BossPrefab != null && currentPrefab == st1BossPrefab
            ? timedObjectRevealSequence
            : null;

    // Scene boss introduce sequence (St1), regardless of the current background.
    // Boss prefabs with their own introduce UI borrow its camera shake and finish objects.
    public TimedObjectRevealSequence BossIntroduceSceneSequence => timedObjectRevealSequence;

    /// <summary>
    /// ���� ���̾ �ش��ϴ� ����� �����մϴ�.
    /// layerIndex�� 0���� �����ϹǷ� �� ��ȣ�� 1�� ���մϴ�.
    /// </summary>
    public void ShowForLayer(int layerIndex, bool playBossReveal = false)
    {
        ShowForMap(null, layerIndex, playBossReveal);
    }

    /// <summary>
    /// Map ID�� ����� ����� ������ �켱 ǥ���ϰ�, ������ ���̾� ���� ����� ǥ���մϴ�.
    /// </summary>
    public void ShowForMap(
        string mapId,
        int layerIndex,
        bool useBossBackground = false,
        bool playBossRevealImmediately = true,
        GameObject configuredBackground = null)
    {
        int row = layerIndex + 1;
        BackgroundRange range = FindRange(mapId, row);

        // ���� Ÿ������ ������ ��� ���� ������ ���̾� ���� ������ �������
        // ������ ���� ����� ����մϴ�. ���� ���������� ������ Layer 9�Դϴ�.
        // Ʃ�丮�󿡼��� ��� �������� ������ St1_00 ����� ����մϴ�.
        GameObject targetPrefab;
        if (IsTutorialBattle())
        {
            targetPrefab = ResolveTutorialBackground();
            if (targetPrefab == null)
                Debug.LogError("[StageBackgroundController] Ʃ�丮�� ��� St1_00�� ã�� �� �����ϴ�. Tutorial Background Prefab�� �����ϼ���.", this);
        }
        else
        {
            targetPrefab = configuredBackground ?? (useBossBackground && st1BossPrefab != null
                ? st1BossPrefab
                : range?.Prefab);
        }

        if (targetPrefab == null)
        {
            // Keep the last valid background when a new reference is missing.
            Debug.LogWarning(
                $"[StageBackgroundController] No background is configured for row {row} (MapId: {mapId}). Keeping the current background, if any.",
                this);
            return;
        }

        // ���� ����� �̹� �����Ǿ� �ִٸ� �ٽ� �������� ����
        if (currentPrefab == targetPrefab && currentInstance != null)
        {
            SuppressPreviouslyIntroducedBossAppear(useBossBackground, mapId);
            if (useBossBackground && playBossRevealImmediately && targetPrefab == st1BossPrefab &&
                !IsPreviouslyIntroducedBossRoom(mapId))
                PlaySt1BossRevealSequence();
            return;
        }

        ClearCurrentBackground();

        Transform parent = spawnRoot != null ? spawnRoot : transform;
        currentInstance = Instantiate(targetPrefab, parent, false);
        currentInstance.name = targetPrefab.name;
        currentPrefab = targetPrefab;
        SuppressPreviouslyIntroducedBossAppear(useBossBackground, mapId);

        if (useBossBackground && playBossRevealImmediately && targetPrefab == st1BossPrefab &&
            !IsPreviouslyIntroducedBossRoom(mapId))
            PlaySt1BossRevealSequence();
    }
    /// <summary>
    /// ���� �࿡ �ش��ϴ� ��� ������ ã���ϴ�.
    /// </summary>
    public string ResolveBackgroundPrefabName(string mapId, int layerIndex)
    {
        if (IsTutorialBattle())
        {
            GameObject tutorialPrefab = ResolveTutorialBackground();
            return tutorialPrefab != null ? tutorialPrefab.name : string.Empty;
        }

        BackgroundRange range = FindRange(mapId, layerIndex + 1);
        return range != null && range.Prefab != null
            ? range.Prefab.name
            : string.Empty;
    }

    private BackgroundRange FindRange(string mapId, int row)
    {
        if (backgroundRanges == null)
            return null;

        if (!string.IsNullOrWhiteSpace(mapId))
        {
            for (int i = 0; i < backgroundRanges.Count; i++)
            {
                BackgroundRange range = backgroundRanges[i];

                if (range != null && range.MatchesMapId(mapId))
                    return range;
            }
        }

        for (int i = 0; i < backgroundRanges.Count; i++)
        {
            BackgroundRange range = backgroundRanges[i];

            if (range != null &&
                !range.HasMapIdOverride &&
                range.Contains(row))
            {
                return range;
            }
        }

        return null;
    }

    private static bool IsPreviouslyIntroducedBossRoom(string mapId)
    {
        MapRuntimeData map = DataManager.Instance?.MapRuntimeStore?.Get();
        return map != null && SaveSystem.Instance != null &&
               string.Equals(map.CurrentMapId, mapId, StringComparison.Ordinal) &&
               SaveSystem.Instance.WasBossIntroStartedForNode(map.CurrentNodeIndex, mapId);
    }

    // �̾��ϱ⿡���� ������ ���� appear�� ������ ������� �ʰ� ��Ȱ��ȭ�մϴ�.
    // ���� ù ����� 2������ ��ȯ�� �������� �ʽ��ϴ�.
    private void SuppressPreviouslyIntroducedBossAppear(bool useBossBackground, string mapId)
    {
        if (!useBossBackground || currentPrefab != st1BossPrefab ||
            currentInstance == null || !IsPreviouslyIntroducedBossRoom(mapId))
            return;

        SpriteTransformSequence[] sequences =
            currentInstance.GetComponentsInChildren<SpriteTransformSequence>(true);
        foreach (SpriteTransformSequence sequence in sequences)
        {
            if (sequence != null &&
                string.Equals(sequence.gameObject.name, "appear", StringComparison.Ordinal))
                sequence.gameObject.SetActive(false);
        }
    }

    public bool PlayCurrentBossReveal()
    {
        return currentPrefab == st1BossPrefab &&
               currentInstance != null &&
               PlaySt1BossRevealSequence();
    }

    /// <summary>
    /// St1_boss ���� ���� ���� ������ �����մϴ�.
    /// </summary>
    private bool PlaySt1BossRevealSequence()
    {
        if (timedObjectRevealSequence == null)
        {
            Debug.LogWarning(
                "[StageBackgroundController] " +
                "Timed Object Reveal Sequence�� �������� �ʾҽ��ϴ�.",
                this
            );

            return false;
        }

        GameObject sequenceObject =
            timedObjectRevealSequence.gameObject;

        // ���� ��ũ��Ʈ�� ���� ������Ʈ�� ���� �ִٸ� Ȱ��ȭ
        if (activateSequenceObject &&
            !sequenceObject.activeSelf)
        {
            sequenceObject.SetActive(true);
        }

        // �θ� ������Ʈ�� ���� �ִ� ��쿡�� ���� �Ұ���
        if (!sequenceObject.activeInHierarchy)
        {
            Debug.LogWarning(
                "[StageBackgroundController] " +
                "Timed Object Reveal Sequence ������Ʈ�� " +
                "Hierarchy���� ��Ȱ��ȭ�Ǿ� �ֽ��ϴ�.",
                this
            );

            return false;
        }

        timedObjectRevealSequence.Play();
        return true;
    }

    /// <summary>
    /// ���� ������ ����� �����մϴ�.
    /// </summary>
    private void ClearCurrentBackground()
    {
        if (currentInstance != null)
        {
            if (Application.isPlaying)
            {
                currentInstance.SetActive(false);
                Destroy(currentInstance);
            }
            else
            {
                DestroyImmediate(currentInstance);
            }
        }

        currentInstance = null;
        currentPrefab = null;
    }
}
