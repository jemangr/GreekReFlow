using System.Text;
using GreekFlow.Core.Spelling;

// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.SoftKeyboard
{
    /// <summary>
    /// Adds spelling correction of Greek words to one of the two engines. The engine first settles the language of a word;
    /// if the word is then Greek and misspelled, it is corrected. One Backspace right after that puts back what was typed.
    /// </summary>
    public sealed class SpellingTyping : ITypingEngine
    {
        private const int MaxText = 200;

        private readonly ITypingEngine _engine;
        private readonly SpellingCorrector _corrector;
        private readonly HashSet<string> _keptWords;

        // The text as it is on screen, as far as it was followed.
        private readonly StringBuilder _text = new StringBuilder();
        private bool _startsSentence = true; // whether that text begins a sentence
        private (string Typed, string Corrected, char Boundary)? _undo;   // the last correction, while Backspace can still undo it
        private (string Typed, string Corrected, char Boundary)? _undone; // the one just undone
        private bool _paused;
        private string? _beforePause;  // the last word as typed, if a pause ended it (the engine may have changed it then)
        private bool _restingOnUndone; // the typing paused right after an undo: the engine wasn't told

        /// <summary>The user undid a correction and went on with the word as typed.</summary>
        public event Action<string>? WordKeptAsTyped;

        public SpellingTyping(ITypingEngine engine, SpellingCorrector corrector, IEnumerable<string>? keptWords = null)
        {
            _engine = engine;
            _corrector = corrector;
            _keptWords = new HashSet<string>(keptWords ?? [], StringComparer.OrdinalIgnoreCase);
        }

        public bool IsInWord => _engine.IsInWord;
        public bool KnowsWord => _engine.KnowsWord;
        public bool SemicolonIsAccent => _engine.SemicolonIsAccent;
        public bool Paused { set { _paused = value; _engine.Paused = value; } }

        public void Follows(ReadOnlySpan<char> before)
        {
            _engine.Follows(before);
            if (_text.Length > 0) return;
            before = before.TrimEnd(" \u00A0«\"'(");
            _startsSentence = before.IsEmpty || before[^1] is '.' or '!' or '?' or ';' or '…' or '\n';
        }

        public void Reset()
        {
            _engine.Reset();
            _text.Clear();
            _undo = _undone = null;
            _restingOnUndone = false;
        }

        public Fix? Type(char c, bool accent = false)
        {
            _undo = null;
            if (char.IsLetterOrDigit(c))
            {
                _undone = null;
                // The engine wasn't following the word before the caret, so the whole word comes again.
                if (!_engine.IsInWord) _text.Length = WordStart();
                Fix? odd = _engine.Type(c, accent);
                Show(c, odd);
                return odd;
            }

            string typed = _text.ToString(WordStart(), _text.Length - WordStart());
            _beforePause = _paused ? typed : null;
            string? keep = null;
            if (_undone is var (undoneTyped, corrected, boundary) && undoneTyped == typed)
            {
                if (_paused)
                {
                    // The user just put this word back: a pause is no reason to change it again.
                    _restingOnUndone = true;
                    _text.Append(c);
                    return null;
                }
                _undone = null;
                // "καλημερα ", Backspace, comma: the Backspace was for the space, not for the correction.
                if (boundary == ' ' && c is ',' or '.' or ';' or '!' or '?' or ':') return Replace(typed, corrected, c, undoable: false, engineHasBoundary: false);
                keep = typed;
                _keptWords.Add(typed);
                WordKeptAsTyped?.Invoke(typed); // before the engine sees the end of the word, or it would convert it again
            }

            Fix? fix = _engine.Type(c, accent);
            Show(c, fix);
            if (keep != null || typed.Length == 0 || _keptWords.Contains(typed) || InAddress(c)) return fix;

            // The word as the engine left it, if it changed nothing else (a fix may take the words before along).
            string word = typed;
            if (fix is var (erase, insert))
            {
                if (erase != typed.Length + 1 || insert.Length < 2 || insert[^1] != c) return fix;
                word = insert[..^1];
            }
            if (Corrected(word, c) is not string better) return fix;
            _text.Length -= word.Length + 1;
            _text.Append(typed); // back to how it was before this character
            return Replace(typed, better, c, undoable: c != '\n', engineChanged: fix != null);
        }

        public Fix? Resume()
        {
            if (_restingOnUndone)
            {
                Backspace();
                return Type(' ');
            }
            // Only the accents were seen to during the pause.
            if (_text.Length == 0 || _text[^1] != ' ' || _undo != null) return null;
            _text.Length--;
            string typed = _text.ToString(WordStart(), _text.Length - WordStart());
            if (typed.Length > 0 && !_keptWords.Contains(typed) && !InAddress(' ', ended: false) && Corrected(typed, ' ') is string better)
            {
                Fix fix = Replace(typed, better, ' ', undoable: true);
                _undo = (_beforePause ?? typed, better, ' ');
                return fix;
            }
            _text.Append(' ');
            return null;
        }

        public Fix? Backspace()
        {
            if (_restingOnUndone)
            {
                _restingOnUndone = false;
                _text.Length--;
                return null;
            }
            _undone = null;
            if (_undo is var (typed, corrected, boundary))
            {
                _undo = null;
                _text.Length -= corrected.Length + 1;
                _text.Append(typed);
                Follow(corrected.Length + 1, typed);
                _undone = (typed, corrected, boundary);
                return new Fix(corrected.Length, typed);
            }

            if (_text.Length > 0) _text.Length--;
            Fix? fix = _engine.Backspace();
            if (fix is not var (erase, insert)) return fix;
            if (erase < 0 || erase > _text.Length) _text.Clear();
            else _text.Length -= erase;
            _text.Append(insert);
            return fix;
        }

        /// <summary>Writes the correction in place of the word at the end of the text, followed by what ended it.</summary>
        private Fix Replace(string typed, string corrected, char boundary, bool undoable, bool engineChanged = false, bool engineHasBoundary = true)
        {
            _text.Length -= typed.Length;
            _text.Append(corrected).Append(boundary);
            if (engineChanged) _engine.Reset();
            else Follow(typed.Length + (engineHasBoundary ? 1 : 0), corrected + boundary);
            _undo = undoable ? (typed, corrected, boundary) : null;
            _undone = null;
            return new Fix(typed.Length + 1, corrected + boundary);
        }

        /// <summary>Tells the engine of a change to the text it follows, as if the user had made it.</summary>
        private void Follow(int erase, string insert)
        {
            for (int i = 0; i < erase; i++)
                if (_engine.Backspace() != null) { _engine.Reset(); break; }
            foreach (char c in insert)
                if (_engine.Type(c) != null) { _engine.Reset(); return; }
        }

        private string? Corrected(string word, char boundary)
        {
            if (boundary is '\'' or '’') return null; // απ' όλα
            if (boundary == '-' && _corrector.Knows(word)) return null; // κυρα-Πόπη
            if (boundary == '.' && word.Length <= 4 && !word.Any(HasAccent)) return null; // an abbreviation: τηλ. σελ.
            // A capital in the middle of a sentence: a name.
            if (char.IsUpper(word[0]) && !StartsSentence()) return null;
            return _corrector.Correct(word, accentsOnly: _paused || boundary == '\n');
        }

        private static bool HasAccent(char c) => "άέήίόύώΐΰ".Contains(c);

        /// <summary>Whether the last word in the text is the first of its sentence.</summary>
        private bool StartsSentence()
        {
            int i = _text.Length;
            while (i > 0 && !char.IsLetterOrDigit(_text[i - 1])) i--;
            while (i > 0 && char.IsLetterOrDigit(_text[i - 1])) i--;
            while (i > 0 && _text[i - 1] != '\n' && !char.IsLetterOrDigit(_text[i - 1]))
                if (_text[--i] is '.' or '!' or '?' or ';' or '…') return true;
            return i == 0 ? _startsSentence : _text[i - 1] == '\n';
        }

        /// <summary>name@mail.com, site.gr/page, #tag, @name: the word is part of something that isn't text.</summary>
        private bool InAddress(char boundary, bool ended = true)
        {
            if (boundary is '@' or '/' or '\\' or '_' or '#') return true;
            int end = _text.Length - (ended ? 1 : 0), i = end;
            while (i > 0 && !char.IsWhiteSpace(_text[i - 1]))
            {
                char c = _text[--i];
                if (c is '@' or '/' or '\\' or '_' or '#') return true;
                if (c is '.' or ':' && i > 0 && i + 1 < end && char.IsLetterOrDigit(_text[i - 1]) && char.IsLetterOrDigit(_text[i + 1])) return true;
            }
            return false;
        }

        private int WordStart()
        {
            int start = _text.Length;
            while (start > 0 && char.IsLetterOrDigit(_text[start - 1])) start--;
            return start;
        }

        private void Show(char c, Fix? fix)
        {
            _text.Append(c);
            if (fix is var (erase, insert))
            {
                _text.Length -= Math.Min(erase, _text.Length);
                _text.Append(insert);
            }
            if (_text.Length <= MaxText * 2) return;
            _text.Remove(0, _text.Length - MaxText);
            _startsSentence = false;
        }
    }
}
