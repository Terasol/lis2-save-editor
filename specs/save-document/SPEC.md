---
id: save-document
type: module-design
title: GameSave — the save file as an ordered section tree
parent: architecture
depends-on: ["save-codec", "game-reference-data"]
status: active
---

# GameSave — the save file as an ordered section tree

File: `GameSave.cs` (plus `SaveVersion`, `SaveValidity`).

## Responsibility

Owns everything that touches a save **as a file**: the header gate, the version it implies, the decoded section
tree, the diagnostics when a file is not what it claims to be, the write-back, and the mutations the UI asks for.
It is the only module with file I/O ([architecture](../../architecture.md) invariant 1).

## What it holds

- `Data: Dictionary<string, dynamic>` — top-level sections keyed by name (`HeaderSaveData`,
  `CurrentSubContextSaveData`, `CheckpointHistory`, `StatsSaveData`, `CaptainSpiritImportSaveData`,
  `CinematicHistorySaveData`, `MapName`, `SaveTime`, `CurrentSubContextPathName`, `CheckpointName`).
- `saveVersion` from byte offset 8 of the 12-byte game-specific header: `CaptainSpirit = 8`, `LIS_E1 = 11`,
  `LIS_E2 = 13`.
- `SaveValidity { Status, ErrorMessage }` and `SaveChangesSaved`.

## Behaviours that are easy to break

- **Reading stops 13 bytes short** of the stream end; the terminating `"None"` property and four zero bytes are
  deliberately *not* data, and `WriteSaveToFile` re-emits them by hand.
- **Negative diagnoses are specific, not generic:** a payload whose byte at offset 8 is `2` is reported as an
  already-compressed save; a file whose offset-49 name is `LIS2SettingsSaveData` is reported as the settings
  file; anything else failing the 70-byte prefix is a header mismatch. A parse exception inside the section loop
  becomes `Exception - <message>` with the save marked invalid.
- **The backup is once-only:** `.bkp` is copied if absent and never overwritten, so repeated edits cannot destroy
  the pristine original.
- **`Edit*` methods take display names and coordinates, not paths.** `cpIndex == 0` means
  `CurrentSubContextSaveData`; `cpIndex > 0` means `CheckpointHistory[cpIndex]`. Inventory edits additionally
  address an owner (`Player` → `PlayerInventorySaveData`, anything else → `AIInventorySaveData`), an item type
  and a column index that selects which subcontext column a grid cell belongs to. A name is resolved to its GUID
  through `GameInfo` before it is written — which is why this module depends on
  [game-reference-data](../game-reference-data/SPEC.md).
- **An unrecognised version byte is accepted.** The branch that would reject it (and its
  `SaveVersionUnknownError` resource string) is commented out, so newer saves are read as far as their sections
  allow. That dormant message and branch are the extension point for the post-Episode 3 work tracked in
  [post-e3-save-format](../post-e3-save-format/SPEC.md); whether the current silence is deliberate groundwork or
  leftover debugging is unconfirmed.

## Boundary

Depends on [save-codec](../save-codec/SPEC.md) for bytes and
[game-reference-data](../game-reference-data/SPEC.md) for GUID resolution. Must not touch UI types, settings, or
the update check; must not add, remove, or reorder sections of `Data`.

## Dormant code to recognise

The commented-out `GenerateFactsSQL / GenerateInventorySQL / GenerateLevelSQL / …` helpers and the batch-read
block in `buttonLoad_Click` are not dead weight to delete casually: they dump a decoded save into rows shaped
exactly like the `GameInfo` tables, i.e. they are the surviving trace of the reference-data extraction pipeline
described in [architecture](../../architecture.md).
