using System.Collections.Generic;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using UnityEngine;

public class BattlePassiveSkillService
{
    public static event System.Action<string, string> PassiveApplied;

    private const string ElasticityId = "E_Elasticity";
    private const string PassiveLoseHpEffectId = "E_Passive_Lose_HP";
    private static readonly HashSet<string> appliedBattleStartPassives = new HashSet<string>();

    // Called once when a new battle room is initialized, before initial passives are queued.
    public static void ResetBattleStartPassives()
    {
        appliedBattleStartPassives.Clear();
    }


    public void RefreshAllPlayerPassives()
    {
        BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < characters.Length; i++)
            RefreshPassiveEffects(characters[i]);
    }

    public void ScheduleInitialPlayerPassives(System.Action refreshHud)
    {
        BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter character = characters[i];
            CharacterRuntimeData runtime = character != null ? character.RuntimeData : null;
            if (runtime == null || runtime.IsDead) continue;
            SkillMasterData passiveSkill = GetPassiveSkill(runtime);
            if (!ShouldApplyPassive(passiveSkill, runtime) || passiveSkill.EffectEntries == null || passiveSkill.EffectEntries.Count == 0)
            {
                RefreshRuntimePassiveEffects(runtime);
                continue;
            }
            CharacterRuntimeData capturedRuntime = runtime;
            BattleEffectInfoFeed.ScheduleInitialPassive(passiveSkill, () =>
            {
                // Do not queue another duplicate passive notification when the effect applies.
                RefreshRuntimePassiveEffects(capturedRuntime, true);
                refreshHud?.Invoke();
            });
        }
    }

    public void RefreshPassiveEffects(BattleCharacter character)
    {
        if (character == null || character.RuntimeData == null)
            return;

        RefreshRuntimePassiveEffects(character.RuntimeData);
    }

    public static void RefreshRuntimePassiveEffects(CharacterRuntimeData runtime, bool initialBattleStart = false)
    {
        if (runtime == null)
            return;

        ClearPassiveStatusEffects(runtime);

        if (runtime.IsDead)
            return;

        SkillMasterData passiveSkill = GetPassiveSkill(runtime);

        if (!ShouldApplyPassive(passiveSkill, runtime))
        {
            BattleEquipmentEffectService.ApplyPassiveExtras(runtime);
            return;
        }

        if (passiveSkill.EffectEntries == null || passiveSkill.EffectEntries.Count == 0)
        {
            BattleEquipmentEffectService.ApplyPassiveExtras(runtime);
            return;
        }

        bool battleStartOnly = passiveSkill.PassiveTrigger == PassiveTriggerType.BattleStart;
        if (battleStartOnly)
        {
            string key = runtime.CharacterId + ":" + passiveSkill.SkillId;
            // Never reapply an opening passive on ordinary turn refreshes.
            if (!initialBattleStart || !appliedBattleStartPassives.Add(key))
            {
                BattleEquipmentEffectService.ApplyPassiveExtras(runtime);
                return;
            }
        }

        for (int i = 0; i < passiveSkill.EffectEntries.Count; i++)
        {
            SkillEffectEntry entry = passiveSkill.EffectEntries[i];

            if (entry == null || string.IsNullOrWhiteSpace(entry.EffectId))
                continue;

            int value = Mathf.Max(0, entry.ValueAmount);
            int count = Mathf.Max(1, entry.CountAmount);

            ApplyPassiveEffect(runtime, passiveSkill, entry.EffectId, value, count, battleStartOnly);
        }

        BattleEquipmentEffectService.ApplyPassiveExtras(runtime);
        PassiveApplied?.Invoke(runtime.CharacterId, passiveSkill.SkillId);
    }

    public static bool ShouldApplyPassive(
        SkillMasterData passiveSkill,
        CharacterRuntimeData runtime)
    {
        return passiveSkill != null && runtime != null && !runtime.IsDead &&
               (passiveSkill.PassiveTrigger == PassiveTriggerType.TurnStart ||
                passiveSkill.PassiveTrigger == PassiveTriggerType.BattleStart);
    }

    private static void ApplyPassiveEffect(
        CharacterRuntimeData runtime,
        SkillMasterData passiveSkill,
        string effectId,
        int value,
        int count,
        bool battleStartOnly)
    {
        int appliedValue = BattleEffectUtility.GetRepeatedValue(value, count);

        // Direct HP loss is not a status effect and cannot be blocked by armor.
        // Keep at least 1 HP, matching the existing turn-start rune behavior.
        if (effectId == PassiveLoseHpEffectId)
        {
            if (appliedValue > 0)
            {
                int beforeHp = runtime.CurrentHP;
                runtime.CurrentHP = Mathf.Max(1, beforeHp - appliedValue);
                RelicTrace.Log($"[Passive] HP cost / Character:{runtime.CharacterId} / Skill:{passiveSkill.SkillId} / HP:{beforeHp}->{runtime.CurrentHP}");
            }
            return;
        }

        BattlePassiveTargetGroup targetGroup = BattlePassiveTargetPolicy.Resolve(passiveSkill.Target);

        if (targetGroup == BattlePassiveTargetGroup.Monsters)
        {
            ApplyStatusToAllLivingMonsters(runtime, passiveSkill, effectId, appliedValue);
            return;
        }

        if (targetGroup == BattlePassiveTargetGroup.Players)
        {
            ApplyEffectToAllLivingPlayers(runtime, passiveSkill, effectId, appliedValue);
            return;
        }

        if (effectId == "E_Armor")
        {
            int beforeShield = runtime.CurrentShield;
            ApplyArmorToPlayer(runtime, runtime, passiveSkill, appliedValue);
            BattleEffectInfoFeed.ShowPassiveGain(passiveSkill, runtime.CurrentShield - beforeShield, runtime.CharacterId, effectId);
            return;
        }

        int finalStack =
            BattleEquipmentEffectService.ModifyPassiveEffectStack(runtime, effectId, appliedValue);

        if (finalStack <= 0)
            return;

        if (battleStartOnly)
        {
            // Opening buffs belong to the normal status pool so later passive
            // refreshes do not remove any unused stacks.
            BattleCharacter character = FindBattleCharacter(runtime);
            if (character != null)
                BattleEffectUtility.AddStatusToPlayer(character, effectId, finalStack);
            else
            {
                if (runtime.StatusEffects == null)
                    runtime.StatusEffects = new List<StatusEffectRuntimeData>();
                BattleEffectUtility.AddOrStackStatus(runtime.StatusEffects, effectId, finalStack);
            }
            BattleEffectInfoFeed.ShowPassiveGain(passiveSkill, finalStack, runtime.CharacterId, effectId);
            return;
        }

        // Unspent Elasticity survives passive refreshes until a qualifying multi-hit.
        if (effectId == ElasticityId)
        {
            runtime.StatusEffects ??= new List<StatusEffectRuntimeData>();
            BattleEffectUtility.AddOrStackStatus(runtime.StatusEffects, effectId, finalStack);
            BattleEffectInfoFeed.ShowPassiveGain(passiveSkill, finalStack, runtime.CharacterId, effectId);
            return;
        }

        StatusEffectRuntimeData status = new StatusEffectRuntimeData
        {
            EffectId = effectId,
            Stack = finalStack,
            TurnCount = 1,
            IsPassive = true,
            SourceSkillId = passiveSkill.SkillId
        };

        if (runtime.StatusEffects == null)
            runtime.StatusEffects = new System.Collections.Generic.List<StatusEffectRuntimeData>();

        runtime.StatusEffects.Add(status);
        BattleEffectInfoFeed.ShowPassiveGain(passiveSkill, finalStack, runtime.CharacterId, effectId);

        RelicTrace.Log(
            $"[Passive] Status / Character:{runtime.CharacterId} / " +
            $"Skill:{passiveSkill.SkillId} / Effect:{effectId} / " +
            $"Stack:{finalStack} / Turn:1"
        );
    }

    private static void ApplyStatusToAllLivingMonsters(
        CharacterRuntimeData ownerRuntime,
        SkillMasterData passiveSkill,
        string effectId,
        int appliedValue)
    {
        int finalStack = BattleEquipmentEffectService.ModifyPassiveEffectStack(
            ownerRuntime,
            effectId,
            appliedValue);

        if (finalStack <= 0)
            return;

        MonsterUnit[] monsters = Object.FindObjectsByType<MonsterUnit>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        int appliedCount = 0;
        var targets = new BattleLogDetail();
        int livingCount = 0;
        for (int i = 0; i < monsters.Length; i++)
            if (monsters[i] != null && monsters[i].RuntimeData != null && !monsters[i].RuntimeData.IsDead) livingCount++;
        for (int i = 0; i < monsters.Length; i++)
        {
            MonsterUnit monster = monsters[i];
            if (monster == null || monster.RuntimeData == null || monster.RuntimeData.IsDead)
                continue;

            int before = BattleEquipmentEffectService.RelicStatusStack(monster.RuntimeData.StatusEffects, effectId);
            BattleEffectUtility.AddStatusToMonster(monster, effectId, finalStack, 1, ownerRuntime);
            int gain = BattleEquipmentEffectService.RelicStatusStack(monster.RuntimeData.StatusEffects, effectId) - before;
            if (gain > 0) targets.Add(monster.RuntimeData.RuntimeId, monster.RuntimeData.GetDisplayName(), BattleLogDetail.Effect(effectId, gain));
            appliedCount++;

            RelicTrace.Log(
                $"[Passive] EnemyParty / Owner:{ownerRuntime.CharacterId} / " +
                $"Target:{monster.RuntimeData.RuntimeId} / Skill:{passiveSkill.SkillId} / " +
                $"Effect:{effectId} / Stack:{finalStack}");
        }
        targets.Group(livingCount, true);
        if (appliedCount > 0)
            BattleEffectInfoFeed.ShowPassiveGain(passiveSkill, finalStack, ownerRuntime.CharacterId, effectId, targets, true);
    }

    private static void ApplyEffectToAllLivingPlayers(
        CharacterRuntimeData ownerRuntime,
        SkillMasterData passiveSkill,
        string effectId,
        int appliedValue)
    {
        BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        int appliedCount = 0;
        var targets = new BattleLogDetail();
        int living = 0;
        int displayedGain = 0;
        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter character = characters[i];
            CharacterRuntimeData targetRuntime = character != null ? character.RuntimeData : null;

            if (targetRuntime == null || targetRuntime.IsDead)
                continue;

            living++;
            if (effectId == "E_Armor")
            {
                int beforeShield = targetRuntime.CurrentShield;
                ApplyArmorToPlayer(ownerRuntime, targetRuntime, passiveSkill, appliedValue);
                int gainedArmor = targetRuntime.CurrentShield - beforeShield;
                if (gainedArmor > 0)
                {
                    appliedCount++;
                    targets.Add(targetRuntime.CharacterId, BattleLogDetail.Character(targetRuntime.CharacterId), BattleLogDetail.Effect(effectId, gainedArmor));
                    displayedGain = Mathf.Max(displayedGain, gainedArmor);
                }
                continue;
            }

            int finalStack = BattleEquipmentEffectService.ModifyPassiveEffectStack(
                targetRuntime,
                effectId,
                appliedValue);

            if (finalStack <= 0)
                continue;

            int before = BattleEquipmentEffectService.RelicStatusStack(targetRuntime.StatusEffects, effectId);
            BattleEffectUtility.AddStatusToPlayer(character, effectId, finalStack, 1);
            int gain = BattleEquipmentEffectService.RelicStatusStack(targetRuntime.StatusEffects, effectId) - before;
            if (gain > 0) targets.Add(targetRuntime.CharacterId, BattleLogDetail.Character(targetRuntime.CharacterId), BattleLogDetail.Effect(effectId, gain));
            appliedCount++;
            displayedGain = Mathf.Max(displayedGain, finalStack);
        }

        // A party-wide passive is one activation, even when equipment modifies
        // the actual gain differently for each ally. Keep each target's effect
        // unchanged, but enqueue only one BattleEffectInfo notification.
        targets.Group(living, false);
        if (appliedCount > 0)
            BattleEffectInfoFeed.ShowPassiveGain(passiveSkill, displayedGain, ownerRuntime.CharacterId, effectId, targets);
    }

    private static void ApplyArmorToPlayer(
        CharacterRuntimeData ownerRuntime,
        CharacterRuntimeData targetRuntime,
        SkillMasterData passiveSkill,
        int appliedValue)
    {
        if (targetRuntime == null || targetRuntime.IsDead)
            return;

        int finalValue = BattleEquipmentEffectService.ModifyPassiveEffectStack(
            targetRuntime,
            "E_Armor",
            appliedValue);

        if (finalValue <= 0)
            return;

        finalValue = Relic.Gameplay.Battle.BattleGainRules.AddShield(targetRuntime, finalValue);
        BattleDamageTextPopupUI.ShowArmorGain(targetRuntime.CharacterId, finalValue);

        RelicTrace.Log(
            $"[Passive] Armor / Owner:{ownerRuntime.CharacterId} / Target:{targetRuntime.CharacterId} / " +
            $"Skill:{passiveSkill.SkillId} / Shield:+{finalValue} / CurrentShield:{targetRuntime.CurrentShield}");
    }


    private static CharacterRuntimeData FindLowestCurrentHpInjuredLivingPartyMember()
    {
        if (DataManager.Instance == null ||
            DataManager.Instance.CharacterRuntimeStore == null)
        {
            return null;
        }

        CharacterRuntimeData best = null;
        int bestCurrentHp = int.MaxValue;
        HashSet<string> addedIds = new(System.StringComparer.Ordinal);
        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;

        if (partyStore != null)
        {
            for (int i = 0; i < partyStore.MaxPartyCountValue; i++)
            {
                string characterId = partyStore.GetCharacterId(i);

                if (string.IsNullOrWhiteSpace(characterId))
                    continue;

                characterId = characterId.Trim();

                if (!addedIds.Add(characterId))
                    continue;

                if (!DataManager.Instance.CharacterRuntimeStore.TryGet(
                        characterId,
                        out CharacterRuntimeData candidate) ||
                    candidate == null ||
                    candidate.IsDead ||
                    candidate.MaxHP <= 0 ||
                    candidate.CurrentHP >= candidate.MaxHP)
                {
                    continue;
                }

                if (best == null || candidate.CurrentHP < bestCurrentHp)
                {
                    best = candidate;
                    bestCurrentHp = candidate.CurrentHP;
                }
            }
        }

        if (best != null)
            return best;

        IReadOnlyDictionary<string, CharacterRuntimeData> allCharacters =
            DataManager.Instance.CharacterRuntimeStore.GetAll();

        if (allCharacters == null)
            return null;

        foreach (KeyValuePair<string, CharacterRuntimeData> pair in allCharacters)
        {
            CharacterRuntimeData candidate = pair.Value;

            if (candidate == null ||
                candidate.IsDead ||
                candidate.MaxHP <= 0 ||
                candidate.CurrentHP >= candidate.MaxHP)
            {
                continue;
            }

            if (best == null || candidate.CurrentHP < bestCurrentHp)
            {
                best = candidate;
                bestCurrentHp = candidate.CurrentHP;
            }
        }

        return best;
    }

    private static BattleCharacter FindBattleCharacter(CharacterRuntimeData runtime)
    {
        if (runtime == null)
            return null;

        BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter character = characters[i];

            if (character == null || character.RuntimeData == null)
                continue;

            if (ReferenceEquals(character.RuntimeData, runtime) ||
                character.RuntimeData.CharacterId == runtime.CharacterId)
            {
                return character;
            }
        }

        return null;
    }

    private static CharacterRuntimeData FindLowestCurrentHpLivingPartyMember()
    {
        if (DataManager.Instance == null ||
            DataManager.Instance.CharacterRuntimeStore == null)
        {
            return null;
        }

        CharacterRuntimeData best = null;
        int bestCurrentHp = int.MaxValue;
        HashSet<string> addedIds = new(System.StringComparer.Ordinal);
        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;

        if (partyStore != null)
        {
            for (int i = 0; i < partyStore.MaxPartyCountValue; i++)
            {
                string characterId = partyStore.GetCharacterId(i);

                if (string.IsNullOrWhiteSpace(characterId))
                    continue;

                characterId = characterId.Trim();

                if (!addedIds.Add(characterId))
                    continue;

                if (!DataManager.Instance.CharacterRuntimeStore.TryGet(
                        characterId,
                        out CharacterRuntimeData candidate) ||
                    candidate == null ||
                    candidate.IsDead ||
                    candidate.MaxHP <= 0)
                {
                    continue;
                }

                if (best == null || candidate.CurrentHP < bestCurrentHp)
                {
                    best = candidate;
                    bestCurrentHp = candidate.CurrentHP;
                }
            }
        }

        if (best != null)
            return best;

        IReadOnlyDictionary<string, CharacterRuntimeData> allCharacters =
            DataManager.Instance.CharacterRuntimeStore.GetAll();

        if (allCharacters == null)
            return null;

        foreach (KeyValuePair<string, CharacterRuntimeData> pair in allCharacters)
        {
            CharacterRuntimeData candidate = pair.Value;

            if (candidate == null || candidate.IsDead || candidate.MaxHP <= 0)
                continue;

            if (best == null || candidate.CurrentHP < bestCurrentHp)
            {
                best = candidate;
                bestCurrentHp = candidate.CurrentHP;
            }
        }

        return best;
    }

    private static SkillMasterData GetPassiveSkill(CharacterRuntimeData runtime)
    {
        if (runtime == null || DataManager.Instance == null)
            return null;

        string passiveSkillId = runtime.PassiveSkillId;

        if (string.IsNullOrWhiteSpace(passiveSkillId))
        {
            if (runtime.EquippedSkillIds != null && runtime.EquippedSkillIds.Length > 0)
                passiveSkillId = runtime.EquippedSkillIds[0];
        }

        if (string.IsNullOrWhiteSpace(passiveSkillId))
            return null;

        SkillMasterData skillData =
            DataManager.Instance.SkillDatabase.Get(passiveSkillId);

        if (skillData == null || skillData.Category != Category.Passive)
            return null;

        return skillData;
    }

    private static void ClearPassiveStatusEffects(CharacterRuntimeData runtime)
    {
        if (runtime == null || runtime.StatusEffects == null)
            return;

        for (int i = runtime.StatusEffects.Count - 1; i >= 0; i--)
        {
            StatusEffectRuntimeData status = runtime.StatusEffects[i];

            if (status == null)
                continue;

            if (!status.IsPassive)
                continue;

            runtime.StatusEffects.RemoveAt(i);
            // Migrate unspent stacks saved as temporary passives by older builds.
            if (!runtime.IsDead && status.EffectId == ElasticityId && status.Stack > 0)
                BattleEffectUtility.AddOrStackStatus(runtime.StatusEffects, ElasticityId, status.Stack);
        }
    }

    public void ClearAllPlayerPassiveEffects()
    {
        BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter character = characters[i];

            if (character == null || character.RuntimeData == null)
                continue;

            ClearPassiveStatusEffects(character.RuntimeData);
        }
    }
}
