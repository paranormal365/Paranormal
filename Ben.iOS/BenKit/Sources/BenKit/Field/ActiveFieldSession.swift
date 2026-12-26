import Foundation

/// The session that is running right now, as the screen sees it.
///
/// Owned by `FieldSessionStore` rather than by a view, because a recording session has to
/// outlive whatever screen started it: somebody starts a session, walks to another room,
/// checks the feed, comes back. The session was never watching the screen.
@Observable
@MainActor
public final class ActiveFieldSession {

    public let sessionId: UUID
    /// The session's clock. Creation time until Start is pressed, then the moment it was.
    public private(set) var startedAt: Date
    /// False while pending — the gauge runs, nothing is logged, no marks, no captures.
    public private(set) var isRecording = false

    /// The gauges. Updated at the sampling rate; nothing here is written to the log by itself.
    public private(set) var sample = LiveSample(at: .distantPast)
    public private(set) var baselines = Baselines()
    public private(set) var policy: SamplingPolicy
    public private(set) var channels: CaptureChannels
    public private(set) var markers: [FieldMarkerRecord] = []
    public private(set) var readingCount = 0
    /// Set when location was asked for and refused — the screen says so rather than showing an
    /// empty position readout forever.
    public private(set) var locationAuthorization: LocationAuthorization = .notDetermined

    /// Which room the operator says they are in. Everything recorded carries it until changed.
    public private(set) var room: String?

    /// Rooms this session has already been in, most recent first. Going back to one is then a
    /// single tap in the dark instead of typing a name again with cold hands.
    public private(set) var roomsVisited: [String] = []

    /// The place this session is at, once known (LiDAR plan) — what its room scans belong to.
    /// Set through `FieldSessionStore.setPlace`, which keeps it with the session.
    public private(set) var placeId: UUID?
    public private(set) var placeName: String?

    /// What has been captured into this session, newest first.
    public private(set) var captures: [CaptureRecord] = []
    /// The audio recording currently running, if any.
    public private(set) var recording: RecordingState?
    /// What this session is watching for while nobody is holding it. Nil until armed.
    public private(set) var sentry: SentryConfig?
    public var isArmed: Bool { sentry != nil }

    /// Watch for Motion: the camera's view is watched for movement whenever the phone is still,
    /// while it keeps recording. Only meaningful with the video channel on — the camera is off
    /// otherwise.
    public private(set) var watchForMotion = false
    /// The last time Watch for Motion (or the sentry) saw something, for the live screen's sign.
    public private(set) var lastMotionDetectedAt: Date?
    /// The last photo Watch for Motion took on its own, and how many it has taken this session.
    /// Ben, 10/20/2026: "it was not obvious that it was supposed to be recording pictures when
    /// detecting movement." The live screen flashes and counts them from these.
    public private(set) var lastMotionPhotoAt: Date?
    public private(set) var motionPhotoCount = 0

    /// Set when a recording stopped for a reason nobody chose — a call, another app taking the
    /// microphone. Surfaced rather than swallowed: somebody who thinks they are recording and
    /// is not has lost the night.
    public private(set) var recordingProblem: String?
    /// True when that problem is a refused microphone — fixed in Settings, which the screen offers.
    public private(set) var microphoneRefused = false

    /// Something worth knowing about the sound that is nobody's fault — the camera borrowing the microphone and
    /// handing it back. Kept apart from `recordingProblem` because a red warning about a thing that fixed itself
    /// teaches people to ignore red warnings.
    public private(set) var audioNote: String?

    /// Sound should be recording and is not: something else has the microphone, or it would not
    /// start. The session keeps trying, and this stays true until sound is being recorded again.
    public var isSoundPaused: Bool { soundOwed && recording == nil && isRecording }
    private var soundOwed = false

    /// Why readings, or sound, can't be written to the phone at the moment.
    private var readingsProblem: String?
    private var soundProblem: String?
    /// How little room is left, once that is worth knowing.
    public private(set) var spaceWarning: String?

    /// What somebody recording has to know now, because without it they would lose something.
    /// Each goes away by itself when it stops being true.
    public var warnings: [String] {
        var all: [String] = []
        if isSoundPaused {
            all.append("Sound isn't being recorded. Something else may be using the microphone. It starts again as soon as it can.")
        }
        if let soundProblem { all.append("The sound isn't being saved: \(soundProblem)") }
        if let readingsProblem { all.append("The readings aren't being saved: \(readingsProblem)") }
        if let spaceWarning { all.append(spaceWarning) }
        return all
    }

    public struct RecordingState: Sendable, Equatable {
        public var relativePath: String
        public var startedAt: Date
    }

    /// A file captured into the session — the value the screen lists.
    public struct CaptureRecord: Sendable, Equatable, Identifiable {
        public var id: UUID
        public var at: Date
        public var kind: CaptureKind
        public var relativePath: String
        public var byteCount: Int64
        public var durationSeconds: Double?
        public var latitude: Double?
        public var longitude: Double?
        public var headingDegrees: Double?
        public var room: String?

        public init(id: UUID = UUID(), at: Date, kind: CaptureKind, relativePath: String,
                    byteCount: Int64, durationSeconds: Double? = nil,
                    latitude: Double? = nil, longitude: Double? = nil,
                    headingDegrees: Double? = nil, room: String? = nil) {
            self.id = id
            self.at = at
            self.kind = kind
            self.relativePath = relativePath
            self.byteCount = byteCount
            self.durationSeconds = durationSeconds
            self.latitude = latitude
            self.longitude = longitude
            self.headingDegrees = headingDegrees
            self.room = room
        }
    }

    private let engine: FieldSessionEngine
    private var pump: Task<Void, Never>?
    private var microphoneWatch: Task<Void, Never>?

    private var upkeep: Task<Void, Never>?
    private let freeBytes: @Sendable () -> Int64?

    /// Whether somebody wants sound recorded. Starting takes a moment — iOS may be asking about
    /// the microphone — and Stop can arrive during it.
    private var soundWanted = false
    private var isStartingSound = false
    private var hasEnded = false

    /// True while a video clip holds the microphone on purpose, having been lent it.
    private var lentToTheClip = false
    /// Whether the session's own recording was running when the clip borrowed the microphone —
    /// so it starts again afterwards, and does not start on a session that had sound switched off.
    private var wasRecordingWhenLent = false
    private let sensors: SensorSuite
    private let files: SessionFileStore
    private let now: @Sendable () -> Date

    public init(sessionId: UUID, startedAt: Date, engine: FieldSessionEngine,
                sensors: SensorSuite, files: SessionFileStore,
                policy: SamplingPolicy, channels: CaptureChannels,
                freeBytes: (@Sendable () -> Int64?)? = nil,
                now: @escaping @Sendable () -> Date = Date.init) {
        self.sessionId = sessionId
        self.startedAt = startedAt
        self.engine = engine
        self.sensors = sensors
        self.files = files
        self.policy = policy
        self.channels = channels
        self.freeBytes = freeBytes ?? { files.freeBytes() }
        self.now = now
    }

    public func begin() async {
        if channels.contains(.location), let location = sensors.location {
            locationAuthorization = await location.authorizationState()
        }
        // Audio does NOT start here any more: a recording that began before Start would begin
        // before the session's own clock, and the media clock would place it in the past.
        let stream = await engine.events()
        await engine.start()
        pump = Task { [weak self] in
            for await event in stream {
                guard let self else { return }
                switch event {
                case .sample(let sample): self.sample = sample
                case .marked(let marker):
                    if marker.kind == .sceneMotion { self.lastMotionDetectedAt = marker.at }
                    // Guarded because `mark()` records its own result immediately — see there
                    // for why waiting for this stream is not safe.
                    if !self.markers.contains(where: { $0.id == marker.id }) {
                        self.markers.insert(marker, at: 0)
                    }
                case .logged(let count):
                    self.readingCount = count
                    if self.readingsProblem != nil { self.readingsProblem = nil }
                case .notSaved(let why): self.readingsProblem = why
                }
            }
        }
        watchTheMicrophone()
        checkSpace()
        upkeep = Task { [weak self] in
            var beats = 0
            while !Task.isCancelled {
                try? await Task.sleep(for: .seconds(5))
                guard !Task.isCancelled, let self else { return }
                beats += 1
                await self.retrySoundIfPaused()
                if beats.isMultiple(of: 6) { self.checkSpace() }
            }
        }
    }

    /// Sound that should be recording and is not is started again as soon as it can be. Nothing
    /// used to try but the microphone's own word that it was back, which does not always come: a
    /// call that ended with the phone locked could leave the rest of the night silent.
    func retrySoundIfPaused() async {
        guard isSoundPaused else { return }
        await startRecording()
    }

    func checkSpace() {
        let warning = RecordingSpace.warning(freeBytes: freeBytes(), video: channels.contains(.video))
        if warning != spaceWarning { spaceWarning = warning }
    }

    /// Keeps the sound going across whatever takes the microphone — the camera, a call, another app.
    ///
    /// Ben, 2026-09-16: recording a video and coming back left the sound dead for the rest of the session. The clip
    /// that was running is closed on the way in, so what was recorded stays playable and is listed as a capture; when
    /// the microphone comes back a new clip starts, which is how a night of audio is already shaped. The session does
    /// this rather than the recorder because only the session knows where the next clip's file goes.
    private func watchTheMicrophone() {
        guard let recorder = sensors.recorder else { return }
        let events = recorder.events
        microphoneWatch = Task { [weak self] in
            for await event in events {
                guard let self else { return }
                switch event {
                case .interrupted: await self.recordingWasInterrupted()
                case .resumed: await self.retrySoundIfPaused()
                case .notSaving(let why): self.soundProblem = why
                }
            }
        }
    }

    /// The microphone was taken while a clip was running: keep the clip, and remember to carry on.
    private func recordingWasInterrupted() async {
        // A microphone we handed over is not one that was taken. Belt and braces today — nothing
        // is recording while it is lent, so the next guard would catch it anyway — but it states
        // the invariant where somebody changing this would read it.
        guard !lentToTheClip else { return }
        guard recording != nil else { return }
        await stopRecording(becauseInterrupted: true)
        soundOwed = true
    }

    /// Start, on the live screen. The clock begins, the log opens, and the audio recording —
    /// if the channel is on — starts now, so its first second is the session's first second.
    public func startSession(at moment: Date) async {
        guard !isRecording else { return }
        startedAt = moment
        isRecording = true
        await engine.beginLogging()
        if channels.contains(.audio) { await startRecording() }
    }

    public func end() async {
        hasEnded = true
        upkeep?.cancel()
        upkeep = nil
        // The recording is closed FIRST: an m4a whose moov atom never got written is not a
        // short recording, it is an unplayable file.
        await stopRecording()
        pump?.cancel()
        pump = nil

        // The microphone watch goes too. Left running, a `.resumed` arriving after the session ended — the camera
        // handing the microphone back a moment later — would start a new clip on a session nobody is in.
        microphoneWatch?.cancel()
        microphoneWatch = nil
        // A clip that was still holding the microphone when the session ended does not get to
        // start a recording on it afterwards.
        lentToTheClip = false
        wasRecordingWhenLent = false

        await engine.stop()
    }

    /// Asks for location the first time a session needs it, and remembers the answer.
    public func requestLocation() async {
        guard let location = sensors.location else { return }
        locationAuthorization = await location.requestWhenInUse()
    }

    @discardableResult
    public func setBaselines() async -> Baselines {
        baselines = await engine.setBaselines()
        return baselines
    }

    public func setChannels(_ channels: CaptureChannels) async {
        let wasRecordingAudio = self.channels.contains(.audio)
        self.channels = channels
        await engine.setChannels(channels)

        if channels.contains(.location), locationAuthorization == .notDetermined {
            await requestLocation()
        }

        // The audio switch means "record sound", not "show me a meter" — so it starts and stops
        // the recording itself. Switching it off mid-session closes the file cleanly; anything
        // marked so far keeps pointing at it.
        defer { checkSpace() }
        if channels.contains(.audio), !wasRecordingAudio, recording == nil, isRecording {
            await startRecording()
        } else if !channels.contains(.audio), wasRecordingAudio {
            await stopRecording()
        }
    }

    // MARK: - Watch for Motion

    public func setWatchForMotion(_ on: Bool) async {
        watchForMotion = on
        await engine.setWatchForMotion(on)
    }

    /// A frame's worth of change from the camera the live screen owns.
    public func noteSceneMotion(_ sample: SceneMotionSample) async {
        await engine.noteSceneMotion(sample)
    }

    // MARK: - The app being put away

    /// A stretch the app spent in the background while this session ran.
    public struct Absence: Sendable, Equatable {
        public var from: Date
        public var to: Date
        public var seconds: TimeInterval { to.timeIntervalSince(from) }
    }

    /// The most recent stretch the app was put away for, once it has come back.
    public private(set) var lastAbsence: Absence?
    private var awaySince: Date?

    /// The app went to the background with this session running.
    ///
    /// Ben, 2026-09-17: "if they are in a session and leave the app, it should either continue
    /// recording waiting on them to come back or pause the recording until they do — with just a
    /// blank space for while they were gone and a message saying the recording was paused while
    /// not on app." It continues. The app declares the background-audio mode for exactly this, so
    /// the sound and the readings carry on in a pocket; only the camera stops, because iOS takes
    /// it from any app that is not on screen. What was missing was the saying so: nothing on the
    /// review showed the stretch, and a dark camera read as a dead one. Two automatic marks now
    /// bracket it, the first carrying the sentence, so the review is honest about what the
    /// phone was doing while nobody was looking at it. A pending session — Start not yet
    /// pressed — records nothing, because nothing is running to carry on.
    public func appWentToBackground() async {
        guard isRecording, awaySince == nil else { return }
        awaySince = now()
        await mark(kind: .appBackgrounded, note: Self.awayNote(for: channels))
    }

    /// The app is back on screen.
    public func appReturned() async {
        await retrySoundIfPaused()
        checkSpace()
        guard let since = awaySince else { return }
        awaySince = nil
        let back = now()
        lastAbsence = Absence(from: since, to: back)
        await mark(kind: .appReturned, note: "Away for \(Self.spell(back.timeIntervalSince(since))).")
    }

    /// What kept going and what could not, in the words the review shows.
    public nonisolated static func awayNote(for channels: CaptureChannels) -> String {
        "The app was put away here. " + whatHappened(for: channels)
    }

    /// The second sentence: what kept going while nobody was looking, and what could not.
    ///
    /// Only sound keeps the app awake. The background-audio mode the app declares holds the process
    /// running for as long as the recorder is recording, and the readings ride along. With the
    /// sound channel off nothing holds it: iOS suspends the app a few seconds after it leaves the
    /// screen and the readings stop with it, so "readings carried on" would be a lie for exactly
    /// the sessions most likely to be put in a pocket. The camera never carries on — iOS takes it
    /// from any app that is not on screen.
    public nonisolated static func whatHappened(for channels: CaptureChannels) -> String {
        let camera = channels.contains(.video)
        if channels.contains(.audio) {
            return camera
                ? "Sound and readings carried on; the camera paused until the app came back."
                : "Sound and readings carried on."
        }
        return camera
            ? "With no sound recording to keep it awake, readings and the camera paused until the app came back."
            : "With no sound recording to keep it awake, readings paused until the app came back."
    }

    /// "3 min 20 sec", "45 sec", "1 hr 2 min" — the way a person says it, not a stopwatch.
    public nonisolated static func spell(_ seconds: TimeInterval) -> String {
        let whole = max(0, Int(seconds.rounded()))
        let hours = whole / 3600, minutes = (whole % 3600) / 60, rest = whole % 60
        if hours > 0 { return minutes > 0 ? "\(hours) hr \(minutes) min" : "\(hours) hr" }
        if minutes > 0 { return rest > 0 ? "\(minutes) min \(rest) sec" : "\(minutes) min" }
        return "\(rest) sec"
    }

    // MARK: - Recording

    /// Starts recording sound into the session's own directory.
    public func startRecording() async {
        // Nothing starts while a video clip holds the microphone — it is recording the sound.
        guard !lentToTheClip else { return }
        guard recording == nil, !isStartingSound, !hasEnded, let recorder = sensors.recorder else { return }
        soundWanted = true
        isStartingSound = true
        defer { isStartingSound = false }
        var file: URL?
        do {
            let (relative, url) = try files.nextMediaPath(
                for: sessionId, kind: .audio, fileExtension: "m4a")
            file = url
            try await recorder.beginRecording(to: url)
            recordingProblem = nil
            microphoneRefused = false
            soundProblem = nil
            // Stopped while it was starting: there is nothing to keep.
            guard soundWanted, !hasEnded else {
                _ = await recorder.endRecording()
                try? FileManager.default.removeItem(at: url)
                return
            }
            if soundOwed { audioNote = "Sound is recording again." }
            soundOwed = false
            let state = RecordingState(relativePath: relative, startedAt: now())
            recording = state
            await engine.setRecording(filename: relative, startedAt: state.startedAt)
        } catch {
            // Said out loud. A recording somebody believes is running and is not is the worst
            // outcome this feature has.
            if let file { try? FileManager.default.removeItem(at: file) }
            recordingProblem = error.localizedDescription
            microphoneRefused = (error as? AudioRecordingError) == .microphoneRefused
            // Tried again until it works. A refusal is changed in Settings, not by trying.
            soundOwed = !microphoneRefused && soundWanted && !hasEnded
        }
    }

    public func stopRecording() async {
        soundWanted = false
        soundOwed = false
        soundProblem = nil
        await stopRecording(becauseInterrupted: false)
    }

    // MARK: - Lending the microphone to a video clip

    /// The camera is about to record a clip that carries its own sound, so the microphone changes
    /// hands once, on purpose.
    ///
    /// Ben, 2026-09-16: "the audio is just taken from the video file until stopped and then back
    /// to audio — so there is no gap in audio recording, just video added to a part." The audio
    /// clip running now is closed and kept; the video file covers the stretch that follows; the
    /// session's own recording starts again as a new clip the moment the video stops. Laid end to
    /// end on the review's one timeline, the sound has no hole in it.
    public func lendMicrophoneToTheClip() async {
        guard !lentToTheClip else { return }
        lentToTheClip = true
        wasRecordingWhenLent = recording != nil

        if recording != nil { await stopRecording(reason: .lentToTheClip) }
        // After the clip is closed, not before: the file has to be finalised while the engine
        // still owns the microphone, or the m4a has no moov atom and will not play.
        await sensors.recorder?.releaseMicrophone()
    }

    /// The clip has stopped. The microphone comes back and the session's sound carries on.
    public func takeMicrophoneBackFromTheClip() async {
        guard lentToTheClip else { return }
        lentToTheClip = false
        await sensors.recorder?.reclaimMicrophone()

        let shouldResume = wasRecordingWhenLent
        wasRecordingWhenLent = false
        // Not on a session somebody has already ended, and not when sound was never running.
        guard shouldResume, isRecording, channels.contains(.audio) else { return }
        await startRecording()
    }

    /// Closes the clip that is running.
    ///
    /// An interrupted clip is kept and listed exactly like one somebody stopped: what was recorded before the camera
    /// took the microphone is real, and it is the only copy. The difference is what is said afterwards — an
    /// interruption explains itself and is not a failure to fix.
    private func stopRecording(becauseInterrupted: Bool) async {
        await stopRecording(reason: becauseInterrupted ? .taken : .asked)
    }

    /// Why a clip of sound ended. The file is kept either way; what differs is what is said.
    private enum AudioStopReason {
        /// Somebody pressed stop, or the session ended.
        case asked
        /// Something else took the microphone without asking.
        case taken
        /// A video clip was given it, and is recording the sound itself.
        case lentToTheClip
    }

    private func stopRecording(reason: AudioStopReason) async {
        guard let state = recording, let recorder = sensors.recorder else { return }
        let duration = await recorder.endRecording()
        recording = nil
        await engine.setRecording(filename: nil, startedAt: nil)

        let url = files.fileURL(for: sessionId, relativePath: state.relativePath)
        let size = (try? FileManager.default.attributesOfItem(atPath: url.path)[.size]
                    as? NSNumber)??.int64Value ?? 0

        // A recording that produced nothing is not listed as a capture — an empty row somebody
        // taps into and finds silent is worse than saying it failed.
        guard duration > 0.4, size > 1_024 else {
            try? FileManager.default.removeItem(at: url)
            switch reason {
            case .taken:
                audioNote = "Something else (the camera, a call or another app) took the microphone before that recording had anything in it."
            case .lentToTheClip:
                audioNote = "The video started before that recording had anything in it."
            case .asked:
                recordingProblem = "That recording came back empty — the microphone may be in use by something else."
            }
            return
        }

        // An interruption is not a fault to fix, so it is a note rather than a warning: the clip ended where the
        // camera started, and the next one begins when the microphone comes back.
        switch reason {
        case .taken:
            audioNote = "Something else (the camera, a call or another app) took the microphone, so that recording ends there."
        case .lentToTheClip:
            // Not a warning at all: this is the sound carrying on somewhere else for a while.
            audioNote = "The video is recording the sound now. Your own recording starts again when it stops."
        case .asked:
            break
        }

        await engine.noteCapture(kind: .audio, relativePath: state.relativePath,
                                 durationSeconds: duration)
        captures.insert(CaptureRecord(
            at: state.startedAt, kind: .audio, relativePath: state.relativePath,
            byteCount: size, durationSeconds: duration,
            latitude: sample.position?.latitude, longitude: sample.position?.longitude,
            headingDegrees: sample.headingDegrees, room: room), at: 0)
    }

    /// Records a file the camera just handed us. The file has ALREADY been moved into the
    /// session directory by the caller — this notes what it is and where it was taken.
    ///
    /// `startedAt` is when a clip BEGAN. A clip is noted when it ends, and it used to be stamped
    /// with that moment — so the replay placed a video after the stretch it had filmed, and a
    /// whole-session video would have started at the session's end. A photo is an instant and
    /// passes nothing.
    ///
    /// `byMotion` is a photo Watch for Motion took on its own, which the live screen shows as it
    /// happens. The file and the reading are the same as any other photo's.
    public func noteCapture(kind: CaptureKind, relativePath: String, byteCount: Int64,
                            durationSeconds: Double? = nil, startedAt: Date? = nil,
                            byMotion: Bool = false) async {
        await engine.noteCapture(kind: kind, relativePath: relativePath,
                                 durationSeconds: durationSeconds)
        let at = startedAt ?? now()
        if byMotion, kind == .photo {
            lastMotionPhotoAt = at
            motionPhotoCount += 1
        }
        captures.insert(CaptureRecord(
            at: at, kind: kind, relativePath: relativePath, byteCount: byteCount,
            durationSeconds: durationSeconds,
            latitude: sample.position?.latitude, longitude: sample.position?.longitude,
            headingDegrees: sample.headingDegrees, room: room), at: 0)
    }

    public func clearRecordingProblem() {
        recordingProblem = nil
        microphoneRefused = false
    }

    // MARK: - EVP

    /// When the question currently being waited on was asked. Nil when nobody is waiting.
    public private(set) var questionOpenedAt: Date?

    /// The questions asked in this session, newest first, with how long the silence after each
    /// one ran. An unanswered wait is still open and reads as such.
    public private(set) var questions: [AskedQuestion] = []

    public struct AskedQuestion: Sendable, Equatable, Identifiable {
        public var id: UUID
        public var at: Date
        public var text: String?
        public var waitedSeconds: TimeInterval?

        public init(id: UUID, at: Date, text: String?, waitedSeconds: TimeInterval? = nil) {
            self.id = id
            self.at = at
            self.text = text
            self.waitedSeconds = waitedSeconds
        }
    }

    @discardableResult
    public func askQuestion(_ text: String?) async -> FieldMarkerRecord {
        // Asking again closes the previous wait, so the list has to catch up too.
        if let open = questionOpenedAt, let index = questions.firstIndex(where: {
            $0.at == open && $0.waitedSeconds == nil
        }) {
            questions[index].waitedSeconds = now().timeIntervalSince(open)
        }

        let marker = await engine.askQuestion(text)
        if !markers.contains(where: { $0.id == marker.id }) { markers.insert(marker, at: 0) }
        questions.insert(AskedQuestion(id: marker.id, at: marker.at, text: text), at: 0)
        questionOpenedAt = marker.at
        return marker
    }

    @discardableResult
    public func endWait() async -> FieldMarkerRecord? {
        guard let open = questionOpenedAt else { return nil }
        let marker = await engine.endWait()
        if let marker, !markers.contains(where: { $0.id == marker.id }) {
            markers.insert(marker, at: 0)
        }
        if let index = questions.firstIndex(where: { $0.at == open && $0.waitedSeconds == nil }) {
            questions[index].waitedSeconds = (marker?.at ?? now()).timeIntervalSince(open)
        }
        questionOpenedAt = nil
        return marker
    }

    // MARK: - Sentry

    /// Starts watching. Refused without a base level for whatever is being watched, because a
    /// threshold with nothing to measure against is not a threshold.
    public func arm(_ config: SentryConfig) async {
        sentry = config
        await engine.arm(config)
        // The engine only reads the accelerometer or the camera while those are armed, so the
        // streams have to be re-evaluated.
        await engine.setChannels(channels)
    }

    public func disarm() async {
        sentry = nil
        await engine.disarm()
    }

    /// Why arming would be pointless right now, in words that say what to do about it.
    public func armingProblem(for config: SentryConfig) -> String? {
        if !config.watchesAnything { return "Nothing is selected to watch for." }
        if config.watchMagnetic, baselines.magneticMicrotesla == nil {
            return "Set a base level first — the magnetic trigger measures against it."
        }
        if config.watchSound, baselines.soundDbfs == nil {
            return "Set a base level first — the sound trigger measures against it."
        }
        if config.watchSceneMotion, !channels.contains(.video) {
            return "Switch video on to watch for movement in the camera's view."
        }
        return nil
    }

    /// Moves the session to another room, and marks the moment.
    ///
    /// The mark matters as much as the label: reviewing a night later, "they went into the
    /// cellar at 01:14" is exactly the sort of thing that explains a reading.
    /// The store's word that the session's place changed. Not a way to set it: that is the
    /// store's, which keeps it with the session.
    public func placeChanged(placeId: UUID?, placeName: String?) {
        self.placeId = placeId
        self.placeName = placeName
    }

    /// Writes that a room was scanned for the place during this session, so the timeline shows
    /// "Room scanned: Bedroom 1 (12 min)" (LiDAR plan). Nothing is written before Start, like
    /// every other reading.
    public func noteRoomScan(room: String, placeScanId: UUID, version: Int, outcome: String,
                             durationSeconds: Double) async {
        guard isRecording else { return }
        await engine.noteRoomScan(room: room, placeId: placeId, placeScanId: placeScanId, version: version,
                                  outcome: outcome, durationSeconds: durationSeconds)
        readingCount = await engine.readingCount()
    }

    /// Files what the person map saw while a video ran (LiDAR plan, phase 4): each figure's joints
    /// file and picture, and each shape's picture, moved into the session's `figures/` folder; and
    /// a reading for each, dated to when it was first in view.
    public func notePersonMap(_ clip: PersonMapPipeline.Clip, video: String) async {
        let filed = PersonMapFiling.move(clip, into: files.directory(for: sessionId))
        for figure in filed.figures {
            await engine.noteFigure(file: figure.file, video: video, from: figure.from, to: figure.to,
                                    peakConfidence: figure.peakConfidence, picture: figure.picture,
                                    at: figure.startedAt)
        }
        for shape in filed.shapes {
            let seen = shape.sighting
            await engine.noteShape(words: seen.words, sizeCm: seen.sizeCm, distanceM: Double(seen.distanceM),
                                   center: seen.center, video: video, from: seen.from, to: seen.to,
                                   picture: shape.picture, at: seen.startedAt)
        }
        readingCount = await engine.readingCount()
    }

    /// Writes a comparison with the place's scan into the session (LiDAR plan, phase 2).
    public func noteComparison(room: String, comparisonPath: String, placeScanId: UUID, version: Int,
                               changes: [ScanChange]) async {
        guard isRecording else { return }
        await engine.noteComparison(room: room, comparisonPath: comparisonPath, placeScanId: placeScanId,
                                    version: version, changes: changes)
        readingCount = await engine.readingCount()
    }

    public func setRoom(_ room: String?) async {
        let trimmed = room?.trimmingCharacters(in: .whitespacesAndNewlines)
        let value = (trimmed?.isEmpty ?? true) ? nil : trimmed
        guard value != self.room else { return }

        self.room = value
        if let value {
            roomsVisited.removeAll { $0.caseInsensitiveCompare(value) == .orderedSame }
            roomsVisited.insert(value, at: 0)
        }
        await engine.setRoom(value)
        if let value {
            await mark(kind: .manual, note: "moved to \(value)")
        }
    }

    public func setPolicy(_ policy: SamplingPolicy) async {
        self.policy = policy
        await engine.setPolicy(policy)
    }

    /// Marks the moment, and records it here immediately.
    ///
    /// The engine also announces markers on its event stream, but that arrives whenever the pump
    /// gets to it — and somebody who marks something and then stops the session straight away
    /// would lose exactly the marker they just made. So the returned record is kept at once and
    /// the stream de-duplicates.
    @discardableResult
    public func mark(kind: MarkerKind = .manual, note: String? = nil) async -> FieldMarkerRecord {
        let record = await engine.mark(kind: kind, note: note)
        if !markers.contains(where: { $0.id == record.id }) {
            markers.insert(record, at: 0)
        }
        return record
    }

    // MARK: - Derived, for the dial

    /// How far from base, in milligauss — what the needle points at.
    public var magneticDeviationMilligauss: Double? {
        sample.magneticDeviationMilligauss(from: baselines)
    }

    /// The dial's half-span. Wide enough to show the report level with room past it, and it
    /// grows to keep a pegged needle honest rather than parking it at the stop.
    public var meterRange: Double {
        let fromPolicy = max(policy.reportAtMilligauss * 2.5, 30)
        guard let deviation = magneticDeviationMilligauss else { return fromPolicy }
        return max(fromPolicy, abs(deviation) * 1.15)
    }

    public var isReportingNow: Bool {
        guard let deviation = magneticDeviationMilligauss else { return false }
        return abs(deviation) >= policy.reportAtMilligauss
    }
}
