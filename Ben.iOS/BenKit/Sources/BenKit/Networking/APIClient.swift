import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif

/// The one place requests are built, sent, and mapped into `LoadResult`.
public actor APIClient {
    private let environment: @Sendable () -> APIEnvironment
    private let transport: Transport
    private let tokens: TokenSession

    public init(
        environment: @escaping @Sendable () -> APIEnvironment,
        transport: Transport,
        tokens: TokenSession
    ) {
        self.environment = environment
        self.transport = transport
        self.tokens = tokens
    }

    /// Fetch and decode a value.
    public func load<T: Decodable & Sendable>(_ endpoint: Endpoint, as type: T.Type) async -> LoadResult<T> {
        guard let request = await buildRequest(endpoint) else {
            return .failed(reason: nil)
        }
        do {
            let (data, response) = try await transport.send(request)
            await noteRefusal(response, to: request)
            return ResponseMapping.decode(
                T.self, statusCode: response.statusCode,
                data: data, headers: response.allHeaderFields)
        } catch {
            // Unreachable API. Emphatically NOT "there is nothing here".
            return .failed(reason: nil)
        }
    }

    /// Fetch RAW bytes from an authenticated route — images and other binaries that are not
    /// JSON and are too small to be worth a file on disk. Refusals map exactly as elsewhere,
    /// so a 401 still ends the session rather than looking like an empty image.
    public func loadData(_ endpoint: Endpoint) async -> LoadResult<Data> {
        guard let request = await buildRequest(endpoint) else {
            return .failed(reason: nil)
        }
        do {
            let (data, response) = try await transport.send(request)
            await noteRefusal(response, to: request)
            guard (200..<300).contains(response.statusCode) else {
                return ResponseMapping.failure(
                    statusCode: response.statusCode, data: data,
                    headers: response.allHeaderFields)
            }
            return .ok(data)
        } catch {
            return .failed(reason: nil)
        }
    }

    /// The body and status, UNINTERPRETED — for the few endpoints whose *failures* carry a
    /// structured payload rather than prose. `api/account/register` is the example: it answers
    /// with the same JSON shape for success and for "that name is already taken", and the
    /// prose mapper would replace that sentence with "The server answered 400 (bad request)".
    /// Everything else should use `load`, which maps refusals consistently.
    public func loadRaw(_ endpoint: Endpoint) async -> (data: Data, statusCode: Int)? {
        guard let request = await buildRequest(endpoint) else { return nil }
        do {
            let (data, response) = try await transport.send(request)
            await noteRefusal(response, to: request)
            return (data, response.statusCode)
        } catch {
            return nil
        }
    }

    /// Fire an operation whose success needs no payload (204s, empty 200s).
    public func send(_ endpoint: Endpoint) async -> LoadResult<EmptyBody> {
        await load(endpoint, as: EmptyBody.self)
    }

    /// Download to a caller-owned file (PDFs, case videos — the no-Range routes
    /// where download-then-open is the reliable path). The temp file is moved to
    /// `destination` before returning.
    public func download(_ endpoint: Endpoint, to destination: URL) async -> LoadResult<URL> {
        guard let request = await buildRequest(endpoint) else {
            return .failed(reason: nil)
        }
        do {
            let (tempURL, response) = try await transport.download(request)
            await noteRefusal(response, to: request)
            guard (200..<300).contains(response.statusCode) else {
                let data = (try? Data(contentsOf: tempURL, options: .mappedIfSafe)) ?? Data()
                try? FileManager.default.removeItem(at: tempURL)
                return ResponseMapping.failure(
                    statusCode: response.statusCode, data: data,
                    headers: response.allHeaderFields)
            }
            try? FileManager.default.removeItem(at: destination)
            try FileManager.default.moveItem(at: tempURL, to: destination)
            return .ok(destination)
        } catch {
            return .failed(reason: nil)
        }
    }

    /// Multipart upload composed to a scratch file so memory stays flat even
    /// for video. Decodes the response like `load`.
    public func upload<T: Decodable & Sendable>(
        _ endpoint: Endpoint, as type: T.Type, progress: UploadProgressHandler? = nil
    ) async -> LoadResult<T> {
        guard case .multipart(let multipart) = endpoint.body else {
            assertionFailure("upload() requires a multipart endpoint body")
            return .failed(reason: nil)
        }
        guard var request = await buildRequest(endpoint, omitBody: true) else {
            return .failed(reason: nil)
        }
        request.setValue(multipart.contentTypeHeader, forHTTPHeaderField: "Content-Type")

        let scratch = FileManager.default.temporaryDirectory
            .appendingPathComponent("upload-\(UUID().uuidString)")
        defer { try? FileManager.default.removeItem(at: scratch) }
        do {
            try multipart.write(to: scratch)
            // A large file can take minutes to arrive and the server a while to store it; the
            // default minute of silence would end it while the server is still writing.
            request.timeoutInterval = max(request.timeoutInterval, 600)
            let (data, response) = try await transport.upload(request, fromFile: scratch, progress: progress)
            await noteRefusal(response, to: request)
            return ResponseMapping.decode(
                T.self, statusCode: response.statusCode,
                data: data, headers: response.allHeaderFields)
        } catch {
            return .failed(reason: nil)
        }
    }

    /// `upload`, with the answer UNINTERPRETED — for the upload whose refusal carries a structured
    /// payload: a room's scan answered 409 with the choices the phone offers ("keep it as a
    /// comparison, offer it, discard it"), which the prose mapper would replace with a status line.
    /// Nil when the server could not be reached.
    public func uploadRaw(_ endpoint: Endpoint) async -> (data: Data, statusCode: Int)? {
        guard case .multipart(let multipart) = endpoint.body else {
            assertionFailure("uploadRaw() requires a multipart endpoint body")
            return nil
        }
        guard var request = await buildRequest(endpoint, omitBody: true) else { return nil }
        request.setValue(multipart.contentTypeHeader, forHTTPHeaderField: "Content-Type")

        let scratch = FileManager.default.temporaryDirectory
            .appendingPathComponent("upload-\(UUID().uuidString)")
        defer { try? FileManager.default.removeItem(at: scratch) }
        do {
            try multipart.write(to: scratch)
            let (data, response) = try await transport.upload(request, fromFile: scratch)
            await noteRefusal(response, to: request)
            return (data, response.statusCode)
        } catch {
            return nil
        }
    }

    /// The absolute URL an endpoint resolves to — for handing anonymous media
    /// routes straight to AVPlayer/image loaders.
    public nonisolated func absoluteURL(for endpoint: Endpoint, in environment: APIEnvironment) -> URL? {
        environment.url(for: endpoint)
    }

    /// A 401 on a request that carried a token means the session is gone. One that went out without a token —
    /// because a refresh could not reach the server just then — proves nothing about the session, and ending it
    /// would sign somebody out for having no signal.
    private func noteRefusal(_ response: HTTPURLResponse, to request: URLRequest) async {
        guard response.statusCode == 401,
              let header = request.value(forHTTPHeaderField: "Authorization") else { return }
        // Which token was refused matters: one replaced since this request went out proves nothing.
        let bearer = header.hasPrefix("Bearer ") ? String(header.dropFirst("Bearer ".count)) : header
        await tokens.handleUnauthorized(bearer: bearer)
    }

    private func buildRequest(_ endpoint: Endpoint, omitBody: Bool = false) async -> URLRequest? {
        guard let url = environment().url(for: endpoint) else { return nil }
        var request = URLRequest(url: url)
        request.httpMethod = endpoint.method.rawValue
        request.setValue("application/json", forHTTPHeaderField: "Accept")

        if endpoint.requiresAuth, let token = await tokens.validAccessToken() {
            request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")
        }

        if !omitBody, case .json(let data) = endpoint.body {
            request.setValue("application/json", forHTTPHeaderField: "Content-Type")
            request.httpBody = data
        }
        return request
    }
}
