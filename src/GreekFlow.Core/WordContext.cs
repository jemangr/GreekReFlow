using System.Globalization;
using System.Text;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core
{
    /// <summary>
    /// Chooses between short words that sound the same and are typed the same ("tis": τις or της, "ton": τον or των,
    /// "ti": τι or τη, "i": οι or η) by the word before and the word after.
    /// </summary>
    /// <remarks>
    /// Each word and word ending next to them adds to a score, learned from real sentences (tools/make_context.py). Someone
    /// who writes η as h and ω as w ("ths", "twn") means "tis" and "ton" as they are spelled: see <see cref="Follow"/>.
    /// </remarks>
    public sealed class WordContext
    {
        private const int MaxHabit = 3;
        private const double PerHabit = 1.5;

        private static readonly Dictionary<string, (string AsSpelled, string Other)> Pairs = new Dictionary<string, (string, string)>
        {
            ["tis"] = ("τις", "της"), ["ton"] = ("τον", "των"), ["ti"] = ("τι", "τη"), ["i"] = ("οι", "η"),
        };

        private static readonly Lazy<Dictionary<string, Dictionary<string, float>>> Embedded = new Lazy<Dictionary<string, Dictionary<string, float>>>(ReadEmbedded);
        private readonly Dictionary<string, Dictionary<string, float>> _weights = Embedded.Value;
        private int _habit; // above 0: writes h for η and w for ω

        /// <summary>Whether this is one of the words it chooses.</summary>
        public static bool Covers(string typed) => Pairs.ContainsKey(typed.ToLowerInvariant());

        /// <summary>
        /// The word meant by <paramref name="typed"/>, in lowercase, or null if it isn't one of these.
        /// </summary>
        /// <param name="before">The Greek word before it, or "" (the start, punctuation, an English word).</param>
        /// <param name="after">The Greek word after it, "" if there is none, or null if it isn't typed yet.</param>
        public string? Choose(string typed, string before, string? after)
        {
            string word = typed.ToLowerInvariant();
            if (!Pairs.TryGetValue(word, out (string AsSpelled, string Other) pair)) return null;
            Dictionary<string, float> weights = _weights[word];
            double score = weights[""];
            void Add(string feature) => score += weights.GetValueOrDefault(feature);

            before = GreekText.ToSpelling(before);
            Add("<" + before);
            for (int k = 2; k <= 3; k++)
                if (before.Length > k) Add("<-" + before[^k..]);
            if (after == null) Add("?");
            else
            {
                after = GreekText.ToSpelling(after);
                Add(">" + after);
                for (int k = 1; k <= 4; k++)
                    if (after.Length > k) Add(">-" + after[^k..]);
            }
            return score > Math.Max(0, _habit) * PerHabit ? pair.Other : pair.AsSpelled;
        }

        /// <summary>Learns from each converted word whether this user writes η and ω as they look or as they sound.</summary>
        public void Follow(string typed, string greek)
        {
            typed = typed.ToLowerInvariant();
            greek = GreekText.ToSpelling(greek);
            if (Pairs.ContainsKey(typed)) return;
            bool? spelled = greek.Contains('ω') ? typed.Contains('w')
                : greek.Contains('η') && !greek.Contains('θ') && !greek.Contains('χ') ? typed.Contains('h') : null;
            if (spelled is bool yes) _habit = Math.Clamp(_habit + (yes ? 1 : -1), -MaxHabit, MaxHabit);
        }

        private static Dictionary<string, Dictionary<string, float>> ReadEmbedded()
        {
            Dictionary<string, Dictionary<string, float>> all = new Dictionary<string, Dictionary<string, float>>();
            using Stream stream = typeof(WordContext).Assembly.GetManifestResourceStream("GreekFlow.Core.context.txt")
                ?? throw new InvalidOperationException("Embedded dictionary 'context.txt' is missing.");
            using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
            Dictionary<string, float> weights = new Dictionary<string, float>();
            while (reader.ReadLine() is string line)
            {
                string[] parts = line.Split(' ');
                if (parts[0] == "=") all[parts[1]] = weights = new Dictionary<string, float> { [""] = Number(parts[2]) };
                else if (parts.Length == 2) weights[parts[0]] = Number(parts[1]);
            }
            return all;
        }

        private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);
    }
}
