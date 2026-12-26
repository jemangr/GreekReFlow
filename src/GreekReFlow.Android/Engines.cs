using GreekFlow.Core;
using GreekFlow.Core.Layouts;
using GreekFlow.Core.SoftKeyboard;
using GreekFlow.Core.Spelling;

// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Droid
{
    /// <summary>The engine for what the user turned on, loaded once in the background and shared by the service and the selection menu.</summary>
    internal static class Engines
    {
        private static Task<GreeklishConverter>? _loadingGreeklish;
        private static Task<(LayoutLexicon Lexicon, AccentRestorer Accents)>? _loadingKeyboardFix;
        private static Task<SpellingCorrector>? _loadingSpelling;

        /// <summary>
        /// Makes an engine for what is turned on, with the user's settings as they are now. Call on the main thread; the
        /// dictionaries load on another.
        /// </summary>
        public static async Task<ITypingEngine> CreateAsync()
        {
            Task<GreeklishConverter>? greeklish = Load(ref _loadingGreeklish, Settings.Greeklish, LoadGreeklish);
            Task<(LayoutLexicon Lexicon, AccentRestorer Accents)>? keyboardFix = Load(ref _loadingKeyboardFix, Settings.KeyboardFix, LoadKeyboardFix);
            Task<SpellingCorrector>? spelling = Load(ref _loadingSpelling, Settings.Spelling, LoadSpelling);
            GreeklishConverter? converter = greeklish == null ? null : await greeklish;
            (LayoutLexicon Lexicon, AccentRestorer Accents)? layouts = keyboardFix == null ? null : await keyboardFix;
            SpellingCorrector? corrector = spelling == null ? null : await spelling;

            Action<string>? keep = null; // tells the engines to leave a word alone
            GreeklishTyping? greeklishTyping = converter == null ? null : Greeklish(converter, word => keep?.Invoke(word));
            if (converter != null) keep += converter.KeepAsTyped;
            LayoutTyping? layoutTyping = null;
            if (layouts is var (lexicon, accents))
            {
                LayoutFixer fixer = Fixer(lexicon);
                fixer.WordKeptAsTyped += word => { Settings.KeepWord(word); keep?.Invoke(word); };
                keep += fixer.KeepAsTyped;
                layoutTyping = new LayoutTyping(fixer, accents);
            }

            ITypingEngine engine = greeklishTyping != null && layoutTyping != null ? new BothTyping(greeklishTyping, converter!, layoutTyping)
                : greeklishTyping ?? layoutTyping ?? (ITypingEngine)new NoTyping();
            if (corrector == null) return engine;
            SpellingTyping spellingTyping = new SpellingTyping(engine, corrector, Settings.KeptWords);
            spellingTyping.WordKeptAsTyped += word => { Settings.KeepWord(word); keep?.Invoke(word); };
            return spellingTyping;
        }

        /// <summary>Starts loading what is turned on, unless that was done, and lets go of what isn't.</summary>
        private static Task<T>? Load<T>(ref Task<T>? loading, bool on, Func<T> load) =>
            loading = !on ? null : loading is { IsFaulted: false } ? loading : Task.Run(load);

        private static SpellingCorrector LoadSpelling()
        {
            SpellingCorrector corrector = SpellingCorrector.LoadEmbedded();
            for (int i = 0; i < 30; i++) corrector.Correct("καληέμρα"); // as in WarmUp
            ReleaseLoadingMemory();
            return corrector;
        }

        private static GreeklishConverter LoadGreeklish()
        {
            GreeklishConverter converter = GreeklishConverter.LoadEmbedded();
            WarmUp(new GreeklishTyping(new KeystrokeProcessor(converter), converter));
            ReleaseLoadingMemory();
            return converter;
        }

        private static GreeklishTyping Greeklish(GreeklishConverter converter, Action<string> keep)
        {
            converter.ReplaceKeptWords(Settings.KeptWords);
            KeystrokeProcessor processor = new KeystrokeProcessor(converter)
            {
                UndoAndKeepWords = Settings.Undo,
                GreekQuestionMark = Settings.GreekQuestionMark,
            };
            processor.WordKeptAsTyped += word =>
            {
                Settings.KeepWord(word);
                keep(word);
            };
            return new GreeklishTyping(processor, converter);
        }

        private static (LayoutLexicon, AccentRestorer) LoadKeyboardFix()
        {
            LayoutLexicon lexicon = LayoutLexicon.LoadEmbedded();
            AccentRestorer accents = AccentRestorer.LoadEmbedded();
            WarmUp(new LayoutTyping(new LayoutFixer(lexicon, LayoutTyping.Keyboard), accents));
            ReleaseLoadingMemory();
            return (lexicon, accents);
        }

        private static LayoutFixer Fixer(LayoutLexicon lexicon)
        {
            LayoutFixer fixer = new LayoutFixer(lexicon, LayoutTyping.Keyboard)
            {
                SwitchKeyboard = false, // Android doesn't let one app switch another keyboard's language
                PasswordBoxesAreKnown = true,
                UndoAndKeepWords = Settings.Undo,
            };
            fixer.ReplaceKeptWords(Settings.KeptWords);
            return fixer;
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
