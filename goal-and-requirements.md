---
id: lis2-save-editor
type: goal-and-requirements
title: Life is Strange 2 / Captain Spirit savegame editor
status: active
tags: ["goal"]
---

# Life is Strange 2 / Captain Spirit savegame editor

## Goal

Give a player of *Life is Strange 2* (and *The Awesome Adventures of Captain Spirit*) a way to open the
game's own savegame file, read the state the game recorded, and rewrite that state — so an episode can be
replayed from a chosen checkpoint, inventory and "seen" flags can be forced, and facts, levels and cinematics
can be inspected and altered without playing to them.

## Problem

The games keep all progress in an opaque UE4 GVAS binary under the player's `%APPDATA%\Local\Dontnod\…`
tree. Nothing in the game shows what is in it, and nothing lets you change it; the only recourse is deleting
saves or replaying scenes. Decoding the format by hand is out of reach for a player, so the state is effectively
locked away.

## Audience

Players and modders of these two games on Windows. The tool is a fan utility, not a walkthrough: the reference
data it displays is spoiler-bearing, which the project has accepted (the README screenshot is deliberately
labelled "spoiler-free").

## Capabilities

What the product does today:

- Loads a `.sav` by path, or auto-detects one under `…\Dontnod\<steam id>\<LIS2|CaptainSpirit>\Saved\SaveGames\GameSave_Slot<n>.sav`; when several steam-id folders exist, offers a slot picker. Handles both save generations: the raw pre-Episode-3 container and the zlib-compressed Episode-3-onward container (game save version 21).
- Rejects files that are not savegames — settings saves, container formats it does not know, corrupt payloads — with a specific message rather than a crash.
- Displays the save's sections as tabbed grids and controls: header, checkpoints and history, stats, Captain-Spirit import data, inventory per character, seen notifications/tutorials/pictures/messages/journal pages, drawings, facts, packages, levels, metrics, collectibles, objectives, outfits, cinematics.
- Edits those values in place, tracks which controls changed, warns while edits are unsaved, and writes the file back once asked to — keeping a one-time `.bkp` copy of the original.
- Opens detail editors for a single fact asset and for a single level.
- Searches the currently open save and steps the view to matches.
- Exports the whole decoded save as JSON.
- Names game content (GUID → readable level/cinematic/fact/outfit names) from shipped-game reference tables.
- Remembers the last save path and the update-check preference between runs; checks for a newer upstream release at startup.

## Requirements

- **R1 — The file survives the round trip.** What the editor writes must be readable by the game: unchanged bytes stay unchanged, property lengths and unknown fixed bytes stay consistent, section order and the trailing terminator are preserved. For a compressed-container save the guarantee runs on the *inflated body* — identical after inflate, re-deflated bytes may differ (the game only needs valid zlib); this is the accepted fidelity decision from [post-e3-save-format](specs/post-e3-save-format/SPEC.md). Unconfirmed: this is held by construction and by hand-testing against real saves, not by any test (tests are a non-goal).
- **R2 — Both save generations are in scope.** Saves written after *Life is Strange 2* Episode 3 (post-May-2019) use a compressed variant: container flag 3 at file offset 8, an int32 uncompressed length right after the 70-byte prefix, then a zlib stream; after inflating, the game-specific header reports save version **21** for every post-E3 save sampled (E3 through the epilogue). The upstream project declared those unsupported and stopped; **this fork extends save-format support to them** — reading, editing, and re-writing both generations in their own container is implemented (met, pending only a manual in-game load check by the user).
- **R3 — Reference data completeness decides what can be edited.** Every GUID-keyed section lists its choices from the shipped-content tables; where those tables lack an entry, the UI offers fewer options or none (confirmed as a real limitation). The tables are generated from game data — see [architecture](architecture.md); their extraction procedure is not recorded in the repo and must be researched (game files, or a fully completed save).
- **R4 — The UI shows only what the loaded save's version has.** Captain Spirit saves disable the LIS2-only sections; LIS2 builds from Episode 2 onward add the checkpoint and Captain-Spirit-import controls. Enabling is derived from the save, never assumed.
- **R5 — Full reference data ultimately comes from the shipped game files.** The rows generated from completed saves (with GUID-string placeholders for name-less families) are an interim, not the end state: real names for collectibles, objectives, SMS messages, journal pages and subcontext labels — and the fact assets of Episodes 3-5, which newer saves never carry — exist only in the cooked game content (`.uexp` files named by `//source` comments in `GameInfo.cs`). Extracting from the shipped game's packed files is in scope for the product (confirmed by the user as a standing goal to keep tracked); it is not yet done.

## Non-goals

- **Automated tests.** No test suite or save-file fixtures (confirmed); verification is manual runs against real saves.
- **A strongly-typed save model.** The `dynamic` GVAS property tree stays as the editor's working representation; rewriting it into a typed object model is out of scope (confirmed).

## Principles

- The editor only ever mutates values. It never adds, removes, or reorders sections of a save.
- Reference tables are data, not prose: they are regenerated from game content, never hand-edited (confirmed).
- Any read failure is surfaced as a specific message about the file, and the file is left untouched.
