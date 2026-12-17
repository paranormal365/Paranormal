import Foundation
import SwiftUI
import BenKit

/// The app's composition root. One instance for the process; environments can
/// be switched at runtime from Developer Settings (which clears the session).
@Observable
@MainActor
final class AppDependencies {
    private let environmentStore = APIEnvironmentStore()

    private(set) var environment: APIEnvironment
    let tokens: TokenSession
    let api: APIClient
    let session: SessionStore
    let appleSignIn: AppleSignInClient
    /// Field sessions live on the DEVICE, so this one is built here rather than per-screen: a
    /// recording session has to outlive whatever screen started it.
    let fieldKit: FieldSessionStore
    let fieldUpload: FieldUploadClient
    /// The feed's write surface (item 186 F2–F7) — one instance, shared by every screen
    /// that can post, like, follow or report.
    let feedActions: FeedActions
    /// What's waiting on the signed-in person — shared, because the tab badge and the
    /// notifications screen must never show different numbers.
    let notifications: NotificationsStore
    /// Images behind a bearer token (case files) — AsyncImage cannot carry one.
    let imageLoader: AuthenticatedImageLoader
    /// Getting an account and looking after it (Slice 8).
    let accountActions: AccountActions
    let archiveActions: ArchiveActions
    /// A lead's Launch and everybody else's Join (item 252).
    let fieldLaunches: FieldLaunchActions
    /// Published sessions near a point or by a place's name, and their public copies.
    let publicArchive: PublicArchiveClient
    /// Sessions on their way to the site, and how far each has got. Kept here rather than on the
    /// send screen, which an iPhone Duo folding or opening rebuilds while the send carries on.
    var sending: [UUID: UploadProgress] = [:]

    /// The guest's own copy of what they offered at somebody's public event (2026-08-31).
    let evidenceActions: EvidenceActions

    /// Which parts of the app apply to this person — the server decides, the shell renders it.
    let surfaces: SurfacesStore

    /// A place's room scans on the server, and the scans kept on this phone until it has them
    /// (LiDAR plan).
    let placeScans: PlaceScanClient
    let scanStore = ScanStore.applicationSupport()

    /// Sends room posts kept for a signal, and keeps the Share Extension's list of events (item 235 phase 14d).
    @ObservationIgnored private(set) lazy var roomOutbox = RoomOutboxDrain(dependencies: self)

    /// Written by the shared holder so every request follows a switch instantly.
    private let environmentBox: EnvironmentBox

    init() {
        let box = EnvironmentBox(environmentStore.load())
        self.environmentBox = box
        self.environment = box.value

        // A session's file goes through iOS's own uploader, so it keeps sending in another app
        // (Ben, 12/06/2026). Everything else stays on the ordinary session.
        let transport = URLSessionTransport(background: .shared)
        let tokens = TokenSession(
            storage: KeychainTokenStorage(),
            transport: transport,
            environment: { box.value })
        self.tokens = tokens
        let api = APIClient(
            environment: { box.value },
            transport: transport,
            tokens: tokens)
        self.api = api
        self.session = SessionStore(
            auth: IdentityAuthClient(environment: { box.value }, transport: transport),
            tokens: tokens,
            api: api,
            identity: FileIdentityStorage.applicationSupport())
        self.feedActions = FeedActions(api: api)
        self.notifications = NotificationsStore(api: api)
        self.imageLoader = AuthenticatedImageLoader(api: api)
        self.accountActions = AccountActions(api: api)
        self.archiveActions = ArchiveActions(api: api)
        self.fieldLaunches = FieldLaunchActions(api: api)
        self.publicArchive = PublicArchiveClient(api: api)
        self.evidenceActions = EvidenceActions(api: api)
        self.surfaces = SurfacesStore(api: api)
        self.placeScans = PlaceScanClient(api: api)
        #if DEBUG
        // A simulator has no LiDAR: these stand a fixture in for the sensor so the scanning screens
        // can be reached and tested at all.
        let arguments = ProcessInfo.processInfo.arguments
        LidarSupport.simulated = arguments.contains("-scanFakeRoom") || arguments.contains("-figureFake")
        // The person map's switch is remembered; a run on the stand-in starts with it off, so a
        // test turns it on at a moment it knows.
        if arguments.contains("-figureFake") { UserDefaults.standard.removeObject(forKey: "fieldkit.person-map") }
        #endif
        self.appleSignIn = AppleSignInClient(api: api, tokens: tokens)
        // Saved event passes, and a door's guest lists and kept arrivals, belong to the person who signed in, not to
        // the phone (item 235 phase 14).
        // Before the tokens go: this phone stops being pushed for the person leaving it (item 252).
        self.session.beforeSignOut = { await PushRegistrar.shared.signingOut() }
        self.session.onDeliberateSignOut = {
            PassCache.applicationSupport().removeAll()
            DoorCache.applicationSupport().removeAll()
            // Photos waiting to send, and what the Share Extension offers, are the person's who signed out.
            RoomOutbox.shared().removeAll()
            RoomCache.applicationSupport().removeAll()
            ShareableEvents.shared().removeAll()
        }
// The instruments are built ONCE, here on the main actor, because CoreMotion and UIDevice
        // want it — then handed to the store as a value it can hold. A simulator has no
        // magnetometer, so a debug build with `-fieldKitFakeSensors` gets scripted ones instead;
        // a gauge nobody can watch move is a gauge nobody has checked.
        let suite: SensorSuite
        #if DEBUG
        suite = FakeSensors.isEnabled ? FakeSensors.suite() : LiveSensors.suite()
        #else
        suite = LiveSensors.suite()
        #endif
        self.fieldKit = FieldSessionStore.live(sensors: { suite })
        self.fieldUpload = FieldUploadClient(api: api)
    }

    /// Switching environments must clear the session — a Dev token means
    /// nothing to UAT, and serving it there would just burn a 401.
    func switchEnvironment(to newEnvironment: APIEnvironment) async {
        environmentBox.value = newEnvironment
        environment = newEnvironment
        environmentStore.save(newEnvironment)
        await session.signOut()
        URLSession.benShared.configuration.urlCache?.removeAllCachedResponses()
    }
}

/// A tiny lock-guarded box so the `@Sendable` environment closures handed to
/// the actors always read the current choice.
final class EnvironmentBox: @unchecked Sendable {
    private let lock = NSLock()
    private var _value: APIEnvironment

    init(_ value: APIEnvironment) {
        self._value = value
    }

    var value: APIEnvironment {
        get { lock.withLock { _value } }
        set { lock.withLock { _value = newValue } }
    }
}
