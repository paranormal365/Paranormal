import Foundation
import AVFoundation
import CoreVideo
import Testing
@testable import BenKit

/// What is still there after the app closes in the middle of a session (12/23/2026).
///
/// Each test records with one store, then opens a second store on the same phone without ever
/// pressing Stop, which is what a crash, a dead battery or a force quit looks like.
@Suite("Interrupted sessions")
@MainActor
struct InterruptedSessionTests {

    private struct Phone {
        let database: FieldSessionDatabase
        let files: SessionFileStore
        let root: URL

        @MainActor func launch() -> FieldSessionStore {
            FieldSessionStore(database: database, files: files, deviceModel: "iPhone17,1")
        }
    }

    private func phone() throws -> Phone {
        let root = FileManager.default.temporaryDirectory
            .appendingPathComponent("interrupted-\(UUID().uuidString)", isDirectory: true)
        return Phone(database: try .inMemory(), files: SessionFileStore(root: root), root: root)
    }

    private func recording(_ store: FieldSessionStore) async throws -> UUID {
        let id = try store.startSession(locationLabel: "Cellar")
        await store.activate(id, channels: [.magnetic])
        try await store.beginRecording(id)
        return id
    }

    private func takePhoto(_ store: FieldSessionStore, _ id: UUID) async throws -> String {
        let shot = FileManager.default.temporaryDirectory.appendingPathComponent("\(UUID().uuidString).jpg")
        try Data(count: 4_096).write(to: shot)
        let kept = try store.files.adopt(shot, for: id, kind: .photo)
        await store.active?.noteCapture(kind: .photo, relativePath: kept.relativePath, byteCount: kept.byteCount)
        return kept.relativePath
    }

    @Test func marksAndPhotosAreStillThere() async throws {
        let phone = try phone()
        defer { try? FileManager.default.removeItem(at: phone.root) }
        let before = phone.launch()
        let id = try await recording(before)
        await before.active?.setRoom("Pantry")
        await before.active?.mark(kind: .manual, note: "cold spot")
        let photo = try await takePhoto(before, id)

        let after = phone.launch()
        after.load()
        await after.recoverInterruptedSessions()

        let session = try #require(after.summary(for: id))
        #expect(session.outcome == .interrupted)
        #expect(session.captureCount == 1)
        let replay = try #require(after.replayData(for: id))
        #expect(replay.markers.contains { $0.note == "cold spot" && $0.room == "Pantry" })
        #expect(replay.stills.map(\.relativePath) == [photo])
        #expect(session.markerCount == replay.markers.count)
    }

    @Test func openingTheAppAgainAddsNothingTwice() async throws {
        let phone = try phone()
        defer { try? FileManager.default.removeItem(at: phone.root) }
        let before = phone.launch()
        let id = try await recording(before)
        await before.active?.mark(kind: .manual, note: "knock")
        _ = try await takePhoto(before, id)

        for _ in 0..<2 {
            // Even with the note that it was done gone, as when the phone was too full to write it.
            try? FileManager.default.removeItem(at: phone.files.recoveredFlag(for: id))
            await phone.launch().recoverInterruptedSessions()
        }
        let after = phone.launch()
        after.load()
        #expect(after.replayData(for: id)?.markers.count == 1)
        #expect(after.captures(for: id).count == 1)
        #expect(after.summary(for: id)?.markerCount == 1)
        #expect(after.summary(for: id)?.captureCount == 1)
    }

    /// Sessions interrupted before the app did any of this: closed as interrupted, with the photo
    /// on the phone and nothing showing it.
    @Test func aSessionInterruptedByAnOlderVersionIsPutBackTogetherToo() async throws {
        let phone = try phone()
        defer { try? FileManager.default.removeItem(at: phone.root) }
        let before = phone.launch()
        let id = try await recording(before)
        _ = try await takePhoto(before, id)
        await phone.launch().recoverInterruptedSessions()
        // Take the row away and the note that it was done, which is how the old version left it.
        let old = phone.launch()
        old.load()
        let path = try #require(old.captures(for: id).first)
        let kept = phone.files.fileURL(for: id, relativePath: path.relativePath)
        let bytes = try Data(contentsOf: kept)
        try old.deleteCapture(path.id, in: id)
        try bytes.write(to: kept)
        try FileManager.default.removeItem(at: phone.files.recoveredFlag(for: id))

        let after = phone.launch()
        await after.recoverInterruptedSessions()
        #expect(after.captures(for: id).map(\.relativePath) == [path.relativePath])
    }

    /// A photo somebody deleted stays deleted: its reading is still in the log, and its file is not.
    @Test func aDeletedPhotoDoesNotComeBack() async throws {
        let phone = try phone()
        defer { try? FileManager.default.removeItem(at: phone.root) }
        let before = phone.launch()
        let id = try await recording(before)
        _ = try await takePhoto(before, id)
        let second = phone.launch()
        await second.recoverInterruptedSessions()
        try second.deleteCapture(try #require(second.captures(for: id).first).id, in: id)
        try FileManager.default.removeItem(at: phone.files.recoveredFlag(for: id))

        let after = phone.launch()
        await after.recoverInterruptedSessions()
        #expect(after.captures(for: id).isEmpty)
    }

    /// On an iPad a second window opens the app's front page again while a session records.
    @Test func aSessionBeingRecordedIsLeftAlone() async throws {
        let phone = try phone()
        defer { try? FileManager.default.removeItem(at: phone.root) }
        let store = phone.launch()
        let id = try await recording(store)
        await store.recoverInterruptedSessions()
        #expect(store.summary(for: id)?.outcome == .recording)
        #expect(store.activeSessionId == id)
        await store.active?.mark(kind: .manual, note: "still going")
        try await store.endSession(id)
        #expect(store.summary(for: id)?.markerCount == 1)
    }

    // MARK: - What was being recorded at that moment

    @Test func theSoundBeingRecordedIsPutBackTogether() async throws {
        let phone = try phone()
        defer { try? FileManager.default.removeItem(at: phone.root) }
        let before = phone.launch()
        let id = try await recording(before)

        let (path, url) = try phone.files.nextMediaPath(for: id, kind: .audio, fileExtension: "m4a")
        let format = try #require(AVAudioFormat(standardFormatWithSampleRate: 48_000, channels: 1))
        let start = Date()
        let writer = try SessionAudioWriter(url: url, inputFormat: format, startedAt: start,
                                            safetyCopy: SessionFileStore.safetyCopy(for: url))
        for piece in 1...200 {
            writer.write(try Self.sound(format, frames: 4_800), at: start.addingTimeInterval(Double(piece) * 0.1))
        }
        // Never closed. The recording itself cannot be opened, which is the whole problem.
        try #require(!SessionAudioWriter.opens(url))

        let after = phone.launch()
        await after.recoverInterruptedSessions()
        withExtendedLifetime(writer) {}

        let segment = try #require(after.replayData(for: id)?.media.first)
        #expect(segment.kind == .audio)
        #expect(segment.relativePath == path)
        #expect(segment.duration > 18 && segment.duration < 21, "20 seconds recorded, \(segment.duration) kept")
        #expect(abs(segment.startedAt.timeIntervalSince(start)) < 2)
        let read = try AVAudioFile(forReading: url)
        let buffer = try #require(AVAudioPCMBuffer(pcmFormat: read.processingFormat, frameCapacity: 48_000))
        read.framePosition = read.length / 2
        try read.read(into: buffer)
        let level = try #require(SoundLevel.levels(of: buffer.floatChannelData![0], count: Int(buffer.frameLength)))
        #expect(level.average > -40, "there is sound in it (\(level.average) dB)")
        #expect(!SessionRecovery.hasUnfinished(phone.files, id))
        // And it goes with the session when it is sent: the readings name it now.
        let readings = try await ReadingLog(fileURL: phone.files.readingLogURL(for: id)).readings()
        #expect(readings.contains { $0.audioRef?.filename == path && $0.audioRef?.durationSeconds != nil })
        #expect(after.summary(for: id)?.readingCount == readings.count)
    }

    @Test func aRecordingThatClosesProperlyLeavesNoSafetyCopy() throws {
        let phone = try phone()
        defer { try? FileManager.default.removeItem(at: phone.root) }
        let id = UUID()
        let url = try phone.files.nextMediaPath(for: id, kind: .audio, fileExtension: "m4a").url
        let format = try #require(AVAudioFormat(standardFormatWithSampleRate: 48_000, channels: 1))
        let start = Date()
        let writer = try SessionAudioWriter(url: url, inputFormat: format, startedAt: start,
                                            safetyCopy: SessionFileStore.safetyCopy(for: url))
        for piece in 1...20 {
            writer.write(try Self.sound(format, frames: 4_800), at: start.addingTimeInterval(Double(piece) * 0.1))
        }
        #expect(SessionRecovery.hasUnfinished(phone.files, id))
        #expect(abs(writer.close() - 2) < 0.1)
        #expect(!SessionRecovery.hasUnfinished(phone.files, id))
        #expect(SessionAudioWriter.opens(url))
    }

    @Test func theVideoBeingFilmedIsKeptUpToItsLastTenSeconds() async throws {
        let phone = try phone()
        defer { try? FileManager.default.removeItem(at: phone.root) }
        let before = phone.launch()
        let id = try await recording(before)

        let folder = phone.files.unfinishedDirectory(for: id).appendingPathComponent("person-map-test")
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        let writer = try VideoClipWriter(url: folder.appendingPathComponent("video.mov"),
                                         width: 320, height: 240,
                                         turn: PictureTurn(cameraTransform: matrix_identity_float4x4))
        for frame in 0..<175 {   // 35 seconds, five frames a second
            var tries = 0
            while !writer.append(try Self.picture(), at: 100 + Double(frame) / 5), tries < 400 {
                tries += 1
                try await Task.sleep(for: .milliseconds(5))
            }
        }
        try await Task.sleep(for: .seconds(1))

        let after = phone.launch()
        await after.recoverInterruptedSessions()
        withExtendedLifetime(writer) {}

        let segment = try #require(after.replayData(for: id)?.media.first)
        #expect(segment.kind == .video)
        #expect(segment.duration >= 19, "35 seconds filmed, \(segment.duration) kept")
        #expect(after.captures(for: id).count == 1)
        #expect(!SessionRecovery.hasUnfinished(phone.files, id))
    }

    // MARK: - A full phone

    @Test func theWarningComesSoonerWithVideo() {
        #expect(RecordingSpace.warning(freeBytes: 50_000_000_000, video: true) == nil)
        #expect(RecordingSpace.warning(freeBytes: 2_000_000_000, video: true)?.contains("Video") == true)
        #expect(RecordingSpace.warning(freeBytes: 2_000_000_000, video: false) == nil)
        #expect(RecordingSpace.warning(freeBytes: 500_000_000, video: false) != nil)
        #expect(RecordingSpace.warning(freeBytes: 50_000_000, video: false)?.contains("almost full") == true)
        #expect(RecordingSpace.warning(freeBytes: nil, video: true) == nil)
    }

    @Test func aFullPhoneIsSaidInPlainWords() {
        let full = NSError(domain: NSPOSIXErrorDomain, code: Int(ENOSPC))
        let wrapped = NSError(domain: NSCocoaErrorDomain, code: NSFileWriteUnknownError,
                              userInfo: [NSUnderlyingErrorKey: full])
        #expect(RecordingSpace.reason(wrapped) == "this phone is full.")
        #expect(RecordingSpace.reason(CocoaError(.fileWriteOutOfSpace)) == "this phone is full.")
        #expect(!RecordingSpace.reason(CocoaError(.fileWriteNoPermission)).contains("full"))
    }

    @Test func readingsThatCannotBeWrittenAreSaid() async throws {
        let phone = try phone()
        defer { try? FileManager.default.removeItem(at: phone.root) }
        let store = phone.launch()
        let id = try store.startSession(locationLabel: nil)
        // A folder where the readings file should be: nothing can be written to it.
        let log = phone.files.readingLogURL(for: id)
        try FileManager.default.createDirectory(at: log, withIntermediateDirectories: true)
        await store.activate(id, channels: [.magnetic])
        try await store.beginRecording(id)
        await store.active?.mark(note: "one")
        try await Task.sleep(for: .milliseconds(200))
        #expect(store.active?.warnings.contains { $0.hasPrefix("The readings aren't being saved") } == true)

        // Room again: the warning goes by itself.
        try FileManager.default.removeItem(at: log)
        await store.active?.mark(note: "two")
        try await Task.sleep(for: .milliseconds(200))
        #expect(store.active?.warnings.contains { $0.hasPrefix("The readings") } == false)
    }

    // MARK: - What may be deleted after sending

    @Test func aRecordingSentShorterOrSmallerIsNotSafeToDelete() async throws {
        let phone = try phone()
        defer { try? FileManager.default.removeItem(at: phone.root) }
        let store = phone.launch()
        let id = try await recording(store)
        _ = try await takePhoto(store, id)
        _ = try await takePhoto(store, id)
        try await store.endSession(id)
        let both = store.captures(for: id).map(\.id)
        store.markUploaded(id, serverSessionId: UUID())

        store.recordSent(whole: [both[0]], replacing: true, in: id)
        #expect(!store.isFullyUploaded(id))
        store.recordSent(whole: Set(both), replacing: true, in: id)
        #expect(store.isFullyUploaded(id))
        // A part sent beside it takes nothing away; the whole session sent smaller does.
        store.recordSent(whole: [], replacing: false, in: id)
        #expect(store.isFullyUploaded(id))
        store.recordSent(whole: [both[0]], replacing: true, in: id)
        #expect(!store.isFullyUploaded(id))
    }

    // MARK: - Helpers

    private static func sound(_ format: AVAudioFormat, frames: AVAudioFrameCount) throws -> AVAudioPCMBuffer {
        let buffer = try #require(AVAudioPCMBuffer(pcmFormat: format, frameCapacity: frames))
        buffer.frameLength = frames
        for i in 0..<Int(frames) { buffer.floatChannelData![0][i] = 0.05 * sinf(Float(i) * 0.05) }
        return buffer
    }

    private static func picture() throws -> CVPixelBuffer {
        var made: CVPixelBuffer?
        CVPixelBufferCreate(nil, 320, 240, kCVPixelFormatType_32BGRA,
                            [kCVPixelBufferIOSurfacePropertiesKey: [:]] as CFDictionary, &made)
        let buffer = try #require(made)
        CVPixelBufferLockBaseAddress(buffer, [])
        memset(CVPixelBufferGetBaseAddress(buffer)!, Int32.random(in: 0...255), CVPixelBufferGetDataSize(buffer))
        CVPixelBufferUnlockBaseAddress(buffer, [])
        return buffer
    }
}
