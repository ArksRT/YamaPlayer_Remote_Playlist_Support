using UnityEditor;
using UnityEngine;
using Yamadev.YamaStream.Editor;

namespace Serif.Gimmick.Editor
{
    [CustomEditor(typeof(RemotePlaylistLoader))]
    public class RemotePlaylistLoaderInspector : UnityEditor.Editor
    {
        private bool advanced;

        public override void OnInspectorGUI()
        {
            var loader = (RemotePlaylistLoader)target;
            bool chinese = EditorLocalization.CurrentLanguage.StartsWith("zh");
            if (EditorUtility.IsPersistent(loader))
            {
                EditorGUILayout.HelpBox(chinese ? "在场景中打开 YamaPlayer 模块管理器，然后添加 " + RemotePlaylistLocalization.ProductName + "。" :
                    "Open the YamaPlayer Module Manager in a scene and add " + RemotePlaylistLocalization.ProductName + ".", MessageType.Info);
                return;
            }
            bool configured = loader.listUrl != null && !string.IsNullOrWhiteSpace(loader.listUrl.Get()) &&
                loader.globalDlinkUrls != null && loader.globalDlinkUrls.Length > 0;
            EditorGUILayout.HelpBox(configured ? (chinese ? "已配置在线歌单。" : "Remote playlists configured.") :
                (chinese ? "填写歌单文本和播放链接前缀后，应用设置以生成槽位。" : "Enter your playlist text URL and stream URL prefix, then apply to bake slots."),
                configured ? MessageType.Info : MessageType.Warning);
            if (GUILayout.Button(chinese ? "打开在线歌单设置…" : "Configure remote playlists…"))
            {
                RemotePlaylistLocalization.IsChinese = chinese;
                Selection.activeGameObject = loader.gameObject;
                RemotePlaylistSetupWizard.Open();
            }
            advanced = EditorGUILayout.Foldout(advanced, chinese ? "运行时状态与刷新" : "Runtime status and refresh", true);
            if (!advanced) return;
            serializedObject.Update();
            foreach (string field in new[] { "refreshCooldown", "logLoadErrors", "statusText", "statusLabels", "statusIdle", "statusLoading", "statusOk", "statusFail", "statusCooldown" })
                EditorGUILayout.PropertyField(serializedObject.FindProperty(field), true);
            serializedObject.ApplyModifiedProperties();
        }
    }
}
