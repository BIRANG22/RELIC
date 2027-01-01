using System;
using NUnit.Framework;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;

public sealed class LycanCombatRegressionTests
{
#if UNITY_EDITOR
    [Test]
    public void PhaseOneHitHoldsUntilExplicitPhaseTransition()
    {
        var controller = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(
            "Assets/Project/PrefabsR/Monster/Boss/02.Raikan/Controller/Raikan_BattleAnimatorController.controller");
        Assert.That(controller, Is.Not.Null);
        var states = controller.layers[0].stateMachine.states;
        var hit = Array.Find(states, child => child.state.name == "Hit").state;
        Assert.That(hit, Is.Not.Null);
        Assert.That(hit.motion, Is.InstanceOf<UnityEngine.AnimationClip>());
        Assert.That(hit.motion.isLooping, Is.False);
        Assert.That(hit.transitions, Is.Empty);
        Assert.That(Array.Exists(states, child => child.state.name == "2phase"), Is.True);
    }
#endif

    [Test]
    public void PhaseTwoPreservesWildButDropsTraceAndDebuffs()
    {
        var first = new MonsterRuntimeData("lycan", Master("Mon_13_1", 1, 108));
        first.StatusEffects.Find(effect => effect.EffectId == "E_Wild").Stack = 4;
        first.StatusEffects.Add(new StatusEffectRuntimeData("E_Bleed", 3));

        Assert.That(BossPhaseTransition.TryCreatePhaseTwo(first,
            Master("Mon_13_2", 2, 75), out _), Is.False);
        first.CurrentHP = 0;
        Assert.That(BossPhaseTransition.TryCreatePhaseTwo(first,
            Master("Mon_12_2", 2, 86), out _), Is.False);
        Assert.That(BossPhaseTransition.TryCreatePhaseTwo(first,
            Master("Mon_13_2", 2, 75), out MonsterRuntimeData second), Is.True);
        Assert.That(second.RuntimeId, Is.EqualTo(first.RuntimeId));
        Assert.That(second.CurrentHP, Is.EqualTo(75));
        Assert.That(second.StatusEffects.Find(effect => effect.EffectId == "E_Wild").Stack, Is.EqualTo(4));
        Assert.That(second.StatusEffects.Exists(effect => effect.EffectId == "E_Frenzy"), Is.True);
        Assert.That(second.StatusEffects.Exists(effect =>
            effect.EffectId == "E_Trace" || effect.EffectId == "E_Bleed"), Is.False);
    }

    [Test]
    public void NewTraitsAndAiAreRegistered()
    {
        Assert.That(MonsterAIFactory.Create("Mon_13_1"), Is.TypeOf<LycanAI>());
        Assert.That(MonsterAIFactory.Create("Mon_13_2"), Is.TypeOf<LycanAI>());
        foreach (string id in new[] { "Mon_03", "Mon_04" })
        {
            var monster = new MonsterRuntimeData(id, Master(id, 0, 38));
            Assert.That(monster.StatusEffects.Exists(effect => effect.EffectId == "E_Ember"), Is.True);
        }

        var barrow = new MonsterRuntimeData("barrow", Master("Mon_08", 0, 58));
        Assert.That(barrow.StatusEffects.Exists(effect => effect.EffectId == "E_Resistance"), Is.True);
        Assert.That(barrow.StatusEffects.Exists(effect => effect.EffectId == "E_Targeting"), Is.False);
    }

    [Test]
    public void RaidOffersOnlyFreeCellsAroundTheClosestTarget()
    {
        const int height = 5;
        int origin = 0, nearest = 6, farther = 24;
        var blocked = new bool[25];
        blocked[nearest] = blocked[farther] = blocked[7] = true;
        var cells = ArabellaLeapLandingPolicy.GetRaidCells(5, height, origin,
            new[] { origin }, blocked, new[]
            {
                new ArabellaLeapLandingPolicy.Target(farther, false, true),
                new ArabellaLeapLandingPolicy.Target(nearest, false, true)
            });
        Assert.That(cells, Is.Not.Empty);
        foreach (int cell in cells)
        {
            Assert.That(blocked[cell], Is.False);
            Assert.That(Math.Abs(cell / height - nearest / height), Is.LessThanOrEqualTo(1));
            Assert.That(Math.Abs(cell % height - nearest % height), Is.LessThanOrEqualTo(1));
        }
    }

    private static MonsterMasterData Master(string monsterId, int phase, int hp) =>
        new MonsterMasterData { MonsterId = monsterId, Phase = phase, Name = monsterId, Grade = "Boss", HP = hp };
}
