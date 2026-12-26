# App Store update: IsHaunted 1.1.12 (build 25)

Started 12/23/2026 on branch `release/ios-1.1.12`, from develop after 1.1.11 was released
(12/17/2026). One app for iPhone, iPad and iPhone Duo.

| | |
|---|---|
| Status | **Released 12/24/2026** (submitted the same day) |
| Version | **1.1.12** (`MARKETING_VERSION`) |
| Build | **25** (`CURRENT_PROJECT_VERSION`). 1.1.11 was 24. |
| Replaces | 1.1.11 (24), released 12/17/2026 |
| Server work first | **None.** |
| Screenshots | **Unchanged.** |
| Help | Changed on this branch ("When something goes wrong" and sending a session). It goes live with the website after approval: rebuild the PDFs then. |
| Checks | 12/23/2026: builds with no warnings; BenKit's 749 tests pass; 29 screen tests pass on the simulator, one of which closes the app mid-recording and finds the sound afterward. Not tried on a phone: calls, the lock screen and the camera need one. |

## 1. What changed

- **A session survives the app closing.** Marks, photos, video and sound reached the session's list only when
  Stop was pressed, and an unfinished sound file can't be opened at all. Now a safety copy of the sound is
  written as it records, video is filmed into the session's own folder, and the next launch puts everything
  back (`SessionRecovery`). Sessions interrupted by older versions are put back together too, once.
- **The microphone is tried again** every five seconds, and when the app comes back, until sound records.
- **Warnings** at the top of the live screen: sound isn't being recorded, the phone is filling up, or readings
  or sound can't be saved. If Stop can't save the session it says so, and Stop can be tapped again.
- **Deleting after sending** is offered only when every recording went in full.
- **Camera:** it counts as running only once it is, and a photo asked for before that is refused instead of
  closing the app. The person map says so when something else takes the camera.

## 2. Before uploading: try it on your phone

1. Install the TestFlight build. Start a session with **Audio** and **Video** on. Talk for a minute, add a
   mark and take a photo.
2. Without tapping Stop, swipe up to the app switcher and swipe IsHaunted away. Open it again and open that
   session: the mark, the photo, the sound and the video are there. The end of the video can be missing up to
   ten seconds.
3. Start another session with **Audio** on and have somebody call you. Answer, talk for a few seconds and hang
   up. The warning at the top goes away and sound records again.
4. Do step 3 again with the phone locked when the call ends.
5. Record an ordinary session of five minutes or more with the phone locked in your pocket, then Stop. The
   sound plays all the way through.
6. Send a session with a smaller video quality chosen. It must not offer to delete the recordings.

If anything is wrong, tell Claude before submitting. A fix means a new build, 26.

## 3. Ship it

1. `scripts/build.sh`, then `scripts/warnings.sh`. Fix anything it lists.
2. Product → **Archive**. In Organizer, choose **IsHaunted 1.1.12 (25)** → **Distribute App** → App Store
   Connect → **Upload**.
3. App Store Connect → IsHaunted → **+ Version** → **1.1.12**. Keep the screenshots, subtitle and
   description.
4. **What's New in This Version**:

   > If the app closes in the middle of a session, your marks, photos, video and sound are there when you open
   > it again. Sound starts again by itself after a call. The app warns you when your phone is running out of
   > space while you record.

5. Select build **25**, then **Add for Review**.
6. When Apple approves it, add ` · ` and the date to the `## 1.1.12` heading in
   `Ben.Web.Services/Changelog/Content/ios.md`, and merge `release/ios-1.1.12` into develop.
