# Guides page design

The front end for the RestedXP guides feature: the page, its states, and the sign-in dialog. The API, the token handling and the generated addon write are in [restedxp-guides.md](restedxp-guides.md), which is the source of truth for everything this page talks to.

Rendered mockups of every state: https://claude.ai/artifact/2o3JamD7X4xRvjWRiDRnTL

Fourteen frames at 1100x720 plus a notes frame, in the order below. Foundations, palette, type and surfaces are unchanged from [home-and-settings.md](home-and-settings.md), and the frames carry no colour outside that palette.

## Shell

A third `NavigationView` menu item, `Guides`, after `Addons` and `Sync`, with `Settings` staying on the footer. The item is present only while the RXPGuides addon is installed in at least one WoW install and a RestedXP session exists; otherwise it is collapsed, and leaving either condition while on the page returns the user to Addons. The title bar account chip is the steward-server identity and does not change; the RestedXP identity is a separate account and lives on the line under the page title, so the two are never confused.

The sign-in entry point is on the Addons page, not here: the RestedXP Guides addon row shows a `Sign in to RestedXP` button in its action area while the addon is installed and there is no session. It opens the sign-in window, and a successful sign-in reveals the Guides item and navigates to it once. With that gate, the page's own signed-out state (frame 01) is unreachable and is dropped; the header only carries the signed-in treatment.

## Layout

The layout follows the approved Sync page pattern in `docs/design/mockups/page-headers.html`, which supersedes the frames' account strip and install expander. Top to bottom:

1. Page header. `RestedXP Guides` at 26/600, with a `Refresh` button right-aligned on the same row.
2. One secondary line under the title, never wrapping and trimmed with an ellipsis: "{RestedXP username} · {BattleTag} · checked {relative time}", the username in primary text, the BattleTag part omitted when there is none and the checked part from the last guide timestamp check, followed by `Sign out` as a hyperlink button. No avatar.
3. A second line in caution text, "WoW is running, /reload to load new guides", shown only while `Guides.lua` was written after the selected install's client started and no saved variable has been written since (`SavedVariablesFreshness.AwaitsReload`, the write time being the recorded generation), so it clears on the next `/reload` or logout.
4. The banner list and the session-expired `InfoBar`.
5. A small `Keep in game` caption, then one grouped Surface card for the install selected in the title bar's install picker (see `addon-manager.md`), full width and edge-aligned like the Sync card and the Addons table. There is no per-install header or expander: the install name and path live in the picker. The card's first row is "Base guides", the guides that ship inside RXPGuides itself: its checkbox is ticked and disabled, its icon is the RXPGuides row's icon from the Addons page, and its second line reads "Included with the addon, updated {relative}" from that row's release date (`RestedXpInstallViewModel.BaseGuidesText`), or "Included with the addon" before a release is known. It writes nothing; the product rows follow it. When the selected install has no RXPGuides, a Surface card reading "RestedXP Guides is not installed on {install}." takes its place; the selection is not switched. Guide writes, confirmations and saved-variables watchers still cover every install.
6. In the card, one row per owned product: checkbox, product name at 13.5px, "Updated {relative time}" in dim beneath, and a status pill at the right on each kept row. With no products, the "No guides on this account" row stands in their place.
7. The card's last row: a document glyph, "Guides.lua · written {relative time}" (the file name in mono, the time from the install's recorded `restedxp_guides_generation`, "not written yet" when there is none), the full path of `Interface\AddOns\StewardGuides\Guides.lua` as the row's tooltip, and `Write again` with its busy ring at the right.

`productName` from `/user-products` is the row's name, and the relative time comes from that product's entry in `/addon/get-all-timestamps`. `productImageUrl` from the same response is the row's 36px cover beside the checkbox (6px corners, dimmed on a row for another client), cached through `ManifestIcon` in `%LocalAppData%\Steward\icons` under `restedxp-{productName}` and refetched once per run.

## Several products per install

The frames' checkbox per row stands. The `RXPString` route would have held one product per account, but it is dead on this client (see [restedxp-guides.md](restedxp-guides.md), "Getting the string into the addon"), and the generated-addon route that replaced it hands each string to the importer's paste path, which is additive. Verified in game on 20 Sep 2026 with Forever and Mists together.

So the row control is a `CheckBox`, any number of owned products can be kept per install, and every kept row carries its own pill. Products whose client flavour is not the install's (the "Client gating" section of the same doc) stay listed, in Text mute, with the checkbox disabled and a dim "Not for this client" line in place of the updated time, and a tooltip on the row reading "{product} is for another client. This install is {install}."

Because the addon file is only read at login or `/reload`, there is no client-closed rule any more: the "Waiting for game to close" state is gone, and the written state reads "Written · imports on next login or /reload".

## States

| State | Trigger | Page |
| --- | --- | --- |
| All current | The addon's saved variable marks the string | Success pill `Up to date` per kept row |
| Downloading | A newer timestamp, fetch running | Accent-tinted row, pill `Downloading`, indeterminate `ProgressBar` under the row |
| Written | `Guides.lua` regenerated this session | Success pill `Written · imports on next login or /reload`, clears on the next `/reload` or logout after the import |
| Failure | Download or write failed | Critical-tinted row, pill `Failed`, "Download failed. Retrying in 10 s." and a `Retry` button |
| Rejected | The saved variable carries the current generation and a status text for the string | Critical-tinted row, pill `Failed`, the addon's own status text as the message, `Retry` re-writes the folder |
| Not finished | The saved variable carries the current generation, with neither a mark nor a status for the string | Caution-tinted row, pill `Not finished`, dim "Import did not finish; it runs again on the next login", no `Retry` |
| Session expired | RestedXP signed in before on this machine (`restedxp_signed_in_before`) and no session now | Caution `InfoBar` above the cards, not closable, "Your RestedXP session expired. Sign in again to keep your guides current." (with no saved credentials: "Your RestedXP session expired. Sign in again, and turn on "Remember my RestedXP username and password on this device" so Steward can sign you in again by itself.") with a `Sign in to RestedXP` action that opens the sign-in window prefilled; rows disabled and dimmed. The Guides nav item stays while the flag is set, and only a sign-out clears it |
| Sign-in waiting | The hidden re-login stopped at a step that needs the user | The session banner reads "RestedXP needs you to finish signing in. The sign-in is waiting at the step that needs you."; its `Sign in to RestedXP` action reveals the waiting window. The flow is in [restedxp-client.md](restedxp-client.md) |
| Remember hint | Signed in now or before, no saved credentials, session not expired | Informational `InfoBar` above the cards, not closable: "RestedXP now signs you out 10 hours after each sign-in. Turn on "Remember my RestedXP username and password on this device" so Steward can sign you in again by itself." (`RestedXpViewModel.RememberHint`, quoting `RememberLabel`, the checkbox's own label). It hides once credentials are saved, and while the session-expired banner shows, whose text then carries the hint |
| Loading | Signed in, first `/user-products` and timestamps fetch of the session still running | A row with a 16px `ProgressRing` and "Loading your guides from RestedXP…" in place of the product rows; never shown while a fetched list is on screen |
| No purchases | `/user-products` empty | "No guides on this account" with a `Browse guides` link |

The retry wording matches the account page's own guard, which reads "Try again in 10 seconds".

One state is missing from the frames. The import string ends in a minimum addon version and the addon refuses a string below its own, so a Steward-driven RXPGuides update can invalidate a string written earlier. That reads as a caution row, "Needs a newer guide, fetching", not as a failure: Caution tint on the selected row, pill `Needs a newer guide`, dim line "Fetching a build for RXPGuides {installed version}", indeterminate bar under the row as in frame 03. Frame-equivalent: frame 04 with the running dot off and that copy.

## Sign-in window

A window titled `Sign in to RestedXP` hosting an embedded webview on the RestedXP login page. The page asks for the credentials, the Cloudflare check and the authenticator code. Steward shows no credential fields of its own; under the webview is the opt-in "Remember my RestedXP username and password on this device" checkbox. The flow is in [restedxp-client.md](restedxp-client.md).

## Control mapping

| Element | Control |
| --- | --- |
| Page slot | `NavigationView` menu item, third |
| Account line | `TextBlock` of `Run`s beside a `HyperlinkButton` for Sign out |
| Install card | `Border` on Surface at 8px, rows divided by hairlines, matching the Sync card |
| Product rows | `ItemsControl` with a `CheckBox` per row, disabled for a product of another client |
| Row progress | `ProgressBar`, indeterminate |
| Status pills | `Border` + `TextBlock` on Chip, semantic foreground |
| Session message | `InfoBar`, page level |
| Sign-in | `ContentDialog` |

## Deliberately absent

- A guide picker or preview. The page keeps guides current; choosing which to follow is the addon's job in game.
- A progress percentage on the download. The string is one file and the page shows an indeterminate bar rather than a fake figure.
- Any handling of the RestedXP password. It is entered only in the RestedXP web page.
- A manual import-string box. The generated addon (route 3 in [restedxp-guides.md](restedxp-guides.md)) is the only path this page uses.
