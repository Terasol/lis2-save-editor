---
id: architecture
type: architecture-design
title: Architecture — one WinForms assembly around a GVAS save tree
parent: lis2-save-editor
status: active
---

# Architecture — one WinForms assembly around a GVAS save tree

## Shape

One assembly, one window at a time. [lis2-save-editor.csproj](lis2-save-editor/lis2-save-editor.csproj) builds
a `WinExe` for `net10.0-windows` with `RootNamespace lis2_save_editor`; `Program` calls
`Application.Run(new MainForm())`, and every other form is opened from a handler inside `MainForm`. All source
files live in a single flat folder — the module boundaries below are **file groups, not directories**, so treat
them as the real seams when navigating.

Three layers carry the product, plus two services on the side:

| Layer | Files | Owns |
|---|---|---|
| Save codec | `BinaryReaderExtension.cs`, `BinaryWriterExtension.cs`, `GVASProperties.cs`, `StringExtension.cs` | bytes ↔ GVAS property values |
| Save document | `GameSave.cs` | the file: header, version, sections, validity, edits, backup |
| Reference data | `GameInfo.cs` (+ `FactAsset`, `LevelObject`, `OutfitObject`, `CinematicObject`, `DrawingObject`, `InventoryObject`, …) | shipped-game content: GUID ↔ readable name, per game |
| Editor UI | `MainForm.cs`, `FactEditForm.cs`, `LevelEditForm.cs`, `SaveSelectionForm.cs`, `SearchForm.cs`, `AboutForm.cs` (+ their `.Designer.cs` / `.resx`) | presenting and mutating a loaded save |
| Services | `SettingManager.cs`, `Settings.cs`, `UpdateChecker.cs`, `UpdateForm.cs` | last-used path & preferences; upstream version check |
| Resources | `Properties/Resources.resx` | user-visible message strings, icons |

## Dependency edges (only what the code actually does)

```
Program              → ui-main-form
ui-main-form         → save-document, game-reference-data, app-settings, update-check,
                       ui-edit-forms, ui-search, ui-save-selection
save-document        → save-codec, game-reference-data   # Edit* resolve a typed name into its GUID
ui-edit-forms        → save-document, game-reference-data
ui-save-selection    → save-document                    # previews each candidate slot's header
ui-search            → ui-main-form                    # operates on the main form's TabControl
ui-main-form, ui-edit-forms, save-document  → Properties/Resources   # message strings + icons
```

Only those three modules and `AboutForm` read embedded resources — [ui-search](specs/ui-search/SPEC.md) and
[ui-save-selection](specs/ui-save-selection/SPEC.md) hard-code their own wording, which is why their strings do not
sit in the `.resx` with the rest.

`game-reference-data` and `save-codec` are leaves: they depend on nothing in this project.

## Invariants the code holds

1. **`GameSave` is the only door to the bytes.** Nothing else reads or writes a save file; all other modules work
   on the decoded tree.
2. **A save is accepted only on its header.** The 70-byte `GEVASEND…LIS2GameSaveData` prefix must match; the game's
   own save-version byte — index 8 of the 12 bytes that follow the prefix, i.e. file offset 78 — selects
   `SaveVersion`: `8` Captain Spirit, `11` LIS2 E1-era, `13` LIS2 E2-era. That is a *different* number from the
   container version byte at file offset 8, which is what the compressed-save probe looks at — both offsets are
   explored in [post-e3-save-format](specs/post-e3-save-format/SPEC.md). Near-miss files (settings save,
   compressed save) are diagnosed, not opened.
3. **One ordered section dictionary.** The decoded save is a `Dictionary<string, dynamic>` keyed by top-level
   section (`HeaderSaveData`, `CurrentSubContextSaveData`, `CheckpointHistory`, `StatsSaveData`,
   `CaptainSpiritImportSaveData`, `CinematicHistorySaveData`, …). Writing re-emits every section in load order
   and ends with the `"None"` string plus four zero bytes. The editor mutates values; it never adds, drops, or
   reorders sections.
4. **Round-trip faithfulness is the codec's contract.** Reader and writer are mirrors: length-prefixed
   null-terminated strings, per-type fixed "unknown" byte runs, and sizes derived from
   `GetUE4ByteLength` must come back byte-identical for anything the editor did not touch.
   Unconfirmed: nothing verifies this mechanically — it is enforced by hand-testing against real saves.
5. **Never destroy the original.** Before the first write, the file is copied to `<path>.bkp`; that copy is
   never overwritten again.
6. **Inert until loaded.** The main tab control and the save/edit buttons are disabled at design time and only
   enabled by the load path; a failed read leaves them disabled.
7. **One write path.** Control handlers → `GameSave.Edit*` or an in-place property assignment → the changed
   control recorded in `_editedControls`, `SaveChangesSaved` flagged, the warning label shown → a single Save
   button persists. No dialog serialises anything.
8. **Reference data is read-only.** Every `GameInfo` lookup miss falls back to a sentinel
   (`FactAsset.Empty`, `LevelObject.Empty`) — never a crash, never an invented name.
9. **The loaded save's version gates the UI.** Captain Spirit saves disable the LIS2-only group boxes and tabs
   (Daniel position, AI call, meta-inventory subcontexts/tutorials, outfits, misc seen items); E2-era LIS2 saves
   additionally enable the checkpoint-name and Captain-Spirit-import controls.
10. **Designer files are load-bearing.** Each `.resx` stays `DependentUpon` its form (enforced in the csproj)
    because designer code loads images through `ComponentResourceManager(typeof(<Form>))`; a renamed or
    unpaired `.resx` breaks resources at runtime, not compile time.

## Decisions worth knowing

- **A `dynamic` GVAS tree, not a typed model.** Property values travel as `dynamic` with name/type accessors
  (`Data["HeaderSaveData"].Value["bGameStarted"].Value`), so a section or property rename inside a save breaks
  quietly rather than at compile time. Accepted deliberately; replacing it is a declared non-goal in
  [lis2-save-editor](goal-and-requirements.md).
- **Reference tables are compiled into the source** as ~2.4 MB of static collections. Confirmed with the user as
  a generated dump: do not hand-edit rows. The extraction pipeline from completed saves lives in **`tools/refgen`**
  (`generate`/`verify` over a saves folder, idempotent splicing into `GameInfo.cs`). Extracting the cooked game files
  (real names for GUID-only families + post-E3 fact assets) remains open — requirement **R5** in
  [lis2-save-editor](goal-and-requirements.md). The commented-out `Generate*SQL()` helpers in `GameSave.cs` are the
  surviving trace of the original, pre-repo pipeline.
- **Modern .NET on Framework-era bones.** `Newtonsoft.Json` and `System.Configuration.ConfigurationManager`
  replace assemblies that used to ship with .NET Framework; self-contained single-file publish replaced the old
  ILMerge step; `EnableWindowsTargeting` lets the Windows-only UI build from Linux/WSL/CI. Runtime stays
  Windows-only — shell-outs to `explorer.exe` and `cmd /c start` assume it.
- **Update checking points at the abandoned upstream repo.** A fork's own releases are invisible to the running
  app. The user marked this a later concern, not relevant while upstream is dead.
- **Doc drift to expect:** the README's "not supported" caveat predates this fork's work — the post-Episode-3
  container (flag 3: int32 length + zlib stream, save version 21) is now read and re-written (requirement **R2** in
  [lis2-save-editor](goal-and-requirements.md), completed in
  [post-e3-save-format](specs/post-e3-save-format/SPEC.md)); the README itself still carries the old upstream
  warning.
