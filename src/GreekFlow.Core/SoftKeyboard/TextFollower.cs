// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.SoftKeyboard
{
    /// <summary>
    /// The text around the caret: up to <see cref="Window"/> characters on each side, and where in the box
    /// <paramref name="Before"/> starts.
    /// </summary>
    public sealed record FieldText(string Before, string After = "", int Start = 0)
    {
        public const int Window = 400;
        public int Caret => Start + Before.Length;

        /// <summary>
        /// Letters typed at the very moment a fix was made end up after the caret, and those typed next go before them:
        /// "word ti" becomes "wordti ". Returns how many there are around the caret and how they were typed, or null if
        /// there are none. This is the text after the fix, <paramref name="afterThen"/> what came after the caret before it.
        /// </summary>
        public (int Before, int After, string Typed)? PassedByFix(string inserted, string afterThen)
        {
            const int most = 20;
            int passed = 0;
            while (!GoesOnWith(afterThen, passed))
                if (++passed > Math.Min(most, After.Length)) return null;
            if (passed == 0) return null;
            int at = Before.LastIndexOf(inserted, StringComparison.Ordinal);
            if (at < 0) return null;
            string since = Before[(at + inserted.Length)..];
            return since.Length > most ? null : (since.Length, passed, After[..passed] + since);
        }

        /// <summary>What is after the caret, without its first letters, is the same text as far as the window shows it.</summary>
        private bool GoesOnWith(string then, int from)
        {
            int now = After.Length - from, shared = Math.Min(now, then.Length);
            bool cut = After.Length >= Window || then.Length >= Window;
            return (cut || now == then.Length) && string.CompareOrdinal(After, from, then, 0, shared) == 0;
        }
    }

    /// <summary>
    /// Works out what was typed by comparing the text around the caret before and after each change, passes it to an
    /// engine and returns what to change. Another app's keyboard does the typing, so there are no key presses to see:
    /// a letter, a swiped word, a tapped suggestion and an autocorrection are all just changes of the text.
    /// </summary>
    public sealed class TextFollower
    {
        private const int MaxTyped = 60; // more at once, or several words, is a paste

        private ITypingEngine _engine;
        private FieldText? _seen;
        private bool _heldSemicolon;                          // the last ; may be an accent: the next character tells
        private (string Typed, string Shown)? _early;         // the last word was finished early (see FinishWord)

        public TextFollower(ITypingEngine engine) => _engine = engine;

        /// <summary>Forget everything: another box, or GreekReFlow was paused.</summary>
        public void Reset()
        {
            _seen = null;
            StartOver();
        }

        private void StartOver()
        {
            _engine.Reset();
            _heldSemicolon = false;
            _early = null;
        }

        /// <summary>The text changed or the caret moved. Returns what to change before the caret, if anything.</summary>
        public Fix? Update(FieldText now)
        {
            FieldText? old = _seen;
            _seen = now;
            if (old == null) return null;

            string was = old.Before, text = now.Before;
            if (old.Start != now.Start)
            {
                // The window slid along a long text: compare the part both have.
                int start = Math.Max(old.Start, now.Start);
                if (start - old.Start > was.Length || start - now.Start > text.Length) { StartOver(); return null; }
                was = was[(start - old.Start)..];
                text = text[(start - now.Start)..];
            }
            if (was == text) return null;
            if (OnlyCaretMoved(was, old.After, text, now.After)) { StartOver(); return null; }

            int same = 0;
            while (same < was.Length && same < text.Length && was[same] == text[same]) same++;
            int removed = was.Length - same;
            string added = text[same..];

            if (added.Length == 0)
            {
                if (removed != 1) { StartOver(); return null; }
                return Backspace(text);
            }
            if (added.Length > MaxTyped || added.Count(char.IsWhiteSpace) > 2) { StartOver(); return null; }

            string work = text;
            int from = same;
            if (_early is var (typed, shown))
            {
                _early = null;
                if (removed == 0 && was.EndsWith(shown, StringComparison.Ordinal))
                {
                    if (typed.Length > 1 && added.StartsWith(typed, StringComparison.OrdinalIgnoreCase))
                    {
                        // The keyboard finished its word before it heard of the fix, and so wrote it again: "κάνειςkaneis ".
                        added = added[typed.Length..];
                        work = was + added;
                        if (added.Length == 0)
                        {
                            _early = (typed, shown);
                            return Finish(text, was, now);
                        }
                    }
                    if (IsWordChar(added[0]))
                    {
                        // The word goes on after all: back to what was typed.
                        _engine.Reset();
                        from = was.Length - shown.Length;
                        work = text[..from] + typed + added;
                    }
                    else if (added[0] == ' ')
                    {
                        from++; // the engine has had this space already
                        if (_engine.Resume() is Fix rest && rest.Erase <= from)
                        {
                            work = work[..(from - rest.Erase)] + rest.Insert + work[from..];
                            from += rest.Insert.Length - rest.Erase;
                        }
                    }
                    else _engine.Backspace();
                }
                else _engine.Reset();
            }
            else if (_heldSemicolon)
            {
                _heldSemicolon = false;
                if (removed == 0) from--;
                else _engine.Reset();
            }

            if (removed > 0 && WithoutCorrection(was, text) is string asTyped)
            {
                // The engine has the word already: go on after it.
                work = asTyped;
                from = was.Length;
            }
            else if (removed > 0)
            {
                // A correction or a suggestion replaced the word being typed, or its end.
                if (_engine.IsInWord && same >= WordStart(was, was.Length))
                    for (int i = 0; i < removed; i++) _engine.Backspace();
                if (!_engine.IsInWord || same < WordStart(was, was.Length))
                {
                    if (same < WordStart(was, was.Length)) _engine.Reset();
                    from = WordStart(work, same);
                }
            }
            else if (from == same && !_engine.IsInWord && from > 0 && IsWordChar(work[from]) && IsWordChar(work[from - 1]))
                from = WordStart(work, from); // typing on at the end of an older word

            // A word split in two by typing in its middle is not a finished word.
            if (now.After.Length > 0 && IsWordChar(now.After[0])) { StartOver(); return null; }

            return Finish(text, Feed(work, from), now);
        }

        /// <summary>
        /// The keyboard finished the word with a "correction" to its own language ("ti" → "to ", "kalhmera" → "Kalimera "),
        /// though it was right as typed: the text with the word as typed. Null if that is not what happened.
        /// </summary>
        private string? WithoutCorrection(string was, string text)
        {
            int start = WordStart(was, was.Length);
            if (start == was.Length || !_engine.IsInWord || CommonPrefix(was, text) < start) return null;
            int end = start;
            while (end < text.Length && IsWordChar(text[end])) end++;
            string typed = was[start..], corrected = text[start..end];
            if (end == text.Length || end == start) return null; // still being typed
            // A longer word that starts the same is a suggestion the user picked.
            if (corrected.StartsWith(typed, StringComparison.OrdinalIgnoreCase) || !_engine.KnowsWord) return null;
            return text[..start] + typed + text[end..];
        }

        /// <summary>
        /// The typing paused: treat the last word as finished, without waiting for a space (in a chat the next tap is
        /// Send). If the word then goes on, what was typed comes back.
        /// </summary>
        public Fix? FinishWord()
        {
            if (_seen == null || _early != null || !_engine.IsInWord) return null;
            if (_seen.After.Length > 0 && IsWordChar(_seen.After[0])) return null;
            string text = _seen.Before;
            int end = text.Length - (_heldSemicolon ? 1 : 0); // "ti kaneis;" and nothing after it: a question mark
            int start = WordStart(text, end);
            if (end - start < 2) return null; // one letter may be the start of anything
            _heldSemicolon = false;

            _engine.Paused = true;
            string? work = Feed(text + " ", end);
            _engine.Paused = false;
            if (work == null) return null;
            string fixedText = work[..^1];
            int same = CommonPrefix(text, fixedText);
            _early = (text[start..], fixedText[Math.Min(start, fixedText.Length)..]);
            return Finish(text, fixedText, _seen, same);
        }

        /// <summary>A whole text at once, as if it had just been typed (for text the user selected).</summary>
        public static string Convert(ITypingEngine engine, string text)
        {
            string? converted = new TextFollower(engine).Feed(text + " ", 0);
            engine.Reset();
            return converted == null ? text : converted[..^1];
        }

        private Fix? Backspace(string text)
        {
            if (_heldSemicolon) { _heldSemicolon = false; return null; }
            if (_early != null)
            {
                _early = null;
                // The space the engine was given early. If that alone undoes the fix, the Backspace has deleted a letter too.
                if (_engine.Backspace() is Fix undo && undo.Erase > 0 && undo.Erase - 1 <= text.Length)
                    return Finish(text, text[..^(undo.Erase - 1)] + undo.Insert, _seen!);
            }
            if (_engine.Backspace() is not Fix fix || fix.Erase < 0 || fix.Erase > text.Length) return null;
            return Finish(text, text[..^fix.Erase] + fix.Insert, _seen!);
        }

        /// <summary>Gives the engine the characters from <paramref name="from"/> on. Returns the text with its fixes.</summary>
        private string? Feed(string text, int from)
        {
            _engine.Follows(text.AsSpan(0, Math.Min(from, text.Length)));
            for (int i = from; i < text.Length; i++)
            {
                char c = text[i];
                bool accent = false;
                if (c == ';' && _engine.SemicolonIsAccent)
                {
                    if (i + 1 == text.Length) { _heldSemicolon = true; break; }
                    accent = char.IsAsciiLetter(text[i + 1]);
                }
                if (_engine.Type(c, accent) is not Fix fix) continue;
                int start = i + 1 - fix.Erase;
                if (start < 0) { StartOver(); return null; }
                text = text[..start] + fix.Insert + text[(i + 1)..];
                i = start + fix.Insert.Length - 1;
            }
            return text;
        }

        private Fix? Finish(string text, string? wanted, FieldText now, int same = -1)
        {
            if (wanted == null || wanted == text) return null;
            if (same < 0) same = CommonPrefix(text, wanted);
            Fix fix = new Fix(text.Length - same, wanted[same..]);
            _seen = now with { Before = now.Before[..^fix.Erase] + fix.Insert };
            return fix;
        }

        private static int CommonPrefix(string a, string b)
        {
            int same = 0;
            while (same < a.Length && same < b.Length && a[same] == b[same]) same++;
            return same;
        }

        /// <summary>The same text with the caret elsewhere: a tap, not typing.</summary>
        private static bool OnlyCaretMoved(string was, string wasAfter, string text, string after)
        {
            string a = was + wasAfter, b = text + after;
            if (wasAfter.Length < FieldText.Window && after.Length < FieldText.Window) return a == b;
            int shared = Math.Min(a.Length, b.Length);
            return string.CompareOrdinal(a, 0, b, 0, shared) == 0;
        }

        private static bool IsWordChar(char c) => char.IsLetterOrDigit(c);

        private static int WordStart(string text, int end)
        {
            while (end > 0 && (IsWordChar(text[end - 1]) || (text[end - 1] == ';' && end < text.Length && char.IsAsciiLetter(text[end])))) end--;
            return end;
        }
    }
}
