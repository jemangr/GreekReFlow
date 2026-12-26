using System.Globalization;
using GreekFlow.Core.Layouts;

// GreekReFlow for iPhone
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.SoftKeyboard
{
    /// <summary>What the keyboard does for a key: Backspace <paramref name="Delete"/> times, type <paramref name="Insert"/>, change language.</summary>
    public readonly record struct KeyEdit(int Delete, string Insert, KeyboardLanguage? SwitchTo = null);

    /// <summary>
    /// GreekReFlow as the keyboard itself, where it can't follow another one (iPhone). Each key comes here first and
    /// leaves with its fix, so the box never shows the word unfixed after its space.
    /// </summary>
    /// <remarks>
    /// The app may change the text or move the caret at any time, so each key comes with the text around the caret as the
    /// system tells it. That can lag behind the last keys: while typing goes on fast, what was typed here is trusted.
    /// </remarks>
    public sealed class OwnKeyboard
    {
        /// <summary>A shorter text could end like this one by chance.</summary>
        private const int EnoughToTell = 20;

        private readonly ITypingEngine _engine;
        private readonly TextFollower _follower;
        private string? _text;                  // before the caret, as far as we know
        private int _start;                     // characters cut from its beginning, so that it doesn't grow for ever
        private KeyboardLanguage? _later;       // a word fixed while typing paused may go on: change language after it

        public OwnKeyboard(ITypingEngine engine)
        {
            _engine = engine;
            _follower = new TextFollower(engine);
        }

        /// <summary>Another box, or the fixing was off for a while.</summary>
        public void Reset()
        {
            _follower.Reset();
            _text = null;
            _later = null;
        }

        /// <param name="before">The text before the caret, as much as the system gives.</param>
        /// <param name="after">The text after it.</param>
        /// <param name="fast">The previous key was a moment ago.</param>
        public KeyEdit Type(char c, string before, string after, bool fast)
        {
            Sync(before, after, fast);
            // The word goes on after a pause, as it was typed: the keyboard must not change under the fingers.
            bool inWord = char.IsLetterOrDigit(c);
            if (inWord) _later = null;
            string typed = _text + c;
            if (_follower.Update(Field(typed, after)) is not Fix fix)
            {
                _text = typed;
                return new KeyEdit(0, c.ToString(), inWord ? null : Switch());
            }

            string result = typed[..^fix.Erase] + fix.Insert;
            KeyEdit edit = fix.Erase == 0
                ? new KeyEdit(0, c + fix.Insert)
                : new KeyEdit(fix.Erase - 1, fix.Insert);
            _text = result;
            return edit with { SwitchTo = Switch() };
        }

        public KeyEdit Backspace(string before, string after, bool fast)
        {
            Sync(before, after, fast);
            if (_text!.Length == 0) return new KeyEdit(1, "");

            // The system deletes an emoji or a letter with its accent at once.
            int[] letters = StringInfo.ParseCombiningCharacters(_text);
            string left = _text[..letters[^1]];
            Fix? fix = _follower.Update(Field(left, after));
            _text = left;
            if (fix is not { } undo) return new KeyEdit(1, "");
            _text = left[..^undo.Erase] + undo.Insert;
            return new KeyEdit(1 + undo.Erase, undo.Insert, Switch());
        }

        /// <summary>Typing paused: the last word is fixed without waiting for a space (in a chat the next tap is Send).</summary>
        public KeyEdit Pause(string before, string after)
        {
            Sync(before, after, false);
            if (_follower.FinishWord() is not Fix fix) return default(KeyEdit) with { Insert = "" };
            _text = _text![..^fix.Erase] + fix.Insert;
            _later = TakeSwitch() ?? _later;
            return new KeyEdit(fix.Erase, fix.Insert);
        }

        private KeyboardLanguage? Switch()
        {
            KeyboardLanguage? to = TakeSwitch() ?? _later;
            _later = null;
            return to;
        }

        private KeyboardLanguage? TakeSwitch()
        {
            if (_engine is not LayoutTyping typing) return null;
            KeyboardLanguage? to = typing.SwitchTo;
            typing.SwitchTo = null;
            return to;
        }

        private FieldText Field(string text, string after)
        {
            int cut = Math.Max(0, text.Length - FieldText.Window);
            return new FieldText(text[cut..], after[..Math.Min(after.Length, FieldText.Window)], _start + cut);
        }

        /// <summary>Starts over if the text is not what was typed here: a tap elsewhere, a message sent, a paste.</summary>
        private void Sync(string before, string after, bool fast)
        {
            if (_text != null && (Agrees(before) || (fast && before.Length > 0)))
            {
                if (_text.Length > 2 * FieldText.Window)
                {
                    int cut = _text.Length - FieldText.Window;
                    _text = _text[cut..];
                    _start += cut;
                }
                return;
            }
            Reset();
            _start = 0;
            _text = before;
            _follower.Update(Field(before, after));
        }

        /// <summary>The system gives as much of the text as it likes: a sentence, a line, or nothing after a new line.</summary>
        private bool Agrees(string before)
        {
            if (before.Length == 0) return _text!.Length == 0 || _text[^1] == '\n';
            if (_text!.EndsWith(before, StringComparison.Ordinal)) return true;
            // More than we have: we cut the beginning, or the system now tells more of it.
            return (_start > 0 || _text.Length >= EnoughToTell) && before.EndsWith(_text, StringComparison.Ordinal);
        }
    }
}
