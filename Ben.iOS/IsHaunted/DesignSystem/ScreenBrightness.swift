import SwiftUI
import UIKit

/// Holds the screen IsHaunted is on at one brightness, and gives that screen its own brightness back
/// afterwards. It works on the screen the app's window is on, never a screen picked for the whole
/// phone: an iPhone Duo has two, and folding or opening it moves the app from one to the other. When
/// that happens while the brightness is held, the screen left behind gets its brightness back and
/// the one the app moved to is held instead.
///
/// The screen comes from `WindowScreenReader`, placed in the view's background.
@MainActor
final class ScreenBrightness {
    private var screen: UIScreen?
    /// The brightness wanted while held; nil when not held.
    private var level: CGFloat?
    /// What the held screen was before, to give back.
    private var before: CGFloat?

    /// The app's window is now on this screen. A window that has gone away (nil) changes nothing:
    /// a full-screen cover takes the view beneath it out of the window, and that is not the person
    /// leaving. Each screen says when to let go with `release()`.
    func moved(to newScreen: UIScreen?) {
        guard let newScreen, newScreen !== screen else { return }
        giveBack()
        screen = newScreen
        apply()
    }

    func hold(at level: CGFloat) {
        self.level = level
        apply()
    }

    func release() {
        level = nil
        giveBack()
    }

    private func apply() {
        guard let screen, let level else { return }
        if before == nil { before = screen.brightness }
        screen.brightness = level
    }

    private func giveBack() {
        guard let screen, let before else { return }
        screen.brightness = before
        self.before = nil
    }
}

/// Reports the screen the view's window is on: when it first appears, and again whenever the
/// window changes size, which is what folding or opening an iPhone Duo does.
struct WindowScreenReader: UIViewRepresentable {
    let found: @MainActor (UIScreen?) -> Void

    func makeUIView(context: Context) -> ScreenWatchingView {
        let view = ScreenWatchingView()
        view.isUserInteractionEnabled = false
        view.found = found
        return view
    }

    func updateUIView(_ view: ScreenWatchingView, context: Context) {
        view.found = found
    }

    final class ScreenWatchingView: UIView {
        var found: (@MainActor (UIScreen?) -> Void)?
        private weak var reported: UIScreen?

        override func didMoveToWindow() {
            super.didMoveToWindow()
            report()
        }

        override func layoutSubviews() {
            super.layoutSubviews()
            report()
        }

        private func report() {
            let screen = window?.windowScene?.screen
            guard screen !== reported else { return }
            reported = screen
            found?(screen)
        }
    }
}
