using System;

// Presentation payload only. No scene references or mutable combat state.
public readonly struct BattleRelicEffectResult
{
    public readonly string RelicId;
    public readonly string TargetId;
    public readonly string OwnerCharacterId;
    public readonly string EffectId;
    public readonly int Amount;
    public readonly bool Enemy;

    public BattleRelicEffectResult(string relicId, string targetId, string effectId, int amount,
        bool enemy = false, string ownerCharacterId = null)
    {
        RelicId = relicId;
        TargetId = targetId;
        OwnerCharacterId = ownerCharacterId ?? (enemy ? null : targetId);
        EffectId = effectId;
        Amount = amount;
        Enemy = enemy;
    }
}

public static class BattleRelicEffectEvents
{
    public static event Action<BattleRelicEffectResult> Applied;

    public static void Publish(BattleRelicEffectResult result)
    {
        if (string.IsNullOrWhiteSpace(result.RelicId) || result.Amount == 0) return;
        // A presentation subscriber must never interrupt the committed combat result.
        if (Applied == null) return;
        foreach (Action<BattleRelicEffectResult> handler in Applied.GetInvocationList())
        {
            try { handler(result); }
            catch (Exception exception) { UnityEngine.Debug.LogException(exception); }
        }
    }
}
