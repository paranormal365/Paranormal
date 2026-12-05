# App Store update: IsHaunted 1.1.8 (build 21)

Started 11/21/2026 on branch `release/ios-1.1.8`, from `feature/session-rooms`. One app for iPhone, iPad and
iPhone Duo.

| | |
|---|---|
| Version | **1.1.8** (`MARKETING_VERSION`) |
| Build | **21** (`CURRENT_PROJECT_VERSION`). Archived as 19; Xcode's upload renumbered it 21 (11/23/2026). 1.1.7 was 18. |
| Replaces | 1.1.7 (18), released 10/24/2026 |
| Server work first | **Deploy the website and web API with the session rooms first.** Before that, **Which room?** after publishing says it couldn't load. The LiDAR scans already work against the live site (PlaceScans was applied 10/29/2026). |
| Screenshots | **Unchanged.** None of the store screenshots shows the screens that changed. |
| Help | `APP-STORE-1.1.8-HELP.md`, when 1.1.8 is live. |
| Checks | `scripts/build.sh` builds, BenKit's 723 tests pass. Run `scripts/warnings.sh` after the archive. |

## 1. What changed

- **Which room?** After **Add to the public archive**, the app lists the place's rooms (its public ones, and
  your own groups' rooms there) to tap, or a name can be typed. See
  `ProjectNotes/FeatureHistory/README-session-rooms.md`.
- **A single nearby public place is offered.** The New session sheet showed nearby places as buttons only when
  there were two or more, and filled in the name only within a quarter mile. A campus whose map point was
  further away was never offered.
- **What publishing shares.** Sending and publishing said photos and audio stay private and that it could be
  undone at any time. They now say the photos, video and audio you chose to send go with the readings, and only
  a paid plan can take a session back out.
- **Review fixes** from late October: Next and Previous mark while playing, a recording taking over from one
  still playing, and the time zone a session was recorded in.
- **LiDAR (iPhone Pro and iPad Pro):** **Scan this room**, **Compare this room**, and **Person map**. See
  `ProjectNotes/FeatureHistory/README-ios-lidar-scanning.md`. These have not been tried on a real phone yet,
  so section 2 comes first. Fixed while writing their help (11/21/2026):
  - A scan kept on the phone with no signal could never be sent later. The scan panel now offers
    **Send your scan of** the room.
  - **Keep it as a comparison** only said so. It now compares the scan with the room's scan.
  - **Try sending it now** always sent *Model and pictures*. It now keeps what the person chose.
  - The room stayed held for 20 minutes after the sheet closed. It's now let go.
  - **Scan this room** was offered where the site says the person may not scan. It's now grayed out with
    the reason.
  - The person map could check shapes against the previous room's scan after changing rooms.
  - The no-LiDAR message said "This iPhone" on an iPad too.
  - Still unknown until tried on a phone: whether the session's video carries on through a scan (step 8 of
    *Try it on your phone*).
  - **Sizes** in Profile: centimeters and meters (the default), or feet and inches. Ben chose this
    11/21/2026. Only the words change; what's measured and sent to the site stays metric.

## 2. Before uploading: try it on your phone

Your iPhone 15 Pro Max has LiDAR. Claude installs this build on it from the Mac. Do this after the site is
deployed, since the room step needs it.

**The room step**
1. Record a short session at a public place, send it, and tap **Add to the public archive**.
2. Pick the place. **Which room?** appears: tap a room, or type one and tap **Save**. It says *Recorded in …*.
3. On the website, the place's page lists the session with that room, and the room's button shows only it.

**Nearby place**
4. Start a new session near one public place, more than a quarter mile from its pin (the middle of a campus
   is a good test). Its name is offered as a button under *Where are you?*

**LiDAR:** the steps are in `APP-STORE-1.1.8-HELP.md`, under *Try it on your phone*.

If anything is wrong, tell Claude before uploading. A fix means a new build, 20.

## 3. Ship it

1. `scripts/build.sh`, then `scripts/warnings.sh`. Fix anything it lists.
2. Product → **Archive**. In Organizer, choose **IsHaunted 1.1.8 (19)** → **Distribute App** → App Store
   Connect → **Upload**.
3. App Store Connect → IsHaunted → **+ Version** → **1.1.8**. Keep the screenshots, subtitle and description.
4. **What's New in This Version**:

   > Say which room you recorded in when you add a session to a place's public archive. On iPhone Pro and
   > iPad Pro, scan a room, compare it later to see what moved, and turn on the person map to outline anyone
   > in view. Sizes read in centimeters or feet, your choice. Plus fixes to session playback and to
   > finding the place you're at.

   **Promotional text** (163 of 170; changes any time without a review):

   > Scan a room with LiDAR, compare it later to see what moved, and turn on the person map to outline
   > anyone in view. Then add each session to its place, room by room.

   **Description:** the one in `APP-STORE.md`, with a new *On iPhone Pro and iPad Pro* section after
   *In the field*, and the archive's first line made true to what's shared (11/23/2026).

5. Select build **21**, then **Add for Review**. Submitted 11/23/2026.
6. Add ` · ` and the date to the `## 1.1.8` heading in `Ben.Web.Services/Changelog/Content/ios.md`.
