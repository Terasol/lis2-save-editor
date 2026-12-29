---
id: ui-search
type: submodule-design
title: SearchForm — locate and cycle matches across the main tabs
parent: ui-main-form
status: active
---

# SearchForm — locate and cycle matches across the main tabs

File: `SearchForm.cs`. Opened with Ctrl+F from [ui-main-form](../ui-main-form/SPEC.md), which keeps one instance
alive and re-shows it on a second Ctrl+F.

## Responsibility

Help the player find a value in a save with hundreds of grids: match text on **starts / contains / ends** terms
with a case-sensitivity checkbox, scoped to one named tab or to all tabs, and then *go to* the match — selecting
the containing tab page and setting the grid's current cell so the match scrolls into view, with Find Next / Prev
cycling through the result list.

Matches are marked `PaleGreen`, and the original background colour is remembered per result so unfocusing restores
exactly what was there (edited-but-unsaved cells are `LightGoldenrodYellow` and must come back that way). A
transparency checkbox dims the window while it is in the background so the target stays visible.

## Contract

- **Read-only over the save.** It changes control colours and the selected tab only; any value mutation is a
  bug — persistence belongs to the main form.
- **It never closes.** `FormClosing` cancels the close and hides the form instead, so the result list and the
  main form's colours survive a dismiss. The main form calls `ResetSearchState` after loading a save, which is
  what unstains the results after the tree changes underneath.
- A match's control may have been rebuilt since the search ran (a DataGridView cell detached from its grid); in
  that case the cell is re-acquired by re-running the search rather than by holding a stale reference.
- Disabled controls are never matches; a combo box matches on its full item list, not its selected value.

## Boundary

May enumerate the main form's control tree, including nested tab controls, and may not interpret what a section,
fact, or level means — it matches strings and hands the player a highlighted control. Semantics belong to
[ui-main-form](../ui-main-form/SPEC.md) and [game-reference-data](../game-reference-data/SPEC.md).
