# YamaPlayer_Remote_Playlist_Support

Add online playlists to the native YamaPlayer playlist browser in a VRChat world. Visitors can refresh the list. Authors can change tracks, names and order after publishing, within the world's configured capacity.

## Install

1. Install YamaPlayer `net.kwxxw.yama-stream` `2.0.0-beta.7` in a VRChat Worlds project and place a YamaPlayer prefab in the scene.
2. Download the `.unitypackage` from the release page and import it into Unity. [Download the latest release](https://github.com/ArksRT/YamaPlayer_Remote_Playlist_Support/releases/latest)
3. Open the target player's **Module Manager → Available modules**, choose **YamaPlayer_Remote_Playlist_Support** and select **Add**. Open the installed module's **Settings → Configure remote playlists…**.
4. Enter the **Playlist URL** and **Stream URL prefix**. Use **Test playlist URL** to inspect the number of playlists and highest ID, then **Apply settings** and save the scene. Defaults are 16 playlists and 8192 shared stream IDs. To change either value, expand **Capacity and video backend**.
5. For empty-playlist filtering and immediate updates to an open track view, choose **Check Yama compatibility patch…**. Review compatibility with beta.7 and the changes before applying. [Patch guide](Docs/YamaStream_Patch.md)

## Host a playlist

This repository ships the Unity client. World authors host the playlist and supply the media endpoints. The two URLs can use different domains.

- Serve the example as a public UTF-8 plain-text file, such as `https://radio.example.org/playlist.txt`. Each line describes one track as `playlist name|global ID|title`. [Example playlist](Docs/playlist.txt)
- Serve playable media at a fixed URL for each ID. With the prefix `https://media.example.org/play?id=`, ID 3 opens `https://media.example.org/play?id=3`. See the protocol for response types, ordering and capacity. [Backend protocol](Docs/RemotePlaylist_ServerGuide_en.md)

Clients read the list at startup and when visitors use the refresh button in the playlist footer. A download failure preserves the previous tracks. A successful empty list clears all managed playlists. Publish the world again after changing the list URL, stream prefix or capacity in Unity.

## Manage an existing world

- For an existing standalone loader, open **ArksRT → 播放器 → 打开管理…**, select its player and choose **Move existing configuration into Module Manager**. Its slots, URL pool, status labels and refresh bindings carry over. If you already added a second empty module, remove that empty instance first.
- **Inspect, repair and remove → Repair saved setup** restores missing slots, the URL pool and footer wiring. Use Module Manager to enable, disable or remove the module.
- For an existing button, select it and open **ArksRT → 播放器 → 高级 → 把选中按钮接到刷新**. For custom UI outside the player's hierarchy, bind OnClick to the target loader's **Udon Behaviour → SendCustomEvent(string)** and enter `Refresh`.

[Repository](https://github.com/ArksRT/YamaPlayer_Remote_Playlist_Support) · [中文安装指南](README_zh.md)
