using NUnit.Framework;
using Relic.Gameplay.Data;

public sealed class TutorialBattlePerformanceTests
{
    [Test]
    public void TutorialDatabase_HasForMap_DoesNotRequireMaterializedResult()
    {
        TutorialDatabase database = new TutorialDatabase();
        database.Initialize(new[]
        {
            new TutorialData { TutorialId = "Tutorial_01", Order = 1, MapId = "Map_26" },
            new TutorialData { TutorialId = "Tutorial_03", Order = 1, MapId = "Map_27" }
        });

        Assert.That(database.HasForMap("Map_27"), Is.True);
        Assert.That(database.HasForMap("Map_99"), Is.False);
        Assert.That(database.HasForMap(null), Is.False);
    }
}
