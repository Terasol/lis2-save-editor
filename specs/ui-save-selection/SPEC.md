---
id: ui-save-selection
type: submodule-design
title: SaveSelectionForm — choosing among Dontnod save slots
parent: ui-main-form
depends-on: ["save-document"]
status: active
---

# SaveSelectionForm — choosing among Dontnod save slots

File: `SaveSelectionForm.cs`.

## Responsibility

Answer "which `.sav` should the editor open?" when the game's data folder holds more than one candidate. The axes
are the steam-id folder, the game (Captain Spirit or LIS2), and the slot — Captain Spirit has only `Slot0`,
LIS2 has up to five. The path it produces is
`<steamId folder>\<game>\Saved\SaveGames\GameSave_Slot<n>.sav`, and it is handed back to the main form, which
installs it as the current path and the stored `SavePath` in [app-settings](../app-settings/SPEC.md).

Opened from the startup path detection in [ui-main-form](../ui-main-form/SPEC.md) (more than one steam-id folder)
and from the Save-selector button. Its existence depends on the path living under
`…\AppData\Local\Dontnod\<digits>\`; the game name is recovered from a path by that same regex shape.

## Contract

- **A choice is mandatory:** closing without picking an available slot is cancelled with a message rather than
  returning a half-decision. Slots that have no file are disabled, and the game radio buttons are enabled only if
  at least one file for that game exists.
- **It previews candidates** by reading each through [save-document](../save-document/SPEC.md), so the form can show
  a slot's state, or its specific invalid-save message in red, before the player commits. That read is a throwaway
  `GameSave` instance owned by the form.
- Previewing is not editing: this form must never mutate values, and it never writes any file.

## Boundary

Its whole output is a path string. It may read saves for status display, but all mutation and persistence stay with
[ui-main-form](../ui-main-form/SPEC.md); it has no reason to touch reference data, settings, or the update check.
