# App Store update: IsHaunted 1.1.9 (build 22)

Started 12/03/2026 on branch `release/ios-1.1.9`, made ready 12/05/2026. One app for iPhone, iPad and
iPhone Duo.

| | |
|---|---|
| Version | **1.1.9** (`MARKETING_VERSION`) |
| Build | **22** (`CURRENT_PROJECT_VERSION`). Archived and uploaded as 22 on 12/05/2026, with no warnings. 1.1.8 was 21. |
| Replaces | 1.1.8 (21), approved 12/04/2026 |
| Server work first | **None.** The site's large-uploads fix has been live since 12/03/2026. The bar is worked out on the phone. |
| Screenshots | **Unchanged.** The bar only shows while a session sends, and no store screenshot shows that. |
| Help | `APP-STORE-1.1.9-HELP.md`, when 1.1.9 is live. |
| Checks | `scripts/build.sh` builds with no warnings (`scripts/warnings.sh`, 12/05/2026), BenKit's 731 tests pass. Run `scripts/warnings.sh` again after the archive. |

## 1. What changed

- **A progress bar while a session sends** (Ben, 12/03/2026). Under **Send**: the bar, how much has gone of
  how much, how fast, about how long is left, then *The site is storing it…* once every byte is there.
  Before, there was only a spinner.
- **The send screen can't be swiped away mid-send.** Done was already grayed out while sending, but a swipe
  down closed the sheet and left the send going with nothing to show it. Every other busy sheet in the app
  was already locked this way.

**iPhone Duo** (checked 12/05/2026 against Apple's guide for apps whose window changes size):

- **Folding or opening mid-send.** Folding or opening the Duo swaps the whole layout (tab bar when folded,
  side menu when open), which rebuilds every screen and closes the send sheet. The send itself carried on,
  but opened again, the screen showed no bar and offered **Send** a second time. The send now belongs to the
  app, not the screen: opened again, it shows that send's bar and keeps **Send** grayed out until it's done.
- **Blackout and the event pass.** Blacking out the screen during a session, and the full brightness while
  an event pass is open, set the brightness of a screen picked for the whole phone. On a Duo that can be the
  screen you're not looking at. They now use the screen IsHaunted is on, follow it when the phone is folded
  or opened, and give the other screen its brightness back.
- **Already right, left alone:** the launch screen, the iPad turning all four ways, and no
  `UIRequiresFullScreen`. The Person map turns the camera's picture by which way the phone is held, which is
  about the camera, not the layout. The update check says "This iPad" or "This iPhone" by the kind of device.

Not tried yet: folding the Duo mid-send. simctl has no hinge control, and the simulator panel's access
request went unanswered on 12/05/2026. The steps are in section 2.

## 2. Before uploading: try it

**On your iPhone 15 Pro Max** (Claude installs this build from the Mac)
1. Open a session with video in it (the long Vanderbilt one is a good test) and tap **Send**. The bar
   moves, the line under it counts up, and after a few seconds it shows the speed and the time left.
2. While it sends, try to swipe the sheet down. It stays.
3. When every byte has gone it says the site is storing it, then the screen says it's sent.
4. Start a session, black the screen out, tap to bring it back. The brightness is what it was.

**On the iPhone Duo** (the simulator is fine; it needs you signed in, so this one is yours)
5. Open, start sending a session, then fold the phone. The send screen closes. Open the session and the send
   screen again: the bar is there, still moving, and **Send** is grayed out until it finishes.
6. Do the same from folded to open.
7. Black out the screen in a session, fold the phone, then tap to bring it back. The screen you're using
   comes back at its own brightness. Open the phone: the inner screen is at its own brightness too.

If anything is wrong, tell Claude before uploading. A fix means a new build, 23.

## 3. Ship it

1. `scripts/build.sh`, then `scripts/warnings.sh`. Fix anything it lists.
2. Product → **Archive**. In Organizer, choose **IsHaunted 1.1.9 (22)** → **Distribute App** → App Store
   Connect → **Upload**.
3. App Store Connect → IsHaunted → **+ Version** → **1.1.9**. Keep the screenshots, subtitle and description.
4. **What's New in This Version**:

   > Sending a session now shows a progress bar: how much has gone, how fast, and about how long is left.
   > On iPhone Duo, a send carries on when you fold or open the phone, and blacking out the screen works on
   > whichever screen you're using.

   **Promotional text:** unchanged.

   **Description:** unchanged.

5. Select build **22**, then **Add for Review**. Submitted 12/05/2026. Approved and released 12/06/2026.
6. When Apple approves it, add ` · ` and the date to the `## 1.1.9` heading in
   `Ben.Web.Services/Changelog/Content/ios.md`, then put in the help from `APP-STORE-1.1.9-HELP.md`.
