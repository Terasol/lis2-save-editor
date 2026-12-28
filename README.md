# lis2-save-editor
Save file viewer and editor for *Life is Strange 2* and *The Awesome Adventures of Captain Spirit*.

The editor targets **.NET 10 (LTS)** and uses Windows Forms; build it with the .NET 10 SDK.

**Note that the save files generated after the release of Life is Strange 2 Episode 3 (i.e save files created after May 2019) have a new type of compression/encryption, and therefore are not supported by the editor. Due to a busy work schedule I can not update it, but everyone else is welcome to fork and continue working on it.** 

[Discussion post on Reddit](https://www.reddit.com/r/lifeisstrange/comments/9pbjk5/no_spoilers_lis2_savegame_editor/)

[![lis2-save-editor-screen-spoilerfree.png](https://i.postimg.cc/ZRLYqxZZ/lis2-save-editor-screen-spoilerfree.png)](https://postimg.cc/N95vJT5P)

## Build

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
dotnet build -c Release
```

To produce a single portable executable (the modern replacement for the old ILMerge step):

```bash
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

The result is `lis2-save-editor.exe` under `lis2-save-editor/bin/Release/net10.0-windows/win-x64/publish/`. The app is Windows-only, but it can be *built* from any platform (the project sets `EnableWindowsTargeting`).

