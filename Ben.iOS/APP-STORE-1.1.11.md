# App Store update: IsHaunted 1.1.11 (build 24)

Started 12/17/2026 on branch `release/ios-1.1.11`, from `release/ios-1.1.10` after 1.1.10 was released
(12/07/2026). One app for iPhone, iPad and iPhone Duo.

| | |
|---|---|
| Status | **Released 12/17/2026** |
| Version | **1.1.11** (`MARKETING_VERSION`) |
| Build | **24** (`CURRENT_PROJECT_VERSION`). 1.1.10 was 23. |
| Replaces | 1.1.10 (23), released 12/07/2026 |
| Server work first | **None.** |
| Screenshots | **Unchanged.** |
| Help | Nothing to change: the help doesn't describe turning the person map off mid-session. |
| Checks | `scripts/build.sh` builds with no warnings (12/17/2026), BenKit's 734 tests pass. |

## 1. What changed

- **Turning the person map off while recording froze the app and closed it** (Ben, 12/17/2026). Turning it on
  already waited for the camera to change hands; turning it off didn't. The session's own camera was started
  in the background and its next stretch of video was started at once, before that camera was running.
  Setting up the video waited on the screen's thread for the start (the freeze), and a recording started with
  no running camera raises an exception that ends the app (the crash).
  - `FieldCameraSession.turnOffPersonMap()` now returns only once the camera is running again, trying up to
    three times while ARKit lets it go. If it never comes back, the screen says so instead of hanging.
  - `startClip` refuses, rather than crashing, when the camera has no live picture; the video starts at the
    next chance instead.
  - On the live screen, a second tap on **Person map** waits for the first change to finish.

Not tried on a phone yet: the person map needs the LiDAR camera, and the simulator was unavailable on
12/17/2026 (Xcode's simulator support was out of date).

## 2. Before uploading: try it on your phone

1. Install the TestFlight build. Start a session with **Video** on, in a room, and turn on **Person map**.
2. After half a minute, turn **Person map** off. The picture comes back as the ordinary camera within a
   second or two, and the app keeps going.
3. Turn it on and off twice more, quickly. Nothing freezes.
4. End the session and play it back: the video has every stretch, before, during and after the person map.

If anything is wrong, tell Claude before submitting. A fix means a new build, 25.

## 3. Ship it

1. `scripts/build.sh`, then `scripts/warnings.sh`. Fix anything it lists.
2. Product → **Archive**. In Organizer, choose **IsHaunted 1.1.11 (24)** → **Distribute App** → App Store
   Connect → **Upload**.
3. App Store Connect → IsHaunted → **+ Version** → **1.1.11**. Keep the screenshots, subtitle and
   description.
4. **What's New in This Version**:

   > Fixes a freeze when turning the person map off while a session is recording.

5. Select build **24**, then **Add for Review**.
6. When Apple approves it, add ` · ` and the date to the `## 1.1.11` heading in
   `Ben.Web.Services/Changelog/Content/ios.md`, and merge `release/ios-1.1.11` into develop.
