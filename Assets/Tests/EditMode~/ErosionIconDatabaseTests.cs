using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Relic.Gameplay.Data;
using UnityEngine;

public sealed class ErosionIconDatabaseTests
{
    [Test]
    public void ExplicitAndDifficultyKeysTakePriorityOverSharedIcons()
    {
        var database = ScriptableObject.CreateInstance<ErosionIconDatabase>();
        var texture = new Texture2D(2, 1);
        var shared = Sprite.Create(texture, new Rect(0, 0, 1, 1), Vector2.one * 0.5f);
        var specific = Sprite.Create(texture, new Rect(1, 0, 1, 1), Vector2.one * 0.5f);

        try
        {
            typeof(ErosionIconDatabase).GetField("entries", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(database, new List<ErosionIconEntry>
                {
                    new() { IconKey = "Group_01", Icon = shared },
                    new() { IconKey = "CatalogExtra", Icon = shared },
                    new() { IconKey = "Erosion_01_10", Icon = specific },
                    new() { IconKey = "Special", Icon = specific }
                });
            database.Initialize();

            var data = new ErosionData { DifficultyId = "Erosion_01_09" };
            Assert.That(database.TryGetIcon(data, out _), Is.False, "A tier number must not pick an unrelated group icon.");

            data.CatalogId = "CatalogExtra";
            Assert.That(database.TryGetIcon(data, out Sprite icon), Is.True);
            Assert.That(icon, Is.SameAs(shared));

            data.GroupId = "Group_01";
            data.DifficultyId = "Erosion_01_10";
            Assert.That(database.TryGetIcon(data, out icon), Is.True);
            Assert.That(icon, Is.SameAs(specific));

            data.DifficultyId = "Erosion_01_09";
            data.IconKey = " Special ";
            Assert.That(database.TryGetIcon(data, out icon), Is.True);
            Assert.That(icon, Is.SameAs(specific));
        }
        finally
        {
            Object.DestroyImmediate(specific);
            Object.DestroyImmediate(shared);
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(database);
        }
    }
}
