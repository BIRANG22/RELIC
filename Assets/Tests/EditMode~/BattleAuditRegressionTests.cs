using NUnit.Framework;
using Relic.Gameplay.Data;
using UnityEngine;

public sealed class BattleAuditRegressionTests
{
    [TestCase(74, 100, 20, 0)]
    [TestCase(75, 100, 20, 20)]
    [TestCase(99, 100, 1, 1)]
    [TestCase(100, 100, 0, 0)]
    public void PurificationUsesActualHealingAndPreviousHealth(int before, int max, int actual, int expected)
    {
        Assert.That(RuneEffectRules.ResolvePurificationArmor(before, max, actual), Is.EqualTo(expected));
    }

    [TestCase("E_Boost", true)]
    [TestCase("E_Smite", true)]
    [TestCase("E_Charge", false)]
    [TestCase("E_Cure", false)]
    [TestCase("E_Poison", false)]
    public void RadianceOnlyEnhancesNamedEffects(string effect, bool expected)
    {
        Assert.That(RuneEffectRules.IsRadianceEffect(effect), Is.EqualTo(expected));
    }

    [Test]
    public void StateStacksSaturateWithoutBecomingNegative()
    {
        Assert.That(RuneEffectRules.SaturatingAdd(int.MaxValue - 1, 10), Is.EqualTo(int.MaxValue));
        Assert.That(BattleEffectUtility.GetRepeatedValue(int.MaxValue, 2), Is.EqualTo(int.MaxValue));
    }

    [Test]
    public void SoulAbsorptionCountsTargetsAndHitsAndKillsOnlyOnce()
    {
        var result = new SkillExecutionResult();
        for (int target = 0; target < 3; target++)
            for (int hit = 0; hit < 2; hit++)
                result.RecordImpact(new SkillImpactResult { TargetRuntimeId = "enemy-" + target,
                    Attempted = true, Hit = true, Killed = hit == 1 });
        Assert.That(result.DistinctHitTargetCount + result.SuccessfulHitCount, Is.EqualTo(9));
        result.RecordKill("enemy-0");
        Assert.That(result.KillCount, Is.EqualTo(3));
    }

    [Test]
    public void MechanicParametersAreScopedToMonsterAndMechanic()
    {
        var database = ScriptableObject.CreateInstance<MonsterMechanicDatabase>();
        try
        {
            database.Entries.Add(new MonsterMechanicEntry { MechanicId = "revive", MonsterIds = new[] { "Mon_11" },
                Parameters = new() { new MonsterMechanicParameter { Key = "delay", Value = 3 } } });
            Assert.That(database.GetInt("Mon_11", "revive", "delay", 1), Is.EqualTo(3));
            Assert.That(database.GetInt("Mon_10", "revive", "delay", 1), Is.EqualTo(1));
            Assert.That(database.ValidateDefinitions(), Is.Empty);
            database.Entries.Add(new MonsterMechanicEntry { MechanicId = "revive", MonsterIds = new[] { "Mon_11" } });
            Assert.That(database.ValidateDefinitions(), Is.Not.Empty);
        }
        finally { Object.DestroyImmediate(database); }
    }
}
