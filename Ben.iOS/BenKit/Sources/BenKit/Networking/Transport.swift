import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif

/// The seam between `APIClient`/`TokenSession` and the network. `MockTransport`
/// (BenKitTestSupport) implements this so every unit test runs without a socket.
///
/// **Debugging: every request passes here.** A breakpoint in `URLSessionTransport.send`,
/// `download` or `upload` sees each call the app makes — including the token refresh, which
/// `TokenSession` sends directly rather than through `APIClient`. In the debugger,
/// `po request.url` and `po String(data: request.httpBody ?? Data(), encoding: .utf8)` show what
/// went; after the `await`, `po response.statusCode` and `po String(data: data, encoding: .utf8)`
/// show what came back. The app writes no log of its own, so this is where a request is watched.
public protocol Transport: Sendable {
    func send(_ request: URLRequest) async throws -> (Data, HTTPURLResponse)
    /// Downloads to a temporary file the caller must move or consume promptly.
    func download(_ request: URLRequest) async throws -> (URL, HTTPURLResponse)
    func upload(_ request: URLRequest, fromFile file: URL) async throws -> (Data, HTTPURLResponse)
    /// `upload`, telling `progress` how many bytes have gone of how many as they go.
    func upload(_ request: URLRequest, fromFile file: URL,
                progress: UploadProgressHandler?) async throws -> (Data, HTTPURLResponse)
}

/// Bytes sent so far, and the total. Called on any thread.
public typealias UploadProgressHandler = @Sendable (_ sent: Int64, _ total: Int64) -> Void

extension Transport {
    /// A transport that can't report progress (the tests' stand-in) just sends.
    public func upload(_ request: URLRequest, fromFile file: URL,
                       progress: UploadProgressHandler?) async throws -> (Data, HTTPURLResponse) {
        try await upload(request, fromFile: file)
    }
}

public struct URLSessionTransport: Transport {
    private let session: URLSession
    #if !canImport(FoundationNetworking)
    private let background: BackgroundUploads?
    #endif

    /// `background`, when given, sends every upload that reports progress (a session's file) through
    /// iOS's own uploader, so it carries on in another app or with the phone locked. See
    /// `BackgroundUploads`.
    #if !canImport(FoundationNetworking)
    public init(session: URLSession = .benShared, background: BackgroundUploads? = nil) {
        self.session = session
        self.background = background
    }
    #else
    public init(session: URLSession = .benShared) {
        self.session = session
    }
    #endif

    public func send(_ request: URLRequest) async throws -> (Data, HTTPURLResponse) {
        let (data, response) = try await session.data(for: request)
        return (data, try Self.http(response))
    }

    public func download(_ request: URLRequest) async throws -> (URL, HTTPURLResponse) {
        let (url, response) = try await session.download(for: request)
        return (url, try Self.http(response))
    }

    public func upload(_ request: URLRequest, fromFile file: URL) async throws -> (Data, HTTPURLResponse) {
        let (data, response) = try await session.upload(for: request, fromFile: file)
        return (data, try Self.http(response))
    }

    public func upload(_ request: URLRequest, fromFile file: URL,
                       progress: UploadProgressHandler?) async throws -> (Data, HTTPURLResponse) {
        guard let progress else { return try await upload(request, fromFile: file) }
        #if !canImport(FoundationNetworking)
        if let background {
            return try await background.upload(request, fromFile: file, progress: progress)
        }
        #endif
        let (data, response) = try await session.upload(
            for: request, fromFile: file, delegate: UploadProgressDelegate(progress))
        return (data, try Self.http(response))
    }

    private static func http(_ response: URLResponse) throws -> HTTPURLResponse {
        guard let http = response as? HTTPURLResponse else {
            throw URLError(.badServerResponse)
        }
        return http
    }
}

/// Passes the bytes a task has sent to a handler (Ben, 12/03/2026: "there is no indicator to how fast
/// it is being transferred, how much has transferred and how much total").
private final class UploadProgressDelegate: NSObject, URLSessionTaskDelegate, Sendable {
    private let handler: UploadProgressHandler
    init(_ handler: @escaping UploadProgressHandler) { self.handler = handler }

    func urlSession(_ session: URLSession, task: URLSessionTask, didSendBodyData bytesSent: Int64,
                    totalBytesSent: Int64, totalBytesExpectedToSend: Int64) {
        handler(totalBytesSent, totalBytesExpectedToSend)
    }
}

extension URLSession {
    /// The app-wide session: a dedicated URLCache (20 MB memory / 200 MB disk)
    /// honoring server cache headers — feed images and event lists benefit with
    /// zero schema work (the Phase-1 offline posture).
    public static let benShared: URLSession = {
        let configuration = URLSessionConfiguration.default
        configuration.urlCache = URLCache(
            memoryCapacity: 20 * 1024 * 1024,
            diskCapacity: 200 * 1024 * 1024)
        configuration.requestCachePolicy = .useProtocolCachePolicy
        return URLSession(configuration: configuration)
    }()
}
