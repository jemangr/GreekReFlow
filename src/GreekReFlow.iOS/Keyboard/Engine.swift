// GreekReFlow for iPhone
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

import Foundation

struct KeyEdit {
    var delete: Int
    var insert: String
    /// Nil: stay.
    var switchToGreek: Bool?
}

/// The shared C# engine (GreekReFlowEngine.xcframework). Its dictionaries load in the background; until then keys are typed as they are.
final class Engine {
    private static let loading = DispatchQueue(label: "engine", qos: .userInitiated)

    func load() {
        guard let words = Bundle.main.path(forResource: "words", ofType: "bin") else { return }
        let options = Settings.engineOptions, kept = Settings.keptWordsPath
        Engine.loading.async { _ = grf_load(options, words, kept) }
    }

    /// Another box, or changed kept words: forget what was typed.
    func reset() {
        Engine.loading.async { grf_reset() }
    }

    func type(_ character: UInt16, before: String, after: String, fast: Bool) -> KeyEdit? {
        call(GRF_CHARACTER, character, before, after, fast)
    }

    func backspace(before: String, after: String, fast: Bool) -> KeyEdit? {
        call(GRF_BACKSPACE, 0, before, after, fast)
    }

    func pause(before: String, after: String) -> KeyEdit? {
        call(GRF_PAUSE, 0, before, after, false)
    }

    private func call(_ key: Int, _ character: UInt16, _ before: String, _ after: String, _ fast: Bool) -> KeyEdit? {
        // As much as the engine looks at.
        let left = Array(before.utf16.suffix(1000)), right = Array(after.utf16.prefix(400))
        var edit = grf_edit()
        guard grf_key(Int32(key), character, left, Int32(left.count), right, Int32(right.count), fast ? 1 : 0, &edit) != 0 else { return nil }
        let insert = withUnsafeBytes(of: edit.insert) { bytes in
            String(decoding: bytes.bindMemory(to: UInt16.self).prefix(Int(edit.insert_length)), as: UTF16.self)
        }
        return KeyEdit(delete: Int(edit.delete_count), insert: insert, switchToGreek: edit.switch_to == 0 ? nil : edit.switch_to == 2)
    }
}
