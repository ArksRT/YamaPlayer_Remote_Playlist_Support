# YamaPlayer_Remote_Playlist_Support backend protocol

The module reads a text snapshot when the client starts or the user requests a refresh. Selecting a track opens a fixed media URL for that track. A static text host and a simple media endpoint are sufficient. They may use different domains.

## Configure two public URLs

Open **Module Manager → YamaPlayer_Remote_Playlist_Support → Settings** on the target player. Use public HTTPS addresses that visitors can access anonymously.

| Setting | Example | Purpose |
| --- | --- | --- |
| Playlist URL (`listUrl`) | `https://radio.example.org/playlist.txt` | Return the complete current snapshot as UTF-8 plain text. A static raw-file URL works. |
| Stream URL prefix (`dlinkBase`) | `https://media.example.org/play?id=` | The editor appends each positive decimal ID literally. A path prefix such as `https://media.example.org/tracks/` also works. |

The editor bakes these values and the chosen capacity into the world. The loader does not configure credentials, cookies or custom request headers.

## Text response

Return HTTP `200` and UTF-8 text. Use `Content-Type: text/plain; charset=utf-8`. Each data line contains a playlist name, global track ID and title, separated by the first two `|` characters. [Download the example](playlist.txt)

```text
# 示例歌单
晨间电台|1|开场曲
夜间电台|3|月光
晨间电台|2|现场版 | 安可
```

| Field | Accepted values |
| --- | --- |
| Playlist name | Required and case-sensitive. The name cannot contain a pipe or a newline. A leading `#` makes the line a comment. |
| Global ID | An ASCII decimal integer in the range 1–2147483647. Supply only IDs present in the published world's shared URL pool. |
| Track title | Everything after the second pipe through the end of the line. Titles may be empty or contain `|` and `#`. |

The parser trims whitespace at the edges of fields. LF, CRLF, CR and an initial UTF-8 BOM are supported. Blank lines and lines whose first non-whitespace character is `#` are ignored. There is no header or required version or timestamp field.

A name's first appearance determines its playlist slot. Within that slot, tracks retain their order in the text even when other playlists are interleaved. In the example, 晨间电台 contains IDs 1 and 2, and 夜间电台 contains ID 3. ID 2's title is `现场版 | 安可`. Repeated IDs and duplicate lines are allowed.

## Media response and capacity

By default the editor creates 16 playlist slots and a shared pool of 16 × 512 = 8192 URLs, numbered from 1. One playlist may include more than 512 tracks. An ID selects the same fixed URL in every playlist. A custom loader maps an ID using `globalDlinkUrls[id - max(1, globalDlinkStart)]`.

For example, a request for `/play?id=3` should respond with a media stream or media playlist supported by the selected YamaPlayer video backend. A redirect can be used if that backend follows it. The player receives the baked URL directly and does not parse JSON, HTML or a text response containing a second URL. An unknown ID can return HTTP `404`.

Publish playable media first, then replace the complete text snapshot. Editing the snapshot or changing what an existing ID plays takes effect on the next client refresh. Changing the baked URLs or extending the pool requires republishing the world. HTTP and CDN caching can delay when clients see changes.

## Refresh and error handling

| Situation | Client behavior |
| --- | --- |
| Startup | Clears the managed placeholders and attempts one download. The footer button and the Udon events `Refresh` and `_Refresh` can request another one. |
| Download in progress or manual refresh inside the cooldown | Skips the new request. The default cooldown is 5 seconds from the last request start. |
| Download error or nonempty text whose data lines are all malformed | Reports an error and keeps the previous successful track list. Return an HTTP error when the service is unavailable. |
| Both valid and malformed rows | Replaces the previous snapshot with the parseable rows. Managed playlists missing from the new snapshot are cleared. |
| Successful empty, whitespace-only or comment-only text | Clears all managed playlists. |
| More distinct names than slots | The first configured number of distinct names from parseable rows receive slots. |
| Syntactically valid ID outside the URL pool | Its name still claims a slot, but the row contributes no track. An all-out-of-pool snapshot can succeed with zero tracks. |

For an acceptance check, configure 2 slots with 2 URLs each. Serve the example and confirm the playlist order, the title with a pipe and requests for IDs 1, 2 and 3. Serve a file containing only `# empty` and refresh to clear both lists. Restore the example and refresh to bring back the tracks.
