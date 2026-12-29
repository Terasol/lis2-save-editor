---
id: update-check
type: module-design
title: UpdateChecker & UpdateForm — upstream release check
parent: architecture
status: active
---

# UpdateChecker & UpdateForm — upstream release check

Files: `UpdateChecker.cs`, `UpdateForm.cs` (+ `UpdateForm.Designer.cs`).

## Responsibility

At startup, when the preference in [app-settings](../app-settings/SPEC.md) allows it, ask GitHub for the newest
tag of the upstream repository and, if it is newer than the running assembly version, show a prompt offering two
things: open the releases page in a browser, or stop checking at startup.

## Behaviour

- The newest tag's name, minus its leading `v`, is parsed as a `Version`; `CanBeUpdated` is `server > local`,
  where local comes from `Program.GetApplicationVersion()` (the csproj `<Version>`).
- A network failure returns `null`, and the caller shows nothing — a missing or unreachable API is silent.
- Opening the download page shells out (`cmd /c start ""<url>"`), a Windows-only idiom; the same holds for the
  file-browse shortcut in the main form.

## Coupling note (confirmed, deferred)

The API and download URLs are hard-coded to the abandoned upstream repo, so releases published by this fork are
invisible to the running app. The user marked this a later concern, not relevant while upstream stays dead —
recorded here so a future release of the fork does not mistake a silent prompt for a working check.

## Boundary

Read-only against the project: it may read the assembly version and the startup preference, and it may not touch
[save-document](../save-document/SPEC.md) or any save state. It runs before a save is loaded and must not block the
UI when the network is unavailable.
