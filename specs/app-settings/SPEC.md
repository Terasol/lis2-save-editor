---
id: app-settings
type: module-design
title: Settings & SettingManager — last-used path and preferences
parent: architecture
status: active
---

# Settings & SettingManager — last-used path and preferences

Files: `Settings.cs`, `SettingManager.cs`.

## Responsibility

Carry two preferences across runs in the executable's own config file
(`ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None)`):

- `SavePath` — the save the player last pointed the editor at, so a relaunch reopens it without browsing.
- `CheckForUpdatesAtStartup` — default `true`, see-sawed by the update prompt in
  [update-check](../update-check/SPEC.md).

## Behaviour

Load and save are symmetric and reflection-driven: every public instance property of `Settings` is matched by name
against the `appSettings` section, converted with `Convert.ChangeType`, and a value that fails conversion is
silently dropped rather than failing startup. `SaveSettings` clears the section, rewrites every non-null property,
saves in `ConfigurationSaveMode.Full`, and refreshes the section so the same process reads back what it wrote.

## Boundary

Only these two keys belong here — save contents themselves are never stored, and the settings file is not a place
for per-section editor state. [ui-main-form](../ui-main-form/SPEC.md) owns *when* settings are written — the write
happens in `MainForm_FormClosing`, right next to the unsaved-edits warning, while browse and slot-selection only
change `SavePath` in memory; this module owns only the storage shape. Adding a `Settings` property is enough to
persist it — no registration step exists.
