using System.Text;
using GreekFlow.Core.Layouts;

// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.SoftKeyboard
{
    /// <summary>
    /// Greeklish and the wrong-keyboard fix at the same time. Both follow the text, and each word gets one of them.
    /// </summary>
    /// <remarks>
    /// A word in Greek letters can only be the wrong keyboard ("ηελλο"). One in Latin letters goes to the engine that finds
    /// a real word in it: "euxaristw" is Greeklish, "kaneiw" the wrong keyboard, and in "kalhmera" they agree. When each
    /// finds a different word ("paw": πάω or πας), the words before it tell which way this user types; until then the more
    /// common word wins, with an advantage for Greeklish. What Greeklish takes for English stays, unless it is clearly Greek.
    /// </remarks>
    public sealed class BothTyping : ITypingEngine
    {
        private const int MaxText = 200;
        private const int WordsToFollow = 6;

        /// <summary>How much likelier (in ln of the word count) a word has to be to win over the other engine's.</summary>
        internal double GreeklishAdvantage { get; init; } = 2;
        internal double HabitAdvantage { get; init; } = 3;
        private const double ClearLead = 4;
        private const int MaxHabit = 3;

        private readonly GreeklishTyping _greeklish;
        private readonly GreeklishConverter _converter;
        private readonly LayoutTyping _layout;

        private readonly StringBuilder _text = new StringBuilder(); // as it is on screen, as far as it was followed
        private readonly StringBuilder _word = new StringBuilder(); // the word being typed, with its accent keys
        private (ITypingEngine By, string Word)? _undone;           // a fix just undone, and the word it put back
        private int _habit;                                         // above 0: words only Greeklish could read; below: only the keyboard fix

        public BothTyping(GreeklishTyping greeklish, GreeklishConverter converter, LayoutTyping layout)
        {
            _greeklish = greeklish;
            _converter = converter;
            _layout = layout;
        }

        public bool IsInWord => _word.Length > 0;

        public bool KnowsWord => IsInWord && (_layout.KnowsWord || (!HasAccentKey && _greeklish.KnowsWord));

        // "ti kaneis;" from someone who types Greeklish: a question mark, no need to wait for what follows it.
        public bool SemicolonIsAccent => _layout.SemicolonIsAccent && !(_habit > 0 && _greeklish.KnowsWord);

        private bool HasAccentKey => _word.ToString().Contains(';');

        public void Reset()
        {
            _greeklish.Reset();
            _layout.Reset();
            _text.Clear();
            _word.Clear();
            _undone = null;
        }

        public void GoOnAfter(ReadOnlySpan<char> text)
        {
            if (!IsInWord) _greeklish.GoOnAfter(text);
        }

        public Fix? Type(char c, bool accent = false)
        {
            if (accent || char.IsLetterOrDigit(c))
            {
                _undone = null;
                _word.Append(c);
                _greeklish.Type(accent ? 'a' : c); // a word with an accent key is not read as Greeklish: see Split
                _layout.Type(c, accent);
                Show(c, null);
                return null;
            }

            string word = _word.ToString();
            _word.Clear();
            Fix? fix = word.Length == 0 ? Boundary(c) : EndWord(word, c);
            Show(c, fix);
            return fix;
        }

        private Fix? Boundary(char c)
        {
            _undone = null;
            _greeklish.Type(c);
            if (_layout.Type(c) == null) return null;
            Follow(_layout, _text.ToString() + c); // nothing to fix without a word
            return null;
        }

        private Fix? EndWord(string word, char c)
        {
            if (_undone is var (by, undone) && undone == word)
            {
                // Put back and finished as it was: the engine that had changed it remembers it, and it stays.
                _undone = null;
                by.Type(c);
                Follow(by == _layout ? _greeklish : _layout, _text.ToString() + c);
                return null;
            }
            _undone = null;

            bool layoutKnows = _layout.KnowsWord;
            Fix? layout = _layout.Type(c);
            if (word.Contains(';'))
            {
                if (layout is not Fix accented || IsTwoWords(word, LastWordOf(accented, c))) return Split(word, c);
                _greeklish.Reset();
                Lean(-1);
                return layout;
            }

            Fix? greeklish = _greeklish.Type(c);
            if (!word.All(char.IsAsciiLetterOrDigit))
            {
                if (layout != null) _greeklish.Reset();
                return layout;
            }

            bool useLayout = layout != null && UseLayout(word, c, greeklish != null, layoutKnows, layout.Value);
            // The keyboard fix knows the word, but among English ones it leaves it: no reason to guess at it letter by letter.
            if (!useLayout && layout == null && layoutKnows && greeklish != null && _converter.Convert(word) is { Source: ConversionSource.Transliteration })
            {
                _greeklish.Reset();
                return null;
            }
            if (useLayout)
            {
                _greeklish.Reset();
                return layout;
            }
            if (layout != null || greeklish != null)
            {
                string text = _text.ToString() + c;
                if (greeklish is var (erase, insert)) text = erase <= text.Length ? text[..^erase] + insert : insert;
                Follow(_layout, text);
                if (layout == null && !layoutKnows && _converter.Convert(word) is { Source: ConversionSource.Rule or ConversionSource.Dictionary }) Lean(1);
            }
            return greeklish;
        }

        /// <summary>Whether a Latin word is better read as typed on the wrong keyboard. Learns from the clear cases.</summary>
        private bool UseLayout(string word, char c, bool greeklishFixes, bool layoutKnows, Fix layout)
        {
            if (!greeklishFixes) return layoutKnows && _habit <= 0; // English to Greeklish
            if (_converter.Convert(word) is not Conversion conversion) return false; // s' → σ'
            string other = LastWordOf(layout, c);
            string plain = Plain(other);
            if (Plain(conversion.Text) == plain)
            {
                // "ton" by the keys is τον, whatever the words around it say.
                if (_habit < 0 && WordContext.Covers(word)) return true;
                // They agree, but some letters are typed one way only: "kaneiw" by the keys, "kaneis" in Greeklish.
                if (word.Length == plain.Length) Lean(word.EndsWith('s') ? 1 : word.Where((typed, i) => IsKeyOnly(typed, plain[i])).Any() ? -1 : 0);
                return false;
            }
            if (conversion.Source == ConversionSource.Transliteration)
            {
                if (layoutKnows) Lean(-1);
                return true;
            }
            if (conversion.Source == ConversionSource.Rule && _habit >= 0) return false;
            double lead = _converter.Likelihood(other) - _converter.Likelihood(conversion.Text, word);
            bool useLayout = lead > GreeklishAdvantage + HabitAdvantage * _habit;
            if (Math.Abs(lead) > ClearLead) Lean(lead > 0 ? -1 : 1);
            return useLayout;
        }

        private static bool IsKeyOnly(char typed, char greek) => (char.ToLowerInvariant(typed), greek) is ('w', 'σ') or ('v', 'ω') or ('u', 'θ') or ('c', 'ψ');

        private static string LastWordOf(Fix fix, char boundary)
        {
            string text = fix.Insert.TrimEnd(boundary);
            return text[(text.LastIndexOf(' ') + 1)..];
        }

        private static string Plain(string word) => LayoutLexicon.WithoutAccents(word.ToLowerInvariant()).Replace('ς', 'σ');

        private void Lean(int way) => _habit = Math.Clamp(_habit + way, -MaxHabit, MaxHabit);

        /// <summary>
        /// "kaneis;esy" is two words of Greeklish. The keyboard fix takes anything with an accent in it for Greek, even κανεισέσυ.
        /// </summary>
        private bool IsTwoWords(string word, string asOne) =>
            _converter.Likelihood(asOne) == 0 && !IsGreeklish(word.Replace(";", "")) && word.Split(';').All(IsGreeklish);

        private bool IsGreeklish(string word) => _converter.Convert(word) is { Source: not ConversionSource.Transliteration };

        /// <summary>"kaneis;kala": the ; was no accent after all, so these are words of their own.</summary>
        private Fix? Split(string word, char c)
        {
            _greeklish.Reset();
            if (_converter.KeptWords.Contains(word)) return null;
            string typed = word + c, text = "";
            foreach (char typedChar in typed)
            {
                Fix? fix = _greeklish.Type(typedChar);
                text += typedChar;
                if (fix is var (erase, insert)) text = text[..^erase] + insert;
            }
            if (text == typed) return null;
            Follow(_layout, _text.ToString()[..^word.Length] + text);
            return new Fix(typed.Length, text);
        }

        public Fix? Backspace()
        {
            bool inWord = _word.Length > 0;
            _undone = null;
            if (_text.Length > 0) _text.Length--;
            Fix? greeklish = _greeklish.Backspace(), layout = _layout.Backspace();
            if (inWord)
            {
                char gone = _word[^1];
                _word.Length--;
                if (!char.IsAsciiLetterOrDigit(gone)) Follow(_greeklish, _word.ToString());
                if (_word.Length == 0 && _layout.IsInWord) Follow(_layout, _text.ToString());
                return null;
            }

            if ((greeklish ?? layout) is var (erase, insert))
            {
                if (erase < 0 || erase > _text.Length) _text.Clear();
                else _text.Length -= erase;
                _text.Append(insert);
                _word.Append(LastWord());
                Follow(greeklish != null ? _layout : _greeklish, _text.ToString());
                _undone = (greeklish != null ? _greeklish : _layout, _word.ToString());
                return new Fix(erase, insert);
            }

            // Back into the word before: the keyboard fix goes on with it, so Greeklish does too.
            if (_layout.IsInWord)
            {
                _word.Append(LastWord());
                if (_word.Length == 0) _layout.Reset();
                else Follow(_greeklish, _word.ToString());
            }
            return null;
        }

        /// <summary>The word at the end of the text, with accent keys inside it.</summary>
        private string LastWord()
        {
            int start = _text.Length;
            while (start > 0 && (char.IsLetterOrDigit(_text[start - 1])
                || (_text[start - 1] == ';' && start < _text.Length && char.IsAsciiLetter(_text[start])))) start--;
            return _text.ToString(start, _text.Length - start);
        }

        /// <summary>Starts an engine over on the last words of the text, as they are on screen now.</summary>
        private static void Follow(ITypingEngine engine, string text)
        {
            engine.Reset();
            int start = text.Length, words = 0;
            while (start > 0 && text[start - 1] != '\n' && (text[start - 1] != ' ' || ++words <= WordsToFollow)) start--;
            for (int i = start; i < text.Length; i++)
            {
                bool accent = text[i] == ';' && engine.SemicolonIsAccent && i + 1 < text.Length && char.IsAsciiLetter(text[i + 1]);
                if (engine.Type(text[i], accent) != null) engine.Reset(); // it would change it, but that was settled
            }
        }

        private void Show(char c, Fix? fix)
        {
            _text.Append(c);
            if (fix is var (erase, insert))
            {
                _text.Length -= Math.Min(erase, _text.Length);
                _text.Append(insert);
            }
            if (_text.Length > MaxText * 2) _text.Remove(0, _text.Length - MaxText);
        }
    }
}
