import Foundation

/// Sending a recorded session to the server.
///
/// **Two phases, and a file at a time.** The document goes first and creates the record; each
/// recording follows separately. A night of video is gigabytes over whatever connection somebody
/// got home to, and one monolithic upload bets the whole session on none of it dropping. This
/// way a failure costs one file, and the rest can be retried without re-sending what landed.
public struct FieldUploadClient: Sendable {

    private let api: APIClient

    public init(api: APIClient) {
        self.api = api
    }

    /// What the server holds for a session, once its document has arrived.
    public struct ServerSession: Sendable, Codable, Equatable, Identifiable {
        public var id: UUID
        public var investigationId: UUID?
        public var deviceSessionId: UUID
        public var readingCount: Int
        public var markerCount: Int
        public var recordedByName: String?
        public var files: [ServerFile]

        /// What the server has always sent and the phone never read, until a list of sessions
        /// to pull back down needed a name and a date to choose by (2026-09-16). Optional so an
        /// older answer still decodes.
        public var locationLabel: String?
        public var startedAt: Date?
        public var endedAt: Date?
        /// Whether the server holds it as one `.ben` — the only shape it can hand back. Sessions
        /// sent by 1.0.2 are a document and loose recordings, and asking for those as a bundle is
        /// refused; nil is a server from before the answer was given, which is offered anyway.
        public var isBundle: Bool?

        /// What to call it in a list.
        public var title: String { locationLabel?.nilIfEmpty ?? "Field session" }
        /// Whether Download is worth offering.
        public var canBePulledBack: Bool { isBundle != false }
    }

    public struct ServerFile: Sendable, Codable, Equatable, Identifiable {
        public var id: UUID
        public var relativePath: String
        public var fileSize: Int64
        public var sha256: String?
        /// False when the bytes that arrived did not match the digest sent with them. Surfaced
        /// rather than swallowed: a truncated upload nobody noticed is worse than a refused one.
        public var digestMatched: Bool
    }

    /// Sends the session document. Safe to repeat — the device's own session id makes a retry
    /// find its existing record instead of making a second copy.
    public func submitDocument(_ document: Data,
                               deviceSessionId: UUID,
                               investigationId: UUID?,
                               recordedByAppUserId: UUID?,
                               recordedByName: String?) async -> Result<ServerSession, FeedActionError> {
        var parts: [MultipartBody.Part] = [
            .file("file", filename: "data.json", contentType: "application/json", data: document),
            .field("deviceSessionId", deviceSessionId.uuidString),
        ]
        // Omitted rather than sent empty: no investigation is an ordinary state, not a blank.
        if let investigationId { parts.append(.field("investigationId", investigationId.uuidString)) }
        if let recordedByAppUserId {
            parts.append(.field("recordedByAppUserId", recordedByAppUserId.uuidString))
        }
        if let recordedByName, !recordedByName.isEmpty {
            parts.append(.field("recordedByName", recordedByName))
        }

        let endpoint = Endpoint(.post, "api/field-sessions/document",
                                body: .multipart(MultipartBody(parts: parts)))
        return result(of: await api.upload(endpoint, as: ServerSession.self))
    }

    /// Sends the whole session as one `.ben` file.
    ///
    /// Ben, 2026-09-16: "I specifically asked that we zip the whole session and unzip it after
    /// upload, but want to reference it as a single file and not a bunch of data.json files and
    /// separate audio and video files."
    ///
    /// Streamed from disk, never read into memory: a night of video is gigabytes and a phone has
    /// none to spare. Safe to repeat for the same reason the document is — the device's own
    /// session id makes a retry replace its own record rather than make a second one.
    ///
    /// `submitDocument`/`submitFile` stay beside this and are not deprecated: the approved 1.0.2
    /// build sends that way on every phone it is installed on, and the server has to keep taking
    /// it long after this exists.
    public func submitBundle(at url: URL,
                             deviceSessionId: UUID,
                             investigationId: UUID?,
                             recordedByAppUserId: UUID?,
                             recordedByName: String?,
                             orgCalendarEventId: UUID? = nil,
                             hostedEventId: UUID? = nil,
                             fieldLaunchId: UUID? = nil,
                             showWithResults: Bool = false,
                             progress: UploadProgressHandler? = nil) async -> Result<ServerSession, FeedActionError> {
        var parts: [MultipartBody.Part] = [
            .file("file", filename: url.lastPathComponent,
                  contentType: DeviceDataExporter.contentType, url: url),
            .field("deviceSessionId", deviceSessionId.uuidString),
        ]
        // Omitted rather than sent empty: no investigation is an ordinary state, not a blank.
        if let investigationId { parts.append(.field("investigationId", investigationId.uuidString)) }
        // Item 252: a tour date or event, a hosted event, or the lead's launch it was joined from —
        // for a launch the server works out the rest, whenever it is sent.
        if let orgCalendarEventId { parts.append(.field("orgCalendarEventId", orgCalendarEventId.uuidString)) }
        if let hostedEventId { parts.append(.field("hostedEventId", hostedEventId.uuidString)) }
        if let fieldLaunchId { parts.append(.field("fieldLaunchId", fieldLaunchId.uuidString)) }
        // The sender's agreement that the organizers may show it with the event's results (event-scenario-gaps).
        // Only ever sent as yes: no is the default, and an older server ignores the field.
        if showWithResults { parts.append(.field("showWithResults", "true")) }
        if let recordedByAppUserId {
            parts.append(.field("recordedByAppUserId", recordedByAppUserId.uuidString))
        }
        if let recordedByName, !recordedByName.isEmpty {
            parts.append(.field("recordedByName", recordedByName))
        }

        let endpoint = Endpoint(.post, "api/field-sessions/bundle",
                                body: .multipart(MultipartBody(parts: parts)))
        return result(of: await api.upload(endpoint, as: ServerSession.self, progress: progress))
    }

    /// Fetches a session back as the one file it was sent as, so it can be played — or handed to
    /// somebody else — on a phone.
    ///
    /// Ben, 2026-09-16: "someone else can share their .ben file with another person on the iphone
    /// and the other person can view it like they had recorded it themselves."
    public func downloadBundle(sessionId: UUID, to destination: URL) async -> Result<URL, FeedActionError> {
        let endpoint = Endpoint(
            .get, "api/field-sessions/\(sessionId.uuidString.lowercased())/bundle")
        return result(of: await api.download(endpoint, to: destination))
    }

    /// Sends one recording, with the digest the device computed so the server can check it.
    public func submitFile(sessionId: UUID, fileURL: URL, relativePath: String,
                           contentType: String,
                           sha256: String?) async -> Result<ServerFile, FeedActionError> {
        var parts: [MultipartBody.Part] = [
            .file("file", filename: (relativePath as NSString).lastPathComponent,
                  contentType: contentType, url: fileURL),
            .field("relativePath", relativePath),
        ]
        if let sha256 { parts.append(.field("sha256", sha256)) }

        let endpoint = Endpoint(
            .post, "api/field-sessions/\(sessionId.uuidString.lowercased())/files",
            body: .multipart(MultipartBody(parts: parts)))
        return result(of: await api.upload(endpoint, as: ServerFile.self))
    }

    public func mySessions() async -> LoadResult<[ServerSession]> {
        await api.load(Endpoint(.get, "api/field-sessions/mine"), as: [ServerSession].self)
    }

    private func result<T: Sendable>(of load: LoadResult<T>) -> Result<T, FeedActionError> {
        switch load {
        case .ok(let value): .success(value)
        case .failed(let reason, _): .failure(.failed(reason: reason))
        case .sessionEnded: .failure(.sessionEnded)
        case .rateLimited(let after): .failure(.rateLimited(retryAfter: after))
        }
    }
}

extension FeedActionError {
    /// What the send screen says when a session didn't go. A failure with no sentence from the server
    /// means the server never answered: the connection dropped or the site couldn't be reached. The
    /// feed's "Couldn't post that" said nothing about what had happened, or what to do (Ben,
    /// 12/06/2026).
    public var sendMessage: String {
        if case .failed(reason: nil) = self {
            return "The connection dropped while sending. Tap Send to try again."
        }
        return message
    }
}
