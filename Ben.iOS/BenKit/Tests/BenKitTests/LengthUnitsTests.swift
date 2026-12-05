import Testing
import Foundation
@testable import BenKit

/// Sizes in centimeters and meters by default, or feet and inches by choice (Ben, 11/21/2026).
@Suite struct LengthUnitsTests {
    @Test func metric_is_the_default_before_anyone_chooses() {
        let defaults = UserDefaults.standard
        let kept = defaults.object(forKey: LengthUnits.storageKey)
        defer { defaults.set(kept, forKey: LengthUnits.storageKey) }
        defaults.removeObject(forKey: LengthUnits.storageKey)
        #expect(LengthUnits.current == .metric)
        // Choosing is not tried here: other suites read the same setting at the same time.
    }

    @Test func lengths_read_in_either_unit() {
        #expect(LengthUnits.metric.length(cm: 42) == "42 cm")
        #expect(LengthUnits.imperial.length(cm: 17.8) == "7 in")
        #expect(LengthUnits.imperial.length(cm: 42) == "1 ft 5 in")
        #expect(LengthUnits.imperial.length(cm: 60.96) == "2 ft")
    }

    @Test func sizes_and_distances_read_in_either_unit() {
        #expect(LengthUnits.metric.size(cm: [45, 160, 30]) == "45 × 160 × 30 cm")
        #expect(LengthUnits.imperial.size(cm: [45, 160, 30]) == "18 × 63 × 12 in")
        #expect(LengthUnits.metric.distance(meters: 2.5) == "2.5 m")
        #expect(LengthUnits.metric.distance(meters: 2) == "2 m")
        #expect(LengthUnits.imperial.distance(meters: 2.5) == "8.2 ft")
    }

    @Test func a_change_reads_in_the_chosen_unit() {
        let moved = ScanChange(kind: .moved, object: "chair", distanceCm: 42, where_: [0, 0, 0])
        #expect(moved.sentence(in: .metric) == "The chair moved 42 cm.")
        #expect(moved.sentence(in: .imperial) == "The chair moved 1 ft 5 in.")
        let new = ScanChange(kind: .new, object: "unclassified", sizeCm: [45, 160, 30], where_: [0, 0, 0])
        #expect(new.sentence(in: .imperial) == "Something is new (18 × 63 × 12 in).")
    }
}
