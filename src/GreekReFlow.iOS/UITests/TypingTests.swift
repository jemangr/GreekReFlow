// GreekReFlow for iPhone
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

import XCTest

/// Types on the keyboard in the app's own box. tools/ios/test.sh turns the keyboard on in the simulator first.
final class TypingTests: XCTestCase {
    private let app = XCUIApplication()

    override func setUp() {
        continueAfterFailure = false
        app.launch()
        // Right after the simulator starts, the first tap may not bring up the keyboard.
        for _ in 0..<3 where !app.buttons["settings"].exists {
            app.descendants(matching: .any)["try"].firstMatch.tap()
            _ = app.buttons["settings"].waitForExistence(timeout: 15)
        }
        XCTAssertTrue(app.buttons["settings"].exists, app.debugDescription)
        // A test that failed half-way may have left it on Greek letters or in the other mode.
        if !app.buttons["mode"].label.hasPrefix("Greeklish") { app.buttons["mode"].tap() }
        if key("language: ΕΛ").exists { key("language: ΕΛ").tap() }
        sleep(2) // the dictionaries
    }

    func testTyping() {
        shot("keyboard")
        type("kalimera, ti kaneis ")
        expect("Καλημέρα, τι κάνεις ")
        shot("greeklish")

        type("exw ena meeting ")
        expect("Καλημέρα, τι κάνεις έχω ένα meeting ")

        // The last word, without a space.
        type("shmera")
        expect("Καλημέρα, τι κάνεις έχω ένα meeting σήμερα")

        // Two spaces.
        key("space").doubleTap()
        type("nai ")
        expect("Καλημέρα, τι κάνεις έχω ένα meeting σήμερα. Ναι ")
    }

    func testOtherModeAndGreekLetters() {
        app.buttons["mode"].tap()
        sleep(2)
        type("kalhmera ")
        expect("Καλημέρα ")
        // The keyboard has gone to Greek by itself.
        XCTAssertTrue(key("η").waitForExistence(timeout: 5), app.debugDescription)
        shot("greek")
        type("ηελλο ")
        expect("Καλημέρα hello ")
        XCTAssertTrue(key("h").waitForExistence(timeout: 5))

        app.buttons["mode"].tap()
        key("language: EN").tap()
        key("accent", "τόνος").tap()
        type("αλλο ")
        expect("Καλημέρα hello άλλο ")

        app.buttons["settings"].tap()
        sleep(1)
        shot("settings")
        app.buttons["settings"].tap()
        key("language: ΕΛ").tap()
    }

    private func key(_ names: String...) -> XCUIElement {
        app.descendants(matching: .any).matching(NSPredicate(format: "label IN %@ AND identifier == ''", names)).firstMatch
    }

    private func type(_ text: String) {
        for character in text {
            switch character {
            case " ": key("space").tap()
            case ",":
                key("123").tap()
                key(",").tap()
                key("letters").tap()
            default: key(String(character), String(character).uppercased()).tap()
            }
        }
    }

    private func expect(_ text: String, line: UInt = #line) {
        let box = app.descendants(matching: .any)["try"].firstMatch
        let shown = expectation(for: NSPredicate(format: "value == %@", text), evaluatedWith: box)
        if XCTWaiter.wait(for: [shown], timeout: 5) != .completed {
            shot("failed")
            XCTFail("The box has: \(box.value ?? "nothing"), not: \(text)", line: line)
        }
    }

    private func shot(_ name: String) {
        let attachment = XCTAttachment(screenshot: XCUIScreen.main.screenshot())
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)
        if let folder = ProcessInfo.processInfo.environment["SHOTS"] {
            try? XCUIScreen.main.screenshot().pngRepresentation.write(to: URL(fileURLWithPath: folder).appendingPathComponent(name + ".png"))
        }
    }
}
