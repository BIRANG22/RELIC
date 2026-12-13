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

    // This is a free, non-timeline action. Keep the former skill's action
    // presentation (including its configured VFX) before granting armor.
    public static IEnumerator PlayMonsterTurnStartTraitsRoutine()
    {
        MonsterUnit[] monsters = Object.FindObjectsByType<MonsterUnit>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        foreach (MonsterUnit monster in monsters)
        {
            if (monster == null || monster.RuntimeData == null || monster.RuntimeData.IsDead)
                continue;

            List<StatusEffectRuntimeData> statuses = monster.RuntimeData.StatusEffects;
            if (statuses == null)
                continue;

            bool hasFortress = false;
            foreach (StatusEffectRuntimeData status in statuses)
            {
                if (status != null && status.IsMonsterInnateTrait &&
                    string.Equals(status.EffectId, FortressEffectId, System.StringComparison.Ordinal))
                {
                    hasFortress = true;
                    break;
                }
            }

            if (!hasFortress)
                continue;

            BattleUnitAnimator animator = monster.GetComponent<BattleUnitAnimator>();
            if (animator != null)
            {
                // The fortress trait is not a MonsterSkill row. Play the legacy
                // Rook action presentation directly without booking a timeline slot.
                animator.PlayMonsterActionPresentation(FortressPresentationIndex);
                yield return new WaitForSeconds(FortressPresentationDelay);
                // Free action presentations do not pass through the timeline's
                // normal animation-completion path, so restore the idle state.
                if (monster != null && monster.RuntimeData != null && !monster.RuntimeData.IsDead)
                    animator.PlayIdle();
            }

            if (monster == null || monster.RuntimeData == null || monster.RuntimeData.IsDead)
                continue;

            monster.RuntimeData.AddTemporaryShield(FortressShieldPerTurn);
            BattleDamageTextPopupUI.ShowArmorGain(monster.transform, FortressShieldPerTurn);
            monster.ShowAndRefreshHUD();
        }

        yield return PlayArabellaWebCreationRoutine(monsters);
        yield return PlayNocturnPortalPresentationsRoutine(monsters);

    }

    public static void ApplyLycanTurnStartTrace(IEnumerable<MonsterUnit> monsters)
    {
        foreach (MonsterUnit monster in monsters)
            ApplyLycanTrace(monster);
    }

    private static void ApplyLycanTrace(MonsterUnit monster)
    {
        if (monster?.RuntimeData == null || monster.RuntimeData.IsDead || monster.MainGridIndex < 0 ||
            !monster.RuntimeData.StatusEffects.Exists(status => status != null && status.EffectId == "E_Trace"))
            return;

        GridManager grid = Object.FindFirstObjectByType<GridManager>(FindObjectsInactive.Include);
        if (grid == null)
            return;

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
            return;

        var effects = Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);
        Vector2Int target = grid.IndexToCoord(closest.CurrentGridIndex);
        int landing = -1;
        int landingDistance = int.MaxValue;
        for (int x = -1; x <= 1; x++)
        for (int y = -1; y <= 1; y++)
        {
            Vector2Int cell = target + new Vector2Int(x, y);
            if ((x == 0 && y == 0) || !grid.IsValidCoord(cell))
                continue;
            int index = grid.CoordToIndex(cell);
            if (BattleOccupancyService.IsOccupiedByAnyUnit(index, null, monster) ||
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
            return;
        monster.MoveOccupiedCells(grid.IndexToCoord(landing) - origin, grid);
        monster.transform.position = grid.GetWorldPositionByIndex(landing);
    }

    private const string ArabellaWebTraitId = "E_WebCreation";
    private const string ArabellaWebGridEffectId = "GR_spider_web";
    private const float ArabellaWebPresentationDelay = 0.65f;
    private const int ArabellaWebActionIndex = 4;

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
            if (monster == null || monster.RuntimeData == null || monster.RuntimeData.IsDead)
                continue;

            string id = monster.RuntimeData.MonsterId;
            if (id != ArabellaPhaseTransition.PhaseOneMonsterId &&
                id != ArabellaPhaseTransition.PhaseTwoMonsterId)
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

            BattleUnitAnimator animator = monster.GetComponent<BattleUnitAnimator>();
            if (animator != null)
            {
                animator.PlayMonsterActionPresentation(ArabellaWebActionIndex);
                yield return new WaitForSeconds(ArabellaWebPresentationDelay);
                if (monster != null && monster.RuntimeData != null && !monster.RuntimeData.IsDead)
                    animator.PlayIdle();
            }

            // Idle 애니메이터가 스프라이트를 갱신할 프레임을 지난 뒤 방향을 적용합니다.
            yield return null;

            if (monster == null || monster.RuntimeData == null || monster.RuntimeData.IsDead)
                continue;

            // 애니메이션 중 위치가 바뀌어도 선정한 접근 경로의 인접 칸에 배치합니다.
            if (gridEffects.HasEffect(chosen) ||
                BattleOccupancyService.IsOccupiedByMonster(chosen) ||
                BattleOccupancyService.TryGetCharacterAtGrid(chosen, out _))
                continue;

            if (!gridEffects.TryPlaceEffect(chosen, ArabellaWebGridEffectId))
            {
                Debug.LogWarning($"[ArabellaWeb] Failed to place {ArabellaWebGridEffectId} at grid {chosen}. Check GridEffectDatabase / GridEffectPrefabDatabase and existing grid effects.");
                continue;
            }

            if (BattleOccupancyService.TryGetCharacterAtGrid(chosen, out BattleCharacter affected))
                gridEffects.ApplyToPlayer(chosen, affected);

        }
    }

    private const string NocturnPortalPresentationSkillId = "S_Monster_28";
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
            if (!planner.HasNocturnPortalReservation(runtimeId))
                continue;

            BattleDirection directionBeforePresentation = monster.RuntimeData.Direction;

            // 포털 설치 연출 중에는 이동할 포털을 바라봅니다.
            // 연출 후에는 일반 예약 방향을 미리 적용하지 않고 연출 전 방향으로 복원합니다.
            planner.ApplyNocturnPortalPresentationFacing(monster);
            BattleDirection presentationDirection = monster.RuntimeData.Direction;

            BattleUnitAnimator animator = monster.GetComponent<BattleUnitAnimator>();
            if (animator != null)
            {
                int actionIndex = monster.RuntimeData.GetPresentationActionIndexForSkill(
                    NocturnPortalPresentationSkillId);
                if (actionIndex > 0)
                {
                    animator.PlayMonsterActionAnimationOnly(actionIndex);
                    // 행동 애니메이션이 시작되는 즉시 예약된 목적지에 포털을 표시합니다.
                    planner.ShowNocturnPortalIndicatorsForRuntime(runtimeId);
                    yield return new WaitForSeconds(NocturnPortalPresentationDelay);
                    if (monster != null && monster.RuntimeData != null && !monster.RuntimeData.IsDead)
                    {
                        animator.PlayIdle();
                        planner.RestoreSpecialPresentationFacing(
                            monster,
                            directionBeforePresentation,
                            presentationDirection);
                    }
                    continue;
                }
            }

            // 애니메이션 컴포넌트가 없어도 예약된 포털은 표시합니다.
            if (monster != null && monster.RuntimeData != null && !monster.RuntimeData.IsDead)
            {
                planner.ShowNocturnPortalIndicatorsForRuntime(runtimeId);
                planner.RestoreSpecialPresentationFacing(
                    monster,
                    directionBeforePresentation,
                    presentationDirection);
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
                caster.RuntimeData.CurrentShield += gainedArmor;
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

    public void ApplyBleedDamageToPlayerOnMove(BattleCharacter character)
    {
        if (character == null || character.RuntimeData == null || character.RuntimeData.IsDead)
            return;

        int bleedStack = ConsumeBleedMoveStep(character.RuntimeData.StatusEffects);

        if (bleedStack <= 0)
            return;

        BattleDamageTextPopupUI.ShowStatusChange(character.transform, "E_Bleed", -1);
        BattleEffectUtility.StatusDamagePlayer(character, bleedStack);

        BattleUnitAnimator animator = character.GetComponent<BattleUnitAnimator>();

        if (animator != null && character.RuntimeData.CurrentHP <= 0)
            animator.PlayDead();
    }

    public void ApplyBleedDamageToMonsterOnMove(MonsterUnit monster)
    {
        if (monster == null || monster.RuntimeData == null)
            return;

        string sourceId = null;
        foreach (var status in monster.RuntimeData.StatusEffects)
            if (status != null && status.EffectId == "E_Bleed" && status.Stack > 0)
            { sourceId = status.SourceCharacterId; break; }
        int bleedStack = ConsumeBleedMoveStep(monster.RuntimeData.StatusEffects);

        if (bleedStack <= 0)
            return;

        BattleDamageTextPopupUI.ShowStatusChange(monster.transform, "E_Bleed", -1);
        BattleEffectUtility.StatusDamageMonster(monster, bleedStack);

        if (monster.RuntimeData.IsDead)
        {
            BattleEffectUtility.HandleRelicKill(BattleEquipmentEffectService.FindRelicOwner(sourceId), monster, true);
            deathService.HandleMonsterDead(monster);
        }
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
                        monster.RuntimeData.IsExplodeReady = true;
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
