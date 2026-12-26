using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using Relic.Gameplay.Battle;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BattleStatusEffectService
{
    private const string FortressEffectId = "E_Fortress";
    private const int FortressPresentationIndex = 4;
    private const int FortressShieldPerTurn = 10;
    private const float FortressPresentationDelay = 0.65f;

    // Commit every fortress result before any animation can suspend execution.
    public static IEnumerator PlayMonsterTurnStartTraitsRoutine()
    {
        MonsterUnit[] monsters = Object.FindObjectsByType<MonsterUnit>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        var results = new List<(MonsterUnit Unit, FortressResult Result)>();
        foreach (var monster in monsters)
        {
            var result = BattleFortressService.Execute(monster?.RuntimeData, monster?.RuntimeData?.RuntimeId);
            if (result.Applied) results.Add((monster, result));
        }
        foreach (var entry in results)
        {
            var monster = entry.Unit;
            if (monster == null || monster.RuntimeData == null || monster.RuntimeData.IsDead) continue;
            var animator = monster.GetComponent<BattleUnitAnimator>();
            if (animator != null)
            {
                animator.PlayMonsterActionPresentation(FortressPresentationIndex);
                yield return new WaitForSeconds(FortressPresentationDelay);
                if (monster != null && !monster.RuntimeData.IsDead) animator.PlayIdle();
            }
            if (monster == null || monster.RuntimeData == null || monster.RuntimeData.IsDead) continue;
            BattleEffectInfoFeed.LogMonsterTrait(monster.RuntimeData, FortressEffectId,
                BattleLogDetail.Effect("E_Armor", entry.Result.ArmorAdded));
            BattleDamageTextPopupUI.ShowArmorGain(monster.transform, entry.Result.ArmorAdded);
            monster.ShowAndRefreshHUD();
        }
        yield return PlayArabellaWebCreationRoutine(monsters);
        yield return PlayNocturnPortalPresentationsRoutine(monsters);
    }

    public static IEnumerator ApplyLycanTurnStartTraceRoutine(IEnumerable<MonsterUnit> monsters, System.Action<MonsterUnit> onDefeated = null)
    {
        foreach (MonsterUnit monster in new List<MonsterUnit>(monsters))
            yield return ApplyLycanTraceRoutine(monster, onDefeated);
    }

    private static IEnumerator ApplyLycanTraceRoutine(MonsterUnit monster, System.Action<MonsterUnit> onDefeated)
    {
        if (monster?.RuntimeData == null || monster.RuntimeData.IsDead || monster.MainGridIndex < 0 ||
            !monster.RuntimeData.StatusEffects.Exists(status => status != null && status.EffectId == "E_Trace"))
            yield break;

        GridManager grid = Object.FindFirstObjectByType<GridManager>(FindObjectsInactive.Include);
        if (grid == null)
            yield break;

        Vector2Int origin = grid.IndexToCoord(monster.MainGridIndex);
        BattleCharacter closest = null;
        int closestDistance = int.MaxValue;
        foreach (BattleCharacter player in Object.FindObjectsByType<BattleCharacter>(
                     FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
        {
            if (player.RuntimeData == null || player.RuntimeData.IsDead ||
                player.CurrentGridIndex < 0 || !LycanAI.HasBleed(player))
                continue;

            Vector2Int delta = grid.IndexToCoord(player.CurrentGridIndex) - origin;
            int distance = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
            if (distance > closestDistance ||
                (distance == closestDistance && closest != null &&
                 player.CurrentGridIndex >= closest.CurrentGridIndex))
                continue;
            closest = player;
            closestDistance = distance;
        }
        if (closest == null)
            yield break;

        var effects = Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);
        Vector2Int target = grid.IndexToCoord(closest.CurrentGridIndex);
        int landing = -1;
        int landingDistance = int.MaxValue;
        for (int x = -1; x <= 1; x++)
        {
            Vector2Int cell = target + new Vector2Int(x, 0);
            if (x == 0 || !grid.IsValidCoord(cell))
                continue;
            int index = grid.CoordToIndex(cell);
            if (grid.GetCellByIndex(index) == null ||
                BattleOccupancyService.IsOccupiedByAnyUnit(index, null, monster) ||
                effects?.IsBlocked(index) == true)
                continue;
            Vector2Int delta = cell - origin;
            int distance = Mathf.Abs(delta.x) + Mathf.Abs(delta.y);
            if (distance >= landingDistance)
                continue;
            landing = index;
            landingDistance = distance;
        }

        if (landing < 0 || landing == monster.MainGridIndex ||
            TryBlockGridMovement(monster.RuntimeData.StatusEffects, target: monster.transform))
            yield break;
        Vector2Int moveOffset = grid.IndexToCoord(landing) - origin;
        monster.MoveOccupiedCells(moveOffset, grid);
        if (monster.MainGridIndex != landing)
            yield break;

        BattleEffectInfoFeed.LogMonsterTrait(monster.RuntimeData, "E_Trace", GameLocalization.Get("common.move", "이동"));
        yield return PlayLycanTraceMovementRoutine(monster, grid.GetWorldPositionByIndex(landing));
        if (monster == null || monster.RuntimeData == null || monster.RuntimeData.IsDead)
            yield break;
        BattleEffectUtility.ApplyMovementBleed(monster);
        if (monster.RuntimeData.IsDead)
        {
            onDefeated?.Invoke(monster);
            yield break;
        }
        // 추적 착지 후 복귀한 Idle을 그리드 피격 모션으로 덮어쓰지 않는다.
        effects?.ApplyToMonster(landing, monster, suppressGridHit: true);
        if (monster.RuntimeData.IsDead) onDefeated?.Invoke(monster);
    }

    private static IEnumerator PlayLycanTraceMovementRoutine(MonsterUnit monster, Vector3 destination)
    {
        const float arcHeight = 0.85f;
        const float baseDuration = 0.24f;
        Transform root = monster.transform;
        Vector3 start = root.position;
        var animator = monster.GetComponent<BattleUnitAnimator>();
        animator?.PlayMove();
        float duration = BattlePresentationSpeedSettings.ScaleDuration(baseDuration);
        try
        {
            float elapsed = 0f;
            while (elapsed < duration && root != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                root.position = Vector3.Lerp(start, destination, t) + Vector3.up * (4f * arcHeight * t * (1f - t));
                yield return null;
            }
        }
        finally
        {
            if (root != null)
                root.position = destination;
            if (animator != null && monster.RuntimeData != null && !monster.RuntimeData.IsDead)
                animator.PlayIdle();
        }
    }

    private const string ArabellaWebTraitId = "E_WebCreation";
    private const string ArabellaWebGridEffectId = "GR_spider_web";
    private const float ArabellaWebPresentationDelay = 0.65f;

    private static bool CanCreateArabellaWeb(MonsterUnit monster)
    {
        MonsterRuntimeData runtime = monster != null ? monster.RuntimeData : null;
        return runtime != null && !runtime.IsDead &&
               runtime.MonsterId == BossPhaseTransition.PhaseOneMonsterId &&
               runtime.StatusEffects?.Exists(status =>
                   status != null && status.EffectId == ArabellaWebTraitId && status.Stack > 0) == true;
    }

    private static IEnumerator PlayArabellaWebCreationRoutine(MonsterUnit[] monsters)
    {
        if (monsters == null)
            yield break;

        BattleGridEffectController gridEffects = Object.FindFirstObjectByType<BattleGridEffectController>(
            FindObjectsInactive.Include);
        if (gridEffects == null)
            yield break;

        foreach (MonsterUnit monster in monsters)
        {
            if (!CanCreateArabellaWeb(monster))
                continue;

            // 사냥실은 대상 캐릭터에서 아라벨라 쪽으로 접근하는 경로의 인접 칸을 우선합니다.
            GridManager grid = Object.FindFirstObjectByType<GridManager>(FindObjectsInactive.Include);
            if (grid == null)
                continue;

            BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            List<BattleCharacter> candidates = new List<BattleCharacter>();
            List<List<int>> availableCells = new List<List<int>>();
            int bossGridIndex = monster.MainGridIndex;
            if (bossGridIndex < 0)
                continue;
            Vector2Int bossCoord = grid.IndexToCoord(bossGridIndex);
            foreach (BattleCharacter character in characters)
            {
                if (character == null || character.RuntimeData == null || character.RuntimeData.IsDead)
                    continue;

                int centerIndex = character.CurrentGridIndex;
                if (centerIndex < 0)
                    continue;

                Vector2Int center = grid.IndexToCoord(centerIndex);
                List<int> neighboringCells = new List<int>();
                int bestDistance = int.MaxValue;
                for (int x = -1; x <= 1; x++)
                {
                    for (int y = -1; y <= 1; y++)
                    {
                        if (x == 0 && y == 0)
                            continue;

                        Vector2Int coord = center + new Vector2Int(x, y);
                        if (!grid.IsValidCoord(coord))
                            continue;

                        int cell = grid.CoordToIndex(coord);
                        if (gridEffects.HasEffect(cell) ||
                            BattleOccupancyService.IsOccupiedByMonster(cell) ||
                            BattleOccupancyService.TryGetCharacterAtGrid(cell, out _))
                            continue;

                        // 접근 방향에 있는 한 칸을 우선하고, 같은 거리인 칸만 후보로 둡니다.
                        // 안전한 앞쪽 칸이 없다면 주변 빈 칸 중 가장 가까운 칸을 선택합니다.
                        int distance = Mathf.Abs(coord.x - bossCoord.x) +
                                       Mathf.Abs(coord.y - bossCoord.y);
                        if (distance < bestDistance)
                        {
                            bestDistance = distance;
                            neighboringCells.Clear();
                        }
                        if (distance == bestDistance)
                            neighboringCells.Add(cell);
                    }
                }

                if (neighboringCells.Count == 0)
                    continue;

                candidates.Add(character);
                availableCells.Add(neighboringCells);
            }

            if (candidates.Count == 0)
            {
                Debug.LogWarning("[ArabellaWeb] No available neighboring grid for GR_spider_web.");
                continue;
            }

            int closestDistance = int.MaxValue;
            List<int> closestTargets = new();
            for (int index = 0; index < candidates.Count; index++)
            {
                Vector2Int delta = grid.IndexToCoord(candidates[index].CurrentGridIndex) - bossCoord;
                int distance = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
                if (distance < closestDistance)
                {
                    closestTargets.Clear();
                    closestDistance = distance;
                }
                if (distance == closestDistance)
                    closestTargets.Add(index);
            }
            closestTargets.Sort((left, right) =>
                candidates[left].CurrentGridIndex.CompareTo(candidates[right].CurrentGridIndex));
            int targetIndex = closestTargets[BattleRandom.Range(0, closestTargets.Count)];
            List<int> targetCells = availableCells[targetIndex];
            int chosen = targetCells[BattleRandom.Range(0, targetCells.Count)];

            BattleCameraController cameraController = BattleCameraController.Instance;
            if (cameraController != null)
                yield return cameraController.WaitForCurrentMotionComplete();

            if (!CanCreateArabellaWeb(monster))
                continue;

            if (gridEffects.HasEffect(chosen) ||
                BattleOccupancyService.IsOccupiedByMonster(chosen) ||
                BattleOccupancyService.TryGetCharacterAtGrid(chosen, out _))
                continue;

            if (!gridEffects.TryPlaceEffect(chosen, ArabellaWebGridEffectId))
            {
                Debug.LogWarning($"[ArabellaWeb] Failed to place {ArabellaWebGridEffectId} at grid {chosen}. Check GridEffectDatabase / GridEffectPrefabDatabase and existing grid effects.");
                continue;
            }

            BattleUnitAnimator animator = monster.GetComponent<BattleUnitAnimator>();
            BattleEffectInfoFeed.LogMonsterTrait(monster.RuntimeData, ArabellaWebTraitId, gridEffect: ArabellaWebGridEffectId);
            bool playedAnimation = animator != null &&
                animator.TryPlayMonsterSkillAnimationOnly(ArabellaAI.SpawnEggSkillId);

            if (BattleOccupancyService.TryGetCharacterAtGrid(chosen, out BattleCharacter affected))
                gridEffects.ApplyToPlayer(chosen, affected);

            if (playedAnimation)
            {
                yield return new WaitForSeconds(ArabellaWebPresentationDelay);
                if (CanCreateArabellaWeb(monster) && animator != null)
                    animator.PlayIdle();
            }
        }
    }

    private const float NocturnPortalPresentationDelay = 0.65f;

    private static IEnumerator PlayNocturnPortalPresentationsRoutine(MonsterUnit[] monsters)
    {
        BattleMonsterTurnPlanner planner = Object.FindFirstObjectByType<BattleMonsterTurnPlanner>(
            FindObjectsInactive.Include);
        if (planner == null || monsters == null)
            yield break;

        foreach (MonsterUnit monster in monsters)
        {
            if (monster == null || monster.RuntimeData == null || monster.RuntimeData.IsDead)
                continue;

            string runtimeId = monster.RuntimeData.RuntimeId;
            if (!planner.ApplyNocturnPortalPresentationFacing(monster))
                continue;
            BattleEffectInfoFeed.LogMonsterTrait(monster.RuntimeData, "E_Ambush");

            BattleUnitAnimator animator = monster.GetComponent<BattleUnitAnimator>();
            if (animator != null)
            {
                int actionIndex = monster.RuntimeData.GetPresentationActionIndexForSkill(
                    NocturnAI.PullSkillId);
                if (actionIndex > 0)
                {
                    animator.PlayMonsterActionAnimationOnly(actionIndex);
                    // 행동 애니메이션이 시작되는 즉시 예약된 목적지에 포털을 표시합니다.
                    planner.ShowNocturnPortalIndicatorsForRuntime(runtimeId);
                    yield return new WaitForSeconds(NocturnPortalPresentationDelay);
                    if (monster != null && monster.RuntimeData != null && !monster.RuntimeData.IsDead)
                    {
                        animator.PlayIdle();
                    }
                    continue;
                }
            }

            // 애니메이션 컴포넌트가 없어도 예약된 포털은 표시합니다.
            if (monster != null && monster.RuntimeData != null && !monster.RuntimeData.IsDead)
            {
                planner.ShowNocturnPortalIndicatorsForRuntime(runtimeId);
            }
        }
    }

    private const string SplitEffectId = "E_Split";
    private const string SpiderWebEffectId = "E_Spider_Web";
    private const string ExplodeEffectId = "E_Explode";

    private readonly BattleDamageService damageService;
    private readonly BattleDeathService deathService;

    public BattleStatusEffectService(
        BattleDamageService damageService,
        BattleDeathService deathService)
    {
        this.damageService = damageService;
        this.deathService = deathService;
    }

    public static bool TryConsumeOnTrigger(
        List<StatusEffectRuntimeData> statuses,
        string effectId,
        System.Func<string, EffectMasterData> effectResolver = null,
        Transform target = null)
    {
        if (statuses == null || string.IsNullOrWhiteSpace(effectId))
            return false;

        effectResolver ??= ResolveEffect;
        EffectMasterData effect = effectResolver(effectId);
        if (effect == null || effect.DecreaseRule != EffectValueDecreaseRule.DecreaseOnTrigger)
            return false;

        for (int i = statuses.Count - 1; i >= 0; i--)
        {
            StatusEffectRuntimeData status = statuses[i];
            if (status == null || !string.Equals(status.EffectId, effectId, System.StringComparison.Ordinal))
                continue;

            if (status.Stack > 0)
                BattleDamageTextPopupUI.ShowStatusChange(target, effectId, -1);
            status.Stack = Mathf.Max(0, status.Stack - 1);
            if (status.Stack <= 0)
                statuses.RemoveAt(i);
            return true;
        }

        return false;
    }

    public static bool TryBlockGridMovement(
        List<StatusEffectRuntimeData> statuses,
        System.Func<string, EffectMasterData> effectResolver = null,
        Transform target = null)
    {
        if (statuses == null)
            return false;

        bool hasBondage = false;
        for (int i = 0; i < statuses.Count; i++)
        {
            StatusEffectRuntimeData status = statuses[i];
            if (status != null && status.EffectId == "E_Bondage" && status.Stack > 0)
            {
                hasBondage = true;
                break;
            }
        }

        if (!hasBondage)
            return false;

        TryConsumeOnTrigger(statuses, "E_Bondage", effectResolver, target);
        return true;
    }

    private static EffectMasterData ResolveEffect(string effectId)
    {
        return DataManager.Instance?.EffectDatabase?.Get(effectId);
    }

    /// <summary>
    /// ���Ͱ� ���� ���� Ÿ���� ���� �� �п� ��ġ�� 1 ���ҽ�ŵ�ϴ�.
    /// ��ġ�� 0�� �Ǿ��� �� ��� �ִٸ� true�� ��ȯ�մϴ�.
    /// </summary>
    public bool ApplySplitHitAndCheckTrigger(MonsterUnit monster)
    {
        if (monster == null || monster.RuntimeData == null)
            return false;

        List<StatusEffectRuntimeData> statuses = monster.RuntimeData.StatusEffects;

        if (statuses == null)
            return false;

        for (int i = statuses.Count - 1; i >= 0; i--)
        {
            StatusEffectRuntimeData status = statuses[i];

            if (status == null || status.EffectId != SplitEffectId)
                continue;

            if (status.Stack > 0)
                BattleDamageTextPopupUI.ShowStatusChange(monster.transform, SplitEffectId, -1);
            status.Stack = Mathf.Max(0, status.Stack - 1);

            if (status.Stack > 0)
            {
                monster.ShowAndRefreshHUD();
                return false;
            }

            statuses.RemoveAt(i);
            monster.ShowAndRefreshHUD();
            return !monster.RuntimeData.IsDead;
        }

        return false;
    }

    public bool TryApplyPlayerSelfEffect(PlayerReservedCommand command, BattleCharacter caster)
    {
        if (command == null || command.SkillData == null || caster == null || caster.RuntimeData == null)
            return false;

        if (caster.RuntimeData.IsDead)
            return false;

        if (string.IsNullOrWhiteSpace(command.SkillData.EffectIds))
            return false;

        string[] effectIds = command.SkillData.EffectIds.Split(';');
        string[] values = !string.IsNullOrWhiteSpace(command.SkillData.ValueRate)
            ? command.SkillData.ValueRate.Split(';')
            : null;

        string[] counts = !string.IsNullOrWhiteSpace(command.SkillData.CountRate)
            ? command.SkillData.CountRate.Split(';')
            : null;

        bool applied = false;

        for (int i = 0; i < effectIds.Length; i++)
        {
            string effectId = effectIds[i].Trim();

            int value = values != null && i < values.Length
                ? damageService.ParseFirstInt(values[i])
                : damageService.ParseFirstInt(command.SkillData.ValueRate);

            int count = counts != null && i < counts.Length
                ? damageService.ParseFirstInt(counts[i])
                : damageService.ParseFirstInt(command.SkillData.CountRate);

            if (effectId == "E_Armor")
            {
                int gainedArmor = BattleEffectUtility.GetRepeatedValue(value, count);
                gainedArmor = BattleGainRules.AddShield(caster.RuntimeData, gainedArmor);
                BattleDamageTextPopupUI.ShowArmorGain(caster.transform, gainedArmor);
                applied = true;
            }
            else if (effectId == "E_Boost")
            {
                AddOrStackStatusEffect(
                    caster.RuntimeData.StatusEffects,
                    "E_Boost",
                    value,
                    count
                );
                BattleDamageTextPopupUI.ShowStatusChange(caster.transform, effectId,
                    BattleEffectUtility.GetRepeatedValue(value, count));

                applied = true;
            }
        }

        return applied;
    }

    public void AddOrStackStatusEffect(
        List<StatusEffectRuntimeData> statusEffects,
        string effectId,
        int stack,
        int count)
    {
        if (statusEffects == null)
            return;

        int appliedStack = BattleEffectUtility.GetRepeatedValue(stack, count);

        if (appliedStack <= 0)
            return;

        for (int i = 0; i < statusEffects.Count; i++)
        {
            if (statusEffects[i] == null)
                continue;

            if (statusEffects[i].EffectId != effectId)
                continue;

            statusEffects[i].Stack += appliedStack;
            statusEffects[i].TurnCount = Mathf.Max(statusEffects[i].TurnCount, 1);
            return;
        }

        statusEffects.Add(new StatusEffectRuntimeData
        {
            EffectId = effectId,
            Stack = appliedStack,
            TurnCount = 1
        });
    }

    public void ApplyBleedDamageToPlayerOnMove(BattleCharacter character) => BattleEffectUtility.ApplyMovementBleed(character);

    public void ApplyBleedDamageToMonsterOnMove(MonsterUnit monster)
    {
        if (monster?.RuntimeData == null || monster.RuntimeData.IsDead) return;
        BattleEffectUtility.ApplyMovementBleed(monster);
        if (monster.RuntimeData.IsDead) deathService.HandleMonsterDead(monster);
    }

    public static int ConsumeBleedMoveStep(List<StatusEffectRuntimeData> statusEffects)
    {
        if (statusEffects == null)
            return 0;

        for (int i = 0; i < statusEffects.Count; i++)
        {
            StatusEffectRuntimeData status = statusEffects[i];
            if (status == null || status.EffectId != "E_Bleed" || status.Stack <= 0)
                continue;

            int damage = status.Stack;
            status.RemoveStack(1);
            if (status.Stack <= 0)
                statusEffects.RemoveAt(i);
            return damage;
        }

        return 0;
    }

    public bool ApplyTurnEndEffects()
    {

        bool playedPresentation = false;

        playedPresentation |= ApplyTurnEndEffectsToPlayers();
        playedPresentation |= ApplyTurnEndEffectsToMonsters();

        return playedPresentation;
    }

    private bool ApplyTurnEndEffectsToPlayers()
    {
        bool playedPresentation = false;

        BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter character = characters[i];

            if (character == null || character.RuntimeData == null || character.RuntimeData.IsDead)
                continue;

            playedPresentation |= ApplyPlayerTurnEndStatusEffects(character);
        }

        return playedPresentation;
    }

    private bool ApplyTurnEndEffectsToMonsters()
    {
        bool playedPresentation = false;

        MonsterUnit[] monsters = Object.FindObjectsByType<MonsterUnit>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < monsters.Length; i++)
        {
            MonsterUnit monster = monsters[i];

            if (monster == null || monster.RuntimeData == null)
                continue;

            playedPresentation |= ApplyMonsterTurnEndStatusEffects(monster);
        }

        return playedPresentation;
    }

    private bool ApplyPlayerTurnEndStatusEffects(BattleCharacter character)
    {
        if (character == null || character.RuntimeData == null || character.RuntimeData.IsDead)
            return false;

        List<StatusEffectRuntimeData> statuses = character.RuntimeData.StatusEffects;

        if (statuses == null)
            return false;

        bool playedPresentation = false;

        for (int i = statuses.Count - 1; i >= 0; i--)
        {
            StatusEffectRuntimeData status = statuses[i];

            if (status == null)
                continue;

            if (status.EffectId == "E_Poison")
            {
                BattleEffectUtility.PoisonDamagePlayer(character, status.Stack);
                playedPresentation = true;

                if (character.RuntimeData.IsDead)
                    return playedPresentation;
            }

            if (status.EffectId == "E_Heal")
            {
                BattleEffectUtility.HealPlayer(character, Mathf.Max(0, status.Stack), BattleEquipmentEffectService.FindRelicOwner(status.SourceCharacterId));
                playedPresentation = true;
            }

            if (status.EffectId == "E_Focus")
            {
                CharacterMasterData masterData = DataManager.Instance?.CharacterDatabase?.Get(character.RuntimeData.CharacterId);
                int maxResource = masterData != null ? Mathf.Max(0, masterData.MaxResource) : int.MaxValue;
                int requestedAmount = Mathf.Max(0, status.Stack);
                bool isKarma = UniqueResourceRuntimeUtility.IsKarma(character.RuntimeData);
                int previousResource = KarmaFixedPoint.GetDisplayFloor(character.RuntimeData, isKarma);
                int finalAmount = BattleEquipmentEffectService.ModifyUniqueResourceGain(
                    character.RuntimeData, requestedAmount);

                BattleEquipmentEffectService.ApplyUniqueResourceGainSideEffects(
                    character.RuntimeData,
                    finalAmount,
                    previousResource,
                    maxResource);

                int gainedResource = KarmaFixedPoint.AddDisplayUnits(character.RuntimeData, finalAmount, maxResource, isKarma);
                if (isKarma)
                    BattleDamageTextPopupUI.ShowUniqueResource(character.transform, null,
                        gainedResource / (float)KarmaFixedPoint.UnitsPerDisplayValue);
            }

            if (status.EffectId == "E_Charge")
            {
                int previousMana = character.RuntimeData.CurrentCost;
                character.RuntimeData.CurrentCost = Mathf.Min(
                    character.RuntimeData.MaxCost,
                    previousMana + Mathf.Max(0, status.Stack)
                );
                BattleDamageTextPopupUI.ShowCostRecovery(character.transform, character.RuntimeData.CurrentCost - previousMana);
            }

            ApplyEndTurnRule(statuses, i, status);
        }

        return playedPresentation;
    }

    private bool ApplyMonsterTurnEndStatusEffects(MonsterUnit monster)
    {
        List<StatusEffectRuntimeData> statuses = monster.RuntimeData.StatusEffects;

        if (statuses == null)
            return false;

        bool playedPresentation = false;

        for (int i = statuses.Count - 1; i >= 0; i--)
        {
            StatusEffectRuntimeData status = statuses[i];

            if (status == null)
                continue;

            if (status.EffectId == "E_Poison")
            {
                BattleEffectUtility.PoisonDamageMonster(monster, status.Stack);
                if (monster.RuntimeData.IsDead)
                    BattleEffectUtility.HandleRelicKill(BattleEquipmentEffectService.FindRelicOwner(status.SourceCharacterId), monster);
                playedPresentation = true;

                if (monster.RuntimeData.IsDead)
                {
                    deathService.HandleMonsterDead(monster);
                    continue;
                }
            }

            if (status.EffectId == "E_Heal")
            {
                BattleEffectUtility.HealMonster(monster, Mathf.Max(0, status.Stack));
                playedPresentation = true;
            }

            if (status.EffectId == ExplodeEffectId)
            {
                status.Stack = Mathf.Max(0, status.Stack - 1);
                playedPresentation = true;

                if (status.Stack <= 0)
                {
                    statuses.RemoveAt(i);

                    if (!monster.RuntimeData.IsDead)
                    {
                        monster.RuntimeData.IsExplodeReady = true;
                        BattleEffectInfoFeed.LogMonsterTrait(monster.RuntimeData, ExplodeEffectId);
                    }
                }

                monster.ShowAndRefreshHUD();
                continue;
            }

            ApplyEndTurnRule(statuses, i, status);
        }

        return playedPresentation;
    }

    private void ApplyEndTurnRule(
        List<StatusEffectRuntimeData> statuses,
        int index,
        StatusEffectRuntimeData status)
    {
        if (statuses == null || status == null)
            return;

        if (status.EffectId == SpiderWebEffectId)
        {
            status.TurnCount = Mathf.Max(0, status.TurnCount - 1);

            if (status.TurnCount <= 0)
                statuses.RemoveAt(index);

            return;
        }

        EffectMasterData effectData = null;

        if (DataManager.Instance != null &&
            DataManager.Instance.EffectDatabase != null)
        {
            DataManager.Instance.EffectDatabase.TryGet(
                status.EffectId,
                out effectData
            );
        }

        if (effectData == null)
            return;

        switch (effectData.EndTurn)
        {
            case EndTurn.None:
                break;

            case EndTurn.Remove:
                statuses.RemoveAt(index);
                break;

            case EndTurn.Decrease:
                status.Stack--;

                if (status.Stack <= 0)
                    statuses.RemoveAt(index);

                break;

            case EndTurn.Maintain:
            case EndTurn.DecreaseOnTrigger:
                break;
        }
    }
}
