using System;
using System.Collections.Generic;

namespace Relic.Gameplay.Data
{
    [Serializable]
    public sealed class NecromancyOwnerRecord
    {
        public string RuntimeId;
        public List<MortNecromancyTracker.SoldierDeathRecord> Soldiers = new();
    }

    [Serializable]
    public sealed class NecromancyRecords
    {
        public List<NecromancyOwnerRecord> Owners = new();
        public bool TryGetValue(string id, out List<MortNecromancyTracker.SoldierDeathRecord> soldiers)
        {
            soldiers = Owners.Find(x => x != null && x.RuntimeId == id)?.Soldiers;
            return soldiers != null;
        }
        public void Add(string id, List<MortNecromancyTracker.SoldierDeathRecord> soldiers) =>
            Owners.Add(new NecromancyOwnerRecord { RuntimeId = id, Soldiers = soldiers });
        public void Remove(string id) => Owners.RemoveAll(x => x == null || x.RuntimeId == id);
    }

    [Serializable]
    public sealed class MonsterApproachPosition
    {
        public string CharacterId;
        public int GridIndex;
    }
}
