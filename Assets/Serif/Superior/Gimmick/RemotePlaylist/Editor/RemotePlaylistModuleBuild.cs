using UdonSharpEditor;
using UnityEngine;
using Yamadev.YamaStream;
using Yamadev.YamaStream.Editor;

namespace Serif.Gimmick.Editor
{
    public class RemotePlaylistModuleBuild : IYamaPlayerBuildProcess
    {
        public int callbackOrder => -9100;

        public void Process()
        {
            foreach (var loader in Object.FindObjectsByType<RemotePlaylistLoader>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Prepare(loader);
        }

        public static void Prepare(RemotePlaylistLoader loader)
        {
            // Old standalone scenes can still be published before opening the migration wizard.
            if (loader.GetComponent<YamaPlayerModuleDefinition>() == null)
                loader.gameObject.AddComponent<YamaPlayerModuleDefinition>();
            if (!loader.gameObject.activeInHierarchy) return;
            var player = loader.GetComponentInParent<YamaPlayer>(true);
            if (player == null || loader.transform.parent == null ||
                loader.transform.parent.GetComponent<ModuleManager>() == null) return;

            if (loader.slots == null || loader.slots.Length == 0 || loader.globalDlinkUrls == null || loader.globalDlinkUrls.Length == 0)
            {
                Debug.LogWarning("[RemotePlaylist] Configure the playlist URL and bake slots in Module Manager → Settings before publishing.", loader);
                return;
            }

            foreach (var slot in loader.slots)
            {
                if (slot == null || slot.playlistObject == null || !slot.playlistObject.transform.IsChildOf(loader.transform)) continue;
                // Controller.ReadPlaylists discovers native Playlist descendants at startup.
                var target = slot.playlistObject.GetComponent<Playlist>();
                if (target == null) slot.playlistObject.AddUdonSharpComponent<Playlist>();
            }

            foreach (var mount in loader.GetComponentsInChildren<RemotePlaylistFooterMount>(true))
            {
                if (mount.destination == null || mount.destination.GetComponentInParent<YamaPlayer>(true) != player) continue;
                mount.transform.SetParent(mount.destination, false);
                mount.transform.SetAsLastSibling();
                Object.DestroyImmediate(mount);
            }
        }
    }
}
