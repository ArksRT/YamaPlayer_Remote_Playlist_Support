YamaPlayer Remote Playlist • optional beta.7 compatibility patch

The module works with stock YamaPlayer. Apply this patch for immediate updates to an open playlist view, hidden empty remote slots, and retention of empty playlist components during world builds.

Install the official YamaPlayer 2.0.0-beta.7 from its distributor first.
https://github.com/koorimizuw/YamaPlayer
The editable package must be located at Packages/net.kwxxw.yama-stream in your Unity project. The patch contains incremental edits to four files.

In Unity, open the Remote Playlist setup window and choose “Check Yama compatibility patch”. Review the file list and choose “Back up and apply”.

Alternatively, extract the companion folder, close the Editor, and run from that folder in Windows PowerShell 5.1 or PowerShell 7:

  .\Apply-YamaPatch.ps1 -ProjectPath 'D:\MyWorld'
  .\Apply-YamaPatch.ps1 -ProjectPath 'D:\MyWorld' -Apply

The first command previews changes. Both interfaces check the installed version and each original file's SHA-256, then verify the reconstructed output. Existing patched files are skipped. Local edits or unexpected versions stop the operation. Before changing anything, the installer backs up each affected original under Backups/ArksRTYamaPatch/<run-id> in the project. To undo the patch, close Unity and copy those backed-up files into Packages/net.kwxxw.yama-stream, keeping their relative paths. Recheck compatibility after changing the installed YamaPlayer version.
