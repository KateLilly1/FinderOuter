// The FinderOuter
// Copyright (c) 2020 Coding Enthusiast
// Distributed under the MIT software license, see the accompanying
// file LICENCE or http://www.opensource.org/licenses/mit-license.php.

using FinderOuter.Backend.Hashing;
using FinderOuter.Models;
using FinderOuter.Services.SearchSpaces;
using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace FinderOuter.Services
{
    public class EthKeystoreService
    {
        public EthKeystoreService(IReport rep)
        {
            report = rep;
        }


        private readonly IReport report;
        private EthKeystoreSearchSpace searchSpace;


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static unsafe bool MoveNextAlpha(int* items, int len, int max)
        {
            for (int i = len - 1; i >= 0; i--)
            {
                items[i]++;
                if (items[i] == max)
                    items[i] = 0;
                else
                    return true;
            }
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static unsafe bool MoveNext(PermutationVar* items, int len)
        {
            for (int i = len - 1; i >= 0; i--)
            {
                if (items[i].Increment())
                    return true;
            }
            return false;
        }

        // Verify candidate by deriving key via PBKDF2-SHA256 and checking the Keccak-256 MAC.
        private bool CheckPassword(ReadOnlySpan<byte> passBytes)
        {
            byte[] derivedKey = Rfc2898DeriveBytes.Pbkdf2(
                passBytes,
                searchSpace.Salt,
                searchSpace.Iterations,
                HashAlgorithmName.SHA256,
                searchSpace.DkLen);

            // MAC = Keccak256(derivedKey[16:32] || ciphertext)
            int macInputLen = 16 + searchSpace.Ciphertext.Length;
            byte[] macInput = new byte[macInputLen];
            Buffer.BlockCopy(derivedKey, 16, macInput, 0, 16);
            Buffer.BlockCopy(searchSpace.Ciphertext, 0, macInput, 16, searchSpace.Ciphertext.Length);

            byte[] mac = Keccak256Fo.ComputeHash(macInput);

            for (int i = 0; i < Keccak256Fo.HashByteSize; i++)
            {
                if (mac[i] != searchSpace.ExpectedMac[i])
                    return false;
            }
            return true;
        }


        public unsafe void MainLoop(int firstItem, ParallelLoopState loopState)
        {
            PermutationVar[] items = new PermutationVar[searchSpace.PasswordLength];
            byte[] passBa = new byte[searchSpace.MaxPasswordSize];

            fixed (byte* passBaPt = &passBa[0], allVals = &searchSpace.AllValues[0])
            fixed (int* lens = &searchSpace.PermutationLengths[0], sizePt = &searchSpace.PermutationSizes[0])
            fixed (PermutationVar* itemsPt = &items[0])
            {
                byte* tvals = allVals;
                int* tlens = lens;
                for (int i = 0; i < items.Length; i++)
                {
                    int size = searchSpace.PermutationCounts[i];
                    items[i] = new PermutationVar(size, tvals, tlens);
                    tvals += sizePt[i];
                    tlens += size;
                }

                for (int i = 0; i < firstItem; i++)
                {
#if DEBUG
                    bool b =
#endif
                    itemsPt[0].Increment();
#if DEBUG
                    Debug.Assert(b);
#endif
                }

                do
                {
                    if (loopState.IsStopped)
                        return;

                    passBa.AsSpan().Clear();
                    int totalPassLen = 0;
                    foreach (var item in items)
                        totalPassLen += item.WriteValue(passBaPt + totalPassLen, passBa.Length);

                    if (CheckPassword(passBa.AsSpan(0, totalPassLen)))
                    {
                        loopState.Stop();
                        report.FoundAnyResult = true;

                        char[] temp = new char[totalPassLen];
                        for (int i = 0; i < totalPassLen; i++)
                            temp[i] = (char)passBaPt[i];

                        report.AddMessageSafe($"Password is: {new string(temp)}");
                        return;
                    }

                } while (MoveNext(itemsPt + 1, items.Length - 1));
            }
        }


        private void StartParallel()
        {
            int max = searchSpace.PermutationCounts[0];
            report.SetProgressStep(max);
            ParallelOptions opts = report.BuildParallelOptions();
            Parallel.For(0, max, opts, (firstItem, state) => MainLoop(firstItem, state));
        }


        public async void Find(EthKeystoreSearchSpace ss)
        {
            report.Init();

            searchSpace = ss;
            report.SetTotal(searchSpace.GetTotal());
            report.Timer.Start();

            await Task.Run(StartParallel);

            report.Finalize();
        }


        public unsafe void MainLoopAlphanumeric(int firstItem, ParallelLoopState loopState)
        {
            int passLen = searchSpace.PasswordLength;
            byte[] allValues = searchSpace.AlphaAllValues;
            int valCount = allValues.Length;

            int[] items = new int[passLen];
            items[0] = firstItem;

            byte[] passBa = new byte[passLen];

            fixed (int* itemsPt = &items[0])
            fixed (byte* valPt = &allValues[0], passBaPt = &passBa[0])
            {
                do
                {
                    if (loopState.IsStopped)
                        return;

                    for (int i = 0; i < passLen; i++)
                        passBaPt[i] = valPt[itemsPt[i]];

                    if (CheckPassword(passBa))
                    {
                        loopState.Stop();
                        report.FoundAnyResult = true;

                        char[] temp = new char[passLen];
                        for (int i = 0; i < passLen; i++)
                            temp[i] = (char)valPt[itemsPt[i]];

                        report.AddMessageSafe($"Password is: {new string(temp)}");
                        return;
                    }

                } while (MoveNextAlpha(itemsPt + 1, passLen - 1, valCount));
            }

            report.IncrementProgress();
        }


        private void StartAlphanumericParallel()
        {
            int max = searchSpace.AlphaAllValues.Length;
            report.SetProgressStep(max);
            ParallelOptions opts = report.BuildParallelOptions();
            Parallel.For(0, max, opts, (firstItem, state) => MainLoopAlphanumeric(firstItem, state));
        }


        public async void FindAlphanumeric(EthKeystoreSearchSpace ss)
        {
            report.Init();

            searchSpace = ss;
            report.SetTotal(searchSpace.GetTotal());
            report.Timer.Start();

            await Task.Run(StartAlphanumericParallel);

            report.Finalize();
        }
    }
}
