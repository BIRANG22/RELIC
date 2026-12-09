using System;
using System.Collections.Generic;
using Relic.Gameplay.Data;

public static class LobbyRelicShopPurchaseLimit
{
    public const int MaxOwnedRelics = 3;

    public static HashSet<string> GetOwnedRelicIds(
        LobbyRuntimeData runtime, IEnumerable<CharacterRuntimeData> characters = null)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (runtime == null)
            return ids;

        if (runtime.OwnedRelicIds != null)
        {
            foreach (string id in runtime.OwnedRelicIds)
                if (!string.IsNullOrWhiteSpace(id))
                    ids.Add(id.Trim());
        }

        // Live equipment is authoritative while the lobby is running. Saved loadouts
        // supply the equipped IDs when evaluating a snapshot without a runtime store.
        if (characters != null)
        {
            foreach (CharacterRuntimeData character in characters)
                AddEquippedRelics(ids, character?.EquippedRelicIds);
        }
        else if (runtime.CharacterLoadouts != null)
        {
            foreach (LobbyCharacterLoadoutData loadout in runtime.CharacterLoadouts)
                AddEquippedRelics(ids, loadout?.EquippedRelicIds);
        }

        return ids;
    }

    private static void AddEquippedRelics(HashSet<string> ids, string[] equipped)
    {
        if (equipped == null)
            return;

        for (int i = 0; i < equipped.Length; i++)
        {
            if (i != ActiveRelicRuntimeUtility.ActiveRelicSlotIndex && !string.IsNullOrWhiteSpace(equipped[i]))
                ids.Add(equipped[i].Trim());
        }
    }

    public static bool HasPurchasedOffer(LobbyRuntimeData runtime)
    {
        if (runtime == null)
            return false;

        if (runtime.RelicShopPurchaseLocked)
            return true;

        // ���� ���� ������ ȣȯ:
        // �� ��� �ʵ尡 ����� ���� ������ ���̺�� ���� ���� ������ OwnedRelicIds�� ���� ������
        // �̹� ������ ���·� �����ϰ� �� ��ݰ����� �°��մϴ�.
        if (HasLegacyPurchasedOffer(runtime))
        {
            runtime.RelicShopPurchaseLocked = true;
            return true;
        }

        return false;
    }

    public static void LockAfterPurchase(LobbyRuntimeData runtime)
    {
        if (runtime == null)
            return;

        runtime.RelicShopPurchaseLocked = true;
    }

    public static void ResetAfterExploration(LobbyRuntimeData runtime)
    {
        if (runtime == null)
            return;

        runtime.RelicShopPurchaseLocked = false;
        runtime.RelicRefreshCount = 0;
        runtime.RelicRefreshCounts ??= new List<int>();
        runtime.RelicRefreshCounts.Clear();
        runtime.RelicRefreshCounts.Add(0);
        runtime.RelicRefreshCounts.Add(0);
        runtime.RelicRefreshCounts.Add(0);
        runtime.RelicOfferSeed = 0;
        runtime.RelicOfferIds?.Clear();
    }

    private static bool HasLegacyPurchasedOffer(LobbyRuntimeData runtime)
    {
        if (runtime?.RelicOfferIds == null || runtime.OwnedRelicIds == null)
            return false;

        for (int i = 0; i < runtime.RelicOfferIds.Count; i++)
        {
            if (Contains(runtime.OwnedRelicIds, runtime.RelicOfferIds[i]))
                return true;
        }

        return false;
    }

    private static bool Contains(IEnumerable<string> ids, string target)
    {
        if (ids == null || string.IsNullOrWhiteSpace(target))
            return false;

        string normalizedTarget = target.Trim();
        foreach (string id in ids)
        {
            if (string.Equals(id?.Trim(), normalizedTarget, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
