using System.Collections.Generic;
using Relic.Gameplay.Data;

public enum LobbyRelicPurchaseFailure
{
    None,
    InvalidRequest,
    RelicNotFound,
    NotActiveRelic,
    UnknownRarity,
    AlreadyOwned,
    PurchaseLimitReached,
    InsufficientBlueDustium,
    Undiscovered
}

public readonly struct LobbyRelicPurchaseCommand
{
    public LobbyRelicPurchaseCommand(string relicId)
    {
        RelicId = relicId;
    }

    public string RelicId { get; }
}

public readonly struct LobbyRelicPurchaseResult
{
    public LobbyRelicPurchaseResult(
        bool succeeded,
        string relicId,
        int price,
        LobbyRelicPurchaseFailure failure)
    {
        Succeeded = succeeded;
        RelicId = relicId;
        Price = price;
        Failure = failure;
    }

    public bool Succeeded { get; }
    public string RelicId { get; }
    public int Price { get; }
    public LobbyRelicPurchaseFailure Failure { get; }
}

public sealed class LobbyRelicPurchaseService
{
    private readonly RelicDatabase relicDatabase;

    public LobbyRelicPurchaseService(RelicDatabase relicDatabase)
    {
        this.relicDatabase = relicDatabase;
    }

    public LobbyRelicPurchaseResult Execute(
        LobbyRelicPurchaseCommand command,
        LobbyRuntimeData runtime,
        IEnumerable<CharacterRuntimeData> characters = null,
        System.Func<string, bool> isDiscovered = null)
    {
        string relicId = command.RelicId?.Trim();
        if (runtime == null || string.IsNullOrEmpty(relicId))
            return Fail(relicId, LobbyRelicPurchaseFailure.InvalidRequest);

        if (relicDatabase == null || !relicDatabase.TryGet(relicId, out RelicData relic))
            return Fail(relicId, LobbyRelicPurchaseFailure.RelicNotFound);

        if (!LobbyRelicPricePolicy.TryGetPrice(relic, out int price))
            return Fail(relicId, LobbyRelicPurchaseFailure.UnknownRarity);

        HashSet<string> ownedRelicIds = LobbyRelicShopPurchaseLimit.GetOwnedRelicIds(runtime, characters);
        if (ownedRelicIds.Contains(relicId))
            return Fail(relicId, LobbyRelicPurchaseFailure.AlreadyOwned, price);

        if (ownedRelicIds.Count >= LobbyRelicShopPurchaseLimit.MaxOwnedRelics)
            return Fail(relicId, LobbyRelicPurchaseFailure.PurchaseLimitReached, price);

        if (!LobbyRelicOfferService.IsUnlocked(relic, isDiscovered))
            return Fail(relicId, LobbyRelicPurchaseFailure.Undiscovered, price);

        if (runtime.BlueDustium < price)
            return Fail(relicId, LobbyRelicPurchaseFailure.InsufficientBlueDustium, price);

        runtime.BlueDustium -= price;
        runtime.OwnedRelicIds ??= new List<string>();
        runtime.OwnedRelicIds.Add(relicId);

        return new LobbyRelicPurchaseResult(true, relicId, price, LobbyRelicPurchaseFailure.None);
    }

    private static LobbyRelicPurchaseResult Fail(
        string relicId,
        LobbyRelicPurchaseFailure failure,
        int price = 0)
    {
        return new LobbyRelicPurchaseResult(false, relicId, price, failure);
    }
}
