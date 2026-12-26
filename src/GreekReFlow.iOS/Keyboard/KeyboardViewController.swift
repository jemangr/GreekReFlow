// GreekReFlow for iPhone
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

import UIKit

private final class InputView: UIInputView, UIInputViewAudioFeedback {
    var enableInputClicksWhenVisible: Bool { true }
}

final class KeyboardViewController: UIInputViewController, KeyboardViewDelegate {
    private let engine = Engine()
    private let keys = KeyboardView()
    private let bar = UIView()
    private let onButton = UIButton(type: .system)
    private let modeButton = UIButton(type: .system)
    private let settingsButton = UIButton(type: .system)
    private var panel: SettingsPanel?
    private var height: NSLayoutConstraint?
    private static let barHeight: CGFloat = 38

    private var greek = Settings.greekLetters
    private var shift = false
    private var capsLock = false
    private var accent = false
    private var lastShift = Date.distantPast
    private var lastKey = Date.distantPast
    private var lastSpace = Date.distantPast
    private var pause: Timer?
    private var document: UUID?

    // MARK: Setting up

    override func loadView() {
        view = InputView(frame: .zero, inputViewStyle: .keyboard)
        view.translatesAutoresizingMaskIntoConstraints = false
        (view as? UIInputView)?.allowsSelfSizing = true
    }

    override func viewDidLoad() {
        super.viewDidLoad()
        Settings.register()
        greek = Settings.greekLetters
        engine.load()

        keys.delegate = self
        keys.topInset = Self.barHeight
        for child in [keys, bar] {
            child.translatesAutoresizingMaskIntoConstraints = false
            view.addSubview(child)
        }
        let row = UIStackView(arrangedSubviews: [onButton, modeButton, settingsButton])
        row.translatesAutoresizingMaskIntoConstraints = false
        row.distribution = .equalCentering
        bar.addSubview(row)
        // The keys' view covers the bar too, for the bubbles of the top row; the bar is over it.
        NSLayoutConstraint.activate([
            keys.topAnchor.constraint(equalTo: view.topAnchor),
            keys.bottomAnchor.constraint(equalTo: view.bottomAnchor),
            keys.leadingAnchor.constraint(equalTo: view.leadingAnchor),
            keys.trailingAnchor.constraint(equalTo: view.trailingAnchor),
            bar.topAnchor.constraint(equalTo: view.topAnchor),
            bar.leadingAnchor.constraint(equalTo: view.leadingAnchor),
            bar.trailingAnchor.constraint(equalTo: view.trailingAnchor),
            bar.heightAnchor.constraint(equalToConstant: Self.barHeight),
            row.topAnchor.constraint(equalTo: bar.topAnchor),
            row.bottomAnchor.constraint(equalTo: bar.bottomAnchor),
            row.leadingAnchor.constraint(equalTo: bar.leadingAnchor, constant: 12),
            row.trailingAnchor.constraint(equalTo: bar.trailingAnchor, constant: -12),
        ])

        onButton.accessibilityIdentifier = "on"
        onButton.addAction(UIAction { [weak self] _ in
            Settings.on.toggle()
            self?.engine.reset()
            self?.showBar()
        }, for: .touchUpInside)
        modeButton.accessibilityIdentifier = "mode"
        modeButton.titleLabel?.font = .systemFont(ofSize: 13)
        modeButton.setTitleColor(.secondaryLabel, for: .normal)
        modeButton.addAction(UIAction { [weak self] _ in
            Settings.keyboardFix.toggle()
            self?.settingsChanged()
        }, for: .touchUpInside)
        settingsButton.accessibilityIdentifier = "settings"
        settingsButton.accessibilityLabel = L.settings
        settingsButton.addAction(UIAction { [weak self] _ in self?.togglePanel() }, for: .touchUpInside)
        showBar()
        show(page: greek ? .greek : .english)
    }

    override func viewWillAppear(_ animated: Bool) {
        super.viewWillAppear(animated)
        setHeight()
        startBox()
    }

    override func viewDidAppear(_ animated: Bool) {
        super.viewDidAppear(animated)
        startBox() // only now is the globe key's need known for certain
    }

    override func viewWillDisappear(_ animated: Bool) {
        super.viewWillDisappear(animated)
        pause?.invalidate()
        keys.cancelPresses()
    }

    override func viewWillTransition(to size: CGSize, with coordinator: UIViewControllerTransitionCoordinator) {
        super.viewWillTransition(to: size, with: coordinator)
        coordinator.animate { _ in self.setHeight() }
    }

    private func setHeight() {
        let screen = view.window?.windowScene?.screen.bounds ?? UIScreen.main.bounds
        let wanted = Self.barHeight + (screen.width > screen.height ? 164 : 218)
        if let height { height.constant = wanted; return }
        let constraint = view.heightAnchor.constraint(equalToConstant: wanted)
        constraint.priority = UILayoutPriority(999)
        constraint.isActive = true
        height = constraint
    }

    /// The keyboard came up, or another box has the caret.
    private func startBox() {
        document = textDocumentProxy.documentIdentifier
        engine.reset()
        lastKey = .distantPast
        let dark = textDocumentProxy.keyboardAppearance == .dark
        view.overrideUserInterfaceStyle = dark ? .dark : .unspecified
        capsLock = false
        accent = false
        switch textDocumentProxy.keyboardType {
        case .numberPad, .decimalPad, .numbersAndPunctuation, .asciiCapableNumberPad: show(page: .numbers)
        case .emailAddress, .URL: show(page: .english)
        default: show(page: greek ? .greek : .english)
        }
        capitalize()
    }

    // MARK: Changes by the app

    override func textDidChange(_ textInput: UITextInput?) {
        super.textDidChange(textInput)
        if document != textDocumentProxy.documentIdentifier { startBox(); return }
        // Our own keys end up here too, some moments later.
        if Date().timeIntervalSince(lastKey) > 0.3 { capitalize() }
    }

    // MARK: Keys

    func press(_ kind: KeyKind) {
        pause?.invalidate()
        switch kind {
        case .character(let character):
            var text = character
            if accent { text = Layout.accented(character) ?? character }
            type(shift ? text.uppercased() : text)
        case .accent:
            accent.toggle()
            refresh()
        case .space:
            space()
        case .enter:
            type("\n")
        case .backspace:
            backspace()
            capitalize()
        case .shift:
            let again = Date().timeIntervalSince(lastShift) < 0.35
            lastShift = again ? .distantPast : Date()
            if again { capsLock = true; shift = true } else { shift = capsLock ? false : !shift; capsLock = false }
            refresh()
        case .language:
            setGreek(!greek)
            show(page: greek ? .greek : .english)
        case .page(let page):
            show(page: page == .numbers || page == .symbols ? page : greek ? .greek : .english)
        case .globe:
            break
        }
    }

    func choose(_ character: String) { type(character) }

    func globe(_ view: UIView, with event: UIEvent) { handleInputModeList(from: view, with: event) }

    func moveCaret(by offset: Int) {
        pause?.invalidate()
        textDocumentProxy.adjustTextPosition(byCharacterOffset: offset)
        lastKey = .distantPast
    }

    private func type(_ text: String) {
        accent = false
        insert(text)
        // One mark, then back to the letters, as on the iPhone's own keyboard.
        if keys.page == .numbers || keys.page == .symbols, text == "\n" || text == "'" { show(page: greek ? .greek : .english) }
        capitalize()
        if Settings.finishOnPause, fixes, text.last?.isLetter ?? false {
            pause = Timer.scheduledTimer(withTimeInterval: 0.9, repeats: false) { [weak self] _ in self?.finishWord() }
        }
    }

    private func space() {
        let before = textDocumentProxy.documentContextBeforeInput ?? ""
        let twice = Date().timeIntervalSince(lastSpace) < 0.7 && lastSpace >= lastKey
        if twice, before.hasSuffix(" "), let last = before.dropLast().last, last.isLetter || last.isNumber {
            backspace()
            insert(".")
            insert(" ")
            lastSpace = .distantPast
        } else {
            insert(" ")
            lastSpace = lastKey
        }
        accent = false
        if keys.page == .numbers || keys.page == .symbols { show(page: greek ? .greek : .english) }
        capitalize()
    }

    private func insert(_ text: String) {
        for unit in text.utf16 {
            let edit = fixes ? engine.type(unit, before: before, after: after, fast: isFast) : nil
            apply(edit ?? KeyEdit(delete: 0, insert: String(utf16CodeUnits: [unit], count: 1)))
        }
        lastKey = Date()
    }

    private func backspace() {
        apply(fixes ? engine.backspace(before: before, after: after, fast: isFast) ?? KeyEdit(delete: 1, insert: "") : KeyEdit(delete: 1, insert: ""))
        lastKey = Date()
    }

    private func finishWord() {
        guard fixes, let edit = engine.pause(before: before, after: after) else { return }
        apply(edit)
    }

    private func apply(_ edit: KeyEdit) {
        for _ in 0..<edit.delete { textDocumentProxy.deleteBackward() }
        // A new line on its own is the return key, which in some boxes sends or searches.
        if edit.insert.count > 1, edit.insert.last == "\n" {
            textDocumentProxy.insertText(String(edit.insert.dropLast()))
            textDocumentProxy.insertText("\n")
        } else if !edit.insert.isEmpty {
            textDocumentProxy.insertText(edit.insert)
        }
        if let greek = edit.switchToGreek, greek != self.greek {
            setGreek(greek)
            if keys.page == .greek || keys.page == .english { show(page: greek ? .greek : .english) }
        }
    }

    private var before: String { textDocumentProxy.documentContextBeforeInput ?? "" }
    private var after: String { textDocumentProxy.documentContextAfterInput ?? "" }
    private var isFast: Bool { Date().timeIntervalSince(lastKey) < 0.3 }

    /// Addresses, user names and codes are left as typed.
    private var fixes: Bool {
        guard Settings.on else { return false }
        switch textDocumentProxy.keyboardType {
        case .emailAddress, .URL, .asciiCapableNumberPad, .numberPad, .decimalPad, .phonePad: return false
        default: break
        }
        guard let content = textDocumentProxy.textContentType ?? nil else { return true }
        return ![.username, .emailAddress, .URL, .password, .newPassword, .oneTimeCode].contains(content)
    }

    private func setGreek(_ greek: Bool) {
        self.greek = greek
        Settings.greekLetters = greek
    }

    // MARK: What is shown

    private func show(page: Page) {
        accent = false
        keys.show(page: page, globe: needsInputModeSwitchKey)
        refresh()
    }

    private func refresh() {
        let (text, icon) = enterKey
        keys.update(shift: shift, capsLock: capsLock, accent: accent, greek: greek, enter: text, enterIcon: icon)
    }

    private var enterKey: (String, String?) {
        switch textDocumentProxy.returnKeyType {
        case .go: return ("", "arrow.right")
        case .search, .google, .yahoo: return ("", "magnifyingglass")
        case .send: return ("", "paperplane.fill")
        case .next, .continue: return ("", "arrow.right.to.line")
        case .done: return (L.done, nil)
        default: return ("", "return")
        }
    }

    /// Shift goes down by itself at the start of a sentence, where the box wants it, and up after a letter.
    private func capitalize() {
        if !capsLock {
            switch textDocumentProxy.autocapitalizationType ?? .sentences {
            case .none: shift = false
            case .allCharacters: shift = true
            case .words: shift = before.last.map { $0.isWhitespace } ?? true
            default: shift = startsSentence(before)
            }
        }
        refresh()
    }

    private func startsSentence(_ text: String) -> Bool {
        guard let last = text.last else { return true }
        if last.isNewline { return true }
        guard last.isWhitespace, let mark = text.last(where: { !$0.isWhitespace }) else { return last.isWhitespace }
        if ".!?".contains(mark) { return true }
        // The Greek question mark, after a Greek word.
        guard mark == ";", let letter = text.last(where: { $0.isLetter }) else { return false }
        return ("\u{0370}"..."\u{03FF}").contains(letter)
    }

    private func showBar() {
        onButton.setImage(UIImage(systemName: Settings.on ? "checkmark.circle.fill" : "pause.circle"), for: .normal)
        onButton.tintColor = Settings.on ? .systemBlue : .secondaryLabel
        onButton.accessibilityLabel = Settings.on ? L.on : L.off
        modeButton.setTitle(!Settings.on ? L.off : Settings.keyboardFix ? L.keyboardFix : L.greeklish, for: .normal)
        settingsButton.setImage(UIImage(systemName: panel == nil ? "gearshape" : "keyboard"), for: .normal)
        settingsButton.tintColor = .secondaryLabel
    }

    private func settingsChanged() {
        engine.load()
        showBar()
    }

    private func togglePanel() {
        if let panel {
            panel.removeFromSuperview()
            self.panel = nil
            keys.isHidden = false
        } else {
            let panel = SettingsPanel()
            panel.onChange = { [weak self] in self?.settingsChanged() }
            panel.onForgetWords = { [weak self] in
                try? FileManager.default.removeItem(atPath: Settings.keptWordsPath)
                self?.engine.reset()
            }
            panel.translatesAutoresizingMaskIntoConstraints = false
            view.addSubview(panel)
            NSLayoutConstraint.activate([
                panel.topAnchor.constraint(equalTo: bar.bottomAnchor),
                panel.bottomAnchor.constraint(equalTo: view.bottomAnchor),
                panel.leadingAnchor.constraint(equalTo: view.leadingAnchor),
                panel.trailingAnchor.constraint(equalTo: view.trailingAnchor),
            ])
            self.panel = panel
            keys.isHidden = true
        }
        showBar()
    }
}
