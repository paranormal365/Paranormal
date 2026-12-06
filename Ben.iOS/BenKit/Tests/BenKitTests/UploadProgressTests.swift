import Testing
import Foundation
@testable import BenKit

/// The words under the bar while a session sends (Ben, 12/03/2026).
@Suite struct UploadProgressTests {
    private let start = Date(timeIntervalSince1970: 1_000_000)
    private let mb: Int64 = 1024 * 1024

    @Test func it_says_how_much_has_gone_of_how_much_how_fast_and_how_long_is_left() {
        let progress = UploadProgress(sent: 120 * mb, total: 371 * mb, startedAt: start)
        #expect(progress.words(at: start.addingTimeInterval(60))
                == "120.0 MB of 371.0 MB · 2.0 MB/s · about 3 min left")
        #expect(abs(progress.fraction - 120.0 / 371.0) < 0.0001)
    }

    @Test func the_first_seconds_show_only_the_amounts() {
        let progress = UploadProgress(sent: 1 * mb, total: 371 * mb, startedAt: start)
        #expect(progress.words(at: start.addingTimeInterval(1)) == "1.0 MB of 371.0 MB")
    }

    @Test func near_the_end_it_says_less_than_a_minute() {
        let progress = UploadProgress(sent: 360 * mb, total: 371 * mb, startedAt: start)
        #expect(progress.words(at: start.addingTimeInterval(180)).hasSuffix("less than a minute left"))
    }

    @Test func once_every_byte_has_gone_it_says_the_site_is_storing_it() {
        let progress = UploadProgress(sent: 371 * mb, total: 371 * mb, startedAt: start)
        #expect(progress.words(at: start.addingTimeInterval(200)) == "All 371.0 MB sent. The site is storing it…")
    }
}
