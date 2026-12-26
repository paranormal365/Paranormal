# Web App changes

This file is PUBLIC. It is rendered anonymously at `/changes`, so every line has to be safe for a
stranger to read.

**What goes in:** what changed for the person using the site, in their words. One line per change.

**What never goes in:** how a security fix worked, internal names for files, branches, servers or
tables, infrastructure and deployment, anybody's name, any group or case, and anything that would
only mean something to whoever wrote the code. If a line would help somebody attack the site or
identify a person, it does not belong here.

**Shape:** one `## x.y.z` heading per version, newest first, each followed by `- ` lines. The
date the version was released can follow a middle dot — `## 2.4.1 · 2026-09-18` — and is shown when
it is there, but the version is what is tracked. Nothing else is read but the `### Administration`
sub-heading below.

**Versions** (Ben, 10/14/2026): a major change moves the first number (1.4.2 → 2.0.0); something
new that is not an overhaul moves the middle one (1.4.2 → 1.5.0); fixes and everyday updates move
the last (1.4.2 → 1.4.3). Every version is one step on from the one before it, and the number is
kept in `<Version>` in `Ben.Web.Website/Ben.Web.Website.csproj`; the foot of every page shows it. A test fails when the two disagree.

**Unreleased:** what is merged but not yet released goes under one `## Unreleased` heading at the
top. Only SuperAdmins see it on `/changes`. At release that heading becomes the next number, in the same commit that sets the version.

**Administration** (Ben, 10/14/2026): a change to the administration screens, or to the concepts
and ideas behind running the site, goes under a `### Administration` sub-heading inside its version,
after the lines everybody reads. Only SuperAdmins see those lines. A version with nothing else in
it is hidden from everybody else, but still takes its number. No other sub-heading is read.

1.0.0 holds everything up to going live, summarized rather than listed: the site was not yet open, and a
day-by-day account of building it would say nothing to anyone using it now.

## 2.23.8 · 2026-12-26

- When a plan's renewal payment doesn't go through, the billing page says how to pay right away or use a different card.
- The billing page, the renewal reminders and the help say when your saved card is charged.

## 2.23.7 · 2026-12-17

- A security update from Microsoft is applied to the site.

## 2.23.6 · 2026-12-17

- The help for the IsHaunted app says a session keeps sending in another app or with the phone locked,
  now that 1.1.10 is in the App Store.

## 2.23.5 · 2026-12-06

- In **Share this session**, the three boxes and their labels line up: **days** sits inside the
  **Lasts** box instead of under it. Small drop-down lists across the site are now the same height as
  the boxes beside them.

## 2.23.4 · 2026-12-06

- The help for the IsHaunted app says what the bar shows while a session sends, now that 1.1.9 is in
  the App Store.

## 2.23.3 · 2026-12-06

- The help for the IsHaunted app shows the person map, the scan panel, what to keep of a scan, and what
  changed in a room, as they look on an iPhone.

## 2.23.2 · 2026-12-05

- In the help, a paragraph that follows a list no longer runs straight on from the list's last item.

## 2.23.1 · 2026-12-05

- The help for the IsHaunted app covers its newest screens: saying which room a session was in right
  after publishing it, and, on iPhone Pro and iPad Pro, scanning a room, finding what moved, walking
  through a scan, and the person map. It also says how to read sizes in feet and inches.

## 2.23.0 · 2026-12-03

- Uploading a large file in Upload Files no longer fails after a minute with "A task was canceled".
  While it sends, it shows how much has gone, the total, the speed and about how long is left, and it
  moves as the file goes instead of waiting at 0%.
- You can say which room of a place a published field session was recorded in: pick one of the place's
  rooms or type one, from the session's page. My field sessions has a Room column that opens it.
- A place's field archive shows each session's room, with a button for each room to see only its sessions,
  and a session's public playback says which room it was in.
- A group's rooms are offered to people publishing a session at its place: public rooms to anyone, the
  others to the group's members. Removing a room a session is in retires it, and the session keeps its name.

- The founding groups: the first groups that gather their members in a week get the plan their size earns, free for a year, and can grow for free. The home page and Pricing say how many spots are left, and the promotion has its own page and rules.
- Only paranormal investigation groups can claim a founding group spot. The Founding groups page offers a spot only
  for your investigation groups, and its rules say ghost walking tours, event providers and haunted properties can't take part.
- Founding groups are scored on their own twelve months, per member, with a group of the month, a score every group can reach, and a second free year for the top three.
- A group can name the group that told it about IsHaunted; when it first pays for its plan, that group earns a free month. Free months show on the billing page.

- A session with more than one recording plays straight from one to the next, in Safari too. The first
  used to lose its last second, and Safari could leave a gap of half a second or more.
- Pressing Play on a session over a slow connection starts the clock at once, instead of holding it until
  the recording arrived and then jumping ahead.

- Your billing page lists your extra months for a show's run: the ones ready to use, the ones on a show, and past ones.
- Archiving an event keeps its findings as they were, and the guests at a called-off event can still see what was found.
- A field session's page has Scan for EVPs, listing its recordings, what each copy holds, and the EVPs
  pulled from it. A group's list of sessions links to it.
- Pricing says plainly that one event credit covers an event start to finish: a night, a weekend, or a
  show's run of up to a month. A tour route is one walk wherever it goes, not one street.
- On My field sessions, flicking a sharing switch on and off quickly now always keeps your last choice.
- Pause in the session player always holds: on a session with video and no sound, after pausing
  from your computer's media keys or Now Playing, and at 4× and faster.
- Next and Previous mark, pressed while a session plays, go to the mark just ahead and the one just
  passed. Before, Next skipped a mark less than three seconds away.
- After clicking anywhere on the session player, Space plays and pauses and the arrow keys move.
- A recording in the session player keeps playing past the hour, and one whose connection drops is
  tried again and carries on by itself. Before, it could stop partway through a long night and say it
  "won't play in this browser" until the page was reloaded.
- A field session's page says where it was sent — the investigation, the event or tour date, the group
  and the place — with links, and gives the time it started where it was recorded, with a switch to your
  own time.
- In a session's marks, a question asked during an EVP session shows the question and how long the room
  was given to answer, and the chart shades that time. Details added after the session say when.
- A session whose phone recorded sound it never sent now says so by name, instead of showing nothing.
- You can delete your own session, and say whether it may be shown with an event's results, from the
  session's own page. An event's organizers can show it from there too.
- A session shown with an event's results names the event and links back to it.
- A field session's page shows the EVPs kept from its recordings, with what was heard, among its
  marks and on its chart. Clips made from a recording are listed under it, enhanced or altered.
- An enhanced clip keeps its moment in the session: switch on **Play the enhanced clips in their place**
  to hear it there instead of the original. The session's own file is never changed.
- Every clip made from a session's recording on this site has a certificate of authenticity: how it was
  made, step by step, from what the phone recorded, with **Check it now** to confirm the file and the
  certificate are unchanged. Nothing is generated and no AI changes the sound.
- A session's recordings, a copy made to scan one, and a certified clip can no longer have their file
  replaced; save a new one instead.
- An edit of a group's copy of a session recording now stays with the group, as a clip of it already did.
- A field session's page has the site's look: its own section, the player in the theme's colors in light and
  dark, the speeds as buttons you can see at a glance, and the map's path and pins in the same colors as the chart.
- Pausing a session from your computer's media keys, Now Playing or headphones always holds. At just the wrong
  moment the player used to start the sound again.

### Administration

- Founding Groups, under Billing: open the promotion, set its numbers, see every group in it, take a group out, and give or take back free months.
- Making an event's findings public or private, and choosing what shows on the place's page, is recorded in the audit log.
- The dashboard shows whether the site can read recordings made on the phone, and what is missing when it can't.
- The site finds its recording tool in its own tools folder without a setting, and the dashboard says which folder when it is missing.

## 2.22.0 · 2026-10-25

- Asking for another email confirmation link sends the same link again while it's still good, so an earlier email doesn't stop working.
- Evidence from an event held at someone's home is shown only to the people who were there: the organizers, the event's staff and its confirmed guests.
- An event's findings are seen first only by the people who were there, and the organizers choose when to make them public, from After the event.
- Organizers can show an event's findings on the place's page, piece by piece or all at once; each guest is told first, it appears a week later, and a guest can keep theirs off at any time.
- A published show can run longer than a month: each extra month is half the price of a credit, up to a year in all, bought from the show's own page. Extra months only lengthen a run, come back if the show is called off, and lapse a year after they're bought.
- Calling an event off can tell everybody with a place the new date, or how to get their money back.
- One event credit covers one event: days in a row, like a weekend, or a show's run of performances within a month of the first. Another weekend, or performances after that month, are their own event.

### Administration

- Extra months for a show's run: their price (a percentage of a credit) and the most per show are on Pricing, and they're listed, given and refunded on the event credits page.

## 2.21.0 · 2026-10-24

- The brochures at the bottom of the home page show today's prices and the app as it is now, in more colors, with titles that are easy to read.
- The help for the iPhone and iPad app now covers version 1.1.7: asking an event's organizers a question before you book.
- Changing a published event's dates, usual times or venue writes to everybody holding a place to say
  what changed.
- A date somebody is booked on can't be taken off an event by accident: the page names the date and how
  many parties are on it, instead of failing to save.
- A guest an event turned down can **Ask again**, as the page has always offered.
- An event can't be called off once it has happened.
- Events stay open for reviews and evidence until those close, two months after the last date, before
  they're archived.
- An event's own menu now has **Guest messages**.
- On a phone, the search boxes on Find a Group, What's on and Help show their whole hint instead of cutting it off.
- The home page's **Public Investigations** count says how many public cases there are. Signed in, the
  cases of your own that aren't public are counted apart, instead of being added to the public total.
- The menu no longer jumps down a row a moment after a page opens, so a click lands on what you
  aimed at. Your groups are shown straight away instead of arriving late.
- Before an event starts, anybody signed in can write a question to its organizers, even without a
  booking. The organizers see beside each message whether that person is confirmed, signed up, or not
  signed up.
- Signed out, an upcoming event's page says you can sign in and write to its organizers, with no booking
  needed.
- The help for the iPhone and iPad app now covers version 1.1.5: asking a question and listening
  for the answer with one button that says what it will do, with the readings on screen. Its
  picture, the printable guides and the app's screens on the home page show the new screen.
- A new short film on the home page: people through history claim famous places, from the Sistine
  Chapel to the Sphinx to an operating room.
- Pricing is on the menu bar, signed in or not, with a **See pricing** button on the home page and a
  Pricing link in the footer. It's no longer tucked under Community.
- Hosted events: **Invite people by email** takes a whole pasted list and your own message, and hands
  back anything that isn't an email address.
- On the bookings board, **Send somebody a ticket** emails a person who has paid you a link that
  confirms their place and sends them their pass. It replaces **Book somebody in**, which couldn't
  book anyone.
- A booking an organizer confirms on the spot now comes with its pass, and the guest is sent it.
- You can sell tickets at the door: the door page gives you a QR code to print or put on a screen.
  People scan it, ask for a day pass on their phone, pay you your usual way, and the door confirms
  them. Nothing is paid through the site.
- The event page and the door on the website have **Start the sessions**, as the app does.
  Everyone with a place is told, plainly, that sessions are now being accepted for the event. A guide
  can be given this without the door.
- In the program, **There** marks who came to each class, and the list counts them.
- In an event's room, posts from the organizers, the guides and the venue carry a badge and a
  colored edge.
- A ghost walk has a room for the people checked in on the walk and its guides.
- After an event, people who had a place but weren't checked in get a **we missed you** letter
  instead of the thank-you.
- Organizers can say how many days they're accepting evidence for and when the results should be
  ready. Both letters say it, the event's page shows the deadline, and evidence is refused after it.
- Guests who booked through an event's page can offer their evidence. Before, they were told they
  hadn't attended.
- Accepted evidence is listed with the most positive votes first, then in the order it was caught,
  and an organizer can ask people to vote.
- After an event, **Send the results letter** emails everyone who had a place a link and a QR code
  to the results. A group page can show an event's evidence with the new **An event's evidence**
  section.
- Menus: one-tap price rows for adults, children, seniors, first responders and military; the
  credit at the foot of every menu carries the small IsHaunted mark; and a menu's own working title
  is no longer sent to guests.
- What an event's price includes is now in the confirmation email too.
- Confirming a party with several seats or rooms on one night keeps them all, and a party holding
  two seats is counted once, not once per seat.
- Guests with a booking can **write to the organizers** from the event's page. The organizers read
  and answer on the event's new **Guest messages** page, and both sides' bells say when there's
  something new.
- After an event, the **Who came** card lets the organizer correct what the door recorded before the
  letters go. The thank-you and *we missed you* letters follow those marks.
- A door helper has a **Who's at the classes** page to mark who came to each class.
- Published events appear on the home page's map, at an approximate spot, and **What's on** has a
  search for an event's name, its group, a tour or a town.
- Published menus appear on the group's calendar for the dates they're served, and in the calendar
  file. An event's page has **Add the dates to your calendar**.
- Menus mark alcohol **21+**, and it is always priced on its own. The credit at the foot of a menu
  now reads "IsHaunted.com © 2026 ISHAUNTED LLC".
- With the sender's yes, an organizer can show a session sent to an event with its results. Anybody
  can then play it in the session player from the event's page, with its EVPs marked. Senders give
  or take back their yes under **My field sessions**.
- A helper who runs the door is taken straight to the event's door after accepting.
- Plans cover investigations. Hosted events are not part of any plan: every event uses one event
  credit, which covers it however many days in a row it runs. A group with a paid plan pays a share
  of the credit price, shown on the **Pricing** page and on its **Billing** page.
- Anyone can buy event credits: a group on its **Billing** page, or a person for the events they
  organize on **My event credits**. Publishing uses the group's credit first, then one of yours.
- Event credits can be bought in bundles of several for one price, when they're offered.
- Ghost walk tours have their own monthly subscription, separate from the plans: $29 a month per
  tour route, with unlimited walks and guests on each. Subscribe from the **Pricing** page or your
  group's **Billing** page, and stop renewing at any time.
- Adding a tour route part-way through a month charges only the days left, on your next bill;
  retiring one takes the unused days off it. When every route you pay for is running, adding a tour
  asks you to add a route to your subscription first.
- Groups on the old per-tour plan move onto the Ghost Walk Tour subscription for the time they've
  already paid for, with the same number of routes and nothing charged twice.
- The prices on the home page, the **Pricing** page and in the help are the site's current prices.
  Guests still never pay anything through the site.
- After you pay for your group's subscription, or start one a coupon fully covers, a short page
  confirms it went through and then takes you to your group's **Billing** page.
- The website may ask once whether we can measure our ads. Accept and Decline are equal, nothing
  from Google loads unless you accept, and **Cookie settings** at the bottom of every page changes
  your answer. The [privacy page](/privacy) explains what is measured. The iPhone and iPad app is
  unchanged and sends nothing.
- The help for the iPhone and iPad app now covers version 1.1.4: the **Paranormal** tab, playing
  back a session, adding details to a mark afterwards, and the app on iPhone Duo. Its pictures, the
  printable guides and the app's screens on the home page show the app as it is today.
- Under **Recently** on What I'm going to, events that are over say so in the past tense, such as
  "You had a place" or "You were on the team", instead of "You're coming".
- A visit with no case can have a team: on the group's Investigations list, whoever runs the visit
  opens **Team** and adds members under **Add to the team**, or takes them off with **✕**. Before,
  nobody could be added, so nobody could check in, lead the visit or take a duty.
- On a case's Investigations tab, the attendee list follows the same rules: only active members can
  be added, each person once, and somebody recorded as there or who has written up what they saw
  stays on the team. When an add or a removal can't be done, the page says why instead of looking as
  if it worked. Taking off somebody who had a duty for the visit works now.
- On a group's calendar, the event editor lists who is invited and their answer, and whoever runs the
  calendar can mark somebody as coming when they say so in person.
- Choosing a place for a public calendar event, or a venue for an event, finds it from part of its
  name or its town, so "Bell Witch" finds Bell Witch Cave. The first press of Search now shows the
  answer, the box says "Searching…" while it looks, and a search that can't run says so instead of
  reporting that nothing was found.
- On an event's page, **Ask for a place** takes you down to the request form instead of to the
  home page. Every other link to another part of the same page works the same way now, including
  the section links on a group's settings and on the tour and event pages.
- When a booking form's button is grayed out, the line beside it says what's still missing, such
  as a phone number or your last name. The name and phone fields are marked as required.
- An event that runs for days says how long in nights, days or weeks, such as "15 nights" or
  "2 weeks", instead of hundreds of hours. A run of nights that keep the same hours says them too:
  "15 nights, 6:00–11:00 PM".
- Once you're signed in, the home page shows a small card for the next event you're going to,
  counting down to when it starts, with "and 2 more" when there are others. Tap it to open your
  pass or the event.
- Every upcoming event in What's On and in What's Near You now counts down to its start, with a thin
  bar that fills as the day gets closer and "Happening now" while it's on. Tours near you count down
  to their next walk.
- Signed in, What's On and What's Near You also show your own groups' events that aren't public,
  marked "Your group", and mark public events you've been invited to or said you're going to.
- What I'm going to now lists everything you're going to, not only bookings: events and tours you
  said you'd come to and investigations you're on the team of, each counting down to its start.
- The site's icon is now the app's icon, the violet ghost, and the ghost has its face again: in the
  browser tab, on a phone's home screen, at the top of every email, beside the site's name, on the
  sign-in page and in the app section of the home page. The App Store QR codes and the guides and
  flyers show it too.
- Field Kit is now called the Paranormal Platform, and the site's tagline reads “The Paranormal
  Platform”.
- Field sessions play back more smoothly and in step with the clock: Play starts at once, and the
  playhead never stalls or jumps back while a recording loads. Dragging through a session while it
  plays carries on from where you let go.
- On the map, the marker follows the path that was walked and the arrow turns to show which way the
  phone was facing. The map keeps it in view, and **Recenter** brings it back after you move the map.
- Playback goes up to 32×, has buttons for the previous and next mark, and answers the arrow keys and
  the space bar. The mark being passed lights up in the list, and the chart shows where playback is.
- Clicking a photograph goes to the moment it was taken.
- Sessions in a place's field archive can be played back from the place's page.
- A photo shared by link no longer carries the location stored inside the picture.
- A recording made on its own, separately from the session's sound, now sits where it began rather
  than where it ended, and a recording that runs past the last reading can be played to its end.
- The foot of every page shows the site's version, and links to what changed in it.
- What's new is arranged by project: the website, the API, the iOS app and the Sidecar, or all of
  them together under **Everything**. The website can be narrowed to the web app, the Canvas board,
  the video editor, the audio editor or the CMS. Each has its own version, shown first, with the day
  it was released after it.

- On a group's calendar, an event is deleted from its editor: open it and press **Delete**, which asks
  first. The calendar's toolbar is lighter, and on a narrow screen its views fold into a list.
- Staying signed in works: the site renews your session as you use it. When a session does end,
  the site signs you out and takes you to sign in, then back to the page you were on, instead of
  showing you signed in while every page says you are not.
- The home page and the menu load faster after signing in, especially for people in many groups.
- On a phone, the notices at the top of a page about work waiting take a line or two each, so the
  page you opened starts on the screen rather than below it.
- When asking for help, an address the map service could not look up just then says so, and Verify
  Address tries again; only an address the map really cannot find is reported as not found.
- Times you enter when scheduling an investigation are saved in your own time zone; they were an
  hour off. The form says which time zone it uses.
- Dates you propose to a client are saved in your own time zone; they were several hours off.
- When you check in at an investigation, the arrival time filled in for you is now your own time,
  and the time you enter is saved as your time.
- Date fields and calendars start on today in your own time zone.
- Times read the way people write them, like 7:00 PM instead of 07:00 PM, across the site. Dates
  are still MM/DD/YYYY.
- On a hosted event's page, a visitor who isn't signed in is asked "Coming along?" once, not twice.
- On a phone, the **Ask for a place** button at the bottom of a hosted event's page moves out of the
  way while the request form is on screen, so it no longer covers the form's last lines or its send
  button. It comes back when you scroll away, and the end of the page is never stuck under it.
- A visit with no case can be changed, canceled or deleted: press **Edit** on it in the group's
  Investigations list. A visit saved at the wrong time can now be put right, and its calendar entry
  moves with it.
- A visit that has recordings, written-up accounts or anybody marked as there can't be deleted, with
  a case or without; the page says so and suggests canceling it instead, which keeps them on record.
  Before, deleting a case's visit deleted its recordings too.
- On a case's Investigations tab, **Delete** on a visit asks first instead of deleting at once.
- Editing a visit on a case's Investigations tab keeps it on the group's calendar at its new time.
  A canceled visit's calendar entry says it's canceled.
- Scheduling a visit with no case starts at 7:00 PM tomorrow, and the time zone it names is the one
  in effect on the visit's date, so a November visit reads CST.
- When scheduling a visit at a public location, typing part of a name finds a place we already
  have, so "Bell Witch" finds Bell Witch Cave instead of making a second one.
- Taking somebody off a visit's team asks first, and says which of their duties go with them.
- If a check-in or an attendance change can't be saved, the team panel says why.
- On a group's calendar, unticking an invited member and saving takes them off the event, and
  **Remove** in Who's coming takes anybody off, after asking. A guest can be marked as coming, not
  coming or not answered, whatever they said before.
- Pressing Enter in a place or venue search box searches. The boxes say what to type: part of the
  name, or the town.
- The Your venue section has its own link at the top of a group's settings.
- On a phone, a group's investigations are listed as cards, and a visit's team fits the screen.
  Who's coming puts each guest's buttons on their own line, and an event's start time shows under
  its date.
- Search boxes, an event's "Coming along?" email and name boxes, and the case page's Add member list
  are labeled for screen readers.
- Deleting in the middle of what you've typed deletes there, in every box on the site. On a slow
  connection the cursor used to jump to the end, so the next delete removed the end instead.
- A new page in your group's site suggests its web address from the title, in gray. Leave it empty
  to use that, or type your own. What you type is no longer joined onto the suggestion on a slow
  connection.
- The prices on the home page no longer disappear for a moment as the page finishes loading.
- While hosted events or ghost walk tours are on sale, the top of the Pricing page has a button
  that takes you straight down to them.

### Administration

- Administration → Group subscriptions has a search box, so a group can be found without paging.

- Administration → **Pricing** shows every price on one page: the plans with a link to their editor,
  and the event and Ghost Walk Tour prices, editable there, each with a sentence saying what a group
  pays. The price tabs in Site Settings point to it.
- Site Settings sets the event credit price, the share a paid subscriber pays (20% unless changed)
  and up to six bundles, and turns the Ghost Walk Tour subscription on with its monthly price. A
  price the site can't use is refused with a sentence saying why.
- Plans no longer include events, and the tier editor no longer offers hosting, buying credits,
  ticket sales or an events-at-once limit. Groups whose plan used to include events were given one
  credit for each draft event they were preparing.
- The ledger shows a person's own credit purchases, marked as personal.
- The Ghost Walk Tour price is per tour route and reads $29 when left empty. Switching the
  subscription on moves the per-tour plan's groups onto it once and retires the per-tour tiers.
- The audit log's CSV export marks any cell that starts like a spreadsheet formula, so opening the
  file in a spreadsheet cannot run it.
- What's new shows SuperAdmins the work that is not released yet, and the changes to administration
  in each version, which nobody else sees.

## 2.20.0 · 2026-10-13

- Events have designed menus. Make the items once and keep them for the event, your group or the
  venue, then put menus together from them, with their prices, in one of twenty-five looks, thirteen of
  them made for ghost hunting, each set in its own typefaces. A preview shows the menu as you build it.
- Published menus are on the event's page beside the dates they're served, with a PDF to download.
  A menu can be served at several meals, or on offer throughout the event, like a snack table.
- The event's page says which meals the event's price includes.
- When you ask for a place at an event or hold places, you can name each person in your party and say
  what they can't eat. You can change it later on the event's page, on What I'm going to, or on
  your pass.
- The Pricing page shows what each plan includes, each plan's differences from the free one, and
  what a hosted event includes. The free plan no longer says "No limits" without saying it means
  public work.
- Page numbers on tables are easier to read in the dark theme.

## 2.19.0 · 2026-10-10

- If your group's renewal payment doesn't go through, your plan keeps going for two weeks while the
  card is tried again each day, once a year. Your billing page shows the date.
- Groups that keep their address private show how close they are in rounded steps, such as "Within
  10 mi".
- A file someone asks to use for their group is shared with that group when its owner approves.
- When you decline a membership application, you can say whether that person may apply again, and
  the site keeps to it.
- When a save doesn't go through, the page says so, instead of showing it as done or ending your
  session.
- Plainer wording across the site: program, ZIP code, web address, In Progress and Canceled, and the
  role editor's Add, See, Change and Remove.
- Phone fixes: the logo in the light theme, case figures that fit their tiles, billing tables that
  scroll, and search boxes you can read on the dark pages.
- A public case list now shows dates in your own time, matching the case's page.

## 2.18.0 · 2026-10-09

- Three more kinds of section for your group's public pages: your contact details, a gallery of your
  public files, and your members. Each one keeps up with your group's records by itself.
- Members choose whether each of their groups may list them on its public pages, from their profile.

## 2.17.0 · 2026-10-09

- You choose where a page goes in your group's menu by dragging it on a tree, up to three levels deep,
  instead of typing a sort number.
- A new Ordering window beside New Page shows your whole site as one tree. Drag pages to rearrange your
  menu and sections to change their order on a page; each move is saved as you make it.
- A page's title can come from a list of ideas, and its web address follows the title as you type.
- Each kind of section is shown as a small picture of where things go, and a Preview button shows a
  section the way visitors will see it before you save it.
- Add Section now brings the form into view instead of opening it out of sight.
- A page's summary now appears to visitors, above the page's sections, and can hold pictures from your
  group's library and links to your other pages, chosen from a list.
- Visitors see the pages under the one they are reading as a row of links beneath your menu.
- Every field in the page editor has a short note explaining what it does.
- On the page list, the More actions menu no longer gets cut off, and it closes when you pick something.
- Reordering a page's sections and publishing a draft no longer show an error when they actually worked.
- Files people add to a public place can now be reviewed: moderators see them on the Place Archive page, and
  a place's confirmed venue reviews the ones added to its own place. Anyone who can review sees a notice
  while files are waiting.
- A place's page now shows its photos as a slideshow with small thumbnails, then its videos, then its
  recordings (which open the waveform player), then people's posts. When the venue has written about the
  building, that comes first under the cover photo, with the map right below. Venue pages follow the same
  layout.

## 2.16.0 · 2026-10-09

- A new short film on the home page: a ghost walk in the future, where the tour group turns out to be robots
  who check in with the app.
- The home page's films start with a random one, then play the rest in a shuffled order without repeating.

## 2.15.0 · 2026-10-05

- The home page has a section for the iPhone and iPad app: what it does, its own screens, Apple's
  App Store badge, and a QR code to scan from a computer. A link near the top takes you straight to it.
- A new six-page app guide shows what the app does on its own screens, and the home page and the help
  link to it.
- The site says "parking lot" everywhere it talks about parking.
- The printed guides — the full documentation, the guide for each kind of account, and the iPhone and
  iPad guides — look like the site now, and every picture in the help was retaken to show the site
  and the apps as they are today.
- The help no longer says the iPhone and iPad app is waiting for Apple's review; it is on the App
  Store, and the help shows the home page's section for it.
- Venues can keep as many photos as they like on their venue page, write as much as they want about
  their building and house rules, and add sections of their own — ghost hunt weekends, dining, shows —
  in the order they choose.
- On a phone, the "Say yes to …" button on a venue's hosting requests no longer runs off its card, and
  dates beside a short weekday read "Thu 11/19/26" wherever space is tight — the requests page, the venue
  page, your event pass, and an event's nights.

## 2.14.0 · 2026-10-02

- An event's page names the right clock: a November event read in October said "Times are CDT"
  above a start time in CST.
- Icons across the site are drawn as clean lines in the color of the words beside them, and a
  badge's icon is the size of its text.
- Your event pass looks like a ticket, and the organizer's "At a glance" numbers are in the site's
  colors.
- Emails from the site now match its new look: the same violet and cyan, rounded card and button
  as the pages they link to.
- The site's icon, in the browser tab, on a phone's home screen and at the top of every email, is
  the ghost in white on violet and cyan, like the logo at the top of every page.
- EVP scans now keep a few measurements of each sound they find, and your keep or dismiss choices
  beside them, so a future version can rank candidates more like investigators do. No audio is
  copied, and they are deleted with the recording. The privacy page says so.
- You can delete your own posts and replies on the feed, after confirming. A post takes its replies
  with it.
- The feed has a **Mentions** tab: the posts that name you, and posts whose replies do. The bell's
  mentions row opens it instead of the top of the feed.
- Every notification opens what it counts: an unread message opens that message (and the count comes
  down), and a booking, a hold or a tour sign-up opens that event's or that date's own page rather
  than the list of your groups.
- Opening a help guide at a heading lands on that heading, even with pictures still loading above it.
- The equipment catalog's help is a guide anyone can read; signed out, its links used to say the topic
  wasn't available.
- Text boxes you write paragraphs in have rounded corners that stay clear of the cursor.
- The icons on a list's row buttons turn white when you point at them, so they stay readable.
- The site is written in American English throughout — catalog, color, program, canceled.
- A request the site could not read now says so, instead of reporting an error on our side.

## 2.13.0 · 2026-10-02

- The whole site has a new look, in light and in dark: one set of colors, type and pictures from the
  front page to the editors.
- Sections sit along the top, and a menu card beside the page lists what is inside the one you are in.
  It goes deeper with you: inside one of your groups it becomes that group's menu, and inside one of its
  events that event's menu, each with the way back at the top.
- Your groups now sit under one **Your groups** entry, so the bar fits however many groups you are in.
- The front page shows what the site does, what the plans cost and how the phone and the website work
  together, and links to the iPhone and iPad app — as does the foot of every page.
- Find a group, What's on, groups' own pages, events, tours, venues, places, publications, the feed,
  plans and help each open with a picture, the page's main action and its figures; help has a box that
  finds a guide as you type.
- Plans showed prices rounded to the dollar; they now show the cents they are charged at.
- Names in lists and tables look like the links they are, and links are easier to read in dark mode.
- Work waiting for you in your groups is collected in one card instead of a notice per group.
- Icon buttons in lists keep their names for screen readers while their tooltip is showing.
- The pictures in the help guides show the new look, and the flyers on the front page have been
  refreshed to match.

## 2.12.0 · 2026-09-28

- A tour date's page and an event's page now show **Field sessions sent up**: what guests recorded
  in Field Kit and sent to that night, with who, when and where, and **Play back**. Your group and
  the night's guides or staff see them; the other guests do not.
- When a guide or organizer starts the group's session from the app, its card in the feed says
  where to join and offers **Open in the app**. It leaves the feed six hours after the night ends.
- A session somebody sent to a group's tour or event belongs to that group's record, so it is no
  longer offered for deletion from My Field Sessions.
- Someone without the app who scans a lead's code is shown how to get it and join.

## 2.11.0 · 2026-09-28

- Choose your time zone. Signing up asks, starting on your device's zone, and your profile can change
  it or go back to following your device. Every date and time on the site is shown on your clock,
  and Central time (Chicago) when nothing says otherwise.
- A case, an investigation, an event or a tour can be read in its own local time or in yours:
  **Local time · My time** sits beside the times, the site remembers which you chose, and every time
  names its zone, with the other clock one hover away.
- A group has a home time zone, in its settings. New cases, events and tours start on it; a case can
  have its own on its edit page, and an investigation in its schedule dialog, where the times you type
  are on the visit's clock rather than yours.
- The calendar's event form now takes times on the event's own clock, and an event's sign-up deadline
  no longer moves when the event is edited.
- A number of pages showed times on the server's clock instead of yours, and a few showed them in UTC;
  they now show them on yours.
- Changes now carry a version number, from 1.0.0 when the site went live.
- The feed attributions and upload pages no longer say there is nothing there while they are still
  loading.

## 2.10.0 · 2026-09-27

- A field session's playback page now plays the video with the session's sound beside it, shows the
  photographs taken during the session in a strip that glows as playback reaches each one (click to
  see it full size, click again to carry on), and shows *Motion detected* where the camera saw
  movement while the phone was still — the same as the phone's review.
- Videos in a field session now start where they were filmed. They used to be placed at the moment
  recording stopped, after the stretch they showed.

## 2.9.0 · 2026-09-25

- The IsHaunted store is built and waiting for its products: investigation gear from the site itself
  and from members who make their own. It opens once its shelves are stocked, and this page will say
  when.
- On a phone, the account menu and the notification bell now open when tapped and stay open. Before,
  the tap closed them again straight away — so on a phone, Sign Out did nothing.
- Links in the emails the site sends open from your mail app again: choosing seats, event
  invitations, your pass for the night, getting back into your account, and taking over an account
  made for you.
- Somebody invited to a case who has no account yet can accept again; the button to create the
  account and accept had stopped doing anything.
- After confirming a request for seats on a tour, the page now says you've asked for a place — the
  tour still has to approve it — instead of telling you you're coming.
- When an event is taken off the site, its organizers' letter says so plainly, gives the times in
  the event's own time zone, and explains how to appeal and what happened to the event credit.
- Codes handed out for a night are cleared a month after the night, rather than kept for good.
- When sharing a file into a group, clicking a picture now chooses it. It used to open the picture
  full size over the window, hiding the button that uses it.
- In the video editor, the media panel's tabs and cards are the right size again, and the cards can
  be clicked.

## 2.8.1 · 2026-09-22

- Text across the site is easier to read in dark mode. Links, the colored words used for status
  and warnings, and the outline buttons were all too close to the background behind them; they now
  meet the readability standard on the surfaces they actually sit on.
- Green badges and buttons — vote counts, "accepting new cases", the editor's Export — had white
  text on a green too light to carry it. The green is a little deeper now so the words read.
- On a public location's page, the buttons for voting on a piece of evidence were missing
  entirely. The page showed the tally and offered no way to add to it. They are there now.
- A code for tonight cannot be made for a visit to somebody's home, and when one is made the visit
  is named to a guest the same guarded way the public page names it.
- Anything you add to a public location now counts towards your own storage, and you are told when
  you are out of room instead of the upload simply failing.
- A public location's description has a heading over it, so it is clear what you are reading.
- If somebody set an account up for you, the page where you finish setting it up no longer sends
  you to a "request a new link" line that could never have worked for you. It now says to ask
  whoever created the account to send it again.
- In the video editor, the "no video yet" and "no pictures yet" panels no longer sit jammed against
  the edge of their panel.
- In day mode, the quiet messages that tell you there is nothing to do — "you're all caught up",
  "open the place's own page" — were drawn in a gray so pale they were nearly invisible on white.
  They read properly now, along with the small print under headings and figures.
- A link sitting inside a colored notice took the page's link color, which barely showed against
  the notice behind it. Those links now follow the notice's own color and are underlined, so you
  can still tell they are links.
- Badges showing a status — "Public", a member's level, an equipment state — had dark lettering on
  a dark background and were hard to read. They are white on color now.
- A group's member list no longer shows people who have left or closed their account. Everything
  they recorded for the group stays exactly where it was.
- The site now tells you when your storage is running low — once at about 90% used, and again more
  firmly at 95%. Clear some space and drop back under 90% and it forgets it warned you, so you are
  told again if you fill up later rather than meeting the limit in silence.
- Everything you keep to yourself now counts towards that allowance, not just recorded sessions.
  A group's own work never does, and neither does the old version of a file you have replaced —
  cutting a long recording down to a short one lowers what you are using.
- On a phone, a public location's page no longer opens with a stack of buttons for every group you
  belong to. Each group now has one menu holding the same choices.
- On a phone, the heading on a group's Investigations tab no longer sits against its Schedule
  button.

## 2.8.0 · 2026-09-21

- You can put a public location on the map yourself — a landmark, a cemetery, a bridge. **Add a
  public location** is on the Places tab of what's near you. Until now a place only appeared as a
  side effect of somebody's case or investigation, so somewhere nobody had worked yet could not be
  named at all.
- On a public location's page, anybody signed in can add a photograph, a recording or a video with
  a line about what it is. It joins what groups have published from their own investigations there.
  Everything added is looked at first, and the page tells you whether yours is showing yet.
- Homes are not added this way, and cannot be. A private residence gets its page through the group
  a client invited.
- Evidence at a public location can be voted on — something here, can't tell, or not convinced —
  and the page adds it up: how many pieces it holds, how many votes, and what share falls each way.
  A file counts once however it got there, so the same photograph on two routes is one piece of
  evidence and not two.
- Places are not ranked against each other, and will not be. A place shows its own figures.
- A public location's page can say what the place is — when it was built, who lived there, what it
  is now. Anybody signed in can write it and anybody after them can improve it.
- You can add photographs of the building itself as well as evidence: the frontage, the grounds,
  the rooms in daylight. They are kept apart, never voted on and never counted, because a picture
  showing you what a house looks like and a picture somebody thinks has a figure in it are two
  different claims.
- The place's page also charts the evidence added there month by month.
- Voting on a piece of evidence now answers with the right overall number straight away. It used to
  come back as zero until the page was reloaded.

- If an account is ever made for you before you asked for one, you are now told. The email names
  who set it up and carries a button that puts the account in your hands alone. It is one of the
  few emails that cannot be turned off.

- A guest on the night can send you what their own phone recorded. Open an investigation, press
  **Guest code**, and show the square code it gives you — on a tablet, a phone, or a printed sheet.
  Anybody who scans it signs in and can send photographs, audio, video and readings to that one
  visit.
- A guest code lets somebody give you things. It does not let them look around: they see what they
  sent and nothing else — not the case, not the client, not the address, and not what anybody else
  recorded.
- Two ways to take a code back. **New code** prints a fresh one and retires the old sheet while
  everybody already working carries on, and **End the night** stops the code and every phone it
  let in. To stop one person, there is a cross beside their name.
- A code runs out by itself after about half a day, and can never last more than a day.
- There is a short code printed beside the square one — something like `H4KP-9RQT` — for anybody
  who had to install the app after scanning. Type it at the address on the sheet.

- Your place on a walk comes with a pass. It is in your confirmation email as a square code, drawn
  into the letter itself so it still shows if your mail program blocks pictures, with a link under
  it in case it strips the code instead.
- At the meeting point your guide scans it and is told in one line whether you are on tonight's
  walk, how many places you booked, and whether somebody has already scanned that pass. A pass for
  a different night says which night, rather than "not recognized".
- You can choose which of the site's emails you get. "Choose your emails" is on your profile and at
  the foot of every letter you can turn off. Everything is on to begin with, and a switch takes
  effect on the next letter.
- A few letters are always sent — the ones that get you back into your account, a warning that
  somebody used your address, and a receipt for something you paid for. That page says which.
- More of what the site tells you now arrives by email as well as in the bell: a session canceled,
  moved, or a place coming free; an investigation request that went to another group; a plan about
  to lapse or one that changed. These are the ones worth knowing about when you are not here.
- A receipt is sent when a payment goes through. Every receipt is still on your group's billing
  page.
- What's on: an event you opened from the home page now offers the way back to where you came from,
  as well as the group hosting it.
- The help badge beside a heading is a badge again rather than a stray question mark.
- Times on public event pages are shown on the event's own clock instead of UTC.
- Your group's name in the list of groups is a link, so it can be opened in a new tab.
- Opening a new case tells you what is still missing instead of leaving the button grayed out.
- Starting a group names the address fields it is waiting for.
- Your media library holds what you uploaded, once each. Profile pictures, the site's default
  avatars, and files whose contents have gone are no longer listed.

## 2.7.0 · 2026-09-20

- Administrators can write the site's emails. Pick a letter, pick a table and a column, and add a
  token like {AppUsers.DisplayName} that is filled in when the letter is written. Dates and times
  are shown in the reader's own time zone. Preview uses made-up details, so nobody's real name
  appears, and deleting what you wrote puts the site's own letter back.

- Bookings for an event are now posted into a thread of the event's own, in your group's
  Messages, so you can talk about a request where the request is. One thread per event, and a
  new arrival brings it back to your bell rather than filling your messages with a row per
  booking. Everybody who may decide bookings sees it — including anyone who turned the letters
  off. Like the letters, it says what was asked for and never who.
- Messages from an event now say which room they came from instead of showing an internal name.
- Administrators can read a letter the site sent, as the person received it, from the recent
  letters list. Opening one is recorded against the account that opened it, a letter whose words
  have already been cleared says so instead of showing an empty page, and the letter is drawn in
  a sealed frame that runs nothing.

## 2.6.0 · 2026-09-19

- Files you own can be deleted from the Media Library, not only from the upload page. If a
  group is using one, it still asks the two questions first — remove it everywhere, or hand
  it over — rather than deleting something out from under them.
- The administration dashboard loads in a moment instead of half a second. Its figures are
  worked out every few minutes rather than on every visit, and the page says so.
- The privacy page now says what is kept when you sign in: that you did, when, and which way
  in — and that your IP address, your device and where you were are not recorded.
- Opening the Messages tab of a case nobody has written to yet no longer breaks the page. It
  ended with "An unhandled error has occurred" and needed a reload; it now shows the empty
  thread and the box to write in.
- Reopening a case clears its closed date. A case put back to Proposed, Accepted, Active or
  Summarized used to keep the date it was closed on, so a case being worked on still read
  "Closed" in its details.
- Line breaks in a feed post are kept. A post typed as three short lines arrived as one
  run-on paragraph. Names and tags in a post read as links now, and rows in the message list
  light up under the pointer and show where the keyboard is. None of that styling had ever
  reached a page.
- Every make is offered when you add a piece of equipment. Makes that already have something
  in the category you picked come first, and the rest say *(no models in this category yet)* —
  so the first person to own, say, a FLIR audio recorder can still choose FLIR and add the
  model. Picking one of those now says the model list is empty and points at the box that adds
  one, instead of leaving a blank list with no explanation.
- Arrows in the video editor draw their whole arrow. The line was missing, so pointing at
  something in a clip left a small arrowhead floating on its own — and the head is bigger now on a
  long arrow, instead of staying the same size however far it reaches.
- The button that adds a transition sits on the join between the two clips it applies to. It used
  to sit at the far left of the track wherever the join actually was, and with three clips you got
  three identical buttons in the same spot.
- All sixteen transition styles can be picked. The list opened downwards off the bottom of the
  window, so only the first few could be clicked. They read as words now — "Wipe left", "Fade
  through black" — rather than run together.
- Split at Playhead works from a clip's right-click menu. It was grayed out every time.
- Undo puts back a transition that an edit removed. Splitting a clip could delete the effect you
  had chosen with no way to get it back, and left the two clips overlapping with nothing to show
  why. Deleting, trimming or nudging a clip now tidies up its transition properly too.
- Clip names and lengths can be read in the light theme. On the timeline they were dark gray on a
  dark block.
- Sounds can be faded in and out from the timeline, not only from the panel on the right.
- Changing a clip's speed now shows the real length on the timeline. A clip set to double speed
  kept its full width while the finished video was half as long, and the difference came out as
  black nobody had been warned about. Speed can also be undone.

## 2.5.0 · 2026-09-18

- New board now asks what to start from. Five choices: a blank board, a moodboard of colored
  sections with a cluster of themes, a research plan with a four-square and a grid of four weeks, a
  family tree, and a presentation deck of slide frames. Everything on one is yours to move, rename or
  delete — it is a head start, not a form.
- The family tree gives every person a photo frame above their name. It starts empty, and empty is
  finished: paste a photograph in, put any picture you like there instead, or leave them all blank and
  let the names do the work. The lines join the names, so going without a photograph moves nothing.
- A board can hold a grid. A table block is for anything that reads across — owners and the years
  they held a house, four weeks of who is doing what, a set of readings. Tab moves along and out of the
  last cell into a new row, and the header row can be turned off.
- A shape block puts a box, a circle or a diamond with a word or two in it on the board, for the
  things a card would overdress — a theme, a question, a step, a label on part of the board. A
  published board now draws them as the shapes they are; they used to come out as plain boxes.
- A table grows as you fill it in. Adding a row or a column makes the block big enough to show it,
  rather than leaving the new row below the bottom edge, and an empty grid is now a grid you can read
  and click into rather than a pair of hairlines. One undo takes back the rows and the room together.
- Choosing "Arrows at both ends" on a connector now puts arrows at both ends. It used to leave
  whatever you had already chosen for one end, so the words and the line could disagree.
- Pasting a grid of text onto a board now makes a table of it rather than a wall of words in a note.
- Color goes further. Any block can be filled with its color rather than striped with it, and a
  group can be drawn as a filled, titled panel rather than an outline — so part of a board reads as a
  section of it. Both are kept when the board is published.
- A line can say what it means. Choose its route (a curve, a straight line, or right angles), what
  each end looks like (an arrow, a diamond, a dot or nothing, per end), whether it is solid or dashed,
  a label along it, and a one- or two-character badge on it.
- A card can now open another board. One board fills up, so a card can point at another board on
  the same case — and at one card on it. The header then shows the boards you came through, oldest
  first, and any one of them takes you back to it. Only published
  boards can be linked to, and the picker says so; a board with a link on it will not publish until its
  target is published. If the target is deleted, the card says so when clicked rather than going
  anywhere, and if only the card you pointed at is gone, the board still opens.

## 2.4.0 · 2026-09-17

- Your two-week renewal notice now quotes the right number. A group billed quarterly or every six
  months was shown its price "per month", and a tour business was shown the price of one tour
  rather than of all of them. The notice exists so the charge is never a surprise, so both are
  worth saying plainly.
- Paying for a place of your own in a group stops when the group's plan grows to cover you. It used
  to carry on alongside what the group was already paying, so the group's own upgrade quietly left
  you paying twice.
- Adding a tour part way through a period is priced at the rate you signed up at, not at a price
  that has gone up since. If the price has come DOWN, you get the lower one.
- Buying a plan you are already paid up for is now refused, with the date you are covered to,
  instead of taking a second payment for a month you already own. Changing between monthly and
  yearly still works exactly as before.
- A group whose plan has ended no longer keeps the things the plan paid for. Everything already
  recorded stays readable, as it always has.
- Coupon codes handle some odd cases properly: a code with a fixed amount beside a zero percentage
  now takes the amount off instead of nothing, and a code that would have ADDED to the price is
  refused outright.

- Places are searchable now. "What's near you" has a fourth tab: public locations near you that
  groups have published work at. A location only appears once there is something to read at it, and
  somebody's home never appears.
- A published case now links to its place, so you can go from one group's write-up to everything
  anybody has shared about that location. Only for public locations.
- Your field sessions page shows how much storage you have used, and warns you before the cap rather
  than when an upload is refused. If a group's paid plan covers you, it says so instead of showing
  a cap that is not yours.
- A group that has gone read-only now says so at the top of the group, instead of letting you find
  out by pressing something.
- Accepting somebody into your group now tells you why when it cannot, with a link to your plan —
  it used to say "please try again" about the one thing trying again never fixes.
- Notification badges use the icon and color set for that kind of message.
- An event that cannot be booked now says **why** — called off, or bookings closed — rather than
  showing a form or a grayed-out grid.
- Your event pass says who scanned you in. A case transfer says which person asked for it. Your
  desk shows how many borrowed items are overdue, not just which ones.
- A group's public page no longer names the city of an address you marked private. Two settings
  that never did anything — the address map and directions switches — have been withdrawn rather
  than left looking like they work.
- Withdrawing your own request for access to a file works properly, and a request somebody has
  already answered can no longer be withdrawn out from under them.
- Groups can rename a make, a model or an experience type, and are offered a merge when the name is
  already taken. Correcting a typo used to be impossible.
- Hosts can invite a guest by email, and book somebody in, from the bookings board — both of which
  the help has described for a while.
- A field session or a photograph that somebody flagged can now be looked at and put back. One
  report used to hide it permanently.
- You no longer need a group to investigate. A public location's page offers **Start investigating on
  your own** to anybody signed in with no group: it explains what it does, then sets up a private
  space of your own and opens the form to schedule your first visit there, in one step. It is free
  and nobody else joins it. What you record at a public location is public on a free account, which
  the page says before you agree to it.
- A public location also offers **Investigate here** for each of your groups, with the place already
  filled in.
- A public location's page now takes **posts**. Anybody signed in can add a note or a photograph
  about somewhere anyone can visit, and it appears on the place's page and on the feed alike, with a
  link back. Photos are checked, reported and hidden exactly as anywhere else on the feed. Somebody's
  home takes no posts.
- Signed in, a place also lists your own groups' cases there — published or not — so you can tell at
  a glance whether your group already has one.
- A case now names the place it is about. As you type the address, a place already on file that
  looks like it is offered, so your case joins the one everybody else has been working at instead of
  making a second copy of it. You say whether it is a public location or somebody's home, and the
  answer decides who may see the case.
- A place's page lists the cases groups have published there, beside the investigations and the field
  archive. A public place also offers **Open a case here**, and a case that names a place says at the
  top how many other groups have investigated the same location.
- A group with no plan now collects what it finds at public places in public. A case you open is
  public from the start, and a visit to a public location is shared with everyone; both say so where
  you would otherwise have been refused. A plan is what makes your work yours. Somebody's home is
  never affected, and nothing already private is changed.
- Investigating on your own no longer means doing without cases. What you may keep private is decided
  by your plan rather than by whether you work alone.
- A case you open yourself is accepted as you open it, instead of waiting as **Proposed** for a
  decision nobody was asked to make. If you would rather the group decided, tick the box on the new
  case form and it waits as it used to. Anyone who may open a case but not change one still proposes
  it, as before.
- Adding a file to a case shows it going. The file is named as soon as you choose it, with a bar
  that fills as it uploads, so a long recording is something you can watch rather than a still page
  you have to guess about. Several files at once each get their own line, and a refusal now says
  what the trouble was.
- On a research board, something you paste or drop no longer lands on top of a card that was already
  there. It goes to the nearest clear ground instead, the same way a card added from the toolbar does.
- A map box can be given an address instead of coordinates: write it and press Find. Pasting an address
  onto a board now makes a map of that place, and text nobody can place is still the note it was.
- A card, note or message with an address written in it offers **Make a map** on its own menu. The map
  lands beside it, and what you wrote stays where it is.
- A video or a recording on a case plays where it sits instead of showing a black rectangle with
  dead controls, and you can drag through it. The same applies to a case's public page, a place's
  archive, an event's evidence and a group's files.
- A busy research board keeps finding clear ground for new blocks. Past about thirty of them, anything
  added, pasted or dropped landed on the same square as everything else.
- The session player shades the stretch a phone was put away for, with the phone's own line under
  the trace saying what carried on, and names the two marks that bracket it.
- A link pasted on a research board builds a proper card — title, description, the site's name and a
  picture — and the picture is our own copy, so a published board still shows it to everyone reading.
- A research board can reach for what the client wrote. The case files button now opens two tabs, and
  the second lists the client's messages: pick one and their words land on the board with their name
  and the date, so what sent you looking sits beside what you found.
- A file added to a research board is marked **Research** in the case's Files, so you can tell which
  files the research is built from and rename the ones that came off a camera with a number for a name.
- A research card can be a historical note, an article, an experience, a quote or a person as well as evidence, each
  asking for what that kind of thing needs. Pick the kind while editing a card; changing it keeps what
  you typed. Until a card has a title, its heading says which kind it is rather than "Card".

## 2.3.0 · 2026-09-16

- A session's sound recordings no longer sit held out of a place's archive: the picture screener used to hold every audio file as an image that would not decode, so an archived night could show its readings but never its sound.
- A field session that was sent from the app as one session file can now be added to a public place's archive, and its recordings play there like any other.
- Research on a case is now a board you lay out yourself: cards, notes, pictures, maps, links and files, placed where they belong. It opens in its own editor, keeps what you are writing on your own machine, and stays yours until you publish it. Once published the group sees it, and anybody who can edit the case can add to it — changing what somebody else put there is for whoever put it there, a group administrator, or an administrator of the site.
- The older research pages have been replaced by boards. Research is also a kind of timeline entry again, for a note about what you read that belongs on the day it happened.
- Select a card on a board and four small + handles appear on its sides. Click one and the next card arrives there, already joined by an arrow and ready to type in; drag one onto empty board to put it where you let go, or onto another card to join those two. Ctrl+Shift and an arrow key does the same from the keyboard, and one Undo takes back the card and its arrow together.
- Present walks a board a card at a time, full screen, with everything else dimmed — for the meeting where a case gets talked through. Nothing to set up first: the cards are the slides, and the order is the one the board already shows — your groups if you drew any, otherwise the arrows, then down the page. Arrows, space or Page Down move through it; Escape leaves. Presenting changes nothing, so somebody who can only read a case can still drive.
- Zooming a map with a trackpad or wheel no longer scrolls the page out from under it part way through. The map keeps the gesture; the page stays where it was.
- A board can reach for a file the case already has, instead of sending a second copy of a photograph you uploaded last week.
- Recordings dropped on a board play where they sit — sound as a waveform, video in its own small screen at card size, resizable to whatever suits.

## 2.2.1 · 2026-09-15

- When a site role cannot be saved, the page now says exactly why instead of naming a SuperAdmin rule that may have nothing to do with it.
- Dates and times are typed the way you write them, like 09/15/2026 8:00 PM. A date that does not exist, such as September 31, is refused with a sentence saying why, instead of quietly becoming a different day; the calendar button is still there.
- When an administrator's new account is refused, the page now says exactly why instead of a general apology.

## 2.2.0 · 2026-09-14

- In every table, the line under a row now runs under its action buttons too.
- Buttons in tables are icons now, so a row stays on one line. Hover over one to see what it does.
- A group's Cases screen shows waiting requests in yellow with their count, and each status shows its count in
  that status's color when it has cases.
- Research is no longer one of the kinds of timeline entry; research is written on the case's Research tab.
  Research entries already on a timeline stay, and the timeline can now be filtered to instrument readings.
- Editing a case opens a page of its own instead of a small window, with a tall description box and a short
  formatting toolbar. The status and publishing settings sit beside the description, and the page asks before
  you leave with unsaved changes. New cases get the same description editor.
- Case notes can be formatted with bold, italics, lists and links. Older notes keep their line breaks.
- Messages between a group and its client can be formatted too. Sending an empty message says so instead of
  doing nothing.
- Plans can be taken off sale. The prices stay on the pricing page with a line saying they aren't on sale,
  and the buttons to buy are removed.
- Every plan on the pricing page has a button. Without a group, it starts one with that plan chosen and then
  opens the new group's billing page; if you run a group, it opens that group's billing page with the same
  billing period selected.
- The pricing page's plans are redrawn: each has its own color, an icon, the price large, its limits as a
  checklist, and the plan most groups start on is marked.
- Research on a case is written as pages. New page on the Research tab opens one: a stack of text, pictures,
  files, link cards and maps that can be pasted or dropped in anywhere and dragged into order. A page saves
  itself, stays a draft only its author can see until it is published, and later changes stay a draft until
  published again. On a phone, pictures can be taken with the camera.
- A research page keeps everything added to it under Files and links, where any of it can be put back on the page.
- A research page with a date appears on the case's timeline once it is published, and opens from there.
- A map on a research page shows up to ten places you choose, numbered, with straight lines, a walking route or a
  driving route between them. Each leg shows its distance and time, with a total, and the route opens in Maps.
- Links in group messages, case messages, feed posts and research pages show a card with the page's title,
  description and picture. While you write, the card appears once the address is finished.
- A research page's date is added with Add a date and can be taken away again; there is no empty date box.
- Each block on a research page has one handle beside it: drag it to move the block, click or tap it for the block's
  options. Clicking into a paragraph puts the cursor where you clicked, and formatted text pasted onto the page
  arrives with its formatting.
- Everyone in the group now sees the pictures and files on a published research page; before, only the person who
  added them could.
- On a case timeline, times are shown and entered in your own time zone; they were five hours out in the edit
  window. A new entry starts at the current time, and a client suggesting a different date starts on tomorrow evening.
- Bold words in notes, messages and research pages are properly bold.
- A case's messages open at the newest one and stay there as you send.
- A group's cases list names each case's manager instead of "Unassigned".
- A group's tab row fades at the edge that has more tabs, scrolls with an ordinary mouse wheel, and brings the chosen
  tab into view.
- Members tables say Yes or No for Active; the Clients tab's switch is labeled "Taking new cases".
- The bell shows "99+" in full, opening a notification scrolls to it, and the desk shows today's date in your time.
- On Public Investigations, a case you can open only because you are in its group is marked "Not public".
- The More actions menu on the organizations and page lists opens in full instead of clipped by the table.
- In dark mode, outlined buttons are readable; in light mode, the logo on phones and the sign-in card, the sidebar's
  Filter box and the work-waiting banners' links are too.
- On the investigation request form, example values start "e.g.", the missing address fields are named, and changing
  a checked address asks for it to be checked again.
- On a phone, the footer wraps instead of running off the screen, and the home map starts on the pins.
- Signing in from any page brings you back to that page — from the header, from a group's pages, and from the Sign in
  links beside voting, comments, polls, tour pages and event reviews.
- On a group's calendar, an event can be dragged to another day or time, or have its end dragged, and the move can be
  undone. Deleting an event asks first, and a refusal says why.
- A quick sweep of the mouse across a floor plan or seating plan chooses every square it passes over.
- When a SuperAdmin views the site as somebody else, the profile menu shows that person's name and picture.
- The "work waiting" banner for client requests opens the requests page, which every member who can read it can use.
  Accept and Decline appear only for the people who can answer for the group.
- Example text in the event pages' boxes starts "e.g.", so it isn't mistaken for something already filled in.
- A client's Home shows their case at the top — its state and the next visit — above the usual search.
- On a client's case, the calendar marks each day something was logged; the report's PDF button says it is preparing
  the file, and says so if it can't; downloaded reports have plain file names.
- Starting a request for an address you have already asked about says so, with a link to the earlier request.
- An accepted request's "View My Case" opens the case that request became.
- A case card marked "Not public" no longer offers the public vote.
- Signing in again from a SuperAdmin page brings you back to that page.
- Example text in boxes across the site starts "e.g.".
- A member sees the buttons they can use and a line saying who can do the rest: choosing a case's points of contact,
  editing or deleting somebody else's timeline entry, and uploading, sharing, publishing or deleting a group's files.
  The case publishing tour is offered to the people who can edit the case.
- In a case's messages, every message you did not write carries its author's name, including a colleague's reply to the
  client.
- Recordings no longer flash a pale gray box on a dark page while they load, and deleting a group file shows a success
  message instead of an error.
- A group's Viewers are read-only: they read the calendar and messages but can no longer add, move or delete events, send
  group messages, or change investigations, timelines or requests, whatever roles they hold.
- SuperAdmins have an Event health tab on the dashboard. It shows holds and how long parties wait for an answer,
  letters going out, errors on event pages, requests turned away by the booking limits, and when each
  background job last ran and whether it failed.
- On the SuperAdmin's list of hosted events, each row opens onto every screen of that event: bookings, plan,
  door, staff, menus, files and the rest.
- The door screen names the event it is for.
- A client's own case page and investigation list show when a visit starts and ends, instead of a line of
  program text after the start time. The same fix reaches a group's investigation panel and its scheduling
  proposals.
- A member who can read a group's events but not change them now sees them to read: the form to add an event
  is not offered, an event's page says who can change it, and nothing on it can be pressed by mistake.
- The list of people on the site no longer says there are no accounts while it is still loading.
- A photo whose thumbnail was interrupted while it was being made no longer shows as a blank square; the
  thumbnail is made again.

## 2.1.0 · 2026-09-13

- A guest who asks to stay with no room preference now sees "Waiting to be placed" for each night until the
  venue chooses a room, instead of "Just for the day". The booking board, door list, calendar file and
  spreadsheet say the same.
- Confirming a booking and moving the party into a different room no longer fails with an unexpected
  error, and guests can change their nights or the names in their party again.
- The events dashboard loads when it is opened directly from a link, not only from its tab.

- SuperAdmins have an Events tab on the dashboard, with charts of events by state, bookings, event credits,
  the busiest organizers and venues, and where events happen.
- SuperAdmins have a list of every hosted event, showing the organizer, the dates and the state, with
  buttons to view or remove each one.
- Removing an event takes it off the site, returns its event credit, tells everybody with a place that it
  is not going ahead, and emails the organizer a link to appeal. An upheld appeal brings the event back
  as a draft.
- Organizers whose event was removed see why on the event's page, and can appeal from there once.

- Organizers can write to everybody with a place at an event from the booking board: everyone confirmed,
  only the people there on one date, or people still waiting as well. The card shows how many parties
  the letter will reach before it goes, and keeps a list of every letter sent.
- A published event's page opens with its numbers at a glance: people coming, parties waiting for an
  answer, places left night by night, day passes, arrivals at the door and the reviews.
- Events can say how to get in and around, such as stairs, step-free doors, low light or parking. It
  shows on the public event page, in the iPhone app and in the confirmation letter.
- Sharing an event or a venue page on social media now shows its picture.

- My events lists each event once, however many times you asked for a place at it, showing the booking
  that is live or the most recent one.

- Organizers can seat confirmed parties at dining tables for each meal of an event, copy one meal's
  seating to another, and print a table list with dietary notes. Guests see their table on their pass.

- An empty seating or room plan can start from the plan used at the same venue before, with another
  group's prices and notes left out.
- Venues keep a photo library. Organizers can offer pictures from their event's gallery, and the venue
  decides which to show on its page.

- An event's files, gallery pictures and room photo links are kept for 90 days after it ends. The
  organizer is written to a month and a week before, and can pick what to keep and download it as one
  zip. Guests keep their own photos.

- The morning after an event, everybody who came can be sent a thank-you with the organizer's note,
  the pictures and what is coming up next. Guests who had a place can review the event for two months,
  and organizers can hide a review but never change it.
- What I'm going to now lists the sessions you signed up for under each event.

- An event can be copied to start the next one: the plan, menus, program, bands, helpers, advert
  and files come across as a draft on the new dates, and bookings and photos stay behind.
- The booking board can hand over every booking as a spreadsheet, including the phone number each
  guest gave and which nights they arrived.

- You can choose seats or rooms at a hosted event without an account. Give your name, email address
  and phone number, and press the button in the letter within fifteen minutes to hold them; the same
  link shows whether the venue has answered and lets you let them go.
- Booking forms for hosted events ask for a name and phone number the organizer can use to reach
  you, and say plainly that they go to the organizer for that event only. Organizers see the number
  on the booking.

- Event pages open with the host's pictures and a countdown to the first night, and on a phone keep an
  ask-for-a-place button in reach. Hosts manage the pictures from a new gallery page.
- A group's own public pages can show one of its events — its dates, program, pictures or venue — and
  the section keeps up with the event by itself.
- A group's ad can now lead to one of its events. The card shows the event's date and stops showing once
  the event is over.
- Each event has room for 2,000 MB of files and photos, and a guest agrees, the first time, before their
  photos can be shown in the room and on the photo wall.

- Events have a room: a private space on the event page for confirmed guests, the organizers and
  helpers to post what is happening. A photo stays the person's own, and they choose whether to send
  it to the organizers and the venue.
- A full-screen photo wall shows the room's photos one at a time for a screen at the venue, and a
  phone-friendly page lets guests add photos during the event. Organizers can keep photos to their
  own team.

- Events can have files — a guest pack, a stewards' briefing, a poster — each marked for the event's
  own people, confirmed guests, or anybody. The event page lists what each visitor may download, and
  downloads are checked every time.

- Events can have a program: classes, talks and meals night by night, on the venue's clock. Guests
  with a confirmed place sign up for sessions that have a limit, join a queue when one is full, and
  are written to when a place comes free, a session moves, or one is canceled.
- The event page shows what is on now and next, how many places each session has left, and an
  add-to-calendar link for every session.

- Places now have contact details — websites, phone numbers and email addresses — each public or
  private to the group that recorded it, for things like a coordinator's number for scheduling.
  Once a venue is confirmed, it keeps its own public details.
- A group can claim a place it runs. It proves the claim with a code sent to the venue's own public
  email address, one somebody outside the group recorded, or by asking a person to review what it
  sends. A proved claim waits a week, during which the groups that know the place can object.
  Nothing already booked at the place changes.

- A group can now be confirmed as the venue at a place, and other groups then ask that venue before
  publishing an event there. The organizer asks from the event page; the venue answers from a new
  hosting requests page, and a yes can also lend its rooms, the building's story and its own people
  on the door.
- A venue can take a yes back with a reason. Every published event resting on it stops, its guests
  are written to with the venue's reason, their passes stop working, and the organizer's credit
  comes back however close to the date it is.
- Confirmed venues can show a page of their own with the building's story, their rooms and
  everything on there, and the place's page names who runs it.

- Whoever decides bookings for an event is now written to when they arrive. The first request in a
  while arrives within minutes; a busy hour becomes one letter saying how many more came, never
  more than an hour late. A letter says what was asked for and when, and never the guest's name or
  address — those stay on the booking board.
- A daily letter says where each event stands: who has waited longest for an answer, holds about to
  run out, what is left on the next night and, while the event is on, how many came through the
  door. It is weekly once bookings close, and it is never sent when nothing is waiting.
- The notifications page has a new section, letters about bookings, for choosing group by group
  whether those letters come as bookings arrive, once a day, or not at all.
- The bell now counts places a guest has picked and is waiting to have confirmed, and gives holds
  about to run out a row of their own — for the venue and for the guest. A hold you placed yourself
  is no longer announced to you as an answer.

- Events can have **bands** — the wristbands, lanyards or stamps you hand out so a steward knows by
  glance what somebody is here for. Each is your own color and what it means, and most parties'
  bands are worked out from what they booked rather than tagged one by one.
- A band shows beside the guest's name at the door, on the booking board, and on the guest's own
  pass, always with its name as well as its color. Anything the site cannot work out, like who is
  having dinner, is given out by hand from the booking board.

- An event can now have its own **staff**: people who help at that event and nowhere else. Invite somebody
  by email — they need no account and no place in your group — and say what they may do: run the
  door, see who's coming, decide bookings, menus and dietary, files. An invitation grants nothing
  until it is accepted, and the list says so.
- The door is a screen of its own now, made for a phone. It scans a pass with the camera, takes the
  code typed in when the camera is no use, and finds somebody by name when they have lost the email
  entirely. Every reason a camera will not start comes with what to do instead.
- Arrivals are recorded **per night**, so a three-night weekend can say who was here on the
  Saturday. Marking somebody in, out, or not-them-after-all is one big button each.
- The door says **how many more people could come in tonight** — counting everybody expected and
  everybody who has already walked in — and somebody who simply turns up can be written down on the
  spot. Let too many in and it refuses, because a number nobody enforces is not a number.

- You can now get a place at a hosted event from its own page. Where the venue sells by the
  square, you tap the seats or rooms you want and hold them; where it takes requests, you say
  which nights you are coming and what you would like, and they place you.
- What you pick is the size of your party — three seats is three people — and the summary adds it
  all up, with the price and who you settle it with, before you commit to anything.
- Holding places puts them out of everybody else's reach while the venue answers, and the page
  says how long that lasts before you press the button and counts it down afterwards.
- If somebody takes a seat a second before you do, you are told which one went, by name, and
  everything else you chose stays yours.
- On a phone the summary and the button stay at the bottom of the screen while you choose, so you
  never scroll back through two hundred squares to find them.
- You do not need an account to look at a seating plan. Signed out you see exactly how full the
  house is, and the way in by email is still there underneath.
- Your booking says one thing plainly — asked for, held for you, you're coming, not this time, or
  the hold ran out — with what it means and what you can do next.
- An event that only runs if enough people come says so from the first time you look, along with
  the date the venue decides by.
- There is a page listing every event you have asked to come to, with what you have coming up
  first and anything you asked for and did not get underneath. The bell now lands there when a
  venue answers you, instead of on the list of everybody's evenings.
- Your pass shows the code large, and says in words everything the code says — who it admits, how
  many, which nights and which room — with a short code to read out when a camera will not focus.
  It prints, and it can be emailed to you again. A withdrawn pass is shown with the venue's reason
  rather than going blank.
- Asking for a place now sends you a letter that says your request arrived and that nothing is
  held yet, and holding places sends one saying until when — on the venue's clock, not ours.
- Calling an event off now actually tells the people who had places, including everybody still
  waiting on an answer. The organizer's screen has been saying so for a while; the letters are new,
  and it now counts them rather than claiming them.
- Reaching a minimum number tells everybody who was waiting to hear whether it was going ahead.
- Clicking an emailed link for a hosted event now says **you've asked for a place** rather than
  "you're coming", because the venue has not answered yet — and offers you a way to sign in
  properly on the account it just made you, so you can choose your own seats next time.
- A new help page, **Going to an Event**, covers all of it.

## 2.0.0 · 2026-09-12

- Events have a **Menus** page: every night, and under it every sitting you serve — breakfast,
  lunch, dinner, snacks, a late supper. Dishes are typed one to a line with the course before a
  colon if you use courses, arrows move a sitting to where it actually falls in the night, and one
  button saves the weekend.
- Sittings read in the order you arrange them and never by the clock, because a night runs from
  the evening people arrive through the morning they come down — so the eight o'clock breakfast
  belongs after the seven o'clock dinner it followed.
- Every guest's dietary note now becomes the sheet a cook works from — **what the kitchen needs**,
  from the event page or the booking board. It says how many people you are expecting, how many
  told you something, and how many nobody has named. The same words typed by several people are
  counted together; two different wordings of the same thing stay two lines, because guessing they
  are one would eventually merge two that are not.
- The kitchen's sheet can be read one night at a time, and built as one sheet for each night so
  every service prints on its own page.
- Events have a **Bookings** page. It opens on what is waiting on you — every party nobody has
  answered, soonest deadline first — rather than on a list of everybody you would have to search.
- A party holding places says how long is left, and one button gives them longer without you
  having to decide anything yet. If holds have already run out you can give them all back at once.
- Opening a party asks where they are actually staying, starting from what they asked for. Moving
  a party of three out of a double and into the suite is one change of a dropdown, and if they do
  not fit the refusal names the room and how many more it sleeps.
- The house below shows one night at a time: settled places solid, ones somebody is still holding
  hatched, and ones you have held back marked as not on offer.
- On a seating plan, the number of seats you pick is the size of your party. Holding one seat for
  four people used to be possible and could never then be confirmed.
- Where an event sells its places by seat, guests now pick their own on the plan and what they
  choose is held for them until the venue answers. Everybody else sees those squares as waiting on
  an answer and cannot take them.
- If two people reach for the same seat at the same moment, one of them gets it and the other is
  told which seat went, by name, with the rest of their choice still theirs.
- A hold lasts as long as the venue said. When it runs out the places go back and the guest is told
  — they stay on the venue's list and are welcome to choose again.
- A venue can hold a room or a seat back, either for one night or for the whole run, and say
  whether it is out of use or being used by the venue itself. What a guest sees is which of those
  two it is, never the venue's own note about it.
- A family can now take two rooms, and a party of three can take three seats. Before, a booking
  quietly kept only one of them.
- Guests' names, addresses and dietary notes on the booking board now need permission to read.
  Any member of the group could see them.
- Events now move themselves along: on the site, then on now when the first night starts on the
  venue's own clock, then over when the last one ends, then filed away a fortnight later. Nobody
  has to remember to do any of it.
- When an event is filed away, anybody still waiting on an answer is told it has passed rather than
  left waiting for ever, and the organizer is told what was closed on their behalf.
- Calling an event off more than 48 hours before it starts gives the event credit back, and the
  event goes back to needing one — so it is never both paid for and refunded. Inside 48 hours the
  credit stays spent, and putting the event back up then costs nothing. The card says which of the
  two will happen before you press anything.
- An event that has already happened can no longer be taken back to a draft. It ran, and it stays
  on the record.
- An event with a minimum number gets Yes-it's-on and No-call-it-off buttons, and a reminder a week
  and a day before the date you said you would decide by. Calling it off for want of numbers works
  exactly like any other cancellation.
- An event now says what state it is in, in one word, everywhere it appears: draft, live, on now,
  over, archived or called off. It used to be worked out separately on each screen from three
  different flags, and they did not always agree.
- Before you can publish an event, a checklist says exactly what is missing and links to the place
  you fix it. The publish button refuses in the same words, so there are no surprises after you
  press it.
- An event records who agreed it may happen at its venue: your own place, or somebody you arranged
  it with directly and when they said yes. Asking a venue that is on this site is coming later, and
  the page says so rather than leaving the option out.
- You can now say what a day costs, when bookings close, the fewest people that make the event
  worth running, and the date by which you will decide. All of these were readable and none of them
  could be set.
- You choose whether guests ask for a place and you put them somewhere, or pick their own on the
  plan and hold it until you answer. Switching is refused once anybody is booked or waiting,
  because it would change what their booking means.
- Un-calling-off an event brings it back as a draft, so putting it in front of people again is a
  decision you make on purpose. Publishing it a second time costs nothing.
- An event now has a plan you draw. A venue that lets rooms picks them from a list and places them
  on a floor; an evening sold by the seat gets whole blocks of rows added at once, with a center
  aisle put in wherever you want one. Rows skip I and O, because on a printed ticket they read as
  1 and 0.
- Sections on a plan carry a name, a color and a price, and the price is printed once for the
  section rather than on every seat. Prices are shown to guests and never charged here.
- The plan works on a phone, where it is there to be read and adjusted a room or a seat at a time,
  and says so rather than pretending a four-hundred-seat house is an afternoon's work on a phone.
- Site administrators can see every email the site has meant to send: when it was written, whether
  the mail server took it, how many times it has been tried and what went wrong. A message that
  failed can be put back in the queue, one at a time or all at once after a problem is fixed.

- A green tick now marks anything the site has actually proved — a confirmed email address,
  two-factor being on — and says what was proved and when if you hover it. An amber one means the
  opposite and always says what to do about it.
- Adding an email address to your profile now confirms it. The link is sent as soon as you save,
  rather than waiting for you to find a button, and the card tells you what it did.
- An email address has to be confirmed before it can be made your primary one, which was already
  true of making it public.
- Events that run overnight take bookings. A venue ticks which of its rooms an event is using, and
  guests ask for a room on named nights or a day pass for the day. A party is one booking with one
  lead and as many named guests as there are people, each with their own dietary note.
- Asking holds nothing until the venue confirms, so an event keeps taking requests after it is full
  and the overflow is a waiting list rather than a closed door.
- Bookings can be changed after they are confirmed, by the venue or by the guest. A guest asks the
  venue to release a confirmed room rather than freeing it themselves, because the venue has
  catered and staffed against it.
- Confirming a booking now emails the guest, with a QR pass they show at the door and a calendar
  entry for each night they have booked. One code admits the whole party. Turning a booking down or
  releasing one writes too, and carries the venue's own reason.
- A venue can scan a pass at the door and be told who has arrived, how many, and which room —
  or be told in plain words why a code does not admit anybody, which is more use than "invalid".
- Changing a confirmed booking replaces its pass automatically, so a code in somebody's pocket can
  never quietly say the wrong thing. A pass can also be reissued for a guest who lost the letter,
  or withdrawn with a reason the door reads out.
- The bell now has its own rows for event bookings, separate from tour sign-ups, so a notification
  lands on the screen the decision is actually made from.
- An event can publish what it is serving. One card holds every sitting of the weekend — breakfast,
  lunch, dinner, a late supper, snacks — with the dishes under each and what is in them. Guests
  whose place has been confirmed can read it.
- A venue can see the dietary sheet its kitchen works from: how many people are expected, how many
  said something, and how many nobody has named yet. Notes typed the same way are grouped with a
  count, and two different ways of saying one thing are never merged into one.
- A venue can invite somebody who has no account here by email. The link proves their address and
  puts a day-pass request on the venue's board, which the venue then confirms as usual. Nothing is
  held until they accept, and the screen says so.
- The Field Kit's video is easier to find. Choosing what a session records — magnetic field, sound, video, location — now happens before the session opens, not part-way down a running session's screen.
- A venue's rooms can now say what they sleep and whether they may be booked, which is separate
  from whether they are shown publicly. A room left without a number is one to ask the venue
  about; a room that says zero is one nobody sleeps in.
- The event page now links to the venue's rooms, so describing them is one click from the event
  that is going to offer them.

## 1.8.0 · 2026-09-11

- An investigation can now run across more than one day.
- Ghost walking tours have their own kind of listing, with a reserved seat you can hold from your phone.
- Fixed price bands showing the wrong figure on the billing screens.
- Date fields accept the arrow keys again.
- Fixed a pop-up opening behind the window that had asked for it.
- Countdowns and timers now measure elapsed time rather than counting ticks, so they no longer run slow on a busy machine.

## 1.7.0 · 2026-09-10

- Maps across the site are now Apple Maps.
- You can sign in to the website with your Apple Account.
- Addresses are looked up as you type when adding a place.
- Deleting your account now also revokes the Apple sign-in that was attached to it.

## 1.6.2 · 2026-09-09

- The home map shows the cases that are yours.
- Maps load what is in view instead of everything at once.

## 1.6.1 · 2026-09-08

- The help pages and the product documentation were rebuilt against the current site.

## 1.6.0 · 2026-09-06

- Anyone can report a case from the public site.
- An export that is missing its media now says so instead of producing a broken file.
- A canceled export stops immediately.
- The administrator's user list keeps its actions on one line.

## 1.5.2 · 2026-09-05

- A pass of fixes across the video editor.

## 1.5.1 · 2026-09-02

- Fixed a save that appeared to hang when nothing had been typed.
- Sessions that lost their owner are cleaned up, and the cleanup can be run selectively.

## 1.5.0 · 2026-08-31

- Groups can be deleted, properly, along with everything that belonged to them.
- Field sessions published to a public place now say whether what was recorded was unusual.
- A free account holds 2 GB of recordings and files.
- Confirmation emails can be resent from the message itself, and every email now looks like the site.
- Errors are written to a log an administrator can actually read.
- Menus and buttons that never applied to you are no longer shown at all.

## 1.4.0 · 2026-08-30

- Subscriptions are live end to end, from checkout to seats.
- The pricing page shows real, round numbers.
- Field sessions recorded at a public place accumulate into that place's own archive.

## 1.3.0 · 2026-08-27

- A guide can sign somebody up on the spot, with no account and no phone.
- Trial notices tell you where you are before anything is charged.

## 1.2.0 · 2026-08-26

- A request to investigate is reviewed and voted on, and the first group to accept takes it.
- What each role may do is now decided in one place, so a menu no longer leads to a refusal.
- Clients can see which groups are able to take their case before choosing one.
- Large files upload in pieces, so a dropped connection no longer costs the whole upload.

## 1.1.1 · 2026-08-25

- Media previews stream instead of loading the whole file first.

## 1.1.0 · 2026-08-24

- The feed opened: posts, replies, likes and media, with moderation behind it.
- Work at a private residence can be marked private, and addresses are held back accordingly.

## 1.0.0 · 2026-08-23

- Roles and permissions can be granted and taken away from a screen.
- Groups can give their members titles.
- Investigations have duties, and cases have named contacts.
- Profiles have avatars, including three you can choose without uploading anything.

- Site-wide announcements.
- Attendees can submit what they recorded at a public event, and a member accepts it.
- Billing, subscriptions and what happens when one lapses.

- Sign-up, permanent @names, and two-factor authentication.

- The site opened to its first members.
