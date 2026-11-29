# YamaPlayer_Remote_Playlist_Support 后端协议

这个模块提供 Unity 客户端。世界作者可以用静态文件提供歌单，并用自己的媒体服务器提供播放地址。客户端启动或用户点击「刷新在线歌单」时读取完整清单。用户点播时，YamaPlayer 打开该曲目编号对应的固定播放地址。

## 在 Unity 中约定两个地址

在目标播放器的 **Module Manager → YamaPlayer_Remote_Playlist_Support → 设置** 填写地址并应用。下面的域名是占位示例。

| 配置项 | 示例 | 客户端用途 |
| --- | --- | --- |
| 远程歌单地址 `listUrl` | `https://radio.example.org/playlist.txt` | 下载一份包含所有歌单的文本快照。可以使用能匿名读取原文的静态托管地址。 |
| 播放地址前缀 `dlinkBase` | `https://media.example.org/play?id=` | 编辑器直接把十进制编号附加到前缀，得到 `https://media.example.org/play?id=3` 等固定地址。也支持形如 `https://media.example.org/tracks/` 的路径前缀。 |

这两个地址可以属于不同站点。部署时使用能从用户设备访问的 HTTPS 地址。客户端没有登录、Cookie 设置或自定义认证请求头的配置。容量、地址前缀和清单地址都会随世界发布。

## 歌单文本

清单地址响应 HTTP `200` 和 UTF-8 纯文本，推荐 `Content-Type: text/plain; charset=utf-8`。每行一首曲目。仓库附有可直接托管的示例。[下载 playlist.txt](../examples/playlist.txt)

```text
# 示例歌单
晨间电台|1|开场曲
夜间电台|3|月光
晨间电台|2|现场版 | 安可
```

| 字段 | 规则 |
| --- | --- |
| 歌单名 | 必填。按区分大小写的完整名称分组。以 `#` 开头的行是注释，歌单名中不能含 `|` 或换行。 |
| 全局曲目 ID | 由 ASCII 数字组成的正整数，最大可解析值为 `2147483647`。正常发布时应落在该世界已生成的链接池范围内。 |
| 标题 | 取第二个 `|` 后的整段文本，可为空，也可以含 `|` 和 `#`。标题须在同一行。 |

字段两端的空白会被去除。LF、CRLF 和 CR 均可用；文件开头可有一个 UTF-8 BOM。空行和去除前导空白后以 `#` 开头的整行会被跳过。文本没有必需的表头、版本号、时间戳或转义规则。

上例会依次生成「晨间电台」和「夜间电台」。「晨间电台」的第一首指向 `play?id=1`，第二首指向 `play?id=2`，标题完整保留为「现场版 | 安可」。组间顺序取决于名称首次出现的位置，组内顺序取决于该名称各行在文本中的顺序。相同 ID 可被多个歌单引用；重复行会生成重复曲目。

## 曲目编号和播放响应

默认配置为 16 个歌单槽位，每槽链接容量为 512，合计生成 8192 个固定 URL，编号从 1 到 8192。每一首曲目都从同一个全局池选取 URL。512 参与总容量计算，单个歌单可以引用超过 512 首曲目。生成器从 1 开始；直接配置 Loader 的集成按 `globalDlinkUrls[id - max(1, globalDlinkStart)]` 取值。

媒体服务器收到 `GET /play?id=3` 时，从自己的映射表找到 ID 3 的媒体，并返回所选 YamaPlayer 播放后端能直接读取的媒体或媒体清单。也可在播放后端支持时用 HTTP 重定向到兼容的媒体地址。客户端直接把固定 URL 交给播放器；它没有第二次解析 JSON、HTML 或响应体内字符串链接的步骤。未知 ID 可返回 HTTP `404`。世界作者配置每个槽的播放类型，例如 AVPro，歌单文本无需额外列。

先让每个新 ID 的播放端点可用，再一次性替换完整的 `playlist.txt`。在已发布的链接池内增加、调整、改名或删除曲目，下一次客户端刷新即可生效。要更换固定地址或扩大链接池，需重新生成世界配置并发布。各客户端分别取清单，服务端缓存策略会影响何时读到新版本。

## 刷新和错误行为

| 输入或事件 | 配置正常时的结果 |
| --- | --- |
| 客户端启动 | 先清空受此模块管理的占位歌单，再尝试下载一次。以后由刷新按钮或 Udon 事件 `Refresh` / `_Refresh` 触发。 |
| 已有请求进行中，或手动刷新过快 | 跳过这次请求。默认冷却为 5 秒，从上一次发起请求的时间计算。 |
| HTTP 下载失败，或非空文本中每一条数据行均无法解析 | 刷新状态报错，保留上一次成功载入的曲目。服务端暂时出错时应返回适当的非成功 HTTP 状态。 |
| 既有可解析数据行，也有格式错误的行 | 应用可解析行构成的新快照。未出现在新快照中的歌单会被清空。 |
| 空文件、仅空白或仅注释的成功响应 | 明确清空所有受管理的歌单。 |
| 名称数量超过配置槽位数 | 只使用最先出现的可解析行中的前 N 个不同名称。 |
| ID 语法正确但超出链接池 | 该行会参与歌单名称排序，但不会生成可播放曲目。若所有 ID 都越界，刷新可能显示成功并清空曲目。 |

服务端验收时，可先把槽位数设为 2、每槽容量设为 2，使用示例确认歌单顺序、标题中的竖线和三个实际播放请求。再将清单替换为一行 `# empty`，点击刷新应清空两个歌单；重新发布示例并刷新应恢复曲目。

## English quick reference

Serve a public UTF-8 plain-text snapshot at the configured list URL. Each data line is `playlist name|global ID|track title`. The first two pipe characters delimit the fields. The rest of the line is the title. Blank lines and whole-line `#` comments are ignored. Names are case-sensitive. The first occurrence of a name determines its slot. Within a playlist, tracks retain their source order.

Configure a second, fixed media URL prefix in Unity. The editor appends each decimal ID to that prefix. For example, ID 3 resolves to `https://media.example.org/play?id=3`. Serve media accepted by the selected YamaPlayer backend at that URL. The default pool contains IDs 1 through 8192 shared across 16 playlist slots. Updating the snapshot or changing the media served by an existing ID works within the published pool.

Clients fetch once at startup and again on manual refresh. A successful empty or comment-only response clears the managed playlists. A failed download or a wholly malformed nonempty response retains the previous tracks. Lines with out-of-pool positive IDs still claim playlist names but produce no playable tracks.
