using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;
using UdonSharpEditor;
using Yamadev.YamaStream;
using Yamadev.YamaStream.UI;

namespace Serif.Gimmick.Editor
{
    public static class RemotePlaylistEditorUtils
    {
        /// <summary>Default playlist placeholders (fixed capacity, not from remote).</summary>
        public const int DefaultPlaylistSlots = 16;
        /// <summary>Default dlinks-per-slot unit; total pool = slots × this (e.g. 16×512=8192).</summary>
        public const int DefaultDlinksPerSlot = 512;
        /// <summary>Warn (do not clamp) when total global pool exceeds this.</summary>
        public const int WarnLargeGlobalDlinks = 16384;
        public const string SlotPrefix = "Slot_";
        public const string PrefabDir = "Assets/Serif/Superior/Gimmick/RemotePlaylist/Prefabs";
        public const string PrefabPath = PrefabDir + "/YamaPlayerRemotePlaylist.prefab";
        public const string RootName = "YamaPlayerRemotePlaylist";
        /// <summary>Hierarchy placeholder under Playlists; display name comes from remote txt at runtime.</summary>
        public const string PlaceholderPrefix = "_YRP_";
        /// <summary>Footer button under playlist LoopScroll content (after recycle cells).</summary>
        public const string RefreshButtonName = "_YRP_RefreshPlaylists";

        public static bool HasRebuildTracksPatch()
        {
            var m = typeof(Playlist).GetMethod("RebuildTracks", BindingFlags.Instance | BindingFlags.Public);
            return m != null && typeof(Playlist).GetMethod("SetPlaylistName") != null;
        }

        public static YamaPlayer[] FindYamaPlayers()
        {
            return Object.FindObjectsByType<YamaPlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        public static Controller FindController(YamaPlayer yama)
        {
            if (yama == null) return null;
            return yama.GetComponentInChildren<Controller>(true);
        }

        public static PlaylistManager FindPlaylistManager(YamaPlayer yama)
        {
            if (yama == null) return null;
            return yama.GetComponentInChildren<PlaylistManager>(true);
        }

        public static string PlaceholderName(int oneBasedIndex) => PlaceholderPrefix + oneBasedIndex;

        public static string SlotName(int oneBasedIndex) => SlotPrefix + oneBasedIndex;

        /// <summary>Parse trailing 1-based index from names like Slot_12 / _YRP_3. Returns -1 if invalid.</summary>
        public static int ParseTrailingIndex(string name, string prefix)
        {
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(prefix)) return -1;
            if (!name.StartsWith(prefix)) return -1;
            int n;
            if (!int.TryParse(name.Substring(prefix.Length), out n) || n < 1) return -1;
            return n;
        }

        public static bool TryGetPoolSize(int playlistSlotCount, int dlinksPerSlot, out int poolSize)
        {
            playlistSlotCount = Mathf.Max(1, playlistSlotCount);
            dlinksPerSlot = Mathf.Max(1, dlinksPerSlot);
            if (dlinksPerSlot > 0 && playlistSlotCount > int.MaxValue / dlinksPerSlot)
            {
                poolSize = 0;
                return false;
            }
            poolSize = playlistSlotCount * dlinksPerSlot;
            return true;
        }

        public static YamaPlayer FindYamaFromLoader(RemotePlaylistLoader loader)
        {
            if (loader == null) return null;
            if (loader.controller != null)
            {
                var y = loader.controller.GetComponentInParent<YamaPlayer>();
                if (y != null) return y;
            }
            if (loader.slots != null)
            {
                foreach (var s in loader.slots)
                {
                    if (s == null || s.playlistObject == null) continue;
                    var y = s.playlistObject.GetComponentInParent<YamaPlayer>();
                    if (y != null) return y;
                }
            }
            var parentPlayer = loader.GetComponentInParent<YamaPlayer>();
            if (parentPlayer != null) return parentPlayer;
            var ys = FindYamaPlayers();
            return ys != null && ys.Length == 1 && ys[0].gameObject.scene == loader.gameObject.scene ? ys[0] : null;
        }

        public static GameObject EnsurePlaceholderPlaylist(PlaylistManager manager, string name, string placeholderUrl, VideoPlayerType playerType)
        {
            if (manager == null) return null;

            Transform existing = manager.transform.Find(name);
            GameObject go;
            PlaylistItem item;
            if (existing != null)
            {
                go = existing.gameObject;
                item = go.GetComponent<PlaylistItem>();
                if (item == null) item = go.AddComponent<PlaylistItem>();
            }
            else
            {
                go = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(go, "Create playlist");
                go.transform.SetParent(manager.transform, false);
                item = go.AddComponent<PlaylistItem>();
            }

            // Editor-only name; runtime UI name comes from remote txt.
            // Keep tracks empty so empty playlists / placeholders do not appear in the UI list
            // (UIController only shows playlists with TrackCount > 0).
            item.playlistName = name;
            item.tracks = new PlaylistTrack[0];
            EditorUtility.SetDirty(item);
            EditorUtility.SetDirty(go);
            return go;
        }

        /// <summary>
        /// Inject / update a refresh button at the end of each playlist list (LoopScroll content footer).
        /// Wires OnClick → Udon Refresh and assigns button Text labels to loader.statusLabels for status display.
        /// </summary>
        public static int EnsurePlaylistListRefreshButtons(YamaPlayer yama, UdonBehaviour loaderUdon, RemotePlaylistLoader loader = null)
        {
            if (yama == null || loaderUdon == null) return 0;
            if (loader == null)
                loader = loaderUdon.GetComponent<RemotePlaylistLoader>();

            int count = 0;
            var labels = new List<Text>();
            var uis = yama.GetComponentsInChildren<UIController>(true);
            if (uis == null) return 0;
            foreach (var ui in uis)
            {
                if (ui == null || ui.GetComponentInParent<YamaPlayer>(true) != yama) continue;
                var so = new SerializedObject(ui);
                var prop = so.FindProperty("_playlistsListScroll");
                if (prop == null || prop.objectReferenceValue == null) continue;

                var loopMb = prop.objectReferenceValue as MonoBehaviour;
                if (loopMb == null) continue;
                var scrollRect = loopMb.GetComponent<ScrollRect>();
                if (scrollRect == null || scrollRect.content == null) continue;

                RectTransform content = scrollRect.content;
                RemotePlaylistFooterMount mount = null;
                if (loader != null)
                    foreach (var candidate in loader.GetComponentsInChildren<RemotePlaylistFooterMount>(true))
                        if (candidate.destination == content) { mount = candidate; break; }

                Transform footer = mount != null ? mount.transform : content.Find(RefreshButtonName);
                Text label;
                if (footer == null || footer.GetComponent<Button>() == null || footer.Find("Text") == null)
                {
                    if (!EnsureRefreshButtonOnContent(content, loaderUdon, out label)) continue;
                    footer = content.Find(RefreshButtonName);
                }
                else
                {
                    BindRefresh(footer.GetComponent<Button>(), loaderUdon);
                    label = footer.Find("Text").GetComponent<Text>();
                }

                if (loader != null && RemotePlaylistModuleSetup.Installed(loader) && mount == null)
                {
                    mount = Undo.AddComponent<RemotePlaylistFooterMount>(footer.gameObject);
                    Undo.RecordObject(mount, "Bind remote playlist footer");
                    mount.destination = content;
                    var rect = (RectTransform)footer;
                    Vector3 anchoredPosition = rect.anchoredPosition3D;
                    Vector3 localScale = rect.localScale;
                    Quaternion localRotation = rect.localRotation;
                    Undo.SetTransformParent(footer, loader.transform, "Keep refresh button with its module");
                    rect.anchoredPosition3D = anchoredPosition;
                    rect.localScale = localScale;
                    rect.localRotation = localRotation;
                }
                if (label != null) labels.Add(label);
                count++;
            }

            if (loader != null)
            {
                Undo.RecordObject(loader, "Bind refresh status labels");
                if (loader.statusLabels != null)
                    foreach (var label in loader.statusLabels)
                        if (label != null && !labels.Contains(label)) labels.Add(label);
                loader.statusLabels = labels.ToArray();
                UdonSharpEditorUtility.CopyProxyToUdon(loader);
                PrefabUtility.RecordPrefabInstancePropertyModifications(loader);
                EditorUtility.SetDirty(loader);
            }

            return count;
        }

        public static bool EnsureRefreshButtonOnContent(RectTransform content, UdonBehaviour loaderUdon, out Text label)
        {
            label = null;
            if (content == null || loaderUdon == null) return false;

            Transform existing = content.Find(RefreshButtonName);
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject(RefreshButtonName, typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(go, "Create playlist refresh button");
                go.transform.SetParent(content, false);
            }

            // Always last sibling so LoopScroll footer layout places it after playlist rows
            go.transform.SetAsLastSibling();

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(440, 56);
            rt.anchoredPosition = Vector2.zero;
            rt.localScale = Vector3.one;

            var image = go.GetComponent<Image>();
            if (image == null) image = Undo.AddComponent<Image>(go);
            // Slightly distinct from normal playlist rows
            image.color = new Color(0.94f, 0.38f, 0.57f, 0.55f);
            image.raycastTarget = true;

            var button = go.GetComponent<Button>();
            if (button == null) button = Undo.AddComponent<Button>(go);
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.9f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            button.interactable = true;

            // Label (also used as status display by RemotePlaylistLoader.SetStatus)
            Transform textTf = go.transform.Find("Text");
            GameObject textGo;
            if (textTf != null) textGo = textTf.gameObject;
            else
            {
                textGo = new GameObject("Text", typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(textGo, "Refresh button label");
                textGo.transform.SetParent(go.transform, false);
            }
            var textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(12, 4);
            textRt.offsetMax = new Vector2(-12, -4);
            textRt.localScale = Vector3.one;

            label = textGo.GetComponent<Text>();
            if (label == null) label = Undo.AddComponent<Text>(textGo);
            label.text = RemotePlaylistLocalization.IsChinese ? "刷新在线歌单" : "Refresh online playlists";
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.fontSize = 18;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            // Built-in font fallback
            if (label.font == null)
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (label.font == null)
                label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            // CRITICAL for VRChat: custom MonoBehaviours are stripped on upload.
            // Wire Button OnClick → UdonBehaviour.SendCustomEvent("Refresh") on the loader.
            var deadBridge = go.GetComponent<RemotePlaylistRefreshButton>();
            if (deadBridge != null)
                Undo.DestroyObjectImmediate(deadBridge);

            BindRefresh(button, loaderUdon);

            go.SetActive(true);
            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(button);
            EditorUtility.SetDirty(label);
            EditorUtility.SetDirty(content);
            return true;
        }

        public static void BindRefresh(Button button, UdonBehaviour target)
        {
            if (button == null || target == null) return;
            var calls = new SerializedObject(button).FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); ++i)
            {
                if (button.onClick.GetPersistentTarget(i) == target && button.onClick.GetPersistentMethodName(i) == "SendCustomEvent" &&
                    calls != null && calls.GetArrayElementAtIndex(i).FindPropertyRelative("m_Arguments.m_StringArgument").stringValue == "Refresh")
                    return;
            }
            Undo.RecordObject(button, "Wire refresh button to loader");
            UnityEventTools.AddStringPersistentListener(button.onClick, target.SendCustomEvent, "Refresh");
            PrefabUtility.RecordPrefabInstancePropertyModifications(button);
            EditorUtility.SetDirty(button);
        }

        public static int RemovePlaylistListRefreshButtons(YamaPlayer yama)
        {
            int removed = 0;
            // Prefer under selected YamaPlayer; also sweep scene
            var roots = new List<Transform>();
            if (yama != null) roots.Add(yama.transform);
            else
            {
                foreach (var y in FindYamaPlayers())
                    if (y != null) roots.Add(y.transform);
            }

            foreach (var root in roots)
            {
                if (root == null) continue;
                var transforms = root.GetComponentsInChildren<Transform>(true);
                foreach (var t in transforms)
                {
                    if (t == null || t.name != RefreshButtonName) continue;
                    Undo.DestroyObjectImmediate(t.gameObject);
                    removed++;
                }
            }
            return removed;
        }

        /// <summary>
        /// Bake consecutive dlink URLs starting at global 1-based <paramref name="startIndex"/>.
        /// Example: startIndex=101, maxSlots=100 → …?v=101 … ?v=200.
        /// </summary>
        public static VRCUrl[] GenerateDlinkUrls(string dlinkBase, int maxSlots, int startIndex = 1)
        {
            int n = Mathf.Max(1, maxSlots);
            if (startIndex < 1) startIndex = 1;
            var urls = new VRCUrl[n];
            string bas = dlinkBase ?? "";
            bool showProgress = n >= 2048;
            try
            {
                for (int i = 0; i < n; i++)
                {
                    if (showProgress && (i & 255) == 0)
                        EditorUtility.DisplayProgressBar(
                            RemotePlaylistLocalization.ProductName,
                            $"Baking dlink pool {i}/{n}",
                            (float)i / n);
                    urls[i] = new VRCUrl(bas + (startIndex + i).ToString());
                }
            }
            finally
            {
                if (showProgress) EditorUtility.ClearProgressBar();
            }
            return urls;
        }

        /// <summary>
        /// Bake fixed-capacity global dlink pool:
        /// total = playlistSlotCount × dlinksPerSlot (e.g. 16×512 = 8192), ids 1..total.
        /// Does NOT fetch remote playlist to size the pool.
        /// </summary>
        public static void ApplyFixedCapacityPool(RemotePlaylistLoader loader, string dlinkBase, int playlistSlotCount, int dlinksPerSlot)
        {
            if (loader == null) return;
            playlistSlotCount = Mathf.Max(1, playlistSlotCount);
            dlinksPerSlot = Mathf.Max(1, dlinksPerSlot);
            int poolSize;
            if (!TryGetPoolSize(playlistSlotCount, dlinksPerSlot, out poolSize))
            {
                Debug.LogError($"[{RemotePlaylistLocalization.ProductName}] slots × dlinksPerSlot overflows int; abort bake.");
                return;
            }
            if (poolSize > WarnLargeGlobalDlinks)
            {
                Debug.LogWarning(
                    $"[{RemotePlaylistLocalization.ProductName}] Large pool {playlistSlotCount} × {dlinksPerSlot} = {poolSize} dlinks. World size and bake time will grow.");
            }

            Undo.RecordObject(loader, "Bake fixed capacity dlink pool");
            loader.dlinkBase = dlinkBase ?? "";
            loader.playlistSlotCount = playlistSlotCount;
            loader.dlinksPerSlot = dlinksPerSlot;
            loader.globalDlinkStart = 1;
            loader.globalDlinkUrls = GenerateDlinkUrls(loader.dlinkBase, poolSize, 1);
            UdonSharpEditorUtility.CopyProxyToUdon(loader);
            EditorUtility.SetDirty(loader);
            Debug.Log($"[{RemotePlaylistLocalization.ProductName}] Fixed capacity pool: {playlistSlotCount} slots × {dlinksPerSlot} = {poolSize} dlinks (1..{poolSize})");
        }

        /// <summary>Clear legacy per-slot dlink arrays; runtime uses loader.globalDlinkUrls only.</summary>
        public static void ClearSlotDlinkArrays(RemotePlaylistSlot[] slots, VideoPlayerType playerType)
        {
            if (slots == null) return;
            foreach (var slot in slots)
            {
                if (slot == null) continue;
                Undo.RecordObject(slot, "Clear per-slot dlinks (use global pool)");
                slot.playerType = playerType;
                slot.dlinkBase = "";
                slot.dlinkStartIndex = 1;
                slot.maxSlots = 0;
                slot.dlinkUrls = new VRCUrl[0];
                UdonSharpEditorUtility.CopyProxyToUdon(slot);
                EditorUtility.SetDirty(slot);
            }
        }

        /// <summary>Parsed remote playlist range (global dlink id min/max).</summary>
        public class RemotePlaylistBakeInfo
        {
            public string name;
            public int minIndex;
            public int maxIndex;
            public int Span => maxIndex - minIndex + 1;
        }

        public static bool TryFetchRemotePlaylistInfos(string listUrl, out List<RemotePlaylistBakeInfo> infos, out string error)
        {
            infos = new List<RemotePlaylistBakeInfo>();
            error = null;
            if (string.IsNullOrEmpty(listUrl))
            {
                error = "listUrl empty";
                return false;
            }
            try
            {
                using (var wc = new System.Net.WebClient())
                {
                    wc.Encoding = System.Text.Encoding.UTF8;
                    string body = wc.DownloadString(listUrl);
                    return TryParseRemotePlaylistInfos(body, out infos, out error);
                }
            }
            catch (System.Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool TryParseRemotePlaylistInfos(string body, out List<RemotePlaylistBakeInfo> infos, out string error)
        {
            infos = new List<RemotePlaylistBakeInfo>();
            error = null;
            if (string.IsNullOrEmpty(body))
            {
                error = "empty body";
                return false;
            }
            if (body[0] == '\uFEFF') body = body.Substring(1);
            body = body.Replace("\r\n", "\n").Replace("\r", "\n");

            var nameOrder = new List<string>();
            var minMap = new Dictionary<string, int>();
            var maxMap = new Dictionary<string, int>();

            foreach (var rawLine in body.Split('\n'))
            {
                string line = rawLine != null ? rawLine.Trim() : "";
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int bar1 = line.IndexOf('|');
                if (bar1 < 0) continue;
                int bar2 = line.IndexOf('|', bar1 + 1);
                if (bar2 < 0) continue;
                string name = line.Substring(0, bar1).Trim();
                string iStr = line.Substring(bar1 + 1, bar2 - bar1 - 1).Trim();
                if (name.Length == 0) continue;
                int idx;
                if (!int.TryParse(iStr, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out idx) || idx < 1) continue;

                if (!minMap.ContainsKey(name))
                {
                    nameOrder.Add(name);
                    minMap[name] = idx;
                    maxMap[name] = idx;
                }
                else
                {
                    if (idx < minMap[name]) minMap[name] = idx;
                    if (idx > maxMap[name]) maxMap[name] = idx;
                }
            }

            foreach (var name in nameOrder)
            {
                infos.Add(new RemotePlaylistBakeInfo
                {
                    name = name,
                    minIndex = minMap[name],
                    maxIndex = maxMap[name]
                });
            }

            if (infos.Count == 0)
            {
                error = "no playlists parsed";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Re-bake fixed-capacity global pool from loader.playlistSlotCount × dlinksPerSlot.
        /// Does NOT fetch remote txt — capacity is editor-configured only.
        /// </summary>
        public static int RegenerateDlinkRanges(RemotePlaylistLoader loader)
        {
            if (loader == null) return 0;

            string bas = !string.IsNullOrEmpty(loader.dlinkBase)
                ? loader.dlinkBase
                : "https://example.com/dlink?v=";

            int slots = loader.playlistSlotCount > 0
                ? loader.playlistSlotCount
                : (loader.slots != null ? loader.slots.Length : DefaultPlaylistSlots);
            int per = loader.dlinksPerSlot > 0 ? loader.dlinksPerSlot : DefaultDlinksPerSlot;

            VideoPlayerType playerType = VideoPlayerType.AVProVideoPlayer;
            if (loader.slots != null)
            {
                foreach (var s in loader.slots)
                {
                    if (s != null) { playerType = s.playerType; break; }
                }
            }

            ApplyFixedCapacityPool(loader, bas, slots, per);
            ClearSlotDlinkArrays(loader.slots, playerType);
            return 1;
        }

        public static RemotePlaylistLoader FindInstalledLoader()
        {
            var selected = Selection.activeGameObject;
            if (selected != null)
            {
                var loader = selected.GetComponentInParent<RemotePlaylistLoader>(true);
                if (loader != null) return loader;
                var player = selected.GetComponentInParent<YamaPlayer>(true);
                if (player != null)
                {
                    var owned = FindLoadersFor(player);
                    return owned.Length == 1 ? owned[0] : null;
                }
            }
            var all = Object.FindObjectsByType<RemotePlaylistLoader>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return all.Length == 1 ? all[0] : null;
        }

        /// <summary>Resolve only loaders belonging to the requested player; never fall back to another player.</summary>
        public static RemotePlaylistLoader[] FindLoadersFor(YamaPlayer yama)
        {
            var found = new List<RemotePlaylistLoader>();
            if (yama == null) return found.ToArray();
            foreach (var loader in Object.FindObjectsByType<RemotePlaylistLoader>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (BelongsToPlayer(loader, yama)) found.Add(loader);
            return found.ToArray();
        }

        private static bool BelongsToPlayer(RemotePlaylistLoader loader, YamaPlayer yama)
        {
            if (loader == null || yama == null || loader.gameObject.scene != yama.gameObject.scene) return false;
            if (loader.controller != null) return loader.controller == FindController(yama);
            if (loader.GetComponentInParent<YamaPlayer>() == yama) return true;
            if (loader.slots != null)
                foreach (var slot in loader.slots)
                    if (slot != null && slot.playlistObject != null && slot.playlistObject.GetComponentInParent<YamaPlayer>() == yama) return true;
            return false;
        }

        /// <summary>
        /// Resize playlist slots + placeholders and re-bake the global dlink pool.
        /// No upper cap: N and M are user-defined (min 1).
        /// </summary>
        public static bool ApplyCapacity(RemotePlaylistLoader loader, int playlistCount, int dlinksPerSlot, out string error)
        {
            var yama = FindYamaFromLoader(loader);
            var playerType = VideoPlayerType.AVProVideoPlayer;
            if (loader != null && loader.slots != null)
                foreach (var slot in loader.slots)
                    if (slot != null) { playerType = slot.playerType; break; }
            return Configure(yama, loader, loader?.listUrl?.Get(), loader?.dlinkBase, playlistCount,
                dlinksPerSlot, playerType, false, out error) != null;
        }

        /// <summary>
        /// Create or update scene instance with fixed capacity:
        /// playlistCount placeholders + (playlistCount × dlinksPerSlot) global dlinks.
        /// maxSlots parameter = dlinksPerSlot (capacity unit, not sized from remote).
        /// </summary>
        public static RemotePlaylistLoader Install(
            YamaPlayer yama,
            string listUrlString,
            string dlinkBase,
            int playlistCount,
            int maxSlots,
            VideoPlayerType playerType,
            Transform parent,
            out string error)
        {
            var matches = FindLoadersFor(yama);
            if (matches.Length > 1) { error = "Multiple remote loaders target the selected player."; return null; }
            return Configure(yama, matches.Length == 1 ? matches[0] : null, listUrlString, dlinkBase, playlistCount,
                maxSlots, playerType, true, out error);
        }

        private static RemotePlaylistLoader Configure(YamaPlayer yama, RemotePlaylistLoader loader, string url, string bas,
            int count, int perSlot, VideoPlayerType playerType, bool changeBackend, out string error)
        {
            error = null;
            var manager = RemotePlaylistModuleSetup.Manager(yama);
            if (manager == null || FindPlaylistManager(yama) == null)
            { error = "The selected player needs a Controller, Module Manager and Playlist Manager."; return null; }
            if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(bas))
            { error = "Enter both the playlist URL and the Dlink prefix."; return null; }
            if (count < 1 || perSlot < 1 || !TryGetPoolSize(count, perSlot, out _))
            { error = "Invalid playlist capacity."; return null; }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Configure remote playlist module");
            try
            {
                if (loader == null)
                {
                    EnsureTemplatePrefab();
                    var template = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(template, manager.transform);
                    Undo.RegisterCreatedObjectUndo(instance, "Install remote playlists");
                    loader = instance.GetComponent<RemotePlaylistLoader>();
                }
                RemotePlaylistModuleSetup.Adopt(yama, loader);
                Undo.RecordObject(loader, "Set remote playlist URLs");
                loader.controller = FindController(yama);
                loader.listUrl = new VRCUrl(url);
                loader.dlinkBase = bas;
                RemotePlaylistModuleSetup.Resize(loader, count, perSlot, playerType, changeBackend);
                EnsurePlaylistListRefreshButtons(yama, UdonSharpEditorUtility.GetBackingUdonBehaviour(loader), loader);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(yama.gameObject.scene);
                Selection.activeGameObject = loader.gameObject;
                Undo.CollapseUndoOperations(group);
                return loader;
            }
            catch (System.Exception ex)
            {
                Undo.RevertAllDownToGroup(group);
                error = ex.Message;
                return null;
            }
        }

        /// <summary>
        /// Remove loader root + _YRP_* placeholders created by Install. Safe if partially missing.
        /// </summary>
        public static bool Uninstall(YamaPlayer yama, out string message)
        {
            if (yama == null) { message = "Select a player to remove its remote playlists."; return false; }
            var loaders = FindLoadersFor(yama);
            if (loaders.Length > 1) { message = "Resolve duplicate remote playlist loaders first."; return false; }
            int removed = 0;
            foreach (var loader in loaders)
            {
                // Claim only generated objects linked to this loader before removing its subtree.
                if (!RemotePlaylistModuleSetup.Installed(loader))
                {
                    if (loader.slots != null)
                        foreach (var slot in loader.slots)
                        {
                            if (slot == null || slot.playlistObject == null) continue;
                            var target = slot.playlistObject;
                            var item = target.GetComponent<PlaylistItem>();
                            if (target.GetComponentInParent<YamaPlayer>(true) == yama && item != null &&
                                (item.tracks == null || item.tracks.Length == 0) &&
                                ParseTrailingIndex(target.name, PlaceholderPrefix) > 0) Undo.DestroyObjectImmediate(target);
                        }
                    var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(loader);
                    foreach (var button in yama.GetComponentsInChildren<Button>(true))
                    {
                        if (button.name != RefreshButtonName) continue;
                        for (int i = 0; i < button.onClick.GetPersistentEventCount(); ++i)
                        {
                            if (button.onClick.GetPersistentTarget(i) != backing) continue;
                            Undo.DestroyObjectImmediate(button.gameObject);
                            break;
                        }
                    }
                }
                Undo.DestroyObjectImmediate(loader.gameObject);
                removed++;
            }
            message = "Removed modules: " + removed;
            return removed > 0;
        }

        public static void EnsureTemplatePrefab()
        {
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (template == null || template.GetComponent<YamaPlayerModuleDefinition>() == null)
                throw new System.InvalidOperationException($"Reimport {RemotePlaylistLocalization.ProductName} to restore its module prefab.");
        }

        public static void OpenDoc(bool chinese)
        {
            string rel = chinese
                ? "Assets/Serif/Superior/Gimmick/RemotePlaylist/RemotePlaylist_ServerGuide.md"
                : "Assets/Serif/Superior/Gimmick/RemotePlaylist/Docs/RemotePlaylist_ServerGuide_en.md";
            var obj = AssetDatabase.LoadAssetAtPath<Object>(rel);
            if (obj != null) Selection.activeObject = obj;
            else
            {
                var zh = AssetDatabase.LoadAssetAtPath<Object>("Assets/Serif/Superior/Gimmick/RemotePlaylist/RemotePlaylist_ServerGuide.md");
                if (zh != null) Selection.activeObject = zh;
                else Debug.LogWarning($"[{RemotePlaylistLocalization.ProductName}] Doc not found: " + rel);
            }
        }
    }
}
