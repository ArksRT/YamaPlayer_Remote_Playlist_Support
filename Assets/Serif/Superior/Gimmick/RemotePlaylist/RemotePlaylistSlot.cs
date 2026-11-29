using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using Yamadev.YamaStream;

namespace Serif.Gimmick
{
    /// <summary>
    /// One remote-backed playlist slot. First-seen playlist names map to the loader’s ordered slots.
    ///
    /// The module owns generated targets. Legacy scenes may reference PlaylistItem objects
    /// under the player’s PlaylistManager. Both resolve to native Playlists at build time.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RemotePlaylistSlot : UdonSharpBehaviour
    {
        [Header("YamaPlayer playlist target")]
        [Tooltip("Scene object holding the native Playlist at runtime. The setup wizard creates and binds it.")]
        public GameObject playlistObject;

        [Tooltip("Optional direct Playlist reference. Leave empty if playlistObject is set — resolved at runtime.")]
        public Playlist targetPlaylist;

        [Tooltip("Overwritten at runtime by remote txt playlist name (column 1). Leave empty at install.")]
        public string playlistName = "Remote";

        [Header("Track rebuild options")]
        [Tooltip("Video player type for rebuilt tracks.")]
        public VideoPlayerType playerType = VideoPlayerType.AVProVideoPlayer;

        // Legacy fields kept so existing scenes don't lose serialization; runtime uses Loader.globalDlinkUrls.
        [HideInInspector] public string dlinkBase = "";
        [HideInInspector] public int maxSlots = 0;
        [HideInInspector] public int dlinkStartIndex = 1;
        [HideInInspector] public VRCUrl[] dlinkUrls = new VRCUrl[0];

        /// <summary>Resolve Udon Playlist from direct ref or playlistObject.</summary>
        public Playlist ResolvePlaylist()
        {
            if (Utilities.IsValid(targetPlaylist)) return targetPlaylist;
            if (playlistObject == null) return null;
            return playlistObject.GetComponent<Playlist>();
        }
    }
}
