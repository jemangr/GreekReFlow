// GreekReFlow for iPhone
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

import UIKit

enum Page { case english, greek, numbers, symbols }

enum KeyKind: Equatable {
    case character(String)
    /// The Greek accent: goes on the vowel that follows.
    case accent
    case shift, backspace, space, enter, globe
    /// ΕΛ / EN.
    case language
    case page(Page)
}

struct Key {
    let kind: KeyKind
    /// In widths of a letter key.
    var width: CGFloat = 1
}

enum Layout {
    static func rows(_ page: Page, globe: Bool) -> [[Key]] {
        let letters: [String]
        switch page {
        case .english: letters = ["qwertyuiop", "asdfghjkl", "zxcvbnm"]
        case .greek: letters = ["ςερτυθιοπ", "ασδφγηξκλ", "ζχψωβνμ"]
        case .numbers: letters = ["1234567890", "-/:;()€&@\"", ".,?!'"]
        case .symbols: letters = ["[]{}#%^*+=", "_\\|~<>$£«»", ".,?!'"]
        }
        var rows = letters.map { $0.map { Key(kind: .character(String($0))) } }
        switch page {
        case .greek:
            rows[0].append(Key(kind: .accent))
            fallthrough
        case .english:
            rows[2] = [Key(kind: .shift, width: 1.4)] + rows[2] + [Key(kind: .backspace, width: 1.4)]
        case .numbers, .symbols:
            rows[2] = [Key(kind: .page(page == .numbers ? .symbols : .numbers), width: 1.4)]
                + rows[2].map { Key(kind: $0.kind, width: 1.4) } + [Key(kind: .backspace, width: 1.4)]
        }
        var bottom = [Key(kind: page == .numbers || page == .symbols ? .page(.english) : .page(.numbers), width: 1.3)]
        if globe { bottom.append(Key(kind: .globe, width: 1.1)) }
        bottom.append(Key(kind: .language, width: 1.2))
        bottom.append(Key(kind: .space, width: globe ? 3.4 : 4.5))
        bottom.append(Key(kind: .character(".")))
        bottom.append(Key(kind: .enter, width: 2))
        return rows + [bottom]
    }

    /// What holding a key offers, the first being the most likely.
    static func alternatives(_ character: String) -> [String] {
        switch character {
        case "α": return ["ά"]
        case "ε": return ["έ"]
        case "η": return ["ή"]
        case "ι": return ["ί", "ϊ", "ΐ"]
        case "ο": return ["ό"]
        case "υ": return ["ύ", "ϋ", "ΰ"]
        case "ω": return ["ώ"]
        case ".": return [",", ";", "?", "!", "…"]
        case "'": return ["’", "‘", "`"]
        case "\"": return ["«", "»", "“", "”"]
        case "-": return ["–", "—", "•"]
        case "€": return ["$", "£"]
        default: return []
        }
    }

    static func accented(_ character: String) -> String? {
        guard let accented = alternatives(character).first, "αεηιουω".contains(character) else { return nil }
        return accented
    }
}
