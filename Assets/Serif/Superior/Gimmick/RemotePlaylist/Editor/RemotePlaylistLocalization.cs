using UnityEditor;

namespace Serif.Gimmick.Editor
{
    public static class RemotePlaylistLocalization
    {
        public const string ProductName = "YamaPlayer_Remote_Playlist_Support";
        public const string PrefLang = "YamaRemotePlaylist.Lang";

        public static bool IsChinese
        {
            get => EditorPrefs.GetString(PrefLang, "zh") != "en";
            set => EditorPrefs.SetString(PrefLang, value ? "zh" : "en");
        }

        public static string L(string key)
        {
            if (IsChinese)
            {
                switch (key)
                {
                    case "window.title": return ProductName + " 安装向导";
                    case "btn.prev": return "上一步";
                    case "btn.next": return "下一步";
                    case "btn.finish": return "完成";
                    case "btn.cancel": return "关闭";
                    case "btn.apply": return "执行安装";
                    case "btn.uninstall": return "反安装 / 移除";
                    case "step.0": return "欢迎 / 依赖检查";
                    case "step.1": return "选择 YamaPlayer";
                    case "step.2": return "配置远程列表";
                    case "step.3": return "占位播单说明";
                    case "step.4": return "安装并接线";
                    case "step.5": return "完成";
                    case "welcome.body":
                        return "本向导将 " + ProductName + " 接到场景中的 YamaPlayer。\n\n" +
                               "远程 txt：钢琴|1|钢琴曲1\n" +
                               "播单显示名来自第一列；槽位按名字首次出现顺序。\n" +
                               "本页可反安装。";
                    case "dep.yama.ok": return "已找到 YamaPlayer";
                    case "dep.yama.fail": return "场景中未找到 YamaPlayer。";
                    case "dep.patch.ok": return "已检测到 Playlist.RebuildTracks 补丁";
                    case "dep.patch.fail": return "未检测到 Playlist.RebuildTracks。";
                    case "dep.manager.ok": return "已找到 PlaylistManager";
                    case "dep.manager.fail": return "未找到 PlaylistManager。";
                    case "select.yama": return "选择 YamaPlayer 实例";
                    case "select.none": return "（无）";
                    case "cfg.listUrl": return "列表 URL（listUrl）";
                    case "cfg.dlinkBase": return "Dlink 基址（如 https://media.example.org/play?id=）";
                    case "cfg.playlistCount": return "预烘焙歌单槽位数（无上限，默认 16）";
                    case "cfg.maxSlots": return "每槽 dlink 容量（无上限，默认 512）";
                    case "cfg.totalDlinks": return "总预烘焙 dlink 数";
                    case "cfg.overflow": return "槽位数 × 每槽容量超出 int 上限，请减小数值。";
                    case "cfg.warnLarge":
                        return "总 dlink 池较大，会增加世界体积与烘焙时间。无数量上限，请自行权衡。";
                    case "cfg.warnLargeConfirm": return "总 dlink 池较大，继续将显著增加世界体积与烘焙时间。确定？";
                    case "err.capacity": return "槽位数与每槽容量必须 ≥ 1。";
                    case "cfg.dlinkRangeHint":
                        return "固定容量：总 dlink = 槽位数 × 每槽容量（例 16×512=8192）。\n" +
                               "数量无硬上限，由你填写。与远程 txt 内容无关，安装/更改时写死。\n" +
                               "运行时 Refresh 只更新：播单名 + 全局 dlink id 对应 title。\n" +
                               "txt：播单名|全局dlinkId|标题；空歌单不显示。";
                    case "cap.window.title": return "更改 Playlist Slot Count / Per Slot";
                    case "cap.loader": return "Loader";
                    case "cap.slotCount": return "Playlist Slot Count（歌单槽位数）";
                    case "cap.perSlot": return "Per Slot（每槽 dlink 数）";
                    case "cap.current": return "当前容量";
                    case "cap.total": return "更改后总 dlink";
                    case "cap.apply": return "应用并重烘焙";
                    case "cap.hint":
                        return "无数量上限。更改会增删 Slot_* / _YRP_* 并重烘焙全局 dlink 池。\n" +
                               "运行时不能超过已烘焙槽位；改完后需重新 Build 上传世界。";
                    case "cap.noLoader": return "场景中没有 RemotePlaylistLoader，请先运行安装向导。";
                    case "cap.done": return "已更新槽位数与每槽容量，并重烘焙 dlink 池。";
                    case "cap.fail": return "更改容量失败。";
                    case "cap.shrinkConfirm": return "将减少歌单槽位并删除多余的 Slot_* / _YRP_*。确定？";
                    case "cfg.parent": return "RemotePlaylist 父物体（可选）";
                    case "cfg.playerType": return "默认播放器类型";
                    case "cfg.format": return "txt：播单名|全局dlinkId|标题  例 钢琴|1|钢琴曲1";
                    case "err.listUrl": return "请填写有效 listUrl。";
                    case "err.dlinkBase": return "请填写 dlinkBase。";
                    case "err.yama": return "请先选择 YamaPlayer。";
                    case "err.manager": return "没有 PlaylistManager。";
                    case "step3.body":
                        return "安装创建固定数量占位 _YRP_1…N 与全量 dlink 池（N×M）。\n显示名与 title 由远程 txt 在运行时填充；容量不随远程变化。";
                    case "step4.body": return "创建/更新 YamaPlayerRemotePlaylist 并接线。";
                    case "step5.ok": return "安装完成。";
                    case "step5.summary": return "摘要";
                    case "step5.hint":
                        return "【空歌单】0 曲目的播单与占位符不显示在列表中。\n" +
                               "【刷新】歌单列表底部已有「刷新在线歌单」；也可菜单 Add Refresh Button To Playlist List。\n" +
                               "自定义 Button：Wire Selected Button → Refresh（OnClick 不会列出 Udon Refresh）。\n" +
                               "冷却默认 5 秒。";
                    case "step5.openZh": return "打开中文说明";
                    case "step5.openEn": return "打开英文说明";
                    case "install.done": return "安装成功。";
                    case "install.fail": return "安装失败。";
                    case "uninstall.confirm": return "删除 YamaPlayerRemotePlaylist 与 _YRP_*？";
                    case "uninstall.ok": return "反安装完成。";
                    case "uninstall.none": return "没有可移除内容。";
                    case "help.playlist": return "显示名 = txt 第一列，如 钢琴|1|曲目A。";
                    default: return key;
                }
            }

            switch (key)
            {
                case "window.title": return ProductName + " Setup";
                case "btn.prev": return "Back";
                case "btn.next": return "Next";
                case "btn.finish": return "Finish";
                case "btn.cancel": return "Close";
                case "btn.apply": return "Install";
                case "btn.uninstall": return "Uninstall / Remove";
                case "step.0": return "Welcome / Dependencies";
                case "step.1": return "Select YamaPlayer";
                case "step.2": return "Remote config";
                case "step.3": return "Placeholders";
                case "step.4": return "Install & wire";
                case "step.5": return "Done";
                case "welcome.body":
                    return "Set up " + ProductName + " for the selected player.\nFormat: name|index|title\nUninstall available on this page.";
                case "dep.yama.ok": return "YamaPlayer found";
                case "dep.yama.fail": return "No YamaPlayer in the scene.";
                case "dep.patch.ok": return "Playlist.RebuildTracks patch detected";
                case "dep.patch.fail": return "Playlist.RebuildTracks not found.";
                case "dep.manager.ok": return "PlaylistManager found";
                case "dep.manager.fail": return "PlaylistManager missing.";
                case "select.yama": return "YamaPlayer instance";
                case "select.none": return "(none)";
                case "cfg.listUrl": return "List URL";
                case "cfg.dlinkBase": return "Dlink base";
                case "cfg.playlistCount": return "Pre-baked playlist slots (no cap, default 16)";
                case "cfg.maxSlots": return "Dlinks per slot (no cap, default 512)";
                case "cfg.totalDlinks": return "Total pre-baked dlinks";
                case "cfg.overflow": return "slots × per-slot overflows int. Lower the values.";
                case "cfg.warnLarge":
                    return "Large dlink pool. World size and bake time will grow. No hard cap — choose deliberately.";
                case "cfg.warnLargeConfirm": return "Large dlink pool. Continuing will grow world size and bake time. Continue?";
                case "err.capacity": return "Slot count and per-slot must be ≥ 1.";
                case "cfg.dlinkRangeHint":
                    return "Fixed capacity: total dlinks = slots × per-slot (e.g. 16×512=8192).\n" +
                           "No hard cap; you choose N and M. Not derived from remote txt; baked on install/change.\n" +
                           "Runtime Refresh only updates playlist names + titles for global dlink ids.\n" +
                           "txt: name|globalDlinkId|title; empty playlists are hidden.";
                case "cap.window.title": return "Change Playlist Slot Count / Per Slot";
                case "cap.loader": return "Loader";
                case "cap.slotCount": return "Playlist Slot Count";
                case "cap.perSlot": return "Per Slot (dlinks)";
                case "cap.current": return "Current capacity";
                case "cap.total": return "New total dlinks";
                case "cap.apply": return "Apply and re-bake";
                case "cap.hint":
                    return "No quantity cap. Apply adds/removes Slot_* / _YRP_* and re-bakes the global dlink pool.\n" +
                           "Runtime cannot exceed baked slots; rebuild/upload the world after changing.";
                case "cap.noLoader": return "No RemotePlaylistLoader in scene. Run the setup wizard first.";
                case "cap.done": return "Updated slot count / per slot and re-baked the dlink pool.";
                case "cap.fail": return "Failed to change capacity.";
                case "cap.shrinkConfirm": return "This will remove extra Slot_* / _YRP_* placeholders. Continue?";
                case "cfg.parent": return "Parent (optional)";
                case "cfg.playerType": return "Default player type";
                case "cfg.format": return "txt: name|globalDlinkId|title  e.g. Piano|1|SongA";
                case "err.listUrl": return "Enter a valid listUrl.";
                case "err.dlinkBase": return "Enter dlinkBase.";
                case "err.yama": return "Select a YamaPlayer first.";
                case "err.manager": return "No PlaylistManager.";
                case "step3.body":
                    return "Creates fixed _YRP_1…N placeholders and a full dlink pool (N×M).\nNames/titles fill from remote txt at runtime; capacity does not follow remote size.";
                case "step4.body": return "Creates/updates YamaPlayerRemotePlaylist.";
                case "step5.ok": return "Installation complete.";
                case "step5.summary": return "Summary";
                case "step5.hint":
                    return "[Empty] Playlists with 0 tracks are hidden.\n" +
                           "[Refresh] Footer button on playlist list, or menu Add Refresh Button To Playlist List.\n" +
                           "Custom Button: Wire Selected Button → Refresh (OnClick will not list Udon Refresh).\n" +
                           "Cooldown 5s.";
                case "step5.openZh": return "Open Chinese docs";
                case "step5.openEn": return "Open English docs";
                case "install.done": return "Install succeeded.";
                case "install.fail": return "Install failed.";
                case "uninstall.confirm": return "Remove YamaPlayerRemotePlaylist and _YRP_*?";
                case "uninstall.ok": return "Uninstall finished.";
                case "uninstall.none": return "Nothing to uninstall.";
                case "help.playlist": return "Display names from txt column 1.";
                default: return key;
            }
        }
    }
}