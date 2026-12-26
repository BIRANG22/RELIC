using System.Collections;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays each executed player/monster action under Effect_Info.
/// Attach this component to Effect_Info and assign the BattleEffectInfo prefab.
/// </summary>
public sealed class BattleEffectInfoFeed : MonoBehaviour
{
    [Header("Prefab / Parent")]
    [SerializeField] private GameObject battleEffectInfoPrefab;
    [SerializeField] private Transform contentRoot;
    [SerializeField] private BattleLogPanelUI battleLog;

    [Header("Lifetime")]
    [SerializeField, Min(0.1f)] private float displaySeconds = 2f;
    [SerializeField, Min(1)] private int maxVisibleEntries = 12;

    [Header("Slide / Fade Animation")]
    [SerializeField, Min(0f)] private float enterDuration = 0.2f;
    [SerializeField, Min(0f)] private float exitDuration = 0.2f;
    [SerializeField, Min(0f)] private float enterOffsetY = 35f;
    [SerializeField, Min(0f)] private float exitOffsetY = 35f;

    [Header("Sequential Entry")]
    [SerializeField, Min(0f)] private float entryInterval = 0.15f;

    [Header("Fallback Icons")]
    [SerializeField] private Sprite moveIcon;
    [SerializeField] private Sprite flipIcon;

    [Header("Collision Icon")]
    [SerializeField] private Sprite collisionIcon;

    [Header("Special Line Colors")]
    [SerializeField] private Color collisionLineColor = new Color32(0xDF, 0x4D, 0x56, 0xFF);
    [SerializeField] private Color runeLineColor = new Color32(0x0A, 0x46, 0x9E, 0xFF);
    [SerializeField] private Color relicLineColor = new Color32(0x0A, 0x46, 0x9E, 0xFF);

    [Header("Turn Start Icon")]
    [SerializeField] private Sprite turnStartIcon;

    // Priority: rune (0), relic (1), other notifications (2).
    private readonly System.Collections.Generic.List<(string Label, Sprite Icon, bool Enemy,
        bool DefaultLine, int Priority, int Turn, BattleLogDetail Detail, System.Action Callback)> queuedEntries = new();
    private BattleLogDetail currentAction;
    private BattleLogDetail initialPassive;

    private Coroutine queueRoutine;
    private int activeEntryCount;
    private float nextEntryTime;
    [SerializeField, Min(0f)] private float equipmentBatchWindow = 0.2f;

    private readonly System.Collections.Generic.Dictionary<string, int> explicitStatusAmounts = new();
    private readonly System.Collections.Generic.HashSet<(string Owner, string Relic)> damageRelicIcons = new();
    private int damageRelicIconFrame = -1;
    private static BattleEffectInfoFeed instance;
    private static bool deferInitialEffects;
    private static bool capturePassiveEffects;
    private static readonly System.Collections.Generic.List<System.Action> pendingInitialActions = new();
    private static readonly System.Collections.Generic.List<int> pendingInitialPriorities = new System.Collections.Generic.List<int>();
    private static readonly System.Collections.Generic.List<(string Label, Sprite Icon, bool Enemy, BattleLogDetail Detail)> pendingInitialEffects = new();

    public static void ScheduleInitialPassive(SkillMasterData skill, System.Action apply)
    {
        if (apply == null) return;
        BattleEffectInfoFeed feed = FindFeed();
        if (feed == null || skill == null)
        {
            apply();
            return;
        }
        Sprite icon = skill.Icon;
        DataManager manager = DataManager.Instance;
        if (icon == null && manager?.SkillIconDatabase != null)
            manager.SkillIconDatabase.TryGetIcon(skill.SkillId, out icon);
        string label = GameDataLocalization.SkillName(skill);
        var detail = new BattleLogDetail(BattleLogDetail.Character(skill.CharacterId), skill.CharacterId);
        void ApplyPassive()
        {
            feed.initialPassive = detail;
            try { apply(); }
            finally { feed.initialPassive = null; }
        }
        if (deferInitialEffects)
        {
            pendingInitialEffects.Add((label, icon, false, detail));
            pendingInitialPriorities.Add(2);
            pendingInitialActions.Add(ApplyPassive);
        }
        else
            feed.SpawnWithCallback(label, icon, false, 2, ApplyPassive, detail);
    }

    private void SpawnWithCallback(string label, Sprite icon, bool enemy, int priority, System.Action callback, BattleLogDetail detail)
    {
        if (battleEffectInfoPrefab == null)
        {
            callback?.Invoke();
            return;
        }
        queuedEntries.Add((label, icon, enemy, false, priority, 0, detail, callback));
        if (queueRoutine == null && isActiveAndEnabled)
            queueRoutine = StartCoroutine(ProcessEntryQueue());
    }

    public static void BeginPassiveCapture() { capturePassiveEffects = true; }
    public static void EndPassiveCapture() { capturePassiveEffects = false; }

    // Use the originating skill rather than the status-effect icon/name.
    internal static void ShowPassiveGain(SkillMasterData skill, int amount, string owner, string effect, BattleLogDetail targets = null, bool enemies = false)
    {
        if (skill == null || amount <= 0) return;
        BattleEffectInfoFeed feed = FindFeed();
        if (feed == null) return;
        Sprite icon = skill.Icon;
        DataManager manager = DataManager.Instance;
        if (icon == null && manager != null && manager.SkillIconDatabase != null)
            manager.SkillIconDatabase.TryGetIcon(skill.SkillId, out icon);
        if (feed.initialPassive == null && !capturePassiveEffects) return;
        var detail = feed.initialPassive ?? new BattleLogDetail(BattleLogDetail.Character(owner), owner);
        if (targets != null) detail.Merge(targets);
        else detail.Add(owner, "", BattleLogDetail.Effect(effect, amount));
        if (feed.initialPassive == null && capturePassiveEffects)
            feed.Spawn(GameDataLocalization.SkillName(skill), icon, enemies, detail: detail);
    }

    public static void ShowHealthRecovery(int amount, Component target)
    {
        if (amount <= 0) return;
        BattleEffectInfoFeed feed = FindFeed();
        Report(target, "회복", amount);
        var monster = (target as Relic.Gameplay.Monster.MonsterUnit)?.RuntimeData;
        var detail = new BattleLogDetail(monster?.GetDisplayName() ?? BattleLogDetail.Character((target as BattleCharacter)?.RuntimeData?.CharacterId));
        detail.Add(null, "", BattleLogDetail.Effect("회복", amount));
        if (feed != null)
            feed.Spawn(GameLocalization.Get("battle.effect_info.health_recovery", "생명력 회복"), feed.healthRecoveryIcon, detail: detail);
    }

    public static void BeginInitialEffects()
    {
        var feed = FindFeed();
        if (feed != null)
        {
            feed.currentAction = null;
            feed.movedThisTurn.Clear();
            if (feed.battleLog != null) feed.battleLog.ResetBattle();
        }
        shownEnemyRelicsByTurn.Clear();
        suppressedEquipmentStatuses.Clear();
        pendingInitialEffects.Clear();
        pendingInitialPriorities.Clear();
        pendingInitialActions.Clear();
        deferInitialEffects = true;
    }

    // Show initial passive/equipment effects after the battle-start intro, before reservation.
    public static IEnumerator FlushInitialEffectsAndWait()
    {
        deferInitialEffects = false;
        BattleEffectInfoFeed feed = FindFeed();
        int count = pendingInitialEffects.Count;
        if (feed != null)
        {
            // Preserve order within a category: rune activations first, then relics,
            // then other turn-start effects. Do not change their actual application order.
            for (int priority = 0; priority <= 4; priority++)
            {
                for (int i = 0; i < count; i++)
                {
                    if (pendingInitialPriorities[i] != priority) continue;
                    var entry = pendingInitialEffects[i];
                    System.Action callback = i < pendingInitialActions.Count ? pendingInitialActions[i] : null;
                    if (callback != null)
                        feed.SpawnWithCallback(entry.Label, entry.Icon, entry.Enemy, priority, callback, entry.Detail);
                    else
                        feed.Spawn(entry.Label, entry.Icon, entry.Enemy, false, priority, detail: entry.Detail);
                }
            }
        }
        pendingInitialEffects.Clear();
        pendingInitialPriorities.Clear();
        pendingInitialActions.Clear();
        if (feed != null && count > 0)
        {
            // Wait for all queued introductions AND their exit animations.
            while (feed.queuedEntries.Count > 0 || feed.activeEntryCount > 0)
                yield return null;
        }
    }

    private void Awake()
    {
        instance = this;
        if (contentRoot == null) contentRoot = transform;
    }

    private void OnEnable()
    {
        BattleRelicEffectEvents.Applied += ShowRelicResult;
        BattleResultChecker.BattleFinished += FinishBattleLog;
    }

    private void FinishBattleLog()
    {
        if (battleLog == null || battleLog.HasCompletedBattle) return;
        try
        {
            // Keep pending popups and their callbacks intact. The closed log ignores replay.
            foreach (var entry in queuedEntries)
            {
                Color? line = entry.DefaultLine || entry.Priority == 4 ? (Color?)null
                    : entry.Priority == 0 ? runeLineColor : entry.Priority == 1 ? relicLineColor
                    : entry.Priority == 3 ? collisionLineColor : entry.Enemy ? EnemyLineColor : AllyLineColor;
                battleLog.Append(entry.Turn, entry.Label, entry.Icon,
                    entry.Priority == 4 ? erosionDamageIconColor : Color.white, line, entry.Detail);
            }
            battleLog.FinishBattle();
        }
        catch (System.Exception ex) { Debug.LogException(ex, battleLog); }
    }

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<object,
        System.Collections.Generic.Dictionary<(string, string), BattleLogDetail>> relicDetails = new();

    private BattleLogDetail CollectRelicResult(BattleRelicEffectResult result, RelicData relic)
    {
        var activation = BattleRelicEffectEvents.CurrentActivation;
        var entries = activation == null ? null : relicDetails.GetOrCreateValue(activation);
        var key = (result.OwnerCharacterId, result.RelicId);
        if (entries == null || !entries.TryGetValue(key, out var detail))
        {
            detail = new BattleLogDetail(BattleLogDetail.Character(result.OwnerCharacterId), result.OwnerCharacterId);
            if (entries != null) entries[key] = detail;
            if (result.Enemy)
            {
                int living = 0;
                foreach (var monster in Object.FindObjectsByType<Relic.Gameplay.Monster.MonsterUnit>(FindObjectsSortMode.None))
                    if (monster.RuntimeData != null && !monster.RuntimeData.IsDead) living++;
                if (living > 1 || relic.EffectIds?.Contains("All_Enemy") == true)
                    detail.Group(living, true);
            }
        }
        detail.Add(result.TargetId, BattleLogDetail.Unit(result.TargetId, result.Enemy),
            RelicResultText(relic, result));
        return detail;
    }

    private static string RelicResultText(RelicData relic, BattleRelicEffectResult result)
    {
        if (result.EffectId == BattleEquipmentEffectService.FirstMoveFree)
            return GameLocalization.Get("battle.log.first_move_free", "첫 이동 마나 소모 없음");
        if (result.EffectId == BattleEquipmentEffectService.ExclusiveFreeMove)
            return GameLocalization.Get("battle.log.free_move", "이동 마나 소모 없음");
        if (result.EffectId == BattleEquipmentEffectService.FlatDamageReduction)
            return GameLocalization.Get("battle.log.damage_reduced", "받는 피해 감소") +
                $" <color=#FFC978>{result.SourceContribution}</color>";
        if (result.EffectId == BattleEquipmentEffectService.Slot3Repeat)
            return GameLocalization.Get("battle.log.repeat", "추가 발동") +
                $" <color=#FFC978>{result.SourceContribution}</color>";
        var effect = DataManager.Instance?.EffectDatabase?.Get(result.EffectId);
        if (effect != null && (effect.Name == relic.Name ||
            GameDataLocalization.EffectName(effect) == GameDataLocalization.RelicName(relic)))
            return GameLocalization.Get("battle.log.triggered", "발동");
        if (effect != null && result.EffectId is "E_Forced_Move_Immune" or "E_Crash_Damage_Immune" or
            "E_Grid_Effect_Immune" or "E_Healing_Blocked")
            return GameDataLocalization.EffectName(effect);
        return BattleLogDetail.Effect(result.EffectId, result.SourceContribution);
    }

    private readonly System.Collections.Generic.HashSet<string> movedThisTurn = new();

    internal static void LogExtraMove(MonsterRuntimeData unit)
    {
        if (instance == null || unit == null || instance.movedThisTurn.Add(unit.RuntimeId)) return;
        foreach (var status in unit.StatusEffects)
        {
            if (status == null || status.EffectId is not ("E_DoubleMove" or "E_Frenzy")) continue;
            LogMonsterTrait(unit, status.EffectId, GameLocalization.Get("common.move", "이동"));
            break;
        }
    }

    internal static void LogMonsterTrait(MonsterRuntimeData unit, string effectId,
        string result = null, string gridEffect = null, BattleLogDetail targets = null)
    {
        try
        {
            var feed = FindFeed();
            if (unit == null || feed == null || feed.battleLog == null) return;
            var data = DataManager.Instance;
            var effect = data?.EffectDatabase?.Get(effectId);
            if (effect == null) return;
            Sprite icon = null;
            data.StatusEffectIconDatabase?.TryGetIcon(effectId, out icon);
            var detail = targets ?? new BattleLogDetail(unit.GetDisplayName(), unit.RuntimeId);
            if (targets == null)
            {
                if (gridEffect != null && data.GridEffectDatabase?.Get(gridEffect) is GridEffectData grid)
                    result = GameDataLocalization.GridEffectName(grid);
                detail.Add(unit.RuntimeId, "", result ?? GameLocalization.Get("battle.log.triggered", "발동"));
            }
            feed.AppendEffectLog(GameDataLocalization.EffectName(effect), icon, true, detail);
        }
        catch (System.Exception ex) { Debug.LogException(ex); }
    }

    internal static System.IDisposable BeginTrait(MonsterRuntimeData source, string effectId)
    {
        var feed = FindFeed();
        if (feed == null || source == null) return null;
        var detail = new BattleLogDetail(source.GetDisplayName(), source.RuntimeId);
        LogMonsterTrait(source, effectId, targets: detail);
        return new ActionScope(feed, detail, false);
    }

    private const int EffectLogOnly = 5;

    private void AppendEffectLog(string label, Sprite icon, bool enemy, BattleLogDetail detail)
    {
        // Log triggered effects after their source without delaying the popup queue.
        if (queuedEntries.Count > 0)
            queuedEntries.Add((label, icon, enemy, false, EffectLogOnly, 0, detail, null));
        else
            battleLog.Append(0, label, icon, Color.white, enemy ? EnemyLineColor : AllyLineColor, detail);
    }

    internal static BattleLogDetail LogConsumedEffect(string characterId, string effectId, int consumed)
    {
        var feed = instance;
        if (feed == null || feed.battleLog == null || consumed <= 0) return null;
        try
        {
            var data = DataManager.Instance;
            var effect = data?.EffectDatabase?.Get(effectId);
            if (effect == null) return null;
            Sprite icon = null;
            data.StatusEffectIconDatabase?.TryGetIcon(effectId, out icon);
            var detail = new BattleLogDetail(BattleLogDetail.Character(characterId) +
                $" <color=#FFC978>(-{consumed})</color>", characterId);
            feed.AppendEffectLog(GameDataLocalization.EffectName(effect), icon, false, detail);
            return detail;
        }
        catch (System.Exception ex) { Debug.LogException(ex, feed); return null; }
    }

    internal static void LogConsumable(CompoundData item, BattleLogDetail detail)
    {
        var feed = FindFeed();
        if (feed == null || feed.battleLog == null) return;
        Sprite icon = null;
        DataManager.Instance?.RelicIconDatabase?.TryGetIcon(item.CompoundId, out icon);
        feed.battleLog.Append(0, GameDataLocalization.CompoundName(item), icon, Color.white, AllyLineColor, detail);
    }

    private void ShowRelicResult(BattleRelicEffectResult result)
    {
        var manager = DataManager.Instance;
        if (manager?.RelicDatabase == null ||
            !manager.RelicDatabase.TryGet(result.RelicId, out RelicData relic)) return;
        Sprite icon = null;
        manager.RelicIconDatabase?.TryGetIcon(result.RelicId, out icon);
        string statusKey = result.TargetId + "|" + result.EffectId;
        explicitStatusAmounts.TryGetValue(statusKey, out int alreadyReported);
        explicitStatusAmounts[statusKey] = RuneEffectRules.SaturatingAdd(alreadyReported, Mathf.Max(0, result.SourceContribution));
        string label = GameDataLocalization.RelicName(relic);
        var detail = CollectRelicResult(result, relic);
        bool damageRelic = IsDamageRelic(result.EffectId);
        // Keep per-effect status accounting above and numeric/icon callbacks below intact.
        bool nameOnly = !damageRelic && result.EffectId != "ManaRecovery" &&
            result.EffectId != BattleEquipmentEffectService.StartHalfKarma;
        if (nameOnly && !BattleRelicEffectEvents.TryClaimTargetLabel(this, result))
            return;

        System.Action showWorld = () =>
        {
            if (damageRelic)
            {
                ShowDamageRelicIcon(result, icon);
                return;
            }

            // Mana changes already enter the unit popup queue at the point of recovery.
            if (result.EffectId == "ManaRecovery")
                return;

            if (result.EffectId == BattleEquipmentEffectService.StartHalfKarma)
            {
                BattleDamageTextPopupUI.ShowKarmaRecovery(result.TargetId,
                    result.Amount / (float)KarmaFixedPoint.UnitsPerDisplayValue);
                return;
            }

            Transform target = null;
            if (result.Enemy)
            {
                foreach (var unit in Object.FindObjectsByType<Relic.Gameplay.Monster.MonsterUnit>(FindObjectsSortMode.None))
                    if (unit.RuntimeData?.RuntimeId == result.TargetId) { target = unit.transform; break; }
            }
            else
            {
                foreach (var unit in Object.FindObjectsByType<BattleCharacter>(FindObjectsSortMode.None))
                    if (unit.RuntimeData?.CharacterId == result.TargetId) { target = unit.transform; break; }
            }
            if (target != null) BattleSkillTextPopupUI.Show(target, label);
        };
        if (!BattleRelicEffectEvents.TryQueuePresentation(this, result, showWorld, out var play))
            return;
        if (deferInitialEffects)
        {
            pendingInitialEffects.Add((label, icon, result.Enemy, detail));
            pendingInitialPriorities.Add(1);
            pendingInitialActions.Add(play);
        }
        else if (damageRelic)
        {
            play();
            Spawn(label, icon, result.Enemy, false, 1, detail: detail);
        }
        else SpawnWithCallback(label, icon, result.Enemy, 1, play, detail);
    }

    private static bool IsDamageRelic(string effectId) =>
        effectId is "DamageBonus" or "E_Strike" or "E_Pierce" or
            "E_Turn_Start_Boost_If_One_Attack_Command" or
            "E_Turn_Start_Boost_If_Attack_Command_Count_At_Least";

    private void ShowDamageRelicIcon(BattleRelicEffectResult result, Sprite icon)
    {
        if (icon == null || string.IsNullOrEmpty(result.OwnerCharacterId))
            return;

        if (damageRelicIconFrame != Time.frameCount)
        {
            damageRelicIcons.Clear();
            damageRelicIconFrame = Time.frameCount;
        }

        if (damageRelicIcons.Add((result.OwnerCharacterId, result.RelicId)))
            BattleDamageTextPopupUI.ShowRelicActivation(result.OwnerCharacterId, icon);
    }

    private void OnDisable()
    {
        BattleResultChecker.BattleFinished -= FinishBattleLog;
        BattleRelicEffectEvents.Applied -= ShowRelicResult;
        explicitStatusAmounts.Clear();
        queuedEntries.Clear();
        currentAction = null;
        queueRoutine = null;
        activeEntryCount = 0;
        nextEntryTime = 0f;
    }

    private void OnDestroy()
    {
        queuedEntries.Clear();
        currentAction = null;
        if (instance == this) instance = null;
    }

    private static BattleEffectInfoFeed FindFeed()
    {
        if (instance != null) return instance;
        BattleEffectInfoFeed[] feeds = Object.FindObjectsByType<BattleEffectInfoFeed>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < feeds.Length; i++)
        {
            if (feeds[i] != null && feeds[i].gameObject.scene.IsValid())
            {
                instance = feeds[i];
                return instance;
            }
        }
        return null;
    }

    // Unity interleaves simultaneous commands and their nested coroutines on the same thread.
    // Restore the previous log context before yielding control, including on exceptions.
    internal static IEnumerator TrackAction(IEnumerator routine, BattleLogDetail context = null)
    {
        while (routine != null)
        {
            var feed = instance;
            var previous = feed != null ? feed.currentAction : null;
            object step;
            try
            {
                if (feed != null) feed.currentAction = context;
                if (!routine.MoveNext()) yield break;
                step = routine.Current;
                if (feed != null) context = feed.currentAction;
            }
            finally
            {
                if (feed != null) feed.currentAction = previous;
            }
            yield return step is IEnumerator nested && !(step is CustomYieldInstruction)
                ? TrackAction(nested, context) : step;
        }
    }

    private sealed class ActionScope : System.IDisposable
    {
        private readonly BattleEffectInfoFeed feed;
        private readonly BattleLogDetail parent;
        private readonly BattleLogDetail detail;
        private readonly bool attack;

        internal ActionScope(BattleEffectInfoFeed feed, BattleLogDetail detail, bool attack)
        {
            this.feed = feed;
            parent = feed.currentAction;
            feed.currentAction = this.detail = detail;
            this.attack = attack;
        }

        public void Dispose()
        {
            if (feed == null || feed.currentAction != detail) return;
            feed.currentAction = parent;
            if (attack) detail.FinishAttack();
        }
    }

    internal static BattleLogDetail ActiveResult => instance != null ? instance.currentAction : null;

    internal static void Report(Component unit, string effect, int amount, int armorLost = 0)
    {
        if (instance == null || instance.currentAction == null || unit == null) return;
        var player = (unit as BattleCharacter)?.RuntimeData;
        var monster = (unit as Relic.Gameplay.Monster.MonsterUnit)?.RuntimeData;
        if (player == null && monster == null) return;
        if (player != null && effect == "피해" && instance.currentAction.ResistanceSource is MonsterRuntimeData source)
        {
            instance.currentAction.ResistanceSource = null;
            if (BattleDamageModifierUtility.GetResistanceBonus(source) > 0)
                LogMonsterTrait(source, "E_Resistance");
        }
        string id = player?.CharacterId ?? monster.RuntimeId;
        string target = monster?.GetDisplayName() ?? BattleLogDetail.Character(id);
        string result = BattleLogDetail.Effect(effect, amount);
        if (armorLost > 0)
            result = BattleLogDetail.Effect("E_Armor", -armorLost) + ", " + result;
        instance.currentAction.Add(id, target, result, effect == "피해");
    }

    internal static void LogGridDamage(Component unit, string gridId, int hpLost, int armorLost)
    {
        if (string.IsNullOrEmpty(gridId) || (hpLost <= 0 && armorLost <= 0)) return;
        var feed = FindFeed();
        if (feed == null || feed.battleLog == null) return;
        try
        {
            var data = DataManager.Instance;
            var grid = data?.GridEffectDatabase?.Get(gridId);
            if (grid == null) return;
            var monster = (unit as Relic.Gameplay.Monster.MonsterUnit)?.RuntimeData;
            var player = (unit as BattleCharacter)?.RuntimeData;
            string target = monster?.GetDisplayName() ?? BattleLogDetail.Character(player?.CharacterId);
            var detail = new BattleLogDetail(target);
            string damage = BattleLogDetail.Effect("피해", hpLost);
            if (armorLost > 0)
                damage = BattleLogDetail.Effect("E_Armor", -armorLost) + ", " + damage;
            detail.Add(null, "", damage, true);

            Sprite icon = null;
            if (gridId == "GR_Residue")
                data.StatusEffectIconDatabase?.TryGetIcon("E_Trail", out icon);
            if (icon == null && data.GridEffectSpriteDatabase != null &&
                data.GridEffectSpriteDatabase.TryGetPrefab(gridId, out var prefab) && prefab != null)
                icon = prefab.GetComponentInChildren<SpriteRenderer>(true)?.sprite;
            feed.AppendEffectLog(GameDataLocalization.GridEffectName(grid), icon, monster != null, detail);
        }
        catch (System.Exception ex) { Debug.LogException(ex, feed); }
    }

    internal static void ReportPeriodic(Component unit, string effectId, int damage)
    {
        var feed = instance;
        if (feed == null || feed.battleLog == null || damage <= 0) return;
        var monster = (unit as Relic.Gameplay.Monster.MonsterUnit)?.RuntimeData;
        var player = (unit as BattleCharacter)?.RuntimeData;
        string target = monster?.GetDisplayName() ?? BattleLogDetail.Character(player?.CharacterId);
        var detail = new BattleLogDetail(target);
        detail.Add(null, "", BattleLogDetail.Effect("피해", damage), true);
        var manager = DataManager.Instance;
        if (manager?.EffectDatabase == null || !manager.EffectDatabase.TryGet(effectId, out var effect) || effect == null) return;
        Sprite icon = null;
        manager.StatusEffectIconDatabase?.TryGetIcon(effectId, out icon);
        try { feed.battleLog.Append(0, GameDataLocalization.EffectName(effect), icon, Color.white,
            monster != null ? EnemyLineColor : AllyLineColor, detail); }
        catch (System.Exception ex) { Debug.LogException(ex, feed); }
    }

    public static System.IDisposable ShowPlayer(PlayerReservedCommand command)
    {
        if (command == null) return null;
        BattleEffectInfoFeed feed = FindFeed();
        if (feed == null) return null;

        var detail = new BattleLogDetail(BattleLogDetail.Character(command.CharacterId), command.CharacterId);
        // Facing flip is a separate action, even when its move index is populated.
        if (command.IsFacingFlipCommand)
        {
            Sprite flipActionIcon = feed.flipIcon;
            if (flipActionIcon == null && DataManager.Instance != null && DataManager.Instance.ActionTypeIconDatabase != null)
                DataManager.Instance.ActionTypeIconDatabase.TryGetIcon("Flip", out flipActionIcon);
            feed.Spawn(GameLocalization.Get("battle.action.flip.name", "전환"), flipActionIcon, detail: detail);
            return null;
        }

        bool move = command.ReservedMoveGridIndex >= 0;
        if (move)
        {
            feed.Spawn(GameLocalization.Get("common.move", "이동"), feed.GetMoveIcon(), detail: detail);
            return null;
        }

        SkillMasterData skill = command.SkillData;
        if (skill == null) return null;
        Sprite icon = skill.Icon;
        if (icon == null && DataManager.Instance != null &&
            DataManager.Instance.SkillIconDatabase != null)
            DataManager.Instance.SkillIconDatabase.TryGetIcon(skill.SkillId, out icon);

        string label = GameDataLocalization.SkillName(skill);

        feed.Spawn(label, icon, detail: detail);
        return new ActionScope(feed, detail, skill.TimelineNotation == TimelineActionType.Attack || skill.SkillType == SkillType.Attack);
    }

    public static System.IDisposable ShowMonster(MonsterReservedCommand command)
    {
        if (command == null || command.SkillData == null) return null;
        BattleEffectInfoFeed feed = FindFeed();
        if (feed == null) return null;

        MonsterSkillData skill = command.SkillData;
        bool move = skill.TimelineNotation == TimelineActionType.Move ||
                    string.Equals(skill.SkillType, "??", System.StringComparison.OrdinalIgnoreCase);
        Sprite icon = null;
        DataManager dataManager = DataManager.Instance;
        if (dataManager != null && dataManager.MonsterSkillIconDatabase != null)
            dataManager.MonsterSkillIconDatabase.TryGetSkillIcon(skill.SkillId, skill.SkillIcon, out icon);
        if (icon == null && dataManager != null && dataManager.ActionTypeIconDatabase != null)
            dataManager.ActionTypeIconDatabase.TryGetIcon(skill.TimelineNotation.ToString(), out icon);
        if (move && icon == null) icon = feed.GetMoveIcon();

        string label = move
            ? GameLocalization.Get("common.move", "이동")
            : GameDataLocalization.MonsterSkillName(skill);
        var detail = new BattleLogDetail(command.UserRuntime.GetDisplayName(), command.UserRuntime.RuntimeId);
        if (skill.TimelineNotation == TimelineActionType.Attack)
            detail.ResistanceSource = command.UserRuntime;
        feed.Spawn(label, icon, true, detail: detail);
        return new ActionScope(feed, detail, skill.TimelineNotation == TimelineActionType.Attack);
    }

    [Header("Recovery Icons")]
    [SerializeField] private Sprite manaRecoveryIcon;
    [SerializeField] private Sprite karmaRecoveryIcon;
    [SerializeField] private Sprite healthRecoveryIcon;

    [Header("Erosion Damage Icon")]
    [SerializeField] private Sprite erosionDamageIcon;
    [SerializeField] private Color erosionDamageIconColor = new Color32(0x9F, 0x2B, 0x2B, 0xFF);

    public static void ShowTurnRecovery(bool mana, int amount, bool party)
    {
        if (amount <= 0) return;
        BattleEffectInfoFeed feed = FindFeed();
        if (feed == null) return;
        string label = mana
            ? GameLocalization.Get("battle.effect_info.mana_recovery", "마나 회복")
            : party
                ? GameLocalization.Get("battle.effect_info.party_karma_recovery", "파티 카르마 회복")
                : GameLocalization.Get("battle.effect_info.karma_recovery", "카르마 회복");
        var detail = new BattleLogDetail(party ? GameLocalization.Get("battle.log.all_allies", "모든 아군") : "");
        detail.Add(null, "", BattleLogDetail.Effect("회복", amount));
        feed.Spawn(label, mana ? feed.manaRecoveryIcon : feed.karmaRecoveryIcon, detail: detail);
    }

    internal static void ShowErosionDamage(BattleLogDetail detail)
    {
        BattleEffectInfoFeed feed = FindFeed();
        if (feed == null) return;
        feed.Spawn(
            GameLocalization.Get("battle.effect_info.erosion_damage", "침식도 피해"),
            feed.erosionDamageIcon, false, true, 4, detail: detail);
    }

    // Automatic mana regeneration is intentionally excluded from the feed.
    public static void ShowPartyKarmaRecovery(int amount)
    {
        if (amount <= 0) return;
        BattleEffectInfoFeed feed = FindFeed();
        if (feed != null)
            feed.Spawn(
                GameLocalization.Get("battle.effect_info.party_karma_recovery", "파티 카르마 회복"),
                feed.karmaRecoveryIcon);
    }

    // Capture runtime stacks to avoid reporting passive refreshes as new gains.
    public static System.Collections.Generic.Dictionary<string, int> CaptureStatusSnapshot(bool beginCapture = true)
    {
        if (beginCapture && instance != null) instance.explicitStatusAmounts.Clear();
        var snapshot = new System.Collections.Generic.Dictionary<string, int>();
        foreach (BattleCharacter character in Object.FindObjectsByType<BattleCharacter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (character != null && character.RuntimeData != null)
                CaptureUnit(character.RuntimeData.CharacterId, character.RuntimeData.StatusEffects, snapshot);
        foreach (Relic.Gameplay.Monster.MonsterUnit monster in Object.FindObjectsByType<Relic.Gameplay.Monster.MonsterUnit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (monster != null && monster.RuntimeData != null)
                CaptureUnit(monster.RuntimeData.RuntimeId, monster.RuntimeData.StatusEffects, snapshot);
        return snapshot;
    }

    private static void CaptureUnit(string unitId, System.Collections.Generic.List<StatusEffectRuntimeData> effects,
        System.Collections.Generic.Dictionary<string, int> snapshot)
    {
        if (effects == null || string.IsNullOrEmpty(unitId)) return;
        foreach (StatusEffectRuntimeData effect in effects)
        {
            if (effect == null || effect.Stack <= 0 || string.IsNullOrEmpty(effect.EffectId)) continue;
            string key = unitId + "|" + effect.EffectId;
            snapshot.TryGetValue(key, out int prior);
            snapshot[key] = prior + effect.Stack;
        }
    }

    // Enemy-wide equipment status effects do not retain their equipment source on monsters.
    // Record their origin at the application site, before the status snapshot is reported.
    private static readonly System.Collections.Generic.HashSet<string> suppressedEquipmentStatuses =
        new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
    private static readonly System.Collections.Generic.HashSet<string> shownEnemyRelicsByTurn =
        new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

    public static void NotifyEnemyWideEquipmentStatus(string sourceId, string statusEffectId, int turnNumber)
    {
        if (string.IsNullOrWhiteSpace(sourceId) || string.IsNullOrWhiteSpace(statusEffectId)) return;
        DataManager manager = DataManager.Instance;
        if (manager == null || manager.RelicDatabase == null ||
            !manager.RelicDatabase.TryGet(sourceId, out RelicData relic) || relic == null)
            return;

        // Do not show a separate vulnerable/weakness entry for every affected monster.
        suppressedEquipmentStatuses.Add(statusEffectId);
        string key = turnNumber.ToString() + "|" + relic.FragmentId;
        if (shownEnemyRelicsByTurn.Add(key)) ShowRelic(relic.FragmentId);
    }

    public static void ShowNewStatusEffects(System.Collections.Generic.Dictionary<string, int> before)
    {
        if (before == null) return;
        BattleEffectInfoFeed feed = FindFeed();
        if (feed == null) return;
        var after = CaptureStatusSnapshot(false);
        var sources = new System.Collections.Generic.Dictionary<string, BattleLogDetail>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var entry in after)
        {
            before.TryGetValue(entry.Key, out int oldValue);
            feed.explicitStatusAmounts.TryGetValue(entry.Key, out int explicitlyReported);
            int gained = entry.Value - oldValue - explicitlyReported;
            if (gained <= 0) continue;
            int separator = entry.Key.LastIndexOf('|');
            if (separator < 0) continue;
            string effectId = entry.Key.Substring(separator + 1);
            if (IsEnemyStatusKey(entry.Key) && suppressedEquipmentStatuses.Contains(effectId))
                continue;
            string targetId = entry.Key.Substring(0, separator);
            bool enemy = IsEnemyStatusKey(entry.Key);
            string rune = FindSourceRune(entry.Key, effectId);
            string source = !string.IsNullOrWhiteSpace(rune) ? rune : FindSourceRelic(entry.Key, effectId);
            bool equipment = !string.IsNullOrWhiteSpace(source);
            if (!equipment || !sources.TryGetValue(source, out var detail))
            {
                detail = new BattleLogDetail();
                if (equipment)
                {
                    sources.Add(source, detail);
                    if (!string.IsNullOrWhiteSpace(rune)) ShowRune(source, enemy, detail);
                    else ShowRelic(source, enemy, detail);
                }
            }
            detail.Add(targetId, BattleLogDetail.Unit(targetId, enemy), BattleLogDetail.Effect(effectId, gained));
            if (equipment) continue;
            string effectName = effectId;
            Sprite icon = null;
            DataManager manager = DataManager.Instance;
            if (manager != null)
            {
                if (manager.EffectDatabase != null &&
                    manager.EffectDatabase.TryGet(effectId, out EffectMasterData effectData) && effectData != null &&
                    !string.IsNullOrWhiteSpace(effectData.Name)) effectName = GameDataLocalization.EffectName(effectData);
                if (manager.StatusEffectIconDatabase != null)
                    manager.StatusEffectIconDatabase.TryGetIcon(effectId, out icon);
            }
            feed.Spawn(effectName, icon, IsEnemyStatusKey(entry.Key), detail: detail);
        }
        suppressedEquipmentStatuses.Clear();
        feed.explicitStatusAmounts.Clear();
    }

    // Resolve the equipment that created the status before displaying the status itself.
    // Some rune implementations store the rune ID in SourceSkillId, while others
    // store the individual equipment effect ID.
    private static string FindSourceRune(string key, string effectId)
    {
        DataManager manager = DataManager.Instance;
        if (manager == null || manager.RuneDatabase == null) return null;
        int separator = key.LastIndexOf('|');
        if (separator < 0) return null;
        string unitId = key.Substring(0, separator);
        foreach (BattleCharacter character in Object.FindObjectsByType<BattleCharacter>(
                     FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (character == null || character.RuntimeData == null ||
                character.RuntimeData.CharacterId != unitId) continue;
            var runtime = character.RuntimeData;
            if (runtime.StatusEffects == null) return null;
            foreach (StatusEffectRuntimeData status in runtime.StatusEffects)
            {
                if (status == null || status.EffectId != effectId ||
                    string.IsNullOrWhiteSpace(status.SourceSkillId)) continue;
                if (manager.RuneDatabase.TryGet(status.SourceSkillId, out RuneData directRune) &&
                    directRune != null && IsEquipped(runtime.EquippedRuneIds, directRune.RuneId))
                    return directRune.RuneId;
                if (runtime.EquippedRuneIds == null) continue;
                foreach (string runeId in runtime.EquippedRuneIds)
                {
                    if (string.IsNullOrWhiteSpace(runeId) ||
                        !manager.RuneDatabase.TryGet(runeId, out RuneData rune) || rune == null) continue;
                    if (rune.EffectEntries != null)
                        foreach (SkillEffectEntry effect in rune.EffectEntries)
                            if (effect != null && string.Equals(effect.EffectId, status.SourceSkillId,
                                System.StringComparison.OrdinalIgnoreCase)) return rune.RuneId;
                    if (!string.IsNullOrWhiteSpace(rune.EffectIds))
                        foreach (string configuredEffectId in rune.EffectIds.Split(';'))
                            if (string.Equals(configuredEffectId.Trim(), status.SourceSkillId,
                                System.StringComparison.OrdinalIgnoreCase)) return rune.RuneId;
                }
            }
            return null;
        }
        return null;
    }

    private static bool IsEquipped(string[] runeIds, string runeId)
    {
        if (runeIds == null) return false;
        foreach (string id in runeIds)
            if (string.Equals(id, runeId, System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    internal static void ShowRune(string runeId, bool enemy = false, BattleLogDetail detail = null)
    {
        BattleEffectInfoFeed feed = FindFeed();
        DataManager manager = DataManager.Instance;
        if (feed == null || manager == null || manager.RuneDatabase == null ||
            string.IsNullOrWhiteSpace(runeId) ||
            !manager.RuneDatabase.TryGet(runeId, out RuneData rune) || rune == null) return;
        Sprite icon = null;
        if (manager.RuneIconDatabase != null)
            manager.RuneIconDatabase.TryGetIcon(rune.RuneId, out icon);
        feed.Spawn(GameDataLocalization.RuneName(rune), icon, enemy, false, 0, detail: detail);
    }

    // Identify the equipped relic only when the recorded source matches that relic.
    // Never attribute an unrelated status effect to an equipped relic by effect type alone.
    private static string FindSourceRelic(string key, string effectId)
    {
        DataManager manager = DataManager.Instance;
        if (manager == null || manager.RelicDatabase == null) return null;
        int separator = key.LastIndexOf('|');
        if (separator < 0) return null;
        string unitId = key.Substring(0, separator);
        foreach (BattleCharacter character in Object.FindObjectsByType<BattleCharacter>(
                     FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (character == null || character.RuntimeData == null ||
                character.RuntimeData.CharacterId != unitId) continue;
            var runtime = character.RuntimeData;
            if (runtime.StatusEffects == null || runtime.EquippedRelicIds == null) return null;
            foreach (StatusEffectRuntimeData status in runtime.StatusEffects)
            {
                if (status == null || status.EffectId != effectId ||
                    string.IsNullOrWhiteSpace(status.SourceSkillId)) continue;
                foreach (string relicId in runtime.EquippedRelicIds)
                {
                    if (string.IsNullOrWhiteSpace(relicId) ||
                        !manager.RelicDatabase.TryGet(relicId, out RelicData relic) || relic == null) continue;
                    if (string.Equals(relic.FragmentId, status.SourceSkillId,
                        System.StringComparison.OrdinalIgnoreCase)) return relic.FragmentId;
                    if (relic.EffectEntries != null)
                        foreach (SkillEffectEntry effect in relic.EffectEntries)
                            if (effect != null && string.Equals(effect.EffectId, status.SourceSkillId,
                                System.StringComparison.OrdinalIgnoreCase)) return relic.FragmentId;
                    if (!string.IsNullOrWhiteSpace(relic.EffectIds))
                        foreach (string configuredId in relic.EffectIds.Split(';'))
                            if (string.Equals(configuredId.Trim(), status.SourceSkillId,
                                System.StringComparison.OrdinalIgnoreCase)) return relic.FragmentId;
                }
            }
            return null;
        }
        return null;
    }

    internal static void ShowRelic(string relicId, bool enemy = false, BattleLogDetail detail = null)
    {
        BattleEffectInfoFeed feed = FindFeed();
        DataManager manager = DataManager.Instance;
        if (feed == null || manager == null || manager.RelicDatabase == null ||
            string.IsNullOrWhiteSpace(relicId) ||
            !manager.RelicDatabase.TryGet(relicId, out RelicData relic) || relic == null) return;
        Sprite icon = null;
        if (manager.RelicIconDatabase != null)
            manager.RelicIconDatabase.TryGetIcon(relic.FragmentId, out icon);
        feed.Spawn(GameDataLocalization.RelicName(relic), icon, enemy, false, 1, detail: detail);
    }

    private static bool IsEnemyStatusKey(string key)
    {
        int separator = key.LastIndexOf('|');
        string unitId = separator >= 0 ? key.Substring(0, separator) : key;
        foreach (Relic.Gameplay.Monster.MonsterUnit monster in Object.FindObjectsByType<Relic.Gameplay.Monster.MonsterUnit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (monster != null && monster.RuntimeData != null && monster.RuntimeData.RuntimeId == unitId)
                return true;
        return false;
    }

    private Sprite GetMoveIcon()
    {
        if (moveIcon != null) return moveIcon;
        DataManager dataManager = DataManager.Instance;
        if (dataManager != null && dataManager.ActionTypeIconDatabase != null &&
            dataManager.ActionTypeIconDatabase.TryGetIcon("Move", out Sprite icon)) return icon;
        return null;
    }

    private static readonly Color AllyLineColor = new Color32(0x0A, 0x46, 0x9E, 0xFF);
    private static readonly Color EnemyLineColor = new Color32(0xDF, 0x4D, 0x56, 0xFF);

    /// <summary>?? ?? ??? ??? ?? Line ???? ?????.</summary>
    /// <summary>?? ?? ? ?? ??? ??? ?? ? ? ?????.</summary>
    public static System.IDisposable ShowCollision(bool enemy, Component moving)
    {
        var feed = FindFeed();
        if (feed == null) return null;
        var monster = (moving as Relic.Gameplay.Monster.MonsterUnit)?.RuntimeData;
        string id = monster?.RuntimeId ?? (moving as BattleCharacter)?.RuntimeData?.CharacterId;
        var detail = new BattleLogDetail(monster?.GetDisplayName() ?? BattleLogDetail.Character(id), id);
        feed.Spawn(GameLocalization.Get("battle.effect_info.collision", "충돌"), feed.collisionIcon, enemy, false, 3, detail: detail);
        return new ActionScope(feed, detail, false);
    }

    public static void ShowTurnStart(int turnNumber)
    {
        BattleEffectInfoFeed feed = FindFeed();
        if (feed == null || turnNumber < 1) return;
        feed.movedThisTurn.Clear();
        // Turn headings must not be captured as an initial passive effect.
        bool wasDeferred = deferInitialEffects;
        deferInitialEffects = false;
        try
        {
            feed.Spawn(
                GameLocalization.FormatWithFallback(
                    "battle.effect_info.turn_start_format",
                    "{0}턴",
                    turnNumber),
                feed.turnStartIcon,
                false,
                true, turnNumber: turnNumber);
        }
        finally { deferInitialEffects = wasDeferred; }
    }

    private void Spawn(string label, Sprite icon, bool enemy = false, bool defaultLineColor = false, int initialPriority = 2, int turnNumber = 0, BattleLogDetail detail = null)
    {
        if (deferInitialEffects)
        {
            pendingInitialEffects.Add((label, icon, enemy, detail));
            pendingInitialPriorities.Add(initialPriority);
            pendingInitialActions.Add(null);
            return;
        }
        if (battleEffectInfoPrefab == null) return;
        queuedEntries.Add((label, icon, enemy, defaultLineColor, initialPriority, turnNumber, detail, null));
        if (queueRoutine == null && isActiveAndEnabled)
            queueRoutine = StartCoroutine(ProcessEntryQueue());
    }

    private IEnumerator ProcessEntryQueue()
    {
        // Collect equipment notifications briefly so a rune generated in a later
        // callback does not appear behind a relic generated in the same burst.
        if (equipmentBatchWindow > 0f)
            yield return new WaitForSecondsRealtime(equipmentBatchWindow);

        while (queuedEntries.Count > 0)
        {
            while (Time.unscaledTime < nextEntryTime)
                yield return null;

            // Reorder only pending equipment alerts. Already displayed entries
            // cannot be reordered, and unrelated actions retain FIFO order.
            int index = 0;
            if (queuedEntries[0].Priority <= 1)
            {
                for (int i = 1; i < queuedEntries.Count; i++)
                {
                    if (queuedEntries[i].Priority > 1) break;
                    if (queuedEntries[i].Priority < queuedEntries[index].Priority)
                        index = i;
                }
            }
            var entry = queuedEntries[index];
            queuedEntries.RemoveAt(index);
            if (entry.Priority == EffectLogOnly)
            {
                if (battleLog != null)
                {
                    try { battleLog.Append(0, entry.Label, entry.Icon, Color.white, entry.Enemy ? EnemyLineColor : AllyLineColor, entry.Detail); }
                    catch (System.Exception ex) { Debug.LogException(ex, battleLog); }
                }
                continue;
            }
            CreateEntry(entry.Label, entry.Icon, entry.Enemy, entry.DefaultLine, entry.Priority, entry.Turn, entry.Detail);
            entry.Callback?.Invoke();
            nextEntryTime = Time.unscaledTime + entryInterval;
        }
        queueRoutine = null;
    }

    private void CreateEntry(string label, Sprite icon, bool enemy, bool defaultLineColor, int category, int turnNumber, BattleLogDetail detail)
    {
        Transform parent = contentRoot != null ? contentRoot : transform;
        GameObject item = Instantiate(battleEffectInfoPrefab, parent, false);
        item.SetActive(true);
        Transform nameTransform = FindChild(item.transform, "Name");
        if (nameTransform != null)
        {
            TMP_Text text = nameTransform.GetComponent<TMP_Text>();
            if (text != null) LocaleTMPFontGuard.SetText(text, label);
            // This text is dynamic. A fixed localization key would overwrite it.
            Behaviour localized = nameTransform.GetComponent("LocalizedTMPText") as Behaviour;
            if (localized != null) localized.enabled = false;
        }
        Color? lineColor = null;
        Transform lineTransform = FindChild(item.transform, "Line");
        if (lineTransform != null)
        {
            Graphic lineGraphic = lineTransform.GetComponent<Graphic>();
            if (lineGraphic != null && !defaultLineColor && category != 4)
                lineColor = category == 0 ? runeLineColor
                    : category == 1 ? relicLineColor
                    : category == 3 ? collisionLineColor
                    : enemy ? EnemyLineColor : AllyLineColor;
            if (lineColor.HasValue) lineGraphic.color = lineColor.Value;
        }
        Transform iconTransform = FindChild(item.transform, "Icon");
        if (iconTransform != null)
        {
            Image image = iconTransform.GetComponent<Image>();
            if (image != null)
            {
                image.sprite = icon;
                image.color = category == 4 ? erosionDamageIconColor : Color.white;
                image.enabled = icon != null;
            }
        }
        // Destroy is deferred until end of frame. Bound the loop even during bursts.
        int overflow = parent.childCount - maxVisibleEntries;
        for (int i = 0; i < overflow; i++)
            Destroy(parent.GetChild(i).gameObject);
        if (battleLog != null)
        {
            try { battleLog.Append(turnNumber, label, icon, category == 4 ? erosionDamageIconColor : Color.white, lineColor, detail); }
            catch (System.Exception ex) { Debug.LogException(ex, battleLog); }
        }
        activeEntryCount++;
        StartCoroutine(AnimateLifetimeTracked(item));
    }

    private IEnumerator AnimateLifetimeTracked(GameObject item)
    {
        yield return AnimateLifetime(item);
        activeEntryCount = Mathf.Max(0, activeEntryCount - 1);
    }

    private IEnumerator AnimateLifetime(GameObject item)
    {
        if (item == null) yield break;
        RectTransform rect = item.transform as RectTransform;
        if (rect == null)
        {
            yield return new WaitForSecondsRealtime(displaySeconds);
            if (item != null) Destroy(item);
            yield break;
        }

        // A layout group controls the item position. Animate the visual children
        // instead so layout rebuilding cannot cancel the slide animation.
        RectTransform[] visuals = GetVisualChildren(rect);
        CanvasGroup group = item.GetComponent<CanvasGroup>();
        if (group == null) group = item.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        group.alpha = 0f;
        yield return null; // Allow UI layout to calculate its initial positions.
        if (item == null) yield break;
        Vector2[] bases = CapturePositions(visuals);
        yield return AnimateVisuals(item, group, visuals, bases, -enterOffsetY, 0f, 0f, 1f, enterDuration);
        if (item == null) yield break;

        yield return new WaitForSecondsRealtime(displaySeconds);
        if (item == null) yield break;
        yield return AnimateVisuals(item, group, visuals, bases, 0f, exitOffsetY, 1f, 0f, exitDuration);
        if (item != null) Destroy(item);
    }

    private static RectTransform[] GetVisualChildren(RectTransform root)
    {
        var children = new System.Collections.Generic.List<RectTransform>();
        foreach (Transform child in root)
            if (child is RectTransform rect) children.Add(rect);
        return children.ToArray();
    }

    private static Vector2[] CapturePositions(RectTransform[] visuals)
    {
        Vector2[] positions = new Vector2[visuals.Length];
        for (int i = 0; i < visuals.Length; i++)
            if (visuals[i] != null) positions[i] = visuals[i].anchoredPosition;
        return positions;
    }

    private static IEnumerator AnimateVisuals(GameObject item, CanvasGroup group,
        RectTransform[] visuals, Vector2[] bases, float fromY, float toY,
        float fromAlpha, float toAlpha, float duration)
    {
        float elapsed = 0f;
        while (item != null)
        {
            float t = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);
            float y = Mathf.Lerp(fromY, toY, eased);
            for (int i = 0; i < visuals.Length; i++)
                if (visuals[i] != null)
                    visuals[i].anchoredPosition = bases[i] + Vector2.up * y;
            if (group != null) group.alpha = Mathf.Lerp(fromAlpha, toAlpha, eased);
            if (t >= 1f) break;
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root.name == childName) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChild(root.GetChild(i), childName);
            if (found != null) return found;
        }
        return null;
    }
}
