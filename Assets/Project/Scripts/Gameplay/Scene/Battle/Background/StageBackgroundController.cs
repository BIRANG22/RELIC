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

        [Tooltip("이 Map ID에서는 레이어 범위보다 이 배경을 우선 사용합니다.")]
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

    [Header("배경 생성 설정")]
    [Tooltip("배경 프리팹이 생성될 부모 오브젝트")]
    [SerializeField] private Transform spawnRoot;

    [Tooltip("행 범위별로 생성할 배경 프리팹")]
    [SerializeField]
    private List<BackgroundRange> backgroundRanges = new();

    [Header("St1 Boss 연출 설정")]
    [Tooltip("보스 구간에서 생성되는 St1_boss 프리팹")]
    [SerializeField] private GameObject st1BossPrefab;

    [Tooltip("St1_boss가 생성될 때 실행할 순차 등장 연출")]
    [SerializeField]
    private TimedObjectRevealSequence timedObjectRevealSequence;

    [Tooltip("연출 스크립트 오브젝트가 꺼져 있으면 자동으로 활성화")]
    [SerializeField] private bool activateSequenceObject = true;

    [Header("Tutorial Background")]
    [Tooltip("튜토리얼 전투에서 항상 사용할 배경입니다. 비워두면 배경 목록에서 St1_00을 자동으로 찾습니다.")]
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

    /// <summary>
    /// 현재 레이어에 해당하는 배경을 생성합니다.
    /// layerIndex는 0부터 시작하므로 행 번호는 1을 더합니다.
    /// </summary>
    public void ShowForLayer(int layerIndex, bool playBossReveal = false)
    {
        ShowForMap(null, layerIndex, playBossReveal);
    }

    /// <summary>
    /// Map ID에 연결된 배경이 있으면 우선 표시하고, 없으면 레이어 범위 배경을 표시합니다.
    /// </summary>
    public void ShowForMap(
        string mapId,
        int layerIndex,
        bool useBossBackground = false,
        bool playBossRevealImmediately = true)
    {
        int row = layerIndex + 1;
        BackgroundRange range = FindRange(mapId, row);

        // 보스 타입으로 진입한 경우 기존 마지막 레이어 범위 설정과 관계없이
        // 지정된 보스 배경을 사용합니다. 현재 스테이지의 보스는 Layer 9입니다.
        // 튜토리얼에서는 모든 전투에서 동일한 St1_00 배경을 사용합니다.
        GameObject targetPrefab;
        if (IsTutorialBattle())
        {
            targetPrefab = ResolveTutorialBackground();
            if (targetPrefab == null)
                Debug.LogError("[StageBackgroundController] 튜토리얼 배경 St1_00을 찾을 수 없습니다. Tutorial Background Prefab을 지정하세요.", this);
        }
        else
        {
            targetPrefab = useBossBackground && st1BossPrefab != null
                ? st1BossPrefab
                : range != null ? range.Prefab : null;
        }

        if (targetPrefab == null)
        {
            // Keep the last valid background when a new reference is missing.
            Debug.LogWarning(
                $"[StageBackgroundController] No background is configured for row {row} (MapId: {mapId}). Keeping the current background, if any.",
                this);
            return;
        }

        // 같은 배경이 이미 생성되어 있다면 다시 생성하지 않음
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
        currentInstance.GetComponent<BattlePlaneBackground>()?.Configure(boardPresentation);
        currentPrefab = targetPrefab;
        SuppressPreviouslyIntroducedBossAppear(useBossBackground, mapId);

        if (useBossBackground && playBossRevealImmediately && targetPrefab == st1BossPrefab &&
            !IsPreviouslyIntroducedBossRoom(mapId))
            PlaySt1BossRevealSequence();
    }
    /// <summary>
    /// 현재 행에 해당하는 배경 범위를 찾습니다.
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

    // 이어하기에서는 프리팹 내부 appear가 스스로 재생되지 않게 비활성화합니다.
    // 보스 첫 입장과 2페이즈 전환은 변경하지 않습니다.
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
    /// St1_boss 전용 순차 등장 연출을 실행합니다.
    /// </summary>
    private bool PlaySt1BossRevealSequence()
    {
        if (timedObjectRevealSequence == null)
        {
            Debug.LogWarning(
                "[StageBackgroundController] " +
                "Timed Object Reveal Sequence가 지정되지 않았습니다.",
                this
            );

            return false;
        }

        GameObject sequenceObject =
            timedObjectRevealSequence.gameObject;

        // 연출 스크립트가 붙은 오브젝트가 꺼져 있다면 활성화
        if (activateSequenceObject &&
            !sequenceObject.activeSelf)
        {
            sequenceObject.SetActive(true);
        }

        // 부모 오브젝트가 꺼져 있는 경우에는 실행 불가능
        if (!sequenceObject.activeInHierarchy)
        {
            Debug.LogWarning(
                "[StageBackgroundController] " +
                "Timed Object Reveal Sequence 오브젝트가 " +
                "Hierarchy에서 비활성화되어 있습니다.",
                this
            );

            return false;
        }

        timedObjectRevealSequence.Play();
        return true;
    }

    /// <summary>
    /// 현재 생성된 배경을 제거합니다.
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
