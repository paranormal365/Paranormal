import XCTest

/// The pictures for the help's LiDAR sections (Person map, Scanning a room, Finding what moved,
/// Walking through a scan), taken in the simulator's stand-in room: the simulator has no LiDAR, so
/// `-scanFakeRoom` and `-figureFake` stand in for the sensor and the camera, as in
/// `RoomScanUITests` and `PersonMapUITests`. Each picture is an attachment named for the file it
/// becomes in `wwwroot/help/media/the-mobile-apps/`.
///
/// Skipped unless `TEST_RUNNER_BEN_SCREENSHOTS=1`, like `HelpMediaCaptureTests`. The scan needs an
/// API with the place-scan routes and a seeded account on it (never the live site):
///
///     TEST_RUNNER_BEN_API_BASE_URL=http://localhost:5252
///     TEST_RUNNER_BEN_MEMBER_PASSWORD (from scripts/seeded-passwords.sh)
///     TEST_RUNNER_BEN_CAPTURE_ROOM=Parlor   (optional; a room this database has not scanned yet)
@MainActor
final class HelpLidarCaptureTests: XCTestCase {
    private var environment: [String: String] { ProcessInfo.processInfo.environment }

    nonisolated override func setUpWithError() throws {
        let environment = ProcessInfo.processInfo.environment
        guard environment["BEN_SCREENSHOTS"] == "1" else {
            throw XCTSkip("screenshot capture runs only when asked — set TEST_RUNNER_BEN_SCREENSHOTS=1")
        }
        guard let base = environment["BEN_API_BASE_URL"], !base.isEmpty else {
            throw XCTSkip("set TEST_RUNNER_BEN_API_BASE_URL — without it the app could reach the live site")
        }
        continueAfterFailure = false
    }

    private func snap(_ name: String, _ app: XCUIApplication) {
        Thread.sleep(forTimeInterval: 1.5)   // let animations and the camera picture settle
        let attachment = XCTAttachment(screenshot: app.screenshot())
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)
    }

    private func launch(_ extra: [String]) -> XCUIApplication {
        let app = XCUIApplication()
        app.launchArguments = ["-apiBaseURL", environment["BEN_API_BASE_URL"] ?? ""] + extra
        app.launch()
        return app
    }

    /// Scrolls until the element can be tapped, so the picture shows it.
    private func bringIntoView(_ element: XCUIElement, in app: XCUIApplication) {
        for _ in 0..<6 where !(element.exists && element.isHittable) { app.swipeUp() }
    }

    private func startRecording(_ app: XCUIApplication) {
        XCTAssertTrue(AppNavigator.openSection("Paranormal", in: app))
        AppNavigator.startNewSession(in: app)
        XCTAssertTrue(app.buttons["confirm-start-session"].waitForExistence(timeout: 15))
        app.buttons["confirm-start-session"].tap()
        XCTAssertTrue(app.buttons["start-recording"].waitForExistence(timeout: 15))
        app.buttons["start-recording"].tap()
    }

    /// The viewfinder with the figure, then with an unexplained shape, then the review drawing the figure.
    func testCapturePersonMap() throws {
        // Signed in, or a "Your session ended" banner sits over the top of both pictures.
        let password = TestSecrets.required("BEN_MEMBER_PASSWORD")
        let app = launch(["-fieldKitFakeSensors", "-figureFake", "-autoSignIn", "james.thornton@benco.dev:\(password)"])
        startRecording(app)
        let video = app.switches["channel-video"]
        XCTAssertTrue(video.waitForExistence(timeout: 20))
        video.tap()
        XCTAssertTrue(app.otherElements["camera-preview"].waitForExistence(timeout: 15))

        // The viewfinder and the switch on screen together, so turning the person map on doesn't
        // scroll the camera picture away while the stand-in person crosses it.
        let toggle = app.switches["figure-overlay"]
        XCTAssertTrue(toggle.waitForExistence(timeout: 10))
        let preview = app.otherElements["camera-preview"]
        for _ in 0..<4 where !toggle.isHittable { app.swipeUp() }
        for _ in 0..<4 where preview.frame.minY < 0 { app.swipeDown() }
        toggle.coordinate(withNormalizedOffset: CGVector(dx: 0.93, dy: 0.5)).tap()
        let walking = app.otherElements["person-map-figure"]
        XCTAssertTrue(walking.waitForExistence(timeout: 20))
        Thread.sleep(forTimeInterval: 0.5)
        let attachment = XCTAttachment(screenshot: app.screenshot())   // at once: the person keeps walking
        attachment.name = "iphone-person-map"
        attachment.lifetime = .keepAlways
        add(attachment)
        XCTAssertTrue(app.otherElements["person-map-shape"].waitForExistence(timeout: 20))
        snap("iphone-person-map-shape", app)

        app.buttons["stop-field-session"].tap()
        XCTAssertTrue(app.buttons["replay-play"].waitForExistence(timeout: 30))
        let figure = app.buttons.matching(NSPredicate(format: "identifier == 'replay-marker-row' AND label CONTAINS 'Figure seen'")).firstMatch
        XCTAssertTrue(figure.waitForExistence(timeout: 15))
        figure.tap()
        let play = app.buttons["replay-play"]
        play.tap()
        // Played from three seconds before the mark until the figure is drawn; that can be a while
        // when the figure came at the very start of a stretch of video.
        XCTAssertTrue(app.descendants(matching: .any).matching(identifier: "replay-figure").firstMatch
            .waitForExistence(timeout: 30))
        play.tap()
        let drawn = app.descendants(matching: .any).matching(identifier: "replay-figure").firstMatch
        for _ in 0..<6 where !(drawn.isHittable && drawn.frame.minY >= 0) { app.swipeDown() }
        snap("iphone-person-map-review", app)
    }

    /// The scan panel, What to keep, then a comparison and what changed.
    func testCaptureRoomScan() throws {
        let password = TestSecrets.required("BEN_MEMBER_PASSWORD")
        let app = launch(["-scanFakeRoom", "-autoSignIn", "james.thornton@benco.dev:\(password)"])
        startRecording(app)

        let room = environment["BEN_CAPTURE_ROOM"] ?? "Parlor"
        let roomBar = app.descendants(matching: .any).matching(identifier: "room-bar").firstMatch
        XCTAssertTrue(roomBar.waitForExistence(timeout: 20))
        roomBar.tap()
        let field = app.textFields["room-name-field"]
        XCTAssertTrue(field.waitForExistence(timeout: 10))
        AppNavigator.replaceText(in: field, with: room)
        app.buttons["room-save"].tap()

        let choose = app.buttons["scan-choose-place-button"]
        if choose.waitForExistence(timeout: 20) {
            choose.tap()
            let name = app.textFields["scan-place-name"]
            XCTAssertTrue(name.waitForExistence(timeout: 15))
            name.tap(); name.typeText("The Riverside Inn")
            app.textFields["scan-place-city"].tap(); app.textFields["scan-place-city"].typeText("Nashville")
            app.textFields["scan-place-state"].tap(); app.textFields["scan-place-state"].typeText("TN")
            app.buttons["scan-place-save"].tap()
        }

        let scan = app.buttons["scan-room"]
        XCTAssertTrue(scan.waitForExistence(timeout: 20), "\(room) should not be scanned yet; pick another BEN_CAPTURE_ROOM")
        bringIntoView(scan, in: app)
        snap("iphone-scan-panel", app)
        scan.tap()

        let done = app.buttons["scan-done"]
        XCTAssertTrue(done.waitForExistence(timeout: 15))
        expectation(for: NSPredicate(format: "isEnabled == true"), evaluatedWith: done)
        waitForExpectations(timeout: 10)
        done.tap()

        let pictures = app.buttons["scan-retention-pictures"]
        XCTAssertTrue(pictures.waitForExistence(timeout: 15))
        snap("iphone-scan-keep", app)
        pictures.tap()

        XCTAssertTrue(app.descendants(matching: .any).matching(identifier: "scan-result").firstMatch
            .waitForExistence(timeout: 90))
        // No picture of the walk-through: the stand-in room has no real model, so it draws as a flat
        // gray box, and the help promises a room in color from its pictures (12/06/2026).
        app.buttons["scan-result-done"].tap()

        let compare = app.buttons["compare-room"]
        XCTAssertTrue(compare.waitForExistence(timeout: 20))
        compare.tap()
        let compareDone = app.buttons["compare-done"]
        XCTAssertTrue(compareDone.waitForExistence(timeout: 30))
        compareDone.tap()

        let chair = app.buttons.matching(identifier: "scan-change-pin")
            .containing(NSPredicate(format: "label CONTAINS[c] 'chair moved'")).firstMatch
        XCTAssertTrue(chair.waitForExistence(timeout: 60))
        snap("iphone-scan-changes", app)
    }
}
