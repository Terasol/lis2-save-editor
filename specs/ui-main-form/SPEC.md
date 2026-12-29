---
id: ui-main-form
type: module-design
title: MainForm — the tabbed read/edit surface for one loaded save
parent: architecture
depends-on: ["save-document", "game-reference-data", "app-settings", "update-check"]
status: active
---

# MainForm — the tabbed read/edit surface for one loaded save

Files: `MainForm.cs`, `MainForm.Designer.cs`. One instance is the whole application; every other form is opened
from a handler here and returns at most a path or a preference.

## Responsibility

Own the *session*: which save is open, which of its sections are shown, which edits are pending, and when the file
is written. Everything user-visible that is not a save byte or a reference table lives here.

## The pipeline it runs

1. **Startup** — `DetectSavePath` lists the steam-id folders under `…\AppData\Local\Dontnod\`. With exactly one
   folder it probes `LIS2\Saved\SaveGames\GameSave_Slot<0-4>.sav`, then `CaptainSpirit\…\GameSave_Slot0.sav`;
   with several it opens [ui-save-selection](../ui-save-selection/SPEC.md); with none it tells the player to pick
   manually. A stored `SavePath` in [app-settings](../app-settings/SPEC.md) wins over probing.
   The startup update prompt from [update-check](../update-check/SPEC.md) runs alongside this.
2. **Validation** — `ValidatePaths` requires an existing `.sav`, colours the path box, and enables the Load and
   Save-selector buttons; `buttonBrowse` (Ctrl+click → open the containing folder in Explorer) is how the path
   changes.
3. **Load** — `buttonLoad` builds a `GameSave`, reads it, and on an invalid result shows the specific message and
   **stops**, leaving the tab control disabled. On success it re-titles and re-icons the window per game, enables
   only the sections that version has, then rebuilds the whole UI section by section through the
   `Update*` / `Generate*` methods — one per tab (header, checkpoints, stats, Captain-Spirit import, player/Daniel
   inventory, seen notifications/tutorials/pictures/messages/journal pages, drawings, facts, packages, levels,
   metrics, collectibles, objectives and cue groups, outfits, cinematics).
4. **Edit** — a control's `*_ValueChanged` / `SelectedIndexChanged` handler pushes the new value through
   [save-document](../save-document/SPEC.md) `Edit*` or an in-place property assignment, marks the control
   `LightGoldenrodYellow`, records it in `_editedControls`, shows the unsaved-changes warning, and sets
   `SaveChangesSaved = false`. Grid guards keep this honest: `dataGridView_CellBeginEdit` lets a new row be
   created through its name column but edits an existing row only off that column, and a control turning `Red`
   flags a value that failed to parse.
5. **Persist** — one Save button writes through the document layer and restores the colours. Nothing else writes
   the save. `buttonExportJSON` writes a **derived** `.json` file (same name, or a Ctrl+click save dialog) and
   never touches the save itself. Closing the window asks about unsaved edits (counting `_editedControls`) and writes
   [app-settings](../app-settings/SPEC.md).

Some controls address the save through their `Tag` string instead of a dedicated handler — position boxes are
labelled `Player::Rotation::X` and split into owner / data type / component, and the Captain-Spirit-import date
pickers carry the popup they belong to. Those tags are load-bearing: a control added without the expected tag throws
inside its handler.

`comboBoxSelectCP` picks which checkpoint the grids describe — index 0 is the current subcontext, later indices
`CheckpointHistory[n]` — and the grids' column index is the subcontext column an edit addresses.

## Boundary

May talk to the document layer, the reference tables, the settings store, the update check, and its own dialogs.
It **may not** touch the codec, open a save file by itself, or serialise a save: those are
[save-document](../save-document/SPEC.md)'s. Any new section the editor supports has to be added in three places at
once — designer layout, an `Update*`/`Generate*` rebuild method, and an edit handler.

## Keyboard shortcuts that are part of the contract

Ctrl+click changes three buttons' behaviour (Browse → open Explorer, Export → ask for a destination, Save selector),
and Ctrl+F opens [ui-search](../ui-search/SPEC.md) (`MainForm_KeyPress`, char code 6). None of these appear in a
menu, so they must not be "cleaned up" by removing the modifier handling.

## Known brittleness (confirmed)

`MainForm.Designer.cs` is ~3,600 lines of generated-looking layout kept by hand, and some sizes are deliberate
crutches: the window width is nudged by one pixel after load to fix DataGridView scrollbars, and invisible labels
set group-box minimum widths. Layout changes are only verifiable by running the app; there is no test harness
(non-goal in [lis2-save-editor](../../goal-and-requirements.md)).
