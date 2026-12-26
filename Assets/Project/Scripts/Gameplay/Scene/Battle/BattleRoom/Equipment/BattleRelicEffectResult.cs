using System;

// Presentation payload only. No scene references or mutable combat state.
public readonly struct BattleRelicEffectResult
{
    public readonly string RelicId;
    public readonly string TargetId;
    public readonly string OwnerCharacterId;
    public readonly string EffectId;
    public readonly int Amount;
    // Actual source contribution; Amount may include the whole triggered application.
    public readonly int SourceContribution;
    public readonly bool Enemy;

    public BattleRelicEffectResult(string relicId, string targetId, string effectId, int amount,
        bool enemy = false, string ownerCharacterId = null, int sourceContribution = -1)
    {
        RelicId = relicId;
        TargetId = targetId;
        OwnerCharacterId = ownerCharacterId ?? (enemy ? null : targetId);
        EffectId = effectId;
        Amount = amount;
        SourceContribution = sourceContribution < 0 ? amount : sourceContribution;
        Enemy = enemy;
    }
}

public static class BattleRelicEffectEvents
{
    public static event Action<BattleRelicEffectResult> Applied;

    // Synchronous presentation only. Nested triggers (e.g. a kill during damage)
    // have their own scope, even when they occur in the same frame.
    [ThreadStatic] private static Activation activation;

    internal static object CurrentActivation => activation;
    public static IDisposable BeginActivation() => new Activation();

    private sealed class Activation : IDisposable
    {
        private readonly Activation parent = activation;
        internal System.Collections.Generic.Dictionary<(object Feed, string Owner, string Relic), Presentation> Entries;
        internal System.Collections.Generic.HashSet<(object Feed, string Owner, string Relic, bool Enemy, string Target)> Labels;
        internal Activation() => activation = this;
        public void Dispose() => activation = parent;
    }

    // Claim at publish time: the popup callback can run after this activation has ended.
    public static bool TryClaimTargetLabel(object feed, BattleRelicEffectResult result)
    {
        if (activation == null) return true;
        var labels = activation.Labels ??= new();
        return labels.Add((feed, result.OwnerCharacterId, result.RelicId, result.Enemy, result.TargetId));
    }

    private sealed class Presentation
    {
        internal Action callbacks;
        private bool played;
        internal void Add(Action callback)
        {
            if (played) callback();
            else callbacks += callback;
        }
        internal void Play()
        {
            played = true;
            callbacks?.Invoke();
            callbacks = null;
        }
    }

    // Only the first result queues a row. Keep every target callback, including
    // callbacks received after the feed has already displayed the first row.
    public static bool TryQueuePresentation(object feed, BattleRelicEffectResult result,
        Action callback, out Action play)
    {
        play = callback;
        if (activation == null) return true;
        var key = (feed, result.OwnerCharacterId, result.RelicId);
        var entries = activation.Entries ??= new();
        if (entries.TryGetValue(key, out var entry))
        {
            entry.Add(callback);
            return false;
        }
        entry = new Presentation();
        entry.Add(callback);
        entries.Add(key, entry);
        play = entry.Play;
        return true;
    }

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
