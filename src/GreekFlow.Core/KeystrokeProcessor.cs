using System.Text;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core
{
    public enum KeyType
    {
        /// <summary>A letter or digit that can be part of a word. Set <see cref="KeyPress.Char"/>.</summary>
        WordChar,
        Backspace,
        Space,
        Enter,
        /// <summary>Punctuation that ends a word. Set <see cref="KeyPress.Char"/>.</summary>
        Punctuation,
        /// <summary>
        /// Another key that ends a word: ) ( " ' - [ ] Tab and the like. GreekFlow doesn't type it itself;
        /// after converting the word it sends the same key again, so every keyboard layout keeps its own character.
        /// <see cref="KeyPress.Char"/> is that character if known ('\t' for Tab): @ \ _ mark an address.
        /// </summary>
        WordEnd,
        /// <summary>Shift, Caps Lock, or another key that changes nothing on its own.</summary>
        Modifier,
        /// <summary>Anything else: arrows, Tab, Delete, function keys…</summary>
        Other,
    }

    /// <summary>
    /// One key press, as the keyboard hook saw it.
    /// <paramref name="WithShortcutModifier"/> is true while Ctrl, Alt or Windows is held (Ctrl+V, Alt+Tab…).
    /// </summary>
    public readonly record struct KeyPress(KeyType Type, char Char = '\0', bool WithShortcutModifier = false);

    /// <summary>
    /// What the hook should do with a key press.
    /// If <see cref="Swallow"/> is false, the key goes through to the application unchanged.
    /// Otherwise the hook blocks it, sends <see cref="Backspaces"/> backspaces, types <see cref="Text"/>,
    /// and then presses Enter if <see cref="PressEnter"/> is set.
    /// </summary>
    /// <param name="ReplayKey">After the text, send the key that was pressed (for <see cref="KeyType.WordEnd"/>).</param>
    public readonly record struct KeyAction(bool Swallow, int Backspaces = 0, string Text = "", bool PressEnter = false, bool ReplayKey = false)
    {
        public static readonly KeyAction PassThrough = new KeyAction(false);
    }

    /// <summary>
    /// Tracks the word being typed and decides when to replace it. Contains no Windows code,
    /// so the keyboard behaviour is unit-tested; Program.cs only translates key codes and sends input.
    /// </summary>
    /// <remarks>
    /// Undo: after a word is converted, the first Backspace deletes the space or punctuation that
    /// ended it, as usual. A Backspace with the caret right after the converted word then puts back
    /// what was typed. If that restored word is finished again unchanged, it is left as typed and
    /// <see cref="WordKeptAsTyped"/> is raised, so GreekFlow can remember it.
    /// <para>
    /// Addresses (name@mail.com, site.gr, C:\Users) stay as typed up to the next space. When only a later key shows that
    /// it is an address, what was already converted in it is put back.
    /// </para>
    /// <para>
    /// Passwords: a lone word that ends with Tab in a box just entered may be a user name or a password, and stays as typed.
    /// While <see cref="MaybePasswordBox"/> is set, so does one that ends with Enter, and nothing changes before a Space.
    /// </para>
    /// <para>
    /// "tis" is τις or της, and only the word after it tells for sure: with a <see cref="Context"/>, it is chosen by the word
    /// before, and changed along with the next word if that says otherwise ("tis polis": τις, then της πόλης).
    /// </para>
    /// </remarks>
    public sealed class KeystrokeProcessor
    {
        private readonly Func<string, Conversion?> _convert;
        private readonly StringBuilder _word = new StringBuilder();

        /// <summary>
        /// Raised when the user undoes a conversion and then finishes the restored word unchanged,
        /// with the word as typed. GreekFlow uses it to learn words the user wants left alone.
        /// </summary>
        public event Action<string>? WordKeptAsTyped;

        // The last replacement, while Backspace can still undo it. Boundary is the space or
        // punctuation still after it ("" once a Backspace has deleted it).
        private (string Typed, string Output, string Boundary)? _undo;

        // The word was restored by an undo and not edited since: don't convert it again when it is finished.
        private bool _keepCurrentWord;

        // Everything since the last space, before the current word: as typed, and as it is on screen now.
        private readonly StringBuilder _typedPart = new StringBuilder(), _shownPart = new StringBuilder();
        private bool _partUnknown; // Backspace went back into it, or a key's character isn't known: it can't be put back
        private bool _partWaits;   // left as typed because it may be a password; converted if a Space follows
        private bool _inAddress;   // from here to the next space nothing is changed
        private bool _freshBox = true; // no Space typed yet in this box: a password has none

        // The word before the current one, if only a space is between them: in Greek, or "" if it isn't.
        private string _before = "";
        // That word can still change with the next one: as typed, as it is on screen, and the word before it.
        private (string Typed, string Shown, string Before)? _open;
        // The same, kept through a Reset: see GoOnAfter.
        private (string Typed, string Shown, string Before)? _lastOpen;
        private (string Output, string Boundary)? _converted; // what the word that just ended became
        private bool _retyping; // Backspace went back into a finished word: the next one is meant as it is spelled

        public KeystrokeProcessor(GreeklishConverter converter) : this(converter.Convert) => Context = new WordContext();

        public KeystrokeProcessor(Func<string, Conversion?> convert)
        {
            _convert = convert;
        }

        /// <summary>The word typed so far (for diagnostics and tests).</summary>
        public string CurrentWord => _word.ToString();

        /// <summary>Type the Greek question mark (;) instead of ? after a word that became Greek.</summary>
        public bool GreekQuestionMark { get; set; }

        /// <summary>Backspace twice right after a conversion puts back what was typed (see the remarks). Off: Backspace only deletes.</summary>
        public bool UndoAndKeepWords { get; set; } = true;

        /// <summary>Chooses between words typed the same by the words around them; null: always the more common one.</summary>
        public WordContext? Context { get; set; }

        /// <summary>
        /// Set while it isn't known whether the box is for a password. Off (the default): the system told, and keys for
        /// password boxes never get here.
        /// </summary>
        public bool MaybePasswordBox { get; set; }

        /// <summary>What ends a web address or a file name: "skroutz.gr", "ergasia.pdf". Not "me" or "de": με, δε.</summary>
        private static readonly HashSet<string> AddressEnds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "gr", "com", "net", "org", "eu", "edu", "gov", "info", "io", "co", "uk", "cy", "tv", "app", "dev", "ai", "shop", "online",
            "txt", "pdf", "doc", "docx", "xls", "xlsx", "ppt", "pptx", "csv", "jpg", "jpeg", "png", "gif", "zip", "rar", "exe", "apk",
            "mp3", "mp4", "avi", "mkv", "htm", "html", "php", "asp", "aspx", "js", "ts", "css", "json", "xml", "py", "cs", "java", "sql", "bat", "sh",
        };

        private static readonly HashSet<string> AddressStarts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "www", "http", "https", "ftp", "mailto",
        };

        /// <summary>English abbreviations up to their last dot, which decides: "e.g." but "p.x." is π.χ. and "p.m." π.μ.</summary>
        private static readonly HashSet<string> DottedEnglish = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "e.g", "i.e", "u.s", "u.k", "a.k.a", "p.s", "n.b", "r.i.p", "ph.d", "v.i.p", "o.k",
        };

        /// <summary>Short words cut before an apostrophe: "s'agapw" → σ'αγαπώ, "m'aresei" → μ'αρέσει.</summary>
        private static readonly Dictionary<string, string> Elisions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["s"] = "σ", ["m"] = "μ", ["t"] = "τ", ["th"] = "θ", ["8"] = "θ", ["n"] = "ν", ["ap"] = "απ", ["g"] = "γ",
        };

        /// <summary>
        /// Forget the current word: call when the caret may have moved without a key press
        /// (mouse click, focus change) or when GreekFlow is switched off.
        /// </summary>
        public void Reset()
        {
            _word.Clear();
            _undo = null;
            _keepCurrentWord = false;
            ClearPart();
            ForgetContext();
            _freshBox = true;
        }

        /// <summary>
        /// A word starts after this text. Android apps can start their box over between two words, which resets this: if the
        /// word before is still there as it was chosen, the next one can still change it.
        /// </summary>
        public void GoOnAfter(ReadOnlySpan<char> text)
        {
            if (_open != null || _word.Length > 0 || _lastOpen is not var (_, shown, _) || !text.EndsWith(" ")) return;
            text = text[..^1];
            if (!text.EndsWith(shown) || (text.Length > shown.Length && char.IsLetterOrDigit(text[^(shown.Length + 1)]))) return;
            _open = _lastOpen;
            _before = shown;
        }

        private void ForgetContext()
        {
            _before = "";
            _open = null;
            _retyping = false;
        }

        private void ClearPart()
        {
            _typedPart.Clear();
            _shownPart.Clear();
            _partUnknown = false;
            _partWaits = false;
            _inAddress = false;
        }

        public KeyAction Process(KeyPress key)
        {
            if (key.Type == KeyType.Modifier) return KeyAction.PassThrough;

            // Shortcuts (Ctrl+V, Ctrl+A, Alt+Tab…) can change the text or move the caret.
            if (key.WithShortcutModifier)
            {
                Reset();
                return KeyAction.PassThrough;
            }

            switch (key.Type)
            {
                case KeyType.WordChar:
                    _undo = null;
                    _keepCurrentWord = false;
                    _word.Append(key.Char);
                    return KeyAction.PassThrough;

                case KeyType.Backspace:
                    return Backspace();

                case KeyType.Space:
                    return EndWord(key);

                case KeyType.Enter:
                    return EndWord(key);

                case KeyType.Punctuation:
                    return EndWord(key);

                case KeyType.WordEnd:
                    return EndWord(key);

                default:
                    Reset();
                    return KeyAction.PassThrough;
            }
        }

        private KeyAction Backspace()
        {
            if (_word.Length == 0)
            {
                ForgetContext();
                _lastOpen = null;
                _retyping = true;
            }
            if (UndoAndKeepWords && _undo is var (typed, output, boundary))
            {
                if (boundary.Length > 0)
                {
                    // An ordinary Backspace: delete the space or punctuation (e.g. to add a comma).
                    // The caret is now right after the converted word, so undo stays possible.
                    _undo = (typed, output, "");
                    BackIntoPart();
                    return KeyAction.PassThrough;
                }

                // Caret right after the converted word: put back what was typed.
                _undo = null;
                _word.Clear().Append(typed);
                BackIntoPart();
                _keepCurrentWord = true;
                return new KeyAction(true, output.Length, typed);
            }

            _keepCurrentWord = false;
            if (_word.Length > 0) _word.Length--;
            else BackIntoPart();
            return KeyAction.PassThrough;
        }

        /// <summary>The caret went back into what was before the word: that is no longer known, and never put back.</summary>
        private void BackIntoPart()
        {
            _partUnknown = _typedPart.Length > 0 || _partUnknown;
            _partWaits = false;
        }

        private KeyAction EndWord(KeyPress key)
        {
            string typed = _word.ToString();
            bool keep = _keepCurrentWord, fresh = _freshBox;
            _word.Clear();
            _undo = null;
            _keepCurrentWord = false;

            bool tab = key is { Type: KeyType.WordEnd, Char: '\t' };
            bool partEnds = tab || key.Type is KeyType.Space or KeyType.Enter;
            if (key.Type == KeyType.Space) _freshBox = false;
            else if (tab || (key.Type == KeyType.Enter && MaybePasswordBox)) _freshBox = true; // on to the next box, or a password prompt

            (string Typed, string Shown, string Before)? open = _open;
            string before = _before;
            bool retyping = _retyping;
            ForgetContext();
            if (typed.Length > 0) _lastOpen = null;

            KeyAction action = EndWord(key, typed, keep, fresh, tab);
            if (partEnds) ClearPart();
            if (Context == null || _converted is not var (output, boundary)) return action;
            _converted = null;
            return InContext(key, action, typed, output, boundary, open, before, retyping);
        }

        private KeyAction EndWord(KeyPress key, string typed, bool keep, bool fresh, bool tab)
        {
            Conversion? conversion = typed.Length == 0 || keep ? null : _convert(typed);

            if (_inAddress) return LeaveAsTyped(typed, key);
            if (IsAddress(typed, key.Char, conversion))
            {
                _inAddress = true;
                return PutBack(typed, key);
            }

            // Perhaps a password (or the user name before it).
            if (fresh && (tab || (key.Type == KeyType.Enter && MaybePasswordBox))) return PutBack(typed, key);
            if (fresh && MaybePasswordBox && key.Type is KeyType.Punctuation or KeyType.WordEnd && key.Char != '\'')
            {
                _partWaits = true;
                return LeaveAsTyped(typed, key);
            }
            if (_partWaits && key.Type == KeyType.Space && !_partUnknown)
            {
                // "kalimera!" and a Space: text after all.
                string shown = _shownPart.ToString() + typed, converted = ConvertPart(_typedPart.ToString() + typed);
                return converted == shown ? KeyAction.PassThrough : new KeyAction(true, shown.Length, converted + " ");
            }

            if (typed.Length == 0) return LeaveAsTyped(typed, key);
            if (keep)
            {
                // The user undid the conversion and finished the word as typed: they mean it.
                WordKeptAsTyped?.Invoke(typed);
                return LeaveAsTyped(typed, key);
            }

            string? output = Elided(typed, key.Char) ?? conversion?.Text;
            if (output is null) return LeaveAsTyped(typed, key);

            bool replay = key.Type == KeyType.WordEnd;
            // A replayed key counts as one character typed after the word, even if it isn't known.
            string boundary = key.Type switch
            {
                KeyType.Enter => "",
                KeyType.Space => " ",
                _ => key.Char == '\0' ? "\u0001" : key.Char == '?' && GreekQuestionMark ? ";" : key.Char.ToString(),
            };
            Follow(typed, output, key.Char, boundary);
            _converted = (output, boundary);
            // After Enter the text may already have been sent (chat apps), so undo only after space or punctuation.
            if (key.Type != KeyType.Enter) _undo = (typed, output, boundary);
            return new KeyAction(true, typed.Length, output + (replay ? "" : boundary), key.Type == KeyType.Enter, replay);
        }

        /// <summary>The word was just converted: chooses it by its neighbours, and the word before it by this one.</summary>
        private KeyAction InContext(KeyPress key, KeyAction action, string typed, string output, string boundary,
            (string Typed, string Shown, string Before)? open, string before, bool retyping)
        {
            string text = action.Text;
            int erase = action.Backspaces;
            if (!retyping && Context!.Choose(typed, before, key.Type == KeyType.Space ? null : "") is string chosen)
            {
                chosen = GreekText.ApplyCasing(typed, chosen);
                if (key.Type == KeyType.Space) _open = _lastOpen = (typed, chosen, before);
                if (chosen != output)
                {
                    text = chosen + text[output.Length..];
                    ReplaceShown(output, chosen, boundary);
                    if (_undo != null) _undo = (typed, chosen, boundary);
                    output = chosen;
                }
            }
            Context!.Follow(typed, output);

            if (open is var (openTyped, openShown, openBefore) && Context.Choose(openTyped, openBefore, output) is string settled
                && GreekText.ApplyCasing(openTyped, settled) is string now && now != openShown)
            {
                text = now + " " + text;
                erase += openShown.Length + 1;
            }
            if (key.Type == KeyType.Space) _before = output;
            return action with { Backspaces = erase, Text = text };
        }

        private void ReplaceShown(string output, string chosen, string boundary)
        {
            int at = _shownPart.Length - boundary.Length - output.Length;
            if (at >= 0) _shownPart.Remove(at, output.Length).Insert(at, chosen);
        }

        private static string? Elided(string typed, char next) =>
            next == '\'' && Elisions.TryGetValue(typed, out string? elided) ? GreekText.ApplyCasing(typed, elided) : null;

        /// <summary>Whether this key, after this word, shows that what is typed is an address or a path.</summary>
        private bool IsAddress(string word, char key, Conversion? conversion)
        {
            if (_typedPart.Length > 0 && _typedPart[^1] == '.' && (AddressEnds.Contains(word) || DottedEnglish.Contains(_typedPart + word))) return true;
            // An option of a command: "-m", "-la", "--force". But "-nai" and "- nai" are lines of a dialogue.
            if (word.Length > 0 && (_typedPart.ToString() == "--" || (_typedPart.ToString() == "-"
                && (word.Length == 1 || conversion is { Source: ConversionSource.Transliteration })))) return true;
            return key switch
            {
                '@' or '\\' or '_' => true,
                '.' or ':' => AddressStarts.Contains(word),
                // "/var/log", "src/main"; but "nai/oxi" is two words.
                '/' => word.Length == 0 || conversion is { Source: ConversionSource.Transliteration },
                _ => false,
            };
        }

        private KeyAction LeaveAsTyped(string word, KeyPress key)
        {
            Follow(word, word, key.Char, key.Char.ToString());
            return KeyAction.PassThrough;
        }

        /// <summary>The word stays, and so does everything before it up to the last space: what was converted there is undone.</summary>
        private KeyAction PutBack(string word, KeyPress key)
        {
            string typed = _typedPart.ToString() + word, shown = _shownPart.ToString() + word;
            if (_partUnknown || typed == shown) return LeaveAsTyped(word, key);

            _shownPart.Clear().Append(_typedPart);
            LeaveAsTyped(word, key);
            bool typeKey = key.Type is KeyType.Space or KeyType.Punctuation;
            return new KeyAction(true, shown.Length, typeKey ? typed + key.Char : typed, key.Type == KeyType.Enter, key.Type == KeyType.WordEnd);
        }

        private void Follow(string typed, string shown, char key, string boundary)
        {
            _typedPart.Append(typed).Append(key);
            _shownPart.Append(shown).Append(boundary);
            if (key == '\0') _partUnknown = true;
        }

        /// <summary>Converts each word of a text without spaces: "kalimera!nai" → καλημέρα!ναι.</summary>
        private string ConvertPart(string text)
        {
            StringBuilder converted = new StringBuilder();
            for (int i = 0; i < text.Length;)
            {
                int start = i;
                while (i < text.Length && char.IsAsciiLetterOrDigit(text[i])) i++;
                char next = i < text.Length ? text[i] : '\0';
                string word = text[start..i];
                string? output = word.Length == 0 ? null : Elided(word, next) ?? _convert(word)?.Text;
                converted.Append(output ?? word);
                if (i < text.Length) converted.Append(output != null && next == '?' && GreekQuestionMark ? ';' : next);
                i++;
            }
            return converted.ToString();
        }
    }
}
