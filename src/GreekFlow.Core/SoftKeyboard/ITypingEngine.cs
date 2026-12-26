// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.SoftKeyboard
{
    /// <summary>
    /// A change to the text just before the caret: erase <paramref name="Erase"/> characters, then type
    /// <paramref name="Insert"/>. For a character that ended a word, both include that character.
    /// </summary>
    public readonly record struct Fix(int Erase, string Insert);

    /// <summary>One of the two engines, fed with characters that are already in the text instead of keys.</summary>
    public interface ITypingEngine
    {
        /// <summary>Whether a word is being typed.</summary>
        bool IsInWord { get; }

        /// <summary>The word as typed so far is a real word that will be fixed, not a guess.</summary>
        bool KnowsWord { get; }

        /// <summary>On an English keyboard, ; before a letter is the Greek accent key ("kal;hmera").</summary>
        bool SemicolonIsAccent { get; }

        /// <summary>The caret moved or the text changed in another way: forget what was typed.</summary>
        void Reset();

        /// <param name="accent">This ; is the accent of the letter that follows it.</param>
        Fix? Type(char c, bool accent = false);

        /// <summary>A Backspace that has already deleted its character. The fix is what remains to be done.</summary>
        Fix? Backspace();

        /// <summary>What is in the text before the next character, for an engine that hasn't followed it from its start.</summary>
        void Follows(ReadOnlySpan<char> before) { }

        /// <summary>The space being typed is not the user's: the typing only paused, and the word may go on.</summary>
        bool Paused { set { } }

        /// <summary>
        /// After a pause the user typed the space the engine had already been given: the word is finished after all.
        /// </summary>
        Fix? Resume() => null;
    }
}
