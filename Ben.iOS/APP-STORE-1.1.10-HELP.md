# Help to add when IsHaunted 1.1.10 is live

**Done 12/17/2026:** 1.1.10 was released 12/07/2026; the sentence below is in the-mobile-apps.md.

Held back until the App Store has 1.1.10: on 1.1.9, switching apps still stops a send. Drafted 12/06/2026
from the code on `release/ios-1.1.10`, in the app's own words.

## While a session sends

In `Ben.Web.Services/Help/Content/the-mobile-apps.md`, under `### Sending a session to your group`, in the
paragraph that begins "While it sends, a bar under **Send**", replace

> Keep IsHaunted open until it's sent.

with

> It keeps sending if you switch to another app or lock the phone; only swiping IsHaunted away in the app
> switcher stops it. If the connection drops, it says so: tap **Send** to try again.

When it's in, mark this sheet done, add a line under a new website version in
`Ben.Web.Services/Changelog/Content/webapp.md` that the help says a session keeps sending in another app,
and rebuild the product PDF (`docs/README.md`).
