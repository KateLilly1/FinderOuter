// The FinderOuter
// Copyright (c) 2020 Coding Enthusiast
// Distributed under the MIT software license, see the accompanying
// file LICENCE or http://www.opensource.org/licenses/mit-license.php.

using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace FinderOuter.Backend.Hashing
{
    /// <summary>
    /// Implementation of Keccak-256 as used by Ethereum.
    /// NOTE: This is NOT SHA3-256. They differ in the padding byte (0x01 vs 0x06).
    /// </summary>
    public static class Keccak256Fo
    {
        public const int HashByteSize = 32;

        // Rate for Keccak-256: 1088 bits = 136 bytes
        private const int Rate = 136;

        private static readonly ulong[] RoundConstants =
        {
            0x0000000000000001UL, 0x0000000000008082UL, 0x800000000000808AUL, 0x8000000080008000UL,
            0x000000000000808BUL, 0x0000000080000001UL, 0x8000000080008081UL, 0x8000000000008009UL,
            0x000000000000008AUL, 0x0000000000000088UL, 0x0000000080008009UL, 0x000000008000000AUL,
            0x000000008000808BUL, 0x800000000000008BUL, 0x8000000000008089UL, 0x8000000000008003UL,
            0x8000000000008002UL, 0x8000000000000080UL, 0x000000000000800AUL, 0x800000008000000AUL,
            0x8000000080008081UL, 0x8000000000008080UL, 0x0000000080000001UL, 0x8000000080008008UL,
        };

        // Rotation offsets indexed as state[x + 5*y]
        private static readonly int[] Rho =
        {
             0,  1, 62, 28, 27,
            36, 44,  6, 55, 20,
             3, 10, 43, 25, 39,
            41, 45, 15, 21,  8,
            18,  2, 61, 56, 14,
        };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong RotL(ulong v, int n) => (v << n) | (v >> (64 - n));

        private static void KeccakF(ulong[] s)
        {
            ulong c0, c1, c2, c3, c4, d;
            ulong[] b = new ulong[25];

            for (int round = 0; round < 24; round++)
            {
                // Theta
                c0 = s[0] ^ s[5] ^ s[10] ^ s[15] ^ s[20];
                c1 = s[1] ^ s[6] ^ s[11] ^ s[16] ^ s[21];
                c2 = s[2] ^ s[7] ^ s[12] ^ s[17] ^ s[22];
                c3 = s[3] ^ s[8] ^ s[13] ^ s[18] ^ s[23];
                c4 = s[4] ^ s[9] ^ s[14] ^ s[19] ^ s[24];

                d = c4 ^ RotL(c1, 1); s[0] ^= d; s[5] ^= d; s[10] ^= d; s[15] ^= d; s[20] ^= d;
                d = c0 ^ RotL(c2, 1); s[1] ^= d; s[6] ^= d; s[11] ^= d; s[16] ^= d; s[21] ^= d;
                d = c1 ^ RotL(c3, 1); s[2] ^= d; s[7] ^= d; s[12] ^= d; s[17] ^= d; s[22] ^= d;
                d = c2 ^ RotL(c4, 1); s[3] ^= d; s[8] ^= d; s[13] ^= d; s[18] ^= d; s[23] ^= d;
                d = c3 ^ RotL(c0, 1); s[4] ^= d; s[9] ^= d; s[14] ^= d; s[19] ^= d; s[24] ^= d;

                // Rho and Pi
                for (int x = 0; x < 5; x++)
                    for (int y = 0; y < 5; y++)
                        b[y + 5 * ((2 * x + 3 * y) % 5)] = RotL(s[x + 5 * y], Rho[x + 5 * y]);

                // Chi
                for (int y = 0; y < 5; y++)
                {
                    int row = 5 * y;
                    s[row + 0] = b[row + 0] ^ (~b[row + 1] & b[row + 2]);
                    s[row + 1] = b[row + 1] ^ (~b[row + 2] & b[row + 3]);
                    s[row + 2] = b[row + 2] ^ (~b[row + 3] & b[row + 4]);
                    s[row + 3] = b[row + 3] ^ (~b[row + 4] & b[row + 0]);
                    s[row + 4] = b[row + 4] ^ (~b[row + 0] & b[row + 1]);
                }

                // Iota
                s[0] ^= RoundConstants[round];
            }
        }

        public static byte[] ComputeHash(byte[] data) => ComputeHash(data.AsSpan());

        public static byte[] ComputeHash(ReadOnlySpan<byte> data)
        {
            ulong[] state = new ulong[25];
            int offset = 0;

            // Absorb complete blocks
            while (offset + Rate <= data.Length)
            {
                for (int i = 0; i < Rate / 8; i++)
                    state[i] ^= BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(offset + i * 8, 8));
                KeccakF(state);
                offset += Rate;
            }

            // Pad and absorb the final block (Keccak padding: 0x01 ... 0x80, NOT SHA3's 0x06)
            Span<byte> last = stackalloc byte[Rate];
            last.Clear();
            data.Slice(offset).CopyTo(last);
            last[data.Length - offset] = 0x01;
            last[Rate - 1] |= 0x80;

            for (int i = 0; i < Rate / 8; i++)
                state[i] ^= BinaryPrimitives.ReadUInt64LittleEndian(last.Slice(i * 8, 8));
            KeccakF(state);

            // Squeeze 32 bytes
            byte[] hash = new byte[32];
            for (int i = 0; i < 4; i++)
                BinaryPrimitives.WriteUInt64LittleEndian(hash.AsSpan(i * 8, 8), state[i]);
            return hash;
        }
    }
}
