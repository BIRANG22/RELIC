using Relic.Gameplay.Data;
using UnityEngine;
using TMPro;
using System.Collections.Generic;
using UnityEngine.EventSystems;

public sealed class LobbyConsumablePanelUI : MonoBehaviour
{
    [SerializeField] private LobbyEquipPanelUI equipPanel;
    [SerializeField] private LobbyInfoPanelUI infoPanel;
    internal LobbyInfoPanelUI InfoPanel => infoPanel;
    [SerializeField] private LobbyConsumableSlotUI[] slots;

    [SerializeField] private TMP_Text equippedCountText;

    [SerializeField] private GameObject restrictionOverlay;
    private readonly List<string> cachedSelection = new();
    private ErosionDatabase cachedDatabase;
    private bool blocked;

    private void RefreshRestriction(LobbyRuntimeData lobby)
    {
        var ids = lobby?.SelectedErosionDifficultyIds;
        var database = DataManager.Instance?.ErosionDatabase;
        int count = ids?.Count ?? 0;
        bool changed = cachedDatabase != database || cachedSelection.Count != count;
        for (int i = 0; !changed && i < count; i++)
            changed = cachedSelection[i] != ids[i];
        if (!changed) return;
        cachedSelection.Clear();
        if (ids != null) cachedSelection.AddRange(ids);
        cachedDatabase = database;
        blocked = PartyConsumableRuntime.IsEquipBlocked(lobby);
    }

    public static string FormatEquippedCount(IReadOnlyList<string> itemIds)
    {
        int count = 0;
        for (int i = 0; itemIds != null && i < itemIds.Count && i < PartyConsumableRuntime.SlotCount; i++)
            if (!string.IsNullOrWhiteSpace(itemIds[i])) count++;
        return $"{count}/{PartyConsumableRuntime.SlotCount}";
    }

    private void OnEnable()
    {
        // Recover loadouts saved before the restriction returned equipped items.
        ReturnRestrictedItems(DataManager.Instance?.LobbyRuntimeStore?.Get());
        Refresh();
    }

    internal static void ReturnRestrictedItems(LobbyRuntimeData lobby)
    {
        if (!PartyConsumableRuntime.IsEquipBlocked(lobby)) return;
        var network = SteamLobbySharedStateSynchronizer.Instance;
        bool online = network != null && network.IsNetworkSharedStateActive;
        bool changed = false;
        for (int i = 0; i < PartyConsumableRuntime.SlotCount; i++)
        {
            var ids = lobby.EquippedConsumableIds;
            if (ids == null || i >= ids.Length || string.IsNullOrWhiteSpace(ids[i])) continue;
            changed |= online ? network.RequestUnequipConsumable(i) : PartyConsumableRuntime.TryUnequip(lobby, i);
        }
        if (!changed) return;
        LobbyEquipPanelUI.RefreshAllCharacterData();
        RelicEquipPanelUI.RefreshAll();
        if (!online) SaveSystem.Instance?.SaveCurrentProgress();
    }

    private void LateUpdate() => Refresh();

    private bool TryGetSelection(out string itemId)
    {
        itemId = null;
        return (infoPanel != null && infoPanel.isActiveAndEnabled && infoPanel.TryGetSelectedSharedCompound(out itemId)) ||
               (equipPanel != null && equipPanel.isActiveAndEnabled && equipPanel.TryGetSelectedSharedCompound(out itemId));
    }

    internal bool IsSelectingConsumable => TryGetSelection(out _);
    internal bool ShowCompoundGuide => infoPanel != null && infoPanel.PressedCompound.HasValue
        ? infoPanel.PressedCompound.Value : IsSelectingConsumable;

    internal bool CanUseSlot(string equippedItemId)
    {
        if (blocked) return false;
        if (LobbyReadyDragHoverGate.IsDragging)
            return LobbyReadyDragHoverGate.AllowsEquipmentTargetHover(isCompound: true);

        return IsSelectingConsumable ||
               ((infoPanel == null || !infoPanel.GamepadHasSelection) && !string.IsNullOrWhiteSpace(equippedItemId));
    }

    internal bool TryEquipFirstEmpty(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return false;

        var lobby = DataManager.Instance?.LobbyRuntimeStore?.GetOrCreate();
        if (lobby == null)
            return false;

        for (int index = 0; index < PartyConsumableRuntime.SlotCount; index++)
        {
            if (string.IsNullOrWhiteSpace(lobby.EquippedConsumableIds[index]))
                return ApplySlot(index, itemId);
        }

        return false;
    }

    internal void UseSlot(LobbyConsumableSlotUI slot, bool unequip)
    {
        int index = slots != null ? System.Array.IndexOf(slots, slot) : -1;
        bool selected = TryGetSelection(out string itemId);
        if (!unequip && !selected && infoPanel != null && infoPanel.GamepadHasSelection)
            return;

        ApplySlot(index, !unequip && selected ? itemId : null);
    }

    internal void DropOnSlot(LobbyConsumableSlotUI slot, PointerEventData eventData)
    {
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left ||
            eventData.pointerDrag == null || equipPanel == null ||
            !equipPanel.TryGetDraggedSharedCompound(eventData.pointerDrag, out string itemId)) return;

        int index = slots != null ? System.Array.IndexOf(slots, slot) : -1;
        if (ApplySlot(index, itemId))
            equipPanel.FinishSharedCompoundDrag();
    }

    private bool ApplySlot(int index, string itemId)
    {
        if (index < 0 || index >= PartyConsumableRuntime.SlotCount) return false;
        var data = DataManager.Instance;
        var lobby = data?.LobbyRuntimeStore?.GetOrCreate();
        if (lobby == null) return false;
        if (PartyConsumableRuntime.IsEquipBlocked(lobby)) return false;
        var network = SteamLobbySharedStateSynchronizer.Instance;
        bool online = network != null && network.IsNetworkSharedStateActive;
        bool changed;
        if (!string.IsNullOrWhiteSpace(itemId))
        {
            if (data.CompoundDatabase == null || !data.CompoundDatabase.TryGet(itemId, out _)) return false;
            changed = online ? network.RequestEquipConsumable(index, itemId) : PartyConsumableRuntime.TryEquip(lobby, index, itemId);
        }
        else
        {
            if (lobby.EquippedConsumableIds == null || index >= lobby.EquippedConsumableIds.Length ||
                string.IsNullOrWhiteSpace(lobby.EquippedConsumableIds[index]))
                return false;

            changed = online ? network.RequestUnequipConsumable(index) : PartyConsumableRuntime.TryUnequip(lobby, index);
        }
        if (!changed) return false;

        if (!string.IsNullOrWhiteSpace(itemId))
            infoPanel?.PlayEquipmentEquipSound();
        else
            LobbyInfoPanelUI.PlayEquipmentUnequipSound();
        infoPanel?.ClearSharedCompoundSelection();
        equipPanel?.ClearSharedCompoundSelection();
        LobbyEquipPanelUI.RefreshAllCharacterData();
        RelicEquipPanelUI.RefreshAll();
        SaveSystem.Instance?.SaveCurrentProgress();
        Refresh();
        if (!string.IsNullOrWhiteSpace(itemId))
            infoPanel?.HideTooltipImmediate();
        return true;
    }

    public void Refresh()
    {
        var lobby = DataManager.Instance?.LobbyRuntimeStore?.Get();
        RefreshRestriction(lobby);
        if (restrictionOverlay != null && restrictionOverlay.activeSelf != blocked)
            restrictionOverlay.SetActive(blocked);
        if (equippedCountText != null)
        {
            string count = blocked ? "0/0" : FormatEquippedCount(lobby?.EquippedConsumableIds);
            if (equippedCountText.text != count) equippedCountText.text = count;
        }
        if (slots == null) return;
        for (int i = 0; i < slots.Length; i++)
        {
            string itemId = lobby?.EquippedConsumableIds != null && i < lobby.EquippedConsumableIds.Length
                ? lobby.EquippedConsumableIds[i] : null;
            slots[i]?.Refresh(itemId, blocked);
        }
    }
}
