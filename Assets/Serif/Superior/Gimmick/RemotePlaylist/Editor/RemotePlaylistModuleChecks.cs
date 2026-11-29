using System;
using System.Linq;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Yamadev.YamaStream;

namespace Serif.Gimmick.Editor
{
    // Batch entry point: -executeMethod Serif.Gimmick.Editor.RemotePlaylistModuleChecks.Run
    public static class RemotePlaylistModuleChecks
    {
        public static void Run()
        {
            var previousScene = SceneManager.GetActiveScene();
            var previousSelection = Selection.objects;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var template = AssetDatabase.LoadAssetAtPath<GameObject>(RemotePlaylistEditorUtils.PrefabPath);
                var definition = template.GetComponent<YamaPlayerModuleDefinition>();
                Require(definition != null && !definition.allowMultiple && !definition.noNeedSetUp && definition.editorTranslationFile != null, "Module discovery");
                Require(RemotePlaylistPackageExporter.CollectExportAssets().Contains(RemotePlaylistEditorUtils.PrefabPath), "Export includes discoverable prefab");

                var yamaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Packages/net.kwxxw.yama-stream/YamaPlayer.prefab");
                var player = ((GameObject)PrefabUtility.InstantiatePrefab(yamaPrefab, scene)).GetComponent<YamaPlayer>();
                var other = ((GameObject)PrefabUtility.InstantiatePrefab(yamaPrefab, scene)).GetComponent<YamaPlayer>();
                var manager = RemotePlaylistModuleSetup.Manager(player);
                var module = (GameObject)PrefabUtility.InstantiatePrefab(template, manager.transform);
                var loader = module.GetComponent<RemotePlaylistLoader>();
                string error;
                var applied = RemotePlaylistEditorUtils.Install(player, "https://example.com/list.txt", "https://example.com/play?id=",
                    2, 2, VideoPlayerType.AVProVideoPlayer, null, out error);
                Require(applied == loader, "Configure discovered instance: " + error);
                Require(RemotePlaylistEditorUtils.FindLoadersFor(other).Length == 0, "Player isolation");
                Require(loader.globalDlinkUrls.Length == 4 && loader.globalDlinkUrls[3].Get().EndsWith("4"), "Baked IDs");
                var first = loader.slots[0];
                var placeholder = first.playlistObject;
                Require(RemotePlaylistEditorUtils.ApplyCapacity(loader, 3, 2, out error), "Repair / grow: " + error);
                Require(first == loader.slots[0] && placeholder == first.playlistObject, "Retain slot references");
                Require(RemotePlaylistEditorUtils.ApplyCapacity(loader, 2, 2, out error), "Shrink: " + error);
                Require(loader.slots.Length == 2 && loader.transform.Find("Slot_3") == null, "Remove surplus owned slot");

                var mounts = loader.GetComponentsInChildren<RemotePlaylistFooterMount>(true);
                module.SetActive(false);
                RemotePlaylistModuleBuild.Prepare(loader);
                Require(placeholder.GetComponent<Playlist>() == null && mounts.All(mount => mount.transform.IsChildOf(module.transform)), "Disabled module has no build effects");
                module.SetActive(true);
                RemotePlaylistModuleBuild.Prepare(loader);
                Require(placeholder.GetComponent<Playlist>() != null && loader.GetComponentsInChildren<RemotePlaylistFooterMount>(true).Length == 0, "Build enabled module");
                Require(loader.ApplyRemoteText("\uFEFF# comment\r\nA|1|first|part\nB|4|last\nA|2|second\nA|2147483648|bad\nC|3|excess"), "Parse remote text");
                var list = first.ResolvePlaylist();
                Require(list.PlaylistName == "A" && list.TrackCount == 2 && TrackUtils.GetTitle(list.GetTrack(0)) == "first|part", "Order, BOM, title delimiters and overflow");
                Require(!loader.ApplyRemoteText("<html>error</html>") && list.TrackCount == 2, "Retain previous tracks on malformed response");
                Require(loader.ApplyRemoteText("# empty playlist") && list.TrackCount == 0, "Explicit empty response clears tracks");

                var legacy = new GameObject("Legacy loader").AddUdonSharpComponent<RemotePlaylistLoader>();
                legacy.controller = RemotePlaylistEditorUtils.FindController(other);
                var oldSlotObject = new GameObject("Slot_1");
                oldSlotObject.transform.SetParent(legacy.transform);
                var oldSlot = oldSlotObject.AddUdonSharpComponent<RemotePlaylistSlot>();
                var oldTarget = RemotePlaylistEditorUtils.EnsurePlaceholderPlaylist(RemotePlaylistEditorUtils.FindPlaylistManager(other), "_YRP_1", "", VideoPlayerType.AVProVideoPlayer);
                oldSlot.playlistObject = oldTarget;
                legacy.slots = new[] { oldSlot };
                RemotePlaylistModuleSetup.Adopt(other, legacy);
                Require(RemotePlaylistModuleSetup.Installed(legacy) && oldSlot.playlistObject == oldTarget && oldTarget.transform.IsChildOf(legacy.transform), "In-place legacy migration");
                Require(RemotePlaylistEditorUtils.Uninstall(other, out error) && !legacy && !oldTarget, "Uninstall owned objects");
                Require(loader != null && loader.controller == RemotePlaylistEditorUtils.FindController(player), "Uninstall isolation");
                Debug.Log("[RemotePlaylist] Module checks passed.");
            }
            finally
            {
                SceneManager.SetActiveScene(previousScene);
                EditorSceneManager.CloseScene(scene, true);
                Selection.objects = previousSelection;
            }
        }

        private static void Require(bool value, string message)
        {
            if (!value) throw new InvalidOperationException("[RemotePlaylist] " + message);
        }
    }
}
