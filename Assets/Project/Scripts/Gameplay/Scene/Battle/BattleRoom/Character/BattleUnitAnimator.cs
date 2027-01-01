using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using UnityEngine;
using UnityEngine.VFX;

public enum VfxFlipType
{
    RotationY180,
    ParticleRendererFlipY,
    None,
    RotationY180AndViewFlipX
}


[System.Serializable]
public class BattleProjectileVfxRenderRoutingOverride
{
    [Tooltip("렌더 라우팅을 적용할 Projectile/Impact 프리팹입니다.")]
    public GameObject projectilePrefab;

    [Tooltip("일반 VFX와 동일한 Render Routing 설정입니다. Prefab/Flip 값은 사용하지 않고 렌더 관련 값만 복사합니다.")]
    public BattleVfxEntry renderRouting = new();
}


public enum IdleVfxSpriteRootOrder
{
    BelowSpriteRoot = -1,
    AboveSpriteRoot = 1
}

public readonly struct PersistentIdleVfxFrameState
{
    public readonly string MonsterId;
    public readonly bool FacingRight;
    public readonly int SuspendCount;
    public readonly bool IsDead;

    public PersistentIdleVfxFrameState(string monsterId, bool facingRight, int suspendCount, bool isDead)
    {
        MonsterId = monsterId ?? string.Empty;
        FacingRight = facingRight;
        SuspendCount = suspendCount;
        IsDead = isDead;
    }

    public bool RequiresRefresh(PersistentIdleVfxFrameState current)
    {
        return !string.Equals(MonsterId, current.MonsterId, System.StringComparison.Ordinal) ||
               FacingRight != current.FacingRight ||
               SuspendCount != current.SuspendCount ||
               IsDead != current.IsDead;
    }
}

public class BattleUnitAnimator : MonoBehaviour
{
    private const string DefaultVfxSortingReferenceName = "SpriteRoot";

    [Header("References")]
    [SerializeField] private Animator animator;

    [Header("State Names")]
    [SerializeField] private string idleStateName = "Idle";
    [SerializeField] private string moveStateName = "Move";
    [SerializeField] private string walkStateName = "walk";
    [SerializeField] private string guardStateName = "Guard";
    [SerializeField] private string hitStateName = "Hit";
    [SerializeField] private string healStateName = "";
    [SerializeField] private string deadStateName = "Dead";
    [SerializeField]
    private string arabellaPhaseOneDefeatedStateName =
        BossPhaseTransition.PhaseOneDefeatedAnimationState;

    [Header("Hit Flash")]
    [Tooltip("Hit/Guard 상태에서 Hit Flash 값을 적용할 SpriteRenderer입니다. 비어 있으면 자식 SpriteRenderer를 자동으로 찾습니다.")]
    [SerializeField] private SpriteRenderer[] hitFlashRenderers;

    [Tooltip("Sprite-Lit-HitFlash 셰이더의 프로퍼티 이름입니다.")]
    [SerializeField] private string hitFlashPropertyName = "_HitFlash";

    [Tooltip("Hit이 실행될 때 순간적으로 적용할 Hit Flash 값입니다.")]
    [Range(0f, 1f)]
    [SerializeField] private float hitStateFlashValue = 1f;

    [Tooltip("Hit Flash를 유지하는 시간입니다.")]
    [Min(0f)]
    [SerializeField] private float hitFlashDuration = 0.08f;

    [Tooltip("Guard가 실행될 때 순간적으로 적용할 Hit Flash 값입니다.")]
    [Range(0f, 1f)]
    [SerializeField] private float guardStateFlashValue = 1f;

    [Tooltip("Guard Flash를 유지하는 시간입니다.")]
    [Min(0f)]
    [SerializeField] private float guardFlashDuration = 0.08f;

    [Tooltip("플래시가 끝난 뒤 되돌아갈 기본 값입니다.")]
    [Range(0f, 1f)]
    [SerializeField] private float defaultHitFlashValue = 0f;

    [SerializeField] private bool autoFindHitFlashRenderers = true;

    [Header("Persistent Idle VFX")]
    [Tooltip("Displayed continuously in phase 1, including during attacks and movement. The prefab should loop its particles/VFX.")]
    [SerializeField] private BattleVfxEntry idleVfx;
    [Tooltip("Displayed continuously in phase 2 instead of Idle VFX. Empty uses the normal Idle VFX.")]
    [SerializeField] private BattleVfxEntry phaseTwoIdleVfx;
    [SerializeField] private Transform phaseTwoIdleVfxAnchor;
    [Tooltip("Optional child of the phase two idle effect. Left facing keeps the prefab position.")]
    [SerializeField] private string phaseTwoRightFacingChildPath;
    [SerializeField] private float phaseTwoRightFacingChildX;
    [Tooltip("Delay in seconds before the Phase Two Idle VFX first appears. Subsequent respawns are immediate.")]
    [Min(0f)]
    [SerializeField] private float phaseTwoIdleVfxFirstSpawnDelay = 0f;

    [Tooltip("Idle VFX render order relative to SpriteRoot (one lower or one higher).")]
    [SerializeField] private IdleVfxSpriteRootOrder idleVfxSpriteRootOrder = IdleVfxSpriteRootOrder.BelowSpriteRoot;
    [Tooltip("Phase Two Idle VFX render order relative to SpriteRoot (one lower or one higher).")]
    [SerializeField] private IdleVfxSpriteRootOrder phaseTwoIdleVfxSpriteRootOrder = IdleVfxSpriteRootOrder.BelowSpriteRoot;

    [Header("Move VFX")]
    [SerializeField] private BattleVfxEntry moveVfx;

    [Header("Guard VFX")]
    [SerializeField] private BattleVfxEntry guardVfx;

    [Header("Hit VFX")]
    [SerializeField] private BattleVfxEntry hitVfx;

    [Header("Heal VFX")]
    [SerializeField] private BattleVfxEntry healVfx;

    [Header("Death VFX")]
    [SerializeField] private BattleVfxEntry deathVfx;

    [Header("Phase Transition VFX")]
    [SerializeField] private BattleVfxEntry phaseTransitionVfx;

    [Header("Status VFX")]
    [Tooltip("Buff / Debuff 상태 VFX를 공용 DB에서 ID로 조회합니다.")]
    [SerializeField] private StatusVfxDatabase statusVfxDatabase;

    [Header("Player Skill Presentations")]
    [SerializeField] private BattleUnitPlayerSkillPresentations playerSkillPresentations = new();

    [Header("Skill Attack Overrides")]
    [SerializeField] private SkillAttackOverrideDatabase skillAttackOverrideDatabase;

    [Header("Skill VFX")]
    [SerializeField] private SkillVfxDatabase skillVfxDatabase;
    [SerializeField] private MonsterSkillAttackOverrideDatabase monsterSkillAttackOverrideDatabase;
    [SerializeField] private MonsterSkillVfxDatabase monsterSkillVfxDatabase;
    [SerializeField] private GridManager gridManager;

    [Header("Monster Action Presentations")]
    [SerializeField]
    private BattleUnitActionPresentation[] monsterActionPresentations =
        BattleUnitActionPresentation.CreateArray(10);

    [Header("VFX Spawn")]
    [SerializeField] private Transform vfxSpawnPoint;

    [Header("Projectile VFX Render Routing")]
    [Tooltip("Projectile/Impact 프리팹별 Render Routing Override입니다. 목록에 없는 프리팹은 기존 기본 렌더링 방식을 유지합니다.")]
    [SerializeField] private BattleProjectileVfxRenderRoutingOverride[] projectileVfxRenderRoutingOverrides;

    [Header("VFX Sorting")]
    [SerializeField] private string vfxSortingReferenceName = DefaultVfxSortingReferenceName;
    [SerializeField] private float vfxSortingReferenceYOffset = -0.1f;

    [Header("VFX Facing")]
    [SerializeField] private BattleUnitFacing unitFacing;
    [SerializeField] private bool autoFindFacing = true;
    [SerializeField] private bool flipVfxLocalPositionX = true;
    [SerializeField] private bool flipVfxScaleXWhenFlipTypeNone = true;

    [SerializeField] private float vfxLifeTime = 2f;

    [Header("Setting")]
    [SerializeField] private int animatorLayer = 0;
    [SerializeField] private float crossFadeDuration = 0f;
    [SerializeField] private float deadAnimationDuration = 0.6f;
    [SerializeField] private bool forceAnimatorUpdate = true;
    [SerializeField] private bool autoFindAnimatorInChildren = true;

    // Only lobby prefabs opt into the legacy offscreen renderer.
    [SerializeField] private string lobbyVfxLayerName;
    private bool UsesLobbyVfx => !string.IsNullOrWhiteSpace(lobbyVfxLayerName);
    private int LobbyVfxLayer => LayerMask.NameToLayer(lobbyVfxLayerName);

    private static BattleUnitAnimator lastCombatActionAnimator;

    private int currentAttackIndex;
    private SkillAttackSlot previousSkillAttackOverrideSlot = SkillAttackSlot.None;
    private Transform vfxSortingReference;
    private float playbackSpeedMultiplier = 1f;
    private bool suppressVfxSfx;
    private MaterialPropertyBlock hitFlashPropertyBlock;
    private int hitFlashPropertyId;
    private Coroutine hitFlashCoroutine;
    private bool deathPresentationPlayed;
    private bool phaseTransitionPresentationPlayed;
    private GameObject persistentIdleVfxInstance;
    private Renderer[] persistentIdleVfxRenderers;
    private int[] persistentIdleOrderOffsets;
    private Renderer persistentIdleSpriteRootRenderer;
    private bool persistentIdleUsesWorldVfxHandle;
    private BattleVfxEntry activePersistentIdleVfxEntry;
    private bool persistentIdleVfxIsPhaseTwo;
    private bool persistentIdleVfxFacingRight = true;
    private int persistentIdleVfxSuspendCount;
    private bool phaseTwoIdleVfxFirstSpawnScheduled;
    private float phaseTwoIdleVfxFirstSpawnTime;
    private MonsterUnit persistentIdleOwnerMonster;
    private PersistentIdleVfxFrameState persistentIdleFrameState;
    private bool persistentIdleFrameStateInitialized;


    public float DeadAnimationDuration => Mathf.Max(0f, deadAnimationDuration);
    public float LastScheduledPrepareWaitDuration { get; private set; }

    private void Awake()
    {
        EnsurePlayerSkillPresentations();
        EnsureMonsterActionPresentationArray();

        FindAnimatorIfNeeded();
        FindFacingIfNeeded();
        InitializeHitFlash();
        PlayIdle();
    }

    private void OnEnable()
    {
        BattlePassiveSkillService.PassiveApplied += OnPassiveApplied;
        if (animator != null)
            RefreshPersistentIdleVfx();
    }

    private void Update()
    {
        // Runtime monster id can switch to phase 2 without an Idle state callback.
        RefreshPersistentIdleVfx();
    }

    private void LateUpdate()
    {
        // Follow SpriteRoot's live sorting order, even if an animation or grid sort changes it.
        ApplyPersistentIdleVfxSorting();
    }

    private void OnDisable()
    {
        holdingPhaseOneHit = false;
        BattlePassiveSkillService.PassiveApplied -= OnPassiveApplied;
        StopPersistentIdleVfx();
        if (lastCombatActionAnimator == this)
            lastCombatActionAnimator = null;

        if (hitFlashCoroutine != null)
        {
            StopCoroutine(hitFlashCoroutine);
            hitFlashCoroutine = null;
        }

        SetHitFlash(defaultHitFlashValue);
    }

    private void OnPassiveApplied(string characterId, string skillId)
    {
        if (GetOwnerCharacterId() != characterId) return;
        var data = DataManager.Instance?.SkillDatabase;
        if (data != null && data.TryGet(skillId, out SkillMasterData skill))
            PlaySkillVfx(skill);
    }

    private void OnValidate()
    {
        EnsurePlayerSkillPresentations();
        EnsureMonsterActionPresentationArray();
        vfxSortingReference = null;
        hitFlashPropertyId = Shader.PropertyToID(string.IsNullOrWhiteSpace(hitFlashPropertyName) ? "_HitFlash" : hitFlashPropertyName);
    }

    public void PlayRevived()
    {
        holdingPhaseOneHit = false;
        deathPresentationPlayed = false;
        MonsterUnit revivedMonster = GetComponentInParent<MonsterUnit>();
        if (revivedMonster != null)
            DeathSpriteDarken.Restore(revivedMonster.gameObject);
        PlayIdle();
    }

    public void PlayIdle()
    {
        if (deathPresentationPlayed || holdingPhaseOneHit)
            return;

        if (lastCombatActionAnimator == this)
            lastCombatActionAnimator = null;

        RestoreIdlePlaybackSpeed();
        PlayState(idleStateName);
        RefreshPersistentIdleVfx();
    }

    /// <summary>
    /// 전투 카메라 줌아웃 시작 시 마지막 행동 유닛의 Action -> Idle 전환을 동기화합니다.
    /// 공격 모션 자체의 속도와 카메라 Return Duration은 변경하지 않습니다.
    /// </summary>
    public static void SyncLastActionIdleWithCameraReturn(float cameraReturnDuration)
    {
        BattleUnitAnimator unit = lastCombatActionAnimator;
        lastCombatActionAnimator = null;
        if (unit == null || unit.deathPresentationPlayed || unit.holdingPhaseOneHit ||
            !unit.isActiveAndEnabled || !unit.EnsureAnimator() ||
            unit.animator == null || !unit.animator.isActiveAndEnabled)
            return;

        string runtimeIdleState = unit.ResolveRuntimeStateName(unit.idleStateName);
        if (!unit.TryResolveAnimatorStateName(runtimeIdleState, out string idleState))
            return;

        AnimatorStateInfo current = unit.animator.GetCurrentAnimatorStateInfo(unit.animatorLayer);
        if (current.shortNameHash == Animator.StringToHash(runtimeIdleState) || current.IsName(idleState))
            return;

        // CrossFadeInFixedTime은 Animator.speed의 영향을 받으므로 Idle 기본 속도로 복원합니다.
        // 카메라 복귀와 동일한 시간에 걸쳐 공격 자세에서 Idle 자세로 블렌딩됩니다.
        unit.RestoreIdlePlaybackSpeed();
        float blendDuration = Mathf.Max(0f, cameraReturnDuration);
        if (blendDuration > 0f)
            unit.animator.CrossFadeInFixedTime(idleState, blendDuration, unit.animatorLayer, 0f);
        else
            unit.animator.Play(idleState, unit.animatorLayer, 0f);
    }

    /// <summary>
    /// 연속 공격 사이에 현재 공격 애니메이션이 종료될 때까지 기다린 뒤 Idle로 돌아갑니다.
    /// 애니메이터 전환 오류로 무한 대기하지 않도록 최대 대기 시간을 제한합니다.
    /// </summary>
    public IEnumerator WaitForAttackReturnToIdle(float maxWaitSeconds = 2f)
    {
        if (!EnsureAnimator())
            yield break;

        float elapsed = 0f;
        // 행동 직후 Animator 상태가 반영되도록 한 프레임 기다립니다.
        yield return null;
        while (elapsed < maxWaitSeconds)
        {
            if (animator == null || !animator.isActiveAndEnabled)
                yield break;

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            bool isIdle = state.IsName(idleStateName);
            if (isIdle || (!animator.IsInTransition(0) && state.normalizedTime >= 1f))
                break;

            elapsed += Time.deltaTime;
            yield return null;
        }
        PlayIdle();
        // Idle 상태가 갱신된 뒤 다음 공격이 시작되게 합니다.
        yield return null;
    }

    public void PlayMove()
    {
        ApplyPresentationPlaybackSpeed();

        PlayState(moveStateName);
        SpawnVfx(moveVfx);
    }

    /// <summary>
    /// 이동 애니메이션과 VFX는 그대로 재생하고 이동 소리만 생략합니다.
    /// 같은 유닛의 연속 이동에서 두 번째 이동부터 사용합니다.
    /// </summary>
    public void PlayMoveWithoutSfx()
    {
        suppressVfxSfx = true;
        try
        {
            PlayMove();
        }
        finally
        {
            suppressVfxSfx = false;
        }
    }

    /// <summary>
    /// 방 진입·퇴장과 지도 선택 전환에서 VFX 없이 걷기 애니메이션만 재생합니다.
    /// 실제 전투 이동의 Move 상태와 이동 VFX는 PlayMove()가 계속 담당합니다.
    /// </summary>
    public void PlayWalk()
    {
        ApplyPresentationPlaybackSpeed();
        PlayState(walkStateName);
    }

    /// <summary>
    /// Move 상태를 마지막 프레임부터 역방향으로 재생합니다.
    /// 포탈 도착 연출처럼 같은 이동 애니메이션을 반대로 보여줄 때 사용합니다.
    /// </summary>
    public void PlayMoveReverse()
    {
        if (!TryResolveAnimatorStateName(moveStateName, out string resolvedStateName))
            return;

        animator.speed = -BattleConsecutiveActionPresentationContext.BattleExecutionSpeedMultiplier;
        animator.Play(resolvedStateName, animatorLayer, 1f);

        if (forceAnimatorUpdate)
            animator.Update(0f);
    }

    /// <summary>
    /// 현재 애니메이터의 재생 속도를 변경합니다.
    /// 다단 공격처럼 같은 행동 안에서 여러 모션을 빠르게 이어갈 때 사용합니다.
    /// </summary>
    public void SetPlaybackSpeed(float speed)
    {
        playbackSpeedMultiplier = Mathf.Max(0.01f, speed);

        if (EnsureAnimator())
        {
            BattleConsecutiveActionPresentationContext.ApplyAnimatorSpeed(
                animator,
                playbackSpeedMultiplier);
        }
    }

    public void RestorePlaybackSpeed()
    {
        playbackSpeedMultiplier = 1f;
        RestoreIdlePlaybackSpeed();
    }

    public void PlayGuard()
    {
        ApplyPresentationPlaybackSpeed();
        PlayState(guardStateName);
        TriggerHitFlash(guardStateFlashValue, guardFlashDuration);
        SpawnVfx(guardVfx);
    }

    // 다단 공격의 두 번째 타격부터는 피격 모션과 VFX만 생략합니다.
    public bool SuppressRepeatedMultiHitReaction { get; set; }
    private bool holdingPhaseOneHit;

    public void PlayHit()
    {
        if (SuppressRepeatedMultiHitReaction || holdingPhaseOneHit)
            return;
        PlayHitPresentation();
    }

    public void PlayPhaseOneFinalHit()
    {
        // 전환 예약이 해제된 뒤 카메라가 이동하는 동안에도 Hit의 마지막 자세를 유지한다.
        holdingPhaseOneHit = true;
        PlayHitPresentation();
    }

    private void PlayHitPresentation()
    {
        ApplyPresentationPlaybackSpeed();
        PlayState(hitStateName);
        TriggerHitFlash(hitStateFlashValue, hitFlashDuration);
        SpawnVfx(hitVfx);
    }

    public void PlayHeal()
    {
        ApplyPresentationPlaybackSpeed();
        PlayOptionalState(healStateName);
        SpawnVfx(healVfx);
    }

    public void PlayDead()
    {
        if (deathPresentationPlayed)
            return;

        deathPresentationPlayed = true;
        // 몬스터는 Dead 애니메이션 동안 스프라이트를 서서히 검게 만듭니다. (Art/claude/DeathSpriteDarken)
        MonsterUnit deadMonster = GetComponentInParent<MonsterUnit>();
        if (deadMonster != null)
            DeathSpriteDarken.Play(deadMonster.gameObject, DeadAnimationDuration);
        else // 플레이어 캐릭터는 화면 가장자리를 붉게 한 번 번쩍입니다. (Art/claude/PlayerDeathScreenFlash)
            PlayerDeathScreenFlash.Play();
        StopPersistentIdleVfx();
        ApplyPresentationPlaybackSpeed();
        PlayState(deadStateName);

        // Dead 애니메이션 시작과 동시에 Death VFX를 한 번만 생성합니다.
        SpawnVfx(deathVfx);
    }

    public void PlayArabellaPhaseOneDefeated()
    {
        ApplyPresentationPlaybackSpeed();
        PlayOptionalState(arabellaPhaseOneDefeatedStateName);
    }

    public void PlayArabellaPhaseTransition()
    {
        holdingPhaseOneHit = false;
        ApplyPresentationPlaybackSpeed();
        PlayOptionalState("2phase");

        if (!phaseTransitionPresentationPlayed)
        {
            phaseTransitionPresentationPlayed = true;
            SpawnVfx(phaseTransitionVfx);
        }

        // 2phase 상태의 종료와 Idle 복귀는 Animator 전환 또는 페이즈 진행 로직에 맡깁니다.
        // 고정 시간으로 강제 Idle 전환하지 않습니다.
    }

    public void PlayBuff()
    {
        //PlayState(controlStateName);
    }

    public void PlayDebuff()
    {
        //PlayState(controlStateName);
    }

    public void PlayStatusVfx(string effectId)
    {
        if (statusVfxDatabase == null)
            return;

        if (!statusVfxDatabase.TryGetVfx(effectId, out BattleVfxEntry entry))
            return;

        SpawnVfx(entry, null, allowPlayOncePerActionCues: true);
    }

    public void PlaySkillReady(SkillMasterData skillData)
    {
    }

    public void PlaySkillAction(SkillMasterData skillData)
    {
        PlaySkillAction(skillData, null);
    }

    public void PlaySkillAction(PlayerReservedCommand command)
    {
        if (command == null)
        {
            PlayIdle();
            return;
        }

        PlaySkillAction(command.SkillData, command);
    }

    private void PlaySkillAction(SkillMasterData skillData, PlayerReservedCommand command)
    {
        if (skillData == null)
        {
            PlayIdle();
            return;
        }

        if (skillData.Category == Category.Move)
        {
            PlaySkillVfx(skillData, command);
            PlayMove();
            return;
        }

        // DB에 Presentation이 지정되어 있으면 SkillType보다 우선합니다.
        if (TryPlaySkillPresentationOverride(
                skillData,
                () => PlaySkillVfx(skillData, command)))
        {
            return;
        }

        // DB Override가 없을 때만 기존 SkillType 기본 연출을 사용합니다.
        EnsurePlayerSkillPresentations();

        switch (skillData.SkillType)
        {
            case SkillType.Buff:
                PlayPresentation(
                    playerSkillPresentations.power,
                    null,
                    () => PlaySkillVfx(skillData, command));
                break;

            case SkillType.Debuff:
                PlayPresentation(
                    playerSkillPresentations.skill,
                    null,
                    () => PlaySkillVfx(skillData, command));
                break;

            case SkillType.Attack:
            default:
                PlayRandomAttackAction(() => PlaySkillVfx(skillData, command));
                break;
        }
    }

    /// <summary>
    /// 다단 공격의 타격 순서에 맞춰 서로 다른 공격 모션을 재생합니다.
    /// Attack 1~3 중 실제로 등록된 모션만 순서대로 순환합니다.
    /// </summary>
    public void PlaySkillAction(SkillMasterData skillData, int hitIndex)
    {
        PlaySkillAction(skillData, null, hitIndex);
    }

    public void PlaySkillAction(PlayerReservedCommand command, int hitIndex)
    {
        LastScheduledPrepareWaitDuration = 0f;

        if (command == null)
        {
            PlayIdle();
            return;
        }

        PlaySkillAction(command.SkillData, command, hitIndex);
    }

    private void PlaySkillAction(SkillMasterData skillData, PlayerReservedCommand command, int hitIndex)
    {
        if (skillData == null || skillData.SkillType != SkillType.Attack)
        {
            PlaySkillAction(skillData, command);
            return;
        }

        System.Action playActionVfx =
            () => PlaySkillVfx(skillData, command, hitIndex);

        // 첫 타격은 기존 AttackSlot을 사용합니다.
        // 2타부터는 RepeatAttackSlots에서 바로 직전 타격 슬롯을 제외해 랜덤 선택합니다.
        if (hitIndex <= 0)
        {
            previousSkillAttackOverrideSlot = SkillAttackSlot.None;

            if (TryPlaySkillPresentationOverride(
                    skillData,
                    out SkillAttackSlot firstSlot,
                    playActionVfx,
                    playPrepare: true))
            {
                previousSkillAttackOverrideSlot = firstSlot;
                return;
            }
        }
        else
        {
            if (TryPlayRepeatSkillPresentationOverride(
                    skillData,
                    previousSkillAttackOverrideSlot,
                    out SkillAttackSlot repeatSlot,
                    playActionVfx,
                    playPrepare: false))
            {
                previousSkillAttackOverrideSlot = repeatSlot;
                return;
            }
        }

        List<int> assignedAttackIndices = GetAssignedAttackIndices();

        if (assignedAttackIndices.Count <= 0)
        {
            // 애니메이션 슬롯이 하나도 없더라도 기존 스킬 VFX/사운드는 유지합니다.
            playActionVfx();
            return;
        }

        int sequenceIndex = Mathf.Abs(hitIndex) % assignedAttackIndices.Count;
        PlayAttackAction(
            assignedAttackIndices[sequenceIndex],
            playActionVfx,
            playPrepare: hitIndex <= 0);
    }

    public void PlayMonsterSkillReady(MonsterReservedCommand command)
    {
    }

    public void PlayMonsterSkillReady(MonsterSkillData skillData)
    {
    }

    public void PlayMonsterSkillAction(MonsterReservedCommand command) =>
        PlayMonsterSkillAction(command, true);

    public void PlayMonsterSkillAction(MonsterReservedCommand command, bool playSkillSfx)
    {
        if (command == null || command.SkillData == null)
        {
            PlayIdle();
            return;
        }

        // An explicit DB entry (including an intentionally empty one) owns playback.
        // Only unregistered IDs retain the legacy slot/fallback route.
        bool hasLegacy = TryGetLegacyMonsterActionPresentation(command, out var legacyPresentation);
        bool hasDatabase = TryResolveMonsterDatabase(command.MonsterId, command.SkillId, legacyPresentation, out var monsterPresentation);
        if (hasDatabase || hasLegacy && HasPresentation(monsterPresentation))
        {
            PlayPresentation(monsterPresentation, command, null, playSkillSfx: playSkillSfx);
            return;
        }

        // 별도 연출이 없는 실제 이동은 공통 이동 연출을 사용합니다.
        if (IsActualMonsterMove(command))
        {
            if (playSkillSfx) BattleVfxAudioUtility.PlaySkillSfx(gameObject, command.SkillId, true);
            PlayMove();
            return;
        }

        // 몬스터 전용 슬롯이 비어 있는 공격 행동은 기존 공용 Attack 1~3 연출로 보정합니다.
        if (command.SkillData.TimelineNotation == TimelineActionType.Attack &&
            command.ActionIndex >= 1 && command.ActionIndex <= 3)
        {
            EnsurePlayerSkillPresentations();
            BattleUnitActionPresentation attackPresentation =
                playerSkillPresentations.GetAttack(command.ActionIndex);

            if (HasPresentation(attackPresentation))
            {
                PlayPresentation(attackPresentation, command, null, playSkillSfx: playSkillSfx);
                return;
            }
        }

        PlayMonsterSkillAction(command.SkillData, playSkillSfx);
    }

    /// <summary>
    /// 몬스터 행동의 Prepare 단계만 재생하고 설정된 대기 시간을 반환합니다.
    /// 이동처럼 Prepare와 Action 사이에 전투 상태 변경이 필요한 실행기가 사용합니다.
    /// </summary>
    public float PlayMonsterSkillPrepare(MonsterReservedCommand command)
    {
        LastScheduledPrepareWaitDuration = 0f;

        if (!TryGetMonsterActionPresentation(command, out BattleUnitActionPresentation presentation))
            return 0f;

        bool hasPrepareState = CanPlayOptionalState(presentation.prepareStateName);
        bool hasPrepareVfx = HasVfx(presentation.prepareVfx);
        if (!hasPrepareState && !hasPrepareVfx)
            return 0f;

        ApplyPresentationPlaybackSpeed();
        if (hasPrepareState)
            PlayOptionalState(presentation.prepareStateName);
        if (hasPrepareVfx)
            SpawnMonsterPresentationVfx(presentation.prepareVfx, command);

        LastScheduledPrepareWaitDuration = GetPrepareWaitDuration(presentation.prepareDuration);
        return LastScheduledPrepareWaitDuration;
    }

    /// <summary>
    /// 몬스터 행동의 Action 단계만 재생합니다.
    /// </summary>
    public void PlayMonsterSkillActionPhase(MonsterReservedCommand command)
    {
        if (TryGetMonsterActionPresentation(command, out BattleUnitActionPresentation presentation))
            PlayPresentationAction(presentation, command);
    }

    public void PlayMonsterSkillActionStatePhase(MonsterReservedCommand command)
    {
        if (command != null) BattleVfxAudioUtility.PlaySkillSfx(gameObject, command.SkillId, true);
        if (!TryGetMonsterActionPresentation(command, out BattleUnitActionPresentation presentation) ||
            presentation == null)
        {
            return;
        }

        ApplyPresentationPlaybackSpeed();
        lastCombatActionAnimator = this;
        PlayState(presentation.stateName);
    }

    public void PlayMonsterSkillActionVfxPhase(MonsterReservedCommand command)
    {
        if (TryGetMonsterActionPresentation(command, out BattleUnitActionPresentation presentation))
            PlayPresentationActionVfx(presentation, command);
    }


    private static bool IsActualMonsterMove(MonsterReservedCommand command)
    {
        if (command == null || command.SkillData == null)
            return false;

        // 실제 이동 명령만 이동 연출을 사용합니다.
        // 공격 스킬의 EffectIds에 이동 관련 값이 섞여 있더라도 공격 연출이
        // 이동 VFX로 잘못 재생되지 않도록 EffectIds만으로 이동을 판정하지 않습니다.
        if (command.IsPortalMove)
            return true;

        if (command.EffectiveMoveOffset != Vector2Int.zero)
            return true;

        return command.SkillData.TimelineNotation == TimelineActionType.Move;
    }

    public bool HasMonsterProjectileVfx(MonsterReservedCommand command)
    {
        return TryGetMonsterProjectilePresentation(command, out BattleUnitActionPresentation presentation) &&
               !ShouldSpawnProjectileImpactOnMonsterTargetGrids(presentation);
    }

    public IEnumerator PlayMonsterProjectileVfx(
        MonsterReservedCommand command,
        Vector3 targetWorldPosition)
    {
        if (!TryGetMonsterProjectilePresentation(command, out BattleUnitActionPresentation presentation))
            yield break;

        BattleProjectileVfxEntry projectile = presentation.projectileVfx;

        if (!HasProjectileVfx(projectile))
            yield break;

        yield return PlayProjectileVfx(projectile, targetWorldPosition);
    }

    public IEnumerator PlaySkillTargetVfx(PlayerReservedCommand command)
    {
        if (command == null || command.SkillData == null)
            yield break;

        if (!TryResolveSkillVfxEntry(command.SkillData, out SkillVfxEntry entry))
            yield break;

        if (!TryResolveSelectedGridWorldPosition(command, out Vector3 targetWorldPosition))
            yield break;

        if (!HasProjectileVfx(entry.ProjectileVfx))
            yield break;

        yield return PlayProjectileVfx(entry.ProjectileVfx, targetWorldPosition);
    }

    /// <summary>
    /// SkillVfxDatabase의 TargetUnitVfx를 실제 효과 대상 유닛 위치에 생성합니다.
    /// TargetUnitVfx가 비어 있거나 targetUnit이 없으면 아무 동작도 하지 않습니다.
    /// </summary>
    public bool PlaySkillTargetUnitVfx(
        SkillMasterData skillData,
        Transform targetUnit,
        bool allowPlayOncePerActionCues = true)
    {
        if (skillData == null || targetUnit == null)
            return false;

        if (!TryResolveSkillVfxEntry(skillData, out SkillVfxEntry entry) ||
            entry == null ||
            !HasVfx(entry.TargetUnitVfx))
        {
            return false;
        }

        Vector3 targetWorldPosition = ResolveTargetUnitVfxAnchorPosition(targetUnit);

        SpawnDetachedVfx(
            entry.TargetUnitVfx,
            targetWorldPosition,
            vfxLifeTime,
            applyFacingFlip: false,
            stabilizeVisualEffects: false,
            allowPlayOncePerActionCues: allowPlayOncePerActionCues);

        return true;
    }

    public void PlayMonsterSkillAction(MonsterSkillData skillData) =>
        PlayMonsterSkillAction(skillData, true);

    private void PlayMonsterSkillAction(MonsterSkillData skillData, bool playSkillSfx)
    {
        if (playSkillSfx) BattleVfxAudioUtility.PlaySkillSfx(gameObject, skillData?.SkillId, true);
        if (skillData == null)
        {
            PlayIdle();
            return;
        }

        var runtimeOwner = ResolvePersistentIdleOwnerMonster()?.RuntimeData;
        if (runtimeOwner != null && TryResolveMonsterDatabase(runtimeOwner.MonsterId, skillData.SkillId, null, out var configured))
        {
            PlayPresentation(configured);
            return;
        }

        switch (skillData.TimelineNotation)
        {
            case TimelineActionType.Move:
                PlayMove();
                break;

            case TimelineActionType.Buff:
            case TimelineActionType.Debuff:
                break;

            case TimelineActionType.Attack:
                break;

            default:
                break;
        }
    }

    public void PlayCurrentAttackAction()
    {
        PlayCurrentAttackAction(null);
    }

    private void PlayCurrentAttackAction(
        System.Action onActionStart,
        bool playPrepare = true)
    {
        EnsurePlayerSkillPresentations();

        if (currentAttackIndex < 1 || currentAttackIndex > 3)
            currentAttackIndex = GetRandomAssignedAttackIndex();

        currentAttackIndex = GetAssignedAttackIndexOrFallback(currentAttackIndex);
        PlayPresentation(
            playerSkillPresentations.GetAttack(currentAttackIndex),
            null,
            onActionStart,
            playPrepare);
    }

    public void PlayRandomAttackAction()
    {
        PlayRandomAttackAction(null);
    }

    private void PlayRandomAttackAction(
        System.Action onActionStart,
        bool playPrepare = true)
    {
        currentAttackIndex = GetRandomAssignedAttackIndex();
        PlayCurrentAttackAction(onActionStart, playPrepare);
    }

    private bool TryPlaySkillPresentationOverride(SkillMasterData skillData)
    {
        return TryPlaySkillPresentationOverride(skillData, out _, null);
    }

    private bool TryPlaySkillPresentationOverride(
        SkillMasterData skillData,
        System.Action onActionStart)
    {
        return TryPlaySkillPresentationOverride(skillData, out _, onActionStart);
    }

    private bool TryPlaySkillPresentationOverride(
        SkillMasterData skillData,
        out SkillAttackSlot playedSlot)
    {
        return TryPlaySkillPresentationOverride(skillData, out playedSlot, null);
    }

    private bool TryPlaySkillPresentationOverride(
        SkillMasterData skillData,
        out SkillAttackSlot playedSlot,
        System.Action onActionStart,
        bool playPrepare = true)
    {
        playedSlot = SkillAttackSlot.None;

        if (!TryResolveSkillPresentationOverride(skillData, out SkillAttackSlot slot))
            return false;

        if (!TryPlayPresentationSlot(slot, onActionStart, playPrepare))
            return false;

        playedSlot = slot;
        return true;
    }

    private bool TryPlayRepeatSkillPresentationOverride(
        SkillMasterData skillData,
        SkillAttackSlot previousSlot,
        out SkillAttackSlot playedSlot)
    {
        return TryPlayRepeatSkillPresentationOverride(
            skillData,
            previousSlot,
            out playedSlot,
            null);
    }

    private bool TryPlayRepeatSkillPresentationOverride(
        SkillMasterData skillData,
        SkillAttackSlot previousSlot,
        out SkillAttackSlot playedSlot,
        System.Action onActionStart,
        bool playPrepare = true)
    {
        playedSlot = SkillAttackSlot.None;

        if (skillData == null || string.IsNullOrWhiteSpace(skillData.SkillId))
            return false;

        string characterId = GetOwnerCharacterId();
        if (string.IsNullOrWhiteSpace(characterId))
            return false;

        SkillAttackOverrideDatabase database = ResolveSkillAttackOverrideDatabase();
        if (database == null ||
            !database.TryGetRepeatPresentationSlot(
                characterId,
                skillData.SkillId,
                previousSlot,
                out SkillAttackSlot slot))
        {
            return false;
        }

        if (!TryPlayPresentationSlot(slot, onActionStart, playPrepare))
            return false;

        playedSlot = slot;
        return true;
    }

    private bool TryPlayPresentationSlot(SkillAttackSlot slot)
    {
        return TryPlayPresentationSlot(slot, null);
    }

    private bool TryPlayPresentationSlot(
        SkillAttackSlot slot,
        System.Action onActionStart,
        bool playPrepare = true)
    {
        if (slot == SkillAttackSlot.None)
            return false;

        EnsurePlayerSkillPresentations();

        BattleUnitActionPresentation presentation = playerSkillPresentations.GetPresentation(slot);
        if (!HasPresentation(presentation))
            return false;

        // currentAttackIndex는 Attack1~3에만 의미가 있습니다.
        if (slot >= SkillAttackSlot.Attack1 && slot <= SkillAttackSlot.Attack3)
            currentAttackIndex = (int)slot;

        PlayPresentation(presentation, null, onActionStart, playPrepare);
        return true;
    }

    private bool TryResolveSkillPresentationOverride(
        SkillMasterData skillData,
        out SkillAttackSlot slot)
    {
        slot = SkillAttackSlot.None;

        if (skillData == null || string.IsNullOrWhiteSpace(skillData.SkillId))
            return false;

        string characterId = GetOwnerCharacterId();
        if (string.IsNullOrWhiteSpace(characterId))
            return false;

        SkillAttackOverrideDatabase database = ResolveSkillAttackOverrideDatabase();
        return database != null &&
               database.TryGetPresentationSlot(characterId, skillData.SkillId, out slot);
    }

    private SkillAttackOverrideDatabase ResolveSkillAttackOverrideDatabase()
    {
        if (skillAttackOverrideDatabase != null)
            return skillAttackOverrideDatabase;

        return DataManager.Instance != null
            ? DataManager.Instance.SkillAttackOverrideDatabase
            : null;
    }

    private void PlaySkillVfx(SkillMasterData skillData)
    {
        PlaySkillVfx(skillData, null);
    }

    private void PlaySkillVfx(SkillMasterData skillData, PlayerReservedCommand command)
    {
        BattleVfxAudioUtility.PlaySkillSfx(gameObject, skillData?.SkillId, false);
        if (!TryResolveSkillVfx(skillData, out BattleVfxEntry vfx))
            return;

        SpawnVfx(vfx, command);
    }

    private void PlaySkillVfx(
        SkillMasterData skillData,
        PlayerReservedCommand command,
        int hitIndex)
    {
        BattleVfxAudioUtility.PlaySkillSfx(gameObject, skillData?.SkillId, false, hitIndex <= 0);
        if (!TryResolveSkillVfx(skillData, out BattleVfxEntry vfx))
            return;

        SpawnVfx(
            vfx,
            command,
            allowPlayOncePerActionCues: hitIndex <= 0);
    }

    private bool TryResolveSkillVfx(SkillMasterData skillData, out BattleVfxEntry vfx)
    {
        vfx = null;

        if (skillData == null || string.IsNullOrWhiteSpace(skillData.SkillId))
            return false;

        SkillVfxDatabase database = ResolveSkillVfxDatabase();
        return database != null && database.TryGetVfx(skillData.SkillId, out vfx);
    }

    private bool TryResolveSkillVfxEntry(SkillMasterData skillData, out SkillVfxEntry entry)
    {
        entry = null;

        if (skillData == null || string.IsNullOrWhiteSpace(skillData.SkillId))
            return false;

        SkillVfxDatabase database = ResolveSkillVfxDatabase();
        return database != null && database.TryGetEntry(skillData.SkillId, out entry);
    }

    private SkillVfxDatabase ResolveSkillVfxDatabase()
    {
        if (skillVfxDatabase != null)
            return skillVfxDatabase;

        return DataManager.Instance != null
            ? DataManager.Instance.SkillVfxDatabase
            : null;
    }

    private string GetOwnerCharacterId()
    {
        BattleCharacter character = GetComponentInParent<BattleCharacter>();
        return character != null && character.RuntimeData != null
            ? character.RuntimeData.CharacterId
            : null;
    }

    private void PlayPresentation(BattleUnitActionPresentation presentation)
    {
        PlayPresentation(presentation, null, null);
    }

    private void PlayPresentation(
        BattleUnitActionPresentation presentation,
        MonsterReservedCommand command)
    {
        PlayPresentation(presentation, command, null);
    }

    private void PlayPresentation(
        BattleUnitActionPresentation presentation,
        MonsterReservedCommand command,
        System.Action onActionStart,
        bool playPrepare = true,
        bool playSkillSfx = true)
    {
        LastScheduledPrepareWaitDuration = 0f;

        if (presentation == null)
        {
            onActionStart?.Invoke();
            return;
        }

        ApplyPresentationPlaybackSpeed();

        bool hasPrepareState = CanPlayOptionalState(presentation.prepareStateName);
        bool hasPrepareVfx = HasVfx(presentation.prepareVfx);

        // 같은 행동의 2타 이후처럼 Prepare를 생략해야 하는 경우에는 즉시 Action을 재생합니다.
        // Prepare 애니메이션과 VFX가 모두 비어 있으면 기존처럼 즉시 Action으로 넘어갑니다.
        if (!playPrepare ||
            (!hasPrepareState && !hasPrepareVfx) ||
            presentation.prepareDuration <= 0f)
        {
            onActionStart?.Invoke();
            PlayPresentationAction(presentation, command, playSkillSfx);
            return;
        }

        LastScheduledPrepareWaitDuration = GetPrepareWaitDuration(presentation.prepareDuration);

        StartCoroutine(PlayPresentationSequence(
            presentation,
            command,
            onActionStart,
            LastScheduledPrepareWaitDuration, playSkillSfx));
    }

    private IEnumerator PlayPresentationSequence(
        BattleUnitActionPresentation presentation,
        MonsterReservedCommand command,
        System.Action onActionStart,
        float waitDuration, bool playSkillSfx)
    {
        if (presentation == null)
        {
            onActionStart?.Invoke();
            yield break;
        }

        // Prepare 단계의 애니메이션과 전용 VFX를 함께 재생합니다.
        PlayOptionalState(presentation.prepareStateName);
        SpawnMonsterPresentationVfx(presentation.prepareVfx, command);

        if (waitDuration > 0f)
            yield return new WaitForSeconds(waitDuration);

        onActionStart?.Invoke();
        PlayPresentationAction(presentation, command, playSkillSfx);
    }

    private float GetPrepareWaitDuration(float prepareDuration)
    {
        float duration = Mathf.Max(0f, prepareDuration);
        if (duration <= 0f)
            return 0f;

        if (!EnsureAnimator())
            return duration;

        float playbackSpeed = Mathf.Max(0.01f, Mathf.Abs(animator.speed));
        return duration / playbackSpeed;
    }

    private void PlayPresentationAction(
        BattleUnitActionPresentation presentation,
        MonsterReservedCommand command,
        bool playSkillSfx = true)
    {
        if (presentation == null)
            return;

        ApplyPresentationPlaybackSpeed();
        lastCombatActionAnimator = this;
        if (playSkillSfx && command != null) BattleVfxAudioUtility.PlaySkillSfx(gameObject, command.SkillId, true);
        PlayState(presentation.stateName);

        PlayPresentationActionVfx(presentation, command);
    }

    private void PlayPresentationActionVfx(
        BattleUnitActionPresentation presentation,
        MonsterReservedCommand command)
    {
        if (presentation == null)
            return;

        if (presentation.spawnVfxOnEachTargetGrid &&
            TrySpawnVfxOnMonsterTargetGrids(presentation.vfx, command))
        {
            return;
        }

        if (presentation.spawnVfxOnEachTargetGrid &&
            TrySpawnProjectileImpactOnMonsterTargetGrids(presentation.projectileVfx, command))
        {
            return;
        }

        SpawnMonsterPresentationVfx(presentation.vfx, command);
    }

    /// <summary>
    /// 디버그 입력 등에서 Monster Action Presentations의 지정 슬롯을 직접 재생합니다.
    /// 인스펙터의 Monster Action Presentations 1~10과 동일한 인덱스를 사용합니다.
    /// </summary>
    public void PlayMonsterActionPresentation(int actionIndex)
    {
        if (!IsValidMonsterActionIndex(actionIndex))
            return;

        PlayPresentation(GetMonsterActionPresentation(actionIndex));
    }

    /// <summary>
    /// 지정한 몬스터 행동의 애니메이션만 재생합니다.
    /// 해당 행동에 연결된 VFX와 투사체는 생성하지 않습니다.
    /// </summary>
    public void PlayMonsterActionAnimationOnly(int actionIndex)
    {
        if (!IsValidMonsterActionIndex(actionIndex))
            return;

        BattleUnitActionPresentation presentation = GetMonsterActionPresentation(actionIndex);
        if (presentation == null)
            return;

        ApplyPresentationPlaybackSpeed();
        PlayState(presentation.stateName);
    }

    /// <summary>
    /// 이 유닛의 지정 행동 슬롯에 연결된 VFX를 다른 유닛의 VFX 기준점에서 재생합니다.
    /// 애니메이션은 재생하지 않습니다.
    /// </summary>
    public void PlayMonsterActionVfxOn(
        BattleUnitAnimator target,
        int actionIndex,
        bool allowPlayOncePerActionCues = true)
    {
        if (target == null || !IsValidMonsterActionIndex(actionIndex))
            return;

        target.SpawnVfx(
            GetMonsterActionPresentation(actionIndex)?.vfx,
            null,
            allowPlayOncePerActionCues);
    }

    internal bool TryPlayMonsterSkillAnimationOnly(string skillId)
    {
        MonsterRuntimeData runtime = ResolvePersistentIdleOwnerMonster()?.RuntimeData;
        if (runtime == null ||
            !TryResolveMonsterDatabase(runtime.MonsterId, skillId, null, out BattleUnitActionPresentation presentation) ||
            presentation == null || !CanPlayOptionalState(presentation.stateName))
            return false;

        ApplyPresentationPlaybackSpeed();
        PlayState(presentation.stateName);
        return true;
    }

    private BattleUnitActionPresentation GetMonsterActionPresentation(int actionIndex)
    {
        EnsureMonsterActionPresentationArray();

        var legacy = monsterActionPresentations[actionIndex - 1];
        var runtime = ResolvePersistentIdleOwnerMonster()?.RuntimeData;
        if (runtime != null && !string.IsNullOrWhiteSpace(legacy?.monsterSkillId) &&
            TryResolveMonsterDatabase(runtime.MonsterId, legacy.monsterSkillId, legacy, out var assigned)) return assigned;
        if (runtime != null && string.IsNullOrWhiteSpace(legacy?.monsterSkillId) && DataManager.Instance?.MonsterSkillDatabase != null)
        {
            foreach (string id in runtime.PossibleSkillIdsByActionIndex)
                if (!string.IsNullOrWhiteSpace(id) && runtime.GetPresentationActionIndexForSkill(id) == actionIndex &&
                    TryResolveMonsterDatabase(runtime.MonsterId, id, legacy, out var configured)) return configured;
        }
        return legacy;
    }

    private bool TryResolveMonsterDatabase(string monsterId, string skillId, BattleUnitActionPresentation legacy,
        out BattleUnitActionPresentation presentation)
    {
        var animationDb = monsterSkillAttackOverrideDatabase != null ? monsterSkillAttackOverrideDatabase : DataManager.Instance?.MonsterSkillAttackOverrideDatabase;
        var vfxDb = monsterSkillVfxDatabase != null ? monsterSkillVfxDatabase : DataManager.Instance?.MonsterSkillVfxDatabase;
        return MonsterSkillPresentationLookup.TryResolve(animationDb, vfxDb, monsterId, skillId, legacy, out presentation);
    }

    private bool TryGetMonsterActionPresentation(
        MonsterReservedCommand command,
        out BattleUnitActionPresentation presentation)
    {
        bool found = TryGetLegacyMonsterActionPresentation(command, out presentation);
        if (command == null || command.SkillData == null) return false;
        return TryResolveMonsterDatabase(command.MonsterId, command.SkillId, presentation, out presentation) || found;
    }

    private bool TryGetLegacyMonsterActionPresentation(
        MonsterReservedCommand command,
        out BattleUnitActionPresentation presentation)
    {
        presentation = null;
        if (command == null || command.SkillData == null)
            return false;

        EnsureMonsterActionPresentationArray();
        bool hasSkillIdAssignments = false;
        string requestedSkillId = command.SkillId?.Trim();
        for (int i = 0; i < monsterActionPresentations.Length; i++)
        {
            BattleUnitActionPresentation entry = monsterActionPresentations[i];
            if (entry == null || string.IsNullOrWhiteSpace(entry.monsterSkillId))
                continue;

            hasSkillIdAssignments = true;
            if (!string.IsNullOrEmpty(requestedSkillId) &&
                string.Equals(entry.monsterSkillId.Trim(), requestedSkillId, System.StringComparison.OrdinalIgnoreCase))
            {
                presentation = entry;
                return true;
            }
        }

        // ID 지정이 시작된 프리팹에서는 잘못된 순서 기반 연출로 돌아가지 않습니다.
        if (hasSkillIdAssignments || !IsValidMonsterActionIndex(command.ActionIndex))
            return false;

        presentation = monsterActionPresentations[command.ActionIndex - 1];
        return presentation != null;
    }

    private bool TryGetMonsterProjectilePresentation(
        MonsterReservedCommand command,
        out BattleUnitActionPresentation presentation)
    {
        presentation = null;

        if (command == null)
            return false;

        if (TryGetMonsterActionPresentation(command, out BattleUnitActionPresentation mapped) &&
            HasProjectileVfx(mapped.projectileVfx))
        {
            presentation = mapped;
            return true;
        }

        return false;
    }

    private void EnsurePlayerSkillPresentations()
    {
        playerSkillPresentations ??= new BattleUnitPlayerSkillPresentations();
        playerSkillPresentations.EnsureSlots();
    }

    private bool IsValidMonsterActionIndex(int actionIndex)
    {
        EnsureMonsterActionPresentationArray();
        return actionIndex >= 1 && actionIndex <= monsterActionPresentations.Length;
    }

    private void EnsureMonsterActionPresentationArray()
    {
        const int ActionPresentationCount = 10;

        if (monsterActionPresentations == null ||
            monsterActionPresentations.Length != ActionPresentationCount)
        {
            BattleUnitActionPresentation[] fixedPresentations =
                BattleUnitActionPresentation.CreateArray(ActionPresentationCount);

            if (monsterActionPresentations != null)
            {
                int copyCount = Mathf.Min(monsterActionPresentations.Length, fixedPresentations.Length);

                for (int i = 0; i < copyCount; i++)
                    fixedPresentations[i] = monsterActionPresentations[i];
            }

            monsterActionPresentations = fixedPresentations;
        }

        for (int i = 0; i < monsterActionPresentations.Length; i++)
        {
            if (monsterActionPresentations[i] == null)
                monsterActionPresentations[i] = new BattleUnitActionPresentation();
        }
    }

    private List<int> GetAssignedAttackIndices()
    {
        EnsurePlayerSkillPresentations();

        List<int> result = new();

        if (HasPresentation(playerSkillPresentations.attack1))
            result.Add(1);

        if (HasPresentation(playerSkillPresentations.attack2))
            result.Add(2);

        if (HasPresentation(playerSkillPresentations.attack3))
            result.Add(3);

        return result;
    }

    private int GetRandomAssignedAttackIndex()
    {
        int assignedCount = 0;

        EnsurePlayerSkillPresentations();

        if (HasPresentation(playerSkillPresentations.attack1))
            assignedCount++;

        if (HasPresentation(playerSkillPresentations.attack2))
            assignedCount++;

        if (HasPresentation(playerSkillPresentations.attack3))
            assignedCount++;

        if (assignedCount <= 0)
            return Random.Range(1, 4);

        int selected = Random.Range(0, assignedCount);

        if (HasPresentation(playerSkillPresentations.attack1))
        {
            if (selected == 0)
                return 1;

            selected--;
        }

        if (HasPresentation(playerSkillPresentations.attack2))
        {
            if (selected == 0)
                return 2;

            selected--;
        }

        return 3;
    }

    private int GetAssignedAttackIndexOrFallback(int attackIndex)
    {
        EnsurePlayerSkillPresentations();

        switch (attackIndex)
        {
            case 1:
                if (HasPresentation(playerSkillPresentations.attack1))
                    return 1;
                break;

            case 2:
                if (HasPresentation(playerSkillPresentations.attack2))
                    return 2;
                break;

            case 3:
                if (HasPresentation(playerSkillPresentations.attack3))
                    return 3;
                break;
        }

        if (HasPresentation(playerSkillPresentations.attack1))
            return 1;

        if (HasPresentation(playerSkillPresentations.attack2))
            return 2;

        if (HasPresentation(playerSkillPresentations.attack3))
            return 3;

        return Mathf.Clamp(attackIndex, 1, 3);
    }

    private bool IsPhaseTwoIdleVfx()
    {
        MonsterUnit monster = ResolvePersistentIdleOwnerMonster();
        if (monster == null || monster.RuntimeData == null)
            return false;

        string monsterId = monster.RuntimeData.MonsterId;
        return string.Equals(monsterId, BossPhaseTransition.PhaseTwoMonsterId, System.StringComparison.Ordinal) ||
            string.Equals(monsterId, BossPhaseTransition.LycanPhaseTwoMonsterId, System.StringComparison.Ordinal);
    }

    private MonsterUnit ResolvePersistentIdleOwnerMonster()
    {
        if (persistentIdleOwnerMonster != null)
            return persistentIdleOwnerMonster;

        persistentIdleOwnerMonster = GetComponent<MonsterUnit>();
        if (persistentIdleOwnerMonster == null)
            persistentIdleOwnerMonster = GetComponentInParent<MonsterUnit>();
        return persistentIdleOwnerMonster;
    }

    private PersistentIdleVfxFrameState CapturePersistentIdleVfxFrameState()
    {
        MonsterUnit monster = ResolvePersistentIdleOwnerMonster();
        string monsterId = monster != null && monster.RuntimeData != null
            ? monster.RuntimeData.MonsterId : string.Empty;
        return new PersistentIdleVfxFrameState(
            monsterId,
            GetPersistentIdleVfxFacingRight(),
            persistentIdleVfxSuspendCount,
            deathPresentationPlayed);
    }

    private void RefreshPersistentIdleVfx()
    {
        if (!isActiveAndEnabled || deathPresentationPlayed)
            return;

        PersistentIdleVfxFrameState frameState = CapturePersistentIdleVfxFrameState();
        if (persistentIdleFrameStateInitialized &&
            !persistentIdleFrameState.RequiresRefresh(frameState) &&
            persistentIdleVfxInstance != null)
            return;
        persistentIdleFrameState = frameState;
        persistentIdleFrameStateInitialized = true;

        if (persistentIdleVfxSuspendCount > 0)
        {
            StopPersistentIdleVfx();
            return;
        }

        bool phaseTwo = IsPhaseTwoIdleVfx();
        BattleVfxEntry desired = phaseTwo && HasVfx(phaseTwoIdleVfx)
            ? phaseTwoIdleVfx : idleVfx;
        bool facingRight = GetPersistentIdleVfxFacingRight();

        // Schedule the delay only once per unit, on first entering phase 2.
        // Changing facing or resuming the persistent effect must not restart it.
        if (phaseTwo && HasVfx(phaseTwoIdleVfx))
        {
            if (!phaseTwoIdleVfxFirstSpawnScheduled)
            {
                phaseTwoIdleVfxFirstSpawnScheduled = true;
                phaseTwoIdleVfxFirstSpawnTime = Time.time +
                    BattleConsecutiveActionPresentationContext.ScaleDuration(phaseTwoIdleVfxFirstSpawnDelay);
            }

            if (Time.time < phaseTwoIdleVfxFirstSpawnTime)
            {
                // The phase-1 effect must disappear as soon as phase 2 starts.
                if (persistentIdleVfxInstance != null && !persistentIdleVfxIsPhaseTwo)
                    StopPersistentIdleVfx();
                return;
            }
        }

        if (persistentIdleVfxInstance != null &&
            activePersistentIdleVfxEntry == desired &&
            persistentIdleVfxIsPhaseTwo == phaseTwo &&
            persistentIdleVfxFacingRight == facingRight)
            return;

        StopPersistentIdleVfx();
        persistentIdleVfxIsPhaseTwo = phaseTwo;
        persistentIdleVfxFacingRight = facingRight;
        if (!HasVfx(desired))
            return;

        Transform spawn = phaseTwo && desired == phaseTwoIdleVfx && phaseTwoIdleVfxAnchor != null
            ? phaseTwoIdleVfxAnchor : GetVfxSpawnTransform();
        if (spawn == null)
            return;

        BattleWorldVfxHandle handle = null;
        bool spawned = UsesLobbyVfx && BattleWorldVfxRenderer.TrySpawn(
            desired, spawn, LobbyVfxLayer, 100000000f,
            vfx => ConfigureVfxInstance(vfx, desired, applyFacingFlip: true),
            out handle);
        if (spawned && handle != null)
        {
            ApplyUnitVfxSortingTarget(handle, desired);
            persistentIdleVfxInstance = handle.gameObject;
            persistentIdleUsesWorldVfxHandle = true;
        }
        else if (!spawned)
        {
            GameObject instance = Instantiate(desired.prefab, spawn, false);
            if (phaseTwo && desired == phaseTwoIdleVfx && facingRight &&
                !string.IsNullOrEmpty(phaseTwoRightFacingChildPath))
            {
                Transform child = instance.transform.Find(phaseTwoRightFacingChildPath);
                if (child != null)
                {
                    Vector3 position = child.localPosition;
                    position.x = phaseTwoRightFacingChildX;
                    child.localPosition = position;
                }
            }

            if (!UsesLobbyVfx || desired.renderMode == BattleVfxRenderMode.DirectWorldRenderer)
            {
                instance.transform.localPosition += desired.proxyWorldOffset;
                ConfigureVfxInstance(instance, desired, applyFacingFlip: true);
                ScaleDirectWorldVfxToProxyHeight(instance, desired);
                if (UsesLobbyVfx)
                    ApplyDirectWorldVfxSorting(instance, desired, GetUnitVfxSortingReferenceY());
            }
            else
            {
                ConfigureVfxInstance(instance, desired, applyFacingFlip: true);
                ApplyDirectWorldVfxSorting(instance, desired, GetUnitVfxSortingReferenceY());
            }
            persistentIdleVfxInstance = instance;
            persistentIdleUsesWorldVfxHandle = false;
        }

        activePersistentIdleVfxEntry = desired;
        CachePersistentIdleVfxRenderers();
        ApplyPersistentIdleVfxSorting();
    }

    private void CachePersistentIdleVfxRenderers()
    {
        if (persistentIdleVfxInstance == null)
        {
            persistentIdleVfxRenderers = null;
        }
        else
        {
            Renderer[] renderers = persistentIdleVfxInstance.GetComponentsInChildren<Renderer>(true);
            if (!persistentIdleUsesWorldVfxHandle)
            {
                persistentIdleVfxRenderers = renderers;
                if (!UsesLobbyVfx)
                {
                    persistentIdleOrderOffsets = new int[renderers.Length];
                    for (int i = 0; i < renderers.Length; i++)
                        persistentIdleOrderOffsets[i] = renderers[i].sortingOrder;
                    ApplyDirectWorldVfxSorting(persistentIdleVfxInstance, activePersistentIdleVfxEntry,
                        GetUnitVfxSortingReferenceY());
                }
            }
            else
            {
                List<Renderer> displayedRenderers = new(renderers.Length);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer renderer = renderers[i];
                    if (renderer == null || renderer is ParticleSystemRenderer ||
                        renderer.GetComponent<VisualEffect>() != null)
                        continue;
                    displayedRenderers.Add(renderer);
                }
                persistentIdleVfxRenderers = displayedRenderers.ToArray();
            }
        }
        persistentIdleSpriteRootRenderer = null;
    }

    private void ApplyPersistentIdleVfxSorting()
    {
        if (persistentIdleVfxInstance == null || persistentIdleVfxRenderers == null)
            return;

        if (persistentIdleSpriteRootRenderer == null)
        {
            Transform spriteRoot = GetVfxSortingReferenceTransform();
            if (spriteRoot == null)
                return;

            persistentIdleSpriteRootRenderer = spriteRoot.GetComponent<SpriteRenderer>();
            if (persistentIdleSpriteRootRenderer == null)
                persistentIdleSpriteRootRenderer = spriteRoot.GetComponentInChildren<SpriteRenderer>(true);
            if (persistentIdleSpriteRootRenderer == null)
                persistentIdleSpriteRootRenderer = spriteRoot.GetComponent<Renderer>();
            if (persistentIdleSpriteRootRenderer == null)
                persistentIdleSpriteRootRenderer = spriteRoot.GetComponentInChildren<Renderer>(true);
        }

        if (persistentIdleSpriteRootRenderer == null)
            return;

        IdleVfxSpriteRootOrder selectedOrder = persistentIdleVfxIsPhaseTwo && HasVfx(phaseTwoIdleVfx)
            ? phaseTwoIdleVfxSpriteRootOrder : idleVfxSpriteRootOrder;
        int targetOrder = persistentIdleSpriteRootRenderer.sortingOrder + (int)selectedOrder;
        int targetSortingLayer = persistentIdleSpriteRootRenderer.sortingLayerID;

        for (int i = 0; i < persistentIdleVfxRenderers.Length; i++)
        {
            Renderer renderer = persistentIdleVfxRenderers[i];
            if (renderer == null)
                continue;

            if (renderer.sortingLayerID != targetSortingLayer)
                renderer.sortingLayerID = targetSortingLayer;
            int order = targetOrder + (persistentIdleOrderOffsets?[i] ?? 0);
            if (renderer.sortingOrder != order)
                renderer.sortingOrder = order;
        }
    }

    public void SuspendPersistentIdleVfx()
    {
        persistentIdleVfxSuspendCount++;
        if (persistentIdleVfxSuspendCount == 1)
            StopPersistentIdleVfx();
    }

    public void ResumePersistentIdleVfx()
    {
        if (persistentIdleVfxSuspendCount <= 0)
            return;

        persistentIdleVfxSuspendCount--;
        if (persistentIdleVfxSuspendCount == 0)
            RefreshPersistentIdleVfx();
    }

    private bool GetPersistentIdleVfxFacingRight()
    {
        FindFacingIfNeeded();
        return unitFacing == null || unitFacing.IsFacingRight;
    }

    private void StopPersistentIdleVfx()
    {
        if (persistentIdleVfxInstance != null)
            Destroy(persistentIdleVfxInstance);
        persistentIdleVfxInstance = null;
        persistentIdleVfxRenderers = null;
        persistentIdleOrderOffsets = null;
        persistentIdleSpriteRootRenderer = null;
        persistentIdleUsesWorldVfxHandle = false;
        activePersistentIdleVfxEntry = null;
    }

    private bool HasVfx(BattleVfxEntry entry)
    {
        return entry != null && entry.prefab != null;
    }

    private bool HasProjectileVfx(BattleProjectileVfxEntry entry)
    {
        return entry != null && (entry.missilePrefab != null || entry.impactPrefab != null);
    }

    private bool ShouldSpawnProjectileImpactOnMonsterTargetGrids(
        BattleUnitActionPresentation presentation)
    {
        return presentation != null &&
               presentation.spawnVfxOnEachTargetGrid &&
               presentation.vfx?.prefab == null &&
               presentation.projectileVfx != null &&
               presentation.projectileVfx.missilePrefab == null &&
               presentation.projectileVfx.impactPrefab != null;
    }

    private bool HasPresentation(BattleUnitActionPresentation presentation)
    {
        return presentation != null &&
               (!string.IsNullOrWhiteSpace(presentation.stateName) || HasVfx(presentation.vfx));
    }

    private void SpawnVfx(BattleVfxEntry entry)
    {
        SpawnVfx(entry, null);
    }

    private bool TrySpawnVfxOnMonsterTargetGrids(
        BattleVfxEntry entry,
        MonsterReservedCommand command)
    {
        if (entry == null || entry.prefab == null || command == null)
            return false;

        IReadOnlyList<int> targetGridIndices = GetMonsterPresentationVfxGridIndices(command);

        if (targetGridIndices == null || targetGridIndices.Count <= 0)
            return false;

        GridManager manager = ResolveGridManager();

        if (manager == null)
            return false;

        BattleVfxEntry targetGridEntry = CreateTargetGridVfxEntry(entry);
        bool spawnedAny = false;
        HashSet<int> spawnedGridIndices = new();

        for (int i = 0; i < targetGridIndices.Count; i++)
        {
            int gridIndex = targetGridIndices[i];

            if (gridIndex < 0 || !spawnedGridIndices.Add(gridIndex))
                continue;

            if (!TryResolveMonsterPresentationVfxAnchor(manager, gridIndex, out Vector3 anchorPosition))
                continue;

            SpawnDetachedVfx(
                targetGridEntry,
                anchorPosition,
                vfxLifeTime,
                applyFacingFlip: false,
                floorBoard: command.SkillId == ArabellaAI.PositionPressureSkillId
                    ? manager.BoardPresentation : null);
            spawnedAny = true;
        }

        return spawnedAny;
    }

    private bool TrySpawnProjectileImpactOnMonsterTargetGrids(
        BattleProjectileVfxEntry entry,
        MonsterReservedCommand command)
    {
        if (entry == null || entry.missilePrefab != null || entry.impactPrefab == null || command == null)
            return false;

        IReadOnlyList<int> targetGridIndices = GetMonsterPresentationVfxGridIndices(command);

        if (targetGridIndices == null || targetGridIndices.Count <= 0)
            return false;

        GridManager manager = ResolveGridManager();

        if (manager == null)
            return false;

        BattleVfxEntry targetGridImpactEntry = CreateTargetGridImpactVfxEntry(entry);
        bool spawnedAny = false;
        HashSet<int> spawnedGridIndices = new();

        for (int i = 0; i < targetGridIndices.Count; i++)
        {
            int gridIndex = targetGridIndices[i];

            if (gridIndex < 0 || !spawnedGridIndices.Add(gridIndex))
                continue;

            if (!TryResolveMonsterPresentationVfxAnchor(manager, gridIndex, out Vector3 anchorPosition))
                continue;

            Vector3 impactPosition = ResolveTargetGridImpactPosition(
                anchorPosition,
                entry.impactOffset);

            SpawnDetachedVfx(
                targetGridImpactEntry,
                impactPosition,
                Mathf.Max(0.01f, entry.impactLifeTime),
                applyFacingFlip: false,
                stabilizeVisualEffects: true);
            spawnedAny = true;
        }

        return spawnedAny;
    }

    private static bool TryResolveMonsterPresentationVfxAnchor(
        GridManager manager,
        int gridIndex,
        out Vector3 anchorPosition)
    {
        anchorPosition = Vector3.zero;

        if (manager == null || gridIndex < 0)
            return false;

        GridCell cell = manager.GetCellByIndex(gridIndex);

        if (cell == null)
            return false;

        anchorPosition = manager.GetWorldPositionByIndex(cell.Index);
        return true;
    }

    private static Vector3 ResolveTargetGridImpactPosition(
        Vector3 targetWorldPosition,
        Vector3 impactOffset)
    {
        return targetWorldPosition + impactOffset;
    }

    private static IReadOnlyList<int> GetMonsterPresentationVfxGridIndices(
        MonsterReservedCommand command)
    {
        if (command == null)
            return null;

        if (command.TargetGridIndices != null && command.TargetGridIndices.Count > 0)
            return command.TargetGridIndices;

        return command.RangeGridIndices;
    }

    private void SpawnMonsterPresentationVfx(BattleVfxEntry entry, MonsterReservedCommand command)
    {
        if (!UsesLobbyVfx && command?.SkillId == ArabellaAI.PoisonVolleySkillId &&
            command.UserRuntime != null && HasVfx(entry))
        {
            // Use the direction committed by the runner, even during a hit reaction.
            TrySpawnDirectWorldVfx(entry, GetVfxSpawnTransform(), vfxLifeTime,
                attackFacesLeft: command.UserRuntime.Direction == BattleDirection.Left);
            return;
        }

        SpawnVfx(entry);
    }

    private void SpawnVfx(BattleVfxEntry entry, PlayerReservedCommand command)
    {
        SpawnVfx(entry, command, allowPlayOncePerActionCues: true);
    }

    private void SpawnVfx(
        BattleVfxEntry entry,
        PlayerReservedCommand command,
        bool allowPlayOncePerActionCues)
    {
        if (entry == null || entry.prefab == null)
            return;

        Transform spawn = GetVfxSpawnTransform();

        if (UsesLobbyVfx && TrySpawnWorldVfx(
                entry,
                spawn,
                vfxLifeTime,
                allowPlayOncePerActionCues))
        {
            return;
        }

        if (TrySpawnDirectWorldVfx(
                entry,
                spawn,
                vfxLifeTime,
                allowPlayOncePerActionCues))
        {
            return;
        }

        GameObject vfx = Instantiate(entry.prefab, spawn, false);

        ConfigureVfxInstance(
            vfx,
            entry,
            applyFacingFlip: true,
            allowPlayOncePerActionCues: allowPlayOncePerActionCues);
        ApplyDirectWorldVfxSorting(vfx, entry, GetUnitVfxSortingReferenceY());

        Destroy(
            vfx,
            BattleConsecutiveActionPresentationContext.ScaleDuration(vfxLifeTime));
    }

    private Vector3 ResolveTargetUnitVfxAnchorPosition(Transform targetUnit)
    {
        if (targetUnit == null)
            return Vector3.zero;

        BattleUnitAnimator targetAnimator = targetUnit.GetComponent<BattleUnitAnimator>();
        if (targetAnimator == null)
            targetAnimator = targetUnit.GetComponentInChildren<BattleUnitAnimator>(true);

        if (targetAnimator != null)
        {
            Transform targetSpawn = targetAnimator.GetVfxSpawnTransform();
            if (targetSpawn != null)
                return targetSpawn.position;
        }

        return targetUnit.position;
    }

    private bool TryResolveSelectedGridWorldPosition(
        PlayerReservedCommand command,
        out Vector3 targetWorldPosition)
    {
        targetWorldPosition = Vector3.zero;

        if (command == null || command.SelectedGridIndex < 0)
            return false;

        GridManager manager = ResolveGridManager();

        if (manager == null)
            return false;

        Vector2Int coord = manager.IndexToCoord(command.SelectedGridIndex);
        if (!manager.IsValidCoord(coord))
            return false;

        GridCell cell = manager.GetCell(coord);
        if (cell == null)
            return false;

        targetWorldPosition = manager.GetWorldPositionByIndex(cell.Index);
        return true;
    }

    private GridManager ResolveGridManager()
    {
        if (gridManager != null)
            return gridManager;

        gridManager = Object.FindFirstObjectByType<GridManager>(FindObjectsInactive.Include);
        return gridManager;
    }

    private void SpawnDetachedVfx(
        BattleVfxEntry entry,
        Vector3 anchorWorldPosition,
        float lifeTime)
    {
        SpawnDetachedVfx(
            entry,
            anchorWorldPosition,
            lifeTime,
            applyFacingFlip: true);
    }

    private void SpawnDetachedVfx(
        BattleVfxEntry entry,
        Vector3 anchorWorldPosition,
        float lifeTime,
        bool applyFacingFlip,
        bool stabilizeVisualEffects = false,
        bool allowPlayOncePerActionCues = true,
        BattleBoardPresentation floorBoard = null)
    {
        if (TrySpawnDetachedWorldVfx(
                entry,
                anchorWorldPosition,
                lifeTime,
                useUnitSortingTarget: false,
                applyFacingFlip: applyFacingFlip,
                stabilizeVisualEffects: stabilizeVisualEffects,
                out BattleWorldVfxHandle handle,
                allowPlayOncePerActionCues))
        {
            if (floorBoard != null && floorBoard.UsePlaneBoard && handle != null)
                AlignMarkFloorLayers(handle.transform, floorBoard);
            return;
        }

        if (TrySpawnDetachedDirectWorldVfx(
                entry,
                anchorWorldPosition,
                lifeTime,
                applyFacingFlip,
                stabilizeVisualEffects,
                allowPlayOncePerActionCues))
        {
            return;
        }

        SpawnDetachedPrefabVfx(
            entry,
            anchorWorldPosition,
            lifeTime,
            applyFacingFlip,
            stabilizeVisualEffects,
            allowPlayOncePerActionCues);
    }

    private static void AlignMarkFloorLayers(Transform anchor, BattleBoardPresentation board)
    {
        foreach (var particles in anchor.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (particles.name != "BottomBlack (1)" && particles.name != "BottomSparkle")
                continue;

            // Replace the authored X tilt with the board plane. Keep the in-plane spin.
            var main = particles.main;
            var spin = main.startRotationY;
            main.startRotation3D = false;
            if (particles.name == "BottomBlack (1)")
                main.startRotation = spin;

            Transform layer = particles.transform;
            Vector3 offset = layer.position - anchor.position;
            layer.position = anchor.position + board.SurfaceRotation * offset + board.Normal * 0.04f;
            layer.rotation = board.SurfaceRotation;
        }
    }

    private bool TrySpawnDetachedDirectWorldVfx(
        BattleVfxEntry entry,
        Vector3 anchorWorldPosition,
        float lifeTime,
        bool applyFacingFlip,
        bool stabilizeVisualEffects,
        bool allowPlayOncePerActionCues = true)
    {
        if (UsesLobbyVfx && entry.renderMode != BattleVfxRenderMode.DirectWorldRenderer)
            return false;

        GameObject anchor = CreateDetachedVfxAnchor(entry, anchorWorldPosition);
        GameObject vfx = Instantiate(entry.prefab, anchor.transform, false);

        ConfigureDirectWorldVfxInstance(
            vfx,
            entry,
            anchor.transform.position.y,
            applyFacingFlip,
            allowPlayOncePerActionCues);

        if (stabilizeVisualEffects)
            StabilizeVisualEffectPlayback(vfx);

        Destroy(
            anchor,
            Mathf.Max(
                0.01f,
                BattleConsecutiveActionPresentationContext.ScaleDuration(lifeTime)));
        return true;
    }

    private void SpawnDetachedPrefabVfx(
        BattleVfxEntry entry,
        Vector3 anchorWorldPosition,
        float lifeTime,
        bool applyFacingFlip,
        bool stabilizeVisualEffects,
        bool allowPlayOncePerActionCues = true)
    {
        GameObject anchor = CreateDetachedVfxAnchor(entry, anchorWorldPosition);
        GameObject vfx = Instantiate(entry.prefab, anchor.transform, false);

        ConfigureDirectWorldVfxInstance(
            vfx,
            entry,
            anchor.transform.position.y,
            applyFacingFlip,
            allowPlayOncePerActionCues);

        if (stabilizeVisualEffects)
            StabilizeVisualEffectPlayback(vfx);

        if (entry.renderMode == BattleVfxRenderMode.IndividualWorldRenderTexture)
        {
            Transform spawn = GetVfxSpawnTransform();
            int visibleLayer = spawn != null ? spawn.gameObject.layer : 0;
            BattleWorldVfxHandle.SetVisibleLayer(vfx.transform, visibleLayer);
        }

        Destroy(
            anchor,
            Mathf.Max(
                0.01f,
                BattleConsecutiveActionPresentationContext.ScaleDuration(lifeTime)));
    }

    private static GameObject CreateDetachedVfxAnchor(
        BattleVfxEntry entry,
        Vector3 anchorWorldPosition)
    {
        string anchorName = entry != null && entry.prefab != null
            ? $"{entry.prefab.name}_VfxAnchor"
            : "SkillVfx_VfxAnchor";
        GameObject anchor = new(anchorName);
        anchor.transform.position = anchorWorldPosition + (entry != null ? entry.proxyWorldOffset : Vector3.zero);
        return anchor;
    }

    private IEnumerator PlayProjectileVfx(
        BattleProjectileVfxEntry entry,
        Vector3 targetWorldPosition)
    {
        if (!HasProjectileVfx(entry))
            yield break;

        if (entry.launchDelay > 0f)
            yield return WaitForVfxPlaybackDelay(entry.launchDelay);

        Transform spawn = GetVfxSpawnTransform();
        Vector3 startPosition = spawn.position;

        if (entry.missilePrefab == null)
        {
            SpawnImpactVfx(
                entry,
                ResolveProjectileImpactPosition(
                    targetWorldPosition,
                    entry.impactOffset,
                    startPosition.z));
            yield break;
        }

        BattleVfxEntry missileEntry = CreateRuntimeVfxEntry(
            entry.missilePrefab,
            entry.missileFlipType);

        if (TrySpawnDetachedWorldVfx(
                missileEntry,
                startPosition,
                Mathf.Max(0.01f, entry.travelDuration + 0.5f),
                out BattleWorldVfxHandle missileHandle))
        {
            startPosition += entry.launchOffset;
            missileHandle.SetWorldPosition(startPosition);
            Vector3 worldImpactPosition = ResolveProjectileImpactPosition(
                targetWorldPosition,
                entry.impactOffset,
                startPosition.z);

            yield return MoveProjectileVfx(
                missileHandle.transform,
                startPosition,
                worldImpactPosition,
                entry.travelDuration,
                entry.arrivalDistance);

            if (missileHandle != null)
                Destroy(missileHandle.gameObject);

            SpawnImpactVfx(entry, worldImpactPosition);
            yield break;
        }

        GameObject missile = Instantiate(entry.missilePrefab, spawn, false);
        missile.transform.localPosition = Vector3.zero;

        ConfigureVfxInstance(missile, missileEntry);
        ApplyDirectWorldVfxSorting(missile, missileEntry, GetUnitVfxSortingReferenceY());
        missile.transform.SetParent(null, true);
        missile.transform.position += entry.launchOffset;

        startPosition = missile.transform.position;
        Vector3 impactPosition = ResolveProjectileImpactPosition(
            targetWorldPosition,
            entry.impactOffset,
            startPosition.z);

        yield return MoveProjectileVfx(
            missile.transform,
            startPosition,
            impactPosition,
            entry.travelDuration,
            entry.arrivalDistance);

        if (missile != null)
            Destroy(missile);

        SpawnImpactVfx(entry, impactPosition);
    }

    private Vector3 ResolveProjectileImpactPosition(
        Vector3 targetWorldPosition,
        Vector3 impactOffset,
        float projectileZ)
    {
        Vector3 impactPosition = targetWorldPosition + impactOffset;
        GridManager manager = ResolveGridManager();
        if (manager == null || !manager.UsesPlaneBoard)
            impactPosition.z = projectileZ;
        return impactPosition;
    }

    private IEnumerator MoveProjectileVfx(
        Transform projectile,
        Vector3 startPosition,
        Vector3 targetPosition,
        float duration,
        float arrivalDistance)
    {
        if (projectile == null)
            yield break;

        float safeArrivalDistance = Mathf.Max(0f, arrivalDistance);

        if (duration <= 0f)
        {
            projectile.position = targetPosition;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (projectile == null)
                yield break;

            elapsed += GetVfxPlaybackDeltaTime();

            float t = Mathf.Clamp01(elapsed / duration);
            projectile.position = Vector3.Lerp(startPosition, targetPosition, t);

            if (safeArrivalDistance > 0f &&
                Vector3.Distance(projectile.position, targetPosition) <= safeArrivalDistance)
            {
                break;
            }

            yield return null;
        }

        if (projectile != null)
            projectile.position = targetPosition;
    }

    private static IEnumerator WaitForVfxPlaybackDelay(float delay)
    {
        if (delay <= 0f)
            yield break;

        float elapsed = 0f;

        while (elapsed < delay)
        {
            elapsed += GetVfxPlaybackDeltaTime();

            yield return null;
        }
    }

    private static float GetVfxPlaybackDeltaTime()
    {
        float deltaTime = Time.deltaTime;

        float pauseAdjustedDeltaTime = BattleVfxPlaybackPauseController.IsGlobalPauseActive
            ? deltaTime * BattleVfxPlaybackPauseController.ActiveSpeedMultiplier
            : deltaTime;

        return BattleConsecutiveActionPresentationContext.ScaleDeltaTime(
            pauseAdjustedDeltaTime);
    }

    private void SpawnImpactVfx(BattleProjectileVfxEntry entry, Vector3 impactPosition)
    {
        if (entry == null || entry.impactPrefab == null)
            return;

        BattleVfxEntry impactEntry = CreateRuntimeVfxEntry(
            entry.impactPrefab,
            entry.impactFlipType);

        // World-space particles can emit during Instantiate/OnEnable. Create the
        // impact at its destination, rather than moving it away from the caster.
        SpawnDetachedVfx(
            impactEntry,
            impactPosition,
            Mathf.Max(0.01f, entry.impactLifeTime),
            applyFacingFlip: true);
    }

    private bool TrySpawnWorldVfx(
        BattleVfxEntry entry,
        Transform spawn,
        float lifeTime,
        bool allowPlayOncePerActionCues = true)
    {
        bool spawned = BattleWorldVfxRenderer.TrySpawn(
            entry,
            spawn,
            LobbyVfxLayer,
            Mathf.Max(
                0.01f,
                BattleConsecutiveActionPresentationContext.ScaleDuration(lifeTime)),
            vfx => ConfigureVfxInstance(
                vfx,
                entry,
                applyFacingFlip: true,
                allowPlayOncePerActionCues: allowPlayOncePerActionCues),
            out BattleWorldVfxHandle handle);

        if (spawned)
            ApplyUnitVfxSortingTarget(handle, entry);

        return spawned;
    }

    private bool TrySpawnDirectWorldVfx(
        BattleVfxEntry entry,
        Transform spawn,
        float lifeTime,
        bool allowPlayOncePerActionCues = true,
        Vector3? localScaleMultiplier = null,
        bool resetLocalPosition = false,
        bool? attackFacesLeft = null)
    {
        if (UsesLobbyVfx && entry.renderMode != BattleVfxRenderMode.DirectWorldRenderer)
            return false;

        GameObject vfx = Instantiate(entry.prefab, spawn, false);
        vfx.transform.localPosition = resetLocalPosition
            ? Vector3.zero
            : vfx.transform.localPosition + entry.proxyWorldOffset;
        if (localScaleMultiplier.HasValue)
            vfx.transform.localScale = Vector3.Scale(
                vfx.transform.localScale,
                localScaleMultiplier.Value);
        if (!UsesLobbyVfx)
        {
            ConfigureVfxInstance(vfx, entry, true, allowPlayOncePerActionCues,
                attackFacesLeft: attackFacesLeft);
            ScaleDirectWorldVfxToProxyHeight(vfx, entry);
            var handle = vfx.AddComponent<BattleWorldVfxHandle>();
            handle.InitializeDirectSorting(vfx, entry);
            ApplyUnitVfxSortingTarget(handle, entry);
            float duration = Mathf.Max(0.01f, BattleConsecutiveActionPresentationContext.ScaleDuration(lifeTime));
            if (Application.isPlaying && handle.isActiveAndEnabled)
                handle.StartCoroutine(handle.DestroyAfter(duration));
            else if (Application.isPlaying)
                Destroy(vfx, duration);
            return true;
        }

        ConfigureDirectWorldVfxInstance(
            vfx, entry, GetUnitVfxSortingReferenceY(), true, allowPlayOncePerActionCues);
        Destroy(
            vfx,
            Mathf.Max(
                0.01f,
                BattleConsecutiveActionPresentationContext.ScaleDuration(lifeTime)));
        return true;
    }

    private void ConfigureDirectWorldVfxInstance(
        GameObject vfx,
        BattleVfxEntry entry,
        float sortingReferenceY)
    {
        ConfigureDirectWorldVfxInstance(
            vfx,
            entry,
            sortingReferenceY,
            applyFacingFlip: true);
    }

    private void ConfigureDirectWorldVfxInstance(
        GameObject vfx,
        BattleVfxEntry entry,
        float sortingReferenceY,
        bool applyFacingFlip,
        bool allowPlayOncePerActionCues = true)
    {
        ConfigureVfxInstance(
            vfx,
            entry,
            applyFacingFlip,
            allowPlayOncePerActionCues);
        ScaleDirectWorldVfxToProxyHeight(vfx, entry);
        ApplyDirectWorldVfxSorting(vfx, entry, sortingReferenceY);
    }

    private static void ScaleDirectWorldVfxToProxyHeight(
        GameObject vfx,
        BattleVfxEntry entry)
    {
        if (vfx == null || entry == null)
            return;

        if (!entry.scaleDirectWorldRendererToProxyHeight)
            return;

        float targetHeight = Mathf.Max(0.01f, entry.proxyWorldHeight);
        if (!TryGetRendererBounds(vfx, out Bounds bounds))
            return;

        float currentHeight = bounds.size.y;
        if (currentHeight <= 0.0001f)
            return;

        float multiplier = targetHeight / currentHeight;
        vfx.transform.localScale = new Vector3(
            vfx.transform.localScale.x * multiplier,
            vfx.transform.localScale.y * multiplier,
            vfx.transform.localScale.z * multiplier);
    }

    private static bool TryGetRendererBounds(GameObject root, out Bounds bounds)
    {
        bounds = default;

        if (root == null)
            return false;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        bool hasBounds = false;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];

            if (renderer == null)
                continue;

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
                continue;
            }

            bounds.Encapsulate(renderer.bounds);
        }

        return hasBounds;
    }

    private bool TrySpawnDetachedWorldVfx(
        BattleVfxEntry entry,
        Vector3 position,
        float lifeTime,
        out BattleWorldVfxHandle handle)
    {
        return TrySpawnDetachedWorldVfx(
            entry,
            position,
            lifeTime,
            useUnitSortingTarget: true,
            applyFacingFlip: true,
            stabilizeVisualEffects: false,
            out handle);
    }

    private bool TrySpawnDetachedWorldVfx(
        BattleVfxEntry entry,
        Vector3 position,
        float lifeTime,
        bool useUnitSortingTarget,
        bool applyFacingFlip,
        bool stabilizeVisualEffects,
        out BattleWorldVfxHandle handle,
        bool allowPlayOncePerActionCues = true)
    {
        if (!UsesLobbyVfx)
        {
            bool direct = BattleWorldVfxHandle.TrySpawnDirect(
                entry, position, gameObject.layer,
                Mathf.Max(0.01f, BattleConsecutiveActionPresentationContext.ScaleDuration(lifeTime)),
                vfx =>
                {
                    ConfigureVfxInstance(vfx, entry, applyFacingFlip, allowPlayOncePerActionCues, layerAssigned: true);
                    ScaleDirectWorldVfxToProxyHeight(vfx, entry);
                    if (stabilizeVisualEffects)
                        StabilizeVisualEffectPlayback(vfx);
                }, out handle);
            if (direct)
                handle.SetBoardPresentation(ResolveGridManager()?.BoardPresentation);
            return direct;
        }

        Transform spawn = GetVfxSpawnTransform();
        int visibleLayer = spawn != null ? spawn.gameObject.layer : 0;
        bool spawned = BattleWorldVfxRenderer.TrySpawnDetached(
            entry,
            position,
            LobbyVfxLayer,
            visibleLayer,
            Mathf.Max(
                0.01f,
                BattleConsecutiveActionPresentationContext.ScaleDuration(lifeTime)),
            vfx =>
            {
                ConfigureVfxInstance(vfx, entry, applyFacingFlip, allowPlayOncePerActionCues);

                if (stabilizeVisualEffects)
                    StabilizeVisualEffectPlayback(vfx);
            },
            out handle);

        if (spawned && useUnitSortingTarget)
            ApplyUnitVfxSortingTarget(handle, entry);

        return spawned;
    }

    private BattleVfxEntry CreateRuntimeVfxEntry(GameObject prefab, VfxFlipType flipType)
    {
        BattleVfxEntry entry = new BattleVfxEntry
        {
            prefab = prefab,
            flipType = flipType
        };

        if (TryGetProjectileVfxRenderRouting(prefab, out BattleVfxEntry routing))
            CopyRenderRouting(routing, entry);

        return entry;
    }

    private bool TryGetProjectileVfxRenderRouting(GameObject prefab, out BattleVfxEntry routing)
    {
        routing = null;

        if (prefab == null || projectileVfxRenderRoutingOverrides == null)
            return false;

        for (int i = 0; i < projectileVfxRenderRoutingOverrides.Length; i++)
        {
            BattleProjectileVfxRenderRoutingOverride item = projectileVfxRenderRoutingOverrides[i];

            if (item == null || item.projectilePrefab != prefab || item.renderRouting == null)
                continue;

            routing = item.renderRouting;
            return true;
        }

        return false;
    }

    private static void CopyRenderRouting(BattleVfxEntry routing, BattleVfxEntry target)
    {
        if (routing == null || target == null)
            return;

        target.renderMode = routing.renderMode;
        target.proxyBlendMode = routing.proxyBlendMode;
        target.scaleDirectWorldRendererToProxyHeight = routing.scaleDirectWorldRendererToProxyHeight;
        target.renderTextureWidth = routing.renderTextureWidth;
        target.renderTextureHeight = routing.renderTextureHeight;
        target.renderCameraOrthographicSize = routing.renderCameraOrthographicSize;
        target.proxyWorldHeight = routing.proxyWorldHeight;
        target.proxyWorldOffset = routing.proxyWorldOffset;
        target.proxySortingLayerName = routing.proxySortingLayerName;
        target.proxySortingOrderOffset = routing.proxySortingOrderOffset;
        target.proxySortingWorldYOffset = routing.proxySortingWorldYOffset;
        target.proxyYMultiplier = routing.proxyYMultiplier;
    }

    private static BattleVfxEntry CreateTargetGridVfxEntry(BattleVfxEntry source)
    {
        if (source == null)
            return null;

        return new BattleVfxEntry
        {
            prefab = source.prefab,
            flipType = VfxFlipType.None,
            renderMode = source.renderMode,
            proxyBlendMode = source.proxyBlendMode,
            scaleDirectWorldRendererToProxyHeight = source.scaleDirectWorldRendererToProxyHeight,
            renderTextureWidth = source.renderTextureWidth,
            renderTextureHeight = source.renderTextureHeight,
            renderCameraOrthographicSize = source.renderCameraOrthographicSize,
            proxyWorldHeight = source.proxyWorldHeight,
            proxyWorldOffset = source.proxyWorldOffset,
            proxySortingLayerName = source.proxySortingLayerName,
            proxySortingOrderOffset = source.proxySortingOrderOffset,
            proxySortingWorldYOffset = source.proxySortingWorldYOffset,
            proxyYMultiplier = source.proxyYMultiplier
        };
    }

    private BattleVfxEntry CreateTargetGridImpactVfxEntry(BattleProjectileVfxEntry source)
    {
        if (source == null || source.impactPrefab == null)
            return null;

        return CreateRuntimeVfxEntry(source.impactPrefab, VfxFlipType.None);
    }

    private void ApplyUnitVfxSortingTarget(BattleWorldVfxHandle handle, BattleVfxEntry entry)
    {
        if (handle == null || entry == null)
            return;

        Transform reference = GetVfxSortingReferenceTransform();

        if (reference == null)
            return;

        handle.SetBoardPresentation(ResolveGridManager()?.BoardPresentation);
        handle.SetSortingTarget(
            reference,
            vfxSortingReferenceYOffset + entry.proxySortingWorldYOffset);
    }

    private void ConfigureVfxInstance(GameObject vfx, BattleVfxEntry entry)
    {
        ConfigureVfxInstance(
            vfx,
            entry,
            applyFacingFlip: true,
            allowPlayOncePerActionCues: true);
    }

    private void ConfigureVfxInstance(
        GameObject vfx,
        BattleVfxEntry entry,
        bool applyFacingFlip,
        bool allowPlayOncePerActionCues = true,
        bool layerAssigned = false,
        bool? attackFacesLeft = null)
    {
        if (!layerAssigned)
        {
            int layer = UsesLobbyVfx ? LobbyVfxLayer : gameObject.layer;
            if (layer >= 0)
                BattleWorldVfxHandle.SetVisibleLayer(vfx.transform, layer);
        }

        EnsureVfxPauseController(vfx);
        BattleConsecutiveActionPresentationContext.ApplyVfxSpeed(vfx);
        if (applyFacingFlip)
            ApplyVfxFlip(vfx, entry.flipType, attackFacesLeft);
        BattleVfxAudioUtility.PlayAndStripEmbeddedAudioSources(
            vfx,
            entry.prefab,
            this,
            allowPlayOncePerActionCues,
            playSfx: !suppressVfxSfx);
    }

    private static void StabilizeVisualEffectPlayback(GameObject vfx)
    {
        if (vfx == null)
            return;

        VisualEffect[] visualEffects = vfx.GetComponentsInChildren<VisualEffect>(true);

        for (int i = 0; i < visualEffects.Length; i++)
        {
            VisualEffect visualEffect = visualEffects[i];
            visualEffect.resetSeedOnPlay = false;
            visualEffect.Reinit();
        }
    }

    private static void EnsureVfxPauseController(GameObject vfx)
    {
        if (vfx == null)
            return;

        if (vfx.GetComponent<BattleVfxPlaybackPauseController>() == null)
            vfx.AddComponent<BattleVfxPlaybackPauseController>();
    }

    private float GetUnitVfxSortingReferenceY()
    {
        Transform reference = GetVfxSortingReferenceTransform();
        Vector3 point = reference != null ? reference.position : transform.position;
        GridManager manager = ResolveGridManager();
        float referenceY = manager != null ? manager.GetSortingCoordinate(point) : point.y;
        return referenceY + vfxSortingReferenceYOffset;
    }

    private Transform GetVfxSortingReferenceTransform()
    {
        if (vfxSortingReference != null)
            return vfxSortingReference;

        if (!string.IsNullOrWhiteSpace(vfxSortingReferenceName))
            vfxSortingReference = FindVfxSortingReferenceTransform(vfxSortingReferenceName);

        return vfxSortingReference != null ? vfxSortingReference : transform;
    }

    private Transform FindVfxSortingReferenceTransform(string targetName)
    {
        Transform found = FindChildRecursive(transform, targetName);

        if (found != null)
            return found;

        Transform current = transform.parent;

        while (current != null)
        {
            Transform directChild = current.Find(targetName);

            if (directChild != null)
                return directChild;

            current = current.parent;
        }

        return null;
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null)
            return null;

        if (string.Equals(root.name, targetName, System.StringComparison.Ordinal))
            return root;

        foreach (Transform child in root)
        {
            Transform found = FindChildRecursive(child, targetName);

            if (found != null)
                return found;
        }

        return null;
    }

    private void ApplyDirectWorldVfxSorting(
        GameObject vfx,
        BattleVfxEntry entry,
        float y)
    {
        Renderer[] renderers = vfx.GetComponentsInChildren<Renderer>(true);
        int baseOrder = BattleWorldVfxSortUtility.CalculateSortingOrder(
            y + entry.proxySortingWorldYOffset,
            entry.proxyYMultiplier,
            entry.proxySortingOrderOffset);

        for (int i = 0; i < renderers.Length; i++)
        {
            int prefabOrderOffset = renderers[i].sortingOrder;

            if (!string.IsNullOrWhiteSpace(entry.proxySortingLayerName))
                renderers[i].sortingLayerName = entry.proxySortingLayerName;

            renderers[i].sortingOrder = baseOrder + prefabOrderOffset;
        }
    }

    private Transform GetVfxSpawnTransform()
    {
        return vfxSpawnPoint != null ? vfxSpawnPoint : transform;
    }

    private void ApplyVfxFlip(GameObject vfx, VfxFlipType flipType, bool? facesLeft = null)
    {
        if (vfx == null || !(facesLeft ?? ShouldFlipVfx()))
            return;

        if (flipVfxLocalPositionX)
            FlipLocalPositionX(vfx.transform);

        switch (flipType)
        {
            case VfxFlipType.None:
                if (flipVfxScaleXWhenFlipTypeNone)
                    FlipLocalScaleX(vfx.transform);
                break;

            case VfxFlipType.RotationY180:
            case VfxFlipType.RotationY180AndViewFlipX:
                AddLocalRotationY(vfx.transform, 180f);
                if (flipType == VfxFlipType.RotationY180AndViewFlipX)
                {
                    // View-aligned particles keep their camera-facing shape when the emitter turns.
                    foreach (var particle in vfx.GetComponentsInChildren<ParticleSystemRenderer>(true))
                    {
                        if (particle.alignment != ParticleSystemRenderSpace.View)
                            continue;

                        if (particle.renderMode == ParticleSystemRenderMode.Mesh)
                        {
                            // mesh_X has its own animated rotation. Rotate its basis, not its UVs.
                            particle.alignment = ParticleSystemRenderSpace.Local;
                            Camera camera = Camera.main;
                            if (camera != null && particle.transform != vfx.transform)
                                particle.transform.rotation = camera.transform.rotation * Quaternion.Euler(0f, 180f, 0f);
                            continue;
                        }

                        Vector3 flip = particle.flip;
                        flip.x = 1f - flip.x;
                        particle.flip = flip;
                    }
                }
                break;

            case VfxFlipType.ParticleRendererFlipY:
                FlipParticleRendererY(vfx);
                break;
        }
    }

    private void FlipLocalPositionX(Transform target)
    {
        Vector3 pos = target.localPosition;
        pos.x *= -1f;
        target.localPosition = pos;
    }

    private void FlipLocalScaleX(Transform target)
    {
        if (target == null)
            return;

        Vector3 scale = target.localScale;
        scale.x *= -1f;
        target.localScale = scale;
    }

    private void AddLocalRotationY(Transform target, float amount)
    {
        Vector3 euler = target.localEulerAngles;
        euler.y += amount;
        target.localEulerAngles = euler;
    }

    private void FlipParticleRendererY(GameObject vfx)
    {
        ParticleSystemRenderer[] renderers =
            vfx.GetComponentsInChildren<ParticleSystemRenderer>(true);

        for (int i = 0; i < renderers.Length; i++)
        {
            Vector3 flip = renderers[i].flip;
            flip.y = 1f - flip.y;
            renderers[i].flip = flip;
        }
    }
    private void InitializeHitFlash()
    {
        hitFlashPropertyId = Shader.PropertyToID(
            string.IsNullOrWhiteSpace(hitFlashPropertyName) ? "_HitFlash" : hitFlashPropertyName);

        if (autoFindHitFlashRenderers && (hitFlashRenderers == null || hitFlashRenderers.Length == 0))
            hitFlashRenderers = GetComponentsInChildren<SpriteRenderer>(true);

        hitFlashPropertyBlock ??= new MaterialPropertyBlock();
        SetHitFlash(defaultHitFlashValue);
    }

    private void TriggerHitFlash(float value, float duration)
    {
        if (hitFlashCoroutine != null)
        {
            StopCoroutine(hitFlashCoroutine);
            hitFlashCoroutine = null;
        }

        SetHitFlash(value);

        if (duration <= 0f)
        {
            SetHitFlash(defaultHitFlashValue);
            return;
        }

        hitFlashCoroutine = StartCoroutine(HitFlashRoutine(duration));
    }

    private IEnumerator HitFlashRoutine(float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        SetHitFlash(defaultHitFlashValue);
        hitFlashCoroutine = null;
    }

    private void SetHitFlash(float value)
    {
        if (hitFlashRenderers == null || hitFlashRenderers.Length == 0)
        {
            if (!autoFindHitFlashRenderers)
                return;

            hitFlashRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        }

        if (hitFlashPropertyBlock == null)
            hitFlashPropertyBlock = new MaterialPropertyBlock();

        if (hitFlashPropertyId == 0)
        {
            hitFlashPropertyId = Shader.PropertyToID(
                string.IsNullOrWhiteSpace(hitFlashPropertyName) ? "_HitFlash" : hitFlashPropertyName);
        }

        float clampedValue = Mathf.Clamp01(value);

        for (int i = 0; i < hitFlashRenderers.Length; i++)
        {
            SpriteRenderer spriteRenderer = hitFlashRenderers[i];
            if (spriteRenderer == null)
                continue;

            spriteRenderer.GetPropertyBlock(hitFlashPropertyBlock);
            hitFlashPropertyBlock.SetFloat(hitFlashPropertyId, clampedValue);
            spriteRenderer.SetPropertyBlock(hitFlashPropertyBlock);
            hitFlashPropertyBlock.Clear();
        }
    }

    private void ApplyPresentationPlaybackSpeed()
    {
        if (EnsureAnimator())
        {
            BattleConsecutiveActionPresentationContext.ApplyAnimatorSpeed(
                animator,
                playbackSpeedMultiplier);
        }
    }

    private void RestoreIdlePlaybackSpeed()
    {
        if (EnsureAnimator())
            animator.speed = 1f;
    }

    private void PlayState(string stateName)
    {
        stateName = ResolveRuntimeStateName(stateName);

        if (!TryResolveAnimatorStateName(stateName, out string resolvedStateName))
            return;

        PlayAnimatorState(resolvedStateName);
    }

    private void PlayOptionalState(string stateName)
    {
        stateName = ResolveRuntimeStateName(stateName);

        if (!TryResolveAnimatorStateName(stateName, out string resolvedStateName))
            return;

        PlayAnimatorState(resolvedStateName);
    }

    private bool CanPlayOptionalState(string stateName)
    {
        return TryResolveAnimatorStateName(ResolveRuntimeStateName(stateName), out _);
    }

    private string ResolveRuntimeStateName(string stateName)
    {
        string monsterId = GetComponent<MonsterUnit>()?.RuntimeData?.MonsterId;
        if (monsterId != BossPhaseTransition.PhaseTwoMonsterId &&
            monsterId != BossPhaseTransition.LycanPhaseTwoMonsterId)
        {
            return stateName;
        }

        string phaseTwoStateName =
            BossPhaseTransition.ResolvePhaseTwoAnimationState(stateName);

        return TryResolveAnimatorStateName(phaseTwoStateName, out _)
            ? phaseTwoStateName
            : stateName;
    }

    /// <summary>
    /// 지정한 애니메이터 상태가 실제 컨트롤러에 존재하는지 확인합니다.
    /// 로비 프리뷰처럼 전투용 상태가 없는 Animator에서는 재생을 건너뛰어
    /// Animator.GotoState 경고가 발생하지 않도록 합니다.
    /// </summary>
    private bool TryResolveAnimatorStateName(string stateName, out string resolvedStateName)
    {
        resolvedStateName = null;

        if (!EnsureAnimator())
            return false;

        if (string.IsNullOrWhiteSpace(stateName))
            return false;

        if (animator.runtimeAnimatorController == null)
            return false;

        if (animatorLayer < 0 || animatorLayer >= animator.layerCount)
            return false;

        int shortStateHash = Animator.StringToHash(stateName);
        if (animator.HasState(animatorLayer, shortStateHash))
        {
            resolvedStateName = stateName;
            return true;
        }

        string layerName = animator.GetLayerName(animatorLayer);
        if (string.IsNullOrWhiteSpace(layerName))
            return false;

        string fullStateName = $"{layerName}.{stateName}";
        int fullStateHash = Animator.StringToHash(fullStateName);
        if (!animator.HasState(animatorLayer, fullStateHash))
            return false;

        resolvedStateName = fullStateName;
        return true;
    }

    private void PlayAnimatorState(string stateName)
    {
        if (crossFadeDuration > 0f)
            animator.CrossFadeInFixedTime(stateName, crossFadeDuration, animatorLayer, 0f);
        else
            animator.Play(stateName, animatorLayer, 0f);

        if (forceAnimatorUpdate)
            animator.Update(0f);
    }

    private bool EnsureAnimator()
    {
        FindAnimatorIfNeeded();
        return animator != null;
    }

    private void FindAnimatorIfNeeded()
    {
        if (animator != null)
            return;

        if (!autoFindAnimatorInChildren)
            return;

        animator = GetComponentInChildren<Animator>(true);
    }

    private void FindFacingIfNeeded()
    {
        if (unitFacing != null)
            return;

        if (!autoFindFacing)
            return;

        unitFacing = GetComponent<BattleUnitFacing>();

        if (unitFacing != null)
            return;

        unitFacing = GetComponentInParent<BattleUnitFacing>();

        if (unitFacing != null)
            return;

        unitFacing = GetComponentInChildren<BattleUnitFacing>(true);
    }

    private bool ShouldFlipVfx()
    {
        FindFacingIfNeeded();

        if (unitFacing == null)
            return false;

        return !unitFacing.IsFacingRight;
    }

    public void PlayAttackAction(int attackIndex)
    {
        PlayAttackAction(attackIndex, null);
    }

    private void PlayAttackAction(
        int attackIndex,
        System.Action onActionStart,
        bool playPrepare = true)
    {
        currentAttackIndex = Mathf.Clamp(attackIndex, 1, 3);
        PlayCurrentAttackAction(onActionStart, playPrepare);
    }
}
