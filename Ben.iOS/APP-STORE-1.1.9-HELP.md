# Help to add when IsHaunted 1.1.9 is live

**Done 12/06/2026:** 1.1.9 approved and released; the paragraph below is in the-mobile-apps.md.

Held back until the App Store has 1.1.9. People on 1.1.8 see only a spinner while a session sends, and the
help is read by everybody. Drafted 12/05/2026 from the code on `release/ios-1.1.9`, in the app's own words.

## While a session sends

In `Ben.Web.Services/Help/Content/the-mobile-apps.md`, under `### Sending a session to your group`, add a
paragraph after the one that ends "not as a pile of separate uploads.":

> While it sends, a bar under **Send** shows how much has gone of how much, how fast, and about how long is
> left, then that the site is storing it. Keep IsHaunted open until it's sent. On iPhone Duo, folding or
> opening the phone closes the send screen but not the send: open it again to see how far it has got.

Check step 5 of section 2 in `APP-STORE-1.1.9.md` first. If the send screen stays open when the Duo is
folded, leave out the last sentence.

## On iPhone Duo

Nothing to add. The `**On iPhone Duo**` paragraph under `## What's in the app today` still describes the
app, and the blackout help (Your brightness goes back…) is true on either screen.

When it's in, mark this sheet done, add a line under `## Unreleased` in
`Ben.Web.Services/Changelog/Content/webapp.md` that the help describes the send progress bar, and rebuild
the product PDF (`docs/README.md`).
