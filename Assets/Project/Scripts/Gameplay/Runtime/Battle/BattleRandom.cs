using System;
using System.Collections.Generic;

namespace Relic.Gameplay.Battle
{
    [Serializable]
    public sealed class BattleRandomState
    {
        public uint State;
        public int Seed;
        public long DrawCount;

        public BattleRandomState Copy() => new BattleRandomState { State = State, Seed = Seed, DrawCount = DrawCount };
        public void Reset(int seed) { Seed = seed; State = unchecked((uint)seed); if (State == 0) State = 0x6D2B79F5u; DrawCount = 0; }
        public uint Next()
        {
            if (State == 0) Reset(Seed);
            uint x = State; x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            State = x; DrawCount++; return x;
        }
        public int Range(int min, int max)
        {
            if (max <= min) return min;
            ulong width = (ulong)((long)max - min);
            // xorshift32 emits 1..uint.MaxValue. Reject the incomplete interval.
            ulong limit = uint.MaxValue - uint.MaxValue % width;
            ulong sample; do { sample = (ulong)Next() - 1; } while (sample >= limit);
            return (int)(min + (long)(sample % width));
        }
        public float Value() => (Next() >> 8) * (1f / 16777216f);
    }

    public static class BattleRandom
    {
        // Runtime ownership belongs to DataManager. Detached state supports pure tests/bootstrap.
        private static BattleRandomState detached = new BattleRandomState();
        private static BattleRandomState Current => DataManager.Instance != null ? DataManager.Instance.RandomState : detached;
        // Only for synchronous map operations. Never hold this scope across a frame.
        public readonly struct MapScope : IDisposable
        {
            private readonly BattleRandomState previous;

            public MapScope(int seed)
            {
                previous = Current.Copy();
                SetSeed(seed);
            }

            public void Dispose()
            {
                if (previous != null)
                    Restore(previous);
            }
        }

        public static bool IsSeeded => Current.State != 0;
        private static void EnsureSeed() { if (!IsSeeded) SetSeed(Guid.NewGuid().GetHashCode()); }
        public static void SetSeed(int seed) => Current.Reset(seed);
        public static void ClearSeed() { Current.State = 0; Current.DrawCount = 0; }
        public static BattleRandomState Capture() { EnsureSeed(); return Current.Copy(); }
        public static void Restore(BattleRandomState snapshot)
        {
            if (snapshot == null || snapshot.State == 0) { ClearSeed(); return; }
            Current.State = snapshot.State; Current.Seed = snapshot.Seed; Current.DrawCount = snapshot.DrawCount;
        }
        public static int Range(int minInclusive, int maxExclusive) { EnsureSeed(); return Current.Range(minInclusive, maxExclusive); }
        public static float Range(float minInclusive, float maxInclusive) => maxInclusive <= minInclusive ? minInclusive : minInclusive + Value() * (maxInclusive - minInclusive);
        public static float Value() { EnsureSeed(); return Current.Value(); }
        public static T Pick<T>(IReadOnlyList<T> candidates) => candidates == null || candidates.Count == 0 ? default : candidates[Range(0, candidates.Count)];
    }
}
