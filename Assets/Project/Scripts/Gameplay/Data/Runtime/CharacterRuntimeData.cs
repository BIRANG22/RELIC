using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Relic.Gameplay.Data
{
    [System.Serializable]
    public class CharacterRuntimeData
    {
        public string CharacterId;

        public int Level = 1;
        public int Exp = 0;

        [FormerlySerializedAs("MaxHealth")]
        public int MaxHP;
        [FormerlySerializedAs("MaxStamina")]
        public int MaxCost;
        public int RunMaxHPBonus;
        public int RunMaxCostBonus;
        [FormerlySerializedAs("StaminaRecovery")]
        public int CostRecovery;
        [FormerlySerializedAs("BonusStaminaRecovery")]
        public int BonusCostRecovery;

        [FormerlySerializedAs("CurrentHealth")]
        public int CurrentHP;
        [FormerlySerializedAs("CurrentStamina")]
        public int CurrentCost;
        public int CurrentResource;
        public int UniqueResourceUnitVersion;
        public int CurrentMoveLevel;
        public int CurrentShield;

        [FormerlySerializedAs("ReservedHealthCost")]
        public int ReservedHPCost;
        [FormerlySerializedAs("ReservedStaminaCost")]
        public int ReservedCost;
        public int ReservedResourceCost;
        public int ReservedShieldCost;

        public BattleDirection Direction = BattleDirection.Right;
        public int LastMoveOffsetX;
        public int LastMoveOffsetY;

        public List<StatusEffectRuntimeData> StatusEffects = new();

        public string MoveSkillId = "S_Move_1";

        public string PassiveSkillId;
        public string UniqueSkillId;
        public string AbilitySkillId;

        public string[] EquippedSkillIds = new string[4];
        public string[] EquippedRuneIds = new string[6];
        public string[] EquippedRelicIds = new string[7];
        public List<ActiveRelicUseRuntimeData> ActiveRelicUses = new();
        public List<string> AppliedBattleEquipmentEffectIds = new();
        public int PendingNextTurnSmiteStack;
        public int PendingNextTurnSmiteTurn;
        public int PendingNextTurnBoostStack;
        public int PendingNextTurnBoostTurn;

        // 카르마 최대 도달 룬은 도달한 턴이 아니라 다음 턴 시작 시 적용합니다.
        public int PendingUniqueResourceMaxBoost;
        public int PendingUniqueResourceMaxSmite;
        public int PendingUniqueResourceMaxCostRecovery;
        public int PendingUniqueResourceMaxArmor;
        public int PendingUniqueResourceMaxSelfLowestAllyArmor;
        public bool RuneNextTurnFirstSkillFreePending;
        public bool RuneNextTurnFirstSkillFreeActive;

        public int RelicTurnEndMana = -1;
        public int RelicPreviousMemorySlotMask;
        public int RelicUsedMemorySlotMask;
        public int RelicPendingArmor;
        public int[] RelicMemoryUseCounts = new int[5];
        public int[] RelicAllyArmorAwardCounts = new int[5];
        public bool RelicDealtDamage;
        public bool RelicLostHP;
        public bool RelicMemoryArmorGained;
        public bool RelicMovedThisTurn;
        public bool RelicMemoryUsedThisTurn;
        public int RelicPendingSwift;
        public bool RelicFirstVulnerableApplied;
        public bool RelicFirstAllyBoostApplied;
        public bool RelicFirstQualifyingAllyBoostApplied;
        public int RelicPartyArmorSlotMask;
        public bool RelicHadBoostAtTurnEnd;

        public bool IsUnlocked;

        public Vector2Int LastMoveOffset => new(LastMoveOffsetX, LastMoveOffsetY);

        public int TotalCostRecovery => Mathf.Max(0, CostRecovery + BonusCostRecovery);
        public bool IsDead => CurrentHP <= 0;
        public int PreviewHP => Mathf.Max(0, CurrentHP - ReservedHPCost);
        public int PreviewCost => Mathf.Max(0, CurrentCost - ReservedCost);
        public int PreviewResource => KarmaFixedPoint.GetPreviewDisplayFloor(this, UniqueResourceRuntimeUtility.IsKarma(this));
        public int PreviewShield => Mathf.Max(0, CurrentShield - ReservedShieldCost);

        public void SetLastMoveOffset(Vector2Int offset)
        {
            LastMoveOffsetX = NormalizeMoveAxis(offset.x);
            LastMoveOffsetY = NormalizeMoveAxis(offset.y);

            if (LastMoveOffsetX != 0 && LastMoveOffsetY != 0)
            {
                if (Mathf.Abs(offset.x) >= Mathf.Abs(offset.y))
                    LastMoveOffsetY = 0;
                else
                    LastMoveOffsetX = 0;
            }
        }

        private static int NormalizeMoveAxis(int value)
        {
            if (value > 0)
                return 1;

            if (value < 0)
                return -1;

            return 0;
        }

        public bool CanReserveHP(int cost)
        {
            if (IsDead)
                return false;

            return cost <= 0 || CurrentHP - ReservedHPCost > cost;
        }

        public bool CanReserveCost(int cost)
        {
            if (IsDead)
                return false;

            return cost <= 0 || CurrentCost - ReservedCost >= cost;
        }

        public bool CanReserveResource(int cost)
        {
            if (IsDead)
                return false;

            return cost <= 0 || KarmaFixedPoint.CanPayDisplayUnits(this, cost, UniqueResourceRuntimeUtility.IsKarma(this));
        }

        public bool CanReserveShield(int cost)
        {
            if (IsDead)
                return false;

            return cost <= 0 || CurrentShield - ReservedShieldCost >= cost;
        }

        public void AddReservedHP(int cost)
        {
            ReservedHPCost = Mathf.Clamp(ReservedHPCost + Mathf.Max(0, cost), 0, CurrentHP);
        }

        public void AddReservedCost(int cost)
        {
            ReservedCost = Mathf.Clamp(ReservedCost + Mathf.Max(0, cost), 0, CurrentCost);
        }

        public void AddReservedResource(int cost)
        {
            int available = KarmaFixedPoint.GetDisplayFloor(this, UniqueResourceRuntimeUtility.IsKarma(this));
            ReservedResourceCost = Mathf.Clamp(ReservedResourceCost + Mathf.Max(0, cost), 0, available);
        }

        public void AddReservedShield(int cost)
        {
            ReservedShieldCost = Mathf.Clamp(ReservedShieldCost + Mathf.Max(0, cost), 0, CurrentShield);
        }

        public void RemoveReservedHP(int cost)
        {
            ReservedHPCost = Mathf.Max(0, ReservedHPCost - Mathf.Max(0, cost));
        }

        public void RemoveReservedCost(int cost)
        {
            ReservedCost = Mathf.Max(0, ReservedCost - Mathf.Max(0, cost));
        }

        public void RemoveReservedResource(int cost)
        {
            ReservedResourceCost = Mathf.Max(0, ReservedResourceCost - Mathf.Max(0, cost));
        }

        public void RemoveReservedShield(int cost)
        {
            ReservedShieldCost = Mathf.Max(0, ReservedShieldCost - Mathf.Max(0, cost));
        }
        public void ClearReservedCosts()
        {
            ReservedHPCost = 0;
            ReservedCost = 0;
            ReservedResourceCost = 0;
            ReservedShieldCost = 0;
        }

        public void ClearBattleRoomTemporaryStatusEffects()
        {
            CurrentShield = 0;
            ClearReservedCosts();

            if (StatusEffects != null)
                StatusEffects.Clear();
        }

        public void HandleDeath()
        {
            CurrentHP = 0;
            CurrentShield = 0;
            ClearReservedCosts();

            if (StatusEffects != null)
                StatusEffects.Clear();
        }

        public void ApplyReservedCosts()
        {
            CurrentHP = PreviewHP;
            CurrentCost = PreviewCost;
            KarmaFixedPoint.SpendDisplayUnits(this, ReservedResourceCost, UniqueResourceRuntimeUtility.IsKarma(this));
            ReservedResourceCost = 0;
            CurrentShield = PreviewShield;

            ClearReservedCosts();

            if (IsDead)
                HandleDeath();
        }
    }
}
