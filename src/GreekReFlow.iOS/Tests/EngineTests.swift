// GreekReFlow for iPhone
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

import XCTest

/// The engine on an iPhone gives what it gives elsewhere: capitals and accents come from the system there.
final class EngineTests: XCTestCase {
    func testGreeklish() throws { try check("expected-greeklish", options: 0) }

    func testKeyboardFix() throws { try check("expected-keyboard", options: Int32(GRF_KEYBOARD_FIX)) }

    private func check(_ name: String, options: Int32) throws {
        let bundle = Bundle(for: EngineTests.self)
        let words = try XCTUnwrap(bundle.path(forResource: "words", ofType: "bin"))
        let kept = NSTemporaryDirectory() + "kept-\(UUID().uuidString).txt"
        let start = Date()
        XCTAssertEqual(grf_load(options, words, kept), 0)
        print("GRF \(name) loaded in \(Int(Date().timeIntervalSince(start) * 1000)) ms")

        let expected = try String(contentsOf: XCTUnwrap(bundle.url(forResource: name, withExtension: "tsv")), encoding: .utf8)
        var lines = 0, wrong: [String] = [], keys = 0
        var slowest = 0.0
        let typing = Date()
        for line in expected.split(separator: "\n") {
            let parts = line.components(separatedBy: "\t")
            grf_reset()
            var text: [UInt16] = []
            for unit in parts[0].utf16 {
                var edit = grf_edit()
                let began = Date()
                XCTAssertEqual(grf_key(Int32(GRF_CHARACTER), unit, text, Int32(text.count), [], 0, 0, &edit), 1)
                slowest = max(slowest, Date().timeIntervalSince(began))
                text.removeLast(Int(edit.delete_count))
                withUnsafeBytes(of: edit.insert) { text += $0.bindMemory(to: UInt16.self).prefix(Int(edit.insert_length)) }
                keys += 1
            }
            lines += 1
            let result = String(decoding: text, as: UTF16.self)
            if Array(result.utf16) != Array(parts[1].utf16) { wrong.append("\(parts[0]): \(result), not \(parts[1])") }
        }
        print("GRF \(name) \(lines) lines, \(wrong.count) wrong, \(Date().timeIntervalSince(typing) * 1000 / Double(keys)) ms a key, slowest \(slowest * 1000) ms")
        XCTAssertGreaterThan(lines, 1000)
        XCTAssertEqual(wrong.prefix(20), [])
    }
}
