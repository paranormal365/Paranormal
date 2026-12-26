import SwiftUI
import AVFoundation
import BenKit

/// Sending a session to the group, once there is signal to do it with.
///
/// Recording happens offline; this does not. The whole flow assumes somebody is home, on wifi,
/// deciding what to hand over — so it asks which investigation it belongs to, sends the files
/// one at a time so a dropped connection costs one of them, and only then offers to clear the
/// phone.
struct UploadSessionView: View {
    @Environment(AppDependencies.self) private var dependencies
    @Environment(\.dismiss) private var dismiss

    let sessionId: UUID

    @State private var investigations: [MyInvestigation] = []
    @State private var chosenInvestigationId: UUID?
    /// Joined from a lead's launch, or recorded at a tour date or event (item 252): send it there.
    /// On unless the person turns it off — the way out when they are not registered for it.
    @State private var sendToEvent = true
    /// Whether the organizers may show it with the event's results (event-scenario-gaps). Off unless chosen.
    @State private var showWithResults = false
    @State private var captures: [CaptureMark] = []
    @State private var chosen: Set<UUID> = []
    @State private var progress: [UUID: FileState] = [:]
    /// This session's send, while it is going: kept by the app rather than by this screen, so it
    /// outlives the screen. Folding or opening an iPhone Duo rebuilds every screen and closes this
    /// one, but the send carries on; opened again, the screen shows that send and its bar rather
    /// than offering Send a second time.
    private var inFlight: UploadProgress? { dependencies.sending[sessionId] }
    private var busy: Bool { inFlight != nil }
    /// How far the session's file has got while it sends: the bar, and how much, how fast and how
    /// long is left (Ben, 12/03/2026). Nil while the session is still being prepared.
    private var sendProgress: UploadProgress? {
        guard let inFlight, inFlight.total > 0 else { return nil }
        return inFlight
    }
    @State private var finished = false
    @State private var errorMessage: String?
    @State private var offeringCleanup = false
    @State private var offeringArchive = false

    /// The in and out points (item 210). Nil until the session's span is known.
    @State private var trim: SessionTrimRange?
    /// The same replay the review screen uses, here so a dragged handle shows what is under it
    /// and Play runs exactly the stretch that will be sent.
    @State private var replay = SessionReplay()
    @State private var source: ReplaySource?
    /// How long each recording runs, from the capture rows. A recording whose length was never
    /// stored is sent whole rather than guessed at — see SessionTrimPlan.
    @State private var durations: [String: TimeInterval] = [:]
    @State private var readingTimes: [Date] = []
    @State private var markerTimes: [Date] = []
    /// The picture's shape for each video, read off the files at load, so the size a smaller
    /// quality would produce is arithmetic rather than a guess.
    @State private var videoShapes: [String: SessionVideoConverter.SourceVideo] = [:]
    /// What quality the video goes up at. Untouched unless somebody chooses otherwise.
    @State private var videoQuality = VideoQuality()

    private enum FileState: Equatable {
        case waiting, sending, sent, failed(String)
    }

    private var store: FieldSessionStore { dependencies.fieldKit }
    private var summary: FieldSessionSummary? { store.summary(for: sessionId) }

    var body: some View {
        NavigationStack {
            SignalForm {
                if dependencies.session.me == nil {
                    Section {
                        Label("Sign in to send this session", systemImage: "person.crop.circle")
                            .font(.callout).foregroundStyle(Theme.warning)
                        Text("Recording never needs an account. Sending does — the session has to belong to somebody.")
                            .font(.caption).foregroundStyle(Theme.fog)
                    }
                } else {
                    destinationSection
                    limitsSection
                    trimSection
                    qualitySection
                    filesSection
                    sendSection
                    archiveSection
                }
            }
            .navigationTitle("Send session")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    Button("Done") { dismiss() }.disabled(busy)
                }
            }
            // Swiping the sheet away mid-send would leave the send going with nothing to show it.
            .interactiveDismissDisabled(busy)
            .alert("Free up the phone?", isPresented: $offeringCleanup) {
                Button("Keep them", role: .cancel) { dismiss() }
                Button("Delete the recordings", role: .destructive) {
                    try? store.deleteLocalMedia(for: sessionId)
                    dismiss()
                }
            } message: {
                Text("Everything is on the server now. The readings, marks and where you were stay on this phone either way — only the photos, video and audio would be cleared.")
            }
            .task { await load() }
        }
    }

    // MARK: - Sections

    /// What a joined session belongs to, when it belongs to a group's night (item 252): its name.
    /// Nil for an ordinary session, which keeps the investigation picker.
    private var joinedTitle: String? {
        guard let summary else { return nil }
        if summary.fieldLaunchId != nil { return summary.eventTitle ?? summary.investigationTitle ?? summary.title }
        if summary.orgCalendarEventId != nil || summary.hostedEventId != nil { return summary.eventTitle ?? summary.title }
        return nil
    }

    @ViewBuilder
    private var destinationSection: some View {
        if let joinedTitle {
            Section {
                Toggle("Send to \(joinedTitle)", isOn: $sendToEvent)
                    .accessibilityIdentifier("upload-send-to-event")
                if sendToEvent && summary?.hostedEventId != nil {
                    Toggle("May be shown with the results", isOn: $showWithResults)
                        .accessibilityIdentifier("upload-show-with-results")
                }
            } header: {
                Text("Where it belongs")
            } footer: {
                Text(sendToEvent
                     ? (showWithResults
                        ? "The group that ran it will see it, and may show it with the event's results, where anybody can play it, credited to you. Your exact position is never shown. You can change your mind on the website."
                        : "The group that ran it will see it. You can send it now, or days from now — it stays on this phone until you do.")
                     : "Kept against your account only.")
            }
        } else {
            investigationSection
        }
    }

    @ViewBuilder
    private var investigationSection: some View {
        Section {
            Picker("Investigation", selection: $chosenInvestigationId) {
                Text("Just my own").tag(UUID?.none)
                ForEach(investigations) { investigation in
                    // The case comes with it — picking the investigation IS picking the case.
                    Text(label(for: investigation)).tag(UUID?.some(investigation.investigationId))
                }
            }
            .accessibilityIdentifier("upload-investigation")
        } header: {
            Text("Where it belongs")
        } footer: {
            Text(chosenInvestigationId == nil
                 ? "Kept against your account only. You can send it to an investigation later."
                 : "The group working this investigation will be able to see it.")
        }
    }

    /// What one upload carries, said before anybody starts choosing (Ben, 2026-09-12).
    ///
    /// **The phone is never limited.** Record all night, at whatever the camera gives. This
    /// section exists because the upload is a different thing from the recording, and somebody
    /// who does not know that reads a refusal as the app losing their evidence.
    ///
    /// Placed ABOVE the trimmer rather than beside the Send button, because it is the thing that
    /// tells you what to do with the trimmer. A rule you meet only when a button grays out is a
    /// rule you meet too late.
    @ViewBuilder
    private var limitsSection: some View {
        Section {
            Label("\(UploadAllowance.spokenVideo) of video, or \(UploadAllowance.spokenSize) in total, "
                + "in each upload", systemImage: "arrow.up.circle")
                .font(.callout)
            Label("Send as many times as you need — narrow the window, send, move it along, send again",
                  systemImage: "arrow.triangle.2.circlepath")
                .font(.callout)
            Label("Too heavy? Send the video at a smaller size instead of sending less of it",
                  systemImage: "arrow.down.right.and.arrow.up.left")
                .font(.callout)
        } header: {
            Text("How much goes at once")
        } footer: {
            Text("Your phone keeps recording for as long as you want and keeps everything it "
               + "recorded. Only the upload is measured out, and only because video is far heavier "
               + "than anything else a session holds — readings, marks, photos and sound are not "
               + "rationed by time. Nothing you have already sent is changed by sending more, and "
               + "sessions go up independently of one another.")
        }
        .accessibilityElement(children: .contain)
        .accessibilityIdentifier("upload-limits")
    }

    /// Sending the same footage smaller, when weight is what is in the way (Ben, 2026-09-12).
    ///
    /// Offered, never applied on somebody's behalf: the first row is the untouched recording, and
    /// it stays chosen unless a person picks otherwise. Degrading evidence is a decision with
    /// consequences for whoever reviews it later, so it is theirs.
    ///
    /// Hidden entirely when weight is not the problem. A picker that appears on every upload
    /// would teach people to reach for it, and most nights have nothing to fix.
    @ViewBuilder
    private var qualitySection: some View {
        if let plan = currentPlan, plan.videoSecondsSent > 0,
           plan.exceedsSizeAllowance || videoQuality.changesAnything {
            Section {
                ForEach(VideoQuality.offered) { quality in
                    let size = plan.approximateBytesSent(atVideoQuality: quality)
                    let fits = plan.fits(atVideoQuality: quality)
                    Button {
                        videoQuality = quality
                    } label: {
                        HStack {
                            VStack(alignment: .leading, spacing: 1) {
                                Text(quality.title)
                                    .foregroundStyle(Theme.bone)
                                Text("about \(UploadAllowance.spoken(size))"
                                     + (fits ? "" : " — still too heavy"))
                                    .font(.caption2)
                                    .foregroundStyle(fits ? Theme.fog : Theme.warning)
                            }
                            Spacer()
                            if quality == videoQuality {
                                Image(systemName: "checkmark").foregroundStyle(Theme.ecto)
                            }
                        }
                    }
                    .disabled(busy)
                    .accessibilityIdentifier("video-quality-\(quality.id)")
                }
            } header: {
                Text("Send the video smaller")
            } footer: {
                Text("Your phone keeps the recording exactly as it was filmed — this only changes "
                   + "the copy that is sent. Sizes are estimates; a dark, still room usually "
                   + "compresses better than this suggests.")
            }
            .accessibilityElement(children: .contain)
            .accessibilityIdentifier("video-quality")
        }
    }

    /// Choosing the stretch worth sending (item 210).
    ///
    /// **Before the upload, never after.** Ben chose this on 2026-09-04 over trimming on the
    /// server, and the sentence at the bottom of the section is the reason: the full recording
    /// stays on this phone as a matter of fact, because the rest of it is simply never sent.
    /// Nothing on the server is ever destroyed and there is nothing to undo.
    @ViewBuilder
    private var trimSection: some View {
        if let plan = currentPlan {
            Section {
                SessionTrimSlider(range: Binding(
                    get: { trim ?? SessionTrimRange(startedAt: summary?.startedAt ?? .now,
                                                    endedAt: summary?.endedAt,
                                                    lastReadingAt: readingTimes.last) },
                    set: { trim = $0 }))
                .disabled(busy)
                // Dragging either handle parks the preview there.
                .onChange(of: trim?.inPoint) { _, moment in if let moment { replay.pause(); replay.seek(to: moment) } }
                .onChange(of: trim?.outPoint) { _, moment in if let moment { replay.pause(); replay.seek(to: moment) } }

                // What the window now holds, and the way back, sit right under the handles: below
                // the preview they were a screen further down, where a List had not even drawn them.
                if !plan.isWholeSession {
                    VStack(alignment: .leading, spacing: 4) {
                        Label("\(plan.readingCount) reading\(plan.readingCount == 1 ? "" : "s")"
                            + " · \(plan.markerCount) mark\(plan.markerCount == 1 ? "" : "s")",
                              systemImage: "waveform.path.ecg")
                            .font(.caption)

                        // Said file by file, because "3 recordings" hides the one that is about to
                        // be left behind. Somebody deciding needs to see which.
                        ForEach(plan.media, id: \.media.relativePath) { decision in
                            Label(Self.describe(decision), systemImage: Self.icon(decision))
                                .font(.caption2)
                                .foregroundStyle(decision.outcome == .leftOut ? Theme.fog : Theme.bone)
                        }
                    }
                    // A container, for the same reason the track is one: a bare identifier on a
                    // stack is inherited by every label inside it and names no element itself.
                    .accessibilityElement(children: .contain)
                    .accessibilityIdentifier("trim-summary")

                    Button("Send the whole session") { trim?.reset() }
                        .font(.caption)
                        .disabled(busy)
                        .accessibilityIdentifier("trim-reset")
                }

                if let source, let trimBinding = Binding($trim) {
                    TrimPreview(replay: replay, source: source, range: trimBinding) { path in
                        store.files.fileURL(for: sessionId, relativePath: path)
                    }
                    .disabled(busy)
                }
            } header: {
                Text("What to send")
            } footer: {
                Text(plan.isWholeSession
                     ? "Drag the green and red dots to send only part of the night. An hour of recording usually matters for ten seconds, and only what you choose is uploaded."
                     : "The full recording stays on this phone — nothing outside the window is sent, and nothing already sent is changed. Clearing the phone afterwards is a separate choice, and it is the only thing that removes the original.")
            }
        }
    }

    /// What the current in and out points would actually send.
    private var currentPlan: SessionTrimPlan? {
        guard let summary, let trim else { return nil }
        return SessionTrimPlan.plan(
            window: trim.window,
            startedAt: summary.startedAt,
            endedAt: summary.endedAt,
            readingTimes: readingTimes,
            markerTimes: markerTimes,
            media: captures
                .filter { chosen.contains($0.id) }
                .map { TrimmableMedia(relativePath: $0.relativePath, kind: $0.kind,
                                      startedAt: $0.at,
                                      duration: durations[$0.relativePath],
                                      byteCount: $0.byteCount,
                                      videoHeight: videoShapes[$0.relativePath]?.height,
                                      videoFrameRate: videoShapes[$0.relativePath]?.frameRate) })
    }

    private static func describe(_ decision: SessionTrimPlan.MediaDecision) -> String {
        let name = decision.media.relativePath.replacingOccurrences(of: "media/", with: "")
        switch decision.outcome {
        case .sentWhole: return "\(name) — sent whole"
        case .leftOut:   return "\(name) — not sent"
        case .cut(_, let duration):
            return "\(name) — cut to \(SessionTrimSlider.duration(duration))"
        }
    }

    private static func icon(_ decision: SessionTrimPlan.MediaDecision) -> String {
        switch decision.outcome {
        case .sentWhole: "checkmark.circle"
        case .cut:       "scissors"
        case .leftOut:   "minus.circle"
        }
    }

    @ViewBuilder
    private var filesSection: some View {
        if !captures.isEmpty {
            Section {
                ForEach(captures) { capture in
                    HStack {
                        Toggle(isOn: Binding(
                            get: { chosen.contains(capture.id) },
                            set: { on in
                                if on { chosen.insert(capture.id) } else { chosen.remove(capture.id) }
                            })
                        ) {
                            VStack(alignment: .leading, spacing: 2) {
                                Text(capture.relativePath
                                        .replacingOccurrences(of: "media/", with: ""))
                                Text(stateText(for: capture))
                                    .font(.caption2)
                                    .foregroundStyle(stateColour(for: capture))
                            }
                        }
                        .tint(Theme.ecto)
                        .disabled(busy || !store.hasLocalFile(capture.relativePath, in: sessionId))
                        .accessibilityIdentifier("upload-file-toggle")

                        if progress[capture.id] == .sending { ProgressView() }
                    }
                    .swipeActions {
                        // The ones somebody simply does not want to keep.
                        Button(role: .destructive) {
                            try? store.deleteCapture(capture.id, in: sessionId)
                            captures = store.captures(for: sessionId)
                        } label: {
                            Label("Delete", systemImage: "trash")
                        }
                        .disabled(busy)
                    }
                }
            } header: {
                Text("Recordings")
            } footer: {
                Text("Everything ticked goes up together as one .ben file. If the connection drops, press Send again — the server replaces its own copy rather than making a second. Swipe to delete anything you don't want to keep.")
            }
        }
    }

    @ViewBuilder
    private var sendSection: some View {
        if let errorMessage {
            Section {
                Label(errorMessage, systemImage: "exclamationmark.triangle")
                    .font(.callout).foregroundStyle(Theme.danger)
            }
        }

        Section {
            if let plan = currentPlan, plan.approximateBytesSent > 0 {
                allowanceRow(plan)
            }

            Button {
                Task { await send() }
            } label: {
                if busy { ProgressView().frame(maxWidth: .infinity) }
                else {
                    Text(finished ? "Send anything still waiting" : "Send")
                        .frame(maxWidth: .infinity)
                }
            }
            .buttonStyle(.signalPrimary)
            .disabled(busy || overAllowance)
            .accessibilityIdentifier("send-session")

            if let sendProgress {
                VStack(alignment: .leading, spacing: 6) {
                    ProgressView(value: sendProgress.fraction)
                        .tint(Theme.ecto)
                    TimelineView(.periodic(from: .now, by: 1)) { context in
                        Text(sendProgress.words(at: context.date))
                            .font(.caption).foregroundStyle(Theme.fog)
                            .monospacedDigit()
                    }
                    Text("It keeps sending if you switch apps or lock the phone.")
                        .font(.caption2).foregroundStyle(Theme.fog)
                }
                .accessibilityElement(children: .combine)
                .accessibilityIdentifier("send-progress")
            }
        } footer: {
            if let uploadedAt = summary?.uploadedAt {
                Text("Last sent \(uploadedAt.readerFormatted(date: .abbreviated, time: .shortened)).")
            }
        }
    }

    /// Whether this window carries more video than one upload may.
    ///
    /// The phone is not limited — it records for as long as the night needs. This is the upload,
    /// and only video is rationed, because only video is heavy enough to matter.
    /// Whether anything still stops this window going as one upload.
    ///
    /// Two different problems with two different answers. Too much video is a length, and no
    /// amount of re-encoding shortens it — that one needs clips. Too many bytes is a weight, and
    /// a smaller quality is a real way through, so the gate reads the CHOSEN quality rather than
    /// the recorded one.
    private var overAllowance: Bool {
        guard let plan = currentPlan else { return false }
        return plan.exceedsVideoAllowance || !plan.fits(atVideoQuality: videoQuality)
    }

    /// What this window weighs, and what to do when it is too much.
    ///
    /// Said as a number BEFORE the button rather than as a refusal after it: somebody who has
    /// waited twenty minutes for an upload to fail has learned the rule the expensive way.
    @ViewBuilder
    private func allowanceRow(_ plan: SessionTrimPlan) -> some View {
        let size = UploadAllowance.spoken(plan.approximateBytesSent(atVideoQuality: videoQuality))
        VStack(alignment: .leading, spacing: 4) {
            Label {
                Text(plan.videoSecondsSent > 0
                     ? "About \(size) — including \(Self.spoken(plan.videoSecondsSent)) of video"
                     : "About \(size)")
            } icon: {
                Image(systemName: overAllowance
                      ? "exclamationmark.triangle"
                      : (plan.videoSecondsSent > 0 ? "video" : "waveform"))
            }
            .font(.caption)
            .foregroundStyle(overAllowance ? Theme.warning : Theme.fog)

            Text(explanation(for: plan))
                .font(.caption2)
                .foregroundStyle(Theme.fog)

            // A whole-session video (2026-09-27) nearly always runs past one upload's video, and
            // the readings, marks, sound and photos must still be sendable in one go without
            // hunting for the right tick box below. The video stays on the phone.
            if plan.exceedsVideoAllowance {
                Button {
                    for capture in captures where capture.kind == .video { chosen.remove(capture.id) }
                } label: {
                    Label("Send without the video", systemImage: "video.slash")
                }
                .buttonStyle(.signalSecondary)
                .font(.caption)
                .padding(.top, 2)
                .accessibilityIdentifier("send-without-video")
            }
        }
        .accessibilityElement(children: .contain)
        .accessibilityIdentifier("upload-allowance")
    }

    /// The two ceilings, and only ever the one that is actually in the way.
    ///
    /// Neither is a limit on the phone. Record all night at whatever the camera gives; these are
    /// about what one upload carries, and the answer to both is the same — narrow the window,
    /// send, move it along, send again.
    private func explanation(for plan: SessionTrimPlan) -> String {
        if plan.exceedsVideoAllowance {
            // A length, and no amount of re-encoding shortens it. Saying "send it smaller" here
            // would send somebody through a slow export to the same refusal.
            return "One upload carries \(UploadAllowance.spokenVideo) of video, and this window has "
                 + "\(Self.spoken(plan.videoSecondsOverAllowance)) more than that. Send the rest without "
                 + "the video, or drag the handles in to make a clip of it, send that, then move the "
                 + "window along and send the next. The whole recording stays on the phone until you "
                 + "have sent all of it."
        }
        if !plan.fits(atVideoQuality: videoQuality) {
            // Weight, not length — and weight has a second way out that length does not.
            let smaller = plan.smallestQualityThatFits()
            return "One upload carries \(UploadAllowance.spokenSize). "
                 + (smaller.map { "Send the video at \($0.title.lowercased()) below, or narrow the window." }
                    ?? "Narrow the window, or untick a few files below.")
        }
        if videoQuality.changesAnything {
            return "Going up at \(videoQuality.title.lowercased()), which fits. The recording on your "
                 + "phone is untouched."
        }
        return "Readings, marks and where you were are never rationed. One upload carries "
             + "\(UploadAllowance.spokenVideo) of video and \(UploadAllowance.spokenSize) in total, "
             + "and this fits."
    }

    /// Minutes and seconds, the way somebody says them out loud.
    private static func spoken(_ seconds: TimeInterval) -> String {
        let whole = Int(seconds.rounded())
        let minutes = whole / 60, remainder = whole % 60
        if minutes == 0 { return "\(remainder)s" }
        return remainder == 0 ? "\(minutes)m" : "\(minutes)m \(remainder)s"
    }

    /// Offered only once the session is actually on the server, because publishing is a thing
    /// that happens to an uploaded row — and only for sessions with no investigation, since a
    /// group's work reaches a place page through the investigation it belongs to.
    @ViewBuilder
    private var archiveSection: some View {
        if summary?.isUploaded == true, chosenInvestigationId == nil, !(joinedTitle != nil && sendToEvent),
           let serverId = summary?.serverSessionId {
            Section {
                Button {
                    offeringArchive = true
                } label: {
                    Label("Add to the public archive", systemImage: "building.columns")
                }
                .disabled(busy)
                .accessibilityIdentifier("add-to-archive")
            } header: {
                Text("Share what you found")
            } footer: {
                // It said photos and audio stay private and that it could be undone. The recordings you chose to send
                // are shared with it, and only a paid plan can take a session back out (Ben, 11/21/2026).
                Text("Puts your readings on the location's own page, next to everyone else who "
                   + "has recorded there, with any photos, video and audio you chose to send. "
                   + "Only a paid plan can take it back out later.")
            }
            .sheet(isPresented: $offeringArchive) {
                PublishToArchiveView(serverSessionId: serverId, localSessionId: sessionId)
                    .environment(dependencies)
            }
        }
    }

    // MARK: - Doing it

    private func load() async {
        captures = store.captures(for: sessionId)
        chosen = Set(captures.filter { store.hasLocalFile($0.relativePath, in: sessionId) }
                        .map(\.id))
        chosenInvestigationId = summary?.investigationId

        // The trimmer's track, and the numbers it reports (item 210). Read once: a five-hour
        // session's readings are tens of thousands of lines and re-reading them on every drag
        // would make the handle stutter.
        await loadTrimData()
        await loadVideoShapes()

        guard dependencies.session.me != nil else { return }
        let roster = InvestigationsStore(api: dependencies.api)
        await roster.load()
        investigations = roster.investigations
    }

    /// How tall and how fast each video actually is.
    ///
    /// Read from the files rather than assumed, because the estimate on the quality picker is the
    /// only thing telling somebody whether 720p is enough — and a clip recorded at 720p already
    /// must not be offered "720p" as a saving.
    private func loadVideoShapes() async {
        let converter = SessionVideoConverter()
        var shapes: [String: SessionVideoConverter.SourceVideo] = [:]
        for capture in captures where capture.kind == .video {
            guard store.hasLocalFile(capture.relativePath, in: sessionId) else { continue }
            shapes[capture.relativePath] = await converter.describe(
                store.files.fileURL(for: sessionId, relativePath: capture.relativePath))
        }
        videoShapes = shapes
    }

    /// The session's span, its reading times, and how long each recording runs.
    ///
    /// Durations come from AVFoundation rather than from the capture row, which has never stored
    /// one. A file whose length will not load stays absent from the map, and the plan then sends
    /// it whole rather than guessing at what it overlaps.
    private func loadTrimData() async {
        guard let summary else { return }

        // One source for everything the trimmer needs: the capture rows already hold each
        // recording's length, the markers already carry their times, and the replay is the
        // preview. Probing every file with AVFoundation, which the first version did, was slower
        // and answered a question the store had already answered.
        store.load()
        guard let source = store.replayData(for: sessionId) else { return }
        self.source = source

        await replay.load(readingLog: source.log, markers: source.markers,
                          media: source.media, baselines: source.baselines,
                          startedAt: source.startedAt, endedAt: source.endedAt)

        readingTimes = replay.timeline.readings.map(\.at)
        markerTimes = source.markers.map(\.at)
        durations = Dictionary(source.media.map { ($0.relativePath, $0.duration) },
                               uniquingKeysWith: { first, _ in first })

        trim = SessionTrimRange(startedAt: summary.startedAt,
                                endedAt: summary.endedAt,
                                lastReadingAt: readingTimes.last)
    }

    private func send() async {
        dependencies.sending[sessionId] = UploadProgress()
        errorMessage = nil
        defer { dependencies.sending[sessionId] = nil }

        // The scratch directory every cut copy is written into, and cleared afterwards. Never
        // the session's own media directory — a cut written beside the original is one rename
        // away from replacing the thing this feature promises to leave alone.
        let scratch = FileManager.default.temporaryDirectory
            .appendingPathComponent("trim-\(sessionId.uuidString.lowercased())", isDirectory: true)
        defer { try? FileManager.default.removeItem(at: scratch) }

        do {
            let plan = currentPlan
            let window = (plan?.isWholeSession == false) ? plan?.window : nil

            // ── Everything the night is going to be, prepared before anything is sent ──
            //
            // Ben, 2026-09-16: "I specifically asked that we zip the whole session and unzip it
            // after upload, but want to reference it as a single file." So the recordings are cut
            // and shrunk into scratch first, the whole session is sealed into one .ben, and that
            // one file goes.
            //
            // The trade this makes, plainly: the two-phase upload it replaces meant one dropped
            // connection cost one file. One file means a drop costs the send. What makes that
            // bearable is that a resend is safe — the device's own session id makes the server
            // replace its own record rather than make a second — so retrying is pressing Send
            // again, not untangling which half arrived.
            var substitutes: [String: URL] = [:]
            /// The recordings actually cut, and where from: only these are re-timed below.
            var cuts: [String: (from: TimeInterval, duration: TimeInterval, kind: CaptureKind)] = [:]

            for capture in captures where chosen.contains(capture.id) {
                guard store.hasLocalFile(capture.relativePath, in: sessionId) else { continue }

                // A file the window excludes is not sent at all, and is not reported as a
                // failure either — it was left out on purpose.
                let decision = plan?.media.first { $0.media.relativePath == capture.relativePath }
                if decision?.outcome == .leftOut {
                    progress[capture.id] = nil
                    continue
                }

                progress[capture.id] = .sending

                let original = store.files.fileURL(for: sessionId, relativePath: capture.relativePath)
                var url = original

                // Cut into scratch, never over the original. Every failure inside the trimmer
                // sends the whole file rather than nothing — losing a recording to a failed cut
                // would be far worse than uploading more than was asked for.
                if case .cut(let from, let duration) = decision?.outcome {
                    let result = await SessionMediaTrimmer().cut(
                        original, from: from, duration: duration, into: scratch)
                    if case .cut(let trimmed) = result {
                        url = trimmed
                        cuts[capture.relativePath] = (from, duration, capture.kind)
                    }
                }

                // Then, and only if somebody chose it, the smaller copy. AFTER the cut, so the
                // re-encode is spent on the seconds that are actually going rather than on an
                // hour of a building being quiet. Same bargain as the trimmer: any failure sends
                // what we already had.
                if capture.kind == .video, videoQuality.changesAnything {
                    let result = await SessionVideoConverter().convert(url, to: videoQuality, into: scratch)
                    if case .converted(let smaller) = result { url = smaller }
                }

                if url != original { substitutes[capture.relativePath] = url }
            }

            // The document, with the same window and the same choices the bundle will carry.
            var document = try await buildDocument(window: window)

            // Each cut recording's readings still count their offsets from a beginning that will
            // not be in the uploaded file. Left alone, the player would place the audio as far
            // from its readings as the amount cut off the front.
            // Only the ones the trimmer actually cut: a cut that failed sends the whole file, and
            // its offsets are right as they stand.
            for (path, cut) in cuts {
                document = DeviceDataExporter.rebaseAudioOffsets(forFilename: path, by: cut.from, in: document)
                // And a cut video's figures and shapes, onto the cut video's clock (LiDAR plan).
                if cut.kind == .video {
                    let moved = DeviceDataExporter.rebasePersonMap(
                        forVideo: path, from: cut.from, duration: cut.duration, in: document,
                        files: store.files, sessionId: sessionId, into: scratch)
                    document = moved.document
                    substitutes.merge(moved.substitutes) { _, new in new }
                }
            }

            let me = dependencies.session.me

            // Sealed, then sent. The exporter is the one place a bundle is made, so what the
            // site receives is the same shape as what "Export a bundle" hands to the Files app —
            // and the same shape another phone can be given and open.
            let bundle = try await DeviceDataExporter(files: store.files).export(
                exportRequest(window: window, substitutes: substitutes),
                log: ReadingLog(fileURL: store.files.readingLogURL(for: sessionId)),
                to: scratch,
                document: document)

            // Where it goes (item 252). A session joined from a launch sends the launch, and the
            // server works out the rest; one recorded at a tour date or event sends that.
            let toEvent = joinedTitle != nil && sendToEvent
            let launchId = toEvent ? summary?.fieldLaunchId : nil
            dependencies.sending[sessionId] = UploadProgress(total: Int64((try? bundle.url.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? 0))
            let result = await dependencies.fieldUpload.submitBundle(
                at: bundle.url,
                // Each part of a long session under its own id — see SessionWindow.uploadId.
                deviceSessionId: window.map { $0.uploadId(for: sessionId) } ?? sessionId,
                investigationId: joinedTitle != nil ? nil : chosenInvestigationId,
                recordedByAppUserId: me?.userId,
                // The server resolves the name from the account — the app knows who signed in,
                // not what everyone else calls them.
                recordedByName: nil,
                orgCalendarEventId: toEvent && launchId == nil ? summary?.orgCalendarEventId : nil,
                hostedEventId: toEvent && launchId == nil ? summary?.hostedEventId : nil,
                fieldLaunchId: launchId,
                showWithResults: toEvent && showWithResults && summary?.hostedEventId != nil,
                progress: { sent, total in
                    Task { @MainActor in
                        dependencies.sending[sessionId]?.sent = sent
                        dependencies.sending[sessionId]?.total = total
                    }
                })
            dependencies.sending[sessionId] = UploadProgress()

            guard case .success(let server) = result else {
                if case .failure(let error) = result { errorMessage = error.sendMessage }
                // One file means one outcome: nothing arrived, so nothing is marked as having.
                for capture in captures where progress[capture.id] == .sending {
                    progress[capture.id] = .failed(
                        (try? result.get()) == nil
                            ? "The session didn't finish sending. Try again."
                            : "")
                }
                return
            }
            store.markUploaded(sessionId, serverSessionId: server.id)

            // The whole bundle landed, so every recording in it did. Marked one by one because
            // that is what the screen lists and what the store remembers per file.
            var whole: Set<UUID> = []
            for capture in captures where chosen.contains(capture.id) {
                guard progress[capture.id] == .sending else { continue }
                progress[capture.id] = .sent
                // Cut shorter or made smaller: the full recording is still only on this phone.
                if substitutes[capture.relativePath] == nil { whole.insert(capture.id) }
            }
            store.recordSent(whole: whole, replacing: window == nil, in: sessionId)
            finished = true
            captures = store.captures(for: sessionId)
            // Only offered when there is genuinely nothing left to lose.
            if store.isFullyUploaded(sessionId),
               captures.contains(where: { store.hasLocalFile($0.relativePath, in: sessionId) }) {
                offeringCleanup = true
            }
        } catch {
            errorMessage = error.localizedDescription
        }
    }

    /// Everything that describes what is being sent, in one place.
    ///
    /// Shared by the document build and the bundle build so a `.ben` and the `data.json` inside it
    /// can never disagree about the window, the label or which recordings are going.
    private func exportRequest(
        window: SessionWindow?, substitutes: [String: URL] = [:]
    ) throws -> DeviceDataExporter.Request {
        guard let summary else { throw FieldSessionError.unavailable }
        // A clip is named for what it is — "back bedroom (20:00–30:00)" — on the server's list,
        // in the player's title and in the report. A whole session keeps its name.
        let label = window.map {
            SessionTrimPlan.clipLabel(base: summary.locationLabel, window: $0,
                                      sessionStart: summary.startedAt, isWholeSession: false)
        } ?? summary.locationLabel

        return DeviceDataExporter.Request(
            sessionId: sessionId,
            startedAt: summary.startedAt,
            endedAt: summary.endedAt,
            locationLabel: label,
            deviceModel: DeviceModel.identifier(),
            timezone: summary.timezoneIdentifier,
            batteryPercentAtStart: nil,
            trigger: SamplingPolicy.default.trigger(),
            includedMedia: captures.filter { chosen.contains($0.id) }.map(\.relativePath),
            substitutes: substitutes,
            // Who and what, for the seal. The account is whoever is signed in now, which for a
            // session recorded before anybody signed up is nobody — and the device id is the
            // part that still connects that night to them afterwards.
            recordedByAccountId: dependencies.session.me?.userId,
            deviceId: DeviceModel.vendorIdentifier(),
            window: window)
    }

    private func buildDocument(window: SessionWindow? = nil) async throws -> Data {
        guard let summary else { throw FieldSessionError.unavailable }
        // A clip is named for what it is — "back bedroom (20:00–30:00)" — on the server's list,
        // in the player's title and in the report. A whole session keeps its name.
        let label = window.map {
            SessionTrimPlan.clipLabel(base: summary.locationLabel, window: $0,
                                      sessionStart: summary.startedAt, isWholeSession: false)
        } ?? summary.locationLabel
        var request = DeviceDataExporter.Request(
            sessionId: sessionId,
            startedAt: summary.startedAt,
            endedAt: summary.endedAt,
            locationLabel: label,
            deviceModel: DeviceModel.identifier(),
            timezone: summary.timezoneIdentifier,
            batteryPercentAtStart: nil,
            trigger: SamplingPolicy.default.trigger(),
            includedMedia: captures.filter { chosen.contains($0.id) }.map(\.relativePath),
            window: window)
        request.markDetails = store.markDetails(for: sessionId)

        return try await DeviceDataExporter(files: store.files).buildDocument(
            request, log: ReadingLog(fileURL: store.files.readingLogURL(for: sessionId)))
    }

    private func label(for investigation: MyInvestigation) -> String {
        if let reference = investigation.caseReference, !reference.isEmpty {
            return "\(reference) · \(investigation.title)"
        }
        return investigation.title
    }

    private func stateText(for capture: CaptureMark) -> String {
        if !store.hasLocalFile(capture.relativePath, in: sessionId) {
            return "cleared from this phone"
        }
        switch progress[capture.id] {
        case .sending: return "sending…"
        case .sent: return "sent"
        case .failed(let reason): return reason
        default: return capture.at.readerFormatted(date: .omitted, time: .standard)
        }
    }

    private func stateColour(for capture: CaptureMark) -> Color {
        switch progress[capture.id] {
        case .sent: Theme.ecto
        case .failed: Theme.danger
        default: Theme.fog
        }
    }
}
