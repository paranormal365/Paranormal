import Foundation

/// What the live screen is told as a session runs.
public enum FieldEvent: Sendable {
    /// The instruments right now — for the gauges. Not everything here is logged.
    case sample(LiveSample)
    /// Something crossed the report level, and a reading was written for it.
    case marked(FieldMarkerRecord)
    /// A reading was appended to the log.
    case logged(count: Int)
    /// A reading could not be written to the phone, and why.
    case notSaved(String)
}

/// Everything the gauges draw, in one value.
public struct LiveSample: Sendable, Equatable {
    public var at: Date
    public var magneticMicrotesla: Double?
    public var magneticCalibration: MagneticFieldSample.CalibrationAccuracy?
    public var soundDbfs: Double?
    public var soundPeakDbfs: Double?
    public var position: PositionSample?
    public var headingDegrees: Double?
    public var relativeAltitudeMeters: Double?

    public init(at: Date) { self.at = at }

    public var magneticMilligauss: Double? { magneticMicrotesla.map { $0 * 10 } }

    /// How far the field has moved from base, in milligauss — the number the needle actually
    /// shows once a base is set, because an absolute figure means nothing without one.
    public func magneticDeviationMilligauss(from baselines: Baselines) -> Double? {
        guard let now = magneticMicrotesla, let base = baselines.magneticMicrotesla else { return nil }
        return (now - base) * 10
    }

    public func soundDeviationDb(from baselines: Baselines) -> Double? {
        guard let now = soundDbfs, let base = baselines.soundDbfs else { return nil }
        return now - base
    }
}

/// A marker as it happened — the value the UI lists and the store persists.
public struct FieldMarkerRecord: Sendable, Equatable, Identifiable {
    public var id: UUID
    public var at: Date
    public var kind: MarkerKind
    public var note: String?
    /// The room the operator said they were in.
    public var room: String?
    public var magneticMicrotesla: Double?
    public var soundDbfs: Double?
    public var latitude: Double?
    public var longitude: Double?
    public var audioFilename: String?
    public var audioOffsetSeconds: Double?
    /// Added after the session, before it was sent; nil until then.
    public var details: String?
    public var detailsAddedAt: Date?

    public init(id: UUID = UUID(), at: Date, kind: MarkerKind, note: String? = nil,
                room: String? = nil,
                magneticMicrotesla: Double? = nil, soundDbfs: Double? = nil,
                latitude: Double? = nil, longitude: Double? = nil,
                audioFilename: String? = nil, audioOffsetSeconds: Double? = nil,
                details: String? = nil, detailsAddedAt: Date? = nil) {
        self.id = id
        self.at = at
        self.kind = kind
        self.note = note
        self.details = details
        self.detailsAddedAt = detailsAddedAt
        self.room = room
        self.magneticMicrotesla = magneticMicrotesla
        self.soundDbfs = soundDbfs
        self.latitude = latitude
        self.longitude = longitude
        self.audioFilename = audioFilename
        self.audioOffsetSeconds = audioOffsetSeconds
    }
}

/// Runs a session: reads the instruments, decides what is worth writing down, and writes it.
///
/// An actor, and every decision inside it is a pure function of samples and a clock — so all of
/// it can be tested on a Mac with scripted streams, which matters because the simulator has no
/// magnetometer and the test host has no CoreMotion at all.
public actor FieldSessionEngine {

    private let sessionId: UUID
    private let log: ReadingLog
    private let sensors: SensorSuite
    private let now: @Sendable () -> Date

    public private(set) var policy: SamplingPolicy
    public private(set) var baselines: Baselines
    public private(set) var channels: CaptureChannels

    private var latest = LiveSample(at: .distantPast)
    private var sequence = 0
    private var lastHeartbeat: Date?
    /// When the tracking channels — fix, heading, altitude — first reported. They pay a heartbeat
    /// only once one is overdue from here, so the first reading of the night is written by the
    /// instruments, with everything that had arrived by then, rather than by whichever channel
    /// happened to report first.
    private var trackingSince: Date?
    private var lastMagneticEvent: Date?
    private var lastSoundEvent: Date?
    private var lastMovementEvent: Date?
    private var lastSceneEvent: Date?
    /// Nil until the session is armed. While nil nothing automatic fires at all, which is what
    /// makes "armed" a real state rather than a label.
    private var sentry: SentryConfig?
    /// Resting acceleration, learned when arming — a phone propped against a wall is not at
    /// rest in the same way one flat on a table is.
    private var movementFloorG: Double = 0
    /// The most a resting phone is taken to read of its own — a propped one is a few
    /// hundredths; anything past this on a first sample is movement, not a place to start from.
    private static let restingCeilingG = 0.05

    // MARK: Watch for Motion state

    /// Watching the camera's view for movement, whether or not the sentry is armed.
    ///
    /// Ben, 2026-09-27: "a 'Watch for Motion' setting which should make the camera look for motion
    /// in frame when the phone is not moving", and "If it is recording and watch for motion is
    /// turned on and the phone is not moving then it is watching for motion but still recording
    /// video." Arming the sentry means nobody is holding the phone; this is for somebody who is —
    /// who puts it down on a table for a minute, or props it in a doorway, and picks it up again.
    private var watchForMotion = false
    /// How much of the frame must change for Watch for Motion to mark it.
    private var motionThreshold = SentryConfig.default.sceneMotionThreshold
    /// The last moment the phone itself was moving. Nil until a movement sample says otherwise.
    private var lastDeviceMovedAt: Date?
    /// Whether any movement sample has arrived. A device with no motion sensor — a simulator — has
    /// no way to say it is moving, and is treated as still rather than watching nothing for ever.
    private var hasMovementReadings = false

    /// Above either of these the phone is being moved, and every pixel in view changes with it.
    /// A phone resting on a table reads a few thousandths of a g and a few hundredths of a radian a
    /// second; one held in a hand, however steadily, reads well past both.
    static let stillAccelerationG = 0.03
    static let stillRotationRadiansPerSecond = 0.15
    /// How long the phone must have been still before the camera's view is judged. The first
    /// frames after it is put down are compared with frames taken while it was moving.
    static let settleSeconds: TimeInterval = 1.5

    private var running = false
    /// Whether readings reach the log. Sensors run from `start()` so the gauge moves and a base
    /// level can be set; nothing is WRITTEN until `beginLogging()` — Start on the live screen
    /// (item 215). Every path to the log goes through `append`, so this is the one gate.
    private var logging = false
    public var isLogging: Bool { logging }

    /// Opens the log. Readings before this moment were never anybody's evidence.
    public func beginLogging() {
        logging = true
    }
    private var tasks: [Task<Void, Never>] = []

    /// Set while a recording is running, so a marker can say where in the file it landed.
    private var recording: (filename: String, startedAt: Date)?

    /// Which room the operator says they are in.
    ///
    /// **The only reliable source of this fact.** A phone indoors is routinely 20–50 m out —
    /// the width of the whole building — so nothing the instruments produce can tell one room
    /// from another. A person saying "kitchen" is better data than any fix, and everything
    /// recorded from that moment carries it until they say otherwise.
    private var room: String?

    /// The question currently being waited on. EVP work is question, silence, question — and
    /// what a reviewer needs is the SILENCE bracketed, not just the moment somebody spoke.
    private var openQuestion: (markerId: UUID, at: Date, text: String?)?

    private var continuations: [UUID: AsyncStream<FieldEvent>.Continuation] = [:]

    public init(sessionId: UUID,
                log: ReadingLog,
                sensors: SensorSuite,
                policy: SamplingPolicy = .default,
                channels: CaptureChannels = .default,
                baselines: Baselines = Baselines(),
                now: @escaping @Sendable () -> Date = Date.init) {
        self.sessionId = sessionId
        self.log = log
        self.sensors = sensors
        self.policy = policy
        self.channels = channels
        self.baselines = baselines
        self.now = now
    }

    // MARK: - Events out

    public func events() -> AsyncStream<FieldEvent> {
        AsyncStream { continuation in
            let id = UUID()
            continuations[id] = continuation
            continuation.onTermination = { [weak self] _ in
                Task { await self?.removeContinuation(id) }
            }
        }
    }

    private func removeContinuation(_ id: UUID) { continuations[id] = nil }

    private func emit(_ event: FieldEvent) {
        for continuation in continuations.values { continuation.yield(event) }
    }

    // MARK: - Running

    public func start() {
        guard !running else { return }
        running = true
        restartSensorTasks()
    }

    public func stop() async {
        running = false
        for task in tasks { task.cancel() }
        tasks = []
        try? await log.close()
        for continuation in continuations.values { continuation.finish() }
        continuations = [:]
    }

    /// Turns channels on and off mid-session. The streams for anything switched off are torn
    /// down rather than left running quietly — the whole reason somebody switches video off at
    /// 2am is that they want the battery back.
    public func setChannels(_ channels: CaptureChannels) {
        guard channels != self.channels else { return }
        self.channels = channels
        if running { restartSensorTasks() }
    }

    public func setPolicy(_ policy: SamplingPolicy) {
        self.policy = policy
    }

    /// Says which room this is. Everything recorded from now on carries it.
    public func setRoom(_ room: String?) {
        let trimmed = room?.trimmingCharacters(in: .whitespacesAndNewlines)
        self.room = (trimmed?.isEmpty ?? true) ? nil : trimmed
    }

    public func currentRoom() -> String? { room }

    // MARK: - Sentry

    /// Starts watching. Baselines must already be set for the field and sound triggers to mean
    /// anything, which is why the screen refuses to arm without them.
    public func arm(_ config: SentryConfig) {
        sentry = config
        // Everything armed a moment ago describes a room nobody was in yet.
        lastMagneticEvent = nil
        lastSoundEvent = nil
        lastMovementEvent = nil
        lastSceneEvent = nil
        // The resting level too: the phone has been picked up and put down somewhere else.
        movementFloorG = 0
        if running { restartSensorTasks() }
    }

    public func disarm() {
        sentry = nil
        if running { restartSensorTasks() }
    }

    public var isArmed: Bool { sentry != nil }
    public var sentryConfig: SentryConfig? { sentry }

    /// Turns Watch for Motion on or off. The camera's frames only reach the engine while the video
    /// channel is on; this decides whether they are judged.
    public func setWatchForMotion(_ on: Bool, threshold: Double? = nil) {
        watchForMotion = on
        if let threshold { motionThreshold = threshold }
        lastSceneEvent = nil
        if running { restartSensorTasks() }
    }

    public var isWatchingForMotion: Bool { watchForMotion }

    /// A frame's worth of change, handed in by whoever owns the camera. The camera belongs to the
    /// live screen, not to the session, so its frames are pushed here rather than pulled from the
    /// sensor suite — which never had a camera in it, so movement in view never fired at all.
    public func noteSceneMotion(_ sample: SceneMotionSample) async {
        await ingest(scene: sample)
    }

    /// Whether the phone has been still long enough for the camera's view to mean anything.
    func isStill(at moment: Date) -> Bool {
        guard hasMovementReadings else { return true }
        guard let lastDeviceMovedAt else { return true }
        return moment.timeIntervalSince(lastDeviceMovedAt) >= Self.settleSeconds
    }

    func ingest(movement sample: DeviceMovementSample) async {
        // Stillness first, and from the RAW reading: the knock floor below adapts to a phone being
        // carried, which is exactly the state stillness has to recognise as moving.
        hasMovementReadings = true
        if sample.magnitudeG > Self.stillAccelerationG
            || sample.rotationRadiansPerSecond > Self.stillRotationRadiansPerSecond {
            lastDeviceMovedAt = sample.at
        }

        // Learn the floor from the quiet moments rather than assuming zero. This used to be
        // `max(floor * 0.995, min(floor, sample))`, which from a floor of zero is zero for ever —
        // the floor never learned anything, and a phone propped against a wall, reading a steady
        // 0.02 g of its own, sat above a 0.01 g threshold and marked "the device was moved" on
        // every sample. A slow average follows the resting level and lets a knock stand out from it.
        //
        // Only quiet samples teach it. A knock is exactly what must NOT raise the floor, or a
        // phone that is shaken twice learns that shaking is normal.
        //
        // The first sample IS the floor. Judged against zero it would be a knock on any phone
        // that is not perfectly still, and a floor that only learns from quiet samples would then
        // never learn at all — every sample a knock, the floor stuck at zero for the night.
        //
        // Capped, because a phone at rest does not read a fifth of a g of its own: a first sample
        // that high is a knock before there was time to learn anything, and seeding the floor from
        // it would swallow it. Above the cap the excess is judged as usual.
        if movementFloorG == 0 { movementFloorG = min(sample.magnitudeG, Self.restingCeilingG) }
        let excess = sample.magnitudeG - movementFloorG
        let threshold = sentry?.watchDeviceMovement == true ? sentry?.deviceMovementThresholdG : nil
        let isAKnock = threshold.map { excess >= $0 } ?? false
        // A knock barely moves it; a level that stays raised — the phone picked up and carried —
        // becomes the new floor over some seconds rather than being a knock for ever.
        movementFloorG += (sample.magnitudeG - movementFloorG) * (isAKnock ? 0.005 : 0.02)

        guard let sentry, sentry.watchDeviceMovement else { return }
        guard isAKnock, passesDebounce(last: lastMovementEvent, at: sample.at) else { return }

        lastMovementEvent = sample.at
        await record(kind: .deviceMoved, at: sample.at,
                     note: String(format: "the device was moved (%.2f g)", sample.magnitudeG))
    }

    /// A frame's worth of change in the camera's view.
    ///
    /// Judged only while the phone is still. A phone being carried or turned changes every pixel
    /// in its view, and before this the sentry would have marked that as movement in the room.
    func ingest(scene sample: SceneMotionSample) async {
        let sentryThreshold = sentry?.watchSceneMotion == true ? sentry?.sceneMotionThreshold : nil
        let watchThreshold = watchForMotion ? motionThreshold : nil
        guard let threshold = [sentryThreshold, watchThreshold].compactMap({ $0 }).min() else { return }
        guard isStill(at: sample.at) else { return }
        guard sample.changedFraction >= threshold,
              passesDebounce(last: lastSceneEvent, at: sample.at)
        else { return }

        lastSceneEvent = sample.at
        await record(kind: .sceneMotion, at: sample.at,
                     // The mark's own title already says "Motion detected"; the note says how much.
                     note: String(format: "%.0f%% of the view changed",
                                  sample.changedFraction * 100))
    }

    private func restartSensorTasks() {
        for task in tasks { task.cancel() }
        tasks = []

        if channels.contains(.magnetic), let magnetometer = sensors.magnetometer,
           magnetometer.isAvailable {
            let stream = magnetometer.samples(hz: policy.gaugeHz)
            tasks.append(Task { [weak self] in
                for await sample in stream { await self?.ingest(magnetic: sample) }
            })
        }
        if channels.contains(.audio), let audio = sensors.audio, audio.isAvailable {
            let stream = audio.levels()
            tasks.append(Task { [weak self] in
                for await sample in stream { await self?.ingest(audio: sample) }
            })
        }
        if channels.contains(.location), let location = sensors.location, location.isAvailable {
            let positions = location.positions()
            tasks.append(Task { [weak self] in
                for await sample in positions { await self?.ingest(position: sample) }
            })
            let headings = location.headings()
            tasks.append(Task { [weak self] in
                for await sample in headings { await self?.ingest(heading: sample) }
            })
        }
        // Only while armed and only when asked for: an accelerometer stream running all night
        // for nothing is battery somebody wanted for the magnetometer.
        // Watching the camera needs the accelerometer too: that is how it knows the phone is still.
        let watchesScene = watchForMotion || sentry?.watchSceneMotion == true
        if sentry?.watchDeviceMovement == true || watchesScene,
           let movement = sensors.deviceMovement, movement.isAvailable {
            let stream = movement.movements(hz: 10)
            tasks.append(Task { [weak self] in
                for await sample in stream { await self?.ingest(movement: sample) }
            })
        }
        if watchesScene, let scene = sensors.sceneMotion, scene.isAvailable {
            let stream = scene.sceneMotion()
            tasks.append(Task { [weak self] in
                for await sample in stream { await self?.ingest(scene: sample) }
            })
        }
        if let altitude = sensors.altitude, altitude.isAvailable {
            let stream = altitude.relativeAltitudes()
            tasks.append(Task { [weak self] in
                for await sample in stream { await self?.ingest(altitude: sample) }
            })
        }
    }

    // MARK: - Ingest

    func ingest(magnetic sample: MagneticFieldSample) async {
        latest.at = sample.at
        latest.magneticMicrotesla = sample.magnitudeMicrotesla
        latest.magneticCalibration = sample.calibration
        emit(.sample(latest))

        // A spike read while the magnetometer is uncalibrated is not evidence of anything, so
        // it never raises an event. It is still logged on the heartbeat, carrying its accuracy,
        // because hiding it entirely would be its own kind of dishonesty.
        if sentry?.watchMagnetic == true,
           sample.calibration.isTrustworthy,
           let deviation = latest.magneticDeviationMilligauss(from: baselines),
           abs(deviation) >= policy.reportAtMilligauss,
           passesDebounce(last: lastMagneticEvent, at: sample.at) {
            lastMagneticEvent = sample.at
            await record(kind: .sentryEmf, at: sample.at,
                         note: String(format: "field moved %.0f mG from base", deviation))
        }

        await heartbeatIfDue(at: sample.at)
    }

    func ingest(audio sample: AudioLevelSample) async {
        latest.at = sample.at
        latest.soundDbfs = sample.averageDbfs
        latest.soundPeakDbfs = sample.peakDbfs
        emit(.sample(latest))

        if sentry?.watchSound == true,
           let deviation = latest.soundDeviationDb(from: baselines),
           deviation >= policy.reportAtDecibels,
           passesDebounce(last: lastSoundEvent, at: sample.at) {
            lastSoundEvent = sample.at
            await record(kind: .sentrySound, at: sample.at,
                         note: String(format: "sound rose %.0f dB above base", deviation))
        }

        await heartbeatIfDue(at: sample.at)
    }

    // The heartbeat is owed from EVERY channel, not only the two with a report level. It used to
    // be paid only from the magnetometer and the microphone, so a session with both switched off
    // — which is exactly what somebody does at 2am to save the battery — wrote no readings at
    // all, and the walk it was still tracking never reached the log.

    func ingest(position sample: PositionSample) async {
        latest.position = sample
        emit(.sample(latest))
        await heartbeatIfDue(at: sample.at, owedBy: .tracking)
    }

    func ingest(heading sample: HeadingSample) async {
        latest.headingDegrees = sample.degrees
        emit(.sample(latest))
        await heartbeatIfDue(at: sample.at, owedBy: .tracking)
    }

    func ingest(altitude sample: RelativeAltitudeSample) async {
        latest.relativeAltitudeMeters = sample.metersSinceStart
        emit(.sample(latest))
        await heartbeatIfDue(at: sample.at, owedBy: .tracking)
    }

    private func passesDebounce(last: Date?, at moment: Date) -> Bool {
        guard let last else { return true }
        return moment.timeIntervalSince(last) >= policy.debounceSeconds
    }

    // MARK: - Writing

    /// Who is offering to write the heartbeat.
    private enum HeartbeatPayer {
        /// The magnetometer and the microphone. The first heartbeat is theirs at once.
        case instruments
        /// Fix, heading, altitude. They write one only when it is overdue — measured from the
        /// last heartbeat or, before there is one, from when they first reported — so a session
        /// with the instruments off still gets its heartbeats, and one with them on still has
        /// its first reading written by them with everything that had arrived.
        case tracking
    }

    private func heartbeatIfDue(at moment: Date, owedBy payer: HeartbeatPayer = .instruments) async {
        if payer == .tracking, trackingSince == nil { trackingSince = moment }
        let since = lastHeartbeat ?? (payer == .tracking ? trackingSince : nil)
        if let since, moment.timeIntervalSince(since) < policy.heartbeatSeconds { return }
        lastHeartbeat = moment
        await append(reading(at: moment, triggeredBy: .interval))
    }

    /// The current state of the instruments, as a reading.
    private func reading(at moment: Date,
                         triggeredBy trigger: FieldReading.Trigger,
                         marker: MarkerKind? = nil,
                         note: String? = nil,
                         audio: FieldReading.FileRef? = nil) -> FieldReading {
        sequence += 1

        var measurements: [String: FieldReading.Measurement] = [:]
        if let marker {
            // The kind rides here because the spec's `triggered_by` is a closed enum of three
            // values. A string measurement needs no unit, so this is legal and machine-readable.
            measurements["marker"] = .label(marker.rawValue)
        }
        if let field = latest.magneticMicrotesla {
            measurements["emf"] = .number(
                field, unit: "uT",
                accuracy: latest.magneticCalibration?.microteslaTolerance,
                baseline: baselines.magneticMicrotesla)
        }
        if let sound = latest.soundDbfs {
            measurements["sound_level"] = .number(sound, unit: "dBFS",
                                                  baseline: baselines.soundDbfs)
        }
        if let altitude = latest.relativeAltitudeMeters {
            measurements["relative_altitude"] = .number(altitude, unit: "m")
        }
        if let battery = sensors.batteryPercent() {
            measurements["battery"] = .number(battery, unit: "percent")
        }
        if let room {
            // A label, so it needs no unit — the format's own way of extending a reading without
            // inventing a top-level field.
            measurements["room"] = .label(room)
        }

        // No fix means NO position — never a zero, which is a real place in the Gulf of Guinea.
        var position: FieldReading.Position?
        if let fix = latest.position {
            position = .init(latitude: fix.latitude, longitude: fix.longitude,
                             elevationMeters: fix.altitudeMeters,
                             accuracyMeters: fix.accuracyMeters)
        }

        let motion = FieldReading.Motion(headingDegrees: latest.headingDegrees,
                                         courseDegrees: latest.position?.courseDegrees,
                                         speedMps: latest.position?.speedMps)

        return FieldReading(
            at: moment,
            precision: .millisecond,
            sequence: sequence,
            triggeredBy: trigger,
            measurements: measurements.isEmpty ? nil : measurements,
            position: position,
            motion: motion.isEmpty ? nil : motion,
            audioRef: audio,
            note: note)
    }

    private func append(_ reading: FieldReading) async {
        guard logging else { return }
        do {
            try await log.append(reading)
            emit(.logged(count: sequence))
        } catch {
            // A log that cannot be written must not take the session down: the person is standing
            // in a building and the other channels still work. But it is said, and the warning goes
            // away by itself once a reading is written again.
            emit(.notSaved(RecordingSpace.reason(error)))
        }
    }

    /// Writes a marker — automatic or by hand — and tells the screen about it.
    @discardableResult
    public func mark(kind: MarkerKind, note: String? = nil) async -> FieldMarkerRecord {
        await record(kind: kind, at: now(), note: note)
    }

    @discardableResult
    private func record(kind: MarkerKind, at moment: Date, note: String?) async -> FieldMarkerRecord {
        // A mark before Start has no session time to belong to. The screen hides the control
        // until then; this is the guarantee behind it, so a stale button cannot log a phantom.
        var audioRef: FieldReading.FileRef?
        if let recording {
            audioRef = .relative(recording.filename,
                                 mediaType: "audio/mp4",
                                 startOffsetSeconds: moment.timeIntervalSince(recording.startedAt))
        }

        await append(reading(at: moment, triggeredBy: kind.trigger,
                             marker: kind, note: note, audio: audioRef))

        let record = FieldMarkerRecord(
            at: moment, kind: kind, note: note, room: room,
            magneticMicrotesla: latest.magneticMicrotesla,
            soundDbfs: latest.soundDbfs,
            latitude: latest.position?.latitude,
            longitude: latest.position?.longitude,
            audioFilename: audioRef?.filename,
            audioOffsetSeconds: audioRef?.startOffsetSeconds)
        emit(.marked(record))
        return record
    }

    // MARK: - Levels

    /// Takes the room as it is right now and calls that normal.
    @discardableResult
    public func setBaselines() -> Baselines {
        baselines = Baselines(magneticMicrotesla: latest.magneticMicrotesla,
                              soundDbfs: latest.soundDbfs,
                              setAt: now())
        // A fresh base means the old debounce windows describe a world that no longer exists.
        lastMagneticEvent = nil
        lastSoundEvent = nil
        return baselines
    }

    public func clearBaselines() {
        baselines = Baselines()
    }

    public func setRecording(filename: String?, startedAt: Date?) {
        if let filename, let startedAt {
            recording = (filename, startedAt)
        } else {
            recording = nil
        }
    }

    /// Notes a captured file against the session. Best-effort by design: the FILE is already on
    /// disk by the time this runs, so a failure to write its reading loses the note, never the
    /// photo.
    @discardableResult
    public func noteCapture(kind: CaptureKind, relativePath: String,
                            durationSeconds: Double? = nil) async -> FieldReading {
        // Its own number, like every other reading. This used to step the counter back first, so
        // a capture shared the number of the reading before it and the count came out one short
        // for every photo (10/14/2026).
        let entry = reading(
            at: now(), triggeredBy: .manual,
            marker: nil,
            note: "\(kind.rawValue): \(relativePath)",
            audio: kind == .audio
                ? FieldReading.FileRef.relative(relativePath, mediaType: "audio/mp4",
                                                durationSeconds: durationSeconds)
                : nil)

        var withMarker = entry
        // Photos and video have no home in the v1 format's `audio_ref`, so the kind travels as a
        // marker label and the path in the note. Flagged for Ben as a `media_ref` candidate for
        // a future spec version rather than inventing a top-level field here.
        var measurements = withMarker.measurements ?? [:]
        measurements["marker"] = .label(kind.rawValue)
        withMarker.measurements = measurements

        await append(withMarker)
        return withMarker
    }

    // MARK: - Room scans

    /// A room scanned for the place (LiDAR plan, spec 1.2): a `room_scan` marker carrying the
    /// room, which version of the place's scan it became, and how long the scanning took.
    @discardableResult
    public func noteRoomScan(room: String, placeId: UUID?, placeScanId: UUID, version: Int,
                             outcome: String, durationSeconds: Double) async -> FieldReading {
        var entry = reading(at: now(), triggeredBy: MarkerKind.roomScan.trigger, marker: .roomScan,
                            note: "Scanned \(room)")
        var details: [String: JSONValue] = [
            "place_scan_id": .string(placeScanId.uuidString.lowercased()),
            "version": .number(Double(version)),
            "outcome": .string(outcome),
            "duration_seconds": .number(durationSeconds.rounded()),
        ]
        if let placeId { details["place_id"] = .string(placeId.uuidString.lowercased()) }
        var measurements = entry.measurements ?? [:]
        measurements["room_scan"] = .label(room, details: details)
        entry.measurements = measurements
        await append(entry)
        emitMark(entry, kind: .roomScan)
        return entry
    }

    /// Tells the screen about a mark written here rather than through `record`, so it is listed
    /// and kept with the session like any other.
    ///
    /// - Parameter current: false for a mark noted after its moment, which carries nothing of the
    ///   room as it is now — the levels then were not these.
    private func emitMark(_ entry: FieldReading, kind: MarkerKind, current: Bool = true) {
        guard logging else { return }
        emit(.marked(FieldMarkerRecord(at: entry.at, kind: kind, note: entry.note, room: current ? room : nil,
                                       magneticMicrotesla: current ? latest.magneticMicrotesla : nil,
                                       soundDbfs: current ? latest.soundDbfs : nil,
                                       latitude: current ? latest.position?.latitude : nil,
                                       longitude: current ? latest.position?.longitude : nil)))
    }

    // MARK: - The person map

    /// A reading for a moment already past: its marker and what it is, and nothing of the room as
    /// it is now, since the levels, the position and the room at the time of writing are not the
    /// ones at that moment.
    private func pastReading(at moment: Date, kind: MarkerKind, note: String,
                             channel: String, measurement: FieldReading.Measurement) -> FieldReading {
        var entry = reading(at: moment, triggeredBy: kind.trigger, marker: kind, note: note)
        entry.measurements = ["marker": .label(kind.rawValue), channel: measurement]
        entry.position = nil
        entry.motion = nil
        return entry
    }

    /// A figure the person map saw (LiDAR plan, phase 4, spec 1.2): a `figure_seen` marker carrying
    /// `figure` — its joints file, the video it was in and when, how clearly it was seen. Written
    /// when the video is filed, dated to when the figure was first in view.
    @discardableResult
    public func noteFigure(file: String, video: String, from: Double, to: Double, peakConfidence: Double,
                           picture: String?, at moment: Date) async -> FieldReading {
        let seconds = max(1, Int((to - from).rounded()))
        var details: [String: JSONValue] = [
            "from": .number((from * 1000).rounded() / 1000),
            "to": .number((to * 1000).rounded() / 1000),
            "video": .string(video),
            "peak_confidence": .number((min(1, max(0, peakConfidence)) * 100).rounded() / 100),
        ]
        if let picture { details["picture"] = .string(picture) }
        let entry = pastReading(at: moment, kind: .figureSeen,
                                note: "In view for \(seconds) second\(seconds == 1 ? "" : "s").",
                                channel: "figure", measurement: .label(file, details: details))
        await append(entry)
        emitMark(entry, kind: .figureSeen, current: false)
        return entry
    }

    /// Something person-sized the room's scan does not have (LiDAR plan, phase 4, spec 1.2): an
    /// `unexplained_shape` marker carrying `shape` — its size in words and in numbers, how far
    /// away, where in the scan's frame, and when in which video.
    @discardableResult
    public func noteShape(words: String, sizeCm: SIMD3<Float>, distanceM: Double, center: SIMD3<Float>,
                          video: String, from: Double, to: Double, picture: String?, at moment: Date) async -> FieldReading {
        let distance = (distanceM * 10).rounded() / 10
        var details: [String: JSONValue] = [
            "size_cm": .array([sizeCm.x, sizeCm.y, sizeCm.z].map { .number(Double($0.rounded())) }),
            "distance_m": .number(distance),
            "where": .array([center.x, center.y, center.z].map { .number((Double($0) * 100).rounded() / 100) }),
            "from": .number((from * 1000).rounded() / 1000),
            "to": .number((to * 1000).rounded() / 1000),
            "video": .string(video),
        ]
        if let picture { details["picture"] = .string(picture) }
        let entry = pastReading(at: moment, kind: .unexplainedShape,
                                note: "\(words), \(Self.meters(distance)) away, not in the room's scan.",
                                channel: "shape", measurement: .label(words, details: details))
        await append(entry)
        emitMark(entry, kind: .unexplainedShape, current: false)
        return entry
    }

    static func meters(_ value: Double) -> String { LengthUnits.current.distance(meters: value) }

    /// A room compared with the place's scan of it (LiDAR plan, phase 2, spec 1.2): a
    /// `room_compared` reading carrying `scan` — which file, against which version, how many
    /// changes — and one `scan_change` reading for each thing found, so the timeline lists them.
    @discardableResult
    public func noteComparison(room: String, comparisonPath: String, placeScanId: UUID, version: Int,
                               changes: [ScanChange]) async -> [FieldReading] {
        let moment = now()
        let scanId = JSONValue.string(placeScanId.uuidString.lowercased())
        var written: [FieldReading] = []

        var entry = reading(at: moment, triggeredBy: MarkerKind.roomCompared.trigger, marker: .roomCompared,
                            note: changes.isEmpty ? "Compared \(room): nothing changed" : "Compared \(room): \(changes.count) changed")
        var measurements = entry.measurements ?? [:]
        measurements["scan"] = .label(comparisonPath, details: [
            "room": .string(room), "place_scan_id": scanId,
            "place_scan_version": .number(Double(version)), "changes": .number(Double(changes.count)),
        ])
        entry.measurements = measurements
        await append(entry)
        emitMark(entry, kind: .roomCompared)
        written.append(entry)

        for change in changes {
            var details: [String: JSONValue] = [
                "object": .string(change.object),
                "where": .array(change.where_.map(JSONValue.number)),
                "place_scan_id": scanId,
            ]
            if let d = change.distanceCm { details["distance_cm"] = .number(d) }
            if let r = change.rotationDeg { details["rotation_deg"] = .number(r) }
            if let size = change.sizeCm { details["size_cm"] = .array(size.map(JSONValue.number)) }
            if let picture = change.picture { details["picture"] = .string(picture) }

            var changeEntry = reading(at: moment, triggeredBy: MarkerKind.scanChange.trigger, marker: .scanChange,
                                      note: change.sentence)
            var changeMeasurements = changeEntry.measurements ?? [:]
            changeMeasurements["scan_change"] = .label(change.kind.rawValue, details: details)
            changeEntry.measurements = changeMeasurements
            await append(changeEntry)
            emitMark(changeEntry, kind: .scanChange)
            written.append(changeEntry)
        }
        return written
    }

    // MARK: - EVP

    /// Marks a question being asked, and starts the wait.
    ///
    /// Asking again while a wait is open closes the previous one first: somebody moving straight
    /// to the next question has ended the last silence by speaking, and the record should say
    /// where it actually ended rather than leaving it open forever.
    @discardableResult
    public func askQuestion(_ text: String?) async -> FieldMarkerRecord {
        if openQuestion != nil { await endWait() }
        let marker = await record(kind: .evpQuestion, at: now(), note: text)
        openQuestion = (marker.id, marker.at, text)
        return marker
    }

    /// Closes the wait after a question. Nil when nothing was open — ending a silence that never
    /// started would put a mark in the file with nothing on the other end of it.
    @discardableResult
    public func endWait() async -> FieldMarkerRecord? {
        guard let question = openQuestion else { return nil }
        openQuestion = nil

        let moment = now()
        let waited = moment.timeIntervalSince(question.at)
        let note = question.text.map { "waited \(Int(waited.rounded()))s after: \($0)" }
            ?? "waited \(Int(waited.rounded()))s"
        return await record(kind: .evpWaitEnd, at: moment, note: note)
    }

    /// When the open question was asked, if there is one.
    public func questionOpenedAt() -> Date? { openQuestion?.at }

    public func currentSample() -> LiveSample { latest }
    public func readingCount() -> Int { sequence }
}
