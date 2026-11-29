using Relic.Gameplay.Data;
using UnityEngine;
using TMPro;
using System.Collections.Generic;
using UnityEngine.EventSystems;

public sealed class LobbyConsumablePanelUI : MonoBehaviour
{
    [SerializeField] private LobbyEquipPanelUI equipPanel;
    [SerializeField] private LobbyInfoPanelUI infoPanel;
    [SerializeField] private LobbyConsumableSlotUI[] slots;

    [SerializeField] private TMP_Text equippedCountText;

    public static string FormatEquippedCount(IReadOnlyList<string> itemIds)
    {
        int count = 0;
        for (int i = 0; itemIds != null && i < itemIds.Count && i < PartyConsumableRuntime.SlotCount; i++)
            if (!string.IsNullOrWhiteSpace(itemIds[i])) count++;
        return $"{PartyConsumableRuntime.SlotCount}/{count}";
    }

    private void OnEnable() => Refresh();
    private void LateUpdate() => Refresh();

    private bool TryGetSelection(out string itemId)
    {
        itemId = null;
        return (infoPanel != null && infoPanel.isActiveAndEnabled && infoPanel.TryGetSelectedSharedCompound(out itemId)) ||
               (equipPanel != null && equipPanel.isActiveAndEnabled && equipPanel.TryGetSelectedSharedCompound(out itemId));
    }

    public void UseSlot(int index, bool unequip)
    {
        if (index < 0 || index >= PartyConsumableRuntime.SlotCount) return;
        bool selected = TryGetSelection(out string itemId);
        ApplySlot(index, !unequip && selected ? itemId : null);
    }

    public void DropOnSlot(int index, PointerEventData eventData)
    {
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left ||
            eventData.pointerDrag == null || equipPanel == null ||
            !equipPanel.TryGetDraggedSharedCompound(eventData.pointerDrag, out string itemId)) return;
        if (ApplySlot(index, itemId)) equipPanel.FinishSharedCompoundDrag();
    }

    private bool ApplySlot(int index, string itemId)
    {
        if (index < 0 || index >= PartyConsumableRuntime.SlotCount) return false;
        var data = DataManager.Instance;
        var lobby = data?.LobbyRuntimeStore?.GetOrCreate();
        if (lobby == null) return false;
        var network = SteamLobbySharedStateSynchronizer.Instance;
        bool online = network != null && network.IsNetworkSharedStateActive;
        bool changed;
        if (!string.IsNullOrWhiteSpace(itemId))
        {
            if (data.CompoundDatabase == null || !data.CompoundDatabase.TryGet(itemId, out _)) return false;
            changed = online ? network.RequestEquipConsumable(index, itemId) : PartyConsumableRuntime.TryEquip(lobby, index, itemId);
        }
        else
            changed = online ? network.RequestUnequipConsumable(index) : PartyConsumableRuntime.TryUnequip(lobby, index);
        if (!changed) return false;
        infoPanel?.ClearSharedCompoundSelection();
        equipPanel?.ClearSharedCompoundSelection();
        LobbyEquipPanelUI.RefreshAllCharacterData();
        RelicEquipPanelUI.RefreshAll();
        SaveSystem.Instance?.SaveCurrentProgress();
        Refresh();
        return true;
    }

    public void Refresh()
    {
        var lobby = DataManager.Instance?.LobbyRuntimeStore?.Get();
        if (equippedCountText != null)
        {
            string count = FormatEquippedCount(lobby?.EquippedConsumableIds);
            if (equippedCountText.text != count) equippedCountText.text = count;
        }
        bool selected = TryGetSelection(out _);
        if (slots == null) return;
        for (int i = 0; i < slots.Length; i++)
        {
            string itemId = lobby?.EquippedConsumableIds != null && i < lobby.EquippedConsumableIds.Length
                ? lobby.EquippedConsumableIds[i] : null;
            slots[i]?.Refresh(itemId, selected);
        }
    }
}
