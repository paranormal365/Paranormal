# App Store update: IsHaunted 1.1.10 (build 23)

Started 12/06/2026 on branch `release/ios-1.1.10`, from develop after 1.1.9. One app for iPhone, iPad and
iPhone Duo.

| | |
|---|---|
| Version | **1.1.10** (`MARKETING_VERSION`) |
| Build | **23** (`CURRENT_PROJECT_VERSION`). 1.1.9 was 22. |
| Replaces | 1.1.9 (22), approved and released 12/06/2026 |
| Server work first | **None.** |
| Screenshots | **Unchanged.** |
| Help | `APP-STORE-1.1.10-HELP.md`, when 1.1.10 is live. |
| Checks | `scripts/build.sh` builds with no warnings (`scripts/warnings.sh`, 12/06/2026), BenKit's 734 tests pass. Run `scripts/warnings.sh` again after the archive. |

## 1. What changed

- **A session keeps sending in another app** (Ben, 12/06/2026: the 369 MB Vanderbilt session stopped with
  "Couldn't post that" after he switched to Okta). The session's file now goes through iOS's own uploader
  (`BackgroundUploads`), which keeps going while IsHaunted is in the background or the phone is locked, and
  wakes the app when the server answers, so the screen marks it sent. Every other request stays as it was.
  Under the bar: *It keeps sending if you switch apps or lock the phone.* (was *Keep IsHaunted open until
  it's sent.*)
  - Swiping IsHaunted away in the app switcher still stops it. That's Apple's rule for every app.
  - If iOS itself ends the app mid-send, the file still arrives, but the phone wasn't there for the
    answer, so it still offers **Send**. Sending again replaces the server's copy; it never makes two.
  - Checked 12/06/2026 against a local server: a 50 MB file arrived whole, the answer came back, and the
    bar's numbers came through.
- **What a failed send says.** A send the server never answered said the feed's *Couldn't post that. Try
  again in a moment.* It now says *The connection dropped while sending. Tap Send to try again.* A refusal
  the server wrote itself (too big, signed out) is shown as before.
- **The person map's label near the right edge** is no longer cut off (website 2.23.3, 12/06/2026).

## 2. Before uploading: try it on your phone

1. Install the TestFlight build. Record a minute or two with a recording, then **Send** it.
2. As soon as the bar moves, switch to another app for a minute, then come back. The bar has carried on
   (or the session says it was sent).
3. Do it again, this time locking the phone instead.
4. Turn on Airplane Mode mid-send. It says *The connection dropped while sending. Tap Send to try again.*
   Turn it off and tap **Send**: it goes, and on the website the session is there once, not twice.

If anything is wrong, tell Claude before submitting. A fix means a new build, 24.

## 3. Ship it

1. `scripts/build.sh`, then `scripts/warnings.sh`. Fix anything it lists.
2. Product → **Archive**. In Organizer, choose **IsHaunted 1.1.10 (23)** → **Distribute App** → App Store
   Connect → **Upload**.
3. App Store Connect → IsHaunted → **+ Version** → **1.1.10**. Keep the screenshots, subtitle and
   description.
4. **What's New in This Version**:

   > A session now keeps sending while you're in another app or the phone is locked. If the connection drops,
   > it says so, and tapping Send picks it up again. Plus a fix to the person map's labels near the edge.

   **Promotional text:** unchanged. **Description:** unchanged.

5. Select build **23**, then **Add for Review**. Released 12/07/2026.
6. When Apple approves it, add ` · ` and the date to the `## 1.1.10` heading in
   `Ben.Web.Services/Changelog/Content/ios.md`, then put in the help from `APP-STORE-1.1.10-HELP.md`.
