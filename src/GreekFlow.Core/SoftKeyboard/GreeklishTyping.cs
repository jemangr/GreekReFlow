// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.SoftKeyboard
{
    /// <summary>Greeklish → Greek, from the characters of an on-screen keyboard.</summary>
    public sealed class GreeklishTyping : ITypingEngine
    {
        private readonly KeystrokeProcessor _processor;
        private int _foreignWord;  // the length of a word with letters that are not Latin: not Greeklish
        private bool _address;     // name@mail.com, www.site.gr/page: left as typed up to the next space

        private readonly GreeklishConverter _converter;

        public GreeklishTyping(KeystrokeProcessor processor, GreeklishConverter converter)
        {
            _processor = processor;
            _converter = converter;
        }

        public bool IsInWord => _foreignWord > 0 || _processor.CurrentWord.Length > 0;

        public bool KnowsWord => _foreignWord == 0 && _converter.Convert(_processor.CurrentWord) is { Source: not ConversionSource.Transliteration };

        public bool SemicolonIsAccent => false;

        public void Reset()
        {
            _processor.Reset();
            _foreignWord = 0;
            _address = false;
        }

        public void GoOnAfter(ReadOnlySpan<char> text)
        {
            if (!IsInWord && !_address) _processor.GoOnAfter(text);
        }

        public Fix? Type(char c, bool accent = false)
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                if (_foreignWord > 0) _foreignWord++;
                else _processor.Process(new KeyPress(KeyType.WordChar, c));
                return null;
            }
            if (char.IsLetterOrDigit(c))
            {
                _foreignWord = Math.Max(_foreignWord, _processor.CurrentWord.Length) + 1;
                _processor.Reset();
                return null;
            }

            _foreignWord = 0;
            if (char.IsWhiteSpace(c))
            {
                bool address = _address;
                _address = false;
                if (address) { _processor.Reset(); return null; }
            }
            else if (c is '@' or '/' or '\\' or '_' or '#'
                || (c is '.' or ':' && _processor.CurrentWord.ToLowerInvariant() is "www" or "http" or "https")) _address = true;
            if (_address) { _processor.Reset(); return null; }

            KeyAction action = _processor.Process(c switch
            {
                ' ' => new KeyPress(KeyType.Space, ' '),
                '\n' => new KeyPress(KeyType.Enter),
                '.' or ',' or ';' or ':' or '?' or '!' => new KeyPress(KeyType.Punctuation, c),
                _ => new KeyPress(KeyType.WordEnd, c == '’' ? '\'' : char.IsWhiteSpace(c) ? '\0' : c),
            });
            if (!action.Swallow) return null;
            string insert = action.Text + (action.ReplayKey ? c : "") + (action.PressEnter ? "\n" : "");
            return new Fix(action.Backspaces + 1, insert);
        }

        public Fix? Backspace()
        {
            if (_foreignWord > 0)
            {
                _foreignWord--;
                return null;
            }
            KeyAction action = _processor.Process(new KeyPress(KeyType.Backspace));
            return action.Swallow ? new Fix(action.Backspaces - 1, action.Text) : null;
        }
    }
}
