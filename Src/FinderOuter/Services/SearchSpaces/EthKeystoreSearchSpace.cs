// The FinderOuter
// Copyright (c) 2020 Coding Enthusiast
// Distributed under the MIT software license, see the accompanying
// file LICENCE or http://www.opensource.org/licenses/mit-license.php.

using Autarkysoft.Bitcoin;
using FinderOuter.Backend.Hashing;
using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;

namespace FinderOuter.Services.SearchSpaces
{
    public class EthKeystoreSearchSpace : SearchSpaceBase
    {
        public int PasswordLength { get; private set; }
        public int MaxPasswordSize { get; private set; }
        public byte[] Salt { get; private set; }
        public int Iterations { get; private set; }
        public int DkLen { get; private set; }
        public byte[] Ciphertext { get; private set; }
        public byte[] ExpectedMac { get; private set; }

        // Word list mode
        public byte[] AllValues { get; private set; }
        public int[] PermutationLengths { get; private set; }
        public int[] PermutationSizes { get; private set; }
        public string[] AllWords { get; set; }

        // Alphanumeric mode
        public byte[] AlphaAllValues { get; private set; }


        public bool Process(string json, int passLength, out string error)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Keystore JSON cannot be null or empty.";
                return false;
            }

            try
            {
                JsonNode root = JsonNode.Parse(json);
                if (root is null)
                {
                    error = "Failed to parse keystore JSON.";
                    return false;
                }

                JsonNode crypto = root["crypto"] ?? root["Crypto"];
                if (crypto is null)
                {
                    error = "Missing 'crypto' field in keystore JSON.";
                    return false;
                }

                string kdf = crypto["kdf"]?.GetValue<string>() ?? crypto["Kdf"]?.GetValue<string>();
                if (kdf is null)
                {
                    error = "Missing 'kdf' field in keystore JSON.";
                    return false;
                }
                if (!kdf.Equals("pbkdf2", StringComparison.OrdinalIgnoreCase))
                {
                    error = $"Only 'pbkdf2' KDF is supported. The keystore uses '{kdf}'.";
                    return false;
                }

                JsonNode kdfparams = crypto["kdfparams"] ?? crypto["Kdfparams"];
                if (kdfparams is null)
                {
                    error = "Missing 'kdfparams' field in keystore JSON.";
                    return false;
                }

                string saltHex = kdfparams["salt"]?.GetValue<string>();
                if (saltHex is null)
                {
                    error = "Missing 'salt' in kdfparams.";
                    return false;
                }

                try
                {
                    Salt = Convert.FromHexString(saltHex);
                }
                catch
                {
                    error = "Invalid hex string for 'salt' in kdfparams.";
                    return false;
                }

                int iters = kdfparams["c"]?.GetValue<int>() ?? 0;
                if (iters <= 0)
                {
                    error = "Invalid or missing iteration count 'c' in kdfparams.";
                    return false;
                }
                Iterations = iters;

                int dklen = kdfparams["dklen"]?.GetValue<int>() ?? 0;
                if (dklen < 32)
                {
                    error = $"Derived key length 'dklen' must be at least 32, got {dklen}.";
                    return false;
                }
                DkLen = dklen;

                string prf = kdfparams["prf"]?.GetValue<string>();
                if (prf is not null && !prf.Equals("hmac-sha256", StringComparison.OrdinalIgnoreCase))
                {
                    error = $"Only 'hmac-sha256' PRF is supported, got '{prf}'.";
                    return false;
                }

                string ciphertextHex = crypto["ciphertext"]?.GetValue<string>();
                if (ciphertextHex is null)
                {
                    error = "Missing 'ciphertext' in keystore JSON.";
                    return false;
                }
                try
                {
                    Ciphertext = Convert.FromHexString(ciphertextHex);
                }
                catch
                {
                    error = "Invalid hex string for 'ciphertext'.";
                    return false;
                }

                string macHex = crypto["mac"]?.GetValue<string>();
                if (macHex is null)
                {
                    error = "Missing 'mac' in keystore JSON.";
                    return false;
                }
                try
                {
                    ExpectedMac = Convert.FromHexString(macHex);
                }
                catch
                {
                    error = "Invalid hex string for 'mac'.";
                    return false;
                }
                if (ExpectedMac.Length != Keccak256Fo.HashByteSize)
                {
                    error = $"MAC must be {Keccak256Fo.HashByteSize} bytes, got {ExpectedMac.Length}.";
                    return false;
                }
            }
            catch (Exception ex)
            {
                error = $"Failed to parse keystore JSON: {ex.Message}";
                return false;
            }

            if (passLength < 1)
            {
                error = "Password length must be at least 1.";
                return false;
            }

            PasswordLength = passLength;
            error = string.Empty;
            return true;
        }


        public bool SetValues(string[][] result, out string error)
        {
            if (result.Length != PasswordLength || result.Any(x => x.Length < 1))
            {
                error = "At least 1 possible password is needed per position.";
                return false;
            }

            int totalLen = 0;
            for (int i = 0; i < result.Length; i++)
            {
                totalLen += result[i].Length;
            }

            PermutationLengths = new int[totalLen];
            PermutationCounts = new int[PasswordLength];
            PermutationSizes = new int[PasswordLength];

            FastStream stream = new();
            int index1 = 0;
            int index2 = 0;
            MaxPasswordSize = 0;
            foreach (string[] item in result)
            {
                int max = 0;
                foreach (string s in item)
                {
                    byte[] t = Encoding.UTF8.GetBytes(s);
                    stream.Write(t);
                    PermutationLengths[index1++] = t.Length;
                    PermutationSizes[index2] += t.Length;

                    if (t.Length > max)
                        max = t.Length;
                }
                Debug.Assert(max > 0);
                MaxPasswordSize += max;
                PermutationCounts[index2++] = item.Length;
            }

            AllValues = stream.ToByteArray();

            error = string.Empty;
            return true;
        }


        public bool SetAlphanumericValues(byte[] allValues, out string error)
        {
            if (allValues is null || allValues.Length == 0)
            {
                error = "No character values defined.";
                return false;
            }

            MaxPasswordSize = PasswordLength;
            AlphaAllValues = allValues;
            PermutationCounts = new int[PasswordLength];
            Array.Fill(PermutationCounts, allValues.Length);

            error = string.Empty;
            return true;
        }
    }
}
