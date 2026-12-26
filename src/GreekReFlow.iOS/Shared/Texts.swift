// GreekReFlow for iPhone
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

import Foundation

/// Every word the app and the keyboard show, in Greek and English.
enum L {
    /// English on an English phone, Greek on any other.
    static let english = Locale.preferredLanguages.first?.hasPrefix("en") ?? false

    private static func t(_ greek: String, _ english: String) -> String { L.english ? english : greek }

    static let space = t("κενό", "space")
    static let on = t("Διόρθωση ενεργή", "Fixing is on")
    static let off = t("Διόρθωση σε παύση", "Fixing is paused")
    static let settings = t("Ρυθμίσεις", "Settings")
    static let done = t("Τέλος", "Done")

    static let greeklish = "Greeklish → Ελληνικά"
    static let keyboardFix = t("Διόρθωση γλώσσας", "Language fix")
    static let greeklishDetail = "kalimera → καλημέρα"
    static let keyboardFixDetail = "kalhmera → καλημέρα, ηελλο → hello"
    static let finishOnPause = t("Διόρθωση και χωρίς κενό", "Fix without a space too")
    static let finishOnPauseDetail = t("Αν σταματήσετε για λίγο, διορθώνεται και η τελευταία λέξη.", "When you stop for a moment, the last word is fixed too.")
    static let undo = t("Αναίρεση με δύο ⌫", "Undo with ⌫ twice")
    static let undoDetail = t("Αμέσως μετά από διόρθωση: επιστρέφει ό,τι γράψατε, και η λέξη δεν αλλάζει ξανά.", "Right after a fix: brings back what you typed, and that word is left alone from then on.")
    static let questionMark = t("Το ? γίνεται ;", "? becomes ;")
    static let questionMarkDetail = t("Μετά από λέξη που έγινε ελληνική (μόνο στα Greeklish).", "After a word that became Greek (Greeklish only).")
    static let forgetWords = t("Να διορθώνονται ξανά όλες οι λέξεις", "Fix every word again")
    static let forgetWordsDetail = t("Ξεχνά τις λέξεις που κρατήσατε με την αναίρεση.", "Forgets the words you kept with undo.")

    static let setupTitle = t("Ενεργοποίηση", "Turn it on")
    static let setupSteps = [
        t("Πατήστε το κουμπί πιο κάτω.", "Tap the button below."),
        t("Πληκτρολόγια → ανοίξτε το GreekReFlow.", "Keyboards → turn on GreekReFlow."),
        t("Εκεί που γράφετε, κρατήστε πατημένο το 🌐 και διαλέξτε GreekReFlow.", "Where you type, hold 🌐 and pick GreekReFlow."),
    ]
    static let setupOther = t("Αν δεν δείτε «Πληκτρολόγια»: Ρυθμίσεις → Γενικά → Πληκτρολόγιο → Πληκτρολόγια → Προσθήκη νέου πληκτρολογίου.", "If you don't see “Keyboards”: Settings → General → Keyboard → Keyboards → Add New Keyboard.")
    static let openSettings = t("Άνοιγμα ρυθμίσεων", "Open Settings")
    static let tryTitle = t("Δοκιμάστε εδώ", "Try it here")
    static let tryHint = t("Γράψτε: kalimera, ti kaneis", "Type: kalimera, ti kaneis")
    static let privacyTitle = t("Ιδιωτικότητα", "Privacy")
    static let privacy = t(
        "Το πληκτρολόγιο δεν ζητά «Πλήρη πρόσβαση», οπότε το ίδιο το iPhone δεν το αφήνει να στείλει πουθενά ό,τι γράφετε. Στους κωδικούς το iPhone δείχνει το δικό του πληκτρολόγιο.",
        "The keyboard doesn't ask for “Full Access”, so the iPhone itself keeps it from sending what you type anywhere. For passwords the iPhone shows its own keyboard.")
    static let about = t(
        "Βασίζεται στον κώδικα του GreekReFlow (Joji228) και του GreekFlow του Efstathios Tsasakos. Ελεύθερο λογισμικό, GPLv3.",
        "Built on the code of GreekReFlow (Joji228) and of GreekFlow by Efstathios Tsasakos. Free software, GPLv3.")
}
