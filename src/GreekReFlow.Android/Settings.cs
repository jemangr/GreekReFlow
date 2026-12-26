using Android.Content;
using GreekFlow.Core;

// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Droid
{
    /// <summary>The user's choices and lists, in the app's own private storage.</summary>
    internal static class Settings
    {
        private static readonly ISharedPreferences Store = Application.Context.GetSharedPreferences("settings", FileCreationMode.Private)!;

        /// <summary>Something changed that the running service should pick up.</summary>
        public static event Action? Changed;

        public static bool Enabled { get => Store.GetBoolean("Enabled", true); set => Put("Enabled", value); }

        /// <summary>Greeklish typed on the English keyboard becomes Greek.</summary>
        public static bool Greeklish { get => Store.GetBoolean("Greeklish", true); set => Put("Greeklish", value); }

        /// <summary>
        /// Words typed with the keyboard on the wrong language are retyped in the right one. Not stored as "KeyboardFix":
        /// up to 1.3.3.2 that chose it instead of Greeklish, and now both are on unless turned off.
        /// </summary>
        public static bool KeyboardFix { get => Store.GetBoolean("WrongKeyboard", true); set => Put("WrongKeyboard", value); }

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
