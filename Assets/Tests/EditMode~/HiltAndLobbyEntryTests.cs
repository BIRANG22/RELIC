using System.IO;
using NUnit.Framework;
using Relic.Gameplay.Data;
using UnityEditor;

public sealed class HiltAndLobbyEntryTests
{
    [Test]
    public void HiltRoar_UsesUnique01ForInitialAndRepeatHits()
    {
        var db = AssetDatabase.LoadAssetAtPath<SkillAttackOverrideDatabase>("Assets/DB/SkillAttackOverrideDatabase.asset");
        db.Initialize();
        Assert.That(db.TryGetPresentationSlot("Char_01", "S_Unique_102", out var slot), Is.True);
        Assert.That(slot, Is.EqualTo(SkillAttackSlot.Extra1));
        Assert.That(db.TryGetRepeatPresentationSlot("Char_01", "S_Unique_102", slot, out var repeat), Is.True);
        Assert.That(repeat, Is.EqualTo(slot));
        string prefab = File.ReadAllText("Assets/Project/PrefabsR/Character/A/A_BattlePrefab.prefab");
        Assert.That(prefab, Does.Match(@"(?s)extra1:.*?stateName: Unique01.*?extra2:"));
    }

    [Test]
    public void Ines_RequiresThreeLevelFiveCharactersWithoutRelicCollection()
    {
        Assert.That(LobbyCharacterAccess.RequiredLevel, Is.EqualTo(5));
        Assert.That(LobbyCharacterAccess.RequiredMercenaries, Is.EqualTo(3));
        string master = File.ReadAllText("Assets/Project/Scripts/Gameplay/Data/Character/CharacterMasterData.cs");
        int start = master.IndexOf("bool GetInesProgress(");
        string predicate = master.Substring(start, master.IndexOf("void RemoveLockedPartyMembers", start) - start);
        Assert.That(predicate, Does.Not.Contain("DiscoveredRelicIds"));
        Assert.That(predicate, Does.Contain("Level >= RequiredLevel"));
        Assert.That(predicate, Does.Contain("return mercenaries == RequiredMercenaries;"));
    }

    [Test]
    public void Lobby_CoversReadyPanelBeforeTransferringEquipment()
    {
        string entry = File.ReadAllText("Assets/Project/Scripts/Gameplay/Scene/Lobby/LobbyBattleEntryService.cs");
        int cover = entry.IndexOf("await flow.CoverLobbyForBattleAsync()");
        Assert.That(cover, Is.GreaterThan(0));
        Assert.That(entry.IndexOf("await TransferAndEnterAsync("), Is.GreaterThan(cover));
        Assert.That(entry.IndexOf("new LobbyBattleRuntimeTransferService().Transfer("), Is.GreaterThan(cover));
        Assert.That(entry, Does.Contain("flow.CancelPendingBattleCover()"));
    }
}
