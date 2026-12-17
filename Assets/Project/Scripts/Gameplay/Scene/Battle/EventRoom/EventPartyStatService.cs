using System;
using System.Collections.Generic;
namespace Relic.Gameplay.Data
{
    public enum EventPartyStat { Health, MaxHealth, MaxCost, CostRecovery }
    public readonly struct EventPartyStatCommand
    {
        public readonly EventPartyStat Stat;
        public readonly int Amount;
        public EventPartyStatCommand(EventPartyStat stat, int amount) { Stat=stat; Amount=amount; }
    }
    public readonly struct EventPartyStatResult
    {
        public readonly string CharacterId;
        public readonly EventPartyStat Stat;
        public readonly int Before, After;
        public EventPartyStatResult(string id, EventPartyStat stat, int before, int after)
        { CharacterId=id; Stat=stat; Before=before; After=after; }
    }
    public static class EventPartyStatService
    {
        private static int Add(int value,int amount) => (int)Math.Max(int.MinValue,Math.Min(int.MaxValue,(long)value+amount));
        private static int Clamp(int value,int max) => Math.Max(0,Math.Min(Math.Max(0,max),value));
        public static List<EventPartyStatResult> Execute(IEnumerable<CharacterRuntimeData> party, EventPartyStatCommand command)
        {
            var results = new List<EventPartyStatResult>();
            if(party==null) return results;
            var seen=new HashSet<CharacterRuntimeData>();
            foreach(var c in party)
            {
                if(c==null || !seen.Add(c)) continue;
                int before,after;
                switch(command.Stat)
                {
                    case EventPartyStat.Health:
                        before=c.CurrentHP; c.CurrentHP=Clamp(Add(c.CurrentHP,command.Amount),c.MaxHP); after=c.CurrentHP; break;
                    case EventPartyStat.MaxHealth:
                        before=c.MaxHP; c.RunMaxHPBonus=Add(c.RunMaxHPBonus,command.Amount);
                        c.MaxHP=Math.Max(0,Add(c.MaxHP,command.Amount));
                        c.CurrentHP=Clamp(Add(c.CurrentHP,Math.Max(0,command.Amount)),c.MaxHP); after=c.MaxHP; break;
                    case EventPartyStat.MaxCost:
                        before=c.MaxCost; c.RunMaxCostBonus=Add(c.RunMaxCostBonus,command.Amount);
                        c.MaxCost=Math.Max(0,Add(c.MaxCost,command.Amount));
                        c.CurrentCost=Clamp(Add(c.CurrentCost,Math.Max(0,command.Amount)),c.MaxCost); after=c.MaxCost; break;
                    case EventPartyStat.CostRecovery:
                        before=c.BonusCostRecovery; c.BonusCostRecovery=Add(c.BonusCostRecovery,command.Amount); after=c.BonusCostRecovery; break;
                    default: continue;
                }
                results.Add(new EventPartyStatResult(c.CharacterId,command.Stat,before,after));
            }
            return results;
        }
    }
}
