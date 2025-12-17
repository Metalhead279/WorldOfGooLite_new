using System;

namespace WorldOfGooLite.Util
{
    /// <summary>Deterministic RNG to keep the "feel" stable across runs (useful for tuning).</summary>
    internal sealed class StableRandom
    {
        private uint _state;

        public StableRandom(uint seed)
        {
            _state = seed == 0 ? 1u : seed;
        }

        public uint NextU()
        {
            // xorshift32
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        public float NextFloat()
        {
            return (NextU() & 0x00FFFFFFu) / (float)0x01000000u; // [0,1)
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            uint r = NextU();
            uint range = (uint)(maxExclusive - minInclusive);
            return (int)(r % range) + minInclusive;
        }
    }
}
