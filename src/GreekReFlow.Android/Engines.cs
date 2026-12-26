using GreekFlow.Core;
using GreekFlow.Core.Layouts;
using GreekFlow.Core.SoftKeyboard;

// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Droid
{
    /// <summary>The engine of the chosen mode, loaded once in the background and shared by the service and the selection menu.</summary>
    internal static class Engines
    {
        private static Mode? _mode;
        private static Task<Func<ITypingEngine>>? _loading;

        /// <summary>
        /// Makes an engine for the chosen mode, with the user's settings as they are now. Call on the main thread; the
        /// dictionaries load on another.
        /// </summary>
        public static async Task<ITypingEngine> CreateAsync()
        {
            Mode mode = Settings.Mode;
            if (_loading == null || _loading.IsFaulted || _mode != mode)
            {
                _mode = mode;
                _loading = Task.Run(() => mode == Mode.Greeklish ? LoadGreeklish() : LoadKeyboardFix());
            }
            return (await _loading)();
        }

        private static Func<ITypingEngine> LoadGreeklish()
        {
            GreeklishConverter converter = GreeklishConverter.LoadEmbedded();
            WarmUp(new GreeklishTyping(new KeystrokeProcessor(converter), converter));
            ReleaseLoadingMemory();
            return () =>
            {
                converter.ReplaceKeptWords(Settings.KeptWords);
                KeystrokeProcessor processor = new KeystrokeProcessor(converter)
                {
                    UndoAndKeepWords = Settings.Undo,
                    GreekQuestionMark = Settings.GreekQuestionMark,
                };
                processor.WordKeptAsTyped += word =>
                {
                    converter.KeepAsTyped(word);
                    Settings.KeepWord(word);
                };
                return new GreeklishTyping(processor, converter);
            };
        }

        private static Func<ITypingEngine> LoadKeyboardFix()
        {
            LayoutLexicon lexicon = LayoutLexicon.LoadEmbedded();
            AccentRestorer accents = AccentRestorer.LoadEmbedded();
            WarmUp(new LayoutTyping(new LayoutFixer(lexicon, LayoutTyping.Keyboard), accents));
            ReleaseLoadingMemory();
            return () =>
            {
                LayoutFixer fixer = new LayoutFixer(lexicon, LayoutTyping.Keyboard)
                {
                    SwitchKeyboard = false, // Android doesn't let one app switch another keyboard's language
                    PasswordBoxesAreKnown = true,
                    UndoAndKeepWords = Settings.Undo,
                };
                fixer.ReplaceKeptWords(Settings.KeptWords);
                fixer.WordKeptAsTyped += Settings.KeepWord;
                return new LayoutTyping(fixer, accents);
            };
        }

        /// <summary>The first words take longest, while the code is prepared: get that over with before the user types.</summary>
        private static void WarmUp(ITypingEngine engine)
        {
            for (int i = 0; i < 3; i++) TextFollower.Convert(engine, "Kalimera, ti kaneis; kalhmera file, ηελλο hello Efxaristw! ");
        }

        /// <summary>Loading leaves a lot of garbage behind: hand it back to the system.</summary>
        private static void ReleaseLoadingMemory() => GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
    }
}
