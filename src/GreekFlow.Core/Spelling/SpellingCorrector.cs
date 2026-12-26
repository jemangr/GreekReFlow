using System.Text;
using GreekFlow.Core.Layouts;

// GreekReFlow
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.Spelling
{
    /// <summary>
    /// Corrects one Greek word: a missing or misplaced accent (καλημερα → καλημέρα), and a typing or spelling mistake
    /// (καληέμρα, καλιμέρα). Words of the full dictionary are never changed, and a word that isn't there is changed only
    /// if one common word fits far better than any other: a wrong correction annoys more than a mistake left as typed.
    /// </summary>
    /// <remarks>
    /// Speed: a right word costs one lookup. For any other, the spellings one mistake away (a few hundred) are looked up
    /// among the common words, without creating a string for each. Memory: of the full dictionary's 830,000 words only a
    /// 32-bit hash each is kept. Two words sharing one is rare, and at worst leaves a mistake as typed.
    /// </remarks>
    public sealed class SpellingCorrector
    {
        private const string Letters = "αβγδεζηθικλμνξοπρσςτυφχψω";
        private const int MaxLength = 32;
        private const int MinTypoLength = 4;

        /// <summary>A word must be this many times likelier than the next one that fits.</summary>
        private const double Lead = 10;
        /// <summary>For a missing letter, where many words fit (it is wrong more often than the other mistakes).</summary>
        private const double MissingLetterLead = 40;
        /// <summary>The least likely word a mistake is corrected to: its frequency count times how likely the mistake is.</summary>
        private const double MinScore = 20;
        /// <summary>For a very common word spelled as it sounds (εισε, for είσαι): the most usual mistake.</summary>
        private const double SameSoundLead = 5;
        /// <summary>
        /// Without its accent, a word may also be a rare one (κανις: κανίς). A word that sounds the same is meant instead
        /// if it is this many times as common (κάνεις).
        /// </summary>
        private const double RareLead = 1000;
        private const int VeryCommon = 100_000;
        private const int SlangCount = 300;

        // How likely each mistake is, next to the others.
        private const double SameSound = 1, Swapped = 1, DoubledOrSlipped = 0.5, NextKey = 0.5, MissingLetter = 0.4, ExtraLetter = 0.1, OtherKey = 0.01, MovedAccent = 0.05;

        private uint[] _known = [];      // every dictionary word
        private uint[] _knownBare = [];  // the same without accents
        private uint[] _spoken = [];     // words in use that aren't in it, some of them misspelled (νοιάζουν, συνέβει)
        private uint[] _english = [];    // English words as the Greek keyboard types them (ηελλο): not Greek mistakes

        // The common words, by their spelling without accents.
        private readonly CompactWordMap _common = new CompactWordMap(); // → index into the lists below
        private readonly List<string?> _spelling = new List<string?>();  // null if two spellings are about as common (πότε, ποτέ)
        private readonly List<int> _accent = new List<int>();            // which letter has the accent, or -1
        private readonly List<int> _count = new List<int>();
        private readonly List<string> _bare = new List<string>();
        private readonly CompactWordMap _firstOfSound = new CompactWordMap();
        private readonly List<int> _nextOfSound = new List<int>();

        private SpellingCorrector() { }

        public static SpellingCorrector LoadEmbedded()
        {
            using TextReader dictionary = Open("el.txt"), frequencies = Open("el_freq.txt"), spoken = Open("el_spoken.txt"), english = Open("en.txt");
            return Load(dictionary, frequencies, spoken, english);
        }

        /// <param name="dictionary">One word per line.</param>
        /// <param name="frequencies">"word count" per line, most common first.</param>
        /// <param name="spoken">Words people use that the dictionary lacks, one per line.</param>
        /// <param name="english">One word per line.</param>
        public static SpellingCorrector Load(TextReader dictionary, TextReader frequencies, TextReader spoken, TextReader english)
        {
            SpellingCorrector corrector = new SpellingCorrector();
            List<uint> known = new List<uint>(900_000), bare = new List<uint>(900_000);
            Span<char> buffer = stackalloc char[MaxLength];

            void Know(ReadOnlySpan<char> word)
            {
                Span<char> letters = stackalloc char[MaxLength];
                if (word.IsEmpty || word.Length > MaxLength) return;
                Lower(word, letters);
                known.Add(Hash(letters[..word.Length]));
                for (int i = 0; i < word.Length; i++) letters[i] = Bare(letters[i]);
                bare.Add(Hash(letters[..word.Length]));
            }

            while (dictionary.ReadLine() is string line)
            {
                int slash = line.IndexOf('/');
                Know((slash >= 0 ? line.AsSpan(0, slash) : line).Trim());
            }

            Dictionary<string, (string Word, int Count, int Next)> best = new Dictionary<string, (string, int, int)>();
            void Common(string word, int count)
            {
                word = word.ToLowerInvariant();
                Know(word);
                string plain = Bare(word);
                if (!best.TryGetValue(plain, out (string Word, int Count, int Next) entry)) best[plain] = (word, count, 0);
                else if (entry.Word != word) best[plain] = count > entry.Count ? (word, count, entry.Count) : entry with { Next = Math.Max(entry.Next, count) };
            }
            while (frequencies.ReadLine() is string line)
            {
                int space = line.IndexOf(' ');
                if (space > 0 && int.TryParse(line.AsSpan(space + 1), out int count)) Common(line[..space], count);
            }
            foreach (string word in WordLists.SlangGreek) Common(word, SlangCount);
            foreach (string word in WordLists.CoreGreekWords) Common(word, SlangCount);
            foreach (string word in LayoutLexicon.Abbreviations) Know(word);

            foreach ((string plain, (string word, int count, int next)) in best)
            {
                int index = corrector._bare.Count;
                corrector._common.Set(plain, index);
                corrector._bare.Add(plain);
                corrector._spelling.Add(count >= next * Lead ? word : null);
                corrector._accent.Add(IndexOfAcute(corrector._spelling[index]));
                corrector._count.Add(count);
                ReadOnlySpan<char> sound = buffer[..Sound(plain, buffer)];
                corrector._nextOfSound.Add(corrector._firstOfSound.GetValueOrDefault(sound, -1));
                corrector._firstOfSound.Set(sound, index);
            }
            corrector._common.TrimExcess();
            corrector._firstOfSound.TrimExcess();

            List<uint> latin = new List<uint>(50_000);
            IEnumerable<string> extra = WordLists.ExtraEnglish.Concat(WordLists.EverydayEnglish);
            for (string? line = english.ReadLine(); line != null; line = english.ReadLine()) AddEnglish(line);
            foreach (string word in extra) AddEnglish(word);
            void AddEnglish(string word)
            {
                word = word.Trim().TrimStart('\uFEFF').ToLowerInvariant();
                // Greeklish in the English list ("einai") is a Greek word without its accent.
                if (word.Length is >= MinTypoLength and <= MaxLength && word.All(char.IsAsciiLetter) && !WordLists.FalseEnglish.Contains(word))
                    latin.Add(Hash(LayoutLexicon.OnGreekKeys(word)));
            }

            List<uint> used = new List<uint>(10_000);
            while (spoken.ReadLine() is string word) used.Add(Hash(word));

            corrector._known = Sorted(known);
            corrector._spoken = Sorted(used);
            corrector._knownBare = Sorted(bare);
            corrector._english = Sorted(latin);
            return corrector;
        }

        /// <summary>The word corrected, with its capitals, or null to leave it as it is.</summary>
        /// <param name="accentsOnly">Only put accents in their place; the letters stay as typed.</param>
        public string? Correct(string typed, bool accentsOnly = false)
        {
            if (typed.Length is < 2 or > MaxLength || !typed.All(IsGreekLetter)) return null;
            if (typed.Skip(1).Any(char.IsUpper)) return null; // ΚΑΛΗΜΕΡΑ, ΦΠΑ, iPhone-like names
            Span<char> word = stackalloc char[MaxLength], bare = stackalloc char[MaxLength];
            Lower(typed, word);
            word = word[..typed.Length];
            if (Has(_known, word)) return AccentForgotten(word) is string accentedWord ? Cased(typed, accentedWord) : null;
            if (word.Length >= 3 && word[^1] == 'σ')
            {
                // "καλοσ", with the S key as in Greeklish: no Greek word ends in σ.
                word[^1] = 'ς';
                if (Has(_known, word)) return Cased(typed, word.ToString());
            }
            int accents = 0;
            for (int i = 0; i < word.Length; i++)
            {
                bare[i] = Bare(word[i]);
                if (HasAcute(word[i])) accents++;
            }
            bare = bare[..word.Length];
            if (accents > 1 && IsWithSecondAccent(word)) return null;
            if (Stretched(bare)) return null;

            bool spoken = Has(_spoken, word), capital = char.IsUpper(typed[0]);
            if (spoken && capital) return null; // a name at the start of a sentence

            // The same letters with the accent in its place. An accent typed on quite another letter may well be right, and
            // a letter wrong instead ("φοβρές" is φοβερές, "κόφτο" isn't κοφτό): then the other mistakes are looked at too.
            int accent = IndexOfAcute(word);
            bool Near(string spelling) => accent < 0 || IndexOfAcute(spelling) is var at && (at < 0 || Math.Abs(at - accent) <= 1);
            bool common = _common.TryGetValue(bare, out int same);
            if (accent < 0 && !accentsOnly && typed.Length >= MinTypoLength && Has(_knownBare, bare)
                && MeantBySound(bare, common ? _count[same] : 1) is string meant) return Cased(typed, meant);
            if (common)
            {
                if (_spelling[same] is not string spelled) return null;
                if (Near(spelled)) return Cased(typed, spelled);
            }
            else if (Has(_knownBare, bare))
            {
                if (OnlyAccented(bare) is not string accented) return null;
                if (Near(accented)) return Cased(typed, accented);
            }

            if (accentsOnly || typed.Length < MinTypoLength || Has(_english, bare)) return null;
            return Closest(bare, accent, sameSoundOnly: spoken) is string closest ? Cased(typed, closest) : null;
        }

        /// <summary>Whether the dictionary has the word, just as typed.</summary>
        public bool Knows(string word)
        {
            if (word.Length is 0 or > MaxLength) return false;
            Span<char> lower = stackalloc char[MaxLength];
            Lower(word, lower);
            return Has(_known, lower[..word.Length]);
        }

        /// <summary>
        /// The dictionary has a few words without an accent that are mostly parts of others (κυρα-, μικρο-). The same word
        /// with an accent, if that is the usual one: κυρά, μικρό, κάνε. (Not μια, που, δυο.)
        /// </summary>
        private string? AccentForgotten(ReadOnlySpan<char> word) =>
            IndexOfAcute(word) < 0 && _common.TryGetValue(word, out int index) && _accent[index] >= 0 ? _spelling[index] : null;

        /// <summary>The word that sounds the same as this rare one, if it is far more common.</summary>
        private string? MeantBySound(ReadOnlySpan<char> bare, int count)
        {
            Span<char> sound = stackalloc char[MaxLength];
            int length = Sound(bare, sound), best = -1, next = 0;
            for (int i = _firstOfSound.GetValueOrDefault(sound[..length], -1); i >= 0; i = _nextOfSound[i])
            {
                if (bare.SequenceEqual(_bare[i])) continue;
                if (best < 0 || _count[i] > _count[best]) (best, next) = (i, best < 0 ? 0 : _count[best]);
                else next = Math.Max(next, _count[i]);
            }
            return best >= 0 && _count[best] >= count * RareLead && _count[best] >= next * Lead ? _spelling[best] : null;
        }

        /// <summary>The one common word that is a single mistake away, or null if there is none or it isn't clear which.</summary>
        private string? Closest(ReadOnlySpan<char> bare, int accent, bool sameSoundOnly)
        {
            int length = bare.Length;
            Search search = new Search(this, length, accent);
            Span<char> other = stackalloc char[MaxLength + 1];
            int soundLength = Sound(bare, other);
            for (int i = _firstOfSound.GetValueOrDefault(other[..soundLength], -1); i >= 0; i = _nextOfSound[i]) search.Add(i, SameSound);

            // An extra letter, two letters swapped, another letter.
            for (int i = 0; i < length; i++)
            {
                bool slipped = (i > 0 && (bare[i] == bare[i - 1] || AreNeighbours(bare[i], bare[i - 1])))
                    || (i + 1 < length && (bare[i] == bare[i + 1] || AreNeighbours(bare[i], bare[i + 1])));
                bare[..i].CopyTo(other);
                bare[(i + 1)..].CopyTo(other[i..]);
                search.Look(other[..(length - 1)], slipped ? DoubledOrSlipped : ExtraLetter);

                bare.CopyTo(other);
                if (i + 1 < length && bare[i] != bare[i + 1])
                {
                    (other[i], other[i + 1]) = (other[i + 1], other[i]);
                    // The two forms of sigma go with their place in the word.
                    if (other[i] == 'ς') other[i] = 'σ';
                    if (i + 2 == length && other[i + 1] == 'σ') other[i + 1] = 'ς';
                    search.Look(other[..length], Swapped);
                    bare.CopyTo(other);
                }
                foreach (char letter in Letters)
                {
                    if (letter == bare[i]) continue;
                    other[i] = letter;
                    search.Look(other[..length], AreNeighbours(letter, bare[i]) ? NextKey : OtherKey);
                }
            }
            // A missing letter.
            if (length < MaxLength)
                for (int i = 0; i <= length; i++)
                {
                    bare[..i].CopyTo(other);
                    bare[i..].CopyTo(other[(i + 1)..]);
                    foreach (char letter in Letters)
                    {
                        other[i] = letter;
                        search.Look(other[..(length + 1)], MissingLetter);
                    }
                }

            // The same letters, with the accent on quite another one.
            if (_common.TryGetValue(bare, out int same)) search.Add(same, SameSound);

            if (search.Best < 0 || search.Score < MinScore || (sameSoundOnly && search.How != SameSound)) return null;
            double lead = search.How == MissingLetter && _bare[search.Best].Length > length ? MissingLetterLead
                : _count[search.Best] >= VeryCommon && SoundsLike(search.Best, bare) ? SameSoundLead : Lead;
            return search.Score >= search.Second * lead ? _spelling[search.Best] : null;
        }

        private bool SoundsLike(int index, ReadOnlySpan<char> bare)
        {
            Span<char> one = stackalloc char[MaxLength], other = stackalloc char[MaxLength];
            return one[..Sound(bare, one)].SequenceEqual(other[..Sound(_bare[index], other)]);
        }

        /// <summary>The two likeliest words so far.</summary>
        private struct Search(SpellingCorrector words, int length, int accent)
        {
            public int Best = -1;
            public double Score, Second, How;

            public void Look(ReadOnlySpan<char> word, double how)
            {
                if (words._common.TryGetValue(word, out int index)) Add(index, how);
            }

            public void Add(int index, double how)
            {
                double score = how * words._count[index];
                // An accent the user typed is mostly in the right place, counting from either end of the word.
                int at = words._accent[index];
                if (accent >= 0 && at >= 0 && Math.Abs(at - accent) > 1
                    && Math.Abs(words._bare[index].Length - at - (length - accent)) > 1) score *= MovedAccent;
                if (index == Best)
                {
                    if (score > Score) (Score, How) = (score, how);
                }
                else if (score > Score) (Best, Second, Score, How) = (index, Score, score, how);
                else if (score > Second) Second = score;
            }
        }

        /// <summary>A rarer word without its accent: the accent goes where the dictionary has it, if there is only one such word.</summary>
        private string? OnlyAccented(ReadOnlySpan<char> bare)
        {
            Span<char> word = stackalloc char[bare.Length];
            string? found = null;
            for (int i = 0; i < bare.Length; i++)
            {
                int vowel = "αεηιουω".IndexOf(bare[i]);
                if (vowel < 0) continue;
                bare.CopyTo(word);
                word[i] = "άέήίόύώ"[vowel];
                if (!Has(_known, word)) continue;
                if (found != null) return null;
                found = word.ToString();
            }
            return found;
        }

        /// <summary>το κτίριό μας, η διεύθυνσή σου: right with the second accent, if it is on the last syllable.</summary>
        private bool IsWithSecondAccent(ReadOnlySpan<char> word)
        {
            Span<char> without = stackalloc char[word.Length];
            word.CopyTo(without);
            int last = word.Length - 1;
            while (!HasAcute(word[last])) last--;
            without[last] = Bare(word[last]);
            return Has(_known, without);
        }

        /// <summary>ναιιιι, χαχαχα: written that way on purpose.</summary>
        private static bool Stretched(ReadOnlySpan<char> bare)
        {
            for (int i = 2; i < bare.Length; i++)
                if (bare[i] == bare[i - 1] && bare[i] == bare[i - 2]) return true;
            foreach (char vowel in "αειο")
                if (bare.Length >= 3 && bare.Contains('χ') && bare.IndexOfAnyExcept('χ', vowel) < 0) return true;
            return false;
        }

        // ---- Letters ----

        private static bool IsGreekLetter(char c) => c is >= '\u0370' and <= '\u03FF' && char.IsLetter(c);

        private static bool HasAcute(char c) => c is 'ά' or 'έ' or 'ή' or 'ί' or 'ό' or 'ύ' or 'ώ' or 'ΐ' or 'ΰ';

        private static int IndexOfAcute(ReadOnlySpan<char> word)
        {
            for (int i = 0; i < word.Length; i++)
                if (HasAcute(word[i])) return i;
            return -1;
        }

        private static char Bare(char c) => c switch
        {
            'ά' => 'α', 'έ' => 'ε', 'ή' => 'η', 'ί' or 'ϊ' or 'ΐ' => 'ι', 'ό' => 'ο', 'ύ' or 'ϋ' or 'ΰ' => 'υ', 'ώ' => 'ω', _ => c,
        };

        private static string Bare(string word) => string.Create(word.Length, word, (letters, from) =>
        {
            for (int i = 0; i < letters.Length; i++) letters[i] = Bare(from[i]);
        });

        private static void Lower(ReadOnlySpan<char> word, Span<char> lower) => word.ToLowerInvariant(lower);

        private static string Cased(string typed, string word) =>
            char.IsUpper(typed[0]) ? char.ToUpperInvariant(word[0]) + word[1..] : word;

        /// <summary>
        /// Words that sound the same get the same letters: η, υ, ει, οι → ι, ω → ο, αι → ε, and double letters become one.
        /// Returns the length; <paramref name="sound"/> may be longer.
        /// </summary>
        private static int Sound(ReadOnlySpan<char> bare, Span<char> sound)
        {
            int length = 0;
            for (int i = 0; i < bare.Length && length < sound.Length; i++)
            {
                char c = bare[i], next = i + 1 < bare.Length ? bare[i + 1] : '\0';
                if ((c is 'ε' or 'ο') && next == 'ι') { c = 'ι'; i++; }
                else if (c == 'α' && next == 'ι') { c = 'ε'; i++; }
                else if (c is 'η' or 'υ') c = 'ι';
                else if (c == 'ω') c = 'ο';
                if (length == 0 || sound[length - 1] != c) sound[length++] = c;
            }
            return length;
        }

        private static readonly string[] Rows = ["ςερτυθιοπ", "ασδφγηξκλ", "ζχψωβνμ"];
        private static readonly bool[] Neighbours = BuildNeighbours();

        private static bool AreNeighbours(char a, char b) =>
            a is >= 'α' and <= 'ω' && b is >= 'α' and <= 'ω' && Neighbours[(a - 'α') * 32 + (b - 'α')];

        private static bool[] BuildNeighbours()
        {
            bool[] near = new bool[32 * 32];
            for (int r = 0; r < Rows.Length; r++)
                for (int i = 0; i < Rows[r].Length; i++)
                    for (int s = 0; s < Rows.Length; s++)
                        for (int k = 0; k < Rows[s].Length; k++)
                            if ((r != s || i != k) && Math.Abs(r - s) <= 1 && Math.Abs(i + r * 0.4 - k - s * 0.4) <= 1.3)
                                near[(Rows[r][i] - 'α') * 32 + (Rows[s][k] - 'α')] = true;
            return near;
        }

        // ---- The hashed word lists ----

        private static uint Hash(ReadOnlySpan<char> word)
        {
            ulong hash = 14695981039346656037;
            foreach (char c in word) hash = (hash ^ c) * 1099511628211;
            return (uint)(hash ^ (hash >> 32));
        }

        private static bool Has(uint[] words, ReadOnlySpan<char> word) => Array.BinarySearch(words, Hash(word)) >= 0;

        private static uint[] Sorted(List<uint> hashes)
        {
            hashes.Sort();
            int count = 0;
            for (int i = 0; i < hashes.Count; i++)
                if (i == 0 || hashes[i] != hashes[i - 1]) hashes[count++] = hashes[i];
            return hashes.GetRange(0, count).ToArray();
        }

        private static TextReader Open(string name)
        {
            Stream stream = typeof(SpellingCorrector).Assembly.GetManifestResourceStream("GreekFlow.Core." + name)
                ?? throw new InvalidOperationException($"Embedded dictionary '{name}' is missing.");
            return new StreamReader(stream, Encoding.UTF8);
        }
    }
}
