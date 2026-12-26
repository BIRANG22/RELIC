using System.Collections.Generic;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using UnityEngine;

public class MonsterSkillEffectService
{
    private enum EffectExecutionMode
    {
        All,
        DamageHit,
        NonDamage
    }

    private readonly BattleEffectExecutor effectExecutor = new();
    private readonly BattleDamageService damageService;
    private readonly BattleDeathService deathService;
    private readonly BattleHUDService hudService;
    private readonly GridManager gridManager;

    public MonsterSkillEffectService(
        BattleDamageService damageService,
        BattleDeathService deathService,
        BattleHUDService hudService,
        GridManager gridManager)
    {
        this.damageService = damageService;
        this.deathService = deathService;
        this.hudService = hudService;
        this.gridManager = gridManager;
    }

    public void ApplyMonsterSkill(MonsterUnit caster, MonsterReservedCommand command)
    {
        ApplyMonsterSkillInternal(
            caster,
            command,
            EffectExecutionMode.All,
            -1,
            new BattleRearAttackActionSnapshot());
    }

    public bool HasDamageHitEffect(MonsterReservedCommand command)
    {
        if (command == null || command.SkillData == null)
            return false;

        if (string.IsNullOrWhiteSpace(command.SkillData.EffectIds))
            return false;

        string[] effectIds = command.SkillData.EffectIds.Split(';');

        for (int i = 0; i < effectIds.Length; i++)
        {
            if (IsDamageHitEffect(effectIds[i].Trim()))
                return true;
        }

        return false;
    }

    public int GetDamageHitCount(MonsterReservedCommand command)
    {
        if (command == null || command.SkillData == null)
            return 1;

        if (string.IsNullOrWhiteSpace(command.SkillData.EffectIds))
            return 1;

        string[] effectIds = command.SkillData.EffectIds.Split(';');
        int hitCount = 1;

        for (int i = 0; i < effectIds.Length; i++)
        {
            string effectId = effectIds[i].Trim();

            if (!IsDamageHitEffect(effectId))
                continue;

            hitCount = Mathf.Max(
                hitCount,
                Mathf.Max(1, ParseIndexedValue(command.SkillData.CountRate, i))
            );
        }

        return hitCount;
    }

    public void ApplyMonsterSkillDamageHit(
        MonsterUnit caster,
        MonsterReservedCommand command,
        int hitIndex,
        BattleRearAttackActionSnapshot rearAttackSnapshot)
    {
        ApplyMonsterSkillInternal(
            caster,
            command,
            EffectExecutionMode.DamageHit,
            hitIndex,
            rearAttackSnapshot);
    }

    public void ApplyMonsterSkillNonDamageEffects(
        MonsterUnit caster,
        MonsterReservedCommand command)
    {
        ApplyMonsterSkillInternal(caster, command, EffectExecutionMode.NonDamage, -1, null);
    }

    private void ApplyMonsterSkillInternal(
        MonsterUnit caster,
        MonsterReservedCommand command,
        EffectExecutionMode mode,
        int hitIndex,
        BattleRearAttackActionSnapshot rearAttackSnapshot)
    {
        if (caster == null || command == null || command.SkillData == null)
            return;

        if (command.SkillData.Target == TargetType.PlayerParty)
            ApplyToPlayers(caster, command, mode, hitIndex, rearAttackSnapshot);
        else if (command.SkillData.Target == TargetType.EnemyParty)
            ApplyToMonsters(caster, command, mode, hitIndex);
        else if (command.SkillData.Target == TargetType.Self)
            ApplyToSelf(caster, command, mode, hitIndex);

        hudService.RefreshHUDs();
    }

    private void ApplyToPlayers(
        MonsterUnit caster,
        MonsterReservedCommand command,
        EffectExecutionMode mode,
        int hitIndex,
        BattleRearAttackActionSnapshot rearAttackSnapshot)
    {
        BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter target = characters[i];

            if (target == null || target.RuntimeData == null)
                continue;

            if (target.RuntimeData.IsDead)
                continue;

            if (!command.TargetGridIndices.Contains(target.CurrentGridIndex))
                continue;

            ExecuteEffects(
                caster,
                target,
                null,
                command,
                mode,
                hitIndex,
                rearAttackSnapshot);
        }

        if (mode == EffectExecutionMode.NonDamage || !HasDamageHitEffect(command))
            return;

        BattleGridEffectController controller =
            Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);
        if (controller != null)
            ApplyObstacleDamage(command, mode, hitIndex, controller, GetHitGrids(command, controller));
    }

    private static IReadOnlyList<int> GetHitGrids(
        MonsterReservedCommand command, BattleGridEffectController controller)
    {
        // 전체 공격의 유닛 목록에는 Object 타입 장애물 칸이 빠져 있다.
        if (command.SkillData.RangeId == "Range_All")
            return controller.GetTargetGridIndices(includeAllDamageable: true);

        return command.RangeGridIndices != null && command.RangeGridIndices.Count > 0
            ? command.RangeGridIndices
            : command.TargetGridIndices;
    }

    private static bool CanHitObstacle(
        MonsterReservedCommand command, BattleGridEffectController controller, int index)
    {
        return controller.HasDamageableEffect(index) &&
               controller.CanMonsterDamageEffect(index, command.RuntimeId);
    }

    public bool HasObstacleTarget(MonsterReservedCommand command, BattleGridEffectController controller)
    {
        if (controller == null || !HasDamageHitEffect(command))
            return false;

        IReadOnlyList<int> grids = GetHitGrids(command, controller);
        if (grids != null)
        {
            for (int i = 0; i < grids.Count; i++)
                if (CanHitObstacle(command, controller, grids[i]))
                    return true;
        }
        return false;
    }

    public void ApplyDashObstacleDamage(
        MonsterReservedCommand command, int gridIndex, BattleGridEffectController controller)
    {
        if (controller != null && HasDamageHitEffect(command))
            ApplyObstacleDamage(command, EffectExecutionMode.All, -1, controller, new[] { gridIndex });
    }

    private void ApplyObstacleDamage(
        MonsterReservedCommand command, EffectExecutionMode mode, int hitIndex,
        BattleGridEffectController controller, IReadOnlyList<int> hitGrids)
    {
        if (hitGrids == null || hitGrids.Count == 0)
            return;

        string[] effectIds = command.SkillData.EffectIds.Split(';');

        for (int effectIndex = 0; effectIndex < effectIds.Length; effectIndex++)
        {
            string effectId = effectIds[effectIndex].Trim();

            if (!IsDamageHitEffect(effectId))
                continue;

            int hitCount = Mathf.Max(1, ParseIndexedValue(command.SkillData.CountRate, effectIndex));

            if (mode == EffectExecutionMode.DamageHit && hitIndex >= hitCount)
                continue;

            int repetitions = mode == EffectExecutionMode.All ? hitCount : 1;

            for (int hit = 0; hit < repetitions; hit++)
            {
                int damage = ResolveEffectValue(command, effectId, effectIndex) +
                    BattleDamageModifierUtility.GetWildDamageBonus(command.UserRuntime);

                if (damage <= 0)
                    continue;

                HashSet<int> damagedGrids = new HashSet<int>();
                for (int targetIndex = 0; targetIndex < hitGrids.Count; targetIndex++)
                {
                    int gridIndex = hitGrids[targetIndex];
                    if (!damagedGrids.Add(gridIndex) ||
                        !CanHitObstacle(command, controller, gridIndex))
                        continue;

                    controller.TryDamageEffect(gridIndex, damage, out _);
                }
            }
        }
    }

    private void ApplyToMonsters(
        MonsterUnit caster,
        MonsterReservedCommand command,
        EffectExecutionMode mode,
        int hitIndex)
    {
        MonsterUnit[] monsters = Object.FindObjectsByType<MonsterUnit>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < monsters.Length; i++)
        {
            MonsterUnit target = monsters[i];

            if (target == null || target.RuntimeData == null)
                continue;

            bool inTargetRange = false;

            for (int j = 0; j < target.OccupiedGridIndices.Count; j++)
            {
                if (command.TargetGridIndices.Contains(target.OccupiedGridIndices[j]))
                {
                    inTargetRange = true;
                    break;
                }
            }

            if (!inTargetRange)
                continue;

            ExecuteEffects(caster, null, target, command, mode, hitIndex, null);
        }
    }

    private void ApplyToSelf(
        MonsterUnit caster,
        MonsterReservedCommand command,
        EffectExecutionMode mode,
        int hitIndex)
    {
        ExecuteEffects(caster, null, caster, command, mode, hitIndex, null);
    }

    private void ExecuteEffects(
    MonsterUnit caster,
    BattleCharacter playerTarget,
    MonsterUnit monsterTarget,
    MonsterReservedCommand command,
    EffectExecutionMode mode,
    int hitIndex,
    BattleRearAttackActionSnapshot rearAttackSnapshot)
    {
        if (caster == null || command == null || command.SkillData == null)
            return;

        if (playerTarget != null &&
            (playerTarget.RuntimeData == null || playerTarget.RuntimeData.IsDead))
        {
            return;
        }

        if (monsterTarget != null &&
            (monsterTarget.RuntimeData == null || monsterTarget.RuntimeData.IsDead))
        {
            return;
        }

        if (playerTarget == null && monsterTarget == null)
        {
            Debug.LogWarning(
                $"[MonsterSkillEffect] Target missing / " +
                $"Skill:{command.SkillData.SkillId}"
            );
            return;
        }

        if (string.IsNullOrWhiteSpace(command.SkillData.EffectIds))
            return;

        string[] effectIds = command.SkillData.EffectIds.Split(';');

        for (int i = 0; i < effectIds.Length; i++)
        {
            if (caster.RuntimeData == null || caster.RuntimeData.IsDead)
                break;

            if (playerTarget != null &&
                (playerTarget.RuntimeData == null || playerTarget.RuntimeData.IsDead))
            {
                break;
            }

            string effectId = effectIds[i].Trim();

            if (string.IsNullOrWhiteSpace(effectId) || effectId == "E_Move")
                continue;

            int count = ParseIndexedValue(command.SkillData.CountRate, i);
            bool isDamageHitEffect = IsDamageHitEffect(effectId);

            int value = ResolveEffectValue(command, effectId, i);

            if (mode == EffectExecutionMode.DamageHit && !isDamageHitEffect)
                continue;

            if (mode == EffectExecutionMode.NonDamage && isDamageHitEffect)
                continue;

            int hitCount = Mathf.Max(1, count);

            if (mode == EffectExecutionMode.DamageHit && hitIndex >= hitCount)
                continue;

            BattleUnitFacing facing = caster.GetComponent<BattleUnitFacing>();

            BattleDirection direction =
                facing != null && !facing.IsFacingRight
                    ? BattleDirection.Left
                    : BattleDirection.Right;

            BattleEffectContext context = new BattleEffectContext
            {
                MonsterCaster = caster,
                PlayerTarget = playerTarget,
                MonsterTarget = monsterTarget,
                MonsterSkillData = command.SkillData,
                MonsterCommand = command,

                Direction = direction,
                GridManager = gridManager,
                MonsterDefeated = defeated => deathService?.HandleMonsterDead(defeated),

                EffectId = effectId,
                Value = value,
                Count = mode == EffectExecutionMode.DamageHit ? 1 : count
            };

            if (playerTarget != null && rearAttackSnapshot != null)
            {
                bool liveRearAttack =
                    BattleDamageModifierUtility.IsAttackingPlayerFromBehind(caster, playerTarget);
                context.RearAttackQualifiedAtActionStart = rearAttackSnapshot.GetOrCapture(
                    playerTarget.RuntimeData.CharacterId,
                    liveRearAttack);
            }

            try
            {
                if (mode == EffectExecutionMode.All && isDamageHitEffect)
                {
                    for (int hit = 0; hit < hitCount; hit++)
                    {
                        if (caster.RuntimeData == null || caster.RuntimeData.IsDead)
                            break;

                        if (playerTarget != null &&
                            (playerTarget.RuntimeData == null || playerTarget.RuntimeData.IsDead))
                        {
                            break;
                        }

                        context.Value = ResolveEffectValue(command, effectId, i);
                        context.Count = 1;
                        effectExecutor.Execute(effectId, context);

                        if (caster.RuntimeData != null && caster.RuntimeData.IsDead)
                            deathService.HandleMonsterDead(caster);
                    }
                }
                else
                {
                    effectExecutor.Execute(effectId, context);
                    if (mode == EffectExecutionMode.DamageHit && playerTarget != null &&
                        value > 0 && rearAttackSnapshot != null)
                        rearAttackSnapshot.HasHit = true;
                    if (caster.RuntimeData != null && caster.RuntimeData.IsDead)
                        deathService.HandleMonsterDead(caster);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError(
                    $"[MonsterSkillEffect] Effect execution error / " +
                    $"Skill:{command.SkillData.SkillId} / Effect:{effectId}"
                );
                Debug.LogException(e);
            }

        }
    }

    private int ParseIndexedValue(string text, int index)
    {
        if (string.IsNullOrWhiteSpace(text))
            return 1;

        string[] split = text.Split(';');

        if (index >= 0 && index < split.Length)
            return damageService.ParseFirstInt(split[index]);

        return damageService.ParseFirstInt(text);
    }

    public static void ApplyLycanBiteTraits(MonsterUnit caster)
    {
        MonsterRuntimeData runtime = caster.RuntimeData;
        if (runtime == null || runtime.IsDead)
            return;
        StatusEffectRuntimeData wild = runtime.StatusEffects.Find(status =>
            status != null && status.EffectId == "E_Wild");
        if (wild == null)
            return;
        if (wild.Stack >= 3 && runtime.StatusEffects.Exists(status =>
                status != null && status.EffectId == "E_Frenzy"))
        {
            int before = runtime.CurrentHP;
            BattleEffectUtility.HealMonster(caster, 2);
            BattleEffectInfoFeed.LogMonsterTrait(runtime, "E_Frenzy", BattleLogDetail.Effect("E_Cure", runtime.CurrentHP - before));
        }
        wild.Stack++;
        BattleEffectInfoFeed.LogMonsterTrait(runtime, wild.EffectId, $"<color=#FFC978>+1</color>");
        BattleDamageTextPopupUI.ShowStatusChange(caster.transform, wild.EffectId, 1);
        caster.RefreshHUD();
    }

    private int ResolveEffectValue(MonsterReservedCommand command, string effectId, int index)
    {
        if (IsDamageHitEffect(effectId))
        {
            if (damageService != null)
                return damageService.GetMonsterDamage(command);

            int reservedDamage = command != null
                ? command.EnsureReservedDamage()
                : 0;

            if (reservedDamage > 0)
                return reservedDamage;

            if (BattleDamageService.TryGetMonsterDamageRange(
                    command?.SkillData,
                    out int minDamage,
                    out int maxDamage))
            {
                return BattleRandom.Range(minDamage, maxDamage + 1);
            }

            return 1;
        }

        return ParseIndexedValue(command.SkillData.ValueRate, index);
    }

    private bool IsDamageHitEffect(string effectId)
    {
        return BattleDamageService.IsMonsterDamageHitEffect(effectId);
    }
}
