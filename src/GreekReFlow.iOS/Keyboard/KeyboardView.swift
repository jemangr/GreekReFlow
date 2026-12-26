// GreekReFlow for iPhone
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

import UIKit

protocol KeyboardViewDelegate: AnyObject {
    func press(_ kind: KeyKind)
    func choose(_ character: String)
    func moveCaret(by offset: Int)
    func globe(_ view: UIView, with event: UIEvent)
}

private enum Colors {
    static func dynamic(_ light: UIColor, _ dark: UIColor) -> UIColor {
        UIColor { $0.userInterfaceStyle == .dark ? dark : light }
    }
    static let key = dynamic(.white, UIColor(white: 0.42, alpha: 1))
    static let special = dynamic(UIColor(red: 0.67, green: 0.69, blue: 0.73, alpha: 1), UIColor(white: 0.27, alpha: 1))
    static let shadow = dynamic(UIColor(white: 0, alpha: 0.3), UIColor(white: 0, alpha: 0.5))
}

/// One key as it looks. The touches go to the keyboard, so that none falls between two keys.
final class KeyView: UIView {
    let key: Key
    private let label = UILabel()
    private let icon = UIImageView()
    var lit = false { didSet { restyle() } }
    var pressed = false { didSet { restyle() } }
    var onActivate: (() -> Void)?

    init(key: Key) {
        self.key = key
        super.init(frame: .zero)
        isUserInteractionEnabled = false
        layer.cornerRadius = 5
        layer.shadowOffset = CGSize(width: 0, height: 1)
        layer.shadowOpacity = 1
        layer.shadowRadius = 0
        label.textAlignment = .center
        label.adjustsFontSizeToFitWidth = true
        label.minimumScaleFactor = 0.5
        icon.contentMode = .center
        icon.tintColor = .label
        addSubview(label)
        addSubview(icon)
        isAccessibilityElement = true
        accessibilityTraits = .keyboardKey
        restyle()
    }

    required init?(coder: NSCoder) { fatalError() }

    var isSpecial: Bool {
        switch key.kind {
        case .character, .accent, .space: return false
        default: return true
        }
    }

    func show(_ text: String, size: CGFloat, name: String? = nil) {
        label.text = text
        label.font = .systemFont(ofSize: size)
        icon.image = nil
        accessibilityLabel = name ?? text
    }

    func show(icon name: String, name label: String) {
        self.label.text = nil
        icon.image = UIImage(systemName: name, withConfiguration: UIImage.SymbolConfiguration(pointSize: 18))
        accessibilityLabel = label
    }

    private func restyle() {
        backgroundColor = (isSpecial != (pressed || lit)) ? Colors.special : Colors.key
        layer.shadowColor = Colors.shadow.resolvedColor(with: traitCollection).cgColor
    }

    override func traitCollectionDidChange(_ previous: UITraitCollection?) {
        super.traitCollectionDidChange(previous)
        restyle()
    }

    override func layoutSubviews() {
        super.layoutSubviews()
        label.frame = bounds.insetBy(dx: 3, dy: 1)
        icon.frame = bounds
    }

    override func accessibilityActivate() -> Bool {
        onActivate?()
        return true
    }
}

/// The bubble over a key: its letter, or what holding it offers.
private final class Bubble: UIView {
    private let labels: [UILabel]
    private(set) var chosen = 0

    init(_ texts: [String], over key: CGRect, in bounds: CGRect) {
        labels = texts.map {
            let label = UILabel()
            label.text = $0
            label.font = .systemFont(ofSize: 28)
            label.textAlignment = .center
            label.layer.cornerRadius = 6
            label.clipsToBounds = true
            return label
        }
        let cell = max(key.width + 8, 38), height = min(key.height + 6, 48)
        let width = cell * CGFloat(texts.count)
        let x = min(max(key.midX - cell / 2, 2), bounds.width - width - 2)
        super.init(frame: CGRect(x: x, y: max(key.minY - height - 6, 0), width: width, height: height))
        isUserInteractionEnabled = false
        backgroundColor = Colors.key
        layer.cornerRadius = 8
        layer.shadowOpacity = 0.3
        layer.shadowRadius = 3
        layer.shadowOffset = CGSize(width: 0, height: 1)
        for (index, label) in labels.enumerated() {
            label.frame = CGRect(x: cell * CGFloat(index), y: 0, width: cell, height: height)
            addSubview(label)
        }
        if texts.count > 1 { choose(at: key.midX) }
    }

    required init?(coder: NSCoder) { fatalError() }

    func choose(at x: CGFloat) {
        chosen = min(max(Int((x - frame.minX) / labels[0].frame.width), 0), labels.count - 1)
        for (index, label) in labels.enumerated() {
            label.backgroundColor = index == chosen ? .systemBlue : .clear
            label.textColor = index == chosen ? .white : .label
        }
    }
}

final class KeyboardView: UIView {
    weak var delegate: KeyboardViewDelegate?
    private var rows: [[KeyView]] = []
    private(set) var page = Page.english
    /// The room above the keys, where the bubbles of the top row go.
    var topInset: CGFloat = 0

    private final class Press {
        let view: KeyView
        var bubble: Bubble?
        var alternatives: [String]?
        var timer: Timer?
        var caretFrom: CGFloat?
        init(_ view: KeyView) { self.view = view }
    }
    private var presses: [UITouch: Press] = [:]
    private var order: [UITouch] = []

    override init(frame: CGRect) {
        super.init(frame: frame)
        isMultipleTouchEnabled = true
        // A touch must reach a view, and an entirely clear one gets none in a keyboard.
        backgroundColor = UIColor(white: 0.5, alpha: 0.01)
    }

    required init?(coder: NSCoder) { fatalError() }

    // MARK: What the keys show

    func show(page: Page, globe: Bool) {
        cancelPresses()
        self.page = page
        rows.joined().forEach { $0.removeFromSuperview() }
        rows = Layout.rows(page, globe: globe).map { row in
            row.map { key in
                let view = KeyView(key: key)
                view.onActivate = { [weak self] in self?.delegate?.press(key.kind) }
                addSubview(view)
                return view
            }
        }
        setNeedsLayout()
    }

    func update(shift: Bool, capsLock: Bool, accent: Bool, greek: Bool, enter: String, enterIcon: String?) {
        for view in rows.joined() {
            switch view.key.kind {
            case .character(let character):
                let letter = character.first!.isLetter
                view.show(shift && character != "ς" ? character.uppercased() : character, size: letter ? 24 : 22)
            case .accent:
                view.show("΄", size: 24, name: L.english ? "accent" : "τόνος")
                view.lit = accent
            case .shift:
                view.show(icon: capsLock ? "capslock.fill" : shift ? "shift.fill" : "shift", name: "shift")
                view.lit = shift
            case .backspace: view.show(icon: "delete.left", name: "delete")
            case .space: view.show(L.space, size: 15, name: "space")
            case .enter:
                if let enterIcon { view.show(icon: enterIcon, name: "return") } else { view.show(enter, size: 15, name: "return") }
            case .globe: view.show(icon: "globe", name: "globe")
            case .language: view.show(greek ? "ΕΛ" : "EN", size: 16, name: greek ? "language: ΕΛ" : "language: EN")
            case .page(let page):
                switch page {
                case .numbers: view.show("123", size: 16)
                case .symbols: view.show("#+=", size: 16)
                default: view.show(greek ? "αβγ" : "abc", size: 16, name: "letters")
                }
            }
        }
    }

    override func layoutSubviews() {
        super.layoutSubviews()
        guard !rows.isEmpty, bounds.width > 0 else { return }
        let side: CGFloat = 3, gap: CGFloat = 6
        let rowHeight = (bounds.height - topInset - 4) / CGFloat(rows.count)
        let unit = (bounds.width - 2 * side) / 10
        let lineGap = min(rowHeight * 0.2, 11)
        for (index, row) in rows.enumerated() {
            let total = row.reduce(0) { $0 + $1.key.width }
            // Rows of letters keep the letters' width; the rows with other keys fill the line.
            let letters = row.allSatisfy { $0.key.width == 1 }
            let spare = 10 - total
            var x = side + (letters ? spare * unit / 2 : 0)
            let special = row.filter { $0.isSpecial || $0.key.kind == .space }.count
            for view in row {
                var width = view.key.width * unit
                if !letters, special > 0 {
                    if index == rows.count - 1 { width = view.key.width / total * 10 * unit }
                    else if view.isSpecial { width += spare * unit / CGFloat(special) }
                }
                view.frame = CGRect(x: x + gap / 2, y: topInset + CGFloat(index) * rowHeight + lineGap / 2, width: width - gap, height: rowHeight - lineGap)
                x += width
            }
        }
    }

    // MARK: Touches

    private func key(at point: CGPoint) -> KeyView? {
        rows.joined().min { distance($0.frame, point) < distance($1.frame, point) }
    }

    private func distance(_ frame: CGRect, _ point: CGPoint) -> CGFloat {
        let x = max(frame.minX - point.x, 0, point.x - frame.maxX), y = max(frame.minY - point.y, 0, point.y - frame.maxY)
        return x * x + y * y
    }

    override func touchesBegan(_ touches: Set<UITouch>, with event: UIEvent?) {
        for touch in touches.sorted(by: { $0.timestamp < $1.timestamp }) {
            // Fast typing: the next key goes down before the last one is up, and types it.
            for earlier in order where presses[earlier]?.caretFrom == nil { finish(earlier) }

            guard let view = key(at: touch.location(in: self)) else { continue }
            let press = Press(view)
            presses[touch] = press
            order.append(touch)
            view.pressed = true
            UIDevice.current.playInputClick()

            switch view.key.kind {
            case .character(let character):
                press.bubble = bubble([shown(character, on: view)], over: view)
                let alternatives = Layout.alternatives(character)
                if !alternatives.isEmpty {
                    press.timer = after(0.35) { [weak self, weak press] in
                        guard let self, let press else { return }
                        let texts = alternatives.map { self.shown($0, on: view) }
                        press.bubble?.removeFromSuperview()
                        press.alternatives = texts
                        press.bubble = self.bubble(texts, over: view)
                    }
                }
            case .backspace:
                delegate?.press(.backspace)
                press.timer = after(0.4) { [weak self, weak press] in
                    press?.timer = Timer.scheduledTimer(withTimeInterval: 0.08, repeats: true) { _ in self?.delegate?.press(.backspace) }
                }
            case .space:
                let x = touch.location(in: self).x
                press.timer = after(0.4) { [weak press] in press?.caretFrom = x }
            case .shift, .accent, .language, .page:
                delegate?.press(view.key.kind) // may replace the keys, this one too
            case .globe:
                if let event { delegate?.globe(view, with: event) }
            case .enter: break
            }
        }
    }

    override func touchesMoved(_ touches: Set<UITouch>, with event: UIEvent?) {
        for touch in touches {
            guard let press = presses[touch] else { continue }
            let point = touch.location(in: self)
            if press.alternatives != nil {
                press.bubble?.choose(at: point.x)
            } else if let from = press.caretFrom {
                let steps = Int((point.x - from) / 9)
                if steps != 0 {
                    delegate?.moveCaret(by: steps)
                    press.caretFrom = from + CGFloat(steps) * 9
                }
            } else if press.view.key.kind == .globe, let event {
                delegate?.globe(press.view, with: event)
            }
        }
    }

    override func touchesEnded(_ touches: Set<UITouch>, with event: UIEvent?) {
        for touch in touches {
            if presses[touch]?.view.key.kind == .globe, let event { delegate?.globe(presses[touch]!.view, with: event) }
            finish(touch)
        }
    }

    override func touchesCancelled(_ touches: Set<UITouch>, with event: UIEvent?) {
        for touch in touches { end(touch) }
    }

    private func finish(_ touch: UITouch) {
        guard let press = end(touch) else { return }
        if let alternatives = press.alternatives, let chosen = press.bubble?.chosen {
            delegate?.choose(alternatives[chosen])
            return
        }
        switch press.view.key.kind {
        case .character, .enter: delegate?.press(press.view.key.kind)
        case .space: if press.caretFrom == nil { delegate?.press(.space) }
        default: break // done when it went down
        }
    }

    @discardableResult
    private func end(_ touch: UITouch) -> Press? {
        order.removeAll { $0 == touch }
        guard let press = presses.removeValue(forKey: touch) else { return nil }
        press.timer?.invalidate()
        press.bubble?.removeFromSuperview()
        press.view.pressed = false
        return press
    }

    func cancelPresses() {
        for touch in order { end(touch) }
    }

    private func shown(_ character: String, on view: KeyView) -> String {
        let capital = view.accessibilityLabel.map { $0 != $0.lowercased() } ?? false
        // "ΐ" has no capital of one letter.
        return capital && character.uppercased().utf16.count == 1 ? character.uppercased() : character
    }

    private func bubble(_ texts: [String], over view: KeyView) -> Bubble {
        let bubble = Bubble(texts, over: view.frame, in: bounds)
        addSubview(bubble)
        return bubble
    }

    private func after(_ seconds: TimeInterval, _ action: @escaping () -> Void) -> Timer {
        Timer.scheduledTimer(withTimeInterval: seconds, repeats: false) { _ in action() }
    }
}
