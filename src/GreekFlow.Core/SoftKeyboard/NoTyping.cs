// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.SoftKeyboard
{
    /// <summary>For when both engines are turned off: changes nothing.</summary>
    public sealed class NoTyping : ITypingEngine
    {
        public bool IsInWord => false;
        public bool KnowsWord => false;
        public bool SemicolonIsAccent => false;

        public void Reset() { }
        public Fix? Type(char c, bool accent = false) => null;
        public Fix? Backspace() => null;
    }
}
