using System.Runtime.InteropServices;
using GreekFlow.Core;
using GreekFlow.Core.Layouts;
using GreekFlow.Core.SoftKeyboard;

// GreekReFlow for iPhone
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.iOS
{
    /// <summary>The C functions of the library (see GreekReFlowEngine.h). Text is UTF-16, as in Swift's String.utf16.</summary>
    /// <remarks>None of them lets an exception out: that would end the keyboard. A key that fails is typed as it is.</remarks>
    public static unsafe class Exports
    {
        private const int MaxInsert = 512;

        [Flags]
        private enum Options { KeyboardFix = 1, Undo = 2, GreekQuestionMark = 4 }

        private enum Key { Character = 0, Backspace = 1, Pause = 2 }

        [StructLayout(LayoutKind.Sequential)]
        public struct Edit
        {
            public int Delete;
            public int SwitchTo; // 0: stay, 1: English, 2: Greek
            public int InsertLength;
            public fixed char Insert[MaxInsert];
        }

        private static readonly object Lock = new object();
        private static Func<OwnKeyboard>? _create;
        private static OwnKeyboard? _keyboard;

        /// <summary>Loads the dictionaries for these options. Takes a moment: call it off the main thread. 0 if all went well.</summary>
        [UnmanagedCallersOnly(EntryPoint = "grf_load")]
        public static int Load(int options, byte* wordsPath, byte* keptWordsPath)
        {
            try
            {
                Options chosen = (Options)options;
                string words = Marshal.PtrToStringUTF8((nint)wordsPath)!, kept = Marshal.PtrToStringUTF8((nint)keptWordsPath)!;
                lock (Lock) { _keyboard = null; _create = null; } // one set of dictionaries in memory at a time
                Func<OwnKeyboard> create = chosen.HasFlag(Options.KeyboardFix) ? LoadKeyboardFix(chosen, kept) : LoadGreeklish(chosen, words, kept);
                OwnKeyboard keyboard = create();
                lock (Lock) { _create = create; _keyboard = keyboard; }
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
                return 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("GreekReFlow: " + e);
                return 1;
            }
        }

        /// <summary>Takes in a changed list of kept words, and forgets what was typed.</summary>
        [UnmanagedCallersOnly(EntryPoint = "grf_reset")]
        public static void Reset()
        {
            try
            {
                lock (Lock) _keyboard = _create?.Invoke();
            }
            catch (Exception e) { Console.Error.WriteLine("GreekReFlow: " + e); }
        }

        /// <summary>What to do for a key. Returns 0 and leaves the edit alone if there is nothing loaded yet or it failed.</summary>
        [UnmanagedCallersOnly(EntryPoint = "grf_key")]
        public static int Press(int key, ushort character, char* before, int beforeLength, char* after, int afterLength, int fast, Edit* edit)
        {
            try
            {
                lock (Lock)
                {
                    if (_keyboard == null) return 0;
                    string left = new string(before, 0, beforeLength), right = new string(after, 0, afterLength);
                    KeyEdit todo = (Key)key switch
                    {
                        Key.Backspace => _keyboard.Backspace(left, right, fast != 0),
                        Key.Pause => _keyboard.Pause(left, right),
                        _ => _keyboard.Type((char)character, left, right, fast != 0),
                    };
                    if (todo.Insert.Length > MaxInsert) { _keyboard.Reset(); return 0; }
                    edit->Delete = todo.Delete;
                    edit->SwitchTo = todo.SwitchTo switch { KeyboardLanguage.English => 1, KeyboardLanguage.Greek => 2, _ => 0 };
                    edit->InsertLength = todo.Insert.Length;
                    todo.Insert.CopyTo(new Span<char>(edit->Insert, MaxInsert));
                    return 1;
                }
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("GreekReFlow: " + e);
                try { lock (Lock) _keyboard?.Reset(); } catch { /* nothing more to do */ }
                return 0;
            }
        }

        private static Func<OwnKeyboard> LoadGreeklish(Options options, string words, string kept)
        {
            GreeklishConverter converter = GreeklishConverter.LoadPacked(words);
            return () =>
            {
                converter.ReplaceKeptWords(UserListFile.Read(kept));
                KeystrokeProcessor processor = new KeystrokeProcessor(converter)
                {
                    UndoAndKeepWords = options.HasFlag(Options.Undo),
                    GreekQuestionMark = options.HasFlag(Options.GreekQuestionMark),
                };
                processor.WordKeptAsTyped += word =>
                {
                    converter.KeepAsTyped(word);
                    Keep(kept, word);
                };
                return new OwnKeyboard(new GreeklishTyping(processor, converter));
            };
        }

        private static Func<OwnKeyboard> LoadKeyboardFix(Options options, string kept)
        {
            LayoutLexicon lexicon = LayoutLexicon.LoadEmbedded();
            AccentRestorer accents = AccentRestorer.LoadEmbedded();
            return () =>
            {
                LayoutFixer fixer = new LayoutFixer(lexicon, LayoutTyping.Keyboard)
                {
                    SwitchKeyboard = true,
                    PasswordBoxesAreKnown = true, // the system shows its own keyboard there
                    UndoAndKeepWords = options.HasFlag(Options.Undo),
                };
                fixer.ReplaceKeptWords(UserListFile.Read(kept));
                fixer.WordKeptAsTyped += word => Keep(kept, word);
                return new OwnKeyboard(new LayoutTyping(fixer, accents));
            };
        }

        private static void Keep(string path, string word)
        {
            try { UserListFile.Append(path, word, UserListFile.KeptWordsHeader); }
            catch (IOException) { /* kept until the keyboard closes */ }
        }
    }
}
