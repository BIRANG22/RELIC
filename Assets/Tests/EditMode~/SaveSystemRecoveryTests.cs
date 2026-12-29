using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Relic.Gameplay.Data;

public sealed class SaveSystemRecoveryTests
{
    private string tempDirectory;

    [SetUp]
    public void SetUp()
    {
        tempDirectory = Path.Combine(Path.GetTempPath(), "RelicSaveRecoveryTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(tempDirectory))
            Directory.Delete(tempDirectory, true);
    }

    [Test]
    public void WriteJsonAtomically_ReplacesTargetAndKeepsPreviousBackup()
    {
        string target = Path.Combine(tempDirectory, "save.json");
        File.WriteAllText(target, "old");

        Assert.That(SaveSystem.TryWriteJsonAtomically(target, "new", out Exception error), Is.True, error?.ToString());
        Assert.That(File.ReadAllText(target), Is.EqualTo("new"));
        Assert.That(File.ReadAllText(target + ".bak"), Is.EqualTo("old"));
        Assert.That(File.Exists(target + ".tmp"), Is.False);
    }

    [Test]
    public void TryReadJsonWithBackup_WhenPrimaryIsRejected_ReturnsBackup()
    {
        string target = Path.Combine(tempDirectory, "save.json");
        File.WriteAllText(target, "broken");
        File.WriteAllText(target + ".bak", "valid");

        bool read = SaveSystem.TryReadJsonWithBackup(
            target,
            json => json == "valid",
            out string json,
            out bool usedBackup);

        Assert.That(read, Is.True);
        Assert.That(json, Is.EqualTo("valid"));
        Assert.That(usedBackup, Is.True);
    }

    [Test]
    public void RestorePrimaryFromBackup_ReplacesBrokenPrimaryWithoutOverwritingBackup()
    {
        string target = Path.Combine(tempDirectory, "save.json");
        File.WriteAllText(target, "broken");
        File.WriteAllText(target + ".bak", "valid");

        bool restored = SaveSystem.TryRestorePrimaryFromBackup(target, "valid", out Exception error);

        Assert.That(restored, Is.True, error?.ToString());
        Assert.That(File.ReadAllText(target), Is.EqualTo("valid"));
        Assert.That(File.ReadAllText(target + ".bak"), Is.EqualTo("valid"));
    }

    [Test]
    public void ShouldDiscardInvalidBattleState_BattleSceneWithoutMapOrBattle_ReturnsTrue()
    {
        var save = new GameSaveData { Version = 1, ActiveSceneName = SceneName.Battle };

        Assert.That(SaveSystem.ShouldDiscardInvalidBattleState(save), Is.True);
    }

    [Test]
    public void ShouldDiscardInvalidBattleState_LobbySaveWithoutBattleResidue_ReturnsFalse()
    {
        var save = new GameSaveData { Version = 1, ActiveSceneName = SceneName.Lobby };

        Assert.That(SaveSystem.ShouldDiscardInvalidBattleState(save), Is.False);
    }

    [TestCase(SceneName.Lobby)]
    [TestCase(SceneName.Title)]
    [TestCase(SceneName.DemoTitle)]
    [TestCase(SceneName.Bootstrap)]
    public void ShouldDiscardInvalidBattleState_PreparationSaveWithEquippedRelic_PreservesLobbyState(string sceneName)
    {
        var save = new GameSaveData
        {
            Version = 1,
            ActiveSceneName = sceneName,
            Characters = new List<CharacterRuntimeData>
            {
                new CharacterRuntimeData { EquippedRelicIds = new[] { "", "Relic_01" } }
            }
        };

        Assert.That(SaveSystem.ShouldDiscardInvalidBattleState(save), Is.False);
        save.Characters[0].CurrentShield = 1;
        Assert.That(SaveSystem.ShouldDiscardInvalidBattleState(save), Is.True);
    }

    [TestCase("Rare")]
    [TestCase("Epic")]
    [TestCase("Unique")]
    public void LobbyRelicShop_RepairsOnlyLockedSlotsAndRespectsDiscovery(string rarity)
    {
        var db = new RelicDatabase();
        db.Initialize(new[]
        {
            new RelicData { FragmentId = "sold", Rarity = "Common", BlueDustiumCost = 40 },
            new RelicData { FragmentId = "freeSlot", Rarity = "Common", BlueDustiumCost = 40 },
            new RelicData { FragmentId = "known", Rarity = rarity, BlueDustiumCost = 80 },
            new RelicData { FragmentId = "locked", Rarity = rarity, BlueDustiumCost = 80 }
        });
        var shop = new LobbyRelicOfferService(new SeededLobbyRelicShopRandom(17));
        var owned = new HashSet<string> { "sold" };
        var saved = new List<string> { "sold", "locked", "known" };
        Assert.That(shop.BuildOffers(db.GetAll(), owned, 3).Count, Is.EqualTo(1));
        var offers = shop.RestoreOffers(db, saved, owned, 3, id => id == "known", true, out bool changed);
        Assert.That(changed, Is.True);
        CollectionAssert.AreEqual(new[] { "sold", "freeSlot", "known" }, offers.ConvertAll(x => x.RelicId));
        var client = shop.RestoreOffers(db, saved, owned, 3, null, false, out changed);
        Assert.That(changed, Is.False);
        CollectionAssert.AreEqual(saved, client.ConvertAll(x => x.RelicId));
    }

    [Test]
    public void LobbyRelicShop_ReloadedRelicsWithOneEquipped_BlockFourthPurchaseAndRefresh()
    {
        var database = new RelicDatabase();
        database.Initialize(new[]
        {
            new RelicData { FragmentId = "Relic_01", BlueDustiumCost = 50, Rarity = "Common" },
            new RelicData { FragmentId = "Relic_02", BlueDustiumCost = 50, Rarity = "Common" },
            new RelicData { FragmentId = "Relic_03", BlueDustiumCost = 50, Rarity = "Common" },
            new RelicData { FragmentId = "Relic_04", BlueDustiumCost = 50, Rarity = "Common" }
        });
        var lobby = new LobbyRuntimeData { BlueDustium = 500 };
        var service = new LobbyRelicPurchaseService(database);
        for (int i = 1; i <= 3; i++)
            Assert.That(service.Execute(new LobbyRelicPurchaseCommand($"Relic_0{i}"), lobby).Succeeded, Is.True);

        const string equippedRelicId = "Relic_01";
        var character = new CharacterRuntimeData
        {
            CharacterId = "Character_01",
            EquippedRelicIds = new[] { "LegacyCompound", equippedRelicId }
        };
        lobby.OwnedRelicIds.Remove(equippedRelicId);
        lobby.RelicOfferIds.AddRange(new[] { "Relic_01", "Relic_02", "Relic_03" });
        lobby.CharacterLoadouts.Add(new LobbyCharacterLoadoutData
        {
            CharacterId = character.CharacterId,
            EquippedRelicIds = character.EquippedRelicIds
        });
        var save = new GameSaveData { ActiveSceneName = SceneName.Lobby, Lobby = lobby };
        save.Characters.Add(character);
        var reloaded = UnityEngine.JsonUtility.FromJson<GameSaveData>(UnityEngine.JsonUtility.ToJson(save));

        Assert.That(reloaded.Characters[0].EquippedRelicIds[1], Is.EqualTo(equippedRelicId));
        Assert.That(LobbyRelicRefreshService.AreAllOffersPurchased(reloaded.Lobby), Is.True);
        Assert.That(LobbyRelicShopPurchaseLimit.GetOwnedRelicIds(reloaded.Lobby, reloaded.Characters),
            Is.EquivalentTo(new[] { "Relic_01", "Relic_02", "Relic_03" }));

        reloaded.Lobby.RelicOfferIds.Clear();
        var purchase = service.Execute(new LobbyRelicPurchaseCommand("Relic_04"), reloaded.Lobby, reloaded.Characters);
        var refresh = new LobbyRelicRefreshService(database, new SeededLobbyRelicShopRandom(1))
            .Execute(reloaded.Lobby, 2, reloaded.Characters);
        Assert.That(purchase.Failure, Is.EqualTo(LobbyRelicPurchaseFailure.PurchaseLimitReached));
        Assert.That(refresh.Failure, Is.EqualTo(LobbyRelicRefreshFailure.AllOffersPurchased));
        Assert.That(reloaded.Lobby.OwnedRelicIds.Count, Is.EqualTo(2));
        Assert.That(reloaded.Lobby.BlueDustium, Is.EqualTo(350));
    }

    [Test]
    public void WriteJsonAtomically_WhenTemporaryFileIsLocked_PreservesExistingTarget()
    {
        string target = Path.Combine(tempDirectory, "save.json");
        File.WriteAllText(target, "old");
        using var lockStream = new FileStream(target + ".tmp", FileMode.Create, FileAccess.ReadWrite, FileShare.None);

        Assert.That(SaveSystem.TryWriteJsonAtomically(target, "new", out _), Is.False);
        Assert.That(File.ReadAllText(target), Is.EqualTo("old"));
    }

    [Test]
    public void MonsterDiscoveries_RestoreFromSeparateFileWithoutChangingSavedCheckpoint()
    {
        string checkpointPath = Path.Combine(tempDirectory, "save.json");
        const string checkpointJson = "{\"Version\":1,\"Resume\":{\"NodeIndex\":4},\"Characters\":[{\"CurrentHP\":17}]}";
        File.WriteAllText(checkpointPath, checkpointJson);
        string discoveriesPath = Path.Combine(tempDirectory, "monsters.json");

        Assert.That(SaveSystem.TryWriteMonsterDiscoveries(discoveriesPath, new[] { " Mon_01 ", "Mon_02" }, out Exception firstError), Is.True, firstError?.ToString());
        Assert.That(SaveSystem.TryWriteMonsterDiscoveries(discoveriesPath, new[] { "Mon_02", "Mon_03", " " }, out Exception secondError), Is.True, secondError?.ToString());

        var player = new PlayerRuntimeData
        {
            Level = 3,
            DiscoveredMonsterIds = new List<string> { "Mon_Legacy", "Mon_02" },
            DiscoveredSkillIds = new List<string> { "Skill_01" }
        };
        SaveSystem.RestoreMonsterDiscoveries(discoveriesPath, player);
        SaveSystem.RestoreMonsterDiscoveries(discoveriesPath, player);

        Assert.That(player.DiscoveredMonsterIds, Is.EqualTo(new[] { "Mon_Legacy", "Mon_02", "Mon_01", "Mon_03" }));
        Assert.That(player.DiscoveredSkillIds, Is.EqualTo(new[] { "Skill_01" }));
        Assert.That(player.Level, Is.EqualTo(3));
        Assert.That(File.ReadAllText(checkpointPath), Is.EqualTo(checkpointJson));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void DeleteProgressFiles_KeepsDiscoveriesUnlessFullReset(bool fullReset)
    {
        string progress = Path.Combine(tempDirectory, "save.json");
        string discoveries = Path.Combine(tempDirectory, "monsters.json");
        foreach (string suffix in new[] { "", ".bak", ".tmp" })
        {
            File.WriteAllText(progress + suffix, "checkpoint");
            File.WriteAllText(discoveries + suffix, "discoveries");
        }

        SaveSystem.DeleteProgressFiles(progress, discoveries, fullReset);

        foreach (string suffix in new[] { "", ".bak", ".tmp" })
        {
            Assert.That(File.Exists(progress + suffix), Is.False);
            Assert.That(File.Exists(discoveries + suffix), Is.EqualTo(!fullReset));
            if (!fullReset)
                Assert.That(File.ReadAllText(discoveries + suffix), Is.EqualTo("discoveries"));
        }
    }

    [Test]
    public void MonsterDiscoveries_RestoreFromBackupWithoutProgressSave()
    {
        string discoveriesPath = Path.Combine(tempDirectory, "monsters.json");
        Assert.That(SaveSystem.TryWriteMonsterDiscoveries(discoveriesPath, new[] { "Mon_01" }, out _), Is.True);
        Assert.That(SaveSystem.TryWriteMonsterDiscoveries(discoveriesPath, new[] { "Mon_02" }, out _), Is.True);
        File.WriteAllText(discoveriesPath, "corrupt");

        var player = new PlayerRuntimeData { DiscoveredMonsterIds = null };
        SaveSystem.RestoreMonsterDiscoveries(discoveriesPath, player);

        Assert.That(player.DiscoveredMonsterIds, Is.EqualTo(new[] { "Mon_01" }));
        Assert.That(File.ReadAllText(discoveriesPath), Is.EqualTo(File.ReadAllText(discoveriesPath + ".bak")));
    }
}
