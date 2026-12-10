using System;

namespace Leidian.Core
{
    public interface IRandom
    {
        float NextFloat();
        int NextInt(int minInclusive, int maxExclusive);
        bool Chance(float probability);
    }

    /// <summary>
    /// Deterministic XorShift64* PRNG for seeded combat & server-verifiable drops.
    /// </summary>
    public sealed class XorShift64Random : IRandom
    {
        private ulong _state;

        public XorShift64Random(ulong seed)
        {
            _state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
        }

        public ulong NextUInt64()
        {
            ulong x = _state;
            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            _state = x;
            return x * 0x2545F4914F6CDD1DUL;
        }

        public float NextFloat()
        {
            // Upper 24 bits mapped to [0, 1)
            return (NextUInt64() >> 40) * (1.0f / 16777216.0f);
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            ulong range = (ulong)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextUInt64() % range);
        }

        public bool Chance(float probability)
        {
            if (probability <= 0f) return false;
            if (probability >= 1f) return true;
            return NextFloat() < probability;
        }
    }
}
