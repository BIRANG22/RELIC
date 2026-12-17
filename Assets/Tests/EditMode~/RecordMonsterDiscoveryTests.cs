using System.Collections.Generic;
using NUnit.Framework;
using Relic.Gameplay.Data;

public sealed class RecordMonsterDiscoveryTests
{
    [Test]
    public void Normalize_RemovesBlankAndExactDuplicatesPreservingCaseSensitiveIds()
    {
        PlayerRuntimeData player = new()
        {
            DiscoveredMonsterIds = new List<string> { " Monster_A ", "monster_a", "Monster_A", "", null }
        };

        RecordDiscoveryService.Normalize(player);

        Assert.That(player.DiscoveredMonsterIds, Is.EquivalentTo(new[] { "Monster_A", "monster_a" }));
    }
}
