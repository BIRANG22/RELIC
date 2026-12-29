using System;
using System.Collections.Generic;
using Relic.Gameplay.Data;

public static class LobbyRelicRefreshPricePolicy
{
    public const int BasePrice = 50;
    public const int InitialIncrease = 15;
    public const int IncreaseStep = 5;

    // 50 -> 65 -> 85 -> 110 -> 140 -> 175 ...
    public static int GetPrice(int successfulRefreshCount)
    {
        int count = Math.Max(0, successfulRefreshCount);
        long extra = (long)InitialIncrease * count
                   + (long)IncreaseStep * count * (count - 1) / 2;
        long price = BasePrice + extra;
        return price >= int.MaxValue ? int.MaxValue : (int)price;
    }
}

public enum LobbyRelicRefreshFailure
{
    None,
    InvalidRuntime,
    AllOffersPurchased,
    PurchaseLimitReached,
    InsufficientBlueDustium,
    NotEnoughCandidates
}

public readonly struct LobbyRelicRefreshResult
{
    public LobbyRelicRefreshResult(bool succeeded, int price, LobbyRelicRefreshFailure failure)
    {
        Succeeded = succeeded;
        Price = price;
        Failure = failure;
    }

    public bool Succeeded { get; }
    public int Price { get; }
    public LobbyRelicRefreshFailure Failure { get; }
}

public sealed class LobbyRelicRefreshService
{
    private readonly RelicDatabase relicDatabase;
    private readonly ILobbyRelicShopRandom random;

    public LobbyRelicRefreshService(RelicDatabase relicDatabase, ILobbyRelicShopRandom random)
    {
        this.relicDatabase = relicDatabase;
        this.random = random;
    }

    public LobbyRelicRefreshResult Execute(
        LobbyRuntimeData runtime, int nextSeed, IEnumerable<CharacterRuntimeData> characters = null,
        Func<string, bool> isDiscovered = null)
    {
        int refreshCount = Math.Max(0, runtime?.RelicRefreshCount ?? 0);
        int price = LobbyRelicRefreshPricePolicy.GetPrice(refreshCount);

        if (runtime == null || relicDatabase == null || random == null || runtime.RelicOfferIds == null)
            return Fail(price, LobbyRelicRefreshFailure.InvalidRuntime);

        HashSet<string> ownedRelicIds = LobbyRelicShopPurchaseLimit.GetOwnedRelicIds(runtime, characters);
        var refreshableSlotIndices = new List<int>();
        for (int i = 0; i < runtime.RelicOfferIds.Count; i++)
        {
            string offerId = runtime.RelicOfferIds[i];
            if (!string.IsNullOrWhiteSpace(offerId) && !ownedRelicIds.Contains(offerId.Trim()))
                refreshableSlotIndices.Add(i);
        }

        if (refreshableSlotIndices.Count == 0)
            return Fail(price, LobbyRelicRefreshFailure.AllOffersPurchased);

        if (ownedRelicIds.Count >= LobbyRelicShopPurchaseLimit.MaxOwnedRelics)
            return Fail(price, LobbyRelicRefreshFailure.PurchaseLimitReached);

        if (runtime.BlueDustium < price)
            return Fail(price, LobbyRelicRefreshFailure.InsufficientBlueDustium);

        var excludedIds = new List<string>(ownedRelicIds);

        // ���� ���� ���� ������ ���� ���ο� ������� �� ���� �ĺ����� �����մϴ�.
        // ������ ������ �״�� �����ϰ�, �̱��� ���Ը� �� ������ ��ü�մϴ�.
        for (int i = 0; i < runtime.RelicOfferIds.Count; i++)
        {
            string offerId = runtime.RelicOfferIds[i];
            if (!string.IsNullOrWhiteSpace(offerId))
                excludedIds.Add(offerId.Trim());
        }

        IReadOnlyList<LobbyRelicOffer> replacements = new LobbyRelicOfferService(random).BuildOffers(
            relicDatabase.GetAll(), excludedIds, refreshableSlotIndices.Count, isDiscovered);
        if (replacements.Count < refreshableSlotIndices.Count)
            return Fail(price, LobbyRelicRefreshFailure.NotEnoughCandidates);

        for (int i = 0; i < refreshableSlotIndices.Count; i++)
            runtime.RelicOfferIds[refreshableSlotIndices[i]] = replacements[i].RelicId;

        runtime.BlueDustium -= price;
        runtime.RelicRefreshCount = refreshCount + 1;
        runtime.RelicOfferSeed = nextSeed == 0 ? 1 : nextSeed;

        return new LobbyRelicRefreshResult(true, price, LobbyRelicRefreshFailure.None);
    }

    public static bool AreAllOffersPurchased(LobbyRuntimeData runtime, HashSet<string> ownedRelicIds = null)
    {
        if (runtime?.RelicOfferIds == null || runtime.RelicOfferIds.Count == 0)
            return true;

        ownedRelicIds ??= LobbyRelicShopPurchaseLimit.GetOwnedRelicIds(runtime);
        for (int i = 0; i < runtime.RelicOfferIds.Count; i++)
        {
            string offerId = runtime.RelicOfferIds[i];
            if (!string.IsNullOrWhiteSpace(offerId) && !ownedRelicIds.Contains(offerId.Trim()))
                return false;
        }

        return true;
    }

    private static LobbyRelicRefreshResult Fail(int price, LobbyRelicRefreshFailure failure)
    {
        return new LobbyRelicRefreshResult(false, price, failure);
    }
}
