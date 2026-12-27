import Foundation

/// The two languages of the app. Until one is chosen it follows the Mac.
enum Lang: String, CaseIterable {
    case es, en
    var name: String { self == .es ? "Spanish" : "English" }
    static var now: Lang = UserDefaults.standard.string(forKey: "lang").flatMap(Lang.init) ?? (Locale.preferredLanguages.first?.hasPrefix("es") == true ? .es : .en)
}

func say(_ es: String, _ en: String) -> String { Lang.now == .es ? es : en }
