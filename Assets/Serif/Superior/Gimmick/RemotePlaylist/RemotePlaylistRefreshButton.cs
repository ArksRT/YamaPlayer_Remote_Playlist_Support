using UnityEngine;
using VRC.Udon;

namespace Serif.Gimmick
{
    /// <summary>
    /// Editor/local helper only. In uploaded VRChat worlds custom MonoBehaviours are stripped,
    /// so playlist-list refresh is wired as:
    ///   Button.onClick → loader UdonBehaviour.SendCustomEvent("Refresh")
    /// Prefer the install wizard / "Add Refresh Button To Playlist List" menu.
    /// </summary>
    [AddComponentMenu("ArksRT/YamaPlayer_Remote_Playlist_Support/Refresh Button Bridge (Editor helper)")]
    public class RemotePlaylistRefreshButton : MonoBehaviour
    {
        [Tooltip("UdonBehaviour that runs RemotePlaylistLoader (usually on YamaPlayerRemotePlaylist).")]
        public UdonBehaviour targetUdon;

        [Tooltip("Custom event name. Must match public method on RemotePlaylistLoader.")]
        public string eventName = "Refresh";

        /// <summary>Works in Editor/ClientSim; may be stripped in VRChat upload — use Udon OnClick wiring.</summary>
        public void InvokeRefresh()
        {
            if (targetUdon == null)
            {
                // Runtime fallback: find loader Udon by GameObject name
                var go = GameObject.Find("YamaPlayerRemotePlaylist");
                if (go != null) targetUdon = go.GetComponent<UdonBehaviour>();
            }
            if (targetUdon == null)
            {
                Debug.LogWarning("[RemotePlaylist] RefreshButton: targetUdon is null.");
                return;
            }
            if (string.IsNullOrEmpty(eventName))
                eventName = "Refresh";
            targetUdon.SendCustomEvent(eventName);
        }

        public void Refresh() => InvokeRefresh();
        public void _Refresh() => InvokeRefresh();

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (targetUdon != null) return;
            targetUdon = GetComponent<UdonBehaviour>();
            if (targetUdon == null && transform.parent != null)
                targetUdon = transform.parent.GetComponent<UdonBehaviour>();
            if (targetUdon == null)
                targetUdon = GetComponentInParent<UdonBehaviour>();
            if (targetUdon == null)
                targetUdon = GetComponentInChildren<UdonBehaviour>(true);
        }
#endif
    }
}
