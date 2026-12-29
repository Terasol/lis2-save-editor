---
id: ui-edit-forms
type: submodule-design
title: Fact & level detail editors
parent: ui-main-form
depends-on: ["save-document", "game-reference-data"]
status: active
---

# Fact & level detail editors

Files: `FactEditForm.cs`, `LevelEditForm.cs`. Both are modal popovers opened by clicking a row in the Facts or
Levels grid of the main form — that click highlights the row `LightGoldenrodYellow` and hands the popover the
save's own property dictionary for that fact asset / level, plus the `saveVersion`.

## Responsibility

Go deeper than a grid cell can. `FactEditForm` shows one fact asset as four tables (Bool, Int, Float, Enum) with an
*Active* column (does this save record the fact at all) beside a *Value* column, and offers each enum fact's legal
choices. `LevelEditForm` renders a level as generated controls: interaction actors as group boxes in a flow panel,
plus tables for points of interest, WUI volumes, stopped/playing level sequences, function bindings, delayed events
and CriWare movies.

## Contract

- They hold a **live reference** into the loaded save's tree (`asset` / `level`), mutate it in place, and track
  `changesMade`. They never create a `GameSave` and never write a file — persistence stays with the main form's
  Save button (invariant 7 in [architecture](../../architecture.md)), so closing a popover without saving must
  leave the file untouched.
- Reference data gives them their option lists: the popover resolves its row by GUID or level name against
  [game-reference-data](../game-reference-data/SPEC.md). A miss yields the `.Empty` sentinel, which is why an
  unlisted level or fact asset shows an almost-empty editor rather than an error — the
  [known reference-data limitation](../game-reference-data/SPEC.md) is user-visible here first.
- Both editors key off the loaded save's version rather than off what the file happens to contain:
  `FactEditForm` selects `CS_FactAssets` or `LIS2_FactAssets`, `LevelEditForm` selects `CS_Levels` or
  `LIS2_Levels` and swaps the special-interaction icon (Captain Spirit icon vs Daniel) to match.

## Boundary

May read and mutate the property tree and the reference tables. Must not touch bytes, settings, the update check,
or another section of the save. Anything they change surfaces to the player through the main form's unsaved-changes
warning, so a new popover has to register its edits with the main form the same way these two do.
