import Foundation

/// How sizes and distances read in the app: centimeters and meters (the default), or feet and
/// inches. Ben, 11/21/2026: "Go with centimeters and meters, but have this be a setting in the app
/// so the individual can choose what they are more comfortable with." Remembered on this device.
///
/// Only the words change. What a scan measures, and what goes to the site, stays in centimeters
/// and meters.
public enum LengthUnits: String, CaseIterable, Sendable, Identifiable {
    case metric
    case imperial

    /// The `UserDefaults` key; views observe it with `@AppStorage(LengthUnits.storageKey)`.
    public static let storageKey = "units.length"
    public static let `default`: LengthUnits = .metric

    /// The person's choice, or the default before they make one.
    public static var current: LengthUnits {
        get { UserDefaults.standard.string(forKey: storageKey).flatMap(LengthUnits.init(rawValue:)) ?? .default }
        set { UserDefaults.standard.set(newValue.rawValue, forKey: storageKey) }
    }

    public var id: String { rawValue }

    /// For the setting's choices.
    public var title: String {
        switch self {
        case .metric: "Centimeters and meters"
        case .imperial: "Feet and inches"
        }
    }

    private static let cmPerInch = 2.54
    private static let feetPerMeter = 3.28084

    /// A short length: "42 cm", or "7 in" and "1 ft 5 in".
    public func length(cm: Double) -> String {
        switch self {
        case .metric:
            return "\(Int(cm.rounded())) cm"
        case .imperial:
            let inches = Int((cm / Self.cmPerInch).rounded())
            guard inches >= 12 else { return "\(inches) in" }
            let feet = inches / 12, rest = inches % 12
            return rest == 0 ? "\(feet) ft" : "\(feet) ft \(rest) in"
        }
    }

    /// Across, up and through: "45 × 160 × 30 cm", or "18 × 63 × 12 in".
    public func size(cm: [Double]) -> String {
        switch self {
        case .metric:
            return cm.map { String(Int($0.rounded())) }.joined(separator: " × ") + " cm"
        case .imperial:
            return cm.map { String(Int(($0 / Self.cmPerInch).rounded())) }.joined(separator: " × ") + " in"
        }
    }

    /// How far away: "2.3 m" or "2 m", or "7.5 ft" and "7 ft".
    public func distance(meters: Double) -> String {
        let value = self == .metric ? meters : meters * Self.feetPerMeter
        let unit = self == .metric ? "m" : "ft"
        let tenths = (value * 10).rounded() / 10
        return tenths == tenths.rounded() ? "\(Int(tenths)) \(unit)" : String(format: "%.1f \(unit)", tenths)
    }
}
