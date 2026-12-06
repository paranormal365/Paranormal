import Foundation
#if !canImport(FoundationNetworking)

/// Sends a file through iOS's own uploader, so the send carries on while the person is in another
/// app or the phone is locked.
///
/// Ben, 12/06/2026: a 369 MB session stopped with "Couldn't post that" after he switched to Okta to
/// approve a sign-in. An ordinary URLSession belongs to the app, and iOS stops the app a few seconds
/// after it leaves the screen, connection and all. A background session is run by the system instead:
/// the upload keeps going, and iOS wakes the app when it ends so the answer reaches the screen that
/// asked (see `AppDelegate.application(_:handleEventsForBackgroundURLSession:completionHandler:)`).
///
/// What it can't survive: swiping the app away in the app switcher cancels it, by Apple's rule. If
/// iOS itself ends the app while the upload runs, the upload still finishes on the server, but
/// nothing on the phone is waiting for its answer, so the session still offers **Send**; sending it
/// again replaces the server's copy rather than making a second one.
public final class BackgroundUploads: NSObject, @unchecked Sendable {
    /// The identifier iOS knows the session by, across launches.
    public static let identifier = "com.ishaunted.app.uploads"

    /// The one session. A background session must exist exactly once per identifier per process.
    public static let shared = BackgroundUploads()

    private let lock = NSLock()
    private var waiting: [Int: Waiting] = [:]
    private var systemCompletion: (@Sendable () -> Void)?
    private lazy var session: URLSession = {
        let configuration = URLSessionConfiguration.background(withIdentifier: Self.identifier)
        // Started while the person watches, so not something for iOS to hold until the phone is
        // charging on Wi-Fi.
        configuration.isDiscretionary = false
        configuration.sessionSendsLaunchEvents = true
        return URLSession(configuration: configuration, delegate: self, delegateQueue: nil)
    }()

    private struct Waiting {
        var continuation: CheckedContinuation<(Data, HTTPURLResponse), Error>
        var progress: UploadProgressHandler?
        var body = Data()
    }

    private override init() { super.init() }

    /// Uploads `file` as the body of `request`, telling `progress` how many bytes have gone of how
    /// many. Returns when the server has answered.
    public func upload(_ request: URLRequest, fromFile file: URL,
                       progress: UploadProgressHandler?) async throws -> (Data, HTTPURLResponse) {
        let task = session.uploadTask(with: request, fromFile: file)
        return try await withTaskCancellationHandler {
            try await withCheckedThrowingContinuation { continuation in
                lock.withLock {
                    waiting[task.taskIdentifier] = Waiting(continuation: continuation, progress: progress)
                }
                // Cancelled before it started: cancel it here, so the waiter registered above is
                // the one that hears about it.
                if Task.isCancelled { task.cancel() }
                task.resume()
            }
        } onCancel: {
            task.cancel()
        }
    }

    /// iOS woke the app for this session's events. `done` must be called once they've all been
    /// delivered, which `urlSessionDidFinishEvents` does.
    public func handleEvents(for identifier: String, done: @escaping @Sendable () -> Void) {
        guard identifier == Self.identifier else { return done() }
        lock.withLock { systemCompletion = done }
        _ = session  // Reconnects to the session so its events can be delivered.
    }
}

extension BackgroundUploads: URLSessionDataDelegate {
    public func urlSession(_ session: URLSession, task: URLSessionTask, didSendBodyData bytesSent: Int64,
                           totalBytesSent: Int64, totalBytesExpectedToSend: Int64) {
        let progress = lock.withLock { waiting[task.taskIdentifier]?.progress }
        progress?(totalBytesSent, totalBytesExpectedToSend)
    }

    public func urlSession(_ session: URLSession, dataTask: URLSessionDataTask, didReceive data: Data) {
        lock.withLock { waiting[dataTask.taskIdentifier]?.body.append(data) }
    }

    public func urlSession(_ session: URLSession, task: URLSessionTask, didCompleteWithError error: Error?) {
        // Nil when the app was ended and started again while the upload ran: nobody is waiting.
        guard let finished = lock.withLock({ waiting.removeValue(forKey: task.taskIdentifier) }) else { return }
        if let error {
            finished.continuation.resume(throwing: error)
        } else if let http = task.response as? HTTPURLResponse {
            finished.continuation.resume(returning: (finished.body, http))
        } else {
            finished.continuation.resume(throwing: URLError(.badServerResponse))
        }
    }

    public func urlSessionDidFinishEvents(forBackgroundURLSession session: URLSession) {
        let done = lock.withLock { () -> (@Sendable () -> Void)? in
            defer { systemCompletion = nil }
            return systemCompletion
        }
        // UIKit's completion handler belongs on the main thread.
        if let done { DispatchQueue.main.async { done() } }
    }
}
#endif
