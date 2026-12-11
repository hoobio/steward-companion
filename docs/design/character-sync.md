# Character sync

WoW characters observed by the Steward addon flow addon -> SavedVariables -> Steward desktop app -> steward-server, and render on the admin SPA roster as `<name> (<level>)` in place of `<class> (<spec>)`. This is the agreed contract between `hoobio/Steward`, this app and steward-server, and the source of truth for each side. It is a proof of concept for later client-to-server syncs (professions, known recipes, gear).

## Feature flag

`sync` is a flag in steward-server's `DesktopAccess.Flags` and in `DesktopAccess.OfficerFeatures` (`src/Steward.Data/DesktopAccess.cs`), so every guild seat holder and global admin holds it automatically, the same as `addons` and `guides`, and the flags page shows it ticked and disabled for them. It is also grantable to anyone else through a role or user target, for a later guildie self-sync that is not built. A non-officer holding `sync` gets it in `/api/me`'s `features` but an empty `guilds`, and 403 on every `/api/admin/{guild_id}/` route, since they hold no seat; an officer of one guild gets 403 on another guild's routes.

steward-server enforces it with one helper, `GuildAccess.RequireFeature(context, "sync")` (`src/Steward.Data/GuildAccess.cs`): the existing guild-seat check (401 unauthenticated, 403 forbidden) plus 403 `{"error":"forbidden"}` when the flag is absent. Every endpoint below uses it except `POST roster`.

The app treats `sync` as not standalone: the empty-feature-set check that drops a user to the gate uses the intersection with `addons`, `guides` and `steward`. The push and every character UI element run and show only while `sync` is held, re-checked before each push. The SPA renders character UI only when `me.features` includes `sync`.

## Requests from the app

steward-server's `AdminAccess.IsSameSite` check (`src/Steward.Data/AdminAccess.cs`) rejects a non-GET with neither `Sec-Fetch-Site` nor an allowlisted `Origin`. `StewardClient` sends `Sec-Fetch-Site: none` on every request, a value browsers never let a page set and `IsSameSite` already accepts.

## Identity and scope

A character is identified by its WoW GUID (`Player-<serverId>-<8 hex>`), which survives renames and is unique across realms. Each observation carries its scope, `(realm, guildName)` from `GetGuildInfo("player")`, because beta realm and guild names change at release; the SPA picks a scope from a dropdown defaulting to the most recently observed one. `realm` is the guild's realm as a compact key (no spaces or hyphens, e.g. `ClassicBetaPvP2`): the fourth return of `GetGuildInfo("player")` when the guild is on another realm, else the player's own realm compacted. The optional `realmName` is the display name (`GetRealmName()`), written only when the guild is on the player's own realm, since another realm's display name is not available; it rides on each character entry and on `guildRanks`, is part of the push-gate fingerprint like `realm`, and is omitted from the request when absent.

Each Discord guild carries an allow-list of WoW guild names, sent as `sync_guild_names` (original casing) on that guild's `/api/me` entry. The server rejects a character from a non-allowed guild with the reason `guild not allowed` and ignores `guildRanks` for a non-allowed guild. The app routes each push by those lists: every Discord guild whose own resolved features hold `sync` and whose `sync_guild_names` is a non-empty list receives the characters whose trimmed `guild` matches a listed name case-insensitively, in that guild's own officer or professions-only mode, with `guildRanks` only for an officer guild that lists its guild (`CharacterPushRouting.Route`). A WoW guild on several lists goes to each, and a character on no list is not sent anywhere. Each guild's push-gate fingerprint covers only what was routed to it, and its push records, batch id, per-character outcomes and catalogue fingerprint are kept per Discord guild id and install, so the guilds gate and diff independently. When the selected guild's entry has no `sync_guild_names` (an older server), the whole batch goes to the selected guild only and the server decides. A `guild not allowed` rejection counts as skipped rather than rejected. The Sync page's "Your characters" row reads "{n} characters synced to {m} servers", or "{n} characters for {m} servers, sending shortly" while any is unsent, and "No characters on a server's guild list" when no list covers an observed character.

## Addon (`hoobio/Steward`)

`StewardDB` joins `## SavedVariables:`. Every roster rebuild writes the whole table:

```lua
StewardDB = {
  ["characters"] = {
    ["Player-4395-0A1B2C3D"] = {
      ["name"] = "Hoobi Furry", ["realm"] = "Nightslayer", ["realmName"] = "Nightslayer", ["guild"] = "Steward",
      ["level"] = 60, ["classID"] = 1, ["raceID"] = 2, ["gender"] = 2, ["rankIndex"] = 1,
      ["lastOnline"] = 1758250000, ["linkedUserId"] = "123456789012345678",
      ["linkKnown"] = true, ["observedAt"] = 1758260000,
    },
  },
  ["guildRanks"] = {
    ["realm"] = "Nightslayer", ["realmName"] = "Nightslayer", ["guild"] = "Steward", ["observedAt"] = 1758260000,
    ["ranks"] = { [1] = "Guild Master", [2] = "Officer", [3] = "Member" },
  },
}
```

- `guildRanks.ranks` is the rank name by index, from `GuildControlGetRankName` over `1..GuildControlGetNumRanks()`, the same index space as `rankIndex`; written alongside `characters` on every rebuild, only when non-empty.
- `observedAt` and `lastOnline` use `GetServerTime()`, the realm clock every officer shares, not `time()`.
- `linkedUserId` is `Match.For`'s result, extended to exact-match Discord members (nick or name to id), so a note of `xariahz` links a Discord member with no roster row. Nil when unlinked.
- `linkKnown` is `C_GuildInfo.CanViewOfficerNote()`: a player who cannot read officer notes reports links as unknown, never as unlinked.
- Notes are neither persisted nor sent.
- `ClubMemberInfo.guid` is nilable on this client: a member with a nil guid or one failing the format is skipped, and `/sw check` reports the skipped count.

## Storage layout

From 31 Oct 2026 the addon keeps each own character's professions and gear inside its `characters` entry: what this document calls `StewardDB.professions[guid]` and `StewardDB.gear[guid]` is stored as `StewardDB.characters[guid].professions` and `.gear`, with the same shape and `fp`. The addon moves the old top-level tables there at `ADDON_LOADED`, carrying every `fp`, since each signs the guid and not the table path. A `characters` entry for an own alt outside the scanned guild holds only `professions` and `gear` and no roster fields. After every `PLAYER_LOGOUT` handler the addon replaces `characters` with `packedCharacters`, a string `C_EncodingUtil.EncodeBase64(CompressString(SerializeCBOR(characters)))` (`Steward.Pack`, the codec the addon's `Comms.SendBlob` uses, so `CompressString`'s default `Deflate` method), and unpacks it again at `ADDON_LOADED`; CBOR keeps the integer gear slot keys that JSON would turn into strings. On 30 Oct 2026 this took a 403 KB `characters` table to 74 KB. When the unpack fails the addon keeps `packedCharacters`, writes a plain `characters` table for that session and does not pack over it. `StewardSavedVariables` reads a plain `characters` table when one is present, else `packedCharacters` through `PackedSavedVariables.Decode`, and takes professions and gear from both the nested entries and the old top-level tables, so a file from either addon version reads the same; an entry with no `name` that holds professions or gear is not counted as skipped.

## App (this repo)

- `StewardSavedVariables` maps `StewardDB.characters` to `CharacterObservation` records through the existing `LuaSavedVariables` parser, skipping and counting malformed records like the other datasets.
- The background pass, while `sync` is held, pushes the whole `characters` table for an install whenever its `StewardDB` file changed since the last successful push (file fingerprint per install in `state.json`), as one batch with a client-generated `batchId`. No per-character ack: the server discards unchanged observations, and a full push lets a voided batch heal on the next one.
- `StewardClient.PostCharacterSyncAsync(guildId, batch)`; the Sync page shows the last push's time and each character's outcome in the install's "Your characters" row. `Sync now` at the top of the page forces the push for every install even when the fingerprint matches the last attempt, unlike the background pass.

## steward-server

```sql
sync_batches(guild_id TEXT, batch_id TEXT, user_id TEXT, app_version TEXT, received_at INTEGER, voided_at INTEGER NULL, voided_by TEXT NULL, PRIMARY KEY(guild_id, batch_id))
character_observations(guild_id TEXT, batch_id TEXT, guid TEXT, realm TEXT, guild_name TEXT, name TEXT, level INTEGER, class_id INTEGER, race_id INTEGER, rank_index INTEGER, last_online INTEGER, linked_user_id TEXT NULL, link_known INTEGER, observed_at INTEGER, PRIMARY KEY(guild_id, batch_id, guid))
character_tombstones(guild_id TEXT, guid TEXT, deleted_at INTEGER, deleted_by TEXT, PRIMARY KEY(guild_id, guid))
```

An incoming record is stored only when its content differs from the current observation for that guid. The current character is the latest non-voided observation by `observed_at` per `(guild_id, guid)`, hidden when a tombstone exists with `deleted_at >= observed_at`; a newer observation (the character seen in the guild after the delete) shows it again, computed on read. The current link is the pin held in `character_links` for that guid, not an observation field; see Merge rules for how a guid gets pinned.

| Method | Path | Behaviour |
|---|---|---|
| POST | `characters/sync` | `{batchId, appVersion, characters:[...]}`; repeat of a stored `(guild_id, batchId)` is a 200 no-op, 409 when the stored sender differs; validates per record and answers `{"accepted":n,"rejected":[{"guid","reason"}]}` |
| GET | `characters?realm=&guild=` | current characters for the scope with linked user, plus `scopes` (distinct realm and guild with last `observed_at`); no scope given means the most recent |
| DELETE | `characters/{guid}` | tombstone at now |
| POST | `characters/{guid}/restore` | removes the tombstone |
| GET | `sync/batches` | recent batches: sender, time, stored count, voided |
| POST | `sync/batches/{id}/void`, `sync/batches/{id}/unvoid` | rollback and redo of one push |
| POST | `roster` | manual raider add `{user_id}`; officer seat only, no flag; 404 unless a live Discord member |

All paths sit under `/api/admin/{guild_id}/`, except the push and the batch routes, which steward-sync serves under `/api/sync/{guild_id}/` as `characters` (push), `batches`, `batches/{id}`, `batches/{id}/void` and `batches/{id}/unvoid`; their old `/api/admin` and `/api/guild` paths stay as temporary aliases for older builds.

Validation per record: guid `^Player-\d+-[0-9A-F]{8}$`; name trimmed, 1-32 characters, no control characters; level 1-80; class_id 1-13; realm and guild non-empty, at most 64 characters; observed_at within now minus 30 days and now plus 10 minutes; linked_user_id null or a snowflake. At most 1000 records per batch, otherwise 400.

A roster row is only visible with a `name`, and `roster_set` does not write one, so manual add and auto-create both insert `name = nick or name` of the live Discord member. On sync, a `linked_user_id` that is a live Discord member with no `roster_members` row gets one with no build, so linked raiders without a sign-up reach the roster, the `/roster` pull and `StewardSync.lua`. A row with no sign-ups survives the recompute and a later Raid-Helper sign-up merges onto the same key.

The SPA roster build line shows `<name> (<level>)` of the person's current character in the selected scope whose class matches the primary sign-up class, else the highest level, ties to the latest `last_online`.

## Professions

The logged-in character's own professions and known recipes, readable only from that character's client, so a push covers the characters of the account that pushes.

The addon writes `StewardDB.professions[guid]` for the logged-in character, in the account file beside `characters`. Schema 3 (the only version this app or steward-server accepts): known recipes are bare recipe id arrays, each signed on its own in `recipeScans`, and there is no per-recipe object or `difficulty` field anywhere in this dataset.

```lua
["professions"] = {
  ["Player-4395-0A1B2C3D"] = {
    ["observedAt"] = 1758260000,
    ["fp"] = "a1b2c3d4",
    ["schema"] = 3,
    ["skills"] = {
      { ["name"] = "Alchemy", ["rank"] = 285, ["maxRank"] = 300, ["secondary"] = false },
      { ["name"] = "Cooking", ["rank"] = 150, ["maxRank"] = 225, ["secondary"] = true },
    },
    ["recipes"] = {
      ["Alchemy"] = { 11460, 11461 },
    },
    ["recipeScans"] = {
      ["Alchemy"] = { ["scannedAt"] = 1758250000, ["fp"] = "672cacde" },
    },
  },
}
```

- `observedAt` and `fp` (`v3`) are stamped only when `skills` is read; `recipeScans[profession]` (`scannedAt`, `fp` `p1`) only when that profession's recipe list is captured (a window capture or the `IsPlayerSpell` sweep, logged-in character only). A list not recaptured since is carried over with its own `scannedAt` and `fp`.

- The Forever client has no Classic tradeskill globals (`GetTradeSkillInfo` and the rest are absent from `D:\wow-ui-source` at `bd2470a`); professions run on the retail-style `C_TradeSkillUI`, whose recipe data arrives from the server only when a profession's window opens (`TRADE_SKILL_SHOW`, `TRADE_SKILL_LIST_UPDATE`). A recipe list is therefore captured the first time each profession's window opens and refreshed on every later opening; an addon cannot open the window itself outside a hardware event: `C_TradeSkillUI.OpenTradeSkill(185)` opens Cooking from `/run`, but the same call from a `C_Timer.After` callback raises `ADDON_ACTION_BLOCKED` (`ForceTaint_Strong`), verified in game on 26 Sep 2026, so it works only from a click or key handler.
- `skills` is read without a window, on login and whenever skill ranks change, from whatever the client's API offers for the character's professions and secondary skills; `secondary` marks a secondary skill.
- `recipes[profession]` is replaced whole on each capture: a Lua array of learned recipe ids (spell ids), ascending and unique. A profession never opened has no entry. Recipe names, headers, tools and reagents live only in the catalogue (`catalogue`/`StewardDB.catalogue`, unchanged); a reader wanting them resolves the id against it.
- `schema` is a required integer, currently always `3`; it exists so a client change to this shape is detected rather than read lossily. The addon converts an older entry to schema 3 at login without signing it, so it stays unsigned until that character is observed again. The app rejects (does not map or push) a professions entry whose `schema` is not `3`, or whose `recipes[profession]` values are not arrays of positive integers (including the pre-schema `{ scannedAt, list = { {recipeId, ...} } }` shape); the Sync page shows "Update the Steward addon" for the affected install instead of sending stale or malformed data. steward-server rejects a pushed professions entry whose `schema` is not `3` with a 4xx telling the officer to update both the addon and the app, surfaced verbatim on the push row.
- The app sends a character's `professions` object (same shape, camelCase) on that character's record in the sync batch, `fp`, `recipeScans` and `schema` included.
- steward-server stores it as `professions_json` on the observation, validated for shape and bounds (rank at most maxRank, maxRank at most 375, at most 1000 recipes per profession, `schema` exactly `3`), without `recipeScans` and without any recipe list whose own `p1` failed. The current professions are the latest non-voided observation carrying `professions_json`, independent of the latest roster observation, as links are.

## Integrity

`fp` is a keyed fingerprint the addon computes over a fixed canonical form of a character's professions (the id arrays, not the old per-recipe objects) and sends alongside them; `StewardSavedVariables` parses it into `CharacterProfessions.Fp` and the app forwards it untouched; it is left out of the push-gate fingerprint, as every `fp` is. steward-server recomputes it on receipt and rejects that record's professions on a mismatched or missing value, queueing an integrity DM to every global admin (at most hourly per pusher and guild) for a mismatch only. It is a deterrent against a hand-edited push, not security: the key and the exact algorithm are defined in the Steward addon and in steward-server, not here, and a key shipped in addon Lua can be read by anyone who looks.

Every field a push carries is signed by the addon and verified by steward-server, timestamps included: the roster fields, `guildRanks`, `observedAt` and `scannedAt`, alongside professions, gear and the catalogue. A field added to the sync payload in future ships with its fingerprint in the same change, across the addon, the app and steward-server.

A fingerprint is computed only at the moment of observation, over only what that observation read from the game, and stored data is never re-signed. The addon never calls a fingerprint function on data read back from `StewardDB`; a migration or merge drops or carries a fingerprint and never recomputes one; data carried over from an earlier observation (a recipe list not recaptured this session, a bank scanned on an earlier visit) keeps the `fp` and timestamp it was signed with at its own capture; and a new synced field is signed at its capture point. This is why a recipe list and the bank each carry their own `fp`: an `fp` covering both fresh and carried-over data would sign whatever had been edited into the carried-over part. `v2` and `g2` broke this rule (a schema migration re-signed every alt's professions, a skills update re-signed stored recipe lists, and a gear capture re-signed the stored bank) and are no longer accepted.

Each fingerprint is the keyed FNV-1a 32-bit above (same key, 8 lowercase hex) over UTF-8 lines each ending in `\n`, built from the raw pushed values with an absent or null value as the empty string. The addon writes each as `fp` beside its data, the app parses it and forwards it untouched under the same key, and it is left out of the push-gate fingerprint along with the timestamps it signs, so a restamped `observedAt` or `scannedAt` with no data change pushes nothing.

| Data | Version | Canonical lines |
|---|---|---|
| `characters[guid].fp` (`fp` on the pushed character) | `o1` | `o1`, the guid, then `<name>\|<realm>\|<realmName>\|<guild>\|<level>\|<classId>\|<raceId>\|<gender>\|<rankIndex>\|<lastOnline>\|<linkedUserId>\|<linkKnown>\|<observedAt>`, `linkKnown` as `1` or `0`; `level`, `classId`, `raceId` and `rankIndex` sign as `0` when absent, since the app sends them as `0` |
| `guildRanks.fp` | `r1` | `r1`, `<realm>\|<realmName>\|<guild>\|<observedAt>`, then `<index>\|<rank name>` per rank by index ascending |
| professions `fp` | `v3` | `v3`, the guid, `t\|<observedAt>`, then `s\|<name>\|<rank>\|<maxRank>\|<secondary 1 or 0>` per skill sorted by name (byte order); no recipes |
| `recipeScans[profession].fp` | `p1` | `p1`, the guid, `t\|<scannedAt>`, `r\|<profession>\|<recipe ids ascending, comma-joined>` |
| gear `fp` | `g3` | `g3`, the guid, `t\|<observedAt>\|<level>`, then `g1`'s `e\|` and `b\|` lines (Gear below); no bank |
| `bank.fp` | `k1` | `k1`, the guid, `t\|<bank observedAt>`, then `g1`'s `k\|<entry line>` lines |
| catalogue `fp` | `c3` | `c2`'s lines (Raider self-push below) with `c3` as the header and `t\|<scannedAt>` after the profession |

steward-server requires each of these versions, since 4 Oct 2026 (`v3`, `p1`, `g3` and `k1` from the same day, alongside professions schema 3 and gear schema 2); `v1`, `v2`, `g1`, `g2`, `c2` and `c1` are no longer accepted. An `fp` that matches an earlier version of its format (`v1` or `v2` for `v3`, `g1` or `g2` for `g3`, `c1` or `c2` for `c3`) is reported as missing, not as a mismatch; only a value matching no version is a mismatch. A mismatched `o1` rejects that character with the reason `observation integrity check failed` (on the officer and professions-only paths alike); `r1` drops `guildRanks` from the push; `v3` rejects a professions-only record (`professions integrity check failed`) and drops the professions from an officer's record; `p1` drops that one profession's recipe list (`recipes integrity check failed`) and keeps the rest of the entry; `g3` drops the gear; `k1` drops the bank (`bank integrity check failed`) and keeps the rest of the gear; `c3` drops that catalogue profession, on the officer path as on the seatless one. A mismatch is alerted through the throttled integrity DM, naming the entry's `addonVersion` when it carries one.

A missing `fp` (any of them, a recipe list with no `recipeScans` entry included) drops or rejects the same record or part the same way, but raises no DM and is logged at Information only, since an unsigned entry is never stored and so gains a forger nothing; it is what a character written by an older addon, or not re-observed since an update, carries. A missing `o1` or a missing `v3` on a professions-only record is rejected with `written by an older Steward addon; log in on this character to refresh`, or `written by an older Steward addon (<addonVersion>); log in on this character to refresh` when the entry carries one, shown verbatim on the Sync page.

The addon writes its own TOC `## Version` as `addonVersion` on every character entry, `guildRanks`, each professions, gear and catalogue entry whenever it writes or refreshes it, and once at the top level of `StewardDB` at login. It is in no fingerprint's canonical lines. The app parses it onto `CharacterObservation`, `GuildRanks`, `CharacterProfessions`, `CharacterGear` and `ProfessionCatalogue` and forwards it untouched as `addonVersion` on each pushed object (omitted when null), left out of the push-gate fingerprint like every `fp`, so an addon update alone pushes nothing. steward-server accepts it as an optional string of at most 64 characters (anything else reads as absent), uses it only in the rejection reason and the mismatch DM, and does not store it.

Test vectors, pinned in steward-server's `SyncFingerprintTests` and the addon's `/sw selftest`:

- `o1`: guid `Player-5826-0A1B2C3D`, `Hoobi Furry`, realm `ClassicBetaPvP2`, no `realmName`, guild `Steward`, level 60, class 1, race 2, gender 3, rank 1, lastOnline `1790890000`, linkedUserId `123456789012345678`, linkKnown true, observedAt `1790900000`: `10f9ae4a`.
- `r1`: realm and realmName `Nightslayer`, guild `Steward`, observedAt `1790900000`, ranks `Guild Master`, `Officer`, `Member`: `5330ac56`.
- `v3`: guid `Player-4619-0104D32F`, observedAt `1790900000`, Alchemy 285/300 primary, Cooking 150/225 secondary: `d5e8cda1`.
- `p1`: the same guid, Alchemy recipes `11460, 11461`, scannedAt `1790900000`: `672cacde`.
- `g3`: the Gear vector below (equipped and bags) with observedAt `1790900000` and level 60: `6728e227`, whatever the bank.
- `k1`: the Gear vector's bank (observedAt `1790900000`, the one `item:18813` entry) for the same guid: `e90613d8`.
- `c3`: the `c2` Blacksmithing vector with scannedAt `1790900000`: `65e2f091`.

The catalogue recipes' `header`, `tools` and reagent `name` are not signed by any version. The client-data catalogue (Recipe catalogue) closes this gap, since no client sends the catalogue from rollout step 1.

## Plausibility

After verification steward-server rejects a character whose signed data cannot be true in game, with the reason below (shown verbatim on the Sync page) and the same throttled integrity DM, on the officer and professions-only paths alike. A professions-only push is judged against the character's latest stored officer-observed level; the level a raider sends is ignored.

| Rule | Reason |
|---|---|
| level at most 60 | `level above 60` |
| level not below the latest stored level, for an observation at least as new as it | `level lower than before` |
| skill rank at most its max | `<Skill> skill above its max` |
| max skill at most 300 | `<Skill> max skill above 300` |
| max skill a Classic tier: 75, 150, 225 or 300 | `<Skill> max skill <n> is not a skill tier` |
| the tier allowed by the level: 150 from 10, 225 from 20, 300 from 35 (75 from 1), Cooking and First Aid alike; Skinning, Herbalism and Mining 225 from 10 and 300 from 25; Fishing 150, 225 and 300 from 10 | `<Skill> max skill <n> needs level <level>` |
| every known recipe id in the guild catalogue (stored plus this push's verified catalogue; the client-data catalogue from Recipe catalogue rollout step 1) for a profession the catalogue holds | `<Profession> recipe <id> is not in the guild catalogue` |
| the character's `observedAt` and the professions' `observedAt` at most 5 minutes ahead of the server clock | `observed in the future` |

A catalogue profession whose `scannedAt` is more than 5 minutes ahead is dropped with the DM reason `scanned in the future`. The tiers are Classic's; Forever's own tier levels are unverified. The catalogue records no required skill per recipe, so no rank-against-recipe check is made.

## Other members' professions

Verified in game on 26 Sep 2026: the client has no server-side guild professions. `C_TradeSkillUI.IsGuildTradeSkillsEnabled()` is `false`, the guild roster has no Professions view, and `C_GuildInfo.QueryGuildMembersForRecipe(186, 2657)` followed by `GetGuildRecipeInfoPostQuery()` answers `0 0 0`. A character's professions are known only from its own client, so guild-wide coverage waits for raider self-push. Profession links use `|cffffd000|Htrade:<guid>:<profession spell id>:<skill line id>|h[<name>]|h|r` (First Aid `3273:129`); a link printed locally for the player's own character opens, one for another character did not in the one test made (profession unverified), so whether the server serves other or offline characters is still open.

## Recipe catalogue

Verified in game on 26 Sep 2026: once a profession's window has opened, `C_TradeSkillUI.GetAllRecipeIDs()` lists every recipe of that profession, learned or not (32 for First Aid); `IsPlayerSpell(recipeId)` answers `true` for a learned recipe after a `/reload` with no window opened; recipe ids are Forever's own (`1230117` First Aid Kit), and Forever moves recipes between professions (Minor Healing Potion is First Aid), so no Classic data applies. Known recipes are therefore detected without a window against a catalogue.

Agreed 30 Oct 2026, not built yet: steward-server builds the catalogue from the Forever client's data tables, read from Blizzard's CDN. This replaces the guild-built catalogue below, which the addon captures from the trade skill window and the app pushes. The guild-built catalogue stays in service until the rollout steps below remove it.

### Client-data source

- On each new `wowf` build (`WowVersions` already polls `us.version.battle.net`), steward-server reads the tables below from Blizzard's CDN through TACTSharp and DBCD, the libraries `tools\DumpRecipeIds.cs` uses, and replaces the catalogue as a whole. The patch service lists `wowf` at `http://us.patch.battle.net:1119/wowf/versions` (checked 30 Oct 2026, build `1.60.1.70685`).
- Hotfixes are not applied. A client gets them from the game server (`Cache\ADB\enUS\DBCache.bin`), and the CDN does not serve them.
- A recipe is a `SkillLineAbility` row that meets all three rules:
  - `SkillLine` is one of the 12 professions: First Aid 129, Blacksmithing 164, Leatherworking 165, Alchemy 171, Herbalism 182, Cooking 185, Mining 186, Tailoring 197, Engineering 202, Enchanting 333, Fishing 356 and Skinning 393. Poisons (40), Comprehension (3012) and Test Profession [DNT] (2933) are left out. `SkillLine.CategoryID` does not separate them, since Poisons and Comprehension share category 9 with Cooking, First Aid and Fishing.
  - `SpellName` has a name for `Spell`. A row with no name is new content that is encrypted on the CDN.
  - `TradeSkillCategoryID` is not 0, or `SpellReagents` has a row for `Spell`. Without this rule, 125 rank and passive spells ("Mining", "Find Herbs", "Disenchant") are included. With the category rule alone, Smelt Obsidian-Infused Thorium Bar (`1213638`), which has no category in game either, is left out.
- A recipe with no `SkillLineAbility` row is not in the catalogue, also when a hotfix makes it live in game. On build 70685 this is Disorienting Smog Potion (`1251750`).
- Checked on build `1.60.1.70685` against the guild catalogue of 2,492 recipes: the rules give about 2,500 recipes, and `1251750` is the only guild catalogue recipe they leave out.

### Client-data fields

The served shape and keys do not change, so older apps, addons and the website read it as before.

| Field | Source |
|---|---|
| profession key | `SkillLine.DisplayName_lang` |
| `recipe_id` | `SkillLineAbility.Spell` |
| `name` | `SpellName.Name_lang` |
| `header` | `TradeSkillCategory.Name_lang` of `TradeSkillCategoryID`; absent for category 0 |
| `order` | categories by `TradeSkillCategory.OrderIndex`, walking `ParentTradeSkillCategoryID` as the addon does today, then by recipe name |
| `item_id` | `SpellEffect.EffectItemType` of the create item effect (`Effect` 24) |
| `reagents` | `SpellReagents.Reagent_n` and `ReagentCount_n`, with the name from `ItemSparse.Display_lang` |
| `tools` | `SpellTotems` to `TotemCategory.Name_lang`, and the spell focus from `SpellCastingRequirements.RequiresSpellFocus` to `SpellFocusObject.Name_lang`; unverified until rollout step 1 compares it |
| `grey` | `TrivialSkillLineRankHigh` |
| `yellow_from` | `TrivialSkillLineRankLow` |
| `green_from` | `floor((TrivialSkillLineRankLow + TrivialSkillLineRankHigh) / 2)` |
| `orange_to` | `yellow_from - 1` |
| `yellow_to` | `green_from - 1` |

The thresholds were checked on build 70685 against the guild's 2,492 observed bounds. `grey` disagrees for 3 recipes, `yellow_from` for 11 and the rounded-down green start for 4, which fits values changed by hotfixes. A rounded-up green start disagrees for 615.

### Client-data delivery

- `GET /api/admin/{guild_id}/recipes/catalogue`, `GET /api/guild/{guild_id}/recipes/catalogue` and the `catalogue` of `GET /api/guild/{guild_id}/professions` keep their gates and shape, and serve the one client-data catalogue to each guild.
- The app writes it into `StewardSync.lua` as `["catalogue"]`, as it does now.
- The addon reads it for the known-recipe sweep (`IsSpellKnown` per catalogue recipe), its professions window and its crafter tooltips. The window capture keeps writing `professions[guid].recipes` and `recipeScans` from the window's learned flags, which are not catalogue data.
- Plausibility checks known recipe ids against this catalogue, in place of the stored rows, the push's catalogue and the embedded `RecipeCatalogue.json`.

### Client-data rollout

Each step keeps older builds working.

1. steward-server builds the catalogue from the CDN, serves it on the three routes and checks plausibility against it. It accepts a pushed `catalogue` and discards it, with no 400, no `c3` check and no DM. `recipe_catalogue` stays, unwritten, for rollback. A test compares each field with the stored guild catalogue and lists the differences. This step adds DBCD 2.3.1 and TACTSharp 0.2.0-alpha as package references of a service project.
2. The app stops reading `StewardDB.catalogue` and stops sending `catalogue`: `ProfessionCatalogue` parsing, `CatalogueFingerprint` and the catalogue part of `ProfessionsPushSelection` and the push gate go. The pull and the `StewardSync.lua` write do not change.
3. The addon removes its catalogue capture (`Recipe`, `Reagents`, `Tools`, `Order`, `Observe`, `MergeBounds`, `AddsNothing`, `CatalogueFingerprint` and their selftests, about 245 lines), reads the synced catalogue alone, deletes `StewardDB.catalogue` at login and shows the thresholds as exact values.
4. When releases with steps 2 and 3 are out and a week passes with no pushed `catalogue`, steward-server removes the catalogue ingest, `c3`, `CatalogueAdd`, `RecipeCatalogue.json` and `tools\DumpRecipeIds.cs`, then drops `recipe_catalogue`.

### Guild-built catalogue

In service until rollout step 1 (server) and step 3 (addon).

- The addon writes `StewardDB.catalogue[profession] = { ["scannedAt"], ["list"] = { recipe, ... } }` whenever a profession's window data arrives: every recipe `GetAllRecipeIDs` returns, learned or not, in the recipe shape above minus `difficulty`, except those the synced catalogue in `StewardSync.lua` already holds with every field the capture has and no looser bound. The entry is deleted when no recipe is left, and on login a stored profession is deleted when every recipe in it is held that way. The pushed `catalogue` is therefore only what would change steward-server's rows, which are per recipe and never deleted by an absent one.
- Each catalogue recipe also carries, each absent until known:
  - `order`: the recipe's 1-based position in the in-game window. `GetAllRecipeIDs` answers recipes grouped by category in ascending `C_TradeSkillUI.GetCategoryInfo(categoryID).uiOrder` (confirmed in game on 28 Sep 2026: Engineering's Parts 10, Explosives 20, Ammunition 140, all children of the profession root 2428). The addon sorts by each category's `uiOrder` then name, walking `parentCategoryID` up through categories that themselves hold recipes as `Blizzard_ProfessionsTemplates\Blizzard_Professions.lua:767-842` does, then by position in `GetAllRecipeIDs`. Blizzard's learned and unlearned grouping is ignored, since learned differs per character and the catalogue is guild-wide.
  - `grey`: `recipeInfo.maxTrivialLevel`, the rank at which the recipe turns grey.
  - `orangeTo` (highest rank seen orange), `yellowFrom` (lowest rank seen yellow or easier), `yellowTo` (highest rank seen yellow or harder) and `greenFrom` (lowest rank seen green or grey), observed from `recipeInfo.relativeDifficulty` (`Enum.TradeskillRelativeDifficulty`: `Optimal` 0 orange, `Medium` 1 yellow, `Easy` 2 green, `Trivial` 3 grey, populated for unlearned recipes too) against the character's rank in that profession at capture time. `TradeSkillRecipeInfo` carries no yellow or green threshold (confirmed in game), which is why they are observed. Yellow starts in `orangeTo + 1 .. yellowFrom` and is pinned exactly when `yellowFrom == orangeTo + 1`; green likewise in `yellowTo + 1 .. greenFrom`. A capture merges the bounds with the previous `StewardDB` entry and the synced guild catalogue, never discarding them.
- The app sends each install's catalogue as a top-level `catalogue` object on the sync batch. steward-server keeps one row per `(guild_id, profession, recipe_id)`, replaced by a newer `scannedAt` except for the bounds, which merge across pushes (highest `orangeTo`/`yellowTo`, lowest `yellowFrom`/`greenFrom`, `order` and `grey` from the newer scan), and serves it at `GET /api/admin/{guild_id}/recipes/catalogue` (flag-gated) as `{catalogue: {<profession>: [recipe, ...]}}`, each profession's recipes in `order` (a recipe without one last, by name), the levels snake_case (`order`, `grey`, `orange_to`, `yellow_from`, `yellow_to`, `green_from`).
- The app writes that catalogue into `StewardSync.lua` as `["catalogue"]`, only while `sync` is held.
- At login the addon unions the synced and local catalogues and, for each profession the character has (`GetProfessions`), lists as known every recipe where `IsPlayerSpell(recipeId)` is true, writing `professions[guid].recipes[profession]` as that profession's id array. A window capture of the same profession rebuilds the same array from the window's own known recipes.

## Raider self-push

Agreed direction on 26 Sep 2026, built: raiders push their own characters' professions so the guild professions page covers everyone, not only officers.

- No separate `professions` flag: `sync` without an officer seat (`role` not `global`/`admin`) is the raider path. An officer's `sync` keeps the full push described above; a seatless holder gets the professions-only subset below.
- A seatless `sync` holder's push is accepted only for guids whose pinned link (`character_links`, see Merge rules) is that user, and only the `professions` object of each record; roster fields and any `guildRanks` on the batch are ignored, and `catalogue` is add-only as described below. Pins come from a confirmed officer observation, so the raider cannot claim a character.
- A record for any other guid is stripped from the batch, logged, and reported by the bot as a DM to the global admins (one DM per offending batch, naming the user and the stripped count).
- The app sends a seatless holder's records only for guids present in `StewardDB.professions` (the account's own characters) or carrying a forwarded `raidLoot` record (such an entry has no professions), via `CharacterSyncMapping.FilterToProfessionsOnly`; the batch still carries each `CharacterSyncEntry`'s roster fields (name, realm, guild, level, classId), since the server's validation requires them on the shape, but the catalogue and guild ranks are sent null. An honest push never trips the alert; the addon's `characters` table holds the whole guild roster and would otherwise be stripped and reported on every push.
- Routing: a non-officer has no seat, so steward-server's officer gate (`GuildAccess.MapOfficerGuild`) 403s every `/api/admin/{guild_id}/` route for them. `/api/me` returns the guilds where a seatless caller is a live Discord member holding `sync`, `roster`, `professions` or `signups` (`CallerAccess.Scope`), so the app has a guild id to push and to read the catalogue against. The member gate (`GuildAccess.MapMemberGuild`: an officer of that guild, or a live Discord member of it) covers `/api/guild/{guild_id}/` and `/api/sync/{guild_id}/`: `POST /api/sync/{guild_id}/characters` and its legacy alias `POST /api/guild/{guild_id}/characters/sync` also require `sync` in that guild (`SyncRoutes`), and `GET /api/guild/{guild_id}/recipes/catalogue` requires `sync` or `professions` (`Characters.MemberCatalogue`).
- Catalogue: only officers update it; a seatless holder's push may add to it. Decided 27 Sep 2026, built in steward-server, and retired by Recipe catalogue rollout step 1. Each profession in the seatless `catalogue` is validated like the officer path and kept only when its `fp` matches; a missing or mismatched `fp` drops that profession's additions, the rest of the push proceeds, and the global admins get the same throttled integrity DM with the reason `catalogue fingerprint missing` or `catalogue fingerprint mismatch` and the profession name. A kept recipe is inserted only when that `(guild, profession, recipeId)` is not already in the catalogue, recording the contributor's user id; an existing entry is never updated, replaced or deleted by a seatless push, whatever its `scannedAt`. The officer path verifies `fp` the same way but updates existing entries. The app does not send a seatless `catalogue` yet. `GET recipes/catalogue` opens to them so their addon gets the guild catalogue.
- Catalogue `fp`: keyed FNV-1a 32-bit exactly like the professions `fp` (same key, 8 lowercase hex) over UTF-8 text with `\n` after every line, the last included: `c2`, then the profession name, then one `<recipeId>|<name>|<itemId>|<reagents>|<order>|<grey>|<orangeTo>|<yellowFrom>|<yellowTo>|<greenFrom>` line per recipe in that profession's pushed `list`, sorted by `recipeId` ascending numerically. `itemId` and each level field are empty when absent; `reagents` is each reagent as `<itemId>:<count>` sorted by `itemId` ascending numerically, a reagent with no `itemId` rendering as `:<count>` and sorting first, comma-joined, empty when none. The raw pushed strings are used. A recipe with no `recipeId` renders with an empty `recipeId` and sorts first, though the server never stores it. Test vector: `Blacksmithing` with `2660` "Rough Sharpening Stone" (item `2862`, one `2835`, order 2, grey 55, orangeTo 14, yellowFrom 15, yellowTo 30) and `3115` "Rough Weightstone" (item `3239`, one `2835`, order 1, grey 65, greenFrom 45) has the canonical text `c2\nBlacksmithing\n2660|Rough Sharpening Stone|2862|2835:1|2|55|14|15|30|\n3115|Rough Weightstone|3239|2835:1|1|65||||45\n` and `fp` `8d7355e0`. `c2` and the earlier `c1` form are no longer accepted (Integrity above); `c1` was the same lines without the six level fields under a `c1` header (the same two recipes give `c1\nBlacksmithing\n2660|Rough Sharpening Stone|2862|2835:1\n3115|Rough Weightstone|3239|2835:1\n`, `fp` `8744cb70`).
- The guild event stream stays officer-only (`HasStewardFeature`). Every user pulls the one sync document, and the server decides which parts a raider gets.
- The app's access gate no longer needs `addons`, `guides` or `steward` alongside `sync`: `StewardClient.IsAuthorizing` treats `sync` alone as authorizing.

## Gear

The logged-in character's equipped items, bags and bank. The addon writes `StewardDB.gear[guid]` (schema 2, the only version this app accepts; any other `schema` skips the record, so a schema 1 record signed with `g2` is never pushed) in the account file beside `professions`. The app parses it and forwards the raw values untouched as `gear` on that character's record, since the server recomputes `fp` over them: nothing signed is normalised, trimmed or reordered. `gear` is omitted when the character has none, and a raider's professions-only push carries it for the same guids as `professions`.

```
gear: {
  schema: 2,
  observedAt: <unix s>,
  level: <character level at capture>,
  equipped: {"<slot 1..19>": entry, ...},
  bags: [entry, ...],
  bank: {observedAt: <unix s>, items: [entry, ...], fp: "<8 lowercase hex>"} | null,
  fp: "<8 lowercase hex>"
}
entry: {link, itemID, quality, enchantID?, suffixID?, count?, equipLoc?, ilvl?}
```

- `link` is the bare `item:...` string (the part inside `|H...|h`), never the coloured hyperlink. One entry per container slot; a stack carries `count`. Absent optional fields are omitted, not zero.
- `equipped` holds every equipped item at any quality. `bags` and `bank` are empty below `MAX_LEVEL` (60) and hold only entries with `quality >= 3` and an `equipLoc`. `bank` is null until the bank has been opened once with Steward running, and then keeps its last scan, carried over with the `observedAt` and `fp` (`k1`) it was signed with while the bank was open; the gear `fp` (`g3`) does not cover it.
- `g3` (Integrity above) signs `observedAt` and `level` too, and `k1` the bank on its own; `schema` is not signed. A gear change is a changed push fingerprint, so it triggers a push on the full path and on the professions-only path; the bank's `observedAt` and `fp` are left out of the push gate like every other timestamp and `fp`.
- The original `g1` `fp`, no longer accepted but the source of the `e|`, `b|` and `k|` lines, is the keyed FNV-1a 32-bit over the professions `FINGERPRINT_KEY` followed by the `g1` canonical text, as 8 lowercase hex characters. The canonical text is UTF-8 with `\n` after every line, over the raw pushed values: `g1`, the character guid, one `e|<slot>|<entry line>` per equipped slot by slot number ascending, one `b|<entry line>` per bags entry sorted by entry line in code-point order, then `k|-` when `bank` is null, else `k|<bank observedAt>` followed by one `k|<entry line>` per bank entry sorted by entry line. `<entry line>` is `<link>|<quality>|<count>|<equipLoc>|<ilvl>` with an empty string for an absent field.
- Test vector (guid `Player-5826-0A1B2C3D`), canonical text:

```
g1
Player-5826-0A1B2C3D
e|1|item:12640:1508:0:0:0:0:0:0:60:0:0:0:0|4||INVTYPE_HEAD|63
e|4|item:45:0:0:0:0:0:0:0:60:0:0:0:0|1||INVTYPE_BODY|1
e|16|item:19019:1900:0:0:0:0:0:0:60:0:0:0:0|5||INVTYPE_WEAPON|80
b|item:10247:0:0:0:0:0:1050:0:60:0:0:0:0|3||INVTYPE_HEAD|57
b|item:17063:0:0:0:0:0:0:0:60:0:0:0:0|4||INVTYPE_FINGER|71
k|1790900000
k|item:18813:0:0:0:0:0:0:0:60:0:0:0:0|4||INVTYPE_FINGER|71
```

  gives `fp` `8bb1ce6a`; the same with the three `k` lines replaced by `k|-` (bank null) gives `cd7ea981`. `GearFingerprintTests` pins both.

## Merge rules

- The newest `observed_at` wins per character; absence from a push never deletes.
- An install with several WoW accounts has one `Steward.lua` per account: a duplicate guid across files resolves to the newest `observedAt`, and a guild's character observations (other players seen in a guild scan) are dropped from any file whose own scan of that guild (`guildRanks.observedAt` for that guild, else its newest character `observedAt`; guild matched by name plus the realm id in its characters' guids (`Player-<realmId>-<hex>`, stable across addon realm spellings such as `Classic Beta PvP` and `ClassicBetaPvP2`), falling back to the compact realm key or `realmName` when no guid carries one) is more than 24 hours older than the newest scan of it in any file, so a stale account never resends roster rows the server skips. A character with a `professions` or `gear` entry in that file is kept, as is every character of a guild only one file has seen (`StewardSavedVariables.Read`).
- Links are pinned per character guid in steward-server's `character_links`, decided 27 Sep 2026 and built there. The first officer observation with `link_known` and a `linkedUserId` for a guid with no pin pins it to that user; after that no observation moves it, and an officer observation whose `link_known` user differs is recorded as a "guild note disagrees" conflict (the observed user and time) on the officer character page. An unpinned guid is linked to nobody, so every reader (the member routes, the raider professions push, roster mains, the `directory` data this app writes) reads the pin alone. Officers re-map a pin to another live member or roster person, unlink it (which blocks the automatic pin) or reset it (so the next confirmed observation pins again), each with a history row naming the officer. Existing links were pinned once by a migration. A guid with no row is also pinned by its player's own data, added 6 Nov 2026: a live journey upload naming the guid (source `journey`, when one live member holds its current files, adding an observation to the guild's live scope if the guild has none) or a raider professions push of it (source `sync`, when no other user holds a journey for it). A live guid with neither is guessed from the character name against Discord names (source `name`). Only those two claims replace a row, and only a `name` guess; an officer observation with no `linkedUserId` is no conflict against these three sources. Voiding a batch never unpins.
- Rollback is voiding a batch, redo is unvoiding it, and restore is removing a tombstone; nothing is updated in place.
