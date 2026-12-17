using System;
using System.Collections.Generic;
using UnityEngine.Serialization;

namespace Relic.Gameplay.Data
{
    [Serializable]
    public class MonsterRuntimeData
    {
        public string RuntimeId;
        public string RelicDefeatedByCharacterId;
        public string MonsterId;
        public int Phase;
        public string Name;
        public string DisplayName;
        public string Grade;

        [FormerlySerializedAs("MaxHp")]
        public int MaxHP;
        [FormerlySerializedAs("CurrentHp")]
        public int CurrentHP;
        public int CurrentShield;
        public int RemainingInnateShield;

        public int MinRemnant;
        public int MaxRemnant;
        public string UniqueItemId;
        public float UniqueItemChance;
        public bool IsAirborne;
        public string AttackRangeId;
        public string SpecialAction2;

        public string[] PossibleSkillIdsByActionIndex = new string[MonsterMasterData.PossibleSkillSlotCount];
        public List<string> PossSkillIds = new();
        public int TurnCount;
        public bool IsDead => CurrentHP <= 0;
        public List<StatusEffectRuntimeData> StatusEffects = new();

        public bool IsDeathHandled;
        public bool IsExplodeReady;
        public bool SuppressDeathReward;

        // 플레이어의 효과를 받은 뒤 다음 행동 계획에서 도주하도록 기록합니다.
        public bool PendingPlayerEffectEscape;
        public bool MortHasPlanSnapshot;
        public int MortLastPlanHP;
        public int MortLastPlanTurn;
        public bool MortWasDamaged;
        public int MortPreviousGridIndex = -1;
        public List<MonsterApproachPosition> MortPreviousPlayerPositions = new();

        public BattleDirection Direction = BattleDirection.Left;

        public MonsterRuntimeData(string runtimeId, MonsterMasterData masterData)
        {
            RuntimeId = runtimeId;

            if (masterData == null)
            {
                TurnCount = 0;
                InitializePossibleSkills(null);
                return;
            }

            MonsterId = masterData.MonsterId;
            Phase = masterData.Phase;
            Name = masterData.Name;
            DisplayName = masterData.Name;
            Grade = masterData.Grade;

            MaxHP = global::BattleErosionEffectService.ModifyMonsterMaxHP(masterData.HP);
            CurrentHP = MaxHP;
            CurrentShield = Math.Max(0, masterData.Armor);
            // 신더의 시작 방어도는 일반 방어도이므로 턴 종료 시 함께 소멸합니다.
            RemainingInnateShield = string.Equals(MonsterId, "Mon_06", StringComparison.OrdinalIgnoreCase)
                ? 0
                : CurrentShield;

            MinRemnant = masterData.MinRemnant;
            MaxRemnant = masterData.MaxRemnant;
            UniqueItemId = masterData.UniqueItemId;
            UniqueItemChance = masterData.UniqueItemChance;
            IsAirborne = masterData.IsAirborne;
            AttackRangeId = masterData.AttackRangeId;
            SpecialAction2 = masterData.SpecialAction2;

            TurnCount = 0;
            InitializePossibleSkills(masterData);
            InitializeMonsterTraits(masterData);
        }

        public string GetDisplayName()
        {
            string localizedBaseName = GameDataLocalization.MonsterName(MonsterId, Name);
            string baseDisplayName = ResolveBaseDisplayName(localizedBaseName);

            if (!string.IsNullOrWhiteSpace(DisplayName))
            {
                if (DisplayName == Name)
                    return baseDisplayName;

                if (!string.IsNullOrWhiteSpace(Name) && DisplayName.StartsWith(Name + "_", StringComparison.Ordinal))
                    return baseDisplayName + DisplayName.Substring(Name.Length);

                return DisplayName;
            }

            return baseDisplayName;
        }

        private string ResolveBaseDisplayName(string localizedBaseName)
        {
            string normalizedMonsterId = MonsterId?.Trim();
            string normalizedName = Name?.Trim();
            string normalizedLocalizedName = localizedBaseName?.Trim();

            // 로컬라이징 테이블에 신규 몬스터 키가 아직 없어서 ID가 그대로 반환되는 경우,
            // GameData Monster 시트의 Name 값을 우선 사용합니다.
            if (!string.IsNullOrWhiteSpace(normalizedName) &&
                !string.Equals(normalizedName, normalizedMonsterId, StringComparison.OrdinalIgnoreCase) &&
                (string.IsNullOrWhiteSpace(normalizedLocalizedName) ||
                 string.Equals(normalizedLocalizedName, normalizedMonsterId, StringComparison.OrdinalIgnoreCase)))
            {
                return normalizedName;
            }

            if (!string.IsNullOrWhiteSpace(normalizedLocalizedName))
                return normalizedLocalizedName;

            if (!string.IsNullOrWhiteSpace(normalizedName))
                return normalizedName;

            return normalizedMonsterId ?? string.Empty;
        }

        public void SetDisplaySuffix(string suffix)
        {
            string baseName = string.IsNullOrWhiteSpace(Name) ? MonsterId : Name;

            if (string.IsNullOrWhiteSpace(suffix))
            {
                DisplayName = baseName;
                return;
            }

            DisplayName = $"{baseName}_{suffix.Trim()}";
        }

        public void TakeDamage(int damage)
        {
            if (damage <= 0)
                return;

            CurrentHP -= damage;

            if (CurrentHP < 0)
                CurrentHP = 0;
        }

        public int AbsorbShieldDamage(int damage)
        {
            damage = Math.Max(0, damage);

            if (damage <= 0 || CurrentShield <= 0)
                return 0;

            int shieldBefore = CurrentShield;
            int temporaryShield = Math.Max(0, CurrentShield - RemainingInnateShield);
            int temporaryDamage = Math.Min(temporaryShield, damage);

            CurrentShield -= temporaryDamage;
            damage -= temporaryDamage;

            if (damage > 0 && RemainingInnateShield > 0)
            {
                int innateDamage = Math.Min(RemainingInnateShield, damage);
                RemainingInnateShield -= innateDamage;
                CurrentShield -= innateDamage;
            }

            CurrentShield = Math.Max(0, CurrentShield);
            RemainingInnateShield = Math.Max(0, Math.Min(RemainingInnateShield, CurrentShield));
            return shieldBefore - CurrentShield;
        }

        public void AddTemporaryShield(int amount)
        {
            if (amount <= 0)
                return;

            CurrentShield = RuneEffectRules.SaturatingAdd(CurrentShield, amount);
        }

        public void ClearTemporaryShield()
        {
            CurrentShield = Math.Max(0, RemainingInnateShield);
        }

        public void ClearAllShield()
        {
            CurrentShield = 0;
            RemainingInnateShield = 0;
        }

        public void Heal(int amount)
        {
            if (amount <= 0)
                return;

            CurrentHP = RuneEffectRules.SaturatingAdd(CurrentHP, amount);

            if (CurrentHP > MaxHP)
                CurrentHP = MaxHP;
        }

        public void IncreaseTurnCount()
        {
            TurnCount++;
        }

        public bool HasSkill(string skillId)
        {
            return PossSkillIds.Contains(skillId);
        }

        public int GetActionIndexForSkill(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId))
                return 0;

            string normalizedSkillId = skillId.Trim();

            if (normalizedSkillId == "0")
                return 0;

            for (int i = 0; i < PossibleSkillIdsByActionIndex.Length; i++)
            {
                if (PossibleSkillIdsByActionIndex[i] == normalizedSkillId)
                    return i + 1;
            }

            return 0;
        }

        public int GetPresentationActionIndexForSkill(string skillId)
        {
            int originalActionIndex = GetActionIndexForSkill(skillId);

            if (originalActionIndex <= 0 || DataManager.Instance?.MonsterSkillDatabase == null)
                return originalActionIndex;

            string normalizedSkillId = skillId.Trim();
            MonsterSkillData selectedSkillData =
                DataManager.Instance.MonsterSkillDatabase.Get(normalizedSkillId);

            if (selectedSkillData == null)
                return originalActionIndex;

            // 실제 이동은 Move 상태를 사용하고, 나머지 행동은 하나의 연속 프레젠테이션 슬롯에 연결합니다.
            if (IsActualMoveSkill(selectedSkillData))
                return 0;

            int presentationActionIndex = 0;

            for (int i = 0; i < PossibleSkillIdsByActionIndex.Length; i++)
            {
                string possibleSkillId = PossibleSkillIdsByActionIndex[i];

                if (string.IsNullOrWhiteSpace(possibleSkillId))
                    continue;

                MonsterSkillData possibleSkillData =
                    DataManager.Instance.MonsterSkillDatabase.Get(possibleSkillId);

                if (possibleSkillData != null && !IsActualMoveSkill(possibleSkillData))
                    presentationActionIndex++;

                if (string.Equals(possibleSkillId, normalizedSkillId, StringComparison.Ordinal))
                    return presentationActionIndex;
            }

            return originalActionIndex;
        }

        private static bool IsActualMoveSkill(MonsterSkillData skillData)
        {
            if (skillData == null)
                return false;

            if (skillData.TimelineNotation == TimelineActionType.Move)
                return true;

            if (skillData.TimelineNotation == TimelineActionType.Attack ||
                string.IsNullOrWhiteSpace(skillData.EffectIds))
                return false;

            string[] effectIds = skillData.EffectIds.Split(',', ';');

            for (int i = 0; i < effectIds.Length; i++)
            {
                if (string.Equals(effectIds[i].Trim(), "E_Move", StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        public float GetHPPercent()
        {
            if (MaxHP <= 0)
                return 0f;

            return (float)CurrentHP / MaxHP;
        }

        private void InitializeMonsterTraits(MonsterMasterData master)
        {
            StatusEffects ??= new List<StatusEffectRuntimeData>();
            foreach (string configured in master.GetCharacteristicIds())
            {
                if (string.IsNullOrWhiteSpace(configured) || configured == "0") continue;
                foreach (string raw in configured.Split(';'))
                {
                    string id = raw.Trim();
                    if (id.Length == 0 || StatusEffects.Exists(s => s != null && s.EffectId == id)) continue;
                    int stack = id == "E_Split" ? 5 : id == "E_Explode" ? 2 : id == "E_Wild" ? 0 : 1;
                    StatusEffects.Add(new StatusEffectRuntimeData(id, stack) {
                        IsPassive = id != "E_Split" && id != "E_Explode", IsMonsterInnateTrait = true });
                }
            }
        }

        internal static (string EffectId, int Stacks, bool IsPassive) GetInitialInnateTrait(string monsterId)
        {
            string traitId = null;
            int stacks = 1;
            bool infinite = true;
            switch (monsterId)
            {
                case "Mon_01": traitId = "E_Split"; stacks = 5; infinite = false; break;
                case "Mon_02": traitId = "E_Trail"; break;

                case "Mon_05": traitId = "E_DoubleMove"; break;
                case "Mon_06": traitId = "E_Explode"; stacks = 2; infinite = false; break;
                case "Mon_07": traitId = "E_Counter"; break;
                case "Mon_08": traitId = "E_Resistance"; break;
                case "Mon_09": traitId = "E_Fortress"; break;
                case "Mon_10": traitId = "E_Ambush"; break;
                case "Mon_11": traitId = "E_Necromancy"; break;
                case "Mon_12_1": traitId = "E_WebCreation"; break;
                case "Mon_12_2": traitId = "E_Entanglement"; break;
                case "Mon_13_1": traitId = "E_Trace"; break;
                case "Mon_13_2": traitId = "E_Frenzy"; break;
            }

            return (traitId, stacks, infinite);
        }

        // Keep phase-specific innate traits correct for fresh and restored runtime data.
        public void EnsureArabellaInnateTraits()
        {
            bool phaseOne = string.Equals(MonsterId, "Mon_12_1", StringComparison.OrdinalIgnoreCase);
            bool phaseTwo = string.Equals(MonsterId, "Mon_12_2", StringComparison.OrdinalIgnoreCase);
            if (!phaseOne && !phaseTwo)
                return;

            StatusEffects ??= new List<StatusEffectRuntimeData>();
            bool hasWeb = false;
            bool hasEntanglement = false;
            for (int i = StatusEffects.Count - 1; i >= 0; i--)
            {
                StatusEffectRuntimeData status = StatusEffects[i];
                if (status == null || !status.IsMonsterInnateTrait)
                    continue;

                bool web = string.Equals(status.EffectId, "E_WebCreation", StringComparison.OrdinalIgnoreCase);
                bool entanglement = string.Equals(status.EffectId, "E_Entanglement", StringComparison.OrdinalIgnoreCase);
                if (entanglement && (!phaseTwo || hasEntanglement) || web && hasWeb)
                {
                    StatusEffects.RemoveAt(i);
                    continue;
                }

                if (web) hasWeb = true;
                if (entanglement) hasEntanglement = true;
            }

            if (!hasWeb)
                StatusEffects.Add(new StatusEffectRuntimeData("E_WebCreation", 1)
                {
                    IsPassive = true,
                    IsMonsterInnateTrait = true
                });

            if (phaseTwo && !StatusEffects.Exists(status => status != null && status.EffectId == "E_Raid"))
                StatusEffects.Add(new StatusEffectRuntimeData("E_Raid", 1)
                {
                    IsPassive = true,
                    IsMonsterInnateTrait = true
                });

            if (phaseTwo && !hasEntanglement)
                StatusEffects.Add(new StatusEffectRuntimeData("E_Entanglement", 1)
                {
                    IsPassive = true,
                    IsMonsterInnateTrait = true
                });
        }

        private void InitializePossibleSkills(MonsterMasterData masterData)
        {
            string[] slots = masterData != null
                ? masterData.GetPossibleSkillIdSlots()
                : Array.Empty<string>();
            PossibleSkillIdsByActionIndex = new string[MonsterMasterData.PossibleSkillSlotCount];
            PossSkillIds.Clear();

            for (int i = 0; i < PossibleSkillIdsByActionIndex.Length; i++)
            {
                string skillId = i < slots.Length ? slots[i] : "";
                PossibleSkillIdsByActionIndex[i] = skillId;

                if (!string.IsNullOrEmpty(skillId))
                    PossSkillIds.Add(skillId);
            }
        }
    }
}
