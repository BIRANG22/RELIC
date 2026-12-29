using System;
using System.Collections.Generic;
using Relic.Gameplay.Data;

public readonly struct LobbyRelicOffer
{
    public LobbyRelicOffer(string relicId, int price)
    {
        RelicId = relicId;
        Price = price;
    }

    public string RelicId { get; }
    public int Price { get; }
}

public sealed class LobbyRelicOfferService
{
    private readonly ILobbyRelicShopRandom random;

    public LobbyRelicOfferService(ILobbyRelicShopRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public static bool IsUnlocked(RelicData relic, Func<string, bool> isDiscovered)
    {
        if (relic == null || !RelicRarityUtility.TryParseChestRarity(relic.Rarity, out var rarity))
            return false;

        return rarity == RelicRarity.Common || isDiscovered?.Invoke(relic.FragmentId?.Trim()) == true;
    }

    // Keep slot indices stable when repairing a saved offer list, including sold cards.
    public List<LobbyRelicOffer> RestoreOffers(RelicDatabase database, List<string> saved,
        HashSet<string> owned, int count, Func<string, bool> isDiscovered, bool host, out bool changed)
    {
        changed = false;
        var result = new List<LobbyRelicOffer>(count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var missing = new List<int>();
        for (int i = 0; i < count; i++)
        {
            string id = saved != null && i < saved.Count ? saved[i]?.Trim() : null;
            if (!string.IsNullOrEmpty(id) && database.TryGet(id, out var relic) &&
                LobbyRelicPricePolicy.TryGetPrice(relic, out int price) && seen.Add(id) &&
                (!host || owned.Contains(id) || IsUnlocked(relic, isDiscovered)))
                result.Add(new LobbyRelicOffer(id, price));
            else
            {
                missing.Add(i);
                result.Add(default);
            }
        }
        if (!host) return result;

        if (missing.Count == count)
        {
            // Older saves can have purchases without a saved offer list.
            foreach (string id in owned)
            {
                if (missing.Count == 0) break;
                if (!database.TryGet(id, out var relic)) continue;
                LobbyRelicPricePolicy.TryGetPrice(relic, out int price);
                result[missing[0]] = new LobbyRelicOffer(id, price);
                missing.RemoveAt(0);
            }
        }
        if (missing.Count > 0)
        {
            seen.UnionWith(owned);
            var replacements = BuildOffers(database.GetAll(), seen, missing.Count, isDiscovered);
            for (int i = 0; i < replacements.Count; i++)
                result[missing[i]] = replacements[i];
        }
        changed = saved == null || saved.Count != result.Count;
        for (int i = 0; !changed && i < count; i++)
            changed = saved[i] != result[i].RelicId;
        return result;
    }

    public IReadOnlyList<LobbyRelicOffer> BuildOffers(
        IEnumerable<RelicData> relics,
        IEnumerable<string> ownedRelicIds,
        int maximumCount, Func<string, bool> isDiscovered = null)
    {
        var owned = new HashSet<string>(StringComparer.Ordinal);
        if (ownedRelicIds != null)
        {
            foreach (string id in ownedRelicIds)
            {
                if (!string.IsNullOrWhiteSpace(id))
                    owned.Add(id.Trim());
            }
        }

        var candidates = new List<LobbyRelicOffer>();
        var candidateIds = new HashSet<string>(StringComparer.Ordinal);

        if (relics != null)
        {
            foreach (RelicData relic in relics)
            {
                string id = relic?.FragmentId?.Trim();
                if (string.IsNullOrEmpty(id) || owned.Contains(id) || !candidateIds.Add(id))
                    continue;

                if (!LobbyRelicPricePolicy.TryGetPrice(relic, out int price) || !IsUnlocked(relic, isDiscovered))
                {
                    continue;
                }

                candidates.Add(new LobbyRelicOffer(id, price));
            }
        }

        int offerCount = Math.Min(Math.Max(0, maximumCount), candidates.Count);
        var offers = new List<LobbyRelicOffer>(offerCount);

        for (int i = 0; i < offerCount; i++)
        {
            int index = random.NextIndex(candidates.Count);
            offers.Add(candidates[index]);
            candidates.RemoveAt(index);
        }

        return offers;
    }
}
