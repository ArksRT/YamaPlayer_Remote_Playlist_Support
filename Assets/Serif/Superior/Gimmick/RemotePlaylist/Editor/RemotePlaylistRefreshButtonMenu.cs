using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using VRC.Udon;
using UdonSharpEditor;
using System.Reflection;

namespace Serif.Gimmick.Editor
{
    public static class RemotePlaylistRefreshButtonMenu
    {
        [MenuItem("ArksRT/播放器/高级/把选中按钮接到刷新", false, 30)]
        private static void WireSelectedButton()
        {
            var go = Selection.activeGameObject;
            if (go == null)
            {
                EditorUtility.DisplayDialog("RemotePlaylist",
                    RemotePlaylistLocalization.IsChinese
                        ? "请先选中带 Button 的 UI 物体。"
                        : "Select a GameObject with a UI Button.",
                    "OK");
                return;
            }

            var button = go.GetComponent<Button>();
            if (button == null)
            {
                EditorUtility.DisplayDialog("RemotePlaylist",
                    RemotePlaylistLocalization.IsChinese
                        ? "选中物体上没有 UnityEngine.UI.Button。"
                        : "No UnityEngine.UI.Button on selection.",
                    "OK");
                return;
            }

            // Find loader in scene
            var loader = RemotePlaylistEditorUtils.FindInstalledLoader();
            if (loader == null)
            {
                EditorUtility.DisplayDialog("RemotePlaylist",
                    RemotePlaylistLocalization.IsChinese
                        ? "请在选择的按钮所属播放器上安装一个在线歌单模块。"
                        : "Install one remote playlist module on the selected button’s player.",
                    "OK");
                return;
            }

            var loaderGo = loader.gameObject;
            var udon = UdonSharpEditorUtility.GetBackingUdonBehaviour(loader);
            if (udon == null)
                udon = loaderGo.GetComponent<UdonBehaviour>();

            // VRChat strips custom MonoBehaviours — wire OnClick straight to Udon SendCustomEvent.
            RemotePlaylistEditorUtils.BindRefresh(button, udon);

            EditorUtility.SetDirty(button);
            Selection.activeGameObject = go;
            EditorUtility.DisplayDialog("RemotePlaylist",
                RemotePlaylistLocalization.IsChinese
                    ? "已绑定 OnClick → Udon SendCustomEvent(\"Refresh\")。\nTarget: " + loaderGo.name
                    : "Wired OnClick → Udon SendCustomEvent(\"Refresh\").\nTarget: " + loaderGo.name,
                "OK");
        }
    }
}

