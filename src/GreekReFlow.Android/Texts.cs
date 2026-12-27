// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Droid
{
    /// <summary>Every word the app shows, in Greek and English (the service's description is in Resources/values).</summary>
    internal static class L
    {
        private static string T(string greek, string english) => Settings.English ? english : greek;

        public static string Loading => T("Φόρτωση…", "Loading…");
        public static string StatusOn => T("Ενεργό", "On");
        public static string StatusPaused => T("Σε παύση", "Paused");
        public static string StatusNeedsPermission => T("Χρειάζεται ενεργοποίηση", "Needs to be turned on");
        public static string StatusOnDetail => T("Διορθώνει ό,τι γράφετε, σε κάθε εφαρμογή, με το πληκτρολόγιο που ήδη έχετε.\n\nΔεν διορθώνει σε κάποια εφαρμογή; Αν ήταν ήδη ανοιχτή όταν ενεργοποιήσατε ή ενημερώσατε το GreekReFlow, κλείστε την τελείως και ανοίξτε την ξανά.", "Fixing what you type, in every app, with the keyboard you already have.\n\nNot working in an app? If it was already open when you turned on or updated GreekReFlow, close it completely and open it again.");
        public static string StatusPausedDetail => T("Δεν διορθώνει τίποτα.", "Not fixing anything.");

        public static string SetupWhy => T(
            "Για να διορθώνει μέσα στις άλλες εφαρμογές, το GreekReFlow χρειάζεται την άδεια Προσβασιμότητας του Android. Με αυτήν βλέπει και αλλάζει το κείμενο που γράφετε, εκτός από τα πεδία κωδικών.\n\nΗ εφαρμογή δεν έχει πρόσβαση στο internet: ό,τι γράφετε δεν φεύγει από το κινητό και δεν αποθηκεύεται.",
            "To fix words inside other apps, GreekReFlow needs Android's Accessibility permission. With it, it sees and changes the text you type, except in password boxes.\n\nThe app has no internet access: what you type never leaves the phone and is not stored.");
        public static string SetupStep => T("Πατήστε το κουμπί, βρείτε το GreekReFlow (ίσως μέσα στις «Εγκατεστημένες εφαρμογές») και ανοίξτε το.", "Tap the button, find GreekReFlow (perhaps under “Downloaded apps”) and turn it on.");
        public static string SetupOpen => T("Συμφωνώ, άνοιγμα ρυθμίσεων", "I agree, open settings");
        public static string SetupRestricted => T(
            "Αν το Android γράψει «Περιορισμένη ρύθμιση» (συμβαίνει σε εφαρμογές εκτός Play Store): ανοίξτε τις πληροφορίες εφαρμογής, πατήστε ⋮ πάνω δεξιά → «Να επιτρέπονται οι περιορισμένες ρυθμίσεις», και ξαναδοκιμάστε.",
            "If Android says “Restricted setting” (it does for apps from outside the Play Store): open the app info, tap ⋮ at the top right → “Allow restricted settings”, and try again.");
        public static string SetupAppInfo => T("Πληροφορίες εφαρμογής", "App info");

        public static string TryHeading => T("ΔΟΚΙΜΑΣΤΕ ΕΔΩ", "TRY IT HERE");
        public static string TryHintGreeklish => T("Γράψτε: kalimera, ti kaneis", "Type: kalimera, ti kaneis");
        public static string TryHintKeyboard => T("Γράψτε: ηελλο ή kalhmera", "Type: ηελλο or kalhmera");
        public static string TryHintBoth => T("Γράψτε: kalimera, kalhmera ή ηελλο", "Type: kalimera, kalhmera or ηελλο");

        public static string ModeHeading => T("ΤΙ ΔΙΟΡΘΩΝΕΙ", "WHAT IT FIXES");
        public static string ModeGreeklish => T("Greeklish → Ελληνικά", "Greeklish → Greek");
        public static string ModeGreeklishDetail => T("Με αγγλικό πληκτρολόγιο: kalimera → καλημέρα", "On the English keyboard: kalimera → καλημέρα");
        public static string ModeKeyboardFix => T("Διόρθωση γλώσσας πληκτρολογίου", "Fix the keyboard language");
        public static string ModeKeyboardFixDetail => T("kalhmera → καλημέρα, ηελλο → hello", "kalhmera → καλημέρα, ηελλο → hello");

        public static string OptionsHeading => T("ΕΠΙΛΟΓΕΣ", "OPTIONS");
        public static string FinishOnPause => T("Διόρθωση και χωρίς κενό", "Fix without a space too");
        public static string FinishOnPauseDetail => T("Αν σταματήσετε για λίγο, διορθώνεται και η τελευταία λέξη, πριν πατήσετε αποστολή.", "When you stop for a moment, the last word is fixed too, before you tap send.");
        public static string Undo => T("Αναίρεση με δύο ⌫", "Undo with ⌫ twice");
        public static string UndoDetail => T("Αμέσως μετά από διόρθωση: επιστρέφει ό,τι γράψατε, και η λέξη δεν αλλάζει ξανά.", "Right after a fix: brings back what you typed, and that word is left alone from then on.");
        public static string QuestionMark => T("Ελληνικό ερωτηματικό: το ? γίνεται ;", "Greek question mark: ? becomes ;");
        public static string QuestionMarkDetail => T("Μετά από λέξη που έγινε ελληνική (μόνο στα Greeklish).", "After a word that became Greek (Greeklish only).");

        public static string ListsHeading => T("ΟΙ ΛΙΣΤΕΣ ΣΑΣ", "YOUR LISTS");
        public static string KeptWords => T("Λέξεις που δεν αλλάζουν", "Words kept as typed");
        public static string KeptWordsHint => T("Μία λέξη σε κάθε γραμμή", "One word per line");
        public static string KeptWordsHeader => T("# Λέξεις που το GreekReFlow αφήνει όπως είναι, μία σε κάθε γραμμή.", "# Words GreekReFlow leaves as typed, one per line.");
        public static string ExcludedApps => T("Εφαρμογές χωρίς διόρθωση", "Apps where it's off");
        public static string Save => T("Αποθήκευση", "Save");
        public static string Cancel => T("Άκυρο", "Cancel");

        public static string UpdateHeading => T("ΕΝΗΜΕΡΩΣΗ", "UPDATE");
        public static string Update => T("Λήψη της τελευταίας έκδοσης", "Download the latest version");
        public static string UpdateDetail(string version) => T(
            $"Έχετε την {version}. Κατεβαίνει με τον browser σας, γιατί η εφαρμογή δεν έχει πρόσβαση στο internet. Μετά ανοίξτε το αρχείο: μπαίνει πάνω από την παλιά έκδοση και οι ρυθμίσεις σας μένουν.",
            $"You have {version}. Your browser downloads it, because the app has no internet access. Then open the file: it installs over the old version and your settings stay.");
        public static string NoBrowser => T("Δεν βρέθηκε browser. Η λήψη είναι εδώ: ", "No browser found. The download is here: ");

        public static string TipsHeading => T("ΚΑΛΟ ΝΑ ΞΕΡΕΤΕ", "GOOD TO KNOW");
        public static string Tips => T(
            "• Γρήγορη παύση: προσθέστε το πλακίδιο GreekReFlow στις γρήγορες ρυθμίσεις (σύρετε από πάνω → μολύβι).\n\n• Ήδη γραμμένο κείμενο: επιλέξτε το και πατήστε GreekReFlow στο μενού (ίσως μέσα στο ⋮).\n\n• Αν το πληκτρολόγιο «διορθώνει» τα Greeklish σε αγγλικές λέξεις, κλείστε την αυτόματη διόρθωση στις ρυθμίσεις του.\n\n• Κωδικοί, e-mail και διευθύνσεις web μένουν όπως είναι.",
            "• Quick pause: add the GreekReFlow tile to Quick Settings (swipe down from the top → pencil).\n\n• Text already typed: select it and tap GreekReFlow in the menu (perhaps under ⋮).\n\n• If your keyboard “corrects” Greeklish to English words, turn off auto-correction in its settings.\n\n• Passwords, e-mail and web addresses are left as typed.");

        public static string About(string version) => T(
            $"GreekReFlow {version} για Android. Βασίζεται εξ ολοκλήρου στον κώδικα του GreekReFlow (Joji228) και του GreekFlow του Efstathios Tsasakos. Ελεύθερο λογισμικό, GPLv3.",
            $"GreekReFlow {version} for Android. Built entirely on the code of GreekReFlow (Joji228) and of GreekFlow by Efstathios Tsasakos. Free software, GPLv3.");

        public static string Copied => T("Αντιγράφηκε: ", "Copied: ");
        public static string LoadFailed => T("Δεν φορτώθηκαν τα λεξικά: ", "The dictionaries couldn't be loaded: ");
    }
}
