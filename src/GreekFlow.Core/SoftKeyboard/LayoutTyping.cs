using System.Text;
using GreekFlow.Core.Layouts;

// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.SoftKeyboard
{
    /// <summary>
    /// The wrong-keyboard fix, from characters instead of keys: each character is turned back into the key that types it,
    /// and its alphabet tells which keyboard it came from.
    /// </summary>
    public sealed class LayoutTyping : ITypingEngine
    {
        // Characters an on-screen keyboard types as themselves, where a computer's Greek keyboard has an accent key or
        // a letter key, or nothing. Each gets a key of its own that types it on the Greek keyboard only.
        private const string Literals = ";:΄¨·«»…–—“”„‘’€£°•";
        private const char FirstLiteralKey = '\uE000';
        private const char UnknownKey = '\uE0FF', UnknownText = '\uFFFC';

        private static readonly Dictionary<char, (KeyboardLanguage? Language, PhysicalKey[] Keys)> KeysOf = BuildKeys();

        /// <summary>The Greek keyboard to give the <see cref="LayoutFixer"/>: the standard one, and the characters above.</summary>
        public static GreekKeyboard Keyboard { get; } = BuildKeyboard();

        private readonly LayoutFixer _fixer;
        private readonly AccentRestorer? _accents;
        private KeyboardLanguage _language = KeyboardLanguage.English;

        public LayoutTyping(LayoutFixer fixer, AccentRestorer? accents)
        {
            _fixer = fixer;
            _accents = accents;
        }

        public bool IsInWord => _fixer.IsInWord;

        public bool KnowsWord => _fixer.IsWordOfOtherLanguage;

        /// <summary>
        /// The language the keyboard should go to after the last fix, for a keyboard of our own (the fixer's
        /// <see cref="LayoutFixer.SwitchKeyboard"/>). Whoever acts on it sets it back to null.
        /// </summary>
        public KeyboardLanguage? SwitchTo { get; set; }

        public bool SemicolonIsAccent => _language == KeyboardLanguage.English;

        public void Reset() => _fixer.Reset();

        public Fix? Type(char c, bool accent = false)
        {
            LayoutAction action;
            if (c == ' ') action = Press(LayoutKeyType.Space);
            else if (c == '\n') action = Press(LayoutKeyType.Enter);
            else if (accent) action = Press(LayoutKeyType.Key, new PhysicalKey(';', false));
            else if (KeysOf.TryGetValue(c, out (KeyboardLanguage? Language, PhysicalKey[] Keys) typed))
            {
                _language = typed.Language ?? _language;
                action = LayoutAction.PassThrough;
                foreach (PhysicalKey key in typed.Keys) action = Press(LayoutKeyType.Key, key);
            }
            else
            {
                // The Greek keyboard is the one that knows these keys, so the fixer reads them from it.
                int literal = Literals.IndexOf(c);
                PhysicalKey key = new PhysicalKey(literal >= 0 ? (char)(FirstLiteralKey + literal) : UnknownKey, false);
                action = _fixer.Process(new LayoutKeyPress(LayoutKeyType.Key, KeyboardLanguage.Greek, key));
                if (literal < 0) _fixer.Reset(); // an emoji, another alphabet…
            }

            if (!action.Swallow) return null;
            SwitchTo = action.SwitchTo ?? SwitchTo;
            string text = _accents?.Restore(action.Text) ?? action.Text;
            string insert = text.Replace(UnknownText, c) + (action.ReplayKey ? c : "") + (action.PressEnter ? "\n" : "");
            return new Fix(action.Backspaces + 1, insert);
        }

        public Fix? Backspace()
        {
            LayoutAction action = _fixer.Process(new LayoutKeyPress(LayoutKeyType.Backspace, _language));
            SwitchTo = action.SwitchTo ?? SwitchTo;
            return action.Swallow ? new Fix(action.Backspaces - 1, action.Text) : null;
        }

        /// <summary>
        /// The text as the same keys type it on the other keyboard, without judging it (what double Shift does on a
        /// computer, for text the user selected): "καλιμερα" ⇄ "kalimera" by position, "ηελλο" → "hello".
        /// </summary>
        public static string Swap(string text, AccentRestorer? accents)
        {
            bool toEnglish = text.Count(AccentRestorer.IsGreekLetter) >= text.Count(char.IsAsciiLetter);
            StringBuilder result = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (toEnglish)
                {
                    if (AccentRestorer.IsGreekLetter(c) && KeysOf.TryGetValue(c, out (KeyboardLanguage?, PhysicalKey[] Keys) greek))
                        result.Append(EnglishKeyboard.Char(greek.Keys[^1]));
                    else result.Append(c);
                    continue;
                }
                bool accent = c == ';' && i + 1 < text.Length && char.IsAsciiLetter(text[i + 1]);
                char letter = accent ? text[i + 1] : c;
                if (char.IsAsciiLetter(letter))
                {
                    PhysicalKey key = KeysOf[letter].Keys[0];
                    bool ends = i + (accent ? 2 : 1) >= text.Length || !char.IsAsciiLetterOrDigit(text[i + (accent ? 2 : 1)]);
                    string? typed = accent ? Keyboard.Type(new[] { new PhysicalKey(';', false), key }) : Keyboard.Type(new[] { key });
                    if (typed == "σ" && ends && i > 0 && char.IsLetter(text[i - 1])) typed = "ς";
                    result.Append(typed ?? text.Substring(i, accent ? 2 : 1));
                    if (accent) i++;
                }
                else result.Append(c);
            }
            return toEnglish ? result.ToString() : accents?.Restore(result.ToString()) ?? result.ToString();
        }

        private LayoutAction Press(LayoutKeyType type, PhysicalKey key = default) =>
            _fixer.Process(new LayoutKeyPress(type, _language, key));

        private static GreekKeyboard BuildKeyboard()
        {
            List<(PhysicalKey, string, bool)> keys = new List<(PhysicalKey, string, bool)>();
            foreach (PhysicalKey key in AllKeys())
            {
                if (GreekKeyboard.Standard.IsDeadKey(key)) keys.Add((key, GreekKeyboard.Standard.AccentAlone(key).ToString(), true));
                else if (GreekKeyboard.Standard.Type(new[] { key }) is string text) keys.Add((key, text, false));
            }
            for (int i = 0; i < Literals.Length; i++) keys.Add((new PhysicalKey((char)(FirstLiteralKey + i), false), Literals[i].ToString(), false));
            keys.Add((new PhysicalKey(UnknownKey, false), UnknownText.ToString(), false));
            return new GreekKeyboard(keys);
        }

        private static IEnumerable<PhysicalKey> AllKeys() =>
            "abcdefghijklmnopqrstuvwxyz0123456789`-=[]\\;',./".SelectMany(code => new[] { new PhysicalKey(code, false), new PhysicalKey(code, true) });

        private static Dictionary<char, (KeyboardLanguage?, PhysicalKey[])> BuildKeys()
        {
            Dictionary<char, (KeyboardLanguage?, PhysicalKey[])> map = new Dictionary<char, (KeyboardLanguage?, PhysicalKey[])>();
            foreach (PhysicalKey key in AllKeys())
            {
                if (EnglishKeyboard.Char(key) is char english && !Literals.Contains(english))
                    map[english] = (key.IsLetter ? KeyboardLanguage.English : null, new[] { key });
                if (!GreekKeyboard.Standard.IsDeadKey(key) && GreekKeyboard.Standard.Type(new[] { key }) is { Length: 1 } greek
                    && char.IsLetter(greek[0])) map[greek[0]] = (KeyboardLanguage.Greek, new[] { key });
            }

            // Accented letters: the accent key, then the letter.
            PhysicalKey acute = new PhysicalKey(';', false), diaeresis = new PhysicalKey(';', true), both = new PhysicalKey('w', true);
            foreach (char c in "άέήίόύώΆΈΉΊΌΎΏϊϋΪΫΐΰ")
            {
                string parts = c.ToString().Normalize(NormalizationForm.FormD);
                PhysicalKey accent = parts.Length == 3 ? both : parts[1] == '\u0308' ? diaeresis : acute;
                map[c] = (KeyboardLanguage.Greek, new[] { accent, map[parts[0]].Item2[0] });
            }
            return map;
        }
    }
}
