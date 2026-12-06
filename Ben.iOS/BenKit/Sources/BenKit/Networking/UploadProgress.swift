import Foundation

/// How far a send has got, and the words for it under the bar (Ben, 12/03/2026: "there is no
/// indicator to how fast it is being transferred, how much has transferred and how much total is
/// being transferred. There is no progress bar").
public struct UploadProgress: Sendable, Equatable {
    public var sent: Int64
    public var total: Int64
    public var startedAt: Date

    public init(sent: Int64 = 0, total: Int64 = 0, startedAt: Date = Date()) {
        self.sent = sent
        self.total = total
        self.startedAt = startedAt
    }

    /// 0…1 for the bar.
    public var fraction: Double {
        total > 0 ? min(1, Double(sent) / Double(total)) : 0
    }

    /// "120.4 MB of 371.3 MB · 2.1 MB/s · about 3 min left", or once every byte has gone, that the
    /// site is storing it.
    public func words(at now: Date = Date()) -> String {
        if total > 0, sent >= total {
            return "All \(Self.size(total)) sent. The site is storing it…"
        }
        var line = "\(Self.size(sent)) of \(Self.size(total))"
        let seconds = now.timeIntervalSince(startedAt)
        guard seconds >= 2, sent > 0 else { return line }
        let perSecond = Double(sent) / seconds
        line += " · \(Self.size(Int64(perSecond)))/s"
        let left = Double(total - sent) / perSecond
        if left < 60 { return line + " · less than a minute left" }
        if left < 90 * 60 { return line + " · about \(Int((left / 60).rounded(.up))) min left" }
        return line + " · about \(String(format: "%.1f", left / 3600)) hours left"
    }

    /// "371.3 MB", "820 KB", "1.2 GB".
    static func size(_ bytes: Int64) -> String {
        let value = Double(bytes)
        if value >= 1024 * 1024 * 1024 { return String(format: "%.1f GB", value / (1024 * 1024 * 1024)) }
        if value >= 1024 * 1024 { return String(format: "%.1f MB", value / (1024 * 1024)) }
        return "\(Int((value / 1024).rounded())) KB"
    }
}
