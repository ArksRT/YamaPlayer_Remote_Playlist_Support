# Optional compatibility patch for YamaPlayer 2.0.0-beta.7

The Remote Playlist module can read a feed and update native track fields on stock beta.7. The optional patch refreshes already-open playlist views, filters out empty reserve slots and preserves empty native playlist components at world build time. Install an editable copy of the exact upstream package at `Packages/net.kwxxw.yama-stream` in the Unity project. [Official YamaPlayer repository](https://github.com/koorimizuw/YamaPlayer)

## Install and check

1. Open the Remote Playlist setup window. Choose **Check Yama compatibility patch**.
2. Review the list of files and the backup location. Choose **Back up and apply**. Unity recompiles the changed package.
3. Reopen the check to verify all four hashes. Each installation recognizes both unmodified beta.7 files and this exact patch result. Any other checksum stops the operation before writes.

The PowerShell companion uses the same patch engine and can run before package import. Close Unity and run these commands from the extracted companion directory. The first command previews the patch.

```powershell
.\Apply-YamaPatch.ps1 -ProjectPath 'D:\MyWorld'
.\Apply-YamaPatch.ps1 -ProjectPath 'D:\MyWorld' -Apply
```

Each backup contains the original files and their package-relative paths. To revert, close Unity and copy the contents of the reported `Backups/ArksRTYamaPatch/<run-id>` directory into `Packages/net.kwxxw.yama-stream`. If you customized an upstream file, save your work before restoring the original from your official copy. Recheck compatibility when upgrading YamaPlayer.

## Changes to upstream

| File | Behavior |
| --- | --- |
| `Runtime/Internal/Playlist/Playlist.cs` | Rebuilds playlist tracks and names, including empty track arrays. |
| `Runtime/Internal/UI/UIController.cs` | Refreshes native controls when playlist data changes. |
| `Runtime/Internal/UI/UIController.Playlist.cs` | Hides empty placeholders and maps visible selections to real playlist indices. |
| `Editor/Playlist/PlaylistBuildProcess.cs` | Keeps empty remote placeholders available to the loader after a build. |

The JSON manifest contains only changed text, byte offsets, removal lengths, and SHA-256 hashes of the expected input and output. All unchanged source bytes come from the user's installed YamaPlayer package.
