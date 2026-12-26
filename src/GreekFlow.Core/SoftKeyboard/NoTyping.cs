// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.SoftKeyboard
{
    /// <summary>Neither engine: only follows the words, for <see cref="SpellingTyping"/> on its own.</summary>
    public sealed class NoTyping : ITypingEngine
    {
        private int _letters;

        public bool IsInWord => _letters > 0;
        public bool KnowsWord => false;
        public bool SemicolonIsAccent => false;

        public void Reset() => _letters = 0;

        public Fix? Type(char c, bool accent = false)
        {
            _letters = char.IsLetterOrDigit(c) ? _letters + 1 : 0;
            return null;
        }

        public Fix? Backspace()
        {
            if (_letters > 0) _letters--;
            return null;
        }
    }
}
