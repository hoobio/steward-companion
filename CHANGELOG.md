# Changelog

## [0.37.5](https://github.com/hoobio/steward-companion/compare/v0.37.4...v0.37.5) (2026-12-28)


### Features

* ✨ Release notes show New Features and Bug Fixes as headings ([a91d320](https://github.com/hoobio/steward-companion/commit/a91d320cc85b41d506bb6f9b13f04f47cbf1e9a8))


### Bug Fixes

* **sync:** ⚡ Clients wait a random time before they refetch after a change ([240b4b0](https://github.com/hoobio/steward-companion/commit/240b4b0cfb130ec17b3ad48b90d7d52f9685db63))


### Miscellaneous Chores

* 🔧 release 0.37.5 ([5dea352](https://github.com/hoobio/steward-companion/commit/5dea352bc37cb7357d6f1f962a05ca0cbf3cc94a))

## [0.37.4](https://github.com/hoobio/steward-companion/compare/v0.37.3...v0.37.4) (2026-12-24)


### Bug Fixes

* 🐛 RestedXP guide sync can be turned off in Settings, and its row button reads Login ([d09439b](https://github.com/hoobio/steward-companion/commit/d09439baf4ca39166ad3a2980e6fb4d72f12960f))

## [0.37.3](https://github.com/hoobio/steward-companion/compare/v0.37.2...v0.37.3) (2026-12-23)


### Bug Fixes

* 🐛 Steward stays responsive while many addons update ([e63412c](https://github.com/hoobio/steward-companion/commit/e63412ccf40d68634892c19a413dbb77871c4d88))

## [0.37.2](https://github.com/hoobio/steward-companion/compare/v0.37.1...v0.37.2) (2026-12-22)


### Bug Fixes

* 🐛 CI builds map source paths to /_/ so crash stack traces no longer show the runner's build paths ([9b5ff83](https://github.com/hoobio/steward-companion/commit/9b5ff83bbe852eb0c702da1f90b326c2908763e7))
* 🐛 Protected addon files stay exactly as downloaded ([5f38919](https://github.com/hoobio/steward-companion/commit/5f38919b924dd93fcb1368144435e6a49a87311f))

## [0.37.1](https://github.com/hoobio/steward-companion/compare/v0.37.0...v0.37.1) (2026-12-21)


### Bug Fixes

* 🐛 A dangling AddOns folder no longer crashes state load, and Load no longer rescans the disk for every cached provider record ([244faae](https://github.com/hoobio/steward-companion/commit/244faae5a797b3e4735a8c33f2e2546119ad4d8a))
* 🐛 repair two UI tests that fail on the preview's Windows and macOS runs ([#102](https://github.com/hoobio/steward-companion/issues/102)) ([f0c35e5](https://github.com/hoobio/steward-companion/commit/f0c35e5d31b90a047c0786eff9935f82148b2338))

## [0.37.0](https://github.com/hoobio/steward-companion/compare/v0.36.1...v0.37.0) (2026-12-11)


### Features

* ✨ Forward the raidLoot record on the characters push, kept for members even without a professions record ([828071b](https://github.com/hoobio/steward-companion/commit/828071be26c4621a69eee785276abf8295d32e2c))

## [0.36.1](https://github.com/hoobio/steward-companion/compare/v0.36.0...v0.36.1) (2026-12-02)


### Bug Fixes

* ✨ Hidden RestedXP re-login waits at a step that needs the user and asks them to finish it, for up to 10 minutes ([3ecdbab](https://github.com/hoobio/steward-companion/commit/3ecdbab6805d42ec91e49cf94bd3cbaba341f82d))
* ✨ RestedXP sign-in can remember the username, password and authenticator secret and signs in again when the session ends ([1ee92bf](https://github.com/hoobio/steward-companion/commit/1ee92bfe4fdd4e4771cdeae11ee09a5f498d1038))
* 🐛 RestedXP access token from steward-server is cached until it expires, reading expiresAt as Unix seconds ([eec3f00](https://github.com/hoobio/steward-companion/commit/eec3f00e9a852eaf01f9356b4779f387a6577da5))
* 💄 Guides page asks to turn on remember-me, since RestedXP signs out 10 hours after each sign-in ([55b2f37](https://github.com/hoobio/steward-companion/commit/55b2f37e4baa2ca28de2cfcc124101fafe6182fc))

## [0.36.0](https://github.com/hoobio/steward-companion/compare/v0.35.1...v0.36.0) (2026-11-30)


### Features

* ✨ RestedXP sign-in uses an embedded web view and steward-server keeps the session alive ([f98f116](https://github.com/hoobio/steward-companion/commit/f98f116844664a18020f050c25a6a5a66126b007))
* ✨ Sub-addons open in their own table view, and a sub-addon installs once per install so an uninstall stays ([5407e6d](https://github.com/hoobio/steward-companion/commit/5407e6d6dffa8b5717c4ccfe6f2429f46852da1f))
* ✨ The companion forwards each character's guild roster notes and an officer's in-game Discord link edits, and tells the addon it does ([6085ce1](https://github.com/hoobio/steward-companion/commit/6085ce1867ae4f723c36b33afac9a2a39720f87f))
* ✨ the officer push carries the addon's guild invite log as guildInvites ([ce0e329](https://github.com/hoobio/steward-companion/commit/ce0e329bb1e285d4b791bece214bc69d309ef62c))


### Bug Fixes

* ✨ A required addon can be uninstalled, taking every installed addon that needs it after a warning that names them, with Undo ([013a246](https://github.com/hoobio/steward-companion/commit/013a2465eb28ef9581ae913825ba99e6cddd0f7e))
* 💄 A click on the dimmed overlay closes the top dialog as its Close button does, unless the dialog is busy ([0e32776](https://github.com/hoobio/steward-companion/commit/0e32776703cb3282de4af20bfcbf557152c226cf))
* 💄 Sub-addons open in a dialog with the addon table instead of a drill-in page ([3ff30e8](https://github.com/hoobio/steward-companion/commit/3ff30e88d5c85fdacfc4f59f872c2a1b2b5f1ccb))

## [0.35.1](https://github.com/hoobio/steward-companion/compare/v0.35.0...v0.35.1) (2026-11-21)


### Bug Fixes

* 🐛 addon settings read HoobiScripts GUID character keys beside the old Name-Realm keys ([0e68b77](https://github.com/hoobio/steward-companion/commit/0e68b77f4f2db501a2395eb982af336f529db5b9))

## [0.35.0](https://github.com/hoobio/steward-companion/compare/v0.34.0...v0.35.0) (2026-11-20)


### Features

* ✨ a Not for this client guide row can be forced on from its context menu and written to the game ([be6284f](https://github.com/hoobio/steward-companion/commit/be6284fc837d3107aa88cb3156484c09279da065))
* ✨ the Steward sync file carries the signed-in user's gear builder sets as gearSets ([24c8c30](https://github.com/hoobio/steward-companion/commit/24c8c300e089efa6323f80ea1c2e2b9e43474f36))
* ✨ the Steward sync file comes from one server sync document, converted from JSON to Lua with no knowledge of its keys ([062b55e](https://github.com/hoobio/steward-companion/commit/062b55e3074dadaa3e3497d151c24d763d0169b9))


### Bug Fixes

* 🐛 a failed first sync pull is retried at once, an install restore skips a stale document, and a non-officer sign-out with no document clears the file ([9bb4c18](https://github.com/hoobio/steward-companion/commit/9bb4c18c49ab289eb7ad995e8b5ca589c8677de2))
* 🐛 members without the steward feature get their gear builder sets in the Steward sync file ([9ec78f6](https://github.com/hoobio/steward-companion/commit/9ec78f604be2a50a9b3be5c44f6e4793947d606c))
* 🐛 right-clicking a guide row that has no menu item opens no empty popup ([9fec67c](https://github.com/hoobio/steward-companion/commit/9fec67ccd0c7d58932c925282195c2c98e7e79f9))
* 🐛 sync document pulls run one at a time, a sign-out with no last document leaves the file alone, and client_outdated on a pull keeps the file ([f85765f](https://github.com/hoobio/steward-companion/commit/f85765f30e8c880b8783fed989b946d38534565f))
* 🐛 The access-ended notices list each addon once when it was removed from several game folders or in several passes ([698b80c](https://github.com/hoobio/steward-companion/commit/698b80c57e17683d934bd4a2144bb0a5941f0026))
* 🐛 the RestedXP Trailblazer Classic Era build is valid on the Forever client ([03ce20c](https://github.com/hoobio/steward-companion/commit/03ce20ca6f296dc5f2798970f0250ecef7c4c612))

## [0.34.0](https://github.com/hoobio/steward-companion/compare/v0.33.0...v0.34.0) (2026-11-18)


### Features

* ✨ addon rows read Updated when the install is newer than its release, and release notes show both times ([38b75c8](https://github.com/hoobio/steward-companion/commit/38b75c86e075d7605aa6c5f22aa608cc5a72e7fb))
* ✨ retired addons found in any AddOns folder show one banner offering to uninstall them, and the lost-access notice gives the retirement reason ([afd09ac](https://github.com/hoobio/steward-companion/commit/afd09acb6946f6fd6369663f52b64c1f0dfb9432))


### Bug Fixes

* 🐛 a retired addon the Recycle Bin cannot take shows a banner, and removal text says folders are moved to the Recycle Bin ([7fbdd22](https://github.com/hoobio/steward-companion/commit/7fbdd2248d01dde3f4dcdb220e0c8bbcaa85ebbd))
* 🐛 addon removal never blocks the window, a Local uninstall waits for WoW to close and names folders it could not move, and a folder with a nested junction is removed in one pass ([4dbd6e4](https://github.com/hoobio/steward-companion/commit/4dbd6e401631ef505bbc4cdc8cfb79c3288039c0))
* 🐛 addon removal refuses folder names Windows resolves to another folder and leaves files behind a junction untouched ([ae20840](https://github.com/hoobio/steward-companion/commit/ae2084026f2e8c99da614c40759bf6610be65224))
* 🐛 an addon update deletes the old folders a renamed addon no longer ships ([de4a460](https://github.com/hoobio/steward-companion/commit/de4a46082e37f5edff556f1b5d4f9d0d3bbad03b))
* 🐛 an addon update no longer deletes recorded folders the new release does not ship ([fd03687](https://github.com/hoobio/steward-companion/commit/fd0368738f372e3243f3e7ce52763f13d8ae74d2))
* 🐛 folders a managed addon's zip installs beside its main folder are no longer listed as Local addons ([0e89b2d](https://github.com/hoobio/steward-companion/commit/0e89b2d382fcfe5573a9f9019ac52b06d3955a53))
* 🐛 retired and Local addons go to the Recycle Bin, the retired banner names each folder and install and skips every recorded folder ([ec96bf0](https://github.com/hoobio/steward-companion/commit/ec96bf0b2e43509cd772cc4104ac85b54f36993c))
* 🐛 the removed-addons copy fallback stops on an unreadable folder, the retired banner hides while its removal runs, and a Local uninstall that stops part way says it did not finish ([c526a6f](https://github.com/hoobio/steward-companion/commit/c526a6fff192e8af18ffb88adee6022398167377))

## [0.33.0](https://github.com/hoobio/steward-companion/compare/v0.32.0...v0.33.0) (2026-11-13)


### Features

* ✨ forward the addon's signed talents record to the character sync ([e54fd79](https://github.com/hoobio/steward-companion/commit/e54fd79aa4ecae6b9dd993bdb5cb1bd37ab1b7da))
* ✨ the officer roster pull carries each attunement's holders into StewardSync.lua ([10d6e28](https://github.com/hoobio/steward-companion/commit/10d6e28612e256b9521091b8e6c0100236ec87cd))


### Bug Fixes

* 🐛 drop the /reload in-game hint and shorten long version labels ([e8d05d5](https://github.com/hoobio/steward-companion/commit/e8d05d52c34eb3332f7db6aded44366ba1d5a26c))
* 🐛 stale check shows as a dot on the refresh button, not text that pushed Update all off screen ([a0b1eb8](https://github.com/hoobio/steward-companion/commit/a0b1eb8cc86bd4bd92e55cc06bde228cc865ac57))

## [0.32.0](https://github.com/hoobio/steward-companion/compare/v0.31.3...v0.32.0) (2026-11-12)


### Features

* ✨ a failed addon row says Update failed, with a Details link to the full error ([4f06f2e](https://github.com/hoobio/steward-companion/commit/4f06f2e26023cb34c5635e90f047afd40d805fd9))


### Bug Fixes

* 🐛 an update replaces an addon's folder whatever it holds, refusing only a name that is not one folder ([da5ecb3](https://github.com/hoobio/steward-companion/commit/da5ecb3cd23f2961fad259e57593c29e5a90477b))
* 🐛 expand journey track rows when scoring a file for upload ([e51ef89](https://github.com/hoobio/steward-companion/commit/e51ef896a6a17c800f9c3caa3d7d01e07105f0c6))
* 🐛 the officer roster pull carries the guild's kill on sight list into StewardSync.lua ([a20e8b0](https://github.com/hoobio/steward-companion/commit/a20e8b0e5f76ffe64839a8519b5a3f74f6623024))
* 🐛 treat Folder-&lt;flavour&gt;.toc as an addon's own TOC, so QuestieTrace installs ([d532460](https://github.com/hoobio/steward-companion/commit/d5324600b4b946fe39e825ddbcefcc6838eab8ce))

## [0.31.3](https://github.com/hoobio/steward-companion/compare/v0.31.2...v0.31.3) (2026-11-07)


### Bug Fixes

* 🐛 a journey upload leaves out the chunks the server holds and names its stored file once ([d1bde68](https://github.com/hoobio/steward-companion/commit/d1bde68ba7b375438177bd5d86d8be2cebef7a2b))
* 🐛 a journey upload sends only the chunks the server does not hold yet, so a long journey keeps uploading ([f94d7de](https://github.com/hoobio/steward-companion/commit/f94d7de7870e39f04a8e2264c9b2db6bdf70ed8b))

## [0.31.2](https://github.com/hoobio/steward-companion/compare/v0.31.1...v0.31.2) (2026-11-04)


### Bug Fixes

* 🐛 always show the live Forever client when the beta is installed, without the copy wizard gate ([9a12fb8](https://github.com/hoobio/steward-companion/commit/9a12fb8b6e2c66036e8f343408148e03bad62617))

## [0.31.1](https://github.com/hoobio/steward-companion/compare/v0.31.0...v0.31.1) (2026-11-02)


### Bug Fixes

* 🐛 extract CurseForge zips that use backslash paths, and let an update replace an empty addon folder ([1cfe8b3](https://github.com/hoobio/steward-companion/commit/1cfe8b3ce9e6d7e36b5374155b20660f78563062))
* 🐛 strip texture and atlas markup from addon titles ([0920630](https://github.com/hoobio/steward-companion/commit/09206305067579e9ac99e1196efe2ed12930db06))
* 🐛 treat an AddOns folder without its own TOC as not installed, as the game does ([abb7f85](https://github.com/hoobio/steward-companion/commit/abb7f85ac879f00700321f978feb73f43df8f022))
* 💄 keep the Addons toolbar and column headers in place while the table scrolls ([a98f8b5](https://github.com/hoobio/steward-companion/commit/a98f8b57f6ce8f61f80bd63743b47ab4435edf82))

## [0.31.0](https://github.com/hoobio/steward-companion/compare/v0.30.0...v0.31.0) (2026-10-31)


### Features

* ✨ steward-server can override each client's display name, icon and countdown events, cached so they apply offline ([02509e1](https://github.com/hoobio/steward-companion/commit/02509e18d93b674fc188ab06ede5c31b45169f08))

## [0.30.0](https://github.com/hoobio/steward-companion/compare/v0.29.0...v0.30.0) (2026-10-31)


### Features

* ✨ Paste from website opens a dialog to edit and confirm the link, import errors show in a modal, and the Plan talents and Plan action bars cards are removed ([769e652](https://github.com/hoobio/steward-companion/commit/769e65228a66697a60e11fe33296e94fa3946154))
* ✨ talent plan exports carry the spell each node had when the plan was saved, and imports write or clear that stamp with the plan ([4c78cde](https://github.com/hoobio/steward-companion/commit/4c78cde21dd00f67d249821deeab5a933383cbeb))
* ✨ the addon row menu has Settings, which opens the website addon settings page on that addon's first tab ([8a0c24f](https://github.com/hoobio/steward-companion/commit/8a0c24ff0038ddfd395eb869ae8de7c2a92844dc))
* ✨ the addon settings export lists characters that have a WTF folder on a known realm but no HoobiScripts entry, so the website can add them before anyone enters the world ([4c21c75](https://github.com/hoobio/steward-companion/commit/4c21c752c00addfc478ef8fcbbfc7f3df3fea64d))


### Bug Fixes

* 🐛 Paste from website shows the link in a one-line box instead of a tall wrapped block ([4996442](https://github.com/hoobio/steward-companion/commit/4996442d26e3676e20b81bdc8ee4d234cb45d292))
* 🐛 Refresh and Rescan drop a found install whose folder was deleted while Steward runs ([70f0c46](https://github.com/hoobio/steward-companion/commit/70f0c468232a545ba6ef9ae3f3dcedc540ac55b0))
* 🐛 Send to Steward imports from the Store build, whose activation adds a slash after steward://import, and the export names a realm from the game's Connection.log when no recorded character names it, so New character works before anyone enters the world ([08ebdfe](https://github.com/hoobio/steward-companion/commit/08ebdfedbbdf5aed38c7f07718a69f0113fc1bb2))
* 🐛 the app reads the packed characters table the Steward addon now saves at logout, with professions and gear nested under each character ([789f717](https://github.com/hoobio/steward-companion/commit/789f717a8d126e41e2e59347b3244a57e1b4cb75))
* 🐛 the packed characters reader takes the addon's existing Comms codec, CompressString's default DEFLATE ([9e8739b](https://github.com/hoobio/steward-companion/commit/9e8739b51671ca26051dd89369e12d016a14190a))

## [0.29.0](https://github.com/hoobio/steward-companion/compare/v0.28.0...v0.29.0) (2026-10-27)


### Features

* ✨ addon settings and plans are edited on the website, and Steward exports and imports them through steward:// links ([f472220](https://github.com/hoobio/steward-companion/commit/f4722201e1c381ebf032198ac8608364a7e23ea9))
* ✨ Addon settings page edits HoobiScripts and Steward addon settings while the game is closed ([6c1379f](https://github.com/hoobio/steward-companion/commit/6c1379fe2b43e9f6f04748255a1aaee4eecf9cc0))


### Bug Fixes

* ✨ spell training plans and builder imports reach the game through Steward, and the import confirmation lists every slot, talent and spell it writes ([12f79bf](https://github.com/hoobio/steward-companion/commit/12f79bf7d768f402eea8055a5428f90f8c0c2b6b))
* 🐛 Addon settings saves each setting in the file of the addon that keeps it and asks before unsaved changes are lost ([7321946](https://github.com/hoobio/steward-companion/commit/7321946fc3e2387b325c7dd14ab2d78c222200de))
* 🐛 Steward frees its memory 3 seconds after its window loses focus ([66555ae](https://github.com/hoobio/steward-companion/commit/66555aed33d280362efbd99d9292cd150548ebd6))
* 🐛 Steward uses a few MB of memory while it is in the tray or behind other windows ([0c68644](https://github.com/hoobio/steward-companion/commit/0c68644058a6537b7ab299ff81b4140089bb9ad2))
* 🐛 Store screenshot script sends a JSON content type on its empty POSTs ([ed87dad](https://github.com/hoobio/steward-companion/commit/ed87dad3c494c8a1606e01eb59bc2de6b272b8d3))
* 💄 ComboBox lists show the page behind them blurred under the tint, as menus do ([c8eee40](https://github.com/hoobio/steward-companion/commit/c8eee40fec9c16cb02aac738faf157cfd64eea24))

## [0.28.0](https://github.com/hoobio/steward-companion/compare/v0.27.0...v0.28.0) (2026-10-26)


### Features

* ✨ ElvUI and Tukui install and update straight from TukUI and lead Get addons ([3754c44](https://github.com/hoobio/steward-companion/commit/3754c4480dc1f2e3dc999b84752bdd5e8e8ce0bb))
* ✨ sync file carries the ranks Steward never changes ([a77d7bf](https://github.com/hoobio/steward-companion/commit/a77d7bf5938c26e890aad6465f6088652a445cdf))


### Bug Fixes

* 🐛 Sync page centres its empty state and keeps the guild data card at the bottom ([489b1fd](https://github.com/hoobio/steward-companion/commit/489b1fd7e0fd077f62ffd0472b7fa3e8df16d4b1))

## [0.27.0](https://github.com/hoobio/steward-companion/compare/v0.26.1...v0.27.0) (2026-10-24)


### Features

* ✨ a middle-click starts autoscroll in every scrollable list, as in Firefox ([0da9973](https://github.com/hoobio/steward-companion/commit/0da9973a040df781e1fd81f3b7d97bd69edeeca0))
* ✨ RestedXP guides import on every World of Warcraft client, each guide going to the client its product name names ([1ce86d2](https://github.com/hoobio/steward-companion/commit/1ce86d24626a4ed0b1a7682604777efd6b3a84d1))
* ✨ Steward detects an installed ElvUI or Tukui and offers to adopt it, then updates it from TukUI on every client ([d389b5f](https://github.com/hoobio/steward-companion/commit/d389b5f21111a6d775df9a3145ee16696f3a9402))
* ✨ Steward manages addons on every World of Warcraft client, with Steward addons and sync on Forever only ([494012d](https://github.com/hoobio/steward-companion/commit/494012d3b729f3e6ea3e710bdd91617b4d41e859))


### Bug Fixes

* 🐛 a failed recorded-addon check names the source that failed, TukUI or CurseForge ([a18eb19](https://github.com/hoobio/steward-companion/commit/a18eb19165d7dc2bcda0724cc91f4757e8619c08))
* 🐛 Addons table column widths no longer change while the table scrolls ([ed1311f](https://github.com/hoobio/steward-companion/commit/ed1311f666fff4924e98504a27ed70d22d8f9644))
* 🐛 Adopt and Adopt all adopt every CurseForge addon whose folders share a local row, not only the first ([30b660c](https://github.com/hoobio/steward-companion/commit/30b660cd6fe77af05f270e9b1dec83b47416e6c2))
* 🐛 Get addons rows keep their Install button clear of the scroll bar's hit band ([d87eb8e](https://github.com/hoobio/steward-companion/commit/d87eb8ec5a87059b4f7126fbbaa7ecf80ad6f2b8))
* 🐛 scroll bars take clicks across a 22px band, so the thin collapsed thumb can be grabbed and dragged ([e48072c](https://github.com/hoobio/steward-companion/commit/e48072c5a6b5271ef7076dc321c3007bc2dc5ca5))
* 🐛 Settings stacks the cards of each section into one group with rounded outer corners ([f88a846](https://github.com/hoobio/steward-companion/commit/f88a846657c4860292cb8fffc56fba01ee6a4184))
* 🐛 the Forever launch countdown shows under the install picker only while a Forever install is selected ([8fa2fd5](https://github.com/hoobio/steward-companion/commit/8fa2fd50299f5466fad1c6fd982abd61e0f12412))
* 🐛 the MoP Classic install reads "Mists of Pandaria" in the install picker ([75626ec](https://github.com/hoobio/steward-companion/commit/75626ecdc3364b027deba4be2145ee0eb7fa8c70))

## [0.26.1](https://github.com/hoobio/steward-companion/compare/v0.26.0...v0.26.1) (2026-10-24)


### Features

* 🎨 deepen the dark layers to the hoobi-design Mirage scale (ground [#181](https://github.com/hoobio/steward-companion/issues/181)C26, surface [#1](https://github.com/hoobio/steward-companion/issues/1)F2430, raised [#242936](https://github.com/hoobio/steward-companion/issues/242936), chip [#15181](https://github.com/hoobio/steward-companion/issues/15181)F) ([8642cf8](https://github.com/hoobio/steward-companion/commit/8642cf84cf3e9836836e91c546ff1911d0f3e2c5))


### Bug Fixes

* 🐛 a direct CurseForge zip refused for a folder without a .toc is remembered as bad, so the next update goes straight to Steward API ([8b0fa7b](https://github.com/hoobio/steward-companion/commit/8b0fa7b6f29b7cd203597ae92ba578687979ce8e))


### Miscellaneous Chores

* 🔧 release 0.26.1 ([96bf4bd](https://github.com/hoobio/steward-companion/commit/96bf4bd3d48189f95dc49bcfd530f2dd91ecfdc2))

## [0.26.0](https://github.com/hoobio/steward-companion/compare/v0.25.2...v0.26.0) (2026-10-23)


### Features

* ✨ CurseForge update checks and installs read curseforge.com directly and fall back to Steward API when that fails ([14ce5e8](https://github.com/hoobio/steward-companion/commit/14ce5e80c0db5955f429c449820c4abcc6ab978a))
* ✨ Discord members with a custom avatar get a 32x32 Avatars file and an avatar path on the discord row of StewardSync.lua ([1af3fd2](https://github.com/hoobio/steward-companion/commit/1af3fd295178be74a0edb6c8371e7dca9400419e))
* ✨ StewardSync.lua carries the officer roster's guild rank targets as rankTargets ([fa28be9](https://github.com/hoobio/steward-companion/commit/fa28be9c32f276f65e4397a22e3010c287e31d18))


### Bug Fixes

* 🐛 a CurseForge addon checked directly keeps its required-by guard, and direct checks count only approved or released files ([16b3df3](https://github.com/hoobio/steward-companion/commit/16b3df326c72fd82bd95e36664b42d0249b32b4c))
* 🐛 a CurseForge channel whose only build was skipped for its status asks Steward API instead of reading as no build ([42fca2e](https://github.com/hoobio/steward-companion/commit/42fca2e726af95cba1520fdfa624040085402989))
* 🐛 CurseForge direct checks ask Steward API for a channel the newest files miss, read dependencies only at install, and skip direct for every addon only on network-level failures ([a2cb621](https://github.com/hoobio/steward-companion/commit/a2cb62131a371c4dcf48b0fd9a786a24c20cdfd3))
* 🐛 CurseForge direct checks follow the server's file filters, stop offering a direct file that failed, resolve requirements by mod id and keep catalogue addons on Steward API ([4d0455e](https://github.com/hoobio/steward-companion/commit/4d0455eb35a5d2c216d4b10fe670c316b5e0d3bd))
* 🐛 CurseForge direct lists alpha files, so the pre-release channel resolves without asking Steward API ([0fa661d](https://github.com/hoobio/steward-companion/commit/0fa661d9d4abc0af1c211f55263a3c5ca0aa974f))
* 🐛 the event streams reconnect with up to 10 s of random jitter, and reset their backoff only after a stream lived 2 minutes, so a server restart does not bring every client back at once and a stream that dies soon after connecting backs off ([7fd0959](https://github.com/hoobio/steward-companion/commit/7fd0959449a25acb921fd81a5b627965f19da1b3))
* 🐛 the journey upload starts a character's 30 s wait when the send returns, and waits a minute after a 429 with no Retry-After ([8047f2e](https://github.com/hoobio/steward-companion/commit/8047f2ea5a537acdfb26d6be213db811c72c029c))
* 🐛 the journey upload waits 30 s per character like steward-sync, so saves close together send one upload of the newest file, and a 429 waits out Retry-After without showing an error or holding back other characters ([ff1fbe5](https://github.com/hoobio/steward-companion/commit/ff1fbe5a3bd9d838ebecbfe79472b1cea58a9180))
* 🐛 the UI watchdog restarts Steward when Windows reports its window hung, and posting its beat can no longer stall it ([a12a4b4](https://github.com/hoobio/steward-companion/commit/a12a4b49ed242386de6cb342bdf4caa8092c94fb))


### Reverts

* ⏪ the UI watchdog's IsHungAppWindow check and thread-pool beat ([22aa62c](https://github.com/hoobio/steward-companion/commit/22aa62ca02f8d5c82858fa84487642cd5a2b4eed))

## [0.25.2](https://github.com/hoobio/steward-companion/compare/v0.25.1...v0.25.2) (2026-10-22)


### Bug Fixes

* 🐛 the sync wizard offers classic account names found in other game versions before the first Forever login ([e1e9c09](https://github.com/hoobio/steward-companion/commit/e1e9c090f157a5ecdd3daa4b65f3fcd8d946441e))

## [0.25.1](https://github.com/hoobio/steward-companion/compare/v0.25.0...v0.25.1) (2026-10-22)


### Bug Fixes

* 🐛 a banner asks players with an old WoW account name on Forever to sync their settings again ([85bc1ae](https://github.com/hoobio/steward-companion/commit/85bc1ae1851ff93e8059f15d71885afb184f3275))
* 🐛 a lone classic account name on Forever defaults to the first beta account ([1ae69b2](https://github.com/hoobio/steward-companion/commit/1ae69b2468b7090f566cdaecf654cf14430299bd))
* 🐛 copied account settings keep the save time the client agreed with the server ([5e17332](https://github.com/hoobio/steward-companion/commit/5e1733286f00f86aa809b8332cf8d2e31da2a6b9))
* 🐛 copied keybindings and edit mode layouts survive the live client's account data download ([431f593](https://github.com/hoobio/steward-companion/commit/431f593e439e723e3897e19bb45851064ce68e4f))
* 🐛 copying from the beta maps each beta account to the live account that has its old WoW name ([fba79f1](https://github.com/hoobio/steward-companion/commit/fba79f1dae708cfaaeb47c3a4bfbfffbfe52548f))
* 🐛 journey subzones are counted the way steward-server counts them ([bfc6328](https://github.com/hoobio/steward-companion/commit/bfc6328c34d81d9270b9eaaa84183b9f23788cdb))
* 🐛 the client's account-level SavedVariables folder is not a live account, and accounts that keep their name are not listed ([a2e478c](https://github.com/hoobio/steward-companion/commit/a2e478c7129ac20e226484161365294c44d66df9))
* 🐛 the Forever account banner is shorter and asks which beta account to copy ([65244e4](https://github.com/hoobio/steward-companion/commit/65244e4e90a19c39e7252ec5782c62cb4b12893e))
* 🐛 the sync wizard lists each Forever account and asks which beta account it copies from ([a3cbf3e](https://github.com/hoobio/steward-companion/commit/a3cbf3e8a02b7bb895297c041db4fdff21be061e))

## [0.25.0](https://github.com/hoobio/steward-companion/compare/v0.24.1...v0.25.0) (2026-10-21)


### Features

* ✨ a title bar countdown to the World of Warcraft: Forever launch, with the stress test and name reservation times in its menu ([bce7de8](https://github.com/hoobio/steward-companion/commit/bce7de8fa862e619f5ac71b45791f67bb2d9a85f))


### Bug Fixes

* 🐛 a Launch Battle.net button on the Addons page opens Battle.net on the selected install's game ([f138d16](https://github.com/hoobio/steward-companion/commit/f138d16b0b3b6c3cb9040d4808dd05c59dc64fe3))
* 🐛 Launch Battle.net presses Play when the selected Forever client is Battle.net's default, and stays enabled while the game runs ([8ab990c](https://github.com/hoobio/steward-companion/commit/8ab990c2c8f6a1731114274319db67fa30d1dc57))
* 🐛 menus and flyouts show the page behind them blurred and tinted, as hoobi-design's Mirage flyout does ([19c3f65](https://github.com/hoobio/steward-companion/commit/19c3f65fb75412c16ae6b5132322bb0ce189d1d5))
* 🐛 no journeys are uploaded before World of Warcraft: Forever launches ([04bb006](https://github.com/hoobio/steward-companion/commit/04bb006709d314991d10b01f76ccbe407da32133))
* 🐛 only journeys with an hour of play across three or more subzones are uploaded ([404340c](https://github.com/hoobio/steward-companion/commit/404340c4589498f500f39a408b787b1d3c89d0a8))
* 🐛 Steward restarts itself when a GPU driver reset leaves its window blank and the tray menu dead ([174d4c8](https://github.com/hoobio/steward-companion/commit/174d4c846e282861fc5dd4860d77cc43c8928617))
* 🐛 Sync from beta copies graphics and sound settings into the live Config.wtf, and copies account-level WTF files only ([cc6e002](https://github.com/hoobio/steward-companion/commit/cc6e002a72fdd72365e16f718dc66b9a23d2aa90))
* 🐛 Sync from beta copies the screen narration settings with graphics and sound ([7dbaf48](https://github.com/hoobio/steward-companion/commit/7dbaf48d729296124ec9a141c990f608c9cf91bf))
* 🐛 Sync from beta no longer copies the beta's Steward characters to the live install ([0af1258](https://github.com/hoobio/steward-companion/commit/0af12582ca62e488afb34bb7c8c5d412a19e06ba))
* 🐛 the 'Close World of Warcraft first' message clears itself once the game closes ([6406e09](https://github.com/hoobio/steward-companion/commit/6406e099f7aaa9b3f5c47ed2da34e3096930ba38))
* 🐛 the install picker fits its label, lists Forever installs first and turns its chevron while open ([cc6453d](https://github.com/hoobio/steward-companion/commit/cc6453da51c22f270406ffc1eda4ef215a00fa29))
* 🐛 the install picker reads Live now for a day after the Forever launch, then returns to its one-line size ([64e5178](https://github.com/hoobio/steward-companion/commit/64e517823531b31a8758c70320bf436179218dac))
* 🐛 the install picker shows the time to launch without the Launches in prefix ([5eacd1f](https://github.com/hoobio/steward-companion/commit/5eacd1f653fb92bcc5341b0f63494f180f338f4c))
* 🐛 the install picker's icon is 24px and the picker sits 4px lower in the title bar ([7e686ff](https://github.com/hoobio/steward-companion/commit/7e686ff077fd4340630092d4d63f7c71ee391547))
* 🐛 the launch countdown sits under the install picker's label and its timers in the picker menu, and the picker shows on Settings ([8a4b2bc](https://github.com/hoobio/steward-companion/commit/8a4b2bc0e0ac326aa01c2a395f7f58c4095da02b))
* 🐛 the live Forever install is selected over the beta from today ([92d2747](https://github.com/hoobio/steward-companion/commit/92d274747831bddb2542635d80ecbbce4d91b56f))
* 🐛 the live Forever install shows and pushes no characters until the game launches ([308a5e1](https://github.com/hoobio/steward-companion/commit/308a5e1d4ef0906f9010e64a627000297e5ab409))
* 🐛 the live install's Sync page drops the launch time from its not-out-yet message ([52c95f2](https://github.com/hoobio/steward-companion/commit/52c95f209d9fa34be53a2d67f5d11398f1d0f40d))
* 🐛 the Sync page says World of Warcraft: Forever is not out yet on the live install, which uploads no journeys before launch ([e2a265e](https://github.com/hoobio/steward-companion/commit/e2a265eb4c9a2d493fb59060bea079edbd6c7440))

## [0.24.1](https://github.com/hoobio/steward-companion/compare/v0.24.0...v0.24.1) (2026-10-17)


### Bug Fixes

* 🐛 a Linux feed install follows its feed's channel, and a release's Windows zip runs as its own portable build ([e650ff1](https://github.com/hoobio/steward-companion/commit/e650ff17c778f6a6ec5d256bc47cd6ba7a15199c))
* 🐛 a press in a window started without focus releases the dialog gate, so the Forever copy banner opens its wizard after a Store relaunch ([4f0ef1b](https://github.com/hoobio/steward-companion/commit/4f0ef1ba33ab607596907c9a7875ee0aa38afa28))

## [0.24.0](https://github.com/hoobio/steward-companion/compare/v0.23.2...v0.24.0) (2026-10-16)


### Features

* ✨ Steward runs one Avalonia app on Windows, Linux and macOS ([886dec9](https://github.com/hoobio/steward-companion/commit/886dec9649422fe198eb25dae3c3c7a1ac5d08a8))


### Bug Fixes

* 🐛 a locked StewardSync.lua no longer makes Steward re-check the server every few seconds ([8080a87](https://github.com/hoobio/steward-companion/commit/8080a87db572c69aa59c549a399e3a64303ab8ef))
* 🐛 BugGrabber's in-game icon no longer fails on every start ([bf62a2c](https://github.com/hoobio/steward-companion/commit/bf62a2c67eac2059e7820daa7d0825c8d9e40f7e))
* 🐛 confirmation dialogs start on Cancel, so a stray key never installs, removes or closes anything ([392c781](https://github.com/hoobio/steward-companion/commit/392c781124eac3e3a8488e68415dde3be36651bf))
* 🐛 Enter saves the Edit install and Release channel dialogs again ([1e94ba2](https://github.com/hoobio/steward-companion/commit/1e94ba28335a3ab9049481ec280b273e9b1c798c))
* 🐛 Settings links to the privacy policy, which lists what Steward reads, stores and sends ([fe07222](https://github.com/hoobio/steward-companion/commit/fe07222b3f8d624d2eacbf75d88dceef5ea7be04))
* 🐛 the account entry's tooltip no longer starts with a comma while your name is still loading ([b04a31e](https://github.com/hoobio/steward-companion/commit/b04a31e1be464f9be7070207c28ab1a772e6794d))
* 🐛 the Addons page error bar has a close button and even spacing above and below ([7b2581a](https://github.com/hoobio/steward-companion/commit/7b2581af5690d40cc65c63b2f002ed8af65f9804))
* 🐛 the Addons table no longer flickers between its stacked and column layouts at certain window widths ([80743a3](https://github.com/hoobio/steward-companion/commit/80743a3c90fa9980c0abfed147c65f98aa287a66))
* 🐛 the beta sync result shows as a toast that fades out after 6 seconds instead of a banner ([a3a9f7d](https://github.com/hoobio/steward-companion/commit/a3a9f7de84c2a77e97b0855f7f8c189432f6256e))
* 🐛 the Guides page shows a loading row while your guides load from RestedXP instead of "No guides on this account" ([c631ff7](https://github.com/hoobio/steward-companion/commit/c631ff7bc5dfc798731394b2dcb207f88ad2599e))
* 🐛 turning CurseForge management back on fills in BugSack and BugGrabber at once ([7424747](https://github.com/hoobio/steward-companion/commit/7424747ace865a3b0db361219338960564e35f9e))

## [0.23.2](https://github.com/hoobio/steward-companion/compare/v0.23.1...v0.23.2) (2026-10-14)


### Bug Fixes

* 🐛 copying from the beta skips the client's backup and checksum files and names what character settings covers ([2d8ddef](https://github.com/hoobio/steward-companion/commit/2d8ddef90f2eebb702c0020bdabd4c902869b118))

## [0.23.1](https://github.com/hoobio/steward-companion/compare/v0.23.0...v0.23.1) (2026-10-14)


### Bug Fixes

* 🐛 a fresh WoW install with no Interface or WTF folder yet is discovered from its .flavor.info ([9a62db6](https://github.com/hoobio/steward-companion/commit/9a62db685eabbb5176577b322cc1879a4ae5e240))

## [0.23.0](https://github.com/hoobio/steward-companion/compare/v0.22.1...v0.23.0) (2026-10-14)


### Features

* ✨ copy addons and how Steward manages them from the beta to the live Forever client ([92c7103](https://github.com/hoobio/steward-companion/commit/92c710349719f4dc35e06ac6f72fbaf148588bd0))
* ✨ point beta players without the live Forever client at Battle.net, and hold a hand-added live install for the copy wizard ([c9db8d5](https://github.com/hoobio/steward-companion/commit/c9db8d58046617d8742e3994dbd2140c5ad00f9d))
* ✨ support the live World of Warcraft: Forever client and move the selection to it from 1 Nov ([6d0ec6a](https://github.com/hoobio/steward-companion/commit/6d0ec6aef70414d481f2e961da82871f6c664bcd))


### Bug Fixes

* 🐛 an addon whose folder is gone reads as not installed, and a group's own sub-addons no longer hide its Uninstall ([f65c1b2](https://github.com/hoobio/steward-companion/commit/f65c1b205729506a7f9268e3d19606a142f56eb6))
* 🐛 the Forever install banner names the Stress Test and opens Battle.net from the tray, with no button when Battle.net is not found ([4681f25](https://github.com/hoobio/steward-companion/commit/4681f25c777573b01f95316abb37d2380276708c))

## [0.22.1](https://github.com/hoobio/steward-companion/compare/v0.22.0...v0.22.1) (2026-10-12)


### Bug Fixes

* 🐛 CurseForge scan takes icons from the match instead of one icon request per addon, which hit the rate limit on update all ([73c0df5](https://github.com/hoobio/steward-companion/commit/73c0df55f6f31d4ab346c5d69cdafa2f13668baf))

## [0.22.0](https://github.com/hoobio/steward-companion/compare/v0.21.2...v0.22.0) (2026-10-11)


### Features

* ✨ remove Steward addons the companion installed when access ends ([e35fcd6](https://github.com/hoobio/steward-companion/commit/e35fcd64cb9ef24b50dadec669f9abbe520c73ce))


### Bug Fixes

* 🐛 a curseforge:// link asks for confirmation before installing ([24ce8de](https://github.com/hoobio/steward-companion/commit/24ce8defbe4247d7bfcd30b9ec0c9762a50bf0be))
* 🐛 a revoked answer after sign-out no longer removes addons on a later sign-out ([4998485](https://github.com/hoobio/steward-companion/commit/499848551829849e9513d92f0c0ad3738165ce0b))
* 🐛 an access change during a background pass rechecks access once the pass finishes ([c9f6324](https://github.com/hoobio/steward-companion/commit/c9f63249f584f98a1c64dd41328db0b1acb6493d))
* 🐛 CurseForge installs and updates refuse a zip folder owned by another addon ([0b959eb](https://github.com/hoobio/steward-companion/commit/0b959eb86f1649e6ad998eac208e6181e9f7eeda))
* 🐛 fallback hoobiscripts row uses the protected route ([2553b04](https://github.com/hoobio/steward-companion/commit/2553b04e0e88d969fe2607be3db18dcf7716dd99))
* 🐛 generated Lua escapes control characters and picks a long-bracket level the text cannot close ([5fab329](https://github.com/hoobio/steward-companion/commit/5fab329bf42778db22de17a27aa6fe6f8c98532a))
* 🐛 journey uploads send level, class, kills, quests and deaths for the site's character list ([759d99a](https://github.com/hoobio/steward-companion/commit/759d99a74cd336d2e007e30109990077940b7a9b))
* 🐛 refetch the manifest and retry once when an addon zip returns 404 ([ca8cf16](https://github.com/hoobio/steward-companion/commit/ca8cf169c28f6940b2492b0e009ab0ebf0a67dc4))
* 🐛 sign-in stops at once for a user in no Steward server and survives stray callbacks ([9fca667](https://github.com/hoobio/steward-companion/commit/9fca66745b51b76f6a487f4a9e1b85971f326304))
* 🐛 sign-in stops at once when the code exchange answers not_member ([3d0a795](https://github.com/hoobio/steward-companion/commit/3d0a795efde390f2ee9f1698354c578d9dbee575))
* 🐛 the MSI download refuses a manifest version that is not strict semver ([f25d04d](https://github.com/hoobio/steward-companion/commit/f25d04ddbd74fdb74c9badd54fe7031d9645abaa))
* 🐛 the MSI self-update accepts a manifest version without the tag's leading v ([3be4bf9](https://github.com/hoobio/steward-companion/commit/3be4bf99fd257a97ccafa776bb039ae5fe89e092))
* 🐛 the MSI self-update installs only a hoobio/steward-companion release asset whose GitHub digest matches ([329c685](https://github.com/hoobio/steward-companion/commit/329c685265497cfe5ce093570acef237f67a9d98))
* 🔒 reject zip entries with dot segments, rooted paths or drive letters ([88ab0cd](https://github.com/hoobio/steward-companion/commit/88ab0cd3b1d4440edb5a8581e0d6a62f6a3514ca))


### Performance Improvements

* ⚡ manifest fetches send If-None-Match and reuse the stored manifest on 304 ([4ca0880](https://github.com/hoobio/steward-companion/commit/4ca08806de9bb2ae226d68fdf6a84a2e6ed33698))


### Reverts

* ⏪ journey upload summary fields, steward-server computes them from the stored file ([b987143](https://github.com/hoobio/steward-companion/commit/b987143429c56abd01951ffe7e4bc9aafff0b431))

## [0.21.2](https://github.com/hoobio/steward-companion/compare/v0.21.1...v0.21.2) (2026-10-10)


### Bug Fixes

* 🐛 closing to the tray plays the minimise animation instead of vanishing ([c538183](https://github.com/hoobio/steward-companion/commit/c53818303c6d563f62c78f7bfb724cf88944036d))
* 🐛 tray hide waits for the minimise animation to finish before hiding the window ([6a4ba91](https://github.com/hoobio/steward-companion/commit/6a4ba919f70fb2676dd9cd8e81f876db3e1cc293))

## [0.21.1](https://github.com/hoobio/steward-companion/compare/v0.21.0...v0.21.1) (2026-10-10)


### Bug Fixes

* 🐛 journey uploads get their own row on the Sync page ([82c5aa6](https://github.com/hoobio/steward-companion/commit/82c5aa679fa48c388107ef5f5f22c4cf9627b8f3))
* 🐛 the Character journeys row uses a WoW map icon like the other Sync rows ([f94ea68](https://github.com/hoobio/steward-companion/commit/f94ea685ee6f2bb6fbae9b4d7fc9ab0cacfcfb25))

## [0.21.0](https://github.com/hoobio/steward-companion/compare/v0.20.3...v0.21.0) (2026-10-10)


### Features

* ✨ + N folders opens a dialog of the other installed folders, standalone addons with icon, version and changelog ([34b9f81](https://github.com/hoobio/steward-companion/commit/34b9f81a7b35ea8634030d5fabfd94874d1d3613))
* ✨ catalogue rows declare their behaviour, with the Protected source for gated addons ([70820ea](https://github.com/hoobio/steward-companion/commit/70820eaacfd556b41f60beb4e1fc507830824f2d))
* ✨ install an addon's required dependencies before it and keep them while needed ([b8a2edb](https://github.com/hoobio/steward-companion/commit/b8a2edbec7078484222ede7ba8e3091b3d434067))
* ✨ journey uploads send X-Journey-Quality (subzones, active time, positions, addon version) ([7fb6911](https://github.com/hoobio/steward-companion/commit/7fb6911610359d1a27ef2f8f11cb1fdcda40718e))
* ✨ protected addons get their Core/Theme.lua written after every install ([35d3772](https://github.com/hoobio/steward-companion/commit/35d377256e2359b32251479aa6cec4eb33421214))
* ✨ protected addons show a padlock with the server's notice text ([8be5636](https://github.com/hoobio/steward-companion/commit/8be56362f62f705780a4a462cc44b6362928657f))
* ✨ upload each character's Steward: Journey saved variables to steward-server when the file changes ([49a5532](https://github.com/hoobio/steward-companion/commit/49a55329a3629951c8b871809de7a58942eb5b6d))
* ✨ write a Discord avatar TGA per directory person for the addon to draw ([c55c325](https://github.com/hoobio/steward-companion/commit/c55c325ad361907ebaf5097896db0ac8c78c322e))


### Bug Fixes

* 🐛 journey uploads run on the minute tick, so files written before the app started upload ([b5de41c](https://github.com/hoobio/steward-companion/commit/b5de41c84f37ba726b3e78267d66f41de34de363))
* 🐛 release channel radio centres on the whole option, not its first line ([cd10b2c](https://github.com/hoobio/steward-companion/commit/cd10b2ce96f1018eb0bb997356af53781a626e8f))
* 🐛 sub-addon dialog shows notice, channel and the table's version layout ([699ea39](https://github.com/hoobio/steward-companion/commit/699ea39994a7841d69e45803ebd051b47cda48aa))
* 🐛 the API unavailable banner waits 5 seconds before it shows ([39e82fe](https://github.com/hoobio/steward-companion/commit/39e82fed217aabc8ac0f99cc2d3c00f12b9d85dd))
* 🐛 the notice padlock sits right after the addon name ([3935d1a](https://github.com/hoobio/steward-companion/commit/3935d1a45ffcccd02c900fa2a01c92fe62c5dd1e))

## [0.20.3](https://github.com/hoobio/steward-companion/compare/v0.20.2...v0.20.3) (2026-10-06)


### Bug Fixes

* 🐛 keep normal process priority while in the tray so other apps never wait on a starved Steward ([ea2bc59](https://github.com/hoobio/steward-companion/commit/ea2bc592ecaa9cacfd00e1e79b0727a33c197a20))
* 🐛 rename Check for a new version to Check for updates ([34202b5](https://github.com/hoobio/steward-companion/commit/34202b59c37978aa454fd5ed3cdbff74c7d42dd8))
* 🐛 update the MSI build from GitHub releases instead of pointing at the Store ([0ae7db4](https://github.com/hoobio/steward-companion/commit/0ae7db4098ef83c84ca6900cc21478ddb9e0e091))


### Performance Improvements

* ⚡ cache app state between loads ([d0405e2](https://github.com/hoobio/steward-companion/commit/d0405e23334f5f61040cc8b1bbd30eb7558bc2d1))
* ⚡ cap the gc gen0 budget ([3a88662](https://github.com/hoobio/steward-companion/commit/3a8866243e9800483c0d8e4cbbc560b9bd8a3998))
* ⚡ decode addon, guild and avatar icons at display size and cache them ([64f9068](https://github.com/hoobio/steward-companion/commit/64f90681e4d09acf11d2204fa861e2ba07bf7b81))
* ⚡ drop unused log sinks and blocked wait threads ([9f0bb47](https://github.com/hoobio/steward-companion/commit/9f0bb4726c02150d248b7b756481860bec5b911d))
* ⚡ keep row notices after an update, close the state cache save race, decode icons at logical size ([bd3caf4](https://github.com/hoobio/steward-companion/commit/bd3caf45a71c9ed218c32b9395aa28f48109a989))
* ⚡ parse saved variables once per change and stop re-rendering the sync file to fingerprint it ([c6c521b](https://github.com/hoobio/steward-companion/commit/c6c521bdc28b95dcaa448143954d3bdba02ac293))
* ⚡ return the working set to windows when hidden to the tray ([a462eab](https://github.com/hoobio/steward-companion/commit/a462eab6c6eb36b9eaf18de0b9aed84c54977af1))
* ⚡ stop re-notifying unchanged addon rows ([3946a74](https://github.com/hoobio/steward-companion/commit/3946a748b1e47207b717fdfcf45a21381b624108))

## [0.20.2](https://github.com/hoobio/steward-companion/compare/v0.20.1...v0.20.2) (2026-10-04)


### Bug Fixes

* 🐛 bracket the StewardGuides chat prefix like the other Hoobi addons ([7ac4854](https://github.com/hoobio/steward-companion/commit/7ac48543ce542b1021a4a5e27f9439f9800ec7ef))
* 🐛 keep the sign-in screen hidden while a saved session is restored at launch ([a4e3634](https://github.com/hoobio/steward-companion/commit/a4e3634c26914a8d580134180ad3b6f009f374e8))
* 🐛 stop re-importing a both-factions guide string at every login ([3ba103d](https://github.com/hoobio/steward-companion/commit/3ba103d62801df6ecbe831fe346e059526890ee7))
* 🐛 write only Guides.lua into the published StewardGuides addon, gate its install on RestedXP sign-in ([4904808](https://github.com/hoobio/steward-companion/commit/4904808bfdf666c5eca289376c93f1139d0422f7))

## [0.20.1](https://github.com/hoobio/steward-companion/compare/v0.20.0...v0.20.1) (2026-10-04)


### Bug Fixes

* 🐛 drop guild roster observations from account files scanned over a day before the newest ([c5d1b56](https://github.com/hoobio/steward-companion/commit/c5d1b567038477ebfa7752599a38e30a556632dc))
* 🐛 forward each recipe list's and the bank's own signature so carried-over data is accepted ([5f24784](https://github.com/hoobio/steward-companion/commit/5f24784e3761cc70661107e06766745d5239354d))
* 🐛 forward the addon version on every synced entry outside the push gate ([96931fc](https://github.com/hoobio/steward-companion/commit/96931fcce7147b55f9bd9d67b9058452f7fb03bb))
* 🐛 identify a guild by the realm id in its guids when dropping stale account roster ([6e1f55d](https://github.com/hoobio/steward-companion/commit/6e1f55d5ad8543931adcac52c6ebe4453c19df3c))

## [0.20.0](https://github.com/hoobio/steward-companion/compare/v0.19.0...v0.20.0) (2026-10-04)


### Features

* ✨ push characters to steward-sync's canonical /api/sync/{guild}/characters route ([ab92cc8](https://github.com/hoobio/steward-companion/commit/ab92cc8ca2798035766a8829d4f705de1dc58711))


### Bug Fixes

* 🐛 drop the addon name and .zip from version labels, keeping the original in the tooltip ([25cb367](https://github.com/hoobio/steward-companion/commit/25cb367d9a30b489bef322c0b24ea9cd421e860b))
* 🐛 fall back to substring matching in the addon filter when no name matches at a word start ([dd57238](https://github.com/hoobio/steward-companion/commit/dd57238e98add42a5a05a28b5a84c2685d24ed91))
* 🐛 fetch CurseForge updates no more than a minute old on Refresh, keeping the longer cache for background checks ([794cbaa](https://github.com/hoobio/steward-companion/commit/794cbaa8cf26a258e929040da675746b2e87048d))
* 🐛 fit addon table columns to their content, ignoring outlier names, and collapse Channel and Source only when they do not fit ([5e085ac](https://github.com/hoobio/steward-companion/commit/5e085ac938ef7d12cc551847e6089c3b5c37c45f))
* 🐛 forward the signed character and guild rank fingerprints on every sync push ([2ea6ab6](https://github.com/hoobio/steward-companion/commit/2ea6ab66d7c1d50739a29534ef01f7ed50b2f0e6))
* 🐛 highlight the part of an addon name that matches the filter ([3ca47cd](https://github.com/hoobio/steward-companion/commit/3ca47cd84552cf6c2742fb96a0be6fffe80ac465))
* 🐛 keep automatic relaunches (Store update restart, Start with Windows) from taking focus ([5057d81](https://github.com/hoobio/steward-companion/commit/5057d81aa31d846d60e027029ddb57755baf8696))
* 🐛 leave signed fingerprints out of the push gate so a /reload with no data change pushes nothing ([861f18a](https://github.com/hoobio/steward-companion/commit/861f18ae71823fe3335e99756817a934c77c113d))
* 🐛 load the tray icon before adding it so it shows on Windows 10 ([28644ba](https://github.com/hoobio/steward-companion/commit/28644baae2e93496845d710b51d72b1c66fb590d))
* 🐛 match the addon filter at word starts so "res" no longer finds RareScanner ([a32b6ab](https://github.com/hoobio/steward-companion/commit/a32b6ab467887b0f2fa7e795e2866aba387281e7))
* 🐛 put the Addons error bar's action button on the right ([d0524a3](https://github.com/hoobio/steward-companion/commit/d0524a3f462c53e005bb9cbee0c4570bcf38bb35))
* 🐛 read Included with the addon on the Base guides row ([74186a3](https://github.com/hoobio/steward-companion/commit/74186a3fd1a29889f3ff2a23c718d5552b73e028))
* 🐛 regenerate Steward Guides when any TOC line besides its version changes ([5315a74](https://github.com/hoobio/steward-companion/commit/5315a74166e98dc1f41f5cb849dd2b748e0b5eff))
* 🐛 retry an operation that failed with a 5xx with backoff, clear the error once it succeeds and offer Retry on the bar ([5059a65](https://github.com/hoobio/steward-companion/commit/5059a65294dcda5c29aaa848d524aaa629dc0300))
* 🐛 retry refused connections and timeouts behind the unavailable bar on the shared backoff ([d93dd7e](https://github.com/hoobio/steward-companion/commit/d93dd7e78eb8c9c159d72f647e06338b3d190b59))
* 🐛 retry transient failures with capped backoff, clear their banners on recovery and drop gigagrug from the app ([a3eb9f1](https://github.com/hoobio/steward-companion/commit/a3eb9f1803f69c5df92f164398f250819fb80049))
* 🐛 share the leftover Addons table width between Name and Version by content need ([e2a6c93](https://github.com/hoobio/steward-companion/commit/e2a6c93e4a194a9cc55e4a80db8c9d5a5bc4195b))
* 🐛 show "Steward APIs are temporarily unavailable" for a 5xx and clear it once the next check succeeds ([5cdc11b](https://github.com/hoobio/steward-companion/commit/5cdc11bb9db4260b50a6efaacffa10574174189e))
* 🐛 show addon update progress as a bar along the row's bottom edge instead of growing the row ([d2183a1](https://github.com/hoobio/steward-companion/commit/d2183a1ac49419d486a93136df6065985b4bcf7b))
* 🐛 show BugSack and BugGrabber from CurseForge and hide Local rows while CurseForge is off ([17412d1](https://github.com/hoobio/steward-companion/commit/17412d108392cf2b70d0ab8d35ad47375e25f5fa))
* 🐛 show the guides that ship with RXPGuides as an always-on Base guides row on the Guides page ([924a057](https://github.com/hoobio/steward-companion/commit/924a057e007d422e74cbcf5444805ce3f8ae115f))
* 🐛 show Update instead of Sign in to RestedXP when the RestedXP row has an update ([55beb02](https://github.com/hoobio/steward-companion/commit/55beb02ded7b824e99ce0f425a5140828bfe64b8))
* 🐛 size Addons table columns from their content and drop column resizing ([649bff2](https://github.com/hoobio/steward-companion/commit/649bff2c1398b79631a17d8592839c60d53a936b))
* 🐛 skip RestedXP guide imports RXPGuides already has loaded and nest Steward Guides under RXPGuides ([792a6df](https://github.com/hoobio/steward-companion/commit/792a6df078ce24d0e0807f6289f0e3958aba4d07))

## [0.19.0](https://github.com/hoobio/steward-companion/compare/v0.18.5...v0.19.0) (2026-10-02)


### Features

* ✨ add optional character gender to the sync payload ([45ea077](https://github.com/hoobio/steward-companion/commit/45ea07736335551847924b4683fa6ecab487c1c2))
* ✨ sync character gear with the g1 fingerprint pinned ([d1bd495](https://github.com/hoobio/steward-companion/commit/d1bd49567133762e1125e0102cab7a21028458f9))


### Bug Fixes

* 🐛 forward the realm display name with character syncs ([bbc1f8c](https://github.com/hoobio/steward-companion/commit/bbc1f8cfa6a9978b980449ed756b8464223c43bb))
* 🐛 gate CurseForge on the addons feature and add a setting to turn it off ([7aa2ba3](https://github.com/hoobio/steward-companion/commit/7aa2ba30eacd675ff4370f6685ab98f72f561c1d))
* 🐛 route each character sync to every server that lists its WoW guild ([22e8236](https://github.com/hoobio/steward-companion/commit/22e823644fa530646957f57b4a5fc13acacfdf06))
* 🐛 shorten the /reload hint ([a4a66d8](https://github.com/hoobio/steward-companion/commit/a4a66d8a6305c602afe2b5e96a431378716a9040))
* 🐛 show every addon's release age with its local timestamp on hover ([450fc31](https://github.com/hoobio/steward-companion/commit/450fc315a51f5265df1fba3a50b64306bbd402fd))
* 🐛 skip empty equipped slots instead of dropping the whole gear record ([1a45568](https://github.com/hoobio/steward-companion/commit/1a4556895958d8ba8af041c3d4ae00b88588f7fc))
* 🐛 sync only characters from the server's allowed WoW guilds ([94844e0](https://github.com/hoobio/steward-companion/commit/94844e0be66213a20dddce45b518cfb6b7a1a30c))
* 🐛 tidy up multi-server character sync status and edge cases ([8a3156d](https://github.com/hoobio/steward-companion/commit/8a3156d84e33a56e2ef52b81dd4f6ed874f8071a))
* 🐛 widen the Version column before stacking an update's versions ([1ea824d](https://github.com/hoobio/steward-companion/commit/1ea824d7ea828ab25500983112b5aa4c7bd705f7))

## [0.18.5](https://github.com/hoobio/steward-companion/compare/v0.18.4...v0.18.5) (2026-10-01)


### Bug Fixes

* 🐛 fade up-to-date addons in a group's combined changelog ([a968a34](https://github.com/hoobio/steward-companion/commit/a968a34ec30607282b64d3603c6cccb9626df828))
* 🐛 open the changelog from the whole version line ([7507701](https://github.com/hoobio/steward-companion/commit/7507701a008e620e8c5cb6b1c1cb81c7b5fcdd3f))
* 🐛 strip non-ASCII characters from install names ([1c2edbc](https://github.com/hoobio/steward-companion/commit/1c2edbc1f30ba1892c9650130fbdb556c0798b97))

## [0.18.4](https://github.com/hoobio/steward-companion/compare/v0.18.3...v0.18.4) (2026-10-01)


### Bug Fixes

* 🐛 keep the changelog button at the right of the Version column ([2d86a38](https://github.com/hoobio/steward-companion/commit/2d86a380e99224e59e21b9cc277babe7147d776f))

## [0.18.3](https://github.com/hoobio/steward-companion/compare/v0.18.2...v0.18.3) (2026-09-30)


### Bug Fixes

* 🐛 show each RestedXP guide's cover on the Guides page ([4ffe005](https://github.com/hoobio/steward-companion/commit/4ffe00545b2f4cf30c1f5ca782022323172452a9))

## [0.18.2](https://github.com/hoobio/steward-companion/compare/v0.18.1...v0.18.2) (2026-09-30)


### Bug Fixes

* 🐛 send the RestedXP session cookie on the guide timestamps check ([4bee8ae](https://github.com/hoobio/steward-companion/commit/4bee8aea55945e62ee2b85f9f32512e75e2690e2))

## [0.18.1](https://github.com/hoobio/steward-companion/compare/v0.18.0...v0.18.1) (2026-09-30)


### Bug Fixes

* 🐛 open Settings and run the About update from a store_update banner ([5534097](https://github.com/hoobio/steward-companion/commit/5534097aeaee665629c9d05ec9741d04dc5db068))

## [0.18.0](https://github.com/hoobio/steward-companion/compare/v0.17.3...v0.18.0) (2026-09-30)


### Features

* ✨ fold sub-addons into their parent's row with one rolled-up update ([6f26a56](https://github.com/hoobio/steward-companion/commit/6f26a56b255f167814ae8559439cc42d05927d01))
* ✨ take the managed addon list from the Steward API ([df42438](https://github.com/hoobio/steward-companion/commit/df424381573a5cb9fd55cba1b5d361c987e51763))


### Bug Fixes

* 🐛 centre the install picker label ([5107779](https://github.com/hoobio/steward-companion/commit/51077795b0f76ffb4520f28110fbcd21bc3dddd8))
* 🐛 group the generated StewardGuides addon under the Steward category ([1cfc9f4](https://github.com/hoobio/steward-companion/commit/1cfc9f4f9b33292e47242afde1e780f5eccab707))
* 🐛 keep server-listed addons out of the Local scan and refuse updates while outdated ([a92f067](https://github.com/hoobio/steward-companion/commit/a92f067bcf16907c189bbdc8afb4e217bbbc0826))
* 🐛 open discord: links from banner actions ([1baa123](https://github.com/hoobio/steward-companion/commit/1baa123da63b9b69522143a84aae0aa2a346649e))
* 🐛 skip hidden or ignored sub-addons in the rollup and tolerate duplicate ids ([4d24401](https://github.com/hoobio/steward-companion/commit/4d2440164be480697e92e43866593263f0d7b9c4))

## [0.17.3](https://github.com/hoobio/steward-companion/compare/v0.17.2...v0.17.3) (2026-09-29)


### Bug Fixes

* 🐛 install every folder a CurseForge zip ships and keep failed rows aligned ([91d79b1](https://github.com/hoobio/steward-companion/commit/91d79b1d68aa41121ac8311bc67c8173047c3e7b))
* 🐛 stop showing installing after a Store update restarts Steward ([d8c5500](https://github.com/hoobio/steward-companion/commit/d8c5500d635e96b17482fe0373477d98237f8a1a))

## [0.17.2](https://github.com/hoobio/steward-companion/compare/v0.17.1...v0.17.2) (2026-09-29)


### Bug Fixes

* 🐛 confirm before closing when close to tray is off ([c28673c](https://github.com/hoobio/steward-companion/commit/c28673c91dd244111c2f6c1acd9341910af2ee8b))
* 🐛 let escape dismiss the close confirmation without hiding to tray ([23b18d9](https://github.com/hoobio/steward-companion/commit/23b18d9b05a38281d049e4d370cb51f5493115f1))
* 🐛 show an unmanaged addon as a local row straight away ([d2ec084](https://github.com/hoobio/steward-companion/commit/d2ec084df8dce798fcf6d1dd22017b89b241226e))
* 🐛 show ignored addons as updates ignored and let a CurseForge addon be unmanaged ([32551e1](https://github.com/hoobio/steward-companion/commit/32551e18cf53c7c042216fda11ba609e41a14b57))
* 🐛 warn before adopting while CurseForge or WowUp is running or starts with Windows ([f38c91c](https://github.com/hoobio/steward-companion/commit/f38c91c0e304bdc45da2858735af4b38b8445a8e))

## [0.17.1](https://github.com/hoobio/steward-companion/compare/v0.17.0...v0.17.1) (2026-09-29)


### Bug Fixes

* 🐛 add per-client jitter to background check intervals ([f1483b9](https://github.com/hoobio/steward-companion/commit/f1483b91ac921a98828017be5bb333072d623592))
* 🐛 adopt matched CurseForge addons explicitly instead of automatically ([b95f5aa](https://github.com/hoobio/steward-companion/commit/b95f5aad306ccafa5b4762b6d357eb01ab23c273))
* 🐛 align the channel dropdown with the channel column text ([1518c32](https://github.com/hoobio/steward-companion/commit/1518c327558f7d030a1935bd46e78adbbca4e697))
* 🐛 allow overriding the User-Agent for addon downloads ([0588876](https://github.com/hoobio/steward-companion/commit/0588876378cce118e723d6de7ded0f4b5c33b6c2))
* 🐛 animate the Addons filter tabs and stop them flashing white ([404dac2](https://github.com/hoobio/steward-companion/commit/404dac22a03e5a6000592491f0f4bdab7fc4b6fb))
* 🐛 animate the install and account dropdowns ([e24a528](https://github.com/hoobio/steward-companion/commit/e24a528d2536615a90e71dcf8bd8e8bb711f8355))
* 🐛 centre the install picker in the title bar ([1087c8a](https://github.com/hoobio/steward-companion/commit/1087c8a943b760c39aade1edf07f49dbfb13c55c))
* 🐛 check /api/me every 15 minutes while the access event stream is live ([a338f5c](https://github.com/hoobio/steward-companion/commit/a338f5c178fa9e3f7572807b48cb7a8e9764dfb6))
* 🐛 drop the account menu to the window bottom, centre and narrow the install menu, and put the role beside the name ([d9e542e](https://github.com/hoobio/steward-companion/commit/d9e542edd8b40f15d476597ffd16a4561f1ae1f0))
* 🐛 give managed addons an in-game icon when they ship none ([1de951b](https://github.com/hoobio/steward-companion/commit/1de951ba5effedcdf2fa90174f7ac45183c5961d))
* 🐛 install CurseForge links without a confirmation ([5b2ccd2](https://github.com/hoobio/steward-companion/commit/5b2ccd2899f4b106a613b6279e739fa920435202))
* 🐛 keep dialog buttons visible on hover and space them apart ([a7559db](https://github.com/hoobio/steward-companion/commit/a7559dbd79a851d900c074b740eeb1f48e00f0ba))
* 🐛 keep every filter tab background opaque so switching never flashes white ([749ccf8](https://github.com/hoobio/steward-companion/commit/749ccf8f9c13629a2707922e585eceb38ac32cd0))
* 🐛 move the account menu to the bottom of the navigation bar ([47a18d2](https://github.com/hoobio/steward-companion/commit/47a18d2cb80912adac3e47bc8cb8941ca7eb1590))
* 🐛 name CurseForge installs after their main folder ([9fb55f2](https://github.com/hoobio/steward-companion/commit/9fb55f21e1c800bad83dd4dcee1d8dd7eb021147))
* 🐛 open Default apps when another app already owns CurseForge links ([428b06f](https://github.com/hoobio/steward-companion/commit/428b06f59c0ef0d4d65667b289b375af43108505))
* 🐛 open the channel dialog for CurseForge addons ([cada475](https://github.com/hoobio/steward-companion/commit/cada4754eb9d81e9725b40bc39007a84156cfcb6))
* 🐛 open the install and account dropdowns without the janky animation ([862ee96](https://github.com/hoobio/steward-companion/commit/862ee96d17e1a6f0bc8fd84db84952bd528772a2))
* 🐛 prompt to make Steward the default for CurseForge links ([fec6314](https://github.com/hoobio/steward-companion/commit/fec6314e45fa58ea8fc2edbf8c6a0f8ab9c1ef28))
* 🐛 read the Forever client's own TOC for addon versions and interface ([9fc95c9](https://github.com/hoobio/steward-companion/commit/9fc95c903343625138a7933aa3799875a704f697))
* 🐛 render CurseForge changelogs with headings, nested lists and links ([ad64583](https://github.com/hoobio/steward-companion/commit/ad645837dfab2d2584c9b4b624e0e0d8bc187265))
* 🐛 report CurseForge download failures to gigagrug ([00e7fe8](https://github.com/hoobio/steward-companion/commit/00e7fe8e0c9ea81a3c2ea4b90e43962f7d408d50))
* 🐛 rewrite StewardSync.lua after a Steward install without pulling the roster again ([4e16a6d](https://github.com/hoobio/steward-companion/commit/4e16a6d1d323b89286f43e5f7e7065e85ee51bad))
* 🐛 run Update all in parallel batches ([453be87](https://github.com/hoobio/steward-companion/commit/453be87f84c2ec94cac610c2c4dc0ee6719e230d))
* 🐛 send an Edge User-Agent on addon downloads by default ([c7ad988](https://github.com/hoobio/steward-companion/commit/c7ad9885620cd3764af34975e2f874bbbb56f990))
* 🐛 set the CurseForge link default from Windows' app picker ([0c51df1](https://github.com/hoobio/steward-companion/commit/0c51df192d233269468f71357d070190dc7f6c62))
* 🐛 show each channel's changelog in the release channel dialog ([a45fdf3](https://github.com/hoobio/steward-companion/commit/a45fdf315c8e47c698f06f3f354879dd7cdb90f3))
* 🐛 show Up to date in the default text colour ([413a147](https://github.com/hoobio/steward-companion/commit/413a14784e63e4fe1cd9b8c8c30be9c28ea1fe61))
* 🐛 space the Updates and Hidden filter tabs like All ([2075b1d](https://github.com/hoobio/steward-companion/commit/2075b1d1587cc6fa2b5bcdeed608c50e8cd0c2fb))
* 🐛 stop showing a Store update as pending when none is available ([24afc9e](https://github.com/hoobio/steward-companion/commit/24afc9e180230eddd9809606921f7cb026b9634d))
* 🐛 stop the changelog and out-of-date icon buttons flashing white on hover ([27e8338](https://github.com/hoobio/steward-companion/commit/27e833859c775b9e3cee98635c94ae7b6f54b69b))
* 🐛 stop the filter tabs flashing white on click ([676af0c](https://github.com/hoobio/steward-companion/commit/676af0c8a80f2eb36243279f465bae33d01f9059))
* 🐛 stop the Segmented filter tabs flashing white ([20ed763](https://github.com/hoobio/steward-companion/commit/20ed76303d62e024c0e34f206071c826167a5271))

## [0.17.0](https://github.com/hoobio/steward-companion/compare/v0.16.0...v0.17.0) (2026-09-29)


### Features

* ✨ add a Get addons dialog that installs from CurseForge ([c5a6ffd](https://github.com/hoobio/steward-companion/commit/c5a6ffd998ad71db3b7ca5b2e8b2a0a4879db19f))
* ✨ clean up installs whose folder is gone ([bc96eb0](https://github.com/hoobio/steward-companion/commit/bc96eb030182357af90bae143b23b6745da3fc76))
* ✨ identify installed addons by CurseForge project ID and fingerprint ([15eab71](https://github.com/hoobio/steward-companion/commit/15eab71e79af0353d097109aa46a6a0971f7770f))
* ✨ install addons from CurseForge install links ([88ec163](https://github.com/hoobio/steward-companion/commit/88ec16390c52e8cb75ac1a86e5d58513a6f8edfc))
* ✨ install CurseForge manifests with SHA-1 and several folders ([5e9218f](https://github.com/hoobio/steward-companion/commit/5e9218f1fe3ff17c46f63b1388f0ef4414fe3f9a))
* ✨ turn installed CurseForge addons into CurseForge rows that update ([4bef6fe](https://github.com/hoobio/steward-companion/commit/4bef6fe5f4c9362b1e2c3c2477a63c29a0323274))


### Bug Fixes

* 🐛 centre the changelog icon on the version text ([f104895](https://github.com/hoobio/steward-companion/commit/f104895621f5dd3fe81a55fe7b280dabe771926d))
* 🐛 choose the guild from the account menu and ask once when there are several ([f85697b](https://github.com/hoobio/steward-companion/commit/f85697b9e18a312a9b38bd074614d77d2aa0fb59))
* 🐛 give dropdowns translucent tinted acrylic and rounded corners ([2e37460](https://github.com/hoobio/steward-companion/commit/2e37460a046d6c1115ad6f3d33bcfdb0f931c64b))
* 🐛 give every dialog the same themed style ([12828ba](https://github.com/hoobio/steward-companion/commit/12828baf1722b610d7b330cc6a1fac00744f3f69))
* 🐛 give the Sync page's running notice its own line ([eace331](https://github.com/hoobio/steward-companion/commit/eace3312e64abcf42fb2e3bb09089db389fbafd4))
* 🐛 keep CurseForge addons in their own file so an older build cannot drop them ([15a1013](https://github.com/hoobio/steward-companion/commit/15a1013799ef4c26acbfce488721552946391074))
* 🐛 keep refresh reachable and respect the server's guild choice ([45c8643](https://github.com/hoobio/steward-companion/commit/45c8643e47d36cb00f6242f03554920f5f969998))
* 🐛 keep the title bar buttons clickable after their content changes ([a292735](https://github.com/hoobio/steward-companion/commit/a29273527b84c7953f8c22b10ff24717cfd4e9ef))
* 🐛 keep the update prompt for the rest of the run once a route is retired ([935712c](https://github.com/hoobio/steward-companion/commit/935712c730fc24a604b06777bf4bf7bf40b910de))
* 🐛 keep versions and statuses whole in a narrow Addons table ([3c4e507](https://github.com/hoobio/steward-companion/commit/3c4e507ff090a523e9db5ba873db290671f5bf89))
* 🐛 let dropdowns keep their shadow and a translucent tint ([f306639](https://github.com/hoobio/steward-companion/commit/f306639d396ff2b06626642a3f74e05f108027bd))
* 🐛 let the delete guard accept an addon's own flavour TOC ([8182d40](https://github.com/hoobio/steward-companion/commit/8182d4091d3c82c34805159efb60cafb30d8ffc2))
* 🐛 make the Added by you pill readable ([e787610](https://github.com/hoobio/steward-companion/commit/e7876107f3617faae8d79c8956a8fe5d2f7289e7))
* 🐛 move refresh and the folder shortcut out of the Addons title row ([8ecb4d3](https://github.com/hoobio/steward-companion/commit/8ecb4d31471060aa7e07a312218df634ec5203f4))
* 🐛 name matched CurseForge rows after their CurseForge project ([9d344d2](https://github.com/hoobio/steward-companion/commit/9d344d23fe7a4bf5f35d1485c6bc4bbc3f4c06a8))
* 🐛 open the guild submenu on hover ([00b8ad1](https://github.com/hoobio/steward-companion/commit/00b8ad1529fff937b1eacc26225c0ab5bda93afa))
* 🐛 record SHA-1 installs as sha1 and uninstall every folder an addon ships ([e224410](https://github.com/hoobio/steward-companion/commit/e224410fd375d434f5d8b9398dc4e2aa1dd4f496))
* 🐛 refresh the Store catalogue when Check for updates is pressed ([8de4de4](https://github.com/hoobio/steward-companion/commit/8de4de4b8fe2f22f54e73bdc752dc9a7aef13ab7))
* 🐛 show an update prompt when gigagrug retires a route this build calls ([5eb283a](https://github.com/hoobio/steward-companion/commit/5eb283aa50dff432eef685b6b45b041acbd3b254))
* 🐛 show and remove installs whose folder is gone ([1550805](https://github.com/hoobio/steward-companion/commit/155080539d13abcf61dd5bd3116890f20632b89a))
* 🐛 show each guild's own role in the guild list ([8079704](https://github.com/hoobio/steward-companion/commit/8079704fc7bce7e864a9afba610bd116502d8f3b))
* 🐛 show the /reload notice only when there is new data to load ([6cac7e0](https://github.com/hoobio/steward-companion/commit/6cac7e024ca20bac543f0a1551b824841555f52e))
* 🐛 show the client version in the install picker instead of the path ([b25f45d](https://github.com/hoobio/steward-companion/commit/b25f45d27598c002ec29ceafd6acc0c6c7e75512))
* 🐛 show the row action in the Status column ([394df47](https://github.com/hoobio/steward-companion/commit/394df478d193ecdd44a487c6d6fe988f9762921c))
* 🐛 show the running dot on the install row, not twice ([0393d2c](https://github.com/hoobio/steward-companion/commit/0393d2ca5daa8742404090f2d299c7982c523323))
* 🐛 show the selected install's guides as one card ([4d4c6f4](https://github.com/hoobio/steward-companion/commit/4d4c6f46c7b89268c5d7f36035d340b1749ad40e))
* 🐛 show the selected install's sync datasets as one card ([f467b0f](https://github.com/hoobio/steward-companion/commit/f467b0f64470c839a0f065c839442831cec61624))
* 🐛 stop the Get addons search and source picker overlapping ([c660fd6](https://github.com/hoobio/steward-companion/commit/c660fd6c263cb037b86f41b68077b06e86c6198a))
* 🐛 stop the title bar region update crashing on startup ([cb176bb](https://github.com/hoobio/steward-companion/commit/cb176bbf81d7f3a60b337a7c0eac15868638a600))
* 🐛 use a release-notes icon for the changelog button ([64653c8](https://github.com/hoobio/steward-companion/commit/64653c8ba7e2bdcb5111395e77bd72ccb9e16804))

## [0.16.0](https://github.com/hoobio/steward-companion/compare/v0.15.0...v0.16.0) (2026-09-28)


### Features

* ✨ show Store update download and install progress ([b5c25ed](https://github.com/hoobio/steward-companion/commit/b5c25ed409684ae7738c39e7d14051a282250597))


### Bug Fixes

* 🐛 keep one instance of each page instead of rebuilding it per visit ([3a14412](https://github.com/hoobio/steward-companion/commit/3a14412a09b05b22e1c12f2808a72d4d5891606d))
* 🐛 stop the Addons table crashing when a filter removes rows ([50e90f0](https://github.com/hoobio/steward-companion/commit/50e90f0a74219281efa99f918312177d7c3d7252))

## [0.15.0](https://github.com/hoobio/steward-companion/compare/v0.14.0...v0.15.0) (2026-09-28)


### Features

* ✨ add a sortable Status column, last-updated Version sort and changelog ([bf2fa99](https://github.com/hoobio/steward-companion/commit/bf2fa99b25fb02a8df3eecc078354e1e96f1dfb3))
* ✨ add Write again to the Guides page ([4541745](https://github.com/hoobio/steward-companion/commit/4541745d28c133e3c97b6eda8e1506457ab381b5))
* ✨ carry recipe order, grey and colour bounds through the catalogue sync ([a9b4511](https://github.com/hoobio/steward-companion/commit/a9b4511e4a28d2286f8fec5b3d41ace008b3c8a8))
* ✨ decode addon TGA and BLP icons ([5fd577b](https://github.com/hoobio/steward-companion/commit/5fd577b22bb88aa0742d47cda236702b3b597a62))
* ✨ edit installs from Settings ([8378a24](https://github.com/hoobio/steward-companion/commit/8378a2449f70bd91c9805095159a10f522b2debc))
* ✨ install Store app updates from inside Steward ([80fd9a4](https://github.com/hoobio/steward-companion/commit/80fd9a48fdff477702d4a4cb5972cc406a28127f))
* ✨ let Status fill the table and tint the header row ([246ae40](https://github.com/hoobio/steward-companion/commit/246ae403227f5c6489005691f9f048cd221cab59))
* ✨ list only your own characters on the officer push row ([887def5](https://github.com/hoobio/steward-companion/commit/887def5b2f84f887817163e17a198a564aa76bfa))
* ✨ manage BugSack and BugGrabber under the addons flag ([13ae253](https://github.com/hoobio/steward-companion/commit/13ae2539a631287a2ef85a5369b770a38719f6c1))
* ✨ pick a stable initials colour per addon folder ([7191156](https://github.com/hoobio/steward-companion/commit/71911565ed79866848450097cde49254a1d3c38f))
* ✨ pick the install from the title bar for every page ([9b484d8](https://github.com/hoobio/steward-companion/commit/9b484d8649d4076c78586e9f85ac7d1bd4c4c922))
* ✨ read changelog notes from addon manifests ([2a9af26](https://github.com/hoobio/steward-companion/commit/2a9af26301874ca1223d3c16f5c771bfd22bacaf))
* ✨ read local addons, interface numbers and install overrides ([981336c](https://github.com/hoobio/steward-companion/commit/981336c28e12d460a1cba2eb261f9a6f0a79ffd7))
* ✨ replace a running Steward from another build and focus the same one ([3217a04](https://github.com/hoobio/steward-companion/commit/3217a04a850aee5258e3bf30fa89cc3f6d8349f9))
* ✨ resize Addons table columns ([133ce9f](https://github.com/hoobio/steward-companion/commit/133ce9f912c82b335f246734548ce782e1241161))
* ✨ show live updates as a ring around the avatar ([8c04c10](https://github.com/hoobio/steward-companion/commit/8c04c109893418fd67488e1eeb682131f7780772))
* ✨ show officer sync as two pulls and a push ([effd123](https://github.com/hoobio/steward-companion/commit/effd123596a605a87ad66e977225e3409f133d90))
* ✨ show the game version icon for an install ([6b84290](https://github.com/hoobio/steward-companion/commit/6b84290dcc2812fc8d8fcd77cfba6e3ce7346407))
* ✨ show the live-updates connection as a dot with a tooltip ([4aef4bb](https://github.com/hoobio/steward-companion/commit/4aef4bb4f5d9453146308d3a1593af60c9419d52))
* ✨ tell gigagrug the selected guild on a user-driven switch ([809e114](https://github.com/hoobio/steward-companion/commit/809e1142c55a3c7566eea795a2e21fd1dcf4f48e))
* ✨ turn the Addons page into a per-install addon manager ([add99f9](https://github.com/hoobio/steward-companion/commit/add99f9318c57cdd111d62f3655b003e8cdf77fa))


### Bug Fixes

* 🐛 apply Local rescans on the UI thread ([630d2b7](https://github.com/hoobio/steward-companion/commit/630d2b7fb4c6bd95d63aeb9b95b9d81ce27f2b0f))
* 🐛 centre a title-only banner and give local banners the info icon ([fd007f5](https://github.com/hoobio/steward-companion/commit/fd007f504c3ab7fa242f6847f42b49b16deb539a))
* 🐛 find your own characters by their Discord link ([6cb2804](https://github.com/hoobio/steward-companion/commit/6cb280415ee4429e1a5bf6fcd73ac32f3f937f68))
* 🐛 harden addon icon decoding ([846e6e1](https://github.com/hoobio/steward-companion/commit/846e6e19987c33d36c521c9c1f5ff1c42cb7dcc6))
* 🐛 keep a locked addon folder from breaking the Local scan ([7ec4618](https://github.com/hoobio/steward-companion/commit/7ec4618dd068023cb9c6aa163d84a0e833bbb86b))
* 🐛 keep Store self-update to one install at a time ([5a1fb76](https://github.com/hoobio/steward-companion/commit/5a1fb76b41220ee2b41de9113d675d5277ecf646))
* 🐛 keep the gap between the avatar ring and the name ([b8de0f6](https://github.com/hoobio/steward-companion/commit/b8de0f6c911153e3cb70cb43aad01ac41bf9d25b))
* 🐛 label a pre-release flight with the release it precedes ([f72f644](https://github.com/hoobio/steward-companion/commit/f72f6441b534308177a8d73bf432ac54d1ed0a53))
* 🐛 make Addons page row actions safe while busy and off the UI thread ([e858e83](https://github.com/hoobio/steward-companion/commit/e858e83a97447c491cd4ef9e31ad58cccc89236f))
* 🐛 match the toolbar-to-table gap to the title-to-toolbar gap ([d3fdb4f](https://github.com/hoobio/steward-companion/commit/d3fdb4fe71758306caa816a74cb4e4dc3166c233))
* 🐛 name each build's diagnostic log separately ([86f72bc](https://github.com/hoobio/steward-companion/commit/86f72bc07a7adc3eee1ffee9b5245b87f452a0f6))
* 🐛 open a title bar dropdown in one click while another is open ([0d82122](https://github.com/hoobio/steward-companion/commit/0d821226e4dfeb95f9f372db800993d2a533130f))
* 🐛 open flyouts on the first click into an inactive window ([cb179f8](https://github.com/hoobio/steward-companion/commit/cb179f8de0726136cd2846ec1dcdd3f96a16b26e))
* 🐛 place Write again below the install cards ([a3ac7d0](https://github.com/hoobio/steward-companion/commit/a3ac7d0e9d3291928f5b2ae308fa8f92a69ad96a))
* 🐛 place Write again under the guides list ([79be9e1](https://github.com/hoobio/steward-companion/commit/79be9e18405bf35730bf6cee6791de77d5f1f856))
* 🐛 push only professions to a server where the officer holds no seat ([50091b2](https://github.com/hoobio/steward-companion/commit/50091b252e248d5f1b89436d98bd0445ffb21815))
* 🐛 rewrite StewardGuides only when a guide or its script changes ([37da95e](https://github.com/hoobio/steward-companion/commit/37da95e5ea11dabf55e65d78d20f192c1e1da1ba))
* 🐛 run one Steward at a time across every build ([0d79c95](https://github.com/hoobio/steward-companion/commit/0d79c95a0968562ab311049fae7764b4f18631af))
* 🐛 send the pre-release version in the User-Agent ([ea11b18](https://github.com/hoobio/steward-companion/commit/ea11b18556faa1bc0ed498f225af1922f6b9845c))
* 🐛 show the last known update state on the About card ([48432af](https://github.com/hoobio/steward-companion/commit/48432afe55b4204b924099f79cc462afc91f4b10))
* 🐛 smooth the install picker and guild switcher open animation ([674122c](https://github.com/hoobio/steward-companion/commit/674122c0bd5a8f346c1537e76a9c33b3db814004))
* 🐛 spread RestedXP guide checks with random jitter ([9595e53](https://github.com/hoobio/steward-companion/commit/9595e537d4da851489561110e333a0b3c37c65b7))
* 🐛 tint flyout acrylic to the app palette ([fa14690](https://github.com/hoobio/steward-companion/commit/fa14690eee769dabb2c80029757af6c6255c4d0a))

## [0.14.0](https://github.com/hoobio/steward-companion/compare/v0.13.1...v0.14.0) (2026-09-27)


### Features

* ✨ move professions known recipes to schema-2 id arrays ([3052e9b](https://github.com/hoobio/steward-companion/commit/3052e9b817124d9f94aac209af3e8a20510c98ca))


### Bug Fixes

* 🐛 deserialise the officer recipe catalogue with gigagrug's snake_case keys ([2560551](https://github.com/hoobio/steward-companion/commit/256055177649812aebd736a1afb8cdd0ca5a5873))

## [0.13.1](https://github.com/hoobio/steward-companion/compare/v0.13.0...v0.13.1) (2026-09-27)


### Bug Fixes

* 🐛 restore the sync tick's status text on the officer Roster row ([d43c8e7](https://github.com/hoobio/steward-companion/commit/d43c8e71d3dfa63321c4386f1e9170a7872cdbd6))

## [0.13.0](https://github.com/hoobio/steward-companion/compare/v0.12.0...v0.13.0) (2026-09-27)


### Features

* ✨ add a Check for updates link to the sign-in gate footer ([38062cc](https://github.com/hoobio/steward-companion/commit/38062ccec9b380d5dd98dafcdda0fa4ce2e6c093))
* ✨ add a diagnostic file log for sign-in, sync and event-stream failures ([f861c83](https://github.com/hoobio/steward-companion/commit/f861c830990bd18c103f58cdd67a91bf42502cc7))
* ✨ add the guild roster and guild professions icons ([2458600](https://github.com/hoobio/steward-companion/commit/2458600ebd273aa0000a44c5a24e731de8366e12))
* ✨ add the hoobiscripts flag as its own grantable addon feature ([d7c8300](https://github.com/hoobio/steward-companion/commit/d7c8300b89c977c70231ca5c99c1e08f91c1b41c))
* ✨ cache addon icons on disk so rows paint at once on startup ([15a2b20](https://github.com/hoobio/steward-companion/commit/15a2b2029c1b8c08eb9f883b9a5a20f2d4e3d608))
* ✨ carry a me identity and a professions integrity fingerprint through StewardSync.lua ([140bec0](https://github.com/hoobio/steward-companion/commit/140bec03db7f0114e46bb4f2c74717cf91f34768))
* ✨ give a seatless sync holder a professions-only push ([6351480](https://github.com/hoobio/steward-companion/commit/63514804d2abe1cf8257aaf10aeab7a5d9d925bf))
* ✨ let a professions-only push add new guild catalogue recipes ([5d9d630](https://github.com/hoobio/steward-companion/commit/5d9d630d7b1d02a4ecf1c9e38b717ca69f18a548))
* ✨ list the characters a professions-only push covers on the Sync page ([9ff40a6](https://github.com/hoobio/steward-companion/commit/9ff40a65950069ca8bbe1bd7db23a5bf8737dbb7))
* ✨ move onto gigagrug's member-scoped API and sync the guild directory ([c86834b](https://github.com/hoobio/steward-companion/commit/c86834be6cbe5b06acebfadbc841cdc7f96f5a74))
* ✨ move to per-flag guild routes and gate steward/sync/roster/professions per guild ([a213246](https://github.com/hoobio/steward-companion/commit/a2132464c5f864969bf7f5390e8aee0c6c0e9c66))
* ✨ pull guild data the moment gigagrug reports a change and push character exports as soon as the game writes them ([10b1ec9](https://github.com/hoobio/steward-companion/commit/10b1ec9de3ae4ee49e9abf140a5876b692c70109))
* ✨ push only changed professions and show per-character sync state on the raider Sync page ([6725d4a](https://github.com/hoobio/steward-companion/commit/6725d4ae1c2b267c11d140341baefe9fe35caa03))
* ✨ refetch banners live on the access event stream's bannersChanged frame ([a6f7d7c](https://github.com/hoobio/steward-companion/commit/a6f7d7ce5ffac737c9aac07e30c673d03b63ec9c))
* ✨ send a Steward User-Agent on every gigagrug request ([28a83f1](https://github.com/hoobio/steward-companion/commit/28a83f1ef15507473c7e1f9d11f06d2808d3ecdb))
* ✨ show a green tick on the Sync page roster row when it is in sync with the guild ([10b1ec9](https://github.com/hoobio/steward-companion/commit/10b1ec9de3ae4ee49e9abf140a5876b692c70109))
* ✨ show a live-updates indicator in the title bar ([adb2596](https://github.com/hoobio/steward-companion/commit/adb2596ee504aa823924ef480adc9ee8c6fabb28))
* ✨ show guild roster, guild professions and your characters rows on the raider Sync page ([00ee5a7](https://github.com/hoobio/steward-companion/commit/00ee5a72fc23aa8cfa0657e826212e9fd43b680b))
* ✨ show server-driven banners from gigagrug on every page ([30b76fb](https://github.com/hoobio/steward-companion/commit/30b76fb4aebae2e7bbef03d8b7cd57d37cf966f7))
* ✨ stream access changes to every signed-in user, not just officers ([85a947c](https://github.com/hoobio/steward-companion/commit/85a947ce8ae4f8b001ef7f6d448bf0fc3e2b7ac5))
* ✨ write pinned character links into StewardSync.lua ([6dab464](https://github.com/hoobio/steward-companion/commit/6dab464e4040a5e6b2a31fff05585a01b16278f2))


### Bug Fixes

* 🐛 add a link and copy fallback to the Discord sign-in wait screen ([a6cf296](https://github.com/hoobio/steward-companion/commit/a6cf2969771f6bd2fba73d4f611a7912f2053ef9))
* 🐛 align raider Sync row text to the card's right edge ([0d4715b](https://github.com/hoobio/steward-companion/commit/0d4715ba8a4d28543ec532aba638ba2f5c43abdd))
* 🐛 do not record a replayed professions batch as every character synced ([a0399dd](https://github.com/hoobio/steward-companion/commit/a0399ddc4aa0c989221bfa66853d937fe2eacd28))
* 🐛 drop the duplicate timestamp lines from officer Sync dataset rows ([c8731a7](https://github.com/hoobio/steward-companion/commit/c8731a74294743af37c6bb82f81c9b8873e00a9c))
* 🐛 forward a reagent without a name so the catalogue fingerprint matches ([6b55768](https://github.com/hoobio/steward-companion/commit/6b557683152f1a2d3b24fd6f09295fce7548f9f5))
* 🐛 give a throttled character-sync push its own retry message ([1f87313](https://github.com/hoobio/steward-companion/commit/1f87313e4f56bf6ee271721c49c8e95338febd72))
* 🐛 hide the WoW-running banner on the Sync page once data is exported after the current session ([10b1ec9](https://github.com/hoobio/steward-companion/commit/10b1ec9de3ae4ee49e9abf140a5876b692c70109))
* 🐛 keep a completed Discord sign-in and show sign-in errors on the gate ([9000b1b](https://github.com/hoobio/steward-companion/commit/9000b1b5334a07ff8c39a1bd18166125ef016561))
* 🐛 keep rejected characters reading as not accepted on the raider Sync page ([6214348](https://github.com/hoobio/steward-companion/commit/6214348076eefc7b4028b9becc118f4de8c4c5f3))
* 🐛 make Write again pull and rewrite the guild data file for every user ([5f8c95a](https://github.com/hoobio/steward-companion/commit/5f8c95a2d8c27d4e8df0afe49087806389500811))
* 🐛 open the Microsoft Store updates page from Check for a new version ([10b1ec9](https://github.com/hoobio/steward-companion/commit/10b1ec9de3ae4ee49e9abf140a5876b692c70109))
* 🐛 rewrite StewardSync.lua when the file on disk is not the one last written ([4fac5c4](https://github.com/hoobio/steward-companion/commit/4fac5c43d129a1b8e024fa6085f64c90518a7c27))
* 🐛 show per-character sync outcomes on the raider Sync page ([8592439](https://github.com/hoobio/steward-companion/commit/8592439f77fb03ff5cbef8180d40787079283685))
* 🐛 show the Addons page banner only when updates are available ([10b1ec9](https://github.com/hoobio/steward-companion/commit/10b1ec9de3ae4ee49e9abf140a5876b692c70109))
* 🐛 use the Forever professions portrait for the Sync professions tile ([e2dd556](https://github.com/hoobio/steward-companion/commit/e2dd5561f19cb5e2fd3e55395f6f3791bedb000d))
* 🐛 write character links as a top-level StewardSync.lua key ([f7a1ccd](https://github.com/hoobio/steward-companion/commit/f7a1ccd7e92035c5add508210b1de45d14a9c869))

## [0.12.0](https://github.com/hoobio/steward-companion/compare/v0.11.0...v0.12.0) (2026-09-26)


### Features

* ✨ answer Hoobi addon version pings from the generated StewardGuides addon ([773a8f9](https://github.com/hoobio/steward-companion/commit/773a8f91ca1627f9b3a7ca43bf2a5e36365404c5))
* ✨ drop the develop addon channel, migrate stored selections to pre-release ([0d1f738](https://github.com/hoobio/steward-companion/commit/0d1f738ca2d62e1d44e23936e9b71dc2191172bb))
* ✨ label Store pre-release builds as Steward (Pre-release) ([079b4f8](https://github.com/hoobio/steward-companion/commit/079b4f845d212836fe157f2c638ab87799a04694))
* ✨ map addon-observed professions into the character sync push ([421999a](https://github.com/hoobio/steward-companion/commit/421999a1651facc9f944b1b71738dcba5e221e8c))
* ✨ push characters on startup, Refresh and Sync now, with a per-install Send now ([1133e5f](https://github.com/hoobio/steward-companion/commit/1133e5fdb85a6a56ae81c4b6921a6da9c8dfe0f6))
* ✨ push observed characters to gigagrug's character sync endpoint ([4a9362a](https://github.com/hoobio/steward-companion/commit/4a9362a0d3a227fccffa8642670f9974a02bfa10))
* ✨ show the character push in each install's Roster row, and force it from Sync now ([f192f53](https://github.com/hoobio/steward-companion/commit/f192f53d464a33e24552fa49e817158e6a92fec8))
* ✨ sync each roster member's linked main character ([69987c1](https://github.com/hoobio/steward-companion/commit/69987c13c3eee35028ffd034978747524e33248b))
* ✨ sync the addon's guild rank list to gigagrug ([0887998](https://github.com/hoobio/steward-companion/commit/0887998735a028ca9ade3f7b637519955c3b6036))
* ✨ sync the addon's recipe catalogue alongside characters ([58529be](https://github.com/hoobio/steward-companion/commit/58529bec6453f76504b635259ce986be47fbd82b))


### Bug Fixes

* 🐛 fingerprint canonical character data without observedAt and scannedAt ([f39dd1a](https://github.com/hoobio/steward-companion/commit/f39dd1ac3436067bbfd24d9637e2a030bd638c22))
* 🐛 harden character sync against overflowing timestamps and gate Sync now on the sync feature ([52f8724](https://github.com/hoobio/steward-companion/commit/52f8724daf1fe9b0e023645b02946500a253879e))
* 🐛 harden the character sync push against retries, 401s and stale data ([db47cb6](https://github.com/hoobio/steward-companion/commit/db47cb6efe7a7dea366cfda9292fe161ca0f4708))
* 🐛 keep character sync records out of the shared state.json so an older build cannot drop them ([80cb3b5](https://github.com/hoobio/steward-companion/commit/80cb3b5729c1db6ca2149aa3f3a47a99aa835640))
* 🐛 keep the fallback recipe catalogue per user and guild, and stop rebuilding unchanged character rows ([5178622](https://github.com/hoobio/steward-companion/commit/51786228f61ccf156cbad627f92737601fd8fd8e))
* 🐛 key the Sync page on real character exports, not mock roster/loot/attendance ([cf79f53](https://github.com/hoobio/steward-companion/commit/cf79f53b70a82d9229f426ba480cad8b6238c74e))
* 🐛 open the Store's updates page when an update is available ([15a2d97](https://github.com/hoobio/steward-companion/commit/15a2d97c5c091f11fb0def9bb3c54b4f3c8eb981))
* 🐛 read the guild rank list the client saves as positional entries ([9a46142](https://github.com/hoobio/steward-companion/commit/9a461427aa2185ae60c35212680e5b64105743fd))
* 🐛 restore the Sync page's dataset icons ([718afd5](https://github.com/hoobio/steward-companion/commit/718afd5ac2e5fbd18d96919f8490aa479992a384))
* 🐛 shorten pre-release versions to &lt;version&gt;-&lt;sha&gt; so they fit the addon row ([10b440b](https://github.com/hoobio/steward-companion/commit/10b440b88fb1816130b46e203eb423ef811c077a))
* 🐛 strip mock data from the Sync page and cut duplicate send buttons ([4477851](https://github.com/hoobio/steward-companion/commit/44778515baacc29d8d1ed629d5bff73474197ce4))


### Performance Improvements

* ⚡ gzip-compress the character sync request body ([75daa98](https://github.com/hoobio/steward-companion/commit/75daa98448fb0bd4cd34ab8b178af9dae1a62673))

## [0.11.0](https://github.com/hoobio/steward-companion/compare/v0.10.0...v0.11.0) (2026-09-26)


### Features

* ✨ add an Auto-update addons setting ([17656aa](https://github.com/hoobio/steward-companion/commit/17656aa1e4958bf4589fb0f247e4a10c902a017a))
* ✨ check the Store when packaged and offer the MSI-to-Store switch ([bf72bd8](https://github.com/hoobio/steward-companion/commit/bf72bd8ce243b7dd4b4ec439e15d431f27412499))
* ✨ gate addons, guides and sync on gigagrug's per-user features ([db52c5e](https://github.com/hoobio/steward-companion/commit/db52c5e8258612ab701e72ec460e1842b094a2a8))
* 💄 style the sign-in callback page with the house design system ([17b832d](https://github.com/hoobio/steward-companion/commit/17b832d88ef8cc55be62590d787f1edfe2682968))


### Bug Fixes

* 🐛 check RestedXP releases through Steward's own service so GitHub's rate limit no longer blocks updates ([1e565ad](https://github.com/hoobio/steward-companion/commit/1e565adf49a182128dc7d98e4c05b7380f5e2606))
* 🐛 run a single instance of Steward at a time ([e5da730](https://github.com/hoobio/steward-companion/commit/e5da730de8ef41adc065a602fc9499bba5ee2cd3))
* 🐛 hide the RestedXP sign-in until the guides feature is confirmed ([0c9c96a](https://github.com/hoobio/steward-companion/commit/0c9c96a92185e2d48644f9c02f048665bdc1803b))
* 🐛 let any addon holder pick its release channel ([4a5a153](https://github.com/hoobio/steward-companion/commit/4a5a153ffbfbe7a7b0dfea1cf173f0b06d38abcd))
* 🐛 load the tray icon through ms-appx in the Store build ([ecbd14a](https://github.com/hoobio/steward-companion/commit/ecbd14ac7cb356fc508ac655db02363f38391635))
* 🐛 reconcile addon rows and gates on feature change ([ad4c311](https://github.com/hoobio/steward-companion/commit/ad4c31191ae56a2baf490eff416a21c7146331fb))
* 🐛 spin and disable the refresh buttons while a refresh runs ([1fff294](https://github.com/hoobio/steward-companion/commit/1fff294fb6212fcf4bf388c57457b34c6dfc39d9))
* 🐛 update the sync cards in place so a refresh stops replaying their open animation ([3def7df](https://github.com/hoobio/steward-companion/commit/3def7dfa48e4ca9cef341993d579c4d3fb1bd75e))
* 💄 align settings expander rows with their header icon ([707dd7f](https://github.com/hoobio/steward-companion/commit/707dd7fe7c3c51700c9c92b84a61aad2abde76fe))
* 💄 hide Sync behind the steward feature and contrast the role pill ([d694239](https://github.com/hoobio/steward-companion/commit/d6942393543008622a9aa829fde8dacb0379f627))
* 💄 keep addon row buttons visible at narrow window widths ([6cc2842](https://github.com/hoobio/steward-companion/commit/6cc28423009d31253ed3e4ec454a416734607efb))
* 💄 set the expander row padding on the cards themselves ([7d9f242](https://github.com/hoobio/steward-companion/commit/7d9f2426fbba23381943167c96f2502785abfa18))
* 💄 tighten the settings expander row's right edge and widen the install row gap ([66c1f4e](https://github.com/hoobio/steward-companion/commit/66c1f4ef98f7578353cc94dda8e67c06a336918e))
* 💄 title the guides page RestedXP Guides ([2359562](https://github.com/hoobio/steward-companion/commit/23595621bc9785f195f5884c77a5b443183ee480))

## [0.10.0](https://github.com/hoobio/steward-companion/compare/v0.9.0...v0.10.0) (2026-09-24)


### Features

* ✨ carry each origin's colour through to the addon ([2fa43c2](https://github.com/hoobio/steward-companion/commit/2fa43c2a142582986fde9b7c0e085d0097bc3268))


### Bug Fixes

* 🐛 even out the Addons page spacing and say when updates were last checked ([4f6794b](https://github.com/hoobio/steward-companion/commit/4f6794b5eea23c8cf31b8d215328738dbcd2f8b9))
* 🐛 line the page title up with its navigation item ([1e6d6f9](https://github.com/hoobio/steward-companion/commit/1e6d6f9110cf14cf8e5cfeda02db6d6d922ebca7))
* 🐛 restore and raise the window on a tray icon click, including after a tray launch ([f408cd0](https://github.com/hoobio/steward-companion/commit/f408cd0dcba0e68fd1a6dbfc3649db60103c5fed))
* 🐛 retry the admin check when Retry is clicked ([8501181](https://github.com/hoobio/steward-companion/commit/85011813d75a57d821643d2549b9057371ce3897))
* 🐛 rewrite the roster file after an addon update and stop Write again writing sample data ([8aebd22](https://github.com/hoobio/steward-companion/commit/8aebd228be2e5d1bb3d5ca10932219342c8ee1f1))
* 🐛 stop the dropdown hover flash and bring controls in line with hoobi-design ([95f54ff](https://github.com/hoobio/steward-companion/commit/95f54ff93938ae694b18ba1e48ed05e87768b5e9))

## [0.9.0](https://github.com/hoobio/steward-companion/compare/v0.8.3...v0.9.0) (2026-09-21)


### Features

* ✨ rename the addon update channel from development to develop ([ef3453f](https://github.com/hoobio/steward-companion/commit/ef3453ff4903fe6de93da116450f7db7b888d051))
* ✨ split minimise to tray from close to tray, and let the installer end a tray-parked instance ([24f1a24](https://github.com/hoobio/steward-companion/commit/24f1a2465b3b5077c7c35dec89aeb1c2f689c9b0))
* ✨ stop a user with no officer role at the sign-in gate ([c1adc2a](https://github.com/hoobio/steward-companion/commit/c1adc2a3eac0ce7eef2c2b952a90e050de7e4e99))
* ✨ take self-update from the manifest host and poll it every minute ([1987db0](https://github.com/hoobio/steward-companion/commit/1987db0c92b49a5d61a725461713a4102b40d4f8))
* 🎸 carry the guild's ordered status catalogue into StewardSync.lua ([18f04c1](https://github.com/hoobio/steward-companion/commit/18f04c19a9baa1f677c030da96a02895f4d0012b))
* 🎸 choose the guild to sync and carry the Discord avatar into the game ([d733cd5](https://github.com/hoobio/steward-companion/commit/d733cd524f66408749c4b0f1307eb6b4e374a074))
* 🎸 pull the gigagrug guild roster and Discord member list into StewardSync.lua ([b92958f](https://github.com/hoobio/steward-companion/commit/b92958f11d9f6936c2ada59eb9448db4c7d35880))
* 🎸 pull the gigagrug roster on every refresh pass and write StewardSync.lua ([9aa4f6b](https://github.com/hoobio/steward-companion/commit/9aa4f6bdb2dba0d810c4cf730e5fa94de64f9582))


### Bug Fixes

* 🐛 cut the trailing explanations out of the app's banners and empty states ([cb55efc](https://github.com/hoobio/steward-companion/commit/cb55efc23856ece3b891b25ff2f6050a53197cc4))
* 🐛 detect GitHub rate limits and back off until reset ([f9bc2c5](https://github.com/hoobio/steward-companion/commit/f9bc2c5e288cd8f0ab4608ac83b1352a659626ec))
* 🐛 keep the addon row name column from collapsing under a long action button ([df4dfbe](https://github.com/hoobio/steward-companion/commit/df4dfbe77cbe90457dee2140811a5df0bb9ce9ce))
* 🐛 show the guild's Discord icon in game, not the signed-in user's avatar ([3ddafba](https://github.com/hoobio/steward-companion/commit/3ddafbaa254f5d085a9094e74d87836b95623a43))

## [0.8.3](https://github.com/hoobio/steward-companion/compare/v0.8.2...v0.8.3) (2026-09-20)


### Bug Fixes

* 🐛 pin the shipped .NET runtime at 10.0.12 and write every file on install regardless of version ([9c50acf](https://github.com/hoobio/steward-companion/commit/9c50acff36eea907da88c97816a1ead3ee2c23ae))

## [0.8.2](https://github.com/hoobio/steward-companion/compare/v0.8.1...v0.8.2) (2026-09-20)


### Bug Fixes

* 🐛 confirm a guide import as soon as the game writes the StewardGuides saved variable ([0140851](https://github.com/hoobio/steward-companion/commit/0140851dc18463a1df47e958de0818ba52804b19))

## [0.8.1](https://github.com/hoobio/steward-companion/compare/v0.8.0...v0.8.1) (2026-09-20)


### Bug Fixes

* 🐛 import every guide string on every login and leave an unchanged addon file alone ([53cd7e2](https://github.com/hoobio/steward-companion/commit/53cd7e2c901d97e40d8353e0f745269ce90d099b))
* 🐛 let a manual Refresh see a release published inside the 15-minute GitHub cache ([a39c62a](https://github.com/hoobio/steward-companion/commit/a39c62af3f2229ed0a49b0ebcf7f08d664cd7a4b))
* 🐛 let Check for a new version see a release published inside the GitHub cache window ([77ab17e](https://github.com/hoobio/steward-companion/commit/77ab17eede273224bdfc206b768d088f14ff6c23))
* 🐛 offer the latest release to any pre-release build on the release channel ([94da252](https://github.com/hoobio/steward-companion/commit/94da252d79db69166d6163ac2be452490a0a8411))
* 🐛 pick the newest GitHub release by published date, not list position ([2ae8c65](https://github.com/hoobio/steward-companion/commit/2ae8c65fb54794554e1befce181be2a611c849bd))
* 🐛 read only the current import's status by clearing the importer history first ([466c7c3](https://github.com/hoobio/steward-companion/commit/466c7c390ced27dc6916c34a73fdc6b09e7ebc60))
* 🐛 report why a guide did not import, in chat and on the Guides row, and check the BattleTag first ([1962a64](https://github.com/hoobio/steward-companion/commit/1962a64f084ace879c336e405141b3f6ba1dff0b))
* 🐛 rewrite the StewardGuides addon whenever its rendered body differs from the file, not only when a guide changed ([94344f1](https://github.com/hoobio/steward-companion/commit/94344f11dcb75aa3e344618a475d1bc30a81c6be))
* 🐛 show the BattleTag after a mid-session sign-in and refuse a guide bound to no tag ([6e2686b](https://github.com/hoobio/steward-companion/commit/6e2686bc4699e6c593a8d477ecda62f2516d5886))
* 💬 say what to check when Battle.net is not connected, in chat and on the Guides row ([d9615f7](https://github.com/hoobio/steward-companion/commit/d9615f7102a6e1368af057109c23a133b558a2fe))
* 🔐 keep the RestedXP session across restarts with an offline Keycloak token ([81a13bc](https://github.com/hoobio/steward-companion/commit/81a13bc39e900af2394d1158e87655e20f03dca9))
* 🛡️ answer off from RXPGuides' bag predicates while its settings profile is missing ([c3514e4](https://github.com/hoobio/steward-companion/commit/c3514e4b8e96ae4798bfb9fd2d4d5faaad1b60da))

## [0.8.0](https://github.com/hoobio/steward-companion/compare/v0.7.3...v0.8.0) (2026-09-20)


### Features

* ✨ add the Guides page and the RestedXP sign-in dialog ([7da86a1](https://github.com/hoobio/steward-companion/commit/7da86a1cc8b8642daeec02457c8fb1adbf9e2331))
* ✨ clear the /reload hint once a SavedVariables write shows the client reloaded after the update ([6acb00a](https://github.com/hoobio/steward-companion/commit/6acb00a432edb47daaa8fbdd168cc519268dc3e6))
* ✨ confirm guide imports from the StewardGuides saved variable ([e58ca45](https://github.com/hoobio/steward-companion/commit/e58ca45fca9d39fa78eeab24adbe04ef1a9a2d15))
* ✨ explain a guide row gated by client with a tooltip and link the release checklist ([3b0bea7](https://github.com/hoobio/steward-companion/commit/3b0bea74b0735e32a945db07e357c30c730ab225))
* ✨ keep purchased RestedXP guides current in game ([03e9810](https://github.com/hoobio/steward-companion/commit/03e981048fb175d1ae9296583b8760deec0bbab4))
* ✨ offer start with Windows from the installer, on by default ([02f9310](https://github.com/hoobio/steward-companion/commit/02f93104a1cff21b7cb8f3f2f6cb5633e80d7cf4))
* ✨ pick the app's own update channel and hide a single-channel addon picker ([37d07fc](https://github.com/hoobio/steward-companion/commit/37d07fc1e6522a94b2474b2c95f161a4329efee7))
* ✨ ship purchased guides through a generated StewardGuides addon and keep several per install ([9ddb1a3](https://github.com/hoobio/steward-companion/commit/9ddb1a3c698d6f1fb5f92a03927654c1a4dfce22))


### Bug Fixes

* 🐛 harden the RestedXP pass against overlaps, bad bodies and the unreachable-API retry ([c0ae56f](https://github.com/hoobio/steward-companion/commit/c0ae56fd5b994f71eff075fe852de7cc4cbe7eaa))
* 🐛 renew the RestedXP session near the refresh token's end and refresh on demand before a download ([958035a](https://github.com/hoobio/steward-companion/commit/958035ad034ae4717def1c92f0546dfe59fb77cd))
* 💬 rewrite user-facing copy without agency verbs and filler ([0f8e0f9](https://github.com/hoobio/steward-companion/commit/0f8e0f98aaa040f639ec655189f5a4de8848bd86))


### Performance Improvements

* ⚡ poll the addon manifests every 5 minutes and hold GitHub calls to one per repo per 15 ([cd4a39a](https://github.com/hoobio/steward-companion/commit/cd4a39aac3f2cf6f05dc24c97f5e43243c840bcb))

## [0.7.3](https://github.com/hoobio/steward-companion/compare/v0.7.2...v0.7.3) (2026-09-20)


### Bug Fixes

* 🐛 show when an addon was last updated in the up-to-date tooltip ([73a1bbd](https://github.com/hoobio/steward-companion/commit/73a1bbd6eda437b244906d1df27b942f29131511))

## [0.7.2](https://github.com/hoobio/steward-companion/compare/v0.7.1...v0.7.2) (2026-09-20)


### Bug Fixes

* 🐛 fetch one cached GitHub listing per repo and stop re-polling GitHub while the guild API is unreachable ([d128c56](https://github.com/hoobio/steward-companion/commit/d128c56f6f28697518c922750d345ac5a7c72d4a))

## [0.7.1](https://github.com/hoobio/steward-companion/compare/v0.7.0...v0.7.1) (2026-09-20)


### Bug Fixes

* 🐛 put the update banner's button at the right and link the release notes ([80c636b](https://github.com/hoobio/steward-companion/commit/80c636b58900f74513b5aa8b9586ae03f0318217))

## [0.7.0](https://github.com/hoobio/steward-companion/compare/v0.6.0...v0.7.0) (2026-09-20)


### Features

* ✨ brand the MSI with Steward dialogs and skip the licence page ([7c5de0f](https://github.com/hoobio/steward-companion/commit/7c5de0fe403a1a508d32e518619bf6dfd6c33835))

## [0.6.0](https://github.com/hoobio/steward-companion/compare/v0.5.0...v0.6.0) (2026-09-20)


### Features

* ✨ show a friendly addon name with the installed version beneath it ([ae870ea](https://github.com/hoobio/steward-companion/commit/ae870ea21076e5f546050393226a903d55133fd6))


### Bug Fixes

* 🐛 download GitHub addon zips from their absolute release URL ([27c8dce](https://github.com/hoobio/steward-companion/commit/27c8dce029868ffe90690ee021b5a3ea06fe6ca5))
* 🐛 keep Retry in the actions column and show the update state as a glyph beside the version ([f234580](https://github.com/hoobio/steward-companion/commit/f23458017223d1a8269314c3f6540029e628d4b7))

## [0.5.0](https://github.com/hoobio/steward-companion/compare/v0.4.0...v0.5.0) (2026-09-20)


### Features

* ✨ name channels release, pre-release and development, add GitHub prerelease channel and repo icons, and stack release notes back to the last minor ([79ea6d1](https://github.com/hoobio/steward-companion/commit/79ea6d1081acda4464be44fc2308a01ebaba14c4))


### Bug Fixes

* 🐛 close a running Steward before the MSI upgrades it and launch it afterwards ([b566a8e](https://github.com/hoobio/steward-companion/commit/b566a8ec1506baac60922ab546ba33f9d0a692ce))
* 🐛 make the About card's check button run the update check instead of opening GitHub ([1538465](https://github.com/hoobio/steward-companion/commit/1538465392caaf781316792551ad7480915fcbc3))
* 🐛 replace an addon folder that is a git checkout instead of refusing ([37085d2](https://github.com/hoobio/steward-companion/commit/37085d239d95ecdffb4bc4e46a552984c3ba337c))
* 🐛 retry an unreachable guild API every minute, offer Retry, and disable Sync meanwhile ([5105d29](https://github.com/hoobio/steward-companion/commit/5105d29d37c89880cf3a12472d41d8ec548016b4))

## [0.4.0](https://github.com/hoobio/steward-companion/compare/v0.3.0...v0.4.0) (2026-09-20)


### Features

* ✨ add a start with Windows toggle that launches to the tray ([ae4531c](https://github.com/hoobio/steward-companion/commit/ae4531ce791de1677323cf6844fd2148db18104c))
* ✨ check for Steward updates and install them silently from GitHub releases ([d86c853](https://github.com/hoobio/steward-companion/commit/d86c8536a807696dc49176a8df8acb2722c67095))
* ✨ hide addons managed elsewhere and drop the banner's check again button ([bea96c2](https://github.com/hoobio/steward-companion/commit/bea96c20bc7f1380f5b67743ae1a8ef89be262d5))
* ✨ install the Steward addon automatically and list it first ([400fac0](https://github.com/hoobio/steward-companion/commit/400fac062d449abac7271121481571f6ed5fe8c6))
* ✨ label development builds and keep start with Windows to GitHub releases ([e9213a4](https://github.com/hoobio/steward-companion/commit/e9213a4dba62e805185f7a83a689f0b05531c9cd))
* ✨ manage RestedXP from its tagged GitHub releases ([beae008](https://github.com/hoobio/steward-companion/commit/beae0087d94b19b9eab294ac36c439b2f6e46080))

## [0.3.0](https://github.com/hoobio/steward-companion/compare/v0.2.0...v0.3.0) (2026-09-19)


### Features

* ✨ apply addon updates whether or not the client is running ([937a18d](https://github.com/hoobio/steward-companion/commit/937a18d98809373fbbbe6228e9059193b6b3faf3))


### Bug Fixes

* 🐛 restore the window on a single or double click of the tray icon ([d09b385](https://github.com/hoobio/steward-companion/commit/d09b385030ec78ccbc55d2b0101979f91cd2bdef))

## [0.2.0](https://github.com/hoobio/steward-companion/compare/v0.1.0...v0.2.0) (2026-09-19)


### Features

* ✨ apply updates when the client is closed and show when it is running ([f8d771a](https://github.com/hoobio/steward-companion/commit/f8d771ae8fad8e74bcec319fe0e8f269109db407))
* ✨ Ayu Mirage corner washes on the window ground ([44c438b](https://github.com/hoobio/steward-companion/commit/44c438be221b4c24b221bbe16e4d5a85956a3aea))
* ✨ check for addon updates on the recheck timer and at startup ([473b253](https://github.com/hoobio/steward-companion/commit/473b2530cd83091238b8125a33c65dcc94602b1b))
* ✨ custom title bar, dark Ayu palette and a signed-out gate ([c13cbd5](https://github.com/hoobio/steward-companion/commit/c13cbd5fbc3d4d6a106ed2f20d02b53ebdfa4a84))
* ✨ default new addons to beta and never delete a git working tree on update ([a71012d](https://github.com/hoobio/steward-companion/commit/a71012d4ad9f6c6e9b5a0b869eb15c03806896fd))
* ✨ find the running client's start time and judge saved-variables freshness ([ad5ca89](https://github.com/hoobio/steward-companion/commit/ad5ca89230b8071dc56e3a4ca6980e241aaf79ec))
* ✨ install cards, summary banner and a settings page ([149fcda](https://github.com/hoobio/steward-companion/commit/149fcdaa34cf8ca5a19c4b966725d7a09cc938da))
* ✨ load addon icons from addon.hoobi.io, real arrows and 32px inline controls ([8ff06f6](https://github.com/hoobio/steward-companion/commit/8ff06f68ed963e21db0b1829f07d26535bbe934f))
* ✨ manage the Steward addon alongside HoobiScripts ([585be42](https://github.com/hoobio/steward-companion/commit/585be42d50dc7b6935b0b9cf89cd6ff9b0c1fd3d))
* ✨ manage World of Warcraft: Forever installs only ([6c9fe54](https://github.com/hoobio/steward-companion/commit/6c9fe540a574288b0499caf302a3a5fc434a4df3))
* ✨ NavigationView shell with Addons, Sync and Settings ([c384b3a](https://github.com/hoobio/steward-companion/commit/c384b3a9cd360523c550a7e99bdb7f5ea65719a9))
* ✨ per-addon release channels with a one-time migration ([da68576](https://github.com/hoobio/steward-companion/commit/da685761df552fc6eeeee4b06d5a037bb0d0a54c))
* ✨ probe every channel per addon and default to the highest with a release ([0dbbaba](https://github.com/hoobio/steward-companion/commit/0dbbabaea92bf795702ab72d4e1929c9cd79a404))
* ✨ re-read saved variables on the timer and when the client exits ([75e85ff](https://github.com/hoobio/steward-companion/commit/75e85ffaab7c20b927078fbd49e5ae85f142e986))
* ✨ read the Steward addon's SavedVariables into roster, loot and attendance ([c15cc1d](https://github.com/hoobio/steward-companion/commit/c15cc1d4edf81897c42ac5121d4002b9c1691ace))
* ✨ show the installed addon's own icon on its row ([8f0c753](https://github.com/hoobio/steward-companion/commit/8f0c7532a58f505843be2c455f16b2580e7b60ad))
* ✨ sign in through the default browser with a loopback callback ([0a6ce12](https://github.com/hoobio/steward-companion/commit/0a6ce1293fbc4083f261a8ae9d4c0bcca8a58c73))
* ✨ stamp the app icon on the exe, windows and installer ([d266fd9](https://github.com/hoobio/steward-companion/commit/d266fd91a506af65cfa0a6173d38d91e9ebadb7d))
* ✨ Sync page against an in-memory guild API fake ([1c322f0](https://github.com/hoobio/steward-companion/commit/1c322f0f00060a4048de8cdcc9507d72e54211ce))
* ✨ tray icon with minimise and close to tray ([920fd5f](https://github.com/hoobio/steward-companion/commit/920fd5fe63ce43994106c8fb0db37f419854de2d))
* ✨ write the generated Steward sync file the addon loads ([aa29809](https://github.com/hoobio/steward-companion/commit/aa298093314357191c1d926628969750ddbb941a))


### Bug Fixes

* 🐛 centre the gate on the whole window and drop the doubled settings labels ([87c485a](https://github.com/hoobio/steward-companion/commit/87c485a2e3e6ac487e0868f3c1bf2d550518a0fb))
* 🐛 centre the settings column at every window width ([d58b224](https://github.com/hoobio/steward-companion/commit/d58b224abb9d4ac79f1cff5ce5799e445950899a))
* 🐛 keep resolved addons on a partial probe failure and show the Discord handle ([b04d118](https://github.com/hoobio/steward-companion/commit/b04d11830856853c110f1561caf27f24c8506af7))
* 🐛 point at api.hoobi.io/guild after the SWA cutover ([7686363](https://github.com/hoobio/steward-companion/commit/76863638487a9d0dea1ddb5e20d0c7dd81f0fc1f))
* 🐛 stale-channel notice, null state keys and the row's no-releases text ([767e53c](https://github.com/hoobio/steward-companion/commit/767e53c5427934c7e1f5866fec25887a872a64fb))
* 🐛 survive offline rechecks, atomic state writes and a clean tray quit ([c468593](https://github.com/hoobio/steward-companion/commit/c468593e4b4e28cd90451777283433ba2f72ffae))
* 🐛 treat an empty release channel as empty rather than a fault ([133e6ba](https://github.com/hoobio/steward-companion/commit/133e6ba455ee27afe81f25f0f26573a2a05b68d1))
