using System.Security.Cryptography;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.Updates
{
    /// <summary>
    /// Whether a release's SHA256SUMS.txt was signed by the project. The private key is on the maintainer's computer and
    /// never on GitHub, so someone who gets into the GitHub account still can't make an update the app would install.
    /// How to make the key and sign: tools/signing/README.md.
    /// </summary>
    public static class ReleaseSignature
    {
        /// <summary>
        /// The public keys (ECDSA P-256, base64) whose signature is accepted; two while one replaces the other.
        /// While there is none, updates are checked against their checksums only.
        /// </summary>
        public static readonly string[] PublicKeys = { };

        /// <summary>Whether <paramref name="signature"/> (base64) is one of the keys' signature of exactly these bytes.</summary>
        public static bool IsValid(byte[] signed, string signature, IEnumerable<string> publicKeys)
        {
            byte[] bytes = new byte[signature.Length];
            if (!Convert.TryFromBase64String(signature.Trim(), bytes, out int length)) return false;
            foreach (string publicKey in publicKeys)
            {
                try
                {
                    using ECDsa key = ECDsa.Create();
                    key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
                    if (key.VerifyData(signed, bytes.AsSpan(0, length), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)) return true;
                }
                catch (Exception ex) when (ex is CryptographicException or FormatException) { /* not a signature of this key */ }
            }
            return false;
        }
    }
}
