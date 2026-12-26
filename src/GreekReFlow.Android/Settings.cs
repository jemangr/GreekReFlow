using Android.Content;
using GreekFlow.Core;

// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Droid
{
    internal enum Mode
    {
        /// <summary>Greeklish typed on the English keyboard becomes Greek.</summary>
        Greeklish,
        /// <summary>Words typed with the keyboard on the wrong language are retyped in the right one.</summary>
        KeyboardFix,
    }

    /// <summary>The user's choices and lists, in the app's own private storage.</summary>
    internal static class Settings
    {
        private static readonly ISharedPreferences Store = Application.Context.GetSharedPreferences("settings", FileCreationMode.Private)!;

        /// <summary>Something changed that the running service should pick up.</summary>
        public static event Action? Changed;

        public static bool Enabled { get => Store.GetBoolean("Enabled", true); set => Put("Enabled", value); }

        public static Mode Mode
        {
            get => Store.GetBoolean("KeyboardFix", false) ? Mode.KeyboardFix : Mode.Greeklish;
            set => Put("KeyboardFix", value == Mode.KeyboardFix);
        }

        public static bool FinishOnPause { get => Store.GetBoolean("FinishOnPause", true); set => Put("FinishOnPause", value); }

        /// <summary>Off by default, as on Windows: people often press Backspace twice just to delete.</summary>
        public static bool Undo { get => Store.GetBoolean("Undo", false); set => Put("Undo", value); }

        /// <summary>Off by default: most keyboards correct spelling themselves, and two corrections get in each other's way.</summary>
        public static bool Spelling { get => Store.GetBoolean("Spelling", false); set => Put("Spelling", value); }

        public static bool GreekQuestionMark { get => Store.GetBoolean("GreekQuestionMark", false); set => Put("GreekQuestionMark", value); }

        /// <summary>The app's language: as picked with ΕΛ/EN; until then English on an English phone, Greek on any other.</summary>
        public static bool English
        {
            get => Store.GetBoolean("English", Java.Util.Locale.Default.Language == "en");
            set => Put("English", value);
        }

        public static ICollection<string> ExcludedApps
        {
            get => Store.GetStringSet("ExcludedApps", null) ?? new List<string>();
            set
            {
                Store.Edit()!.PutStringSet("ExcludedApps", value)!.Apply();
                Changed?.Invoke();
            }
        }

        private static readonly string KeptWordsPath = Path.Combine(Application.Context.FilesDir!.AbsolutePath, "kept-words.txt");

        public static List<string> KeptWords
        {
            get
            {
                try { return UserListFile.Read(KeptWordsPath).ToList(); }
                catch (IOException) { return new List<string>(); }
            }
            set
            {
                File.WriteAllLines(KeptWordsPath, value.Prepend(L.KeptWordsHeader));
                Changed?.Invoke();
            }
        }

        public static void KeepWord(string word) => UserListFile.Append(KeptWordsPath, word, L.KeptWordsHeader);

        private static void Put(string name, bool value)
        {
            Store.Edit()!.PutBoolean(name, value)!.Apply();
            Changed?.Invoke();
        }
    }
}
