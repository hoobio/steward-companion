# 0002 A sub-addon installs once per install

Date: 2026-11-30

Status: Accepted

## Context

A sub-addon (a catalogue entry with `parent`, such as `hoobiscripts-actionbars` under `hoobiscripts`) folds into its parent's row. The parent row read Update available whenever a sub-addon was missing while the parent was installed, and auto-apply, Update all and the Updates count all follow that state. The rule delivered a sub-addon when its feature flag was granted. It also reinstalled a sub-addon on the next check after the user deleted it, so the user could not keep a sub-addon out. `AutoInstall` on a sub-addon had the same effect and also hid Uninstall.

## Decision

- Each install keeps a set of sub-addon keys already offered there, `offered_sub_addons` in `state.json` (`AppStateStore.Key(flavourPath, id)`).
- A key is added on a successful install, on a user uninstall of that sub-addon, and when a scan finds it installed. A failed install adds nothing.
- A missing sub-addon with no key rolls into the parent's Update and auto-apply, so a new grant delivers it once.
- A missing sub-addon with a key is left out of the parent's Update available state, the Updates count, Update all, Update all installs, auto-apply and the combined changelog. It is installed only from the sub-addons view.
- `AutoInstall` on a sub-addon means install once under this rule. A sub-addon gets Uninstall even when it is `AutoInstall`, unless another installed addon requires it. A `Requires` install still installs it.
- Uninstalling the parent removes its sub-addons' keys, so a reinstall of the group is fresh.

## Consequences

- A user uninstall of a sub-addon persists across checks and restarts on that install.
- Existing installs are seeded on the first scan, so a sub-addon already installed is never offered again after a user removes it.
- A sub-addon the user removed is not delivered again when its flag is revoked and granted again, unless the access-loss removal deleted it, which removes the key with the install record.
- The rule is in `AddonGroups.IsRolledUp`, which every consumer of the roll-up reads. The current behaviour is in `docs/design/managed-addons.md`.
