# YamaPlayer_Remote_Playlist_Support

为 VRChat 世界的 YamaPlayer 添加在线歌单。访客可在播放器的原生歌单页浏览曲目并刷新。世界作者只需更新托管的文本，就能在已发布的容量内换曲、改名或调整顺序。

## 安装

1. 在 VRChat Worlds 工程中安装 YamaPlayer `net.kwxxw.yama-stream` `2.0.0-beta.7`，将播放器预制体放入场景。
2. 从发行页下载 `.unitypackage` 并导入 Unity。[下载最新版本](https://github.com/ArksRT/YamaPlayer_Remote_Playlist_Support/releases/latest)
3. 在目标播放器的 **Module Manager → 可用模块** 中找到 **YamaPlayer_Remote_Playlist_Support**，点击 **添加**。在已安装模块旁点 **设置 → 打开在线歌单设置…**。
4. 填写「远程歌单地址」和「播放链接前缀」，点击 **测试歌单地址** 检查歌单数量及最大编号，再 **应用设置** 并保存场景。默认配置为 16 个歌单和 8192 个全局曲目编号。需要调整时可展开「容量与播放后端」。
5. 若希望正在浏览的曲目页随刷新立即更新并隐藏空歌单，在模块设置中打开 **检查 Yama 兼容补丁…**，查看 beta.7 的兼容性及变更后应用。[补丁说明](Assets/Serif/Superior/Gimmick/RemotePlaylist/Docs/YamaStream_Patch.md)

## 提供自己的歌单和媒体

本项目发布 Unity 客户端。歌单和媒体由世界作者托管，可以分别放在不同站点。

- 将示例保存为可匿名访问的 UTF-8 纯文本，例如 `https://radio.example.org/playlist.txt`。一行一首，格式为 `歌单名|全局编号|标题`。[示例歌单](examples/playlist.txt)
- 为编号提供稳定的播放地址。例如设置前缀 `https://media.example.org/play?id=`，编号 3 将打开 `https://media.example.org/play?id=3`。具体的媒体响应、排序和容量规则见协议。[第三方后端规范](docs/backend-protocol.zh-CN.md)

客户端启动时读取歌单，访客可用歌单列表底部的按钮刷新。下载失败会保留上次载入的曲目，成功返回空清单会清空受管理的歌单。更换清单地址、播放链接前缀或容量后，需要重新发布世界。

## 管理已有场景

- 已有独立 Loader 的场景可从 **ArksRT → 播放器 → 打开管理…** 选中目标播放器，点击 **将现有配置移入模块管理器**。迁移会沿用当前槽位、链接池、状态文字和刷新按钮。若已额外添加空模块，先在原生管理器中移除那个空实例。
- **检查、修复与卸载 → 按已保存设置修复** 可以补齐缺少的槽位、链接池与按钮绑定。启用、禁用和删除可在原生 Module Manager 中操作。
- 给已有按钮接入刷新时，选中按钮并打开 **ArksRT → 播放器 → 高级 → 把选中按钮接到刷新**。在播放器层级外的自定义 UI，可将按钮的 OnClick 指向目标 Loader 的 **Udon Behaviour → SendCustomEvent(string)**，参数填 `Refresh`。

[项目仓库](https://github.com/ArksRT/YamaPlayer_Remote_Playlist_Support) · [English installation guide](Assets/Serif/Superior/Gimmick/RemotePlaylist/README.md)
