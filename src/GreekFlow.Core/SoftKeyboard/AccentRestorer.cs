using System.Text;
using GreekFlow.Core.Layouts;

// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.SoftKeyboard
{
    /// <summary>
    /// Puts back the accents of words fixed from an on-screen keyboard. It has no accent key, so Greek typed on the
    /// English one ("kalhmera") has none, unlike on a computer ("kalhm;era"). A word gets the accent of its most common
    /// spelling (καλημερα → καλημέρα), and stays bare if the bare spelling is the more common one (που, πως, η).
    /// </summary>
    public sealed class AccentRestorer
    {
        private readonly Dictionary<string, string> _spelling = new Dictionary<string, string>();

        public static AccentRestorer LoadEmbedded()
        {
            using Stream stream = typeof(AccentRestorer).Assembly.GetManifestResourceStream("GreekFlow.Core.el_freq.txt")
                ?? throw new InvalidOperationException("Missing word list el_freq.txt");
            using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
            return Load(reader);
        }

        /// <param name="frequencies">"word count" per line, most common first.</param>
        public static AccentRestorer Load(TextReader frequencies)
        {
            AccentRestorer restorer = new AccentRestorer();
            while (frequencies.ReadLine() is string line)
            {
                int space = line.IndexOf(' ');
                string word = (space > 0 ? line[..space] : line).ToLowerInvariant().Normalize(NormalizationForm.FormC);
                string bare = LayoutLexicon.WithoutAccents(word);
                // The first spelling seen is the most common one.
                if (bare.Length == word.Length) restorer._spelling.TryAdd(bare, word);
            }
            foreach ((string bare, string word) in restorer._spelling.ToList())
                if (bare == word) restorer._spelling.Remove(bare); // nothing to add
            restorer._spelling.TrimExcess();
            return restorer;
        }

        /// <summary>The text with accents on its Greek words that have none. Its length never changes.</summary>
        public string Restore(string text)
        {
            StringBuilder result = new StringBuilder(text);
            int i = 0;
            while (i < text.Length)
            {
                if (!IsGreekLetter(text[i])) { i++; continue; }
                int start = i;
                while (i < text.Length && IsGreekLetter(text[i])) i++;
                string word = text[start..i];
                // Capitals are written without accents (ΚΑΛΗΜΕΡΑ).
                if (word.Length > 1 && word.All(char.IsUpper)) continue;
                if (!_spelling.TryGetValue(word.ToLowerInvariant(), out string? accented)) continue;
                for (int k = 0; k < word.Length; k++)
                    result[start + k] = char.IsUpper(word[k]) ? char.ToUpperInvariant(accented[k]) : accented[k];
            }
            return result.ToString();
        }

        internal static bool IsGreekLetter(char c) => c is >= '\u0370' and <= '\u03FF' && char.IsLetter(c);
    }
}
