using System;

namespace Game.GameFlow.ProceduralLevel
{
    /// <summary>
    /// Stable 64-bit key derivation for replay-sensitive encounter decisions. It does
    /// not use runtime string hashes or consume a shared random stream.
    /// </summary>
    public static class DeterministicSeedDeriver
    {
        private const ulong CompositionDomain = 0x434F4D504F534954UL;
        private const ulong PlacementDomain = 0x504C4143454D454EUL;
        private const ulong CandidateDomain = 0x43414E4449444154UL;

        public static ulong DeriveCompositionSeed(
            long dungeonSeed,
            string stableRoomId,
            int waveIndex)
        {
            ValidateKey(stableRoomId, waveIndex);
            return Combine(
                CompositionDomain,
                unchecked((ulong)dungeonSeed),
                HashOrdinal(stableRoomId),
                unchecked((ulong)(uint)waveIndex));
        }

        public static ulong DerivePlacementSeed(
            long dungeonSeed,
            string stableRoomId,
            int waveIndex,
            int spawnIndex)
        {
            ValidateKey(stableRoomId, waveIndex);
            if (spawnIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(spawnIndex));
            }

            return Combine(
                PlacementDomain,
                unchecked((ulong)dungeonSeed),
                HashOrdinal(stableRoomId),
                unchecked((ulong)(uint)waveIndex),
                unchecked((ulong)(uint)spawnIndex));
        }

        public static ulong DeriveCandidateRank(
            ulong parentSeed,
            string stableCandidateId,
            int cycleIndex)
        {
            if (string.IsNullOrWhiteSpace(stableCandidateId))
            {
                throw new ArgumentException("A stable candidate ID is required.", nameof(stableCandidateId));
            }

            if (cycleIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(cycleIndex));
            }

            return Combine(
                CandidateDomain,
                parentSeed,
                HashOrdinal(stableCandidateId),
                unchecked((ulong)(uint)cycleIndex));
        }

        public static ulong Mix64(ulong value)
        {
            value += 0x9E3779B97F4A7C15UL;
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            return value ^ (value >> 31);
        }

        private static ulong HashOrdinal(string value)
        {
            const ulong offset = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offset;
            for (int index = 0; index < value.Length; index++)
            {
                ushort codeUnit = value[index];
                hash ^= (byte)codeUnit;
                hash *= prime;
                hash ^= (byte)(codeUnit >> 8);
                hash *= prime;
            }

            return hash;
        }

        private static ulong Combine(
            ulong part0,
            ulong part1,
            ulong part2,
            ulong part3)
        {
            ulong state = 0x6A09E667F3BCC909UL;
            state = CombinePart(state, part0, 0UL);
            state = CombinePart(state, part1, 1UL);
            state = CombinePart(state, part2, 2UL);
            return CombinePart(state, part3, 3UL);
        }

        private static ulong Combine(
            ulong part0,
            ulong part1,
            ulong part2,
            ulong part3,
            ulong part4)
        {
            ulong state = Combine(part0, part1, part2, part3);
            return CombinePart(state, part4, 4UL);
        }

        private static ulong CombinePart(ulong state, ulong part, ulong index)
        {
            return Mix64(state ^ Mix64(part + index));
        }

        private static void ValidateKey(string stableRoomId, int waveIndex)
        {
            if (string.IsNullOrWhiteSpace(stableRoomId))
            {
                throw new ArgumentException("A stable room ID is required.", nameof(stableRoomId));
            }

            if (waveIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(waveIndex));
            }
        }
    }
}
