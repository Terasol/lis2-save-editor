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

Owns everything that touches a save **as a file**: the header gate, the container unwinding in both directions
(raw body or the Episode-3-onward int32-length + zlib stream), the version it implies, the decoded section tree,
the diagnostics when a file is not what it claims to be, the write-back, and the mutations the UI asks for.
It is the only module with file I/O ([architecture](../../architecture.md) invariant 1).

## What it holds

- `Data: Dictionary<string, dynamic>` — top-level sections keyed by name (`HeaderSaveData`,
  `CurrentSubContextSaveData`, `CheckpointHistory`, `StatsSaveData`, `CaptainSpiritImportSaveData`,
  `CinematicHistorySaveData`, `MapName`, `SaveTime`, `CurrentSubContextPathName`, `CheckpointName`).
- `saveVersion` from byte index 8 of the 12-byte game-specific header (which, in a compressed save, is read from
  the inflated body): `CaptainSpirit = 8`, `LIS_E1 = 11`, `LIS_E2 = 13`, `LIS_E3plus = 21` — one value covers
  Episode 3 through the epilogue; the editor does not distinguish them.
- `compressedFormat` — the container flag read at file offset 8 (`2` raw, `3` zlib), mirrored on write.
- `SaveValidity { Status, ErrorMessage }` and `SaveChangesSaved`.

## Behaviours that are easy to break

- **Reading stops 13 bytes short** of the (inflated, when applicable) stream end; the terminating `"None"` property
  and four zero bytes are deliberately *not* data, and `WriteSaveToFile` re-emits them by hand.
- **Negative diagnoses are specific, not generic:** the 70-byte prefix is matched with file offset 8 excluded — the
  container flag there decides the body: `2` raw, `3` int32 length + zlib stream (whose inflated size must equal the
  declared length, else header-mismatch), anything else the unknown-container message; a prefix mismatch elsewhere is
  classified by that flag and the offset-49 name (`LIS2SettingsSaveData` → settings file, else header mismatch).
  A parse exception inside the section loop becomes `Exception - <message>` with the save marked invalid.
- **The backup is once-only:** `.bkp` is copied if absent and never overwritten, so repeated edits cannot destroy
  the pristine original.
- **`Edit*` methods take display names and coordinates, not paths.** `cpIndex == 0` means
  `CurrentSubContextSaveData`; `cpIndex > 0` means `CheckpointHistory[cpIndex]`. Inventory edits additionally
  address an owner (`Player` → `PlayerInventorySaveData`, anything else → `AIInventorySaveData`), an item type
  and a column index that selects which subcontext column a grid cell belongs to. A name is resolved to its GUID
  through `GameInfo` before it is written — which is why this module depends on
  [game-reference-data](../game-reference-data/SPEC.md).
- **An unrecognised version byte is rejected** with the once-dormant `SaveVersionUnknownError` — the signal that a
  newer episode changed the format again. Only `8`, `11`, `13`, `21` pass.
- **The container is mirrored, not normalised**: an inflated save is written back compressed (flag 3, own zlib
  output), a raw save byte-identically. Re-compression with the editor's own zlib rather than the game's exact deflate
  bytes is an accepted trade-off — the game only needs valid zlib (see [post-e3-save-format](../post-e3-save-format/SPEC.md)).

## Boundary

Depends on [save-codec](../save-codec/SPEC.md) for bytes and
[game-reference-data](../game-reference-data/SPEC.md) for GUID resolution. Must not touch UI types, settings, or
the update check; must not add, remove, or reorder sections of `Data`.

## Dormant code to recognise

The commented-out `GenerateFactsSQL / GenerateInventorySQL / GenerateLevelSQL / …` helpers and the batch-read
block in `buttonLoad_Click` are not dead weight to delete casually: they dump a decoded save into rows shaped
exactly like the `GameInfo` tables, i.e. they are the surviving trace of the reference-data extraction pipeline
described in [architecture](../../architecture.md).
