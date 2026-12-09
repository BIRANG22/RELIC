using NUnit.Framework;
using Relic.Gameplay.Data;

public sealed class ReadyConsumableUiTests
{
    [Test]
    public void CountHandlesMissingAndSparseSlots()
    {
        Assert.That(LobbyConsumablePanelUI.FormatEquippedCount(null), Is.EqualTo("0/4"));
        Assert.That(LobbyConsumablePanelUI.FormatEquippedCount(new[] { "a", "", "  ", "b" }), Is.EqualTo("2/4"));
        Assert.That(LobbyConsumablePanelUI.FormatEquippedCount(new[] { "a", "b", "c", "d", "extra" }), Is.EqualTo("4/4"));
    }

    [Test]
    public void CountTracksEquipReplaceAndUnequip()
    {
        var lobby = new LobbyRuntimeData();
        PartyConsumableRuntime.NormalizeLobby(lobby);
        lobby.StoredCompoundIds.AddRange(new[] { "a", "b" });
        Assert.That(PartyConsumableRuntime.TryEquip(lobby, 3, "a"), Is.True);
        Assert.That(LobbyConsumablePanelUI.FormatEquippedCount(lobby.EquippedConsumableIds), Is.EqualTo("1/4"));
        Assert.That(PartyConsumableRuntime.TryEquip(lobby, 3, "b"), Is.True);
        Assert.That(LobbyConsumablePanelUI.FormatEquippedCount(lobby.EquippedConsumableIds), Is.EqualTo("1/4"));
        Assert.That(PartyConsumableRuntime.TryEquip(lobby, 1, "missing"), Is.False);
        Assert.That(PartyConsumableRuntime.TryEquip(lobby, 4, "a"), Is.False);
        Assert.That(lobby.EquippedConsumableIds[3], Is.EqualTo("b"));
        Assert.That(PartyConsumableRuntime.TryUnequip(lobby, 3), Is.True);
        Assert.That(LobbyConsumablePanelUI.FormatEquippedCount(lobby.EquippedConsumableIds), Is.EqualTo("0/4"));
    }

    [Test]
    public void CountTracksFourIndependentSlots()
    {
        var lobby = new LobbyRuntimeData();
        PartyConsumableRuntime.NormalizeLobby(lobby);
        string[] items = { "a", "a", "b", "c" };
        lobby.StoredCompoundIds.AddRange(items);
        for (int i = 0; i < items.Length; i++)
        {
            Assert.That(PartyConsumableRuntime.TryEquip(lobby, i, items[i]), Is.True);
            Assert.That(LobbyConsumablePanelUI.FormatEquippedCount(lobby.EquippedConsumableIds), Is.EqualTo($"{i + 1}/4"));
        }

        Assert.That(lobby.EquippedConsumableIds, Is.EqualTo(items));
        Assert.That(PartyConsumableRuntime.TryUnequip(lobby, 2), Is.True);
        Assert.That(lobby.EquippedConsumableIds, Is.EqualTo(new[] { "a", "a", null, "c" }));
        Assert.That(lobby.StoredCompoundIds, Is.EqualTo(new[] { "b" }));
        Assert.That(LobbyConsumablePanelUI.FormatEquippedCount(lobby.EquippedConsumableIds), Is.EqualTo("3/4"));
    }
}
