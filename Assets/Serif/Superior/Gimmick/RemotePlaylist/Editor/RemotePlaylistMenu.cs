using UnityEditor;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;
using UdonSharpEditor;
using Yamadev.YamaStream;

namespace Serif.Gimmick.Editor
{
    /// <summary>Menu entries under YamaPlayer Remote Playlist.</summary>
    public static class RemotePlaylistMenu
    {
        // Wizard: RemotePlaylistSetupWizard.Open

        [MenuItem("ArksRT/播放器/高级/创建占位播放列表", false, 20)]
        private static void CreatePlaceholder()
        {
            var yama = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponentInParent<YamaPlayer>()
                : null;
            if (yama == null)
            {
                EditorUtility.DisplayDialog(RemotePlaylistLocalization.ProductName,
                    RemotePlaylistLocalization.IsChinese
                        ? "请在 Hierarchy 中选中 YamaPlayer 或其子物体。"
                        : "Select YamaPlayer (or a child) in the Hierarchy.",
                    "OK");
                return;
            }

            var manager = RemotePlaylistEditorUtils.FindPlaylistManager(yama);
            if (manager == null)
            {
                EditorUtility.DisplayDialog(RemotePlaylistLocalization.ProductName,
                    RemotePlaylistLocalization.L("dep.manager.fail"), "OK");
                return;
            }

            string name = RemotePlaylistEditorUtils.PlaceholderName(manager.transform.childCount + 1);
            var go = RemotePlaylistEditorUtils.EnsurePlaceholderPlaylist(
                manager, name, "https://example.com/dlink?v=1", VideoPlayerType.AVProVideoPlayer);
            Selection.activeGameObject = go;
        }

        [MenuItem("ArksRT/播放器/高级/为选中项生成 Dlink URL", false, 21)]
        private static void GenerateSelected()
        {
            int gen = 0;

            // Prefer regenerating whole loaders so slot ranges stay non-overlapping:
            // playlist1 → dlink 1..N, playlist2 → N+1..2N, …
            var loaders = new System.Collections.Generic.HashSet<RemotePlaylistLoader>();
            var orphanSlots = new System.Collections.Generic.List<RemotePlaylistSlot>();

            foreach (var obj in Selection.gameObjects)
            {
                var loader = obj.GetComponent<RemotePlaylistLoader>()
                             ?? obj.GetComponentInParent<RemotePlaylistLoader>();
                if (loader != null)
                {
                    loaders.Add(loader);
                    continue;
                }

                foreach (var slot in obj.GetComponentsInChildren<RemotePlaylistSlot>(true))
                {
                    var parentLoader = slot.GetComponentInParent<RemotePlaylistLoader>();
                    if (parentLoader != null) loaders.Add(parentLoader);
                    else orphanSlots.Add(slot);
                }
            }

            foreach (var loader in loaders)
            {
                gen += RemotePlaylistEditorUtils.RegenerateDlinkRanges(loader);
                // Re-wire footer refresh → Udon (fixes stripped Mono bridges)
                var udon = UdonSharpEditorUtility.GetBackingUdonBehaviour(loader);
                if (udon == null) udon = loader.GetComponent<UdonBehaviour>();
                var yama = RemotePlaylistEditorUtils.FindYamaFromLoader(loader);
                RemotePlaylistEditorUtils.EnsurePlaylistListRefreshButtons(yama, udon, loader);
            }

            // Orphan slots without a loader: cannot bake global pool
            if (orphanSlots.Count > 0 && loaders.Count == 0)
            {
                EditorUtility.DisplayDialog(RemotePlaylistLocalization.ProductName,
                    RemotePlaylistLocalization.IsChinese
                        ? "请选中 YamaPlayerRemotePlaylist（Loader），以生成全局 dlink 池。"
                        : "Select YamaPlayerRemotePlaylist (Loader) to bake the global dlink pool.",
                    "OK");
                return;
            }

            if (gen == 0)
                EditorUtility.DisplayDialog(RemotePlaylistLocalization.ProductName,
                    RemotePlaylistLocalization.IsChinese
                        ? "未找到 RemotePlaylistLoader。"
                        : "No RemotePlaylistLoader found.",
                    "OK");
            else
            {
                Debug.Log($"[{RemotePlaylistLocalization.ProductName}] Regenerated global dlink pool + refresh button wiring. gen={gen}");
                RemotePlaylistLoader sample = null;
                foreach (var l in loaders) { sample = l; break; }
                int n = sample != null ? sample.playlistSlotCount : 0;
                int m = sample != null ? sample.dlinksPerSlot : 0;
                int len = sample != null && sample.globalDlinkUrls != null ? sample.globalDlinkUrls.Length : 0;
                EditorUtility.DisplayDialog(RemotePlaylistLocalization.ProductName,
                    RemotePlaylistLocalization.IsChinese
                        ? $"已按固定容量重烘焙 dlink 池并重接刷新按钮。\n容量: {n} × {m} = {len}\n然后重新 Build 上传世界。"
                        : $"Fixed-capacity dlink pool baked and refresh rewired.\nCapacity: {n} × {m} = {len}\nThen rebuild/upload the world.",
                    "OK");
            }
        }

        [MenuItem("ArksRT/播放器/高级/给播放列表加刷新按钮", false, 31)]
        private static void AddRefreshToPlaylistList()
        {
            var loader = RemotePlaylistEditorUtils.FindInstalledLoader();
            if (loader == null)
            {
                EditorUtility.DisplayDialog(RemotePlaylistLocalization.ProductName,
                    RemotePlaylistLocalization.IsChinese
                        ? "场景中没有 RemotePlaylistLoader，请先运行安装向导。"
                        : "No RemotePlaylistLoader in scene. Run the setup wizard first.",
                    "OK");
                return;
            }

            var udon = UdonSharpEditorUtility.GetBackingUdonBehaviour(loader);
            if (udon == null) udon = loader.GetComponent<UdonBehaviour>();

            var yama = RemotePlaylistEditorUtils.FindYamaFromLoader(loader);
            int n = RemotePlaylistEditorUtils.EnsurePlaylistListRefreshButtons(yama, udon, loader);
            EditorUtility.DisplayDialog(RemotePlaylistLocalization.ProductName,
                RemotePlaylistLocalization.IsChinese
                    ? $"已在 {n} 个歌单列表底部添加刷新按钮（兼状态提示），并绑定到 Loader.statusLabels。"
                    : $"Added refresh+status button on {n} UI(s); bound to Loader.statusLabels.",
                "OK");
        }

        [MenuItem("ArksRT/播放器/高级/收集选中 Loader 上的槽位", false, 22)]
        private static void CollectSlots()
        {
            var loader = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponent<RemotePlaylistLoader>()
                  ?? Selection.activeGameObject.GetComponentInParent<RemotePlaylistLoader>()
                : null;
            if (loader == null)
            {
                EditorUtility.DisplayDialog(RemotePlaylistLocalization.ProductName,
                    RemotePlaylistLocalization.IsChinese
                        ? "请选中带 RemotePlaylistLoader 的物体。"
                        : "Select a GameObject with RemotePlaylistLoader.",
                    "OK");
                return;
            }

            Undo.RecordObject(loader, "Collect slots");
            var found = loader.GetComponentsInChildren<RemotePlaylistSlot>(true);
            if (found != null && found.Length > 1)
            {
                System.Array.Sort(found, (a, b) =>
                {
                    int ia = a != null
                        ? RemotePlaylistEditorUtils.ParseTrailingIndex(a.gameObject.name, RemotePlaylistEditorUtils.SlotPrefix)
                        : int.MaxValue;
                    int ib = b != null
                        ? RemotePlaylistEditorUtils.ParseTrailingIndex(b.gameObject.name, RemotePlaylistEditorUtils.SlotPrefix)
                        : int.MaxValue;
                    if (ia < 1) ia = int.MaxValue;
                    if (ib < 1) ib = int.MaxValue;
                    return ia.CompareTo(ib);
                });
            }
            loader.slots = found;
            UdonSharpEditorUtility.CopyProxyToUdon(loader);
            EditorUtility.SetDirty(loader);
            Debug.Log($"[{RemotePlaylistLocalization.ProductName}] Collected {loader.slots.Length} slot(s)");
        }

        [MenuItem("ArksRT/播放器/高级/定位模块预制体", false, 40)]
        private static void CreatePrefab()
        {
            RemotePlaylistEditorUtils.EnsureTemplatePrefab();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RemotePlaylistEditorUtils.PrefabPath);
            if (prefab != null)
            {
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
            }
        }

        [MenuItem("ArksRT/播放器/高级/文档（中文）", false, 60)]
        private static void DocZh() => RemotePlaylistEditorUtils.OpenDoc(true);

        [MenuItem("ArksRT/播放器/高级/文档（英文）", false, 61)]
        private static void DocEn() => RemotePlaylistEditorUtils.OpenDoc(false);
    }
}

