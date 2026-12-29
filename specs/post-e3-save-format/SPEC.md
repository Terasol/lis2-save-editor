---
id: post-e3-save-format
type: task-spec
title: Support the post-Episode 3 save format
parent: architecture
depends-on: ["save-codec", "save-document", "game-reference-data"]
implements: ["lis2-save-editor"]
status: draft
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

## Open — the provided sample save answers these

The user will supply a newer save. Until it is examined, treat everything below as unresolved, and research it
against that file rather than guessing:

1. What value(s) offset 8 now holds, and whether the 49-byte version header changed shape or length.
2. The transform applied to the body — which compression, whether encryption is layered on, and if so **where the
   key comes from**. The key is not in this repo; it has to be recovered from the shipped game binaries
   (unconfirmed: whether it differs per title or per platform).
3. The game save version at offset 78 for E3–E5 saves, and which sections appear, are renamed, or disappeared.
4. Whether the section-order contract still holds: the terminator `"None"` plus four zero bytes, and the
   "stop 13 bytes short" read bound in [save-document](../save-document/SPEC.md).
5. Whether the fixed unknown byte runs the codec relies on are still the same lengths in the new format
   (see [save-codec](../save-codec/SPEC.md)).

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
  editor and then loaded by the game is the check that counts.

## External references

- Stock UE4 savegame format and its property-tag layout — `GVAS` magic, header fields, wrapper warning:
  https://reverseengineering.wiki/index.php/Format:Unreal_Engine_SaveGame_\(GVAS\)
- Epic's own container tag and header read: `Engine/Source/Runtime/Engine/Private/GameplayStatics.cpp`
  (`UE4_SAVEGAME_FILE_TYPE_TAG = 0x53415647`) — https://github.com/folgerwang/UnrealEngine/blob/99a530d4/Engine/Source/Runtime/Engine/Private/GameplayStatics.cpp
- A generic GVAS ↔ JSON reader to compare the property stream against: `uesave-rs`
  https://github.com/trumank/uesave-rs

No claim above about the newer format's compression or encryption scheme has been verified against a real newer
save yet — that is step one of this task, not an input to it.
