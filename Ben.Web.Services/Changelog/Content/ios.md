# iOS changes

This file is PUBLIC. It is rendered anonymously at `/changes`, so every line has to be safe for a
stranger to read.

**What goes in:** what changed in the app, as somebody holding the phone would describe it.

**What never goes in:** how a security fix worked, internal names for files, branches or servers,
anybody's name, any group or case, and anything that only means something to whoever wrote the
code.

**Shape:** one `## x.y.z` heading per version, newest first, each followed by `- ` lines. The
date the version was released can follow a middle dot — `## 2.4.1 · 2026-09-18` — and is shown when
it is there, but the version is what is tracked. Nothing else is read but the `### Administration`
sub-heading below.

**Versions** (Ben, 10/14/2026): a major change moves the first number (1.4.2 → 2.0.0); something
new that is not an overhaul moves the middle one (1.4.2 → 1.5.0); fixes and everyday updates move
the last (1.4.2 → 1.4.3). Every version is one step on from the one before it, and the number is
kept in `MARKETING_VERSION` in the Xcode project, which is what Settings → General → About shows on somebody's phone. A test fails when the two disagree.

**Unreleased:** what is merged but not yet released goes under one `## Unreleased` heading at the
top. Only SuperAdmins see it on `/changes`. At release, when the build goes to App Review, that heading becomes the build's number, in the same commit that sets the version.

**Administration** (Ben, 10/14/2026): a change to the administration screens, or to the concepts
and ideas behind running the site, goes under a `### Administration` sub-heading inside its version,
after the lines everybody reads. Only SuperAdmins see those lines. A version with nothing else in
it is hidden from everybody else, but still takes its number. No other sub-heading is read.

## 1.1.12 · 2026-12-24

- If the app closes in the middle of a session, or the phone's battery dies, what you recorded is
  there when you open the app again: your marks, photos and video, and the sound. Sound and video
  are kept up to the last few seconds. Before, only the readings were kept.
- Photos and finished recordings from sessions that were interrupted in earlier versions are added
  back to those sessions, if they're still on your phone.
- When a call or another app takes the microphone, sound starts again by itself as soon as it can,
  and the session says sound isn't being recorded until then.
- A session warns you when the phone is running out of space, or when something can't be saved.
- After sending a session, the app offers to delete its recordings from your phone only when all of
  them were sent in full. Before, it could offer to when some were sent shorter or smaller.
- Taking a photo just as the camera is starting no longer closes the app.

## 1.1.11 · 2026-12-17

- Turning the person map off while a session records no longer freezes the app and closes it. The
  video picks up again once the camera is back.

## 1.1.10 · 2026-12-07

- A session keeps sending while you're in another app or the phone is locked. Before, switching to
  another app stopped it.
- If a send doesn't get through, it says the connection dropped and to tap **Send** to try again.
  Before, it said only that it couldn't post, without saying why.
- With the person map on, the size and distance over a shape near the right-hand edge of the picture are
  no longer cut off.

## 1.1.9 · 2026-12-06

- Sending a session shows a bar, how much has gone of how much, how fast, and about how long is left,
  then that the site is storing it. Before, there was only a spinner.
- The send screen can't be swiped away while it's sending.
- On iPhone Duo, folding or opening the phone while a session sends no longer loses track of it: open
  the send screen again to see how far it has got, rather than being offered **Send** a second time.
- On iPhone Duo, blacking out the screen during a session, and the bright screen for an event pass,
  now work on whichever screen you're using, and the other one gets its brightness back.

## 1.1.8 · 2026-12-04

- After you add a session to a place's public archive, Which room? lets you tap one of the place's rooms
  or type one.
- Starting a session near a single public place offers it by name. Before, a place more than a quarter
  mile away was only offered when there were two or more nearby.
- Sending and publishing say what happens: your readings go public with the photos, video and audio you
  chose to send, and only a paid plan can take them back out. It said they stayed private.

- In a session's review, Next and Previous mark pressed while it plays go to the mark just ahead and
  the one just passed. Before, Next skipped a mark less than three seconds away.
- A session sent to the website carries the time zone it was recorded in, so the website shows the time
  where it happened rather than where the phone was when it was sent.
- In a session's review, a recording that starts while another is still playing takes over when it begins.
  Before, the one playing lost its last second and the next started a second early.
- On an iPhone with LiDAR, Scan this room on the session screen keeps a 3D model of the room with the
  place, and View the scan lets anyone walk through it, painted from the scan's own pictures.
- Compare this room scans it again and lists what moved, went missing or appeared since the room's scan,
  each with a picture, and shows them pinned in the room.
- Person map draws a stick figure over anyone in view and outlines person-sized shapes the room's scan
  doesn't have, keeping a picture of each with the session's video.
- Sizes and distances read in centimeters and meters. To read them in feet and inches instead, set
  Sizes in Profile.

## 1.1.7 · 2026-10-24

- Before an event starts, you can write a question to its organizers from the event, even without a booking.

## 1.1.6 · 2026-10-23

- A session's sound recording is kept when you change a setting partway through — turning Watch for Motion on or off, switching a channel, or arming the sentry. Before, the sound meter kept moving but the recording stopped, and the session ended with no sound.

## 1.1.5 · 2026-10-22

- An event shows its **Results**: the evidence the organizers accepted, the most positive votes
  first, and a link to the results page.
- A ghost walk you were checked in on has **The walk's room**, for keeping in touch with the others
  and your guides.
- In an event's room, posts from the organizers, guides and venue carry a badge.
- The notice when a session starts now says, plainly, that sessions are being accepted for the event.
- A menu's credit carries the small IsHaunted mark, and reads "IsHaunted.com © 2026 ISHAUNTED LLC".
  Alcohol is marked **21+**.
- An event you have a booking at has **Write to the organizers**, with their answers in the same
  place.
- The door has **Who's at the classes**, to mark who came to each class.
- When you send a session to an event, **May be shown with the results** lets the organizers show it
  on the event's page. It's off unless you turn it on.
- The magnetic field and sound readings never show "-0": a reading at the base level reads 0, and
  VoiceOver says "at base".
- The sound reading follows the room. It used to stop at -60 dB, which is about where an ordinary
  voice sits, so it hardly moved; a quiet room now reads around -80.
- Sound keeps recording while video records and while a question is being written down. Before,
  the camera or dictation could stop the microphone, and the recording came back empty.
- A recording's length in the review is the sound it holds, and a stretch where the microphone
  stopped is kept as silence, so what you hear lines up with the readings.
- Asking a question is now one button in three steps: **Ask a question**, then **Done asking —
  listening** when you've finished, then **Ask the next question**. The screen shows whether you
  are asking or listening the whole time, along with the live magnetic field and sound readings.
- You can type the question while you ask it, or cancel a question you didn't ask after all.
- With Watch for Motion on, the camera shows **Motion photos on** and how many it has taken, and
  flashes with **Photo taken** each time it takes one.
- Photos no longer make the shutter sound, wherever the law allows it to be turned off.

## 1.1.4 · 2026-10-14

- Field Kit is now called the Paranormal Platform; its tab reads Paranormal.
- In a session's review, tapping a photo goes to the moment it was taken, and the mark being passed
  lights up in the list.
- The map arrow turns smoothly and stays right when the map is turned. The map keeps the marker in
  view, and **Recenter** brings it back after you move the map.
- Pressing Play where nothing was recorded starts at the next recording.
- A base level set again partway through a session counts from there on.
- When there is no compass or course, the arrow follows the direction walked.
- Made for iPhone Duo. Folded it's a phone; opened, the inner screen fills with the session, the
  menu becomes a ☰ button, and the controls for the investigation run down the side: mark, log what
  happened, ask a question and listen, note, change room, reset the base and the flashlight.
- Asking a question can write it down as you ask it, then counts how long the room has had to answer.
- After a session and before sending it, you can add details to anything you marked. What was recorded
  at the moment stays exactly as it was; your details are kept beside it and sent with it.
- Pop-up choices and alerts are easier to read on iPad.
- The app icon's ghost has its face again.

## 1.1.3 · 2026-10-13

- Event menus look the way the hosts designed them, just as on the website: their colors, typefaces,
  border and drawing, with prices, what the event covers, and the marks for each dish.
- The **PDF** button under a menu opens the same PDF the website gives, to save, print or share.
- Anyone can see an event's published menus, without signing in. The event's page shows what its
  price includes and a link to **See the menus**.

- A new violet app icon, to match the website.
- Profile shows which version of the app you have, under **App**, and checks whether a newer one is
  in the App Store. When there is, **Update in the App Store** takes you straight there.

## 1.1.2 · 2026-10-02

- The app has the website's new look, in light and in dark: the same colors, buttons and cards.
- Anywhere you need to sign in, there is a **Sign in** button right there. The sign-in sheet links to
  resetting your sign-in and to **Create an account**, and the new-account form says what it needs
  before you try.
- You can delete your own posts from their **…** menu.
- The **You were mentioned** notification opens the posts that name you.
- On an iPhone, a group member finds **Investigations** under Profile, and opening a case from an
  investigation no longer jumps back to the feed.
- Switching on video, audio or location asks iOS there and then; if you said no, the switch stays off
  and the app offers to open Settings, rather than recording nothing.
- The microphone is asked for before a session starts, so a first session keeps its opening seconds.
- Profile shows the name people see and your posts and followers.
- A walk that has already set off says **Under way now** instead of offering places.
- Public events keep their title at the top, and a walk's name is no longer printed twice.
- Finding public sessions says it is finding where you are, instead of showing a blank page.

- The magnetometer keeps reading during a session again. With Watch for Motion on — the setting new
  sessions start with — the motion reading and the magnetometer were each asking the phone's motion
  sensors for something different, and the magnetometer stopped updating; they now share one reading.

## 1.1.1 · 2026-09-29

- The app now talks to the service at its new address. Everything that needs you signed in —
  your cases, investigations, launching or joining a group's session, sending sessions — works
  again after the move; 1.1.0 and earlier can still read the feed and use Field Kit, but ask you
  to sign in again for the rest.

## 1.1.0 · 2026-09-28

- A lead can now start everybody's Field Kit. A tour's guide, an event's organizer or door staff,
  or an investigation's lead taps **Launch a session for your group** in Field Kit. Everybody
  registered is told with a notification and a card in the feed, and Field Kit lists it under
  **Happening now**. Nobody is started automatically: **Join** opens a session already set up for
  the tour, event or investigation and its place, and nothing records until Start.
- The lead's page shows who it reached, a **QR code** to hold up, and anybody asking to join. At a
  public tour or event anybody who scans is straight in; at a private night they sign in and ask,
  and the lead taps **Let in** or **No**. People can record while they wait.
- Sessions pile up on the phone and can be sent whenever you like — that night or days later.
  Each row says **Sent** or **Not sent**, and the send screen already says where it goes, with a
  switch to keep it as your own instead.
- Sending the next ten minutes of a long session no longer replaces the part sent before it.
- The send screen gives the upload allowance as 600 MB, which is what it is; it read 629.1 MB.
- On an iPad, a notification or a link into a page deeper than a section's front screen now opens
  that page rather than stopping at the front.

- Times in the app are shown on the clock of wherever the phone is, and follow it when it crosses
  into another time zone. Every time is still stored in universal time; the zone chosen on the
  website sets only the website's clock.
- Events, tours, investigations and your case's visits have a **Local time · My time** switch.
  **My time** — where you are — is where it starts; **Local time** reads them on the clock of the
  place they happen. The app remembers which you chose, and when the two are the same it says so
  instead.
- Times recorded in Field Kit — the session list, the review, the instrument panel and the capture
  bar — read on the phone's clock, and a session file still carries universal time and the zone the
  phone was in when it recorded.
- Your case now lists the group's **visits**, with when each one is, where, and the last moment to
  cancel it. They were sent to the phone but never shown.
- An event whose organizer never named its zone reads in Central time, as it does on the website,
  rather than in UTC.
- Signing up on the phone records the phone's time zone as the website's clock for you, until you
  choose another there.

- Sound recordings are louder. The microphone was recorded exactly as the sound meter reads it,
  which left a voice across the room barely audible; recordings now carry a steady boost for the
  whole night, while the meter keeps showing the room as it is.
- Playback on the phone is at full speaker volume, and plays with the ring/silent switch on.
- With **Video** on, a session now records video for the whole session, with its sound coming from
  the session's own recording. Before, the switch only showed a viewfinder, so nothing played back.
- The review plays video and sound together, and shows the photographs taken during the session in
  a strip of thumbnails that glow as playback reaches them. Tap one to see it full size; tap again
  to carry on. Photos taken indoors, with no position, used to appear nowhere.
- A new **Watch for motion** setting: with video on and the phone still, movement in view is marked
  *Motion detected* and photographed, and the review shows the sign at those moments. A phone being carried
  or turned no longer counts as movement in the room.
- After **Stop**, the review says the session is saved and offers **Start another session**, filled
  in the same way. Starting a new session while one is still open saves the open one instead of
  asking you to deal with it first. Switching from one session to another no longer loses the first
  one's marks and photos.
- The New session sheet fills in where you are from your location — a known place nearby, or the
  street address — lists investigations here and today first, and picks the one happening here now.
- The Field Kit screen has **Find public sessions**, which finds sessions other people published,
  near you or by searching a place or town, and plays them on your phone.
- When something needs a permission you turned off — the camera, the microphone, location, speech
  recognition or notifications — the app says which one and offers **Open Settings**. A recording
  with the microphone turned off used to be silent without saying so.
- One upload now carries 10 minutes of video and 600 MB in total, and **Send without the video**
  sends everything else in one go.

## 1.0.3 · 2026-09-17

- The button in a running session is a **Photo** button. It takes a photograph of what the camera
  sees — there and then when the camera is already on, or from a viewfinder that opens and closes
  itself — and never leaves the app. It used to open a camera screen with a video switch, and that
  screen could stop answering while sound was recording; clips are not offered from a running
  session for now.
- A session with sound on carries on when the app is put away: sound and readings keep recording in
  your pocket. With sound off the phone pauses the app a few seconds after you leave it, and the
  readings stop until you are back. The camera pauses either way, and says so in those words rather
  than "something else is using the camera". The stretch you were away is marked on the review —
  *App put away* to *Back in the app* — with a line saying which of those happened.
- A photograph that the camera never delivers is given up on after a few seconds with a sentence,
  instead of leaving the button stuck on "Taking…".

- A session somebody sends you as a `.ben` file — by AirDrop, in a message, from Files — opens in the
  app and plays exactly as it did for them: the same trace, map, marks and recordings, with a line on
  the review screen saying where it came from.
- Open a .ben file on the Field Kit screen picks a saved one from Files.
- On the server, not on this phone, further down the Field Kit screen, lists the sessions you sent from
  another device or cleared from this one, and Download brings a whole night back. Older sessions sent
  before session files existed are counted rather than offered a download that would be refused.
- A session file that lost or changed bytes on the way is refused when opened, rather than opened with
  a hole in it. The same session is not imported twice.
- Exporting a session writes one `.ben` file and hands it to the share sheet.
- Sending a sealed session could be refused by the server; it is accepted again.
- Signing in on a phone that still held an old, expired session no longer ends the new session a moment
  later.
- A busy or rate-limited server no longer signs you out when it cannot refresh your session just then.
- The review chart says when no field base level was set, even when a sound base was.
- Replaying a long night is smoother: the chart and the map no longer rework every reading on every
  tick.
- A phone propped against a wall no longer marks "the device was moved" on every sample when its
  resting level sits above a low threshold; a real knock still is one.
- A session recording only where you are — field and sound switched off — still writes its readings.
- Dictation could stop working for the rest of a session after one failed start; it recovers now.
- Filming a clip while sound was recording could leave the microphone with the clip when the clip
  failed to finish; the session takes it back either way.
- Property photos, room photos and case photos are drawn at the size shown rather than decoded at
  full size, so a session with many photos no longer runs the phone out of memory.
- Your pass turns the brightness back down when the app is put away or the phone locked, not only
  when the pass is closed.
- A session too big to go in one file (more than 4 GB of recordings) says so before exporting or
  sending, instead of writing a file that cannot be opened.

- On What I'm going to, Pass now opens your pass. It had opened the event's screen, so the pass could only be
  reached from there.
- Hosted events: the event screen shows where your booking stands, lets you let a request or a hold go,
  and opens the event's page inside the app to ask for a place.
- What I'm going to, under Profile, lists every hosted event you have asked for, once each, with its
  dates, venue and pass.
- Your pass for a hosted event shows its code, short code, party size, nights and table. It turns the
  screen up to full brightness, and it still opens with no signal.
- Opening the app with no signal no longer signs you out, and neither does a moment when the server
  cannot be reached.
- Each hosted event has its own screen with the pass, program, menus, downloads and the event's room,
  showing only the parts that event has.
- You can sign up for program sessions for as many of your party as are coming, join a waiting list
  when a session is full, and give a place back. Times are shown on the venue's clock.
- Organizers and their helpers can run an event's door from the app. Scanning a pass with the camera
  finds its reservation, and tapping the reservation checks the party in as arrived, all of them or some.
  The door also shows tonight's count, finds a reservation by name or pass code, takes an arrival back,
  and writes down walk-ups.
- The door works with no signal once tonight's list has been opened. A scanned pass finds its reservation
  on the kept list, and arrivals are sent with the time they happened as soon as there is signal.
- Opening the app with no signal now keeps you signed in as yourself, instead of showing the app signed
  out until the server can be reached.
- Posts and photos for an event's room are kept on the phone when there's no signal and sent when it
  returns. The room opens with no signal, as it was last seen, so you can still add to it.
- Photos and videos can be shared to one of your events straight from the Photos app, with a caption,
  the photo notice and the choice to send the organizers a copy.
- Photos from the phone are sent as JPEG, so pictures saved in the iPhone's own format are read correctly.
- In the event's room you can write, add photos and video from your library or the camera, agree to the
  photo notice the first time, send a photo to the organizers, take your own posts down and report
  somebody else's.

- Sign in with Apple now works. It was returning to the sign-in screen without explanation when
  an Apple Account had no account here yet; it now asks for a display name and an @name, or offers
  to join an account you already have. Fixed in 1.0.2 build 5.
- The Field Kit asks what to record before the session opens — magnetic field, sound, video and
  location, each with what it costs in battery. Video used to be reachable only from part-way down
  a running session's screen.
- Before sending a session, the app says how much it weighs and how much video is in it. Where a
  window is too heavy, it offers to send the video at a smaller size rather than simply refusing.

## 1.0.2 · 2026-09-04

- A recording can be trimmed on the phone before it is sent, so only the part that mattered
  leaves the device.
- A session can be set up first and started when the room is ready, rather than recording from
  the moment it is created.
- Links to the site open in the app.

## 1.0.1 · 2026-08-31

- The app shows only what applies to you.
- A published session says whether what it recorded was unusual for that place.

## 1.0.0 · 2026-08-30

- Version 1.0 submitted to the App Store.

- Somebody can be blocked, from the app and from the site.
- An account can be deleted from inside the app.

- The Field Kit: magnetic field, sound level, photographs, audio and location, recorded offline
  and reviewed later against one timeline.
