import Foundation
import AVFoundation
import os

/// Puts a session back together after the app closed while it was recording (12/23/2026).
///
/// The readings were always safe, because each is written as it happens. The marks and the
/// photos, video and sound were not: they reached the session's list only when Stop was pressed, so
/// after a crash they were on the phone and nothing showed them, and the sound being recorded at
/// that moment could not be opened at all. Here the marks and recordings are read back out of the
/// readings, the sound is remade from its safety copy, the video being filmed is brought in up to
/// where it stopped, and anything else in the session's folder that nothing lists is listed.
enum SessionRecovery {
    private static let log = Logger(subsystem: "com.ishaunted.ios", category: "recovery")

    struct Capture: Sendable, Equatable {
        var facts: SessionImporter.CaptureFacts
        var byteCount: Int64
    }

    struct Found: Sendable {
        var markers: [FieldMarkerRecord]
        var captures: [Capture]
        var baselines: Baselines
        var readingCount: Int
    }

    /// Whether anything was left unfinished in this session's folder.
    static func hasUnfinished(_ files: SessionFileStore, _ id: UUID) -> Bool {
        let folder = files.unfinishedDirectory(for: id)
        return !((try? FileManager.default.contentsOfDirectory(atPath: folder.path)) ?? []).isEmpty
    }

    /// Everything the session's folder holds, with whatever was unfinished made whole first.
    /// Reads and writes files only, away from the main thread; the store adds the rows.
    static func gather(_ files: SessionFileStore, _ id: UUID) async -> Found {
        let manager = FileManager.default
        let log = ReadingLog(fileURL: files.readingLogURL(for: id))
        let readings = (try? await log.readings()) ?? []
        let rebuilt = SessionImporter.rebuild(from: readings)

        // When each recovered file began, by its path in the session.
        var began: [String: Date] = [:]
        finishSound(files, id, began: &began)
        await finishVideo(files, id, began: &began)
        let unfinished = files.unfinishedDirectory(for: id)
        if !hasUnfinished(files, id) { try? manager.removeItem(at: unfinished) }

        var captures: [Capture] = []
        for var facts in rebuilt.captures {
            let url = files.fileURL(for: id, relativePath: facts.relativePath)
            guard manager.fileExists(atPath: url.path) else { continue }
            if facts.kind != .photo, facts.durationSeconds == nil,
               let seconds = await SessionImporter.duration(of: url) {
                facts.durationSeconds = seconds
                facts.at = facts.at.addingTimeInterval(-seconds)
            }
            captures.append(Capture(facts: facts, byteCount: size(of: url)))
        }

        // Files in the folder that no reading names: the sound or video that was running, and
        // anything saved in the moment before the app closed.
        var count = readings.count
        let listed = Set(captures.map(\.facts.relativePath))
        let names = (try? manager.contentsOfDirectory(atPath: files.mediaDirectory(for: id).path)) ?? []
        for name in names.sorted() {
            let path = "media/\(name)"
            guard !listed.contains(path),
                  let kind = CaptureKind(rawValue: String(name.prefix { $0 != "-" })) else { continue }
            let url = files.fileURL(for: id, relativePath: path)
            let bytes = size(of: url)
            guard bytes > 0 else { continue }
            var seconds: Double?
            if kind != .photo {
                // A file that will not play is not listed: a row that opens to nothing is worse
                // than none. The file itself is left where it is.
                seconds = await SessionImporter.duration(of: url)
                if seconds == nil {
                    Self.log.error("\(name, privacy: .public) can't be opened, so it isn't listed.")
                    continue
                }
            }
            // A mark made while the sound ran says exactly when the sound began.
            let marked = rebuilt.markers.first { $0.audioFilename == path && $0.audioOffsetSeconds != nil }
                .map { $0.at.addingTimeInterval(-($0.audioOffsetSeconds ?? 0)) }
            let at = marked ?? began[path] ?? created(url) ?? readings.last?.at ?? Date()
            let facts = SessionImporter.CaptureFacts(
                kind: kind, relativePath: path, at: at, durationSeconds: seconds,
                latitude: nil, longitude: nil, headingDegrees: nil, room: nil)
            captures.append(Capture(facts: facts, byteCount: bytes))

            // Into the readings too, so it travels with the session when it is sent or shared.
            count += 1
            try? await log.append(reading(for: facts, sequence: (readings.last?.sequence ?? 0) + count - readings.count))
        }
        try? await log.close()

        return Found(markers: rebuilt.markers, captures: captures.sorted { $0.facts.at < $1.facts.at },
                     baselines: rebuilt.baselines, readingCount: count)
    }

    /// The reading a recording leaves when it ends, as `FieldSessionEngine.noteCapture` writes it.
    private static func reading(for facts: SessionImporter.CaptureFacts, sequence: Int) -> FieldReading {
        FieldReading(
            at: facts.at.addingTimeInterval(facts.durationSeconds ?? 0),
            sequence: sequence, triggeredBy: .manual,
            measurements: ["marker": .label(facts.kind.rawValue)],
            audioRef: facts.kind == .audio
                ? .relative(facts.relativePath, mediaType: "audio/mp4", durationSeconds: facts.durationSeconds)
                : nil,
            note: "\(facts.kind.rawValue): \(facts.relativePath)")
    }

    // MARK: - The sound that was being recorded

    private static func finishSound(_ files: SessionFileStore, _ id: UUID, began: inout [String: Date]) {
        let folder = files.unfinishedDirectory(for: id)
        for copy in contents(of: folder) where copy.pathExtension == "aac" {
            let path = "media/\(copy.deletingPathExtension().lastPathComponent).m4a"
            let recording = files.fileURL(for: id, relativePath: path)
            began[path] = created(copy)
            // The recording closed properly after all, and only the tidying up was missed.
            if SessionAudioWriter.opens(recording) {
                try? FileManager.default.removeItem(at: copy)
                continue
            }
            do {
                let made = folder.appendingPathComponent("\(UUID().uuidString).m4a")
                defer { try? FileManager.default.removeItem(at: made) }
                try rewrite(copy, as: made)
                guard SessionAudioWriter.opens(made) else { continue }
                try? FileManager.default.createDirectory(at: files.mediaDirectory(for: id),
                                                         withIntermediateDirectories: true)
                if FileManager.default.fileExists(atPath: recording.path) {
                    try FileManager.default.removeItem(at: recording)
                }
                try FileManager.default.moveItem(at: made, to: recording)
                try? FileManager.default.removeItem(at: copy)
            } catch {
                // The safety copy stays, and the next launch tries again.
                log.error("A recording couldn't be put back together: \(error.localizedDescription, privacy: .public)")
            }
        }
    }

    /// Reads `source` as far as it goes and writes it as an ordinary m4a.
    static func rewrite(_ source: URL, as destination: URL) throws {
        let input = try AVAudioFile(forReading: source)
        let format = input.processingFormat
        let output = try AVAudioFile(forWriting: destination, settings: [
            AVFormatIDKey: kAudioFormatMPEG4AAC,
            AVSampleRateKey: format.sampleRate,
            AVNumberOfChannelsKey: Int(format.channelCount),
            AVEncoderAudioQualityKey: AVAudioQuality.high.rawValue,
        ])
        guard let buffer = AVAudioPCMBuffer(pcmFormat: format, frameCapacity: 32_768) else { return }
        while true {
            // The last packet can be cut short where the app closed; everything before it is kept.
            do { try input.read(into: buffer) } catch { break }
            guard buffer.frameLength > 0 else { break }
            // A failure to WRITE is not the end of the sound, so it is thrown.
            try output.write(from: buffer)
        }
    }

    // MARK: - The video that was being filmed

    private static func finishVideo(_ files: SessionFileStore, _ id: UUID, began: inout [String: Date]) async {
        for item in contents(of: files.unfinishedDirectory(for: id)) {
            let isFolder = (try? item.resourceValues(forKeys: [.isDirectoryKey]).isDirectory) ?? false
            let videos = (isFolder ? contents(of: item) : [item]).filter { $0.pathExtension == "mov" }
            for video in videos {
                let start = created(video)
                if await SessionImporter.duration(of: video) != nil {
                    guard let kept = try? files.adopt(video, for: id, kind: .video) else { return }
                    began[kept.relativePath] = start
                } else {
                    // Closed before the first few seconds were written: there is no video in it.
                    try? FileManager.default.removeItem(at: video)
                }
            }
            if isFolder { try? FileManager.default.removeItem(at: item) }
        }
    }

    // MARK: - Helpers

    private static func contents(of folder: URL) -> [URL] {
        ((try? FileManager.default.contentsOfDirectory(
            at: folder, includingPropertiesForKeys: [.isDirectoryKey])) ?? [])
            .sorted { $0.lastPathComponent < $1.lastPathComponent }
    }

    private static func created(_ url: URL) -> Date? {
        (try? FileManager.default.attributesOfItem(atPath: url.path))?[.creationDate] as? Date
    }

    private static func size(of url: URL) -> Int64 {
        ((try? FileManager.default.attributesOfItem(atPath: url.path))?[.size] as? NSNumber)?.int64Value ?? 0
    }
}

/// What to say about the room left on the phone.
public enum RecordingSpace {
    /// Why something couldn't be written, for somebody holding the phone. iOS's own sentence names
    /// a file they have never heard of.
    static func reason(_ error: Error) -> String {
        var looking: NSError? = error as NSError
        while let found = looking {
            if (found.domain == NSCocoaErrorDomain && found.code == NSFileWriteOutOfSpaceError)
                || (found.domain == NSPOSIXErrorDomain && found.code == Int(ENOSPC)) {
                return "this phone is full."
            }
            looking = found.userInfo[NSUnderlyingErrorKey] as? NSError
        }
        return "this phone couldn't write the file."
    }

    /// A sentence when there is little enough left to matter, and nil otherwise. Video fills a
    /// phone far faster than sound, so it is said sooner.
    public static func warning(freeBytes: Int64?, video: Bool) -> String? {
        guard let freeBytes else { return nil }
        let left = ByteCountFormatter.string(fromByteCount: max(0, freeBytes), countStyle: .file)
        if freeBytes < 150_000_000 {
            return "This phone is almost full (\(left) left). Free up some space, or what you record next may not be saved."
        }
        if video, freeBytes < 4_000_000_000 {
            return "This phone has \(left) of space left. Video uses several gigabytes an hour, so it may fill up while you record."
        }
        if freeBytes < 750_000_000 {
            return "This phone has \(left) of space left. It may fill up while you record."
        }
        return nil
    }
}
