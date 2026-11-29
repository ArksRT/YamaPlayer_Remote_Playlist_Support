using UnityEngine;

namespace Serif.Gimmick
{
    // Retain the authored button under its module so native Disable/Delete owns it.
    // The Yama build callback mounts this same object into its target list.
    [DisallowMultipleComponent]
    public class RemotePlaylistFooterMount : MonoBehaviour
    {
        [HideInInspector] public RectTransform destination;
    }
}
