using System.Collections.Generic;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using UnityEngine;

public sealed class ActiveRelicAvailability
{
    public bool CanUse;
    public string RelicId;
    public RelicData RelicData;
}

public sealed class ActiveRelicService
{
    private readonly CompoundDatabase compoundDatabase;

    public ActiveRelicService(CompoundDatabase compoundDatabase)
    {
        this.compoundDatabase = compoundDatabase;
    }

    public ActiveRelicAvailability GetConsumableAvailability(string itemId)
    {
        var availability = new ActiveRelicAvailability { RelicId = itemId?.Trim() ?? string.Empty };
        if (compoundDatabase == null || !compoundDatabase.TryGet(availability.RelicId, out CompoundData compound) || compound == null)
            return availability;
        availability.RelicData = compound;
        var entries = compound.EffectEntries;
        if (entries == null || entries.Count == 0) return availability;
        foreach (var entry in entries)
            if (entry == null || entry.EffectData == null || !consumableRegistry.TryGet(entry.EffectId, out _)) return availability;
        availability.CanUse = true;
        return availability;
    }

    private readonly BattleEffectRegistry consumableRegistry = new();

    public bool TryUsePartyEffects(string itemId, IReadOnlyList<CharacterRuntimeData> party)
    {
        var availability = GetConsumableAvailability(itemId);
        if (!availability.CanUse || party == null || party.Count == 0) return false;
        var units = Object.FindObjectsByType<BattleCharacter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var contexts = new List<BattleEffectContext>();
        var effects = new List<BattleEffectBase>();
        foreach (var entry in availability.RelicData.EffectEntries)
        {
            if (!consumableRegistry.TryGet(entry.EffectId, out var effect)) return false;
            if (effect.IsPartyShared)
            {
                var context = new BattleEffectContext { EffectId = entry.EffectId, Value = entry.ValueAmount, Count = entry.CountAmount };
                if (effect.CanApply(context)) { contexts.Add(context); effects.Add(effect); }
                continue;
            }
            var seen = new HashSet<CharacterRuntimeData>();
            foreach (var member in party)
            {
                if (member == null || !seen.Add(member) || (member.IsDead && !effect.AcceptsDeadTarget)) continue;
                BattleCharacter unit = null;
                foreach (var candidate in units)
                    if (candidate != null && candidate.RuntimeData == member) { unit = candidate; break; }
                if (unit == null) continue;
                var context = new BattleEffectContext { PlayerTarget = unit, EffectId = entry.EffectId, Value = entry.ValueAmount, Count = entry.CountAmount };
                if (effect.CanApply(context)) { contexts.Add(context); effects.Add(effect); }
            }
        }
        if (contexts.Count == 0) return false;
        for (int i = 0; i < contexts.Count; i++) effects[i].Execute(contexts[i]);
        return true;
    }
}
