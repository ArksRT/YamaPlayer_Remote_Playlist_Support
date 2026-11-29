using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Networking;
using UdonSharpEditor;
using VRC.Udon;
using Yamadev.YamaStream;

namespace Serif.Gimmick.Editor
{
    /// <summary>One place to install, inspect and maintain the selected player's remote playlists.</summary>
    public class RemotePlaylistSetupWizard : EditorWindow
    {
        [SerializeField] private YamaPlayer _yama;
        [SerializeField] private string _listUrl = "";
        [SerializeField] private string _dlinkBase = "";
        [SerializeField] private int _playlistCount = RemotePlaylistEditorUtils.DefaultPlaylistSlots;
        [SerializeField] private int _maxSlots = RemotePlaylistEditorUtils.DefaultDlinksPerSlot;
        [SerializeField] private VideoPlayerType _playerType = VideoPlayerType.AVProVideoPlayer;
        [SerializeField] private Vector2 _scroll;
        [SerializeField] private bool _advanced;
        [SerializeField] private bool _maintenance;
        private YamaPlayer[] _yamas = new YamaPlayer[0];
        private RemotePlaylistLoader _loader;
        private int _loaderCount;
        private string _error;
        private string _message;
        private UnityWebRequest _preview;

        [MenuItem("ArksRT/播放器/打开管理…", false, 0)]
        public static void Open()
        {
            var window = GetWindow<RemotePlaylistSetupWizard>();
            window.titleContent = new GUIContent(RemotePlaylistLocalization.ProductName);
            window.minSize = new Vector2(560, 520);
            window.RefreshTargets(true);
            window.ReadSettings();
            window.Show();
        }

        private static string T(string chinese, string english) => RemotePlaylistLocalization.IsChinese ? chinese : english;
        private void OnEnable() { minSize = new Vector2(560, 520); RefreshTargets(false); EditorApplication.hierarchyChanged += OnHierarchyChanged; }
        private void OnDisable()
        {
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;
            StopPreview();
        }

        private void StopPreview()
        {
            EditorApplication.update -= PollPreview;
            if (_preview == null) return;
            if (!_preview.isDone) _preview.Abort();
            _preview.Dispose();
            _preview = null;
        }

        private void StartPreview()
        {
            StopPreview();
            _error = null;
            _message = T("正在读取远程歌单…", "Reading the remote playlist…");
            try
            {
                _preview = UnityWebRequest.Get(_listUrl.Trim());
                _preview.timeout = 15;
                _preview.SendWebRequest();
                EditorApplication.update += PollPreview;
            }
            catch (Exception ex) { _error = ex.Message; _message = null; StopPreview(); }
        }

        private void PollPreview()
        {
            if (_preview == null || !_preview.isDone) return;
            try
            {
                if (_preview.result != UnityWebRequest.Result.Success)
                    throw new InvalidOperationException(T("下载失败，请检查地址及服务器。", "Download failed. Check the URL and server. ") + _preview.error);
                if (!RemotePlaylistEditorUtils.TryParseRemotePlaylistInfos(_preview.downloadHandler.text, out var lists, out var error))
                    throw new InvalidOperationException(T("未找到有效的「歌单名|序号|标题」记录。", "No valid name|id|title records were found. ") + error);
                int largest = 0;
                foreach (var list in lists) largest = Mathf.Max(largest, list.maxIndex);
                _message = T("已读取歌单数 ", "Playlists found: ") + lists.Count + T("，最大链接编号 ", ". Highest stream ID: ") + largest;
                if (RemotePlaylistEditorUtils.TryGetPoolSize(_playlistCount, _maxSlots, out int capacity) &&
                    (largest > capacity || lists.Count > _playlistCount))
                    _message += T("。当前容量不足，可在高级设置中调整。", ". Some entries exceed the selected capacity.");
            }
            catch (Exception ex) { _error = ex.Message; _message = null; }
            finally { StopPreview(); Repaint(); }
        }
        private void OnHierarchyChanged() { RefreshTargets(false); Repaint(); }

        private void RefreshTargets(bool followSelection)
        {
            _yamas = RemotePlaylistEditorUtils.FindYamaPlayers() ?? new YamaPlayer[0];
            YamaPlayer next = _yama;
            if (followSelection && Selection.activeGameObject != null)
            {
                var selected = Selection.activeGameObject.GetComponentInParent<YamaPlayer>();
                var selectedLoader = Selection.activeGameObject.GetComponentInParent<RemotePlaylistLoader>();
                if (selected == null && selectedLoader != null && selectedLoader.controller != null)
                    selected = selectedLoader.controller.GetComponentInParent<YamaPlayer>();
                if (selected != null) next = selected;
            }
            if (next == null && _yamas.Length == 1) next = _yamas[0];
            bool changed = next != _yama;
            _yama = next;
            var previous = _loader;
            ResolveLoader();
            if (changed || previous != _loader) ReadSettings();
        }

        private void ResolveLoader()
        {
            var loaders = RemotePlaylistEditorUtils.FindLoadersFor(_yama);
            _loaderCount = loaders.Length;
            _loader = loaders.Length == 1 ? loaders[0] : null;
        }

        private void ReadSettings()
        {
            StopPreview();
            ResolveLoader();
            _error = null; _message = null;
            if (_loader == null)
            {
                _listUrl = ""; _dlinkBase = "";
                _playlistCount = RemotePlaylistEditorUtils.DefaultPlaylistSlots;
                _maxSlots = RemotePlaylistEditorUtils.DefaultDlinksPerSlot;
                _playerType = VideoPlayerType.AVProVideoPlayer;
                return;
            }
            _listUrl = _loader.listUrl != null ? _loader.listUrl.Get() : "";
            _dlinkBase = _loader.dlinkBase;
            _playlistCount = Mathf.Max(1, _loader.playlistSlotCount);
            _maxSlots = Mathf.Max(1, _loader.dlinksPerSlot);
            if (_loader.slots != null)
                foreach (var slot in _loader.slots)
                    if (slot != null) { _playerType = slot.playerType; break; }
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(RemotePlaylistLocalization.ProductName, EditorStyles.boldLabel);
                int language = GUILayout.Toolbar(RemotePlaylistLocalization.IsChinese ? 0 : 1, new[] { "中文", "English" }, GUILayout.Width(150));
                RemotePlaylistLocalization.IsChinese = language == 0;
            }
            bool unavailable = EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating;
            if (unavailable) EditorGUILayout.HelpBox(T("请等待编译完成并退出运行模式后修改。", "Wait for compilation and exit Play Mode before editing."), MessageType.Info);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            using (new EditorGUI.DisabledScope(unavailable))
            {
                DrawTarget();
                EditorGUILayout.Space(12);
                DrawSettings();
                EditorGUILayout.Space(12);
                DrawActions();
            }
            if (!string.IsNullOrEmpty(_error)) EditorGUILayout.HelpBox(_error, MessageType.Error);
            if (!string.IsNullOrEmpty(_message)) EditorGUILayout.HelpBox(_message, MessageType.Info);
            EditorGUILayout.EndScrollView();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(T("使用说明", "Documentation"))) RemotePlaylistEditorUtils.OpenDoc(RemotePlaylistLocalization.IsChinese);
                GUILayout.FlexibleSpace();
                GUILayout.Label(T("应用后检查并保存场景，再发布世界", "Check and save the scene, then publish the world"), EditorStyles.miniLabel);
            }
            EditorGUILayout.Space(6);
        }

        private void DrawTarget()
        {
            EditorGUILayout.LabelField(T("1 · 选择播放器", "1 · Choose a player"), EditorStyles.boldLabel);
            string[] names = new string[_yamas.Length + 1]; names[0] = T("请选择…", "Select…");
            int selected = 0;
            for (int i = 0; i < _yamas.Length; i++)
            {
                names[i + 1] = PathOf(_yamas[i].transform);
                if (_yamas[i] == _yama) selected = i + 1;
            }
            int next = EditorGUILayout.Popup(T("目标播放器", "Target player"), selected, names);
            if (next != selected) { _yama = next == 0 ? null : _yamas[next - 1]; ReadSettings(); }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(T("刷新列表", "Refresh list"))) RefreshTargets(true);
                using (new EditorGUI.DisabledScope(_yama == null))
                {
                    if (GUILayout.Button(T("定位播放器", "Locate player"))) { Selection.activeGameObject = _yama.gameObject; EditorGUIUtility.PingObject(_yama); }
                    if (GUILayout.Button(T("读取当前设置", "Reload settings"))) ReadSettings();
                }
            }
            if (_yama == null)
            {
                EditorGUILayout.HelpBox(T("先将 YamaPlayer 放入场景，再选择要管理的播放器。", "Add a YamaPlayer to the scene, then select it here."), MessageType.Warning);
                return;
            }
            bool controller = RemotePlaylistEditorUtils.FindController(_yama) != null;
            bool manager = RemotePlaylistEditorUtils.FindPlaylistManager(_yama) != null;
            bool moduleManager = RemotePlaylistModuleSetup.Manager(_yama) != null;
            if (!controller || !manager || !moduleManager)
                EditorGUILayout.HelpBox(T("请使用带有 Controller、PlaylistManager 和 ModuleManager 的 YamaPlayer 预制体。", "Use a YamaPlayer prefab with its Controller, PlaylistManager and ModuleManager."), MessageType.Error);
            if (!RemotePlaylistEditorUtils.HasRebuildTracksPatch())
                EditorGUILayout.HelpBox(T("当前 Yama 缺少动态歌单补丁。完整的列表过滤和即时刷新需要补丁。", "The full playlist filtering and live UI refresh require the beta.7 playlist patch."), MessageType.Warning);
            if (GUILayout.Button(T("检查 Yama 兼容补丁…", "Check Yama compatibility patch…")))
                Run(RemotePlaylistPatchInstaller.Inspect);
            if (_loaderCount > 1)
                EditorGUILayout.HelpBox(T("此播放器关联多个在线歌单组件，请先整理重复组件，再应用。", "Multiple loaders target this player. Resolve duplicates before applying."), MessageType.Error);
            else if (_loader == null)
                EditorGUILayout.HelpBox(T("尚未安装在线歌单。填写下方设置后即可安装。", "Remote playlists are not installed. Configure the settings below to install."), MessageType.Info);
            else
            {
                if (!RemotePlaylistModuleSetup.Installed(_loader))
                {
                    EditorGUILayout.HelpBox(T("检测到旧版场景安装。迁移会保留歌单地址、链接池、槽位和按钮引用。", "A legacy installation was found. Migration preserves URLs, the baked pool, slots and button references."), MessageType.Info);
                    if (GUILayout.Button(T("将现有配置移入模块管理器", "Move existing configuration into Module Manager"))) Run(() =>
                    {
                        Undo.IncrementCurrentGroup();
                        int group = Undo.GetCurrentGroup();
                        try
                        {
                            RemotePlaylistModuleSetup.Adopt(_yama, _loader);
                            RemotePlaylistEditorUtils.EnsurePlaylistListRefreshButtons(_yama, UdonSharpEditorUtility.GetBackingUdonBehaviour(_loader), _loader);
                            EditorSceneManager.MarkSceneDirty(_yama.gameObject.scene);
                            Undo.CollapseUndoOperations(group);
                        }
                        catch { Undo.RevertAllDownToGroup(group); throw; }
                        return T("已迁移。请保存场景。", "Migration complete. Save the scene.");
                    });
                }
                int pool = _loader.globalDlinkUrls == null ? 0 : _loader.globalDlinkUrls.Length;
                int slots = _loader.slots == null ? 0 : _loader.slots.Length;
                int expected;
                bool validPool = RemotePlaylistEditorUtils.TryGetPoolSize(_loader.playlistSlotCount, _loader.dlinksPerSlot, out expected) && pool == expected;
                bool validSlots = slots == _loader.playlistSlotCount;
                if (_loader.slots != null) foreach (var slot in _loader.slots) if (slot == null || (slot.playlistObject == null && slot.targetPlaylist == null)) validSlots = false;
                EditorGUILayout.HelpBox(T("已安装：", "Installed: ") + slots + T(" 个歌单槽位，", " playlist slots, ") + pool + T(" 个预设链接。", " baked links.") +
                    (validPool && validSlots ? "" : T("\n槽位或链接池不完整，可使用下方修复。", "\nSlots or the URL pool need repair.")), validPool && validSlots ? MessageType.Info : MessageType.Warning);
            }
        }

        private void DrawSettings()
        {
            EditorGUILayout.LabelField(T("2 · 设置歌单与容量", "2 · Configure playlists and capacity"), EditorStyles.boldLabel);
            _listUrl = EditorGUILayout.TextField(T("远程歌单地址", "Playlist URL"), _listUrl);
            _dlinkBase = EditorGUILayout.TextField(T("播放链接前缀", "Stream URL prefix"), _dlinkBase);
            using (new EditorGUI.DisabledScope(!HttpUrl(_listUrl) || _preview != null))
                if (GUILayout.Button(T("测试歌单地址", "Test playlist URL"))) StartPreview();
            _advanced = EditorGUILayout.Foldout(_advanced, T("容量与播放后端", "Capacity and video backend"), true);
            if (_advanced)
            {
                _playlistCount = Mathf.Max(1, EditorGUILayout.IntField(T("歌单槽位数", "Playlist slots"), _playlistCount));
                _maxSlots = Mathf.Max(1, EditorGUILayout.IntField(T("每槽链接容量", "Links per slot"), _maxSlots));
                int total;
                if (RemotePlaylistEditorUtils.TryGetPoolSize(_playlistCount, _maxSlots, out total))
                {
                    EditorGUILayout.LabelField(T("链接总容量", "Total URL capacity"), _playlistCount + " × " + _maxSlots + " = " + total);
                    if (total > RemotePlaylistEditorUtils.WarnLargeGlobalDlinks) EditorGUILayout.HelpBox(RemotePlaylistLocalization.L("cfg.warnLarge"), MessageType.Warning);
                }
                else EditorGUILayout.HelpBox(RemotePlaylistLocalization.L("cfg.overflow"), MessageType.Error);
                EditorGUILayout.HelpBox(T("在网站更新歌单后，可在世界中点击刷新。修改这里的地址或容量后需要重新发布世界。", "Refresh the playlist in the world after updating your website. Publish the world again after changing these URLs or capacity."), MessageType.None);
                _playerType = (VideoPlayerType)EditorGUILayout.EnumPopup(T("播放后端", "Video player type"), _playerType);
                EditorGUILayout.HelpBox(RemotePlaylistLocalization.L("cfg.format") + "\n" + RemotePlaylistLocalization.L("cfg.dlinkRangeHint"), MessageType.None);
            }
        }

        private void DrawActions()
        {
            EditorGUILayout.LabelField(T("3 · 应用与维护", "3 · Apply and maintain"), EditorStyles.boldLabel);
            string problem = ValidationProblem();
            if (!string.IsNullOrEmpty(problem)) EditorGUILayout.HelpBox(problem, MessageType.Warning);
            using (new EditorGUI.DisabledScope(!string.IsNullOrEmpty(problem)))
                if (GUILayout.Button(_loader == null ? T("安装在线歌单", "Install remote playlists") : T("应用设置", "Apply settings"), GUILayout.Height(32))) RunApply();
            _maintenance = EditorGUILayout.Foldout(_maintenance, T("检查、修复与卸载", "Inspect, repair and remove"), true);
            if (!_maintenance) return;
            using (new EditorGUI.DisabledScope(_loader == null))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(T("定位在线组件", "Locate loader"))) { Selection.activeGameObject = _loader.gameObject; EditorGUIUtility.PingObject(_loader); }
                if (GUILayout.Button(T("按已保存设置修复", "Repair saved setup"))) RunRepair();
            }
            EditorGUILayout.LabelField(T("修复使用组件中已保存的地址与容量；填写的新设置需先点击应用。", "Repair uses the loader's saved URLs and capacity. Apply edited settings separately."), EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUI.DisabledScope(_yama == null || _loaderCount > 1))
                if (GUILayout.Button(T("卸载所选播放器的在线歌单…", "Remove remote playlists from this player…"))) RunUninstall();
        }

        private string ValidationProblem()
        {
            if (_yama == null) return T("请选择播放器。", "Choose a player.");
            if (_loaderCount > 1) return T("请先整理重复的在线组件。", "Resolve duplicate loaders first.");
            if (RemotePlaylistEditorUtils.FindController(_yama) == null || RemotePlaylistEditorUtils.FindPlaylistManager(_yama) == null || RemotePlaylistModuleSetup.Manager(_yama) == null)
                return T("播放器依赖不完整。", "Player dependencies are incomplete.");
            if (!HttpUrl(_listUrl)) return T("请填写完整的 HTTP(S) 远程歌单地址。", "Enter a complete HTTP(S) playlist URL.");
            if (!HttpUrl((_dlinkBase ?? "").Trim() + "1")) return T("请填写有效的 Dlink 地址前缀。", "Enter a valid Dlink base URL.");
            int total;
            if (!RemotePlaylistEditorUtils.TryGetPoolSize(_playlistCount, _maxSlots, out total)) return RemotePlaylistLocalization.L("cfg.overflow");
            return null;
        }

        private void RunApply()
        {
            _error = ValidationProblem(); if (_error != null) return;
            int total; RemotePlaylistEditorUtils.TryGetPoolSize(_playlistCount, _maxSlots, out total);
            if (_loader != null && _playlistCount < _loader.playlistSlotCount && !EditorUtility.DisplayDialog(T("缩小歌单容量", "Reduce playlist capacity"), RemotePlaylistLocalization.L("cap.shrinkConfirm"), T("继续", "Continue"), T("取消", "Cancel"))) return;
            if (total > RemotePlaylistEditorUtils.WarnLargeGlobalDlinks && !EditorUtility.DisplayDialog(T("较大的链接容量", "Large URL capacity"), RemotePlaylistLocalization.L("cfg.warnLargeConfirm") + "\n" + total, T("继续", "Continue"), T("取消", "Cancel"))) return;
            Run(() => {
                RemotePlaylistEditorUtils.EnsureTemplatePrefab();
                string error;
                var loader = RemotePlaylistEditorUtils.Install(_yama, _listUrl.Trim(), _dlinkBase.Trim(), _playlistCount, _maxSlots, _playerType, null, out error);
                if (loader == null) throw new InvalidOperationException(error);
                EditorSceneManager.MarkSceneDirty(_yama.gameObject.scene);
                ResolveLoader();
                return T("已应用在线歌单设置。检查播放器与刷新按钮，保存场景后重新发布世界。", "Playlist settings applied. Check the player and refresh button, save the scene, then publish the world.");
            });
        }

        private void RunRepair()
        {
            if (_loader == null || _yama == null) return;
            Run(() => {
                string error;
                if (!HttpUrl(_loader.listUrl == null ? "" : _loader.listUrl.Get()) || !HttpUrl((_loader.dlinkBase ?? "") + "1"))
                    throw new InvalidOperationException(T("已保存的链接无效，请先修正并应用设置。", "Saved URLs are invalid. Correct and apply settings first."));
                if (!RemotePlaylistEditorUtils.ApplyCapacity(_loader, Mathf.Max(1, _loader.playlistSlotCount), Mathf.Max(1, _loader.dlinksPerSlot), out error)) throw new InvalidOperationException(error);
                int wired = _loader.GetComponentsInChildren<RemotePlaylistFooterMount>(true).Length;
                EditorSceneManager.MarkSceneDirty(_yama.gameObject.scene);
                return T("已按保存的配置重建槽位和链接池，修复刷新按钮：", "Rebuilt saved slots and URLs. Refresh buttons repaired: ") + wired;
            });
        }

        private void RunUninstall()
        {
            if (_yama == null) return;
            if (!EditorUtility.DisplayDialog(T("卸载在线歌单", "Remove remote playlists"), PathOf(_yama.transform) + "\n" + T("移除此播放器的在线组件、占位歌单和刷新按钮。", "Remove this player's remote loader, placeholder playlists and refresh buttons."), T("卸载", "Remove"), T("取消", "Cancel"))) return;
            Run(() => {
                string message;
                bool removed = RemotePlaylistEditorUtils.Uninstall(_yama, out message);
                EditorSceneManager.MarkSceneDirty(_yama.gameObject.scene);
                ResolveLoader();
                return removed ? T("已卸载所选播放器的在线歌单，可通过 Undo 撤销。", "Removed this player's remote playlists. Undo is available.") : T("没有需要卸载的在线组件。", "No remote playlist installation found.");
            });
        }

        private void Run(Func<string> action)
        {
            _error = null; _message = null;
            try { _message = action(); }
            catch (Exception error) { _error = error.Message; Debug.LogException(error); }
            Repaint();
        }

        private static bool HttpUrl(string text)
        {
            Uri uri;
            return Uri.TryCreate((text ?? "").Trim(), UriKind.Absolute, out uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) && !string.IsNullOrEmpty(uri.Host);
        }
        private static string PathOf(Transform value)
        {
            if (value == null) return "—";
            string path = value.name;
            while (value.parent != null) { value = value.parent; path = value.name + "/" + path; }
            return path;
        }
    }
}
