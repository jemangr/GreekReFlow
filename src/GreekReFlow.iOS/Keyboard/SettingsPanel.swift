// GreekReFlow for iPhone
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

import UIKit

/// The keyboard's settings, shown in place of its keys.
final class SettingsPanel: UIView {
    /// The engine has to load again.
    var onChange: (() -> Void)?
    var onForgetWords: (() -> Void)?

    override init(frame: CGRect) {
        super.init(frame: frame)
        let stack = UIStackView()
        stack.axis = .vertical
        stack.spacing = 12

        let mode = UISegmentedControl(items: [L.greeklish, L.keyboardFix])
        mode.selectedSegmentIndex = Settings.keyboardFix ? 1 : 0
        let example = caption(Settings.keyboardFix ? L.keyboardFixDetail : L.greeklishDetail)
        mode.addAction(UIAction { [weak self, weak mode] _ in
            Settings.keyboardFix = mode?.selectedSegmentIndex == 1
            example.text = Settings.keyboardFix ? L.keyboardFixDetail : L.greeklishDetail
            self?.onChange?()
        }, for: .valueChanged)
        let modeRow = UIStackView(arrangedSubviews: [mode, example])
        modeRow.axis = .vertical
        modeRow.spacing = 4
        stack.addArrangedSubview(modeRow)

        stack.addArrangedSubview(row(L.finishOnPause, L.finishOnPauseDetail, Settings.finishOnPause) { Settings.finishOnPause = $0 })
        stack.addArrangedSubview(row(L.undo, L.undoDetail, Settings.undo) { Settings.undo = $0 })
        stack.addArrangedSubview(row(L.questionMark, L.questionMarkDetail, Settings.greekQuestionMark) { Settings.greekQuestionMark = $0 })

        let forget = UIButton(type: .system)
        forget.setTitle(L.forgetWords, for: .normal)
        forget.contentHorizontalAlignment = .leading
        forget.addAction(UIAction { [weak self, weak forget] _ in
            self?.onForgetWords?()
            forget?.isEnabled = false
        }, for: .touchUpInside)
        let forgetRow = UIStackView(arrangedSubviews: [forget, caption(L.forgetWordsDetail)])
        forgetRow.axis = .vertical
        stack.addArrangedSubview(forgetRow)

        let scroll = UIScrollView()
        scroll.translatesAutoresizingMaskIntoConstraints = false
        stack.translatesAutoresizingMaskIntoConstraints = false
        addSubview(scroll)
        scroll.addSubview(stack)
        NSLayoutConstraint.activate([
            scroll.topAnchor.constraint(equalTo: topAnchor),
            scroll.bottomAnchor.constraint(equalTo: bottomAnchor),
            scroll.leadingAnchor.constraint(equalTo: leadingAnchor),
            scroll.trailingAnchor.constraint(equalTo: trailingAnchor),
            stack.topAnchor.constraint(equalTo: scroll.contentLayoutGuide.topAnchor, constant: 8),
            stack.bottomAnchor.constraint(equalTo: scroll.contentLayoutGuide.bottomAnchor, constant: -8),
            stack.leadingAnchor.constraint(equalTo: scroll.contentLayoutGuide.leadingAnchor, constant: 16),
            stack.trailingAnchor.constraint(equalTo: scroll.contentLayoutGuide.trailingAnchor, constant: -16),
            stack.widthAnchor.constraint(equalTo: scroll.frameLayoutGuide.widthAnchor, constant: -32),
        ])
    }

    required init?(coder: NSCoder) { fatalError() }

    private func caption(_ text: String) -> UILabel {
        let label = UILabel()
        label.text = text
        label.font = .systemFont(ofSize: 12)
        label.textColor = .secondaryLabel
        label.numberOfLines = 0
        return label
    }

    private func row(_ title: String, _ detail: String, _ on: Bool, _ set: @escaping (Bool) -> Void) -> UIView {
        let label = UILabel()
        label.text = title
        label.font = .systemFont(ofSize: 15)
        let texts = UIStackView(arrangedSubviews: [label, caption(detail)])
        texts.axis = .vertical
        let toggle = UISwitch()
        toggle.isOn = on
        toggle.accessibilityLabel = title
        toggle.setContentHuggingPriority(.required, for: .horizontal)
        toggle.setContentCompressionResistancePriority(.required, for: .horizontal)
        toggle.addAction(UIAction { [weak self, weak toggle] _ in
            set(toggle?.isOn ?? on)
            self?.onChange?()
        }, for: .valueChanged)
        let row = UIStackView(arrangedSubviews: [texts, toggle])
        row.alignment = .center
        row.spacing = 12
        return row
    }
}
