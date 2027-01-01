using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using UnityEngine;

public class BattleGridEffectController : MonoBehaviour
{
    private const string SpiderEggGridEffectId = "GR_spider_egg";
    private const string ExplosiveDollGridEffectId = "GR_explosive_doll";
    private const string ResidueGridEffectId = "GR_Residue";
    private const string CharacterTargetType = "Character";
    private const string CinderMonsterId = "Mon_06";

    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private Transform effectRoot;
    [SerializeField] private Transform effectRootParent;

    [Header("Grid Effect HP UI")]
    [Tooltip("체력이 있는 그리드 효과 위에 표시할 공용 HP UI 프리팹입니다.")]
    [SerializeField] private GridEffectHpUI gridEffectHpUiPrefab;

    [Tooltip("GridEffect HP UI가 생성될 Screen Space Canvas입니다.")]
    [SerializeField] private Canvas gridEffectHpCanvas;
    [SerializeField] private RectTransform gridEffectHpRoot;

    [Tooltip("BoxCollider2D의 위쪽 끝에서 HP UI를 추가로 띄울 월드 Y 오프셋입니다.")]
    [SerializeField] private float gridEffectHpUiWorldYOffset = 0.12f;

    [Header("View")]
    [SerializeField] private Vector3 worldOffset = new(0f, 0.05f, 0f);
    [SerializeField] private float viewScale = 1.0f;
    [SerializeField] private bool overrideSortingLayer;
    [SerializeField] private string sortingLayerName = "Default";
    [SerializeField] private int sortingOrderOffset = -1;
    [SerializeField] private float sortingYMultiplier = 100f;

    [Header("Damage Feedback")]
    [SerializeField] private bool shakeDamageableEffects = true;
    [SerializeField, Min(0f)] private float damageShakeDistance = 0.12f;
    [SerializeField, Min(0.01f)] private float damageShakeDuration = 0.20f;

    [Header("Direct World VFX")]
    [UnityEngine.Serialization.FormerlySerializedAs("playWorldVfxProxies")]
    [SerializeField] private bool playWorldVfx = true;
    [SerializeField] private string worldVfxSortingLayerName = "Unit";
    [SerializeField] private int worldVfxSortingOrderOffset;
    [SerializeField] private float worldVfxYMultiplier = 100f;
    [SerializeField] private float worldVfxLifeTime = 9999f;

    private readonly BattleGridEffectState state = new();
    private readonly Dictionary<int, GameObject> viewsByGridIndex = new();
    private readonly Dictionary<int, GridEffectHpUI> hpUiByGridIndex = new();
    private readonly Dictionary<int, Coroutine> hitShakeRoutines = new();
    private readonly Dictionary<int, Vector3> hitShakeIdlePositions = new();
    private BattleGridEffectService service;
    private GridEffectSpriteDatabase prefabDatabase;

    public BattleGridEffectState State => state;

    public void SpawnInitialEffects(GridManager providedGridManager = null)
    {
        if (!EnsureDependencies(providedGridManager))
            return;

        ClearAll();

        var monsterFootprints = new List<IReadOnlyList<int>>();
        var occupied = CollectOccupiedGridIndices(monsterFootprints);
        IReadOnlyList<BattleGridEffectPlacement> placements =
            service.SpawnRandomEffects(
                state,
                gridManager.Width,
                gridManager.Height,
                occupied,
                monsterFootprints
            );

        for (int i = 0; i < placements.Count; i++)
            SpawnView(placements[i]);
    }


    public void RestoreEffects(
        IReadOnlyList<BattleRoomGridEffectSaveData> savedEffects,
        GridManager providedGridManager = null)
    {
        if (!EnsureDependencies(providedGridManager))
            return;

        ClearAll();

        if (savedEffects == null)
            return;

        for (int i = 0; i < savedEffects.Count; i++)
        {
            BattleRoomGridEffectSaveData saved = savedEffects[i];
            if (saved == null || saved.GridIndex < 0 || string.IsNullOrWhiteSpace(saved.GridEffectId))
                continue;

            if (gridManager.GetCellByIndex(saved.GridIndex) == null)
                continue;

            if (!state.Place(
                    saved.GridIndex,
                    saved.GridEffectId,
                    Mathf.Max(0, saved.RemainingDuration),
                    Mathf.Max(0, saved.HitPoints),
                    saved.OwnerRuntimeId,
                    saved.OwnerMonsterId))
            {
                continue;
            }

            SpawnView(new BattleGridEffectPlacement(
                saved.GridIndex, saved.GridEffectId, saved.OwnerRuntimeId, saved.OwnerMonsterId));
        }
    }

    public void ClearAll()
    {
        state.Clear();
        ClearViews();
    }

    public bool IsBlocked(int gridIndex)
    {
        if (!EnsureDependencies())
            return false;

        return service.IsBlocked(state, gridIndex);
    }

    public bool CanAffectMonster(int gridIndex, MonsterRuntimeData monster)
    {
        return EnsureDependencies() && service.CanAffectMonster(state, gridIndex, monster);
    }

    public bool HasEffect(int gridIndex)
    {
        return state.TryGetEffectId(gridIndex, out _);
    }

    public bool TryPlaceEffect(int gridIndex, string gridEffectId)
    {
        return TryPlaceEffect(gridIndex, gridEffectId, string.Empty, string.Empty);
    }

    public bool TryPlaceEffect(
        int gridIndex,
        string gridEffectId,
        string ownerRuntimeId,
        string ownerMonsterId)
    {
        if (!EnsureDependencies())
            return false;

        if (gridManager.GetCellByIndex(gridIndex) == null)
            return false;

        if (DataManager.Instance.GridEffectDatabase == null ||
            !DataManager.Instance.GridEffectDatabase.TryGet(gridEffectId, out GridEffectData data) ||
            data == null)
        {
            return false;
        }

        if (state.TryGetEffectId(gridIndex, out string existingGridEffectId))
        {
            bool isSameResidue =
                string.Equals(existingGridEffectId, ResidueGridEffectId, System.StringComparison.OrdinalIgnoreCase) &&
                string.Equals(gridEffectId, ResidueGridEffectId, System.StringComparison.OrdinalIgnoreCase);

            if (!isSameResidue)
                return false;

            // 같은 칸에 점액이 다시 생성되면 중첩하지 않고 지속시간만 최대치로 갱신합니다.
            return state.RefreshDuration(gridIndex, data.Duration);
        }

        if (!state.Place(
                gridIndex,
                gridEffectId,
                data.Duration,
                GetInitialHitPoints(data),
                ownerRuntimeId,
                ownerMonsterId))
            return false;

        SpawnView(new BattleGridEffectPlacement(
            gridIndex, gridEffectId, ownerRuntimeId, ownerMonsterId));
        return true;
    }

    public bool CanMonsterDamageEffect(int gridIndex, string attackerRuntimeId)
    {
        state.TryGetOwner(gridIndex, out string ownerRuntimeId, out _);
        return BattleGridEffectDamagePolicy.CanMonsterDamage(ownerRuntimeId, attackerRuntimeId);
    }


    /// <summary>
    /// 실제 상태에는 등록하지 않고 지정한 칸에 GridEffect의 반투명 배치 미리보기를 생성합니다.
    /// </summary>
    internal Vector3 PlacementOffset => worldOffset;

    public bool TryCreatePlacementPreview(
        int gridIndex,
        string gridEffectId,
        float alpha,
        out GameObject preview)
    {
        preview = null;

        if (!EnsureDependencies() ||
            gridManager.GetCellByIndex(gridIndex) == null ||
            string.IsNullOrWhiteSpace(gridEffectId) ||
            prefabDatabase == null ||
            !prefabDatabase.TryGetPrefab(gridEffectId, out GameObject prefab) ||
            prefab == null)
        {
            return false;
        }

        Transform parent = effectRoot != null ? effectRoot : transform;
        preview = Instantiate(prefab, parent);
        preview.name = $"GridEffectPreview_{gridEffectId}_{gridIndex}";
        preview.transform.position = gridManager.GetWorldPositionByIndex(gridIndex) + worldOffset;
        preview.transform.localRotation = prefab.transform.localRotation;
        preview.transform.localScale = prefab.transform.localScale * Mathf.Max(0.01f, viewScale);
        BattleBoardSurface.ConfigureGridView(preview, gridManager.BoardPresentation);
        gridManager.BoardPresentation?.ConfigureUnit(preview);

        DisablePreviewInteraction(preview);
        ApplyRendererSorting(
            preview,
            gridManager.GetSortingCoordinateByIndex(gridIndex));
        ApplyPreviewAlpha(preview, Mathf.Clamp01(alpha));
        preview.SetActive(true);
        return true;
    }

    private static void DisablePreviewInteraction(GameObject preview)
    {
        if (preview == null)
            return;

        Collider[] colliders = preview.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
                colliders[i].enabled = false;
        }

        Collider2D[] colliders2D = preview.GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < colliders2D.Length; i++)
        {
            if (colliders2D[i] != null)
                colliders2D[i].enabled = false;
        }
    }

    private static void ApplyPreviewAlpha(GameObject preview, float alpha)
    {
        if (preview == null)
            return;

        SpriteRenderer[] spriteRenderers = preview.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            SpriteRenderer renderer = spriteRenderers[i];
            if (renderer == null)
                continue;

            Color color = renderer.color;
            color.a *= alpha;
            renderer.color = color;
        }

        CanvasGroup[] canvasGroups = preview.GetComponentsInChildren<CanvasGroup>(true);
        for (int i = 0; i < canvasGroups.Length; i++)
        {
            CanvasGroup group = canvasGroups[i];
            if (group == null)
                continue;

            group.alpha *= alpha;
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        ParticleSystem[] particleSystems = preview.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particleSystems.Length; i++)
        {
            ParticleSystem particleSystem = particleSystems[i];
            if (particleSystem == null)
                continue;

            ParticleSystem.MainModule main = particleSystem.main;
            ParticleSystem.MinMaxGradient startColor = main.startColor;

            switch (startColor.mode)
            {
                case ParticleSystemGradientMode.Color:
                    {
                        Color color = startColor.color;
                        color.a *= alpha;
                        main.startColor = color;
                        break;
                    }
                case ParticleSystemGradientMode.TwoColors:
                    {
                        Color minColor = startColor.colorMin;
                        Color maxColor = startColor.colorMax;
                        minColor.a *= alpha;
                        maxColor.a *= alpha;
                        main.startColor = new ParticleSystem.MinMaxGradient(minColor, maxColor);
                        break;
                    }
            }
        }
    }

    public bool TryRemoveEffect(int gridIndex)
    {
        if (!EnsureDependencies())
            return false;

        if (!state.Remove(gridIndex))
            return false;

        RemoveView(gridIndex);
        return true;
    }

    public bool HasDamageableEffect(int gridIndex)
    {
        return state.TryGetHitPoints(gridIndex, out int hitPoints) && hitPoints > 0;
    }

    /// <summary>
    /// 체력을 가진 그리드 효과의 현재 체력과 최대 체력을 반환합니다.
    /// </summary>
    public bool TryGetEffectHitPoints(int gridIndex, out int currentHp, out int maxHp)
    {
        currentHp = 0;
        maxHp = 0;

        if (!state.TryGetHitPoints(gridIndex, out currentHp) ||
            !TryGetEffectData(gridIndex, out GridEffectData data) ||
            data == null ||
            data.HP <= 0)
        {
            currentHp = 0;
            return false;
        }

        maxHp = Mathf.Max(0, data.HP);
        currentHp = Mathf.Clamp(currentHp, 0, maxHp);
        return true;
    }

    public bool IsCharacterTargetEffect(int gridIndex)
    {
        if (!HasDamageableEffect(gridIndex) || !TryGetEffectData(gridIndex, out GridEffectData data))
            return false;

        return string.Equals(
            data.TargetType?.Trim(),
            CharacterTargetType,
            System.StringComparison.OrdinalIgnoreCase);
    }

    public IReadOnlyList<int> GetCharacterTargetGridIndices() => GetTargetGridIndices(false);

    public IReadOnlyList<int> GetTargetGridIndices(bool includeAllDamageable)
    {
        List<int> result = new();
        IReadOnlyList<BattleGridEffectPlacement> placements = state.GetPlacements();

        for (int i = 0; i < placements.Count; i++)
        {
            int gridIndex = placements[i].GridIndex;

            if (includeAllDamageable ? HasDamageableEffect(gridIndex) : IsCharacterTargetEffect(gridIndex))
                result.Add(gridIndex);
        }

        return result;
    }

    public bool TryDamageEffect(int gridIndex, int damage, out bool destroyed)
    {
        destroyed = false;

        if (!EnsureDependencies())
            return false;

        if (damage <= 0)
            return false;

        var log = BattleEffectInfoFeed.ActiveResult;
        int previousHp = 0;
        GridEffectData obstacle = null;
        if (log != null && state.TryGetHitPoints(gridIndex, out previousHp))
            TryGetEffectData(gridIndex, out obstacle);
        if (!state.DamageHitPoints(gridIndex, damage, out destroyed))
            return false;

        if (log != null && obstacle != null)
        {
            state.TryGetHitPoints(gridIndex, out int currentHp);
            log.Add("grid:" + gridIndex, GameDataLocalization.GridEffectName(obstacle),
                BattleLogDetail.Effect("피해", previousHp - Mathf.Max(0, currentHp)), true);
        }

        if (!destroyed && hpUiByGridIndex.TryGetValue(gridIndex, out GridEffectHpUI hpUi) && hpUi != null)
            hpUi.ShowAfterDamage();

        if (shakeDamageableEffects && viewsByGridIndex.TryGetValue(gridIndex, out GameObject damagedView) && damagedView != null && isActiveAndEnabled && Application.isPlaying)
        {
            // 연속 피격 중에는 이전 코루틴의 중간 위치를 기준점으로 삼지 않습니다.
            if (hitShakeRoutines.TryGetValue(gridIndex, out Coroutine oldRoutine) && oldRoutine != null)
            {
                StopCoroutine(oldRoutine);
                hitShakeRoutines.Remove(gridIndex);
            }

            if (!hitShakeIdlePositions.TryGetValue(gridIndex, out Vector3 idlePosition))
            {
                idlePosition = damagedView.transform.localPosition;
                hitShakeIdlePositions[gridIndex] = idlePosition;
            }
            damagedView.transform.localPosition = idlePosition;

            // Destroyed objects stay visible only for the short hit feedback.
            if (destroyed)
            {
                foreach (Collider2D collider in damagedView.GetComponentsInChildren<Collider2D>(true))
                    collider.enabled = false;
            }

            hitShakeRoutines[gridIndex] = StartCoroutine(ShakeDamagedView(gridIndex, damagedView, destroyed));
        }
        else if (destroyed)
        {
            RemoveView(gridIndex);
        }

        return true;
    }

    private IEnumerator ShakeDamagedView(int gridIndex, GameObject view, bool removeAfterShake)
    {
        if (view == null)
            yield break;

        Transform visual = view.transform;
        if (!hitShakeIdlePositions.TryGetValue(gridIndex, out Vector3 originalPosition))
        {
            originalPosition = visual.localPosition;
            hitShakeIdlePositions[gridIndex] = originalPosition;
        }

        float elapsed = 0f;
        float distance = Mathf.Max(0f, damageShakeDistance);
        float duration = Mathf.Max(0.01f, damageShakeDuration);
        while (elapsed < duration && view != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float damping = (1f - t) * (1f - t);
            float offset = Mathf.Sin(t * Mathf.PI * 6f) * distance * damping;
            visual.localPosition = originalPosition + Vector3.right * offset;
            yield return null;
        }

        if (view != null)
            visual.localPosition = originalPosition;
        hitShakeRoutines.Remove(gridIndex);
        if (removeAfterShake && viewsByGridIndex.TryGetValue(gridIndex, out GameObject currentView) && currentView == view)
            RemoveView(gridIndex);
    }

    public void ResolveTurnEndGridEffects()
    {
        if (!EnsureDependencies())
            return;

        IReadOnlyList<BattleGridEffectPlacement> placements = state.GetPlacements();
        List<int> explosiveDollGridIndices = new();

        for (int i = 0; i < placements.Count; i++)
        {
            BattleGridEffectPlacement placement = placements[i];

            if (string.Equals(
                    placement.GridEffectId,
                    ExplosiveDollGridEffectId,
                    System.StringComparison.OrdinalIgnoreCase))
            {
                explosiveDollGridIndices.Add(placement.GridIndex);
            }
        }

        for (int i = 0; i < explosiveDollGridIndices.Count; i++)
            ExplodeDoll(explosiveDollGridIndices[i]);
    }

    private void ExplodeDoll(int gridIndex)
    {
        if (!TryGetEffectData(gridIndex, out GridEffectData data) || gridManager == null)
            return;

        int damage = Mathf.Max(0, data.ValueRate);
        Vector2Int origin = gridManager.IndexToCoord(gridIndex);
        HashSet<MonsterUnit> damagedMonsters = new();

        for (int y = -1; y <= 1; y++)
        {
            for (int x = -1; x <= 1; x++)
            {
                if (x == 0 && y == 0)
                    continue;

                Vector2Int coord = origin + new Vector2Int(x, y);

                if (!gridManager.IsValidCoord(coord))
                    continue;

                int targetGridIndex = gridManager.CoordToIndex(coord);

                if (!BattleOccupancyService.TryGetMonsterAtGrid(targetGridIndex, out MonsterUnit monster) ||
                    monster == null ||
                    monster.RuntimeData == null ||
                    monster.RuntimeData.IsDead ||
                    !damagedMonsters.Add(monster))
                {
                    continue;
                }

                BattleEffectUtility.DamageMonster(monster, damage);
            }
        }

        TryRemoveEffect(gridIndex);
    }

    public void AdvanceTurnDurations()
    {
        if (!EnsureDependencies())
            return;

        IReadOnlyList<BattleGridEffectPlacement> expiredPlacements = state.AdvanceDurationsDetailed();

        for (int i = 0; i < expiredPlacements.Count; i++)
        {
            BattleGridEffectPlacement placement = expiredPlacements[i];
            RemoveView(placement.GridIndex);

            if (placement.GridEffectId == SpiderEggGridEffectId)
                SpawnCinderFromExpiredEgg(placement.GridIndex);
        }
    }

    public void ApplyStandingResidueToPlayers()
    {
        if (!EnsureDependencies())
            return;

        BattleCharacter[] characters = FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter character = characters[i];

            if (character == null || character.RuntimeData == null || character.RuntimeData.IsDead)
                continue;

            int gridIndex = character.CurrentGridIndex;

            if (gridIndex < 0 ||
                !state.TryGetEffectId(gridIndex, out string gridEffectId) ||
                !string.Equals(gridEffectId, "GR_Residue", System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // 잔여물 위에서 새 턴을 시작하면 이동하지 않았더라도 다시 피해를 받습니다.
            ApplyToPlayer(gridIndex, character);
        }
    }

    public BattleGridEffectApplyResult ApplyToPlayer(int gridIndex, BattleCharacter character)
    {
        if (character == null || character.RuntimeData == null)
            return BattleGridEffectApplyResult.None;

        if (BattleEquipmentEffectService.IgnoresGridEffects(character.RuntimeData, true))
            return BattleGridEffectApplyResult.None;

        if (!EnsureDependencies())
            return BattleGridEffectApplyResult.None;

        int hpBefore = character.RuntimeData.CurrentHP;
        int shieldBefore = character.RuntimeData.CurrentShield;
        BattleGridEffectApplyResult result =
            service.ApplyToPlayer(state, gridIndex, character.RuntimeData);

        int hpDamage = Mathf.Max(0, hpBefore - character.RuntimeData.CurrentHP);
        int shieldDamage = Mathf.Max(0, shieldBefore - character.RuntimeData.CurrentShield);
        int appliedDamage = hpDamage + shieldDamage;

        // 그리드 효과 피해는 스킬 피해와 합산하지 않고 별도의 피해 숫자로 표시합니다.
        if (appliedDamage > 0)
        {
            BattleDamageTextPopupUI.PrepareTargetHud(character.transform);
            BattleRunStatisticsRecorder.RecordDamageTaken(
                character.RuntimeData.CharacterId,
                appliedDamage,
                hpBefore > 0 && character.RuntimeData.CurrentHP <= 0);
        }

        BattlePlayerIncapacitationService.Resolve(character.RuntimeData, hpBefore);

        if (appliedDamage > 0)
        {
            BattleEffectInfoFeed.LogGridDamage(character, result.GridEffectId, hpDamage, shieldDamage);
            BattleDamageTextPopupUI.ShowDamageWithArmorLoss(character.transform, hpDamage, shieldDamage);
            BattleEffectUtility.OnPlayerDamaged?.Invoke(character);
            BattleEffectUtility.OnPlayerHudRefreshRequested?.Invoke(character);
        }

        PresentAppliedEffects(character, result, character.RuntimeData.CurrentHP > hpBefore);
        RemoveViewIfConsumed(result);
        return result;
    }

    public BattleGridEffectApplyResult ApplyToMonster(int gridIndex, MonsterUnit monster, bool suppressGridHit = false)
    {
        if (monster == null || monster.RuntimeData == null)
            return BattleGridEffectApplyResult.None;

        if (!EnsureDependencies())
            return BattleGridEffectApplyResult.None;

        int hpBefore = monster.RuntimeData.CurrentHP;
        int shieldBefore = monster.RuntimeData.CurrentShield;
        BattleGridEffectApplyResult result =
            service.ApplyToMonster(state, gridIndex, monster.RuntimeData);

        int hpDamage = Mathf.Max(0, hpBefore - monster.RuntimeData.CurrentHP);
        int shieldDamage = Mathf.Max(0, shieldBefore - monster.RuntimeData.CurrentShield);

        // 그리드 효과로 받은 몬스터 피해도 일반 피해와 같은 팝업으로 표시합니다.
        if (hpDamage > 0 || shieldDamage > 0)
        {
            BattleDamageTextPopupUI.PrepareTargetHud(monster.transform);
            BattleEffectInfoFeed.LogGridDamage(monster, result.GridEffectId, hpDamage, shieldDamage);
            BattleDamageTextPopupUI.ShowDamageWithArmorLoss(monster.transform, hpDamage, shieldDamage);
        }

        PresentAppliedEffects(monster, result, monster.RuntimeData.CurrentHP > hpBefore, suppressGridHit);
        RemoveViewIfConsumed(result);

        if (result.Applied)
            monster.ShowAndRefreshHUD();

        return result;
    }

    private bool EnsureDependencies(GridManager providedGridManager = null)
    {
        if (gridManager == null)
            gridManager = providedGridManager;

        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>(FindObjectsInactive.Include);

        if (DataManager.Instance == null || DataManager.Instance.GridEffectDatabase == null)
            return false;

        service ??= new BattleGridEffectService(DataManager.Instance.GridEffectDatabase);
        prefabDatabase = DataManager.Instance.GridEffectSpriteDatabase;

        if (effectRoot == null)
            effectRoot = GetOrCreateEffectRoot();

        return gridManager != null;
    }

    private void OnEnable()
    {
        if (effectRootParent != null && effectRoot != null)
            effectRoot.gameObject.SetActive(true);
    }

    private void OnDisable()
    {
        if (effectRootParent != null && effectRoot != null)
            effectRoot.gameObject.SetActive(false);
    }

    private Transform GetOrCreateEffectRoot()
    {
        Transform parent = effectRootParent != null ? effectRootParent : transform;
        Transform root = parent.Find("GridEffectRoot");
        if (root == null)
        {
            root = new GameObject("GridEffectRoot").transform;
            root.SetParent(parent, false);
        }

        if (effectRootParent != null)
            root.gameObject.SetActive(isActiveAndEnabled);
        return root;
    }

    private HashSet<int> CollectOccupiedGridIndices(List<IReadOnlyList<int>> monsterFootprints)
    {
        HashSet<int> occupied = new();

        BattleCharacter[] characters = FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter character = characters[i];

            if (character == null || character.RuntimeData == null || character.RuntimeData.IsDead)
                continue;

            if (character.CurrentGridIndex >= 0)
                occupied.Add(character.CurrentGridIndex);
        }

        MonsterUnit[] monsters = FindObjectsByType<MonsterUnit>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < monsters.Length; i++)
        {
            MonsterUnit monster = monsters[i];

            if (monster == null || monster.RuntimeData == null || monster.RuntimeData.IsDead)
                continue;

            monsterFootprints.Add(monster.OccupiedGridIndices);
            for (int cellIndex = 0; cellIndex < monster.OccupiedGridIndices.Count; cellIndex++)
            {
                int gridIndex = monster.OccupiedGridIndices[cellIndex];

                if (gridIndex >= 0)
                    occupied.Add(gridIndex);
            }
        }

        return occupied;
    }

    private static int GetInitialHitPoints(GridEffectData data)
    {
        return data != null ? Mathf.Max(0, data.HP) : 0;
    }

    private bool TryGetEffectData(int gridIndex, out GridEffectData data)
    {
        data = null;

        if (!state.TryGetEffectId(gridIndex, out string gridEffectId) ||
            DataManager.Instance == null ||
            DataManager.Instance.GridEffectDatabase == null)
        {
            return false;
        }

        return DataManager.Instance.GridEffectDatabase.TryGet(gridEffectId, out data) && data != null;
    }

    private void SpawnCinderFromExpiredEgg(int eggGridIndex)
    {
        int spawnGridIndex = FindAvailableCinderSpawnGrid(eggGridIndex);

        if (spawnGridIndex < 0)
            return;

        BattleMonsterSpawner spawner =
            FindFirstObjectByType<BattleMonsterSpawner>(FindObjectsInactive.Include);

        if (spawner == null)
            return;

        SpawnedMonsterResult result =
            spawner.SpawnRuntimeMonster(CinderMonsterId, new List<int> { spawnGridIndex });

        if (result == null || result.RuntimeData == null || result.MonsterTransform == null)
            return;

        // Cinder hatched from an egg starts without innate armor and never grants a kill reward.
        result.RuntimeData.ClearAllShield();
        result.RuntimeData.SuppressDeathReward = true;

        BattleRoomLoader roomLoader =
            FindFirstObjectByType<BattleRoomLoader>(FindObjectsInactive.Include);

        if (roomLoader != null)
            roomLoader.RegisterRuntimeMonster(result);
    }

    private int FindAvailableCinderSpawnGrid(int preferredGridIndex)
    {
        if (IsSpawnGridAvailable(preferredGridIndex))
            return preferredGridIndex;

        if (gridManager == null)
            return -1;

        Vector2Int originCoord = gridManager.IndexToCoord(preferredGridIndex);
        Vector2Int[] offsets =
        {
            Vector2Int.right,
            Vector2Int.left,
            Vector2Int.up,
            Vector2Int.down
        };

        for (int i = 0; i < offsets.Length; i++)
        {
            Vector2Int coord = originCoord + offsets[i];

            if (!gridManager.IsValidCoord(coord))
                continue;

            int gridIndex = gridManager.CoordToIndex(coord);

            if (IsSpawnGridAvailable(gridIndex))
                return gridIndex;
        }

        int cellCount = gridManager.Width * gridManager.Height;
        int bestGridIndex = -1;
        int bestDistance = int.MaxValue;

        for (int gridIndex = 0; gridIndex < cellCount; gridIndex++)
        {
            if (!IsSpawnGridAvailable(gridIndex))
                continue;

            Vector2Int coord = gridManager.IndexToCoord(gridIndex);
            int distance = Mathf.Abs(coord.x - originCoord.x) + Mathf.Abs(coord.y - originCoord.y);

            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            bestGridIndex = gridIndex;
        }

        return bestGridIndex;
    }

    private bool IsSpawnGridAvailable(int gridIndex)
    {
        if (gridIndex < 0 || gridManager == null)
            return false;

        if (gridManager.GetCellByIndex(gridIndex) == null)
            return false;

        if (BattleOccupancyService.IsOccupiedByAnyUnit(gridIndex))
            return false;

        if (HasEffect(gridIndex) || IsBlocked(gridIndex))
            return false;

        return true;
    }

    private void SpawnView(BattleGridEffectPlacement placement)
    {
        if (gridManager == null || prefabDatabase == null)
            return;

        if (!prefabDatabase.TryGetPrefab(placement.GridEffectId, out GameObject prefab) || prefab == null)
            return;

        RemoveView(placement.GridIndex);

        Transform parent = effectRoot != null ? effectRoot : transform;
        GameObject view = Instantiate(prefab, parent);
        view.name = $"GridEffect_{placement.GridEffectId}_{placement.GridIndex}";
        view.transform.position = gridManager.GetWorldPositionByIndex(placement.GridIndex) + worldOffset;
        view.transform.localRotation = prefab.transform.localRotation;
        view.transform.localScale = prefab.transform.localScale * Mathf.Max(0.01f, viewScale);
        BattleBoardSurface.ConfigureGridView(view, gridManager.BoardPresentation);
        gridManager.BoardPresentation?.ConfigureUnit(view);

        // Clone child sources before the grid depth is added to their prefab orders.
        view.SetActive(true);
        PlayWorldVfx(view, view.transform.position);
        ApplyRendererSorting(
            view,
            gridManager.GetSortingCoordinateByIndex(placement.GridIndex));

        // 그리드 효과의 실제 오브젝트 또는 VFX 위에 마우스를 올리면
        // GameData의 Name / ToolTip을 표시할 수 있도록 공통 호버 대상을 자동으로 붙입니다.
        GridEffectHoverTarget.Attach(
            view,
            placement.GridEffectId,
            null,
            this,
            placement.GridIndex);

        viewsByGridIndex[placement.GridIndex] = view;
        hitShakeIdlePositions[placement.GridIndex] = view.transform.localPosition;
        SpawnHpUi(placement.GridIndex, placement.GridEffectId, view);
    }

    private void SpawnHpUi(int gridIndex, string gridEffectId, GameObject view)
    {
        RemoveHpUi(gridIndex);

        if (view == null ||
            gridEffectHpUiPrefab == null ||
            gridEffectHpCanvas == null ||
            DataManager.Instance == null ||
            DataManager.Instance.GridEffectDatabase == null ||
            !DataManager.Instance.GridEffectDatabase.TryGet(gridEffectId, out GridEffectData data) ||
            data == null ||
            data.HP <= 0)
        {
            return;
        }

        // 호버 판정과 동일하게 프리팹에 직접 설정한 BoxCollider2D를 기준으로 사용합니다.
        BoxCollider2D targetCollider = view.GetComponentInChildren<BoxCollider2D>(true);

        if (targetCollider == null)
        {
            Debug.LogWarning(
                $"[BattleGridEffectController] HP UI를 표시할 BoxCollider2D가 없습니다. GridEffect={gridEffectId}",
                view);
            return;
        }

        Transform parent = gridEffectHpRoot != null ? gridEffectHpRoot : gridEffectHpCanvas.transform;
        GridEffectHpUI hpUi = Instantiate(gridEffectHpUiPrefab, parent, false);
        hpUi.name = $"GridEffectHpUI_{gridEffectId}_{gridIndex}";
        hpUi.gameObject.SetActive(true);
        hpUi.Bind(
            this,
            gridIndex,
            targetCollider,
            gridEffectHpCanvas,
            gridEffectHpUiWorldYOffset);

        hpUiByGridIndex[gridIndex] = hpUi;
    }

    private void RemoveHpUi(int gridIndex)
    {
        if (!hpUiByGridIndex.TryGetValue(gridIndex, out GridEffectHpUI hpUi))
            return;

        hpUiByGridIndex.Remove(gridIndex);

        if (hpUi == null)
            return;

        hpUi.gameObject.SetActive(false);

        if (Application.isPlaying)
            Destroy(hpUi.gameObject);
        else
            DestroyImmediate(hpUi.gameObject);
    }

    private void ApplyRendererSorting(GameObject view, float cellWorldY)
    {
        if (view == null)
            return;

        Renderer[] renderers = view.GetComponentsInChildren<Renderer>(true);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];

            if (renderer == null)
                continue;

            int prefabSortingOrder = renderer.sortingOrder;

            if (overrideSortingLayer && !string.IsNullOrWhiteSpace(sortingLayerName))
                renderer.sortingLayerName = sortingLayerName;

            renderer.sortingOrder = BattleGridEffectSortingPolicy.ResolveOrder(
                cellWorldY,
                sortingYMultiplier,
                sortingOrderOffset,
                prefabSortingOrder);
        }
    }

    private void PlayWorldVfx(GameObject view, Vector3 worldPosition)
    {
        if (!playWorldVfx || view == null)
            return;

        GridEffectWorldVfxPresenter[] presenters =
            view.GetComponentsInChildren<GridEffectWorldVfxPresenter>(true);

        if (presenters.Length == 0)
            return;

        GridEffectWorldVfxSpawnContext context = new(
            worldPosition,
            gridManager.gameObject.layer,
            worldVfxSortingLayerName,
            worldVfxSortingOrderOffset,
            worldVfxYMultiplier,
            worldVfxLifeTime);
        context.Board = gridManager.BoardPresentation;

        for (int i = 0; i < presenters.Length; i++)
            presenters[i].Play(context);
    }

    private void PresentAppliedEffects(
        Component target,
        BattleGridEffectApplyResult result,
        bool hpRecovered,
        bool suppressGridHit = false)
    {
        if (target == null || result == null || !result.Applied)
            return;

        BattleUnitAnimator animator = ResolveUnitAnimator(target);

        if (animator == null)
            return;

        if (HasDamageEffect(result.AppliedEffectIds))
        {
            if (ShouldPlayDeadPresentation(target))
                animator.PlayDead();
            else if (!suppressGridHit && !IsDeadTarget(target))
                animator.PlayHit();
        }

        if (hpRecovered && HasHealEffect(result.AppliedEffectIds))
            animator.PlayHeal();

        for (int i = 0; i < result.AppliedEffectIds.Count; i++)
        {
            string effectId = result.AppliedEffectIds[i];

            if (IsDamageEffect(effectId) || IsHealEffect(effectId))
                continue;

            animator.PlayStatusVfx(effectId);
        }
    }

    private static BattleUnitAnimator ResolveUnitAnimator(Component target)
    {
        if (target == null)
            return null;

        BattleUnitAnimator animator = target.GetComponent<BattleUnitAnimator>();

        if (animator != null)
            return animator;

        animator = target.GetComponentInChildren<BattleUnitAnimator>(true);

        if (animator != null)
            return animator;

        return target.GetComponentInParent<BattleUnitAnimator>();
    }

    private static bool IsDeadTarget(Component target)
    {
        if (target is BattleCharacter character)
            return character.RuntimeData != null && character.RuntimeData.IsDead;

        if (target is MonsterUnit monster)
            return monster.RuntimeData != null && monster.RuntimeData.IsDead;

        return false;
    }

    private static bool ShouldPlayDeadPresentation(Component target)
    {
        if (target is MonsterUnit monster)
            return ShouldPlayDeadPresentation(monster.RuntimeData);

        return IsDeadTarget(target);
    }

    public static bool ShouldPlayDeadPresentation(MonsterRuntimeData runtimeData)
    {
        return runtimeData != null &&
               runtimeData.IsDead &&
               !BossPhaseTransition.IsPhaseOneBoss(runtimeData.MonsterId);
    }

    private static bool HasDamageEffect(IReadOnlyList<string> effectIds)
    {
        if (effectIds == null)
            return false;

        for (int i = 0; i < effectIds.Count; i++)
        {
            if (IsDamageEffect(effectIds[i]))
                return true;
        }

        return false;
    }

    private static bool HasHealEffect(IReadOnlyList<string> effectIds)
    {
        if (effectIds == null)
            return false;

        for (int i = 0; i < effectIds.Count; i++)
        {
            if (IsHealEffect(effectIds[i]))
                return true;
        }

        return false;
    }

    private static bool IsDamageEffect(string effectId)
    {
        if (string.IsNullOrWhiteSpace(effectId))
            return false;

        string normalized = effectId.Trim();
        return normalized == "E_Damage" ||
               normalized == "E_Strike" ||
               normalized == "E_Pierce";
    }

    private static bool IsHealEffect(string effectId)
    {
        if (string.IsNullOrWhiteSpace(effectId))
            return false;

        string normalized = effectId.Trim();

        if (normalized == "E_Heal")
            return false;

        return normalized == "E_Cure" ||
               normalized == "E_Focus" ||
               normalized.IndexOf("Recover", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void RemoveViewIfConsumed(BattleGridEffectApplyResult result)
    {
        if (result == null || !result.Consumed)
            return;

        RemoveView(result.GridIndex);
    }

    private void RemoveView(int gridIndex)
    {
        if (hitShakeRoutines.TryGetValue(gridIndex, out Coroutine shakeRoutine))
        {
            hitShakeRoutines.Remove(gridIndex);
            if (shakeRoutine != null)
                StopCoroutine(shakeRoutine);
        }

        if (viewsByGridIndex.TryGetValue(gridIndex, out GameObject shakingView) && shakingView != null &&
            hitShakeIdlePositions.TryGetValue(gridIndex, out Vector3 savedIdlePosition))
        {
            shakingView.transform.localPosition = savedIdlePosition;
        }
        hitShakeIdlePositions.Remove(gridIndex);
        RemoveHpUi(gridIndex);

        if (!viewsByGridIndex.TryGetValue(gridIndex, out GameObject view))
            return;

        viewsByGridIndex.Remove(gridIndex);

        if (view == null)
            return;

        CleanupWorldVfx(view);
        view.SetActive(false);

        if (Application.isPlaying)
            Destroy(view);
        else
            DestroyImmediate(view);
    }

    private static void CleanupWorldVfx(GameObject view)
    {
        if (view == null)
            return;

        GridEffectWorldVfxPresenter[] presenters =
            view.GetComponentsInChildren<GridEffectWorldVfxPresenter>(true);

        for (int i = 0; i < presenters.Length; i++)
            presenters[i].CleanupSpawnedVfx();
    }

    private void ClearViews()
    {
        List<int> gridIndices = new(viewsByGridIndex.Keys);

        for (int i = 0; i < gridIndices.Count; i++)
            RemoveView(gridIndices[i]);

        viewsByGridIndex.Clear();
        hpUiByGridIndex.Clear();
        hitShakeIdlePositions.Clear();
        hitShakeRoutines.Clear();
    }
}
