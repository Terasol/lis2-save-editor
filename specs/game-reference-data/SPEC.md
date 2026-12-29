---
id: game-reference-data
type: module-design
title: GameInfo — generated shipped-content reference tables
parent: architecture
status: active
---

# GameInfo — generated shipped-content reference tables

File: `GameInfo.cs` (~2.4 MB of static collections) plus the content model classes it uses: `FactAsset`,
`LevelObject`, `InteractionActor`, `LevelSequenceObject`, `LevelFunctionObject`, `DelayedEventObject`,
`CinematicObject`, `DrawingObject`, `InventoryObject`, `OutfitObject`.

## Responsibility

Say what the shipped games contain, so the editor can show a player readable names instead of GUIDs and offer the
full set of choices for a section. Collections come in two families — `CS_*` for Captain Spirit, `LIS2_*` for
Life is Strange 2 — covering checkpoint and episode names, subcontext names, levels (with their interactions,
sequences, functions, delayed events, points of interest, WUI volumes and CriWare movies), cinematics, outfits,
drawings, inventory items, seen pictures, collectibles, objectives and cue groups, SMS messages, journal pages,
fact assets (per-fact GUID, debug name, type, and the allowed choices of each enum fact).

## Boundary

Read-only lookup data with no behaviour beyond the `.Empty` sentinels. It does not know about files, saves, codecs,
or UI controls. Nothing in the project writes into these collections; every consumer treats a miss as
`FactAsset.Empty` / `LevelObject.Empty` rather than inventing a name.

## How it must be changed

Confirmed with the user: this is a **generated dump** — regenerate or extend it through the extraction pipeline,
never by hand-editting rows. The pipeline is now in the repo: **`tools/refgen`** compiles the real codec files,
loads completed save files, unions their shipped content, and splices the missing rows into the tables here
idempotently (exact-case level dedup, case-insensitive GUID dedup, `//generated-from-saves by refgen` provenance
markers); `refgen verify <savesdir>` asserts every content reference in those saves resolves. Run order:
`generate`, rebuild, `verify`. What refgen **cannot** emit: the fact assets and enum-fact choices of post-Episode-3
saves (newer saves carry no fact debug data — `FactsSaveData` is empty in every post-E3 save) and human-readable
names for GUID-only families — both exist only in cooked game content (`.uexp`), tracked as requirement R5.

## Known limitation (confirmed, narrowed by the save-generated pass)

The tables were extended from a completed-save batch: E3-E5/epilogue levels, outfits, inventory, seen pictures,
drawings, cinematics, and GUID-collected collectibles/objectives/SMS/journal pages now resolve instead of hitting
`.Empty` sentinels or throwing in `Edit*` name lookups. Two gaps remain, both R5 work: names of GUID-placeholder rows
(collectibles, objectives, SMS, journal pages, new outfits/cinematics show GUID strings), and the E3-E5 fact assets
the fact editor needs to offer choices. Closing the real-name gap is cooked-game-file extraction, not more save
parsing.
