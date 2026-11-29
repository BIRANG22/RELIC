using NUnit.Framework;
using Relic.Gameplay.Data;

public sealed class ReadyConsumableUiTests
{
    [Test]
    public void CountHandlesMissingAndSparseSlots()
    {
        Assert.That(LobbyConsumablePanelUI.FormatEquippedCount(null), Is.EqualTo("4/0"));
        Assert.That(LobbyConsumablePanelUI.FormatEquippedCount(new[] { "a", "", "  ", "b" }), Is.EqualTo("4/2"));
        Assert.That(LobbyConsumablePanelUI.FormatEquippedCount(new[] { "a", "b", "c", "d", "extra" }), Is.EqualTo("4/4"));
    }

    [Test]
    public void CountTracksEquipReplaceAndUnequip()
    {
        var lobby = new LobbyRuntimeData();
        PartyConsumableRuntime.NormalizeLobby(lobby);
        lobby.StoredCompoundIds.AddRange(new[] { "a", "b" });
        Assert.That(PartyConsumableRuntime.TryEquip(lobby, 3, "a"), Is.True);
        Assert.That(LobbyConsumablePanelUI.FormatEquippedCount(lobby.EquippedConsumableIds), Is.EqualTo("4/1"));
        Assert.That(PartyConsumableRuntime.TryEquip(lobby, 3, "b"), Is.True);
        Assert.That(LobbyConsumablePanelUI.FormatEquippedCount(lobby.EquippedConsumableIds), Is.EqualTo("4/1"));
        Assert.That(PartyConsumableRuntime.TryEquip(lobby, 1, "missing"), Is.False);
        Assert.That(PartyConsumableRuntime.TryEquip(lobby, 4, "a"), Is.False);
        Assert.That(lobby.EquippedConsumableIds[3], Is.EqualTo("b"));
        Assert.That(PartyConsumableRuntime.TryUnequip(lobby, 3), Is.True);
        Assert.That(LobbyConsumablePanelUI.FormatEquippedCount(lobby.EquippedConsumableIds), Is.EqualTo("4/0"));
    }
}
