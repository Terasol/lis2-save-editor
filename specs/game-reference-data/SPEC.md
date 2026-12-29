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
never by hand-editing rows. The pipeline itself is not in the repo: **how the data is extracted from the game still
has to be researched**, from the shipped game files or from a fully completed save (the user will supply one).
`Generate*SQL` in [save-document](../save-document/SPEC.md) is the trace of what that pipeline emitted, with its
output shaped to match the tables here. Supporting the post-Episode 3 saves in
[post-e3-save-format](../post-e3-save-format/SPEC.md) will need the same regeneration for the newer episodes —
the newer fully completed save the user can provide is the source for that pass.

## Known limitation (confirmed)

The tables are incomplete for later episodes and for subcontexts that were never dumped. Consequences are
user-visible: a level or fact asset that misses the lookup resolves to its `.Empty` sentinel, so the detail editors
offer fewer options or none, and `Edit*` lookups in [save-document](../save-document/SPEC.md) that index by name
(`GameInfo.LIS2_CollectibleNames[name]`, `LIS2_SMSNames[name]`, …) throw instead of editing. Closing the gap is
reference-data work, not code work.
