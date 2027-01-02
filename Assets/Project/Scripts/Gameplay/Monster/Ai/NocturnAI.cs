using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Monster
{
    /// <summary>
    /// 녹턴 전용 AI입니다.
    /// 행동 범위 밖에서는 가장 가까운 캐릭터를 향해 1칸 이동하고,
    /// 행동 범위 안에서는 후방 포탈 이동 또는 끌어당기기 후 공격을 연계합니다.
    /// </summary>
    public class NocturnAI : MonsterAIBase
    {
        private const string MoveSkillId = "S_Monster_25";
        internal const string PortalSkillId = "S_Monster_26";
        internal const string ThrustSkillId = "S_Monster_27";
        internal const string SlashSkillId = "S_Monster_28";
        internal const string PullSkillId = "S_Monster_29";

        /// <summary>
        /// 녹턴의 두 번째 행동은 가까운 슬롯을 우선하되 3칸 뒤까지 선택합니다.
        /// 실제 사용 가능한 슬롯인지 여부는 예약 플래너가 최종 검증합니다.
        /// </summary>
        private static int PickForwardSlotOffset()
        {
            int roll = BattleRandom.Range(0, 100);
            if (roll < 45) return 1;
            if (roll < 80) return 2;
            return 3;
        }

        public override string SelectSkill(MonsterRuntimeData monster, BattleContext context)
        {
            return ThrustSkillId;
        }

        /// <summary>
        /// 첫 턴: 26-27 / 29-28 고정.
        /// 이후 주변에 공격할 캐릭터가 있으면 일반 공격 2회 / 26-27,
        /// 주변에 없으면 29-28 / 26-27을 시도합니다.
        /// 모든 패턴은 서로 다른 두 슬롯에 행동 두 개씩 예약합니다.
        /// </summary>
        public override MonsterAIPlan CreatePlan(
            MonsterUnit monsterUnit,
            BattleContext context,
            GridManager gridManager)
        {
            if (monsterUnit == null || monsterUnit.RuntimeData == null ||
                gridManager == null || monsterUnit.MainGridIndex < 0)
                return new MonsterAIPlan();

            if (monsterUnit.RuntimeData.NocturnPortalBlockedByOccupant &&
                TryBuildPortalRecoveryPlan(monsterUnit, gridManager, out MonsterAIPlan recoveryPlan))
                return recoveryPlan;

            bool firstTurn = IsFirstTurn(monsterUnit.RuntimeData);
            bool nearby = GetBestHitCount(SlashSkillId, monsterUnit.MainGridIndex,
                gridManager, out _) > 0 ||
                GetBestHitCount(ThrustSkillId, monsterUnit.MainGridIndex,
                gridManager, out _) > 0;

            // 일반 공격이 가능하더라도 끌어당긴 후 28의 예상 적중 수가
            // 현재 27/28 단일 공격의 최대 적중 수보다 많으면 당기기 연계를 우선합니다.
            // 첫 턴의 26-27 / 29-28 고정 규칙은 변경하지 않습니다.
            bool preferPull = !firstTurn && ShouldPreferPullAttack(monsterUnit, gridManager);
            int[] order = firstTurn ? new[] { 0 } :
                (!nearby || preferPull ? new[] { 2, 1, 0 } : new[] { 1, 2, 0 });
            foreach (int pattern in order)
            {
                MonsterAIPlan candidate = new();
                int nextOffset = PickForwardSlotOffset();
                bool built = pattern switch
                {
                    0 => TryBuildMoveAttackThenPullAttack(
                        candidate, monsterUnit, gridManager, nextOffset),
                    1 => TryBuildDoubleAttackThenMoveAttack(
                        candidate, monsterUnit, gridManager, nextOffset),
                    _ => TryBuildPullAttackThenMoveAttack(
                        candidate, monsterUnit, gridManager, nextOffset)
                };
                if (built && IsCompleteNocturnPlan(candidate))
                    return candidate;
            }

            // 모든 후보가 실패하면 예외 원인을 콘솔에서 확인할 수 있도록 남깁니다.
            UnityEngine.Debug.LogWarning(
                $"[NocturnAI] 행동 예약 후보 없음: Monster={monsterUnit.RuntimeData.MonsterId}, " +
                $"Turn={monsterUnit.RuntimeData.TurnCount}, Grid={monsterUnit.MainGridIndex}, " +
                $"FirstTurn={firstTurn}, Nearby={nearby}");
            return new MonsterAIPlan();
        }

        /// <summary>
        /// 당기기 후 28이 현재 위치에서의 일반 공격보다 더 많은 대상을
        /// 적중시킬 수 있으면 당기기 패턴을 우선합니다.
        /// 두 번째 슬롯의 이동 가능 여부는 실제 패턴 생성 단계에서 검증합니다.
        /// </summary>
        private bool ShouldPreferPullAttack(MonsterUnit monsterUnit, GridManager gridManager)
        {
            int origin = monsterUnit.MainGridIndex;
            if (!TryFindSafePullTarget(monsterUnit, origin, gridManager,
                    out _, out BattleDirection pullDirection))
                return false;

            int immediateHits = Mathf.Max(
                GetBestHitCount(ThrustSkillId, origin, gridManager, out _),
                GetBestHitCount(SlashSkillId, origin, gridManager, out _));
            Dictionary<int, int> pulledPositions = PredictPullPositions(
                monsterUnit, origin, gridManager, pullDirection);
            int pulledHits = CountPredictedHitsInDirection(
                SlashSkillId, origin, gridManager, pullDirection, pulledPositions);
            return pulledHits > immediateHits;
        }

        private bool TryBuildPortalRecoveryPlan(
            MonsterUnit monsterUnit, GridManager gridManager, out MonsterAIPlan plan)
        {
            plan = new MonsterAIPlan();
            if (!TryAddRegularMoveCombo(plan, monsterUnit, gridManager,
                    out Vector2Int step, out int walkDestination))
                return false;

            List<BattleCharacter> candidates = FindPlayersInSkillRange(
                PortalSkillId, walkDestination, gridManager);
            if (TryFindPortalTarget(monsterUnit, candidates, gridManager,
                    out _, out Vector2Int portalOffset, out int portalDestination,
                    out BattleDirection attackDirection, out _, walkDestination))
            {
                AddPortalCombo(plan, portalOffset - step, portalDestination, attackDirection, 1, 0);
            }

            return true;
        }

        private bool TryBuildMoveAttackThenPullAttack(
            MonsterAIPlan plan, MonsterUnit monsterUnit,
            GridManager gridManager, int nextOffset)
        {
            // 가장 먼 대상 한 명만 고집하면 이동 후 끌어당기기 패턴이
            // 다른 유효한 대상이 있어도 누락될 수 있으므로 후보를 모두 확인한다.
            List<BattleCharacter> targets = FindPlayersInSkillRange(
                PortalSkillId, monsterUnit.MainGridIndex, gridManager);
            if (targets.Count == 0)
                return false;

            int start = BattleRandom.Range(0, targets.Count);
            for (int i = 0; i < targets.Count; i++)
            {
                List<BattleCharacter> oneTarget = new() { targets[(start + i) % targets.Count] };
                if (!TryFindPortalTarget(monsterUnit, oneTarget, gridManager,
                        out _, out Vector2Int offset, out int destination,
                        out BattleDirection attackDirection, out _))
                    continue;

                // 이동 전 점유 정보로 이동 후 당기기의 성공 여부를 확정하지 않습니다.
                // 당기기는 이후 슬롯이므로 캐릭터의 위치도 달라질 수 있습니다.
                BattleDirection pullDirection;
                if (!TryFindSafePullTarget(monsterUnit, destination, gridManager,
                        out _, out pullDirection))
                    pullDirection = GetDirectionTowardNearestPlayer(destination, gridManager);

                AddPortalCombo(plan, offset, destination, attackDirection, 0, 0);
                AddPullCombo(plan, monsterUnit, destination, gridManager,
                    pullDirection, nextOffset, 0);
                return true;
            }
            return false;
        }

        private bool TryBuildDoubleAttackThenMoveAttack(
            MonsterAIPlan plan, MonsterUnit monsterUnit,
            GridManager gridManager, int nextOffset)
        {
            // 일반 공격 연속 사용 조합: 28-28, 27-28, 28-27.
            string[][] combinations =
            {
                new[] { SlashSkillId, SlashSkillId },
                new[] { ThrustSkillId, SlashSkillId },
                new[] { SlashSkillId, ThrustSkillId }
            };
            int first = BattleRandom.Range(0, combinations.Length);
            for (int i = 0; i < combinations.Length; i++)
            {
                string[] attacks = combinations[(first + i) % combinations.Length];
                if (!TryFindHittableTarget(attacks[0], monsterUnit.MainGridIndex,
                        gridManager, out BattleCharacter attackedTarget,
                        out BattleDirection direction))
                    continue;
                if (CountHitsInDirection(attacks[1], monsterUnit.MainGridIndex,
                        gridManager, direction) <= 0)
                    continue;

                List<BattleCharacter> targets = FindPlayersInSkillRange(
                    PortalSkillId, monsterUnit.MainGridIndex, gridManager);
                targets.Remove(attackedTarget);
                if (!TryFindPortalTarget(monsterUnit, targets, gridManager,
                        out _, out Vector2Int offset, out int destination,
                        out BattleDirection attackDirection, out _))
                    continue;

                const int attackGroup = 90;
                plan.Add(new MonsterAIAction(attacks[0], Vector2Int.zero,
                    MonsterAISlotPreference.Front, attackGroup, 0,
                    monsterUnit.MainGridIndex, true, direction));
                plan.Add(new MonsterAIAction(attacks[1], Vector2Int.zero,
                    MonsterAISlotPreference.SameSlot, attackGroup, 1,
                    monsterUnit.MainGridIndex, true, direction));
                AddPortalCombo(plan, offset, destination, attackDirection, nextOffset, 0);
                return true;
            }
            return false;
        }

        private bool TryBuildPullAttackThenMoveAttack(
            MonsterAIPlan plan, MonsterUnit monsterUnit,
            GridManager gridManager, int nextOffset)
        {
            if (!TryFindSafePullTarget(monsterUnit, monsterUnit.MainGridIndex,
                    gridManager, out BattleCharacter target,
                    out BattleDirection direction))
                return false;

            if (!TryFindPortalTargetAfterPull(monsterUnit, target, direction,
                    gridManager, out Vector2Int offset, out int destination,
                    out BattleDirection attackDirection, out _, true))
            {
                // 끌어오기 이후의 이동 후보가 없으면 다른 대상도 확인한다.
                if (!TryFindAlternatePortalAfterPull(monsterUnit, gridManager,
                        direction, out offset, out destination, out attackDirection))
                    return false;
            }

            AddPullCombo(plan, monsterUnit, monsterUnit.MainGridIndex,
                gridManager, direction, 0, 0);
            AddPortalCombo(plan, offset, destination, attackDirection, nextOffset, 0, true);
            return true;
        }

        private bool TryFindAlternatePortalAfterPull(
            MonsterUnit monsterUnit, GridManager gridManager,
            BattleDirection pullDirection, out Vector2Int moveOffset,
            out int destinationGridIndex, out BattleDirection attackDirection)
        {
            moveOffset = Vector2Int.zero;
            destinationGridIndex = -1;
            attackDirection = BattleDirection.Right;

            Dictionary<int, int> predicted = PredictPullPositions(
                monsterUnit, monsterUnit.MainGridIndex, gridManager, pullDirection);
            List<BattleCharacter> candidates = FindPlayersInSkillRange(
                PortalSkillId, monsterUnit.MainGridIndex, gridManager);
            Vector2Int origin = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
            int start = candidates.Count > 0 ? BattleRandom.Range(0, candidates.Count) : 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                BattleCharacter candidate = candidates[(start + i) % candidates.Count];
                if (predicted.ContainsKey(candidate.CurrentGridIndex))
                    continue;
                Vector2Int targetCoord = gridManager.IndexToCoord(candidate.CurrentGridIndex);
                if (!TryGetPortalLanding(monsterUnit, targetCoord, candidate.RuntimeData.Direction,
                        gridManager, predicted, out Vector2Int landing, out BattleDirection direction))
                    continue;

                moveOffset = landing - origin;
                destinationGridIndex = gridManager.CoordToIndex(landing);
                attackDirection = direction;
                return true;
            }
            return false;
        }

        private static bool IsCompleteNocturnPlan(MonsterAIPlan plan)
        {
            if (plan == null || plan.Actions.Count != 4)
                return false;

            int firstOffset = plan.Actions[0].SlotOffset;
            int secondOffset = -1;
            int firstCount = 0;
            int secondCount = 0;
            int moveCount = 0;
            foreach (MonsterAIAction action in plan.Actions)
            {
                if (action == null) return false;
                if (action.SkillId == PortalSkillId) moveCount++;
                if (action.SlotOffset == firstOffset)
                {
                    firstCount++;
                }
                else
                {
                    if (secondOffset < 0) secondOffset = action.SlotOffset;
                    if (action.SlotOffset != secondOffset) return false;
                    secondCount++;
                }
            }
            return firstCount == 2 && secondCount == 2 && moveCount == 1 &&
                   firstOffset == 0 && secondOffset > firstOffset && secondOffset <= 3;
        }

        private bool TryAddRegularMoveCombo(
            MonsterAIPlan plan, MonsterUnit monsterUnit, GridManager gridManager,
            out Vector2Int moveOffset, out int destinationGridIndex)
        {
            moveOffset = GetBestFallbackMoveTowardNearestPlayer(monsterUnit, gridManager, MoveSkillId);
            destinationGridIndex = GetDestinationGridIndex(monsterUnit, moveOffset, gridManager);
            if (moveOffset == Vector2Int.zero || destinationGridIndex < 0)
                return false;

            const int moveGroup = 60;
            plan.Add(new MonsterAIAction(MoveSkillId, moveOffset,
                MonsterAISlotPreference.Front, moveGroup, 0));

            if (!TryPickAttackFromOrigin(destinationGridIndex, gridManager,
                    out string skillId, out BattleDirection direction))
            {
                skillId = ThrustSkillId;
                direction = GetDirectionTowardNearestPlayer(destinationGridIndex, gridManager);
            }

            plan.Add(new MonsterAIAction(skillId, Vector2Int.zero,
                MonsterAISlotPreference.SameSlot, moveGroup, 1,
                destinationGridIndex, true, direction));
            return true;
        }


        private BattleDirection GetDirectionTowardNearestPlayer(
            int originGridIndex,
            GridManager gridManager)
        {
            if (originGridIndex < 0 || gridManager == null)
                return BattleDirection.Right;

            BattleCharacter[] players = FindPlayers();
            Vector2Int originCoord = gridManager.IndexToCoord(originGridIndex);
            BattleCharacter nearest = null;
            int nearestDistance = int.MaxValue;

            for (int i = 0; i < players.Length; i++)
            {
                BattleCharacter player = players[i];

                if (!IsAlivePlayer(player) || player.CurrentGridIndex < 0)
                    continue;

                Vector2Int playerCoord = gridManager.IndexToCoord(player.CurrentGridIndex);
                int distance = Mathf.Abs(playerCoord.x - originCoord.x) +
                               Mathf.Abs(playerCoord.y - originCoord.y);

                if (distance < nearestDistance)
                {
                    nearest = player;
                    nearestDistance = distance;
                }
            }

            if (nearest == null)
                return BattleDirection.Right;

            Vector2Int nearestCoord = gridManager.IndexToCoord(nearest.CurrentGridIndex);
            return nearestCoord.x < originCoord.x
                ? BattleDirection.Left
                : BattleDirection.Right;
        }

        // The shadow indicator and timeline hover must use the same reserved landing cell.
        internal static int GetPortalDestinationGridIndex(MonsterReservedCommand command)
        {
            return command != null && command.IsPortalMove ? command.RangeOriginGridIndex : -1;
        }

        private void AddPortalCombo(
            MonsterAIPlan plan,
            Vector2Int portalOffset,
            int portalGridIndex,
            BattleDirection attackDirection,
            int slotOffset,
            int priorityBase,
            bool keepPredictedAttackDirection = false)
        {
            if (plan == null)
                return;

            const int portalGroup = 10;

            plan.Add(new MonsterAIAction(
                PortalSkillId,
                portalOffset,
                MonsterAISlotPreference.Front,
                portalGroup,
                priorityBase,
                portalGridIndex,
                false,
                BattleDirection.Right,
                true,
                slotOffset));

            // 포탈 이동 후에는 27으로 공격하며 후방 대상을 향하도록 고정합니다.
            // 다른 캐릭터가 옆에 있더라도 공격 방향을 반대로 바꾸지 않습니다.
            string portalAttackSkill = ThrustSkillId;
            BattleDirection finalPortalDirection = attackDirection;

            plan.Add(new MonsterAIAction(
                portalAttackSkill,
                Vector2Int.zero,
                MonsterAISlotPreference.SameSlot,
                portalGroup,
                priorityBase + 1,
                portalGridIndex,
                true,
                finalPortalDirection,
                false,
                slotOffset));
        }

        private void AddPullCombo(
            MonsterAIPlan plan,
            MonsterUnit monsterUnit,
            int originGridIndex,
            GridManager gridManager,
            BattleDirection pullDirection,
            int slotOffset,
            int priorityBase)
        {
            if (plan == null)
                return;

            const int pullGroup = 20;
            plan.Add(new MonsterAIAction(
                PullSkillId, Vector2Int.zero, MonsterAISlotPreference.Front,
                pullGroup, priorityBase, originGridIndex, true,
                pullDirection, false, slotOffset));

            // 29 이후 이동한 캐릭터의 예상 좌표를 고려하여 28을 연계합니다.
            // 다음 공격은 당기기와 같은 슬롯에 항상 예약합니다.
            // 당기기 이후 예상 적중이 0이어도 캐릭터가 이전 슬롯에서 이동할 수 있으므로
            // 28을 생략하지 않고 해당 방향의 공격으로 연계합니다.
            string attackSkill = SlashSkillId;
            plan.Add(new MonsterAIAction(
                attackSkill, Vector2Int.zero, MonsterAISlotPreference.SameSlot,
                pullGroup, priorityBase + 1, originGridIndex, true,
                pullDirection, false, slotOffset));
        }

        private int CountPredictedHitsInDirection(
            string skillId, int originGridIndex, GridManager gridManager,
            BattleDirection direction, Dictionary<int, int> predictedPositions)
        {
            MonsterSkillData skillData = DataManager.Instance?.MonsterSkillDatabase?.Get(skillId);
            RangeDatabase rangeDatabase = DataManager.Instance?.RangeDatabase;
            if (skillData == null || rangeDatabase == null || gridManager == null ||
                string.IsNullOrWhiteSpace(skillData.RangeId))
                return 0;

            List<int> range = BattleRangeCalculator.GetDirectionRangeIndices(
                originGridIndex, skillData.RangeId, direction, rangeDatabase, gridManager);
            if (range == null || range.Count == 0)
                return 0;

            HashSet<int> cells = new(range);
            int hits = 0;
            foreach (BattleCharacter player in FindPlayers())
            {
                if (!IsAlivePlayer(player) || player.CurrentGridIndex < 0)
                    continue;

                int position = predictedPositions != null &&
                               predictedPositions.TryGetValue(player.CurrentGridIndex, out int next)
                    ? next : player.CurrentGridIndex;
                if (cells.Contains(position))
                    hits++;
            }
            return hits;
        }

        private Dictionary<int, int> PredictPullPositions(
            MonsterUnit monsterUnit, int originGridIndex, GridManager gridManager,
            BattleDirection direction)
        {
            Dictionary<int, int> predicted = new();
            if (monsterUnit == null || originGridIndex < 0 || gridManager == null)
                return predicted;

            MonsterSkillData pullData = DataManager.Instance?.MonsterSkillDatabase?.Get(PullSkillId);
            RangeDatabase rangeDatabase = DataManager.Instance?.RangeDatabase;
            if (pullData == null || rangeDatabase == null || string.IsNullOrWhiteSpace(pullData.RangeId))
                return predicted;

            List<int> range = BattleRangeCalculator.GetDirectionRangeIndices(
                originGridIndex, pullData.RangeId, direction, rangeDatabase, gridManager);
            if (range == null)
                return predicted;

            HashSet<int> affected = new(range);
            Vector2Int delta = direction == BattleDirection.Left
                ? Vector2Int.right : Vector2Int.left;
            BattleCharacter[] players = FindPlayers();
            foreach (BattleCharacter player in players)
            {
                if (!IsAlivePlayer(player) || player.CurrentGridIndex < 0 ||
                    !affected.Contains(player.CurrentGridIndex))
                    continue;

                Vector2Int nextCoord = gridManager.IndexToCoord(player.CurrentGridIndex) + delta;
                if (!gridManager.IsValidCoord(nextCoord))
                    continue;
                int next = gridManager.CoordToIndex(nextCoord);
                // 이미 차지된 칸이나 녹턴의 점유 칸으로는 당겨지지 않는 것으로 예측합니다.
                // 실제 GrabEffect와 동일하게 장애물과 유닛 점유를 검사합니다.
                // 이동 불가 그리드 효과가 있으면 당기기는 실패하며 원래 칸을 유지합니다.
                if (BattleOccupancyService.IsOccupiedByAnyUnit(next, player.CharacterId) ||
                    IsGridEffectBlocked(next) ||
                    BattleEquipmentEffectService.IsForcedMoveImmune(player.RuntimeData) ||
                    WouldPullTargetIntoNocturn(monsterUnit, originGridIndex,
                        player.CurrentGridIndex, direction, gridManager))
                    continue;
                predicted[player.CurrentGridIndex] = next;
            }
            return predicted;
        }

        private int GetDestinationGridIndex(
            MonsterUnit monsterUnit,
            Vector2Int moveOffset,
            GridManager gridManager)
        {
            if (monsterUnit == null ||
                monsterUnit.MainGridIndex < 0 ||
                gridManager == null)
            {
                return -1;
            }

            Vector2Int currentCoord = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
            Vector2Int destinationCoord = currentCoord + moveOffset;

            return gridManager.IsValidCoord(destinationCoord)
                ? gridManager.CoordToIndex(destinationCoord)
                : -1;
        }

        private int CountHitsInDirection(
            string skillId,
            int originGridIndex,
            GridManager gridManager,
            BattleDirection direction)
        {
            MonsterSkillData skillData =
                DataManager.Instance?.MonsterSkillDatabase?.Get(skillId);
            RangeDatabase rangeDatabase = DataManager.Instance?.RangeDatabase;
            if (skillData == null || rangeDatabase == null ||
                string.IsNullOrWhiteSpace(skillData.RangeId) || skillData.RangeId == "0")
                return 0;

            List<int> indices = BattleRangeCalculator.GetDirectionRangeIndices(
                originGridIndex, skillData.RangeId, direction, rangeDatabase, gridManager);
            if (indices == null || indices.Count == 0)
                return 0;

            HashSet<int> hitCells = new(indices);
            int hits = 0;
            foreach (BattleCharacter player in FindPlayers())
            {
                if (IsAlivePlayer(player) && player.CurrentGridIndex >= 0 &&
                    hitCells.Contains(player.CurrentGridIndex))
                    hits++;
            }
            return hits;
        }

        private bool TryPickAttackFromOrigin(
            int originGridIndex,
            GridManager gridManager,
            out string selectedSkillId,
            out BattleDirection selectedDirection,
            Dictionary<int, int> predictedPositions = null)
        {
            selectedSkillId = string.Empty;
            selectedDirection = BattleDirection.Right;

            if (originGridIndex < 0 || gridManager == null)
                return false;

            int thrustBestHits = GetBestHitCount(
                ThrustSkillId,
                originGridIndex,
                gridManager,
                out BattleDirection thrustDirection, predictedPositions);

            int slashBestHits = GetBestHitCount(
                SlashSkillId,
                originGridIndex,
                gridManager,
                out BattleDirection slashDirection, predictedPositions);

            if (thrustBestHits <= 0 && slashBestHits <= 0)
                return false;

            // 16번은 위아래까지 맞힐 수 있으므로 적중 인원이 더 많으면 반드시 우선합니다.
            if (slashBestHits > thrustBestHits)
            {
                selectedSkillId = SlashSkillId;
                selectedDirection = slashDirection;
                return true;
            }

            if (thrustBestHits > slashBestHits)
            {
                selectedSkillId = ThrustSkillId;
                selectedDirection = thrustDirection;
                return true;
            }

            // 적중 인원이 같으면 15/16을 균등하게 선택합니다.
            bool useSlash = BattleRandom.Range(0, 2) == 0;
            selectedSkillId = useSlash ? SlashSkillId : ThrustSkillId;
            selectedDirection = useSlash ? slashDirection : thrustDirection;
            return true;
        }

        /// <summary>
        /// 양방향으로 공격이 가능한 경우 맵 중앙을 향한 방향을 먼저 검사합니다.
        /// 좌우 가장자리까지 남은 칸 수로 판단하므로 맵 크기가 달라도 적용됩니다.
        /// </summary>
        private static BattleDirection[] GetInwardFirstDirections(
            int originGridIndex, GridManager gridManager)
        {
            BattleDirection inward = BattleDirection.Right;
            if (gridManager != null && originGridIndex >= 0)
            {
                Vector2Int origin = gridManager.IndexToCoord(originGridIndex);
                int leftSpace = 0;
                int rightSpace = 0;
                while (gridManager.IsValidCoord(origin + Vector2Int.left * (leftSpace + 1)))
                    leftSpace++;
                while (gridManager.IsValidCoord(origin + Vector2Int.right * (rightSpace + 1)))
                    rightSpace++;
                inward = rightSpace >= leftSpace ? BattleDirection.Right : BattleDirection.Left;
            }
            return inward == BattleDirection.Right
                ? new[] { BattleDirection.Right, BattleDirection.Left }
                : new[] { BattleDirection.Left, BattleDirection.Right };
        }

        private int GetBestHitCount(
            string skillId,
            int originGridIndex,
            GridManager gridManager,
            out BattleDirection selectedDirection,
            Dictionary<int, int> predictedPositions = null)
        {
            selectedDirection = BattleDirection.Right;

            MonsterSkillData skillData =
                DataManager.Instance?.MonsterSkillDatabase?.Get(skillId);
            RangeDatabase rangeDatabase = DataManager.Instance?.RangeDatabase;

            if (skillData == null || rangeDatabase == null ||
                string.IsNullOrWhiteSpace(skillData.RangeId) || skillData.RangeId == "0")
            {
                return 0;
            }

            BattleCharacter[] players = FindPlayers();
            BattleDirection[] directions = GetInwardFirstDirections(originGridIndex, gridManager);

            int bestHits = 0;

            for (int i = 0; i < directions.Length; i++)
            {
                List<int> rangeIndices = BattleRangeCalculator.GetDirectionRangeIndices(
                    originGridIndex,
                    skillData.RangeId,
                    directions[i],
                    rangeDatabase,
                    gridManager);

                if (rangeIndices == null || rangeIndices.Count <= 0)
                    continue;

                HashSet<int> rangeSet = new(rangeIndices);
                int hitCount = 0;

                for (int j = 0; j < players.Length; j++)
                {
                    BattleCharacter player = players[j];

                    if (!IsAlivePlayer(player) || player.CurrentGridIndex < 0)
                        continue;
                    int playerIndex = player.CurrentGridIndex;
                    if (predictedPositions != null && predictedPositions.TryGetValue(
                            playerIndex, out int predictedIndex))
                        playerIndex = predictedIndex;
                    if (rangeSet.Contains(playerIndex))
                        hitCount++;
                }

                if (hitCount > bestHits)
                {
                    bestHits = hitCount;
                    selectedDirection = directions[i];
                }
            }

            return bestHits;
        }

        private bool TryFindHittableTarget(
            string skillId,
            int originGridIndex,
            GridManager gridManager,
            out BattleCharacter selectedTarget,
            out BattleDirection selectedDirection)
        {
            selectedTarget = null;
            selectedDirection = BattleDirection.Right;

            MonsterSkillData skillData =
                DataManager.Instance?.MonsterSkillDatabase?.Get(skillId);
            RangeDatabase rangeDatabase = DataManager.Instance?.RangeDatabase;

            if (skillData == null ||
                rangeDatabase == null ||
                string.IsNullOrWhiteSpace(skillData.RangeId) ||
                skillData.RangeId == "0")
            {
                return false;
            }

            BattleCharacter[] players = FindPlayers();
            BattleDirection[] directions = GetInwardFirstDirections(originGridIndex, gridManager);

            for (int directionIndex = 0; directionIndex < directions.Length; directionIndex++)
            {
                BattleDirection direction = directions[directionIndex];
                List<int> rangeIndices =
                    BattleRangeCalculator.GetDirectionRangeIndices(
                        originGridIndex,
                        skillData.RangeId,
                        direction,
                        rangeDatabase,
                        gridManager);

                if (rangeIndices == null || rangeIndices.Count <= 0)
                    continue;

                HashSet<int> rangeSet = new(rangeIndices);

                for (int playerIndex = 0; playerIndex < players.Length; playerIndex++)
                {
                    BattleCharacter player = players[playerIndex];

                    if (!IsAlivePlayer(player) || player.CurrentGridIndex < 0)
                        continue;

                    if (!rangeSet.Contains(player.CurrentGridIndex))
                        continue;

                    selectedTarget = player;
                    selectedDirection = direction;
                    return true;
                }
            }

            return false;
        }

        private bool TryFindSafePullTarget(
            MonsterUnit monsterUnit,
            int originGridIndex,
            GridManager gridManager,
            out BattleCharacter selectedTarget,
            out BattleDirection selectedDirection)
        {
            selectedTarget = null;
            selectedDirection = BattleDirection.Right;

            if (monsterUnit == null || originGridIndex < 0 || gridManager == null)
                return false;

            MonsterSkillData skillData =
                DataManager.Instance?.MonsterSkillDatabase?.Get(PullSkillId);
            RangeDatabase rangeDatabase = DataManager.Instance?.RangeDatabase;

            if (skillData == null || rangeDatabase == null ||
                string.IsNullOrWhiteSpace(skillData.RangeId) || skillData.RangeId == "0")
            {
                return false;
            }

            BattleCharacter[] players = FindPlayers();
            BattleDirection[] directions = GetInwardFirstDirections(originGridIndex, gridManager);

            int bestPredictedHits = -1;
            for (int directionIndex = 0; directionIndex < directions.Length; directionIndex++)
            {
                BattleDirection direction = directions[directionIndex];
                List<int> rangeIndices = BattleRangeCalculator.GetDirectionRangeIndices(
                    originGridIndex,
                    skillData.RangeId,
                    direction,
                    rangeDatabase,
                    gridManager);

                if (rangeIndices == null || rangeIndices.Count <= 0)
                    continue;

                HashSet<int> rangeSet = new(rangeIndices);
                BattleCharacter firstTarget = null;
                bool wouldCollideWithNocturn = false;

                for (int playerIndex = 0; playerIndex < players.Length; playerIndex++)
                {
                    BattleCharacter player = players[playerIndex];

                    if (!IsAlivePlayer(player) || player.CurrentGridIndex < 0 ||
                        !rangeSet.Contains(player.CurrentGridIndex))
                    {
                        continue;
                    }

                    firstTarget ??= player;

                    if (WouldPullTargetIntoNocturn(
                            monsterUnit,
                            originGridIndex,
                            player.CurrentGridIndex,
                            direction,
                            gridManager))
                    {
                        wouldCollideWithNocturn = true;
                        break;
                    }
                }

                if (firstTarget != null && !wouldCollideWithNocturn)
                {
                    Dictionary<int, int> predicted = PredictPullPositions(
                        monsterUnit, originGridIndex, gridManager, direction);
                    int hits = CountPredictedHitsInDirection(
                        SlashSkillId, originGridIndex, gridManager, direction, predicted);
                    if (hits > bestPredictedHits)
                    {
                        bestPredictedHits = hits;
                        selectedTarget = firstTarget;
                        selectedDirection = direction;
                    }
                }
            }

            return selectedTarget != null;
        }

        private bool WouldPullTargetIntoNocturn(
            MonsterUnit monsterUnit,
            int predictedMonsterMainGridIndex,
            int targetGridIndex,
            BattleDirection pullDirection,
            GridManager gridManager)
        {
            if (monsterUnit == null || predictedMonsterMainGridIndex < 0 ||
                targetGridIndex < 0 || gridManager == null)
            {
                return false;
            }

            Vector2Int pullOffset = pullDirection == BattleDirection.Left
                ? Vector2Int.right
                : Vector2Int.left;
            Vector2Int targetCoord = gridManager.IndexToCoord(targetGridIndex);
            Vector2Int pulledCoord = targetCoord + pullOffset;

            if (!gridManager.IsValidCoord(pulledCoord))
                return false;

            int pulledGridIndex = gridManager.CoordToIndex(pulledCoord);
            Vector2Int currentMainCoord = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
            Vector2Int predictedMainCoord = gridManager.IndexToCoord(predictedMonsterMainGridIndex);
            Vector2Int predictedOffset = predictedMainCoord - currentMainCoord;

            if (monsterUnit.OccupiedGridIndices == null || monsterUnit.OccupiedGridIndices.Count <= 0)
                return pulledGridIndex == predictedMonsterMainGridIndex;

            for (int i = 0; i < monsterUnit.OccupiedGridIndices.Count; i++)
            {
                int occupiedGridIndex = monsterUnit.OccupiedGridIndices[i];

                if (occupiedGridIndex < 0)
                    continue;

                Vector2Int occupiedCoord = gridManager.IndexToCoord(occupiedGridIndex) + predictedOffset;

                if (gridManager.IsValidCoord(occupiedCoord) &&
                    gridManager.CoordToIndex(occupiedCoord) == pulledGridIndex)
                {
                    return true;
                }
            }

            return false;
        }

        private List<BattleCharacter> FindPlayersInSkillRange(
            string skillId,
            int originGridIndex,
            GridManager gridManager)
        {
            List<BattleCharacter> result = new();

            if (string.IsNullOrWhiteSpace(skillId) || originGridIndex < 0 || gridManager == null)
                return result;

            MonsterSkillData skillData =
                DataManager.Instance?.MonsterSkillDatabase?.Get(skillId);
            RangeDatabase rangeDatabase = DataManager.Instance?.RangeDatabase;

            if (skillData == null || rangeDatabase == null ||
                string.IsNullOrWhiteSpace(skillData.RangeId) || skillData.RangeId == "0")
            {
                return result;
            }

            List<int> rangeIndices = BattleRangeCalculator.GetSelectionRangeIndices(
                originGridIndex,
                skillData.RangeId,
                rangeDatabase,
                gridManager);

            if (rangeIndices == null || rangeIndices.Count <= 0)
                return result;

            HashSet<int> rangeSet = new(rangeIndices);
            BattleCharacter[] players = FindPlayers();

            for (int i = 0; i < players.Length; i++)
            {
                BattleCharacter player = players[i];

                if (!IsAlivePlayer(player) || player.CurrentGridIndex < 0)
                    continue;

                if (rangeSet.Contains(player.CurrentGridIndex))
                    result.Add(player);
            }

            return result;
        }

        private bool TryFindPortalTargetAfterPull(
            MonsterUnit monsterUnit,
            BattleCharacter pullTarget,
            BattleDirection pullDirection,
            GridManager gridManager,
            out Vector2Int moveOffset,
            out int destinationGridIndex,
            out BattleDirection attackDirection,
            out bool useRegularMove,
            bool otherCharacterOnly = false)
        {
            moveOffset = Vector2Int.zero;
            destinationGridIndex = -1;
            attackDirection = BattleDirection.Right;
            useRegularMove = false;

            if (monsterUnit == null || pullTarget == null ||
                pullTarget.CurrentGridIndex < 0 || gridManager == null)
            {
                return false;
            }

            Dictionary<int, int> predictedPositions = PredictPullPositions(
                monsterUnit, monsterUnit.MainGridIndex, gridManager, pullDirection);
            if (!predictedPositions.ContainsKey(pullTarget.CurrentGridIndex))
                return false;

            MonsterSkillData portalSkillData =
                DataManager.Instance?.MonsterSkillDatabase?.Get(PortalSkillId);
            RangeDatabase rangeDatabase = DataManager.Instance?.RangeDatabase;

            if (portalSkillData == null || rangeDatabase == null ||
                string.IsNullOrWhiteSpace(portalSkillData.RangeId) || portalSkillData.RangeId == "0")
            {
                return false;
            }

            List<int> portalRange = BattleRangeCalculator.GetSelectionRangeIndices(
                monsterUnit.MainGridIndex,
                portalSkillData.RangeId,
                rangeDatabase,
                gridManager);

            if (portalRange == null || portalRange.Count <= 0)
                return false;

            HashSet<int> portalRangeSet = new(portalRange);
            BattleCharacter[] players = FindPlayers();
            Vector2Int monsterCoord = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
            int farthestDistance = int.MinValue;
            List<(Vector2Int Landing, BattleDirection Direction)> farthestLandings = new();

            for (int i = 0; i < players.Length; i++)
            {
                BattleCharacter candidate = players[i];

                if (!IsAlivePlayer(candidate) || candidate.CurrentGridIndex < 0 ||
                    (otherCharacterOnly && candidate.CharacterId == pullTarget.CharacterId))
                    continue;

                int candidateGridIndex = predictedPositions.TryGetValue(
                    candidate.CurrentGridIndex, out int nextCandidateIndex)
                    ? nextCandidateIndex : candidate.CurrentGridIndex;
                if (!portalRangeSet.Contains(candidateGridIndex))
                    continue;

                Vector2Int candidateCoord = gridManager.IndexToCoord(candidateGridIndex);
                if (!TryGetPortalLanding(monsterUnit, candidateCoord, candidate.RuntimeData.Direction,
                        gridManager, predictedPositions, out Vector2Int landing,
                        out BattleDirection candidateAttackDirection))
                    continue;

                int distance = Mathf.Abs(candidateCoord.x - monsterCoord.x) +
                               Mathf.Abs(candidateCoord.y - monsterCoord.y);

                if (distance > farthestDistance)
                {
                    farthestDistance = distance;
                    farthestLandings.Clear();
                }

                if (distance == farthestDistance)
                    farthestLandings.Add((landing, candidateAttackDirection));
            }

            if (farthestLandings.Count <= 0)
                return false;

            int selectedIndex = BattleRandom.Range(0, farthestLandings.Count);
            var selectedLanding = farthestLandings[selectedIndex];
            moveOffset = selectedLanding.Landing - monsterCoord;
            destinationGridIndex = gridManager.CoordToIndex(selectedLanding.Landing);
            attackDirection = selectedLanding.Direction;
            return true;
        }

        private bool TryFindPortalTarget(
            MonsterUnit monsterUnit,
            List<BattleCharacter> candidates,
            GridManager gridManager,
            out BattleCharacter selectedTarget,
            out Vector2Int moveOffset,
            out int destinationGridIndex,
            out BattleDirection attackDirection,
            out bool useRegularMove,
            int excludedDestination = -1)
        {
            selectedTarget = null;
            moveOffset = Vector2Int.zero;
            destinationGridIndex = -1;
            attackDirection = BattleDirection.Right;
            useRegularMove = false;

            if (monsterUnit == null || candidates == null || gridManager == null)
                return false;

            Vector2Int monsterCoord = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
            int farthestDistance = int.MinValue;
            List<(BattleCharacter Target, Vector2Int Landing, BattleDirection Direction)> farthestLandings = new();

            for (int i = 0; i < candidates.Count; i++)
            {
                BattleCharacter candidate = candidates[i];
                if (!IsAlivePlayer(candidate) || candidate.CurrentGridIndex < 0)
                    continue;

                Vector2Int targetCoord = gridManager.IndexToCoord(candidate.CurrentGridIndex);
                if (!TryGetPortalLanding(monsterUnit, targetCoord, candidate.RuntimeData.Direction,
                        gridManager, null, out Vector2Int landing, out BattleDirection direction,
                        excludedDestination))
                    continue;

                int distance = Mathf.Abs(targetCoord.x - monsterCoord.x) +
                               Mathf.Abs(targetCoord.y - monsterCoord.y);
                if (distance > farthestDistance)
                {
                    farthestDistance = distance;
                    farthestLandings.Clear();
                }

                if (distance == farthestDistance)
                    farthestLandings.Add((candidate, landing, direction));
            }

            if (farthestLandings.Count == 0)
                return false;

            int selectedIndex = BattleRandom.Range(0, farthestLandings.Count);
            var selectedLanding = farthestLandings[selectedIndex];
            selectedTarget = selectedLanding.Target;
            moveOffset = selectedLanding.Landing - monsterCoord;
            destinationGridIndex = gridManager.CoordToIndex(selectedLanding.Landing);
            attackDirection = selectedLanding.Direction;
            return true;
        }

        private bool TryGetPortalLanding(
            MonsterUnit monsterUnit, Vector2Int targetCoord, BattleDirection targetDirection,
            GridManager gridManager, Dictionary<int, int> predictedPositions,
            out Vector2Int landing, out BattleDirection attackDirection, int excludedDestination = -1)
        {
            return NocturnPortalLandingPolicy.TrySelect(
                targetCoord, targetDirection,
                coord =>
                {
                    if (!gridManager.IsValidCoord(coord))
                        return false;

                    int gridIndex = gridManager.CoordToIndex(coord);
                    return gridIndex != excludedDestination &&
                           IsPortalDestinationAvailable(monsterUnit, gridIndex, predictedPositions);
                },
                out landing, out attackDirection);
        }

        private bool IsPortalDestinationAvailable(
            MonsterUnit monsterUnit, int destinationGridIndex, Dictionary<int, int> predictedPositions)
        {
            if (destinationGridIndex == monsterUnit.MainGridIndex ||
                IsGridEffectBlocked(destinationGridIndex) ||
                BattleOccupancyService.IsOccupiedByMonster(destinationGridIndex, monsterUnit))
                return false;

            return !NocturnPortalLandingPolicy.IsCharacterOccupied(
                destinationGridIndex, predictedPositions,
                index => BattleOccupancyService.IsOccupiedByCharacter(index));
        }

        private bool IsGridEffectBlocked(int gridIndex)
        {
            BattleGridEffectController gridEffectController =
                Object.FindFirstObjectByType<BattleGridEffectController>(
                    FindObjectsInactive.Include);

            return gridEffectController != null &&
                   gridEffectController.IsBlocked(gridIndex);
        }
    }
}
