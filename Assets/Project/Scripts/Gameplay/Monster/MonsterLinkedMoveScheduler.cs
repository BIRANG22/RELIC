using System;
using System.Collections.Generic;
using Relic.Gameplay.Battle;
using UnityEngine;

namespace Relic.Gameplay.Monster
{
    public static class MonsterLinkedMoveScheduler
    {
        public readonly struct Placement
        {
            public readonly int RequestIndex;
            public readonly int Slot;
            public readonly Vector2Int Offset;

            public Placement(int requestIndex, int slot, Vector2Int offset)
            {
                RequestIndex = requestIndex;
                Slot = slot;
                Offset = offset;
            }
        }

        public static List<Placement> SelectMoves(int firstSlot, int endSlot, int requestCount,
            Func<int, int, IReadOnlyList<Placement>, Predicate<Vector2Int>, Vector2Int> selectOffset)
        {
            var best = new List<Placement>();
            var selected = new List<Placement>();
            int maximum = Math.Min(endSlot - firstSlot, requestCount);
            if (maximum <= 0)
                return best;

            if (requestCount == 1)
            {
                int preferred = BattleRandom.Range(firstSlot, endSlot);
                for (int i = 0; i < endSlot - firstSlot; i++)
                {
                    int slot = firstSlot + (preferred - firstSlot + i) % (endSlot - firstSlot);
                    Vector2Int offset = selectOffset(0, slot, selected, _ => true);
                    if (offset == Vector2Int.zero)
                        continue;

                    best.Add(new Placement(0, slot, offset));
                    break;
                }
                return best;
            }

            // Shuffle the empty-slot choice together with the requests so tied
            // plans can use different starting slots.
            var slotOrders = new int[endSlot - firstSlot][];
            for (int i = 0; i < slotOrders.Length; i++)
            {
                var order = new int[requestCount + 1];
                for (int j = 0; j < order.Length; j++)
                    order[j] = j - 1;
                for (int j = order.Length - 1; j > 0; j--)
                {
                    int other = BattleRandom.Range(0, j + 1);
                    (order[j], order[other]) = (order[other], order[j]);
                }
                slotOrders[i] = order;
            }
            var placed = new bool[requestCount];
            Search(firstSlot);
            return best;

            void Search(int slot)
            {
                if (selected.Count > best.Count)
                {
                    best.Clear();
                    best.AddRange(selected);
                }

                if (slot >= endSlot || best.Count == maximum ||
                    selected.Count + endSlot - slot <= best.Count)
                    return;

                foreach (int index in slotOrders[slot - firstSlot])
                {
                    if (index < 0)
                    {
                        Search(slot + 1);
                        continue;
                    }
                    if (placed[index])
                        continue;

                    var tried = new HashSet<Vector2Int>();
                    while (best.Count < maximum)
                    {
                        Vector2Int offset = selectOffset(index, slot, selected, candidate => !tried.Contains(candidate));
                        if (offset == Vector2Int.zero || !tried.Add(offset))
                            break;
                        placed[index] = true;
                        selected.Add(new Placement(index, slot, offset));
                        Search(slot + 1);
                        selected.RemoveAt(selected.Count - 1);
                        placed[index] = false;
                    }
                }
            }
        }
    }
}
