// GreekReFlow for iPhone
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

import SwiftUI

/// The app only helps turn the keyboard on and try it; the keyboard has its own settings, behind its gear.
@main
struct GreekReFlowApp: App {
    var body: some Scene {
        WindowGroup { ContentView() }
    }
}

struct ContentView: View {
    @State private var text = ""

    var body: some View {
        NavigationStack {
            Form {
                Section(L.tryTitle) {
                    TextField(L.tryHint, text: $text, axis: .vertical)
                        .lineLimit(3...6)
                        .accessibilityIdentifier("try")
                }
                Section(L.setupTitle) {
                    ForEach(Array(L.setupSteps.enumerated()), id: \.offset) { index, step in
                        Label(step, systemImage: "\(index + 1).circle.fill")
                    }
                    Button(L.openSettings) {
                        if let url = URL(string: UIApplication.openSettingsURLString) { UIApplication.shared.open(url) }
                    }
                    Text(L.setupOther).font(.footnote).foregroundStyle(.secondary)
                }
                Section(L.privacyTitle) { Text(L.privacy).font(.subheadline) }
                Section { Text(L.about).font(.footnote).foregroundStyle(.secondary) }
            }
            .navigationTitle("GreekReFlow")
        }
    }
}
