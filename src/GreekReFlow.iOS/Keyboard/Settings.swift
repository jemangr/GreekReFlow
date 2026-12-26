// GreekReFlow for iPhone
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

import Foundation

/// The user's choices, in the keyboard's own private storage (sharing it with the app would need full access).
enum Settings {
    private static let store = UserDefaults.standard

    static func register() {
        store.register(defaults: ["on": true, "finishOnPause": true])
    }

    static var on: Bool { get { store.bool(forKey: "on") } set { store.set(newValue, forKey: "on") } }
    static var keyboardFix: Bool { get { store.bool(forKey: "keyboardFix") } set { store.set(newValue, forKey: "keyboardFix") } }
    static var finishOnPause: Bool { get { store.bool(forKey: "finishOnPause") } set { store.set(newValue, forKey: "finishOnPause") } }
    static var undo: Bool { get { store.bool(forKey: "undo") } set { store.set(newValue, forKey: "undo") } }
    static var greekQuestionMark: Bool { get { store.bool(forKey: "greekQuestionMark") } set { store.set(newValue, forKey: "greekQuestionMark") } }
    /// The keyboard's language when it was last used.
    static var greekLetters: Bool { get { store.bool(forKey: "greekLetters") } set { store.set(newValue, forKey: "greekLetters") } }

    static var engineOptions: Int32 {
        var options = 0
        if keyboardFix { options |= GRF_KEYBOARD_FIX }
        if undo { options |= GRF_UNDO }
        if greekQuestionMark { options |= GRF_GREEK_QUESTION_MARK }
        return Int32(options)
    }

    static let keptWordsPath: String = {
        let folder = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        return folder.appendingPathComponent("kept-words.txt").path
    }()
}
