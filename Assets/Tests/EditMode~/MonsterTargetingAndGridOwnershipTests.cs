using NUnit.Framework;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Monster;
using System.Collections.Generic;
using UnityEngine;

public class MonsterTargetingAndGridOwnershipTests
{
    [Test]
    public void DiagonalApproach_UsesFreeAxisAndStopsAtOccupiedDestination()
    {
        var footprint = new[] { Vector2Int.zero };
        Vector2Int step = Vector2Int.right + Vector2Int.up;
        Assert.That(BattleMonsterTurnPlanner.ProjectReservedMoveOffset(
            footprint, Vector2Int.zero, step, cell => cell != Vector2Int.right), Is.EqualTo(step));
        Assert.That(BattleMonsterTurnPlanner.ProjectReservedMoveOffset(
            footprint, Vector2Int.zero, step, cell => cell != step), Is.Not.EqualTo(step));
        Assert.That(BattleMonsterTurnPlanner.ProjectReservedMoveOffset(
            footprint, Vector2Int.zero, step, cell => cell == step), Is.EqualTo(Vector2Int.zero));
    }

    [Test]
    public void LinkedRetreat_UsesEarlierVacatedCellAndFindsAnotherExit()
    {
        var previousRandom = BattleRandom.IsSeeded ? BattleRandom.Capture() : null;
        try
        {
            var starts = new[] { new Vector2Int(1, 1), new Vector2Int(1, 2) };
            var playerCells = new HashSet<Vector2Int> { new(0, 1), new(1, 0), new(2, 1) };
            for (int seed = 1; seed <= 24; seed++)
            {
                BattleRandom.SetSeed(seed);
                var moves = MonsterLinkedMoveScheduler.SelectMoves(0, 3, 2, SelectOffset);
                Assert.That(moves, Has.Count.EqualTo(2));
                Assert.That(moves[0].RequestIndex, Is.EqualTo(1));
                Assert.That(moves[0].Offset, Is.EqualTo(Vector2Int.right * 2));
                Assert.That(moves[1].RequestIndex, Is.EqualTo(0));
                Assert.That(moves[1].Slot, Is.GreaterThan(moves[0].Slot));
            }

            Vector2Int SelectOffset(int index, int slot, IReadOnlyList<MonsterLinkedMoveScheduler.Placement> previous,
                System.Predicate<Vector2Int> unused)
            {
                Vector2Int[] positions = (Vector2Int[])starts.Clone();
                foreach (var move in previous)
                    positions[move.RequestIndex] += Trace(move.RequestIndex, move.Offset);

                // Moving down is legal for Lancer but occupies Blight's only exit.
                Vector2Int down = Vector2Int.up * 2;
                Vector2Int right = Vector2Int.right * 2;
                if (unused(down) && Trace(index, down).y >= (index == 0 ? 2 : 1))
                    return down;
                if (index == 1 && unused(right) && Trace(index, right) != Vector2Int.zero)
                    return right;
                return Vector2Int.zero;

                Vector2Int Trace(int actor, Vector2Int offset) =>
                    BattleMonsterTurnPlanner.ProjectReservedMoveOffset(
                        new[] { positions[actor] }, Vector2Int.zero, offset,
                        cell => cell.x >= 0 && cell.x < 3 && cell.y >= 0 && cell.y < 4 &&
                                cell != positions[1 - actor] && !playerCells.Contains(cell));
            }
        }
        finally
        {
            BattleRandom.Restore(previousRandom);
        }
    }

    [Test]
    public void DraugrApproach_PrefersTheTargetRowOverACloserDiagonalPosition()
    {
        var candidates = new[] { (Vector2Int.right, false), (Vector2Int.up, false) };
        var step = DraugrAI.SelectCounterApproachStep(Vector2Int.zero, new Vector2Int(2, 1), candidates);
        Assert.That(step, Is.EqualTo(Vector2Int.up));
    }

    [Test]
    public void DraugrApproach_StaysOnTheTargetRowAndRejectsRetreat()
    {
        var target = new Vector2Int(2, 0);
        var withApproach = new[] { (Vector2Int.left, false), (new Vector2Int(1, 1), false), (Vector2Int.right, false) };
        var blocked = new[] { (Vector2Int.left, false), (new Vector2Int(1, 1), false) };
        Assert.That(DraugrAI.SelectCounterApproachStep(Vector2Int.zero, target, withApproach), Is.EqualTo(Vector2Int.right));
        Assert.That(DraugrAI.SelectCounterApproachStep(Vector2Int.zero, target, blocked), Is.EqualTo(Vector2Int.zero));
    }

    [Test]
    public void DraugrApproach_RejectsACloserRowWhenTheStepIncreasesTargetDistance()
    {
        var candidates = new[] { (new Vector2Int(-1, 1), false) };
        var step = DraugrAI.SelectCounterApproachStep(Vector2Int.zero, new Vector2Int(3, 1), candidates);
        Assert.That(step, Is.EqualTo(Vector2Int.zero));
    }

    [TestCase(BattleDirection.Left, true, true, BattleDirection.Left)]
    [TestCase(BattleDirection.Left, true, false, BattleDirection.Left)]
    [TestCase(BattleDirection.Left, false, true, BattleDirection.Right)]
    [TestCase(BattleDirection.Right, false, false, BattleDirection.Right)]
    public void VespaExecutionDirection_PrefersReservedUnlessOnlyOppositeHasTarget(
        BattleDirection reservedDirection,
        bool reservedHasTarget,
        bool oppositeHasTarget,
        BattleDirection expected)
    {
        Assert.That(VespaExecutionDirectionPolicy.Resolve(
            reservedDirection,
            reservedHasTarget,
            oppositeHasTarget), Is.EqualTo(expected));
    }

    [Test]
    public void GridEffectOwner_IsPreservedUntilEffectIsRemoved()
    {
        BattleGridEffectState state = new();

        Assert.That(state.Place(7, "GR_spider_egg", 2, 10, "runtime-arabella", "Mon_12_1"), Is.True);
        Assert.That(state.TryGetOwner(7, out string runtimeId, out string monsterId), Is.True);
        Assert.That(runtimeId, Is.EqualTo("runtime-arabella"));
        Assert.That(monsterId, Is.EqualTo("Mon_12_1"));

        Assert.That(state.Remove(7), Is.True);
        Assert.That(state.TryGetOwner(7, out _, out _), Is.False);
    }

    [Test]
    public void GridEffectOwner_IsIncludedInExpiredPlacement()
    {
        BattleGridEffectState state = new();
        state.Place(3, "GR_spider_egg", 1, 10, "runtime-arabella", "Mon_12_1");

        BattleGridEffectPlacement expired = state.AdvanceDurationsDetailed()[0];

        Assert.That(expired.OwnerRuntimeId, Is.EqualTo("runtime-arabella"));
        Assert.That(expired.OwnerMonsterId, Is.EqualTo("Mon_12_1"));
    }

    [TestCase("runtime-arabella", "runtime-arabella", false)]
    [TestCase("runtime-arabella", "runtime-other", true)]
    [TestCase("", "runtime-arabella", true)]
    public void GridEffectDamagePolicy_RejectsOnlyTheOwningRuntime(
        string ownerRuntimeId,
        string attackerRuntimeId,
        bool expected)
    {
        Assert.That(BattleGridEffectDamagePolicy.CanMonsterDamage(
            ownerRuntimeId,
            attackerRuntimeId), Is.EqualTo(expected));
    }
}
