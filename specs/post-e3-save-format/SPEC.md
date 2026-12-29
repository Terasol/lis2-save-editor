---
id: post-e3-save-format
type: task-spec
title: Support the post-Episode 3 save format
parent: architecture
depends-on: ["save-codec", "save-document", "game-reference-data"]
implements: ["lis2-save-editor"]
status: done
tags: ["task"]
---

# Support the post-Episode 3 save format

Working document for one piece of work — requirement **R2** in
[lis2-save-editor](../../goal-and-requirements.md). Retire it with `status: done` when the work lands.

**What becomes true:** the editor can open a save written after the release of *Life is Strange 2* Episode 3
(May 2019 onward), show it in the same tabs, be edited, and write it back so the game still accepts it. Reading
*and* writing are part of the same acceptance bar — a viewer that cannot re-emit the file is not done.

## Settled from this repo

The current gate is a byte-exact test with a fallback classifier, and understanding it is the whole starting point:

- A supported save begins with a 70-byte prefix the code compares byte for byte. Decoded, that prefix is the
  container tag **`GEVASEND`**, a 4-byte value whose low byte is **`2`** at **file offset 8**, a version header
  that includes the engine-version string **`++UE4+Release-4.16`**, and at **offset 49** the FString class name
  `LIS2GameSaveData` (length int 17).
- On a prefix mismatch the classifier reads **offset 8** alone: not `2` → reported as the "post-Episode 3"
  unsupported case; `2` → the class name at 49 is read to tell a *settings save* (`LIS2SettingsSaveData`) from a
  genuinely corrupt or foreign file.
- Separately, the **game's own save version** lives at **file offset 78** (byte index 8 of the 12-byte
  game-specific header read right after the prefix) and selects `SaveVersion`: `8` Captain Spirit, `11` LIS2 E1-era,
  `13` LIS2 E2-era. The branch that would reject an unrecognised value is commented out, along with its
  `SaveVersionUnknownError` message — *"the save version is unknown to the program, maybe a new episode was
  released recently?"* — which is exactly this task's missing case.
- The container is **not** stock UE4: Epic's savegames start with `GVAS` (tag `0x53415647`), so the generic
  GVAS references below apply to the property stream, not to the wrapper.
- Because the engine-version string sits inside the compared 70 bytes, *any* save written by a different engine
  build also fails the prefix test and is then judged by offset 8 alone — an unrelated save can therefore be
  mislabelled as the post-E3 case. Unconfirmed: whether Dontnod's later builds changed that string.

## Answered by the sample saves (measured, not guessed)

Verified against a batch of real newer saves (episodes 3-5, the epilogue, a fully-completed personal save, and a
"100 % completion" third-party pack — five slots, all byte-identical; episode 1-2 saves in the same batch still parse
with the existing codec):

1. The 70-byte prefix is **byte-for-byte unchanged except offset 8**, which holds **3** where old saves hold 2.
2. No encryption. Immediately after the prefix: an **int32 little-endian uncompressed length**, then a **zlib stream
   (magic `0x78 0x9C`) running to EOF**; it inflates to exactly the declared length with nothing trailing the stream.
   Plain zlib deflate — no UE4 `FCompressedFileFormat` blocks, no key material needed.
3. After inflating, the known layout resumes: the 12-byte game-specific header first, and the game save version at
   byte index 8 of it is **21** for every newer save sampled (E3 through the epilogue) — one new `SaveVersion` value
   covering the whole post-E3 line; it does not distinguish E3 from E5.
4. The inflated body starts the same property stream (`HeaderSaveData` FString first). Whether the existing property
   parser consumes E3-E5 bodies end to end (terminator `"None"` + four zero bytes, 13-byte read bound) is confirmed
   by the round-trip harness below, not by hand.
5. The fixed unknown-byte runs inside the prefix are unchanged (point 1).

## Design (agreed approach)

- **Read**: compare the 70-byte prefix with offset 8 flexible; offset 8 `2` → today's raw body, `3` → read the int32
  length, inflate the remainder with `System.IO.Compression.ZLibStream`, guard that the inflated size equals the
  declared length, then parse the inflated buffer exactly as before. Any other offset-8 value keeps the existing
  classifier path untouched.
- **Write**: mirror pair. Re-emit the format flag the file was read with: `3` → prefix + game header + int32 length +
  deflate through `ZLibStream`; `2` → today's byte-identical path.
- **Version enum**: one new member, value 21 (named for the post-E3 line — nothing in the editor distinguishes E3 from
  E5). Re-enable the dormant `SaveVersionUnknownError` for values beyond it.
- **Fidelity decision**: byte-faithful round trip is preserved for uncompressed saves (unchanged path). For compressed
  saves the guarantee is **identical inflated body**; the deflate bytes may differ from the original file — valid zlib
  is what the game needs. Rejected alternative: porting zlib bit-exactly, needless for game acceptance.

## Where the work lands

- [save-codec](../save-codec/SPEC.md) — expand the body on read and re-apply it on write, **before** the property
  switch sees any bytes; both directions in one change, since it is a mirror pair.
- [save-document](../save-document/SPEC.md) — the prefix gate, the version enum, and the `SaveValidity` message
  taxonomy; new `SaveVersion` values and re-enabling the dormant unknown-version message are the extension points.
- [game-reference-data](../game-reference-data/SPEC.md) — new episodes' content has to be **regenerated**, not
  hand-typed: the same pipeline question already flagged there, now with a concrete source (a fully completed newer
  save).
- [ui-main-form](../ui-main-form/SPEC.md) — version-gated enabling must key off the new save versions instead of
  assuming LIS2 means `11`/`13`; nothing else in the UI should need to change if the decoded tree keeps its shape.

## Guardrails

- Do not regress the already-supported saves: invariants 3 and 4 in [architecture](../../architecture.md)
  (section order, terminator, byte-faithful round trip) apply to the new format just as strongly.
- Keep the diagnosis contract: "new format, transform unknown", "settings save", and "corrupt/foreign file" stay
  three distinct messages. Collapsing them loses the one signal the player has.
- Verification is manual by decision (automated tests are a non-goal): a sample save round-tripped through the
  editor and then loaded by the game is the check that counts. Here: a throwaway console harness compiling the real
  codec files round-trips every sample save (byte-identical for the old-format ones, inflate-equal for the new), plus
  `dotnet build` green; loading a re-written newer save in the actual game stays a manual user check.

## Landed

Read/write support for the container flag 3 (int32 length + zlib stream), `SaveVersion` 21, re-enabled unknown-version
message, and mirrored write-back shipped in `GameSave.cs`. Verified with a throwaway console harness over the real
codec files: all sample saves round-tripped (raw saves byte-identical, compressed saves inflate-identical, deflate
output adler-validated by an independent zlib). The only check left unperformed is loading a re-written compressed
save in the game itself — a manual run on the user's side.

## External references

- Stock UE4 savegame format and its property-tag layout — `GVAS` magic, header fields, wrapper warning:
  https://reverseengineering.wiki/index.php/Format:Unreal_Engine_SaveGame_\(GVAS\)
- Epic's own container tag and header read: `Engine/Source/Runtime/Engine/Private/GameplayStatics.cpp`
  (`UE4_SAVEGAME_FILE_TYPE_TAG = 0x53415647`) — https://github.com/folgerwang/UnrealEngine/blob/99a530d4/Engine/Source/Runtime/Engine/Private/GameplayStatics.cpp
- A generic GVAS ↔ JSON reader to compare the property stream against: `uesave-rs`
  https://github.com/trumank/uesave-rs

The claims about the newer format's container are now verified against real newer saves (see "Answered by
the sample saves"). The one claim left unverified is that the game itself accepts files this editor re-writes
— that check is a manual run of the game on the user's side.
