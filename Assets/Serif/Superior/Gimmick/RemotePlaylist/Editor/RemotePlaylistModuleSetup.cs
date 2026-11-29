using System;
using System.Collections.Generic;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using Yamadev.YamaStream;
using VRC.SDKBase;

namespace Serif.Gimmick.Editor
{
    internal static class RemotePlaylistModuleSetup
    {
        public static ModuleManager Manager(YamaPlayer player)
        {
            var controller = RemotePlaylistEditorUtils.FindController(player);
            return controller == null ? null : controller.GetComponentInChildren<ModuleManager>(true);
        }

        public static bool Installed(RemotePlaylistLoader loader)
        {
            return loader.transform.parent != null && loader.transform.parent.GetComponent<ModuleManager>() != null &&
                loader.GetComponent<YamaPlayerModuleDefinition>() != null;
        }

        public static void Adopt(YamaPlayer player, RemotePlaylistLoader loader)
        {
            var manager = Manager(player);
            if (manager == null || manager.GetComponentInParent<YamaPlayer>(true) != player)
                throw new InvalidOperationException("The selected player's Controller needs its YamaPlayer Module Manager.");
            if (loader.transform.parent != manager.transform)
                Undo.SetTransformParent(loader.transform, manager.transform, "Move remote playlists into Module Manager");

            var template = AssetDatabase.LoadAssetAtPath<GameObject>(RemotePlaylistEditorUtils.PrefabPath);
            var source = template != null ? template.GetComponent<YamaPlayerModuleDefinition>() : null;
            if (source == null) throw new InvalidOperationException("Reimport the module prefab from " + RemotePlaylistLocalization.ProductName + ".");
            var definition = loader.GetComponent<YamaPlayerModuleDefinition>();
            if (definition == null) definition = Undo.AddComponent<YamaPlayerModuleDefinition>(loader.gameObject);
            if (definition.moduleName != source.moduleName)
            {
                Undo.RecordObject(definition, "Set remote playlist module definition");
                EditorUtility.CopySerialized(source, definition);
                PrefabUtility.RecordPrefabInstancePropertyModifications(definition);
            }

            if (loader.slots == null) return;
            var playlists = RemotePlaylistEditorUtils.FindPlaylistManager(player);
            foreach (var slot in loader.slots)
            {
                if (slot == null || slot.playlistObject == null || playlists == null) continue;
                var target = slot.playlistObject.transform;
                var item = target.GetComponent<PlaylistItem>();
                if (target.parent == playlists.transform && slot.transform.IsChildOf(loader.transform) &&
                    RemotePlaylistEditorUtils.ParseTrailingIndex(target.name, RemotePlaylistEditorUtils.PlaceholderPrefix) > 0 &&
                    item != null && (item.tracks == null || item.tracks.Length == 0))
                    Undo.SetTransformParent(target, slot.transform, "Keep generated playlist with its module");
            }
        }

        public static void Resize(RemotePlaylistLoader loader, int count, int perSlot, VideoPlayerType playerType, bool changeBackend)
        {
            var previous = loader.slots ?? Array.Empty<RemotePlaylistSlot>();
            var result = new RemotePlaylistSlot[count];
            var retained = new HashSet<RemotePlaylistSlot>();
            for (int i = 0; i < count; i++)
            {
                var slot = i < previous.Length ? previous[i] : null;
                if (slot == null)
                {
                    string name = RemotePlaylistEditorUtils.SlotName(i + 1);
                    Transform child = loader.transform.Find(name);
                    var slotObject = child != null ? child.gameObject : NewChild(loader.transform, name);
                    slot = slotObject.GetComponent<RemotePlaylistSlot>();
                    if (slot == null) slot = slotObject.AddUdonSharpComponent<RemotePlaylistSlot>();
                    Undo.RecordObject(slot, "Set playlist backend");
                    slot.playerType = playerType;
                }
                if (!retained.Add(slot)) throw new InvalidOperationException("Duplicate reference in remote playlist slots. Correct the slot list and retry.");
                Undo.RecordObject(slot, "Configure remote playlist slot");
                if (changeBackend) slot.playerType = playerType;
                if (slot.playlistObject == null && slot.targetPlaylist == null)
                    slot.playlistObject = NewChild(slot.transform, RemotePlaylistEditorUtils.PlaceholderName(i + 1));
                slot.dlinkUrls = Array.Empty<VRCUrl>();
                UdonSharpEditorUtility.CopyProxyToUdon(slot);
                PrefabUtility.RecordPrefabInstancePropertyModifications(slot);
                EditorUtility.SetDirty(slot);
                result[i] = slot;
            }
            for (int i = count; i < previous.Length; i++)
            {
                var slot = previous[i];
                if (slot != null && !retained.Contains(slot) && slot.transform.parent == loader.transform &&
                    RemotePlaylistEditorUtils.ParseTrailingIndex(slot.name, RemotePlaylistEditorUtils.SlotPrefix) > 0)
                    Undo.DestroyObjectImmediate(slot.gameObject);
            }
            Undo.RecordObject(loader, "Configure playlist capacity");
            loader.slots = result;
            RemotePlaylistEditorUtils.ApplyFixedCapacityPool(loader, loader.dlinkBase, count, perSlot);
            PrefabUtility.RecordPrefabInstancePropertyModifications(loader);
        }

        private static GameObject NewChild(Transform parent, string name)
        {
            var child = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(child, "Create remote playlist " + name);
            child.transform.SetParent(parent, false);
            return child;
        }
    }
}
