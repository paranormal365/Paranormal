# Help to add when IsHaunted 1.1.8 is live

**Done 12/05/2026** (1.1.8 approved 12/04/2026). The sections below are in `the-mobile-apps.md`; *Sizes in
centimeters or feet* went after *Walking through a scan*. Pictures added 12/06/2026 (`HelpLidarCaptureTests`):
person map live, its shape box and review; the scan panel, Keep what? and What changed. None of the
walk-through: the stand-in room draws as a flat gray box.

Held back until the App Store has 1.1.8. People on 1.1.7 don't have these screens, and the help is read
by everybody. Drafted 11/21/2026 from the code on `release/ios-1.1.8`, in the app's own words.

## The room after publishing

In `Ben.Web.Services/Help/Content/the-mobile-apps.md`, under `### How it works` in the field archive
section, add a step after step 4:

> 5. Once it's published, the app asks **Which room?** Tap one of the place's rooms, or type the
>    room's name and tap **Save**. You can skip this and add the room later on the website.

And in `### Which room it was in`, before "To say which room, open **My field sessions**", add:

> On the phone, the app asks right after you publish.

## Room scans and the person map

The website has no scan viewer yet (phase 3 of the LiDAR plan isn't built), so nothing below says a scan
can be seen on the website.

### Where it goes

All in `Ben.Web.Services/Help/Content/the-mobile-apps.md`. (The LiDAR plan names a file called
`using-the-paranormal-platform.md`, but there isn't one. The Paranormal Platform help is in
`the-mobile-apps.md`.)

| New section | Goes right after |
|---|---|
| `### Person map` | `### Watch for motion`, since both switches sit under the viewfinder |
| `### Scanning a room` | `### Saying which room you're in` |
| `### Finding what moved` | the new `### Scanning a room` |
| `### Walking through a scan` | the new `### Finding what moved` |

Also, in the `## What's in the app today` table, add this sentence to the end of the **Paranormal Platform** row:

> On an iPhone Pro or iPad Pro, it can also scan a room and draw a figure over anyone the camera sees.

When it's in, mark this sheet done, add a line under `## Unreleased` in
`Ben.Web.Services/Changelog/Content/webapp.md`, and rebuild the product PDF (`docs/README.md`). The pictures
have to come from the simulator's stand-in room (`-scanFakeRoom`, `-figureFake`) because the simulator has no
LiDAR.

---

### The sections, ready to paste

### Person map

On an **iPhone Pro or iPad Pro** (iPhone 12 Pro and later Pro models), the viewfinder has a **Person
map** switch under **Watch for motion**. Other phones don't have the depth sensor it needs, so the switch
isn't there at all.

With it on, the camera **draws a stick figure over anyone it sees**, and the figure is kept with the video.
The video keeps recording the whole time. Turning the switch on or off ends one stretch of video and starts
the next, and the app remembers your choice for your next session.

If the room you're in has a scan (see *Scanning a room*, below), the person map also looks for **anything
person-sized that isn't in the scan**. It outlines that shape with a dashed box, labeled with its size and
how far away it is, for example *45 × 160 × 30 cm · 2.1 m*. A shape is never given a figure. It's only
something that's there now and wasn't there when the room was scanned. First the phone has to recognize
the room, so the switch says *Finding this room's scan. Look around slowly.* Then it says *Watching for
shapes the room's scan doesn't have.* If the room isn't recognized, the figure is still drawn but shapes
aren't checked.

Each time a figure is in view, the session gets a **Figure seen** mark that says how long it was in view.
Each shape gets an **Unexplained shape** mark. These marks are added when that stretch of video is saved.

On the review screen, the figure is drawn over the video where it was seen. **Show the figure** turns the
drawing off and on. **Export with the figure drawn** makes a copy of the video with the figure drawn into
it. Then **Share the copy** sends it on.

### Scanning a room

On an **iPhone Pro or iPad Pro**, the running session's screen has a scan panel under the room. You need
to be signed in. Other phones and iPads don't have the sensor, so the panel isn't there.

A room's scan belongs to **the place**, not to you, so a place has one scan of each room. Everyone who
comes after you compares against that scan instead of scanning the room again.

1. Tap **Choose the place**. On *Where is this?*, pick a place under *Near you*, or name one and tap
   **Use this place**. You can only name a public place this way (a landmark, a business, a cemetery). A
   home is scanned through the group working there.
2. Say which room you're in (see *Saying which room you're in*). If you haven't, tap **Choose the room**.
3. Tap **Scan this room**. Walk the room slowly, pointing at every wall, the floor and what's in the room.
   The ring shows how much of the room has been found. Tap **Done** when you've covered it, or
   **Cancel** to stop without keeping anything.
4. On *Keep what?*, choose **Model and pictures** (the room and pictures of it, which show close up when
   you walk through it) or **Model only** (the room's shape without the pictures, which is smaller).
   Each choice shows its size. If your account doesn't have room, it says how much you need. You can
   also **Discard this scan**.
5. The scan is sent. Keep the app open until it's done. Then tap **View the scan** to walk through it.

While you're scanning, nobody else can start scanning that room. They see *Dana is scanning this room*
instead. If someone else's scan arrives first, the app asks what to do with yours: **Keep it as a
comparison**, **Offer it to replace the room's scan**, or **Discard it**. If you're allowed to,
**Replace the room's scan** is offered too.

**When a room already has a scan**, the panel says who scanned it and when, and offers **Compare this
room** and **View the scan**. Whoever looks after the place's scans can replace a scan at any time, and so
can the person who made it, while nobody else looks after that place. A year after a scan was made,
anyone who can scan there can replace it. When you're allowed to, **Scan it again, replacing this scan**
appears. When you're not, the panel says who decides and the date anyone can replace it. An offered
scan goes only to whoever looks after the place's scans. When one is waiting, they see *1 new scan offered
— decide*, where they can **Look at it**, then **Accept — it becomes the room's scan** or **Decline**.
They can leave a note, and whoever made the scan reads it either way.

**With no signal**, the panel says the phone can't tell whether the room is already scanned. You can
still scan it, and when it's sent it may become a comparison. A scan that couldn't be sent stays on the
phone. Next time you're at the place, the scan panel shows **Send your scan of** the room. Tap it to
choose what to keep and send it.

**Keep it as a comparison** compares your scan with the room's scan, as **Compare this room** does, and
keeps what changed in your session. See *Finding what moved*, below.

### Finding what moved

In a room that already has a scan, tap **Compare this room**. The phone first has to work out where it
is in the old scan. Look around slowly, standing near where the first scan began. If the room isn't
recognized within a minute, the app tells you to stand where the first scan began, with the lights as they
were, and try again. Once it's recognized, walk the room as you would to scan it and tap **Done**.

*What changed in* the room lists each change in a sentence, for example *The chair moved 42 cm*, *The
lamp is gone*, or *Something is new (30 × 20 × 15 cm)*, with a picture when there is one. Tap a change to
hear it read aloud. Moves under 3 cm or 5° are left out, because those come from the sensor, not the
room. Anything without a name is only listed if it's at least the size of a shoebox. If nothing moved, the
app says so.

The comparison is kept in your session, not with the place. The session gets a **Room compared** mark
and a **Something changed** mark for each change. Tap **See them in the room** to see where each change is
in the scan.

### Sizes in centimeters or feet

Sizes and distances read in centimeters and meters. To read them in feet and inches instead, open
**Profile** and set **Sizes** to **Feet and inches**. This changes how the scan sizes, the person map's
shapes and *What changed in* the room read on this phone. A size noted in a session keeps the units it
was noted in.

### Walking through a scan

**View the scan** puts you inside the room, at eye height. Drag on the room to look around, and use the
round pad in the corner to walk. You stop at the walls.

- **Look around** turns the view as you turn the phone.
- **Walk** moves you through the scan as you walk around the room you're standing in, without going
  through walls or furniture.
- Standing where a picture was taken shows it in the corner, marked *Close up, from the scan*. A scan
  kept as **Model only** has no pictures.
- After a comparison, each change has a colored marker in the room: gold for moved, red for gone, blue for
  new. Each change is also a button along the top. Tap one to turn and face it and hear it read aloud.
- If the place has more than one scanned room, **Rooms** switches between them.

---

## Try it on your phone

Use your own iPhone Pro running the 1.1.8 build, signed in. Take a second person and a flashlight. Pick a
room at a real public place (scans go to the live server). Avoid your home: "Name a place" only covers
public places.

**Before you start**

1. Start a session with **video** on. Check that **Person map** is under **Watch for motion**. Check
   that the scan panel is under the room, with **Choose the place** on it.
2. If you have one, start a session on a phone that isn't a Pro. Check that it has no **Person map**
   switch and no scan panel at all, not even grayed out.

**Scan a room**

3. Tap **Choose the place**. Check that *Where is this?* lists places under *Near you*. Pick one. The
   panel should now say *Scan this room* (or ask you to **Choose the room** first).
4. Tap **Scan this room**. Walk the room slowly. Check that the room's shape builds over the camera
   picture, the instruction at the top changes as you go, and the ring's percentage climbs.
5. Tap **Done**. Check that *Keep what?* shows **Model and pictures** and **Model only**, each with a
   size. **Write the two sizes down**, along with roughly how big the room is and how long you scanned.
   The plan's sizes were never measured on a real phone.
6. Tap **Model and pictures**. Check that *Sending* appears, then *Sent* with a sentence like *Kitchen
   is scanned. Everyone who comes after you will compare against it.*
7. Check that the session's marks list now has **Room scanned**.
8. While video is on, check that the session's video carried on after the scan. Watch for a gap or a
   frozen picture in the review afterward. The scanner and the session's camera both use the camera,
   and this hasn't been tried on a real phone.

**View it**

9. Tap **View the scan**. Check that you're inside the room and it looks like your room, with color from
   the pictures, not plain gray.
10. Drag to look around, and use the round pad to walk. Check that you stop at the walls.
11. Turn on **Look around** and turn your body. Check that the view turns with you.
12. Turn on **Walk** and walk around the real room. Check that you move through the scan the same way
    and don't pass through the furniture.
13. Stand where you stood while scanning. Check that a picture appears marked *Close up, from the scan*.
    Tap **Close**.

**Compare it**

14. Move a chair about a foot, and put a box on the floor. Leave the panel and come back if needed. It
    should now say the room *is scanned*, with **Compare this room** and **View the scan**.
15. Tap **Compare this room**. Check that it says *Look around slowly until the room is recognized*, and
    then, within a minute, *Recognized. Now walk the room as you would to scan it.* Walk it and tap
    **Done**.
16. Check that *What changed in* the room lists the chair as moved by roughly the right distance, and
    something new about the size of the box. Check that it doesn't list things you didn't touch. Tap a
    change and check that it's read aloud.
17. Tap **See them in the room**. Check that a gold marker is at the chair and a blue one at the box, and
    that tapping a change along the top turns you to face it.
18. Come back hours later, with the lights off, and compare again. Check whether the room is still
    recognized. If it says *The room wasn't recognized…*, note how long you looked. This hasn't been
    tried on a real phone.

**Person map**

19. In the scanned room, turn on **Person map**. Check that the switch says *Finding this room's scan.
    Look around slowly.*, then *Watching for shapes the room's scan doesn't have.*
20. Have your helper walk into the camera's view. Check that a stick figure follows them.
21. Have them stand still across the room, about 15 feet away. Check that the figure still appears.
22. Turn the lights off and light the room with the flashlight only. Check that the figure still appears
    on your helper, and that no figure appears when nobody is there. This hasn't been tried on a real
    phone.
23. Put a coat over a chair (it isn't in the scan). Check that it gets a dashed box with a size and
    distance and **no** stick figure.
24. Stop the session and open the review. Check that the marks include **Figure seen** and
    **Unexplained shape**, that the figure is drawn over the video where your helper was, and that
    **Show the figure** hides it and shows it again.
25. Tap **Export with the figure drawn**, then **Share the copy**. Send it to yourself, and check that
    the figure is drawn into the video you get.

**Fixed in this build, to check too**

26. Turn on Airplane Mode, scan a room, choose **Model only**, and let it fail to send. Tap **Done**.
    Turn Airplane Mode off. Check that the scan panel shows **Send your scan of** the room, and that
    sending it again keeps **Model only** (the smaller size).
27. Scan a room that someone else has already scanned, and choose **Keep it as a comparison**. Check that
    *What changed in* the room appears, as after **Compare this room**.
28. At a private home your group isn't working at, check that **Scan this room** is grayed out with the
    reason, before you walk the room.
29. In **Profile**, set **Sizes** to **Feet and inches**. Compare a room again, and check that *What changed
    in* the room and the person map's boxes read in feet and inches. Set it back if you like.

## When it's in

Mark this sheet done, add a line under `## Unreleased` in `Ben.Web.Services/Changelog/Content/webapp.md`,
and rebuild the product PDF (`docs/README.md`). Pictures come from the simulator's stand-in room
(`-scanFakeRoom`, `-figureFake`), since the simulator has no LiDAR.
