using UnityEditor;
using UnityEngine;

namespace Serif.Gimmick.Editor
{
    /// <summary>Change baked Playlist Slot Count and dlinks Per Slot with no hard cap.</summary>
    public class RemotePlaylistCapacityWindow : EditorWindow
    {
        private RemotePlaylistLoader _loader;
        private int _slotCount = RemotePlaylistEditorUtils.DefaultPlaylistSlots;
        private int _perSlot = RemotePlaylistEditorUtils.DefaultDlinksPerSlot;
        private string _error;

        [MenuItem("ArksRT/播放器/高级/修改播放列表槽位数／每槽…", false, 23)]
        public static void Open()
        {
            var w = GetWindow<RemotePlaylistCapacityWindow>();
            w.minSize = new Vector2(440, 280);
            w.titleContent = new GUIContent(RemotePlaylistLocalization.L("cap.window.title"));
            w.ResolveLoader(true);
            w.Show();
        }

        private void OnEnable() => ResolveLoader(true);

        private void ResolveLoader(bool loadCounts)
        {
            RemotePlaylistLoader next = null;
            var go = Selection.activeGameObject;
            if (go != null)
            {
                next = go.GetComponent<RemotePlaylistLoader>()
                       ?? go.GetComponentInParent<RemotePlaylistLoader>();
            }
            if (next == null)
                next = RemotePlaylistEditorUtils.FindInstalledLoader();

            _loader = next;
            if (loadCounts) LoadFromLoader();
        }

        private void LoadFromLoader()
        {
            if (_loader == null) return;
            _slotCount = _loader.playlistSlotCount > 0
                ? _loader.playlistSlotCount
                : (_loader.slots != null ? _loader.slots.Length : RemotePlaylistEditorUtils.DefaultPlaylistSlots);
            _perSlot = _loader.dlinksPerSlot > 0
                ? _loader.dlinksPerSlot
                : RemotePlaylistEditorUtils.DefaultDlinksPerSlot;
            _error = null;
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                int lang = RemotePlaylistLocalization.IsChinese ? 0 : 1;
                lang = GUILayout.Toolbar(lang, new string[] { "中文", "English" }, GUILayout.Width(160));
                RemotePlaylistLocalization.IsChinese = (lang == 0);
            }

            titleContent = new GUIContent(RemotePlaylistLocalization.L("cap.window.title"));
            EditorGUILayout.Space(6);

            var next = (RemotePlaylistLoader)EditorGUILayout.ObjectField(
                RemotePlaylistLocalization.L("cap.loader"),
                _loader, typeof(RemotePlaylistLoader), true);
            if (next != _loader)
            {
                _loader = next;
                LoadFromLoader();
            }

            if (_loader == null)
            {
                EditorGUILayout.HelpBox(RemotePlaylistLocalization.L("cap.noLoader"), MessageType.Warning);
                if (GUILayout.Button(RemotePlaylistLocalization.L("window.title"), GUILayout.Height(26)))
                    RemotePlaylistSetupWizard.Open();
                return;
            }

            int curSlots = _loader.playlistSlotCount;
            int curPer = _loader.dlinksPerSlot;
            int curTotal = _loader.globalDlinkUrls != null ? _loader.globalDlinkUrls.Length : 0;
            EditorGUILayout.LabelField(
                RemotePlaylistLocalization.L("cap.current"),
                curSlots + " × " + curPer + " = " + curTotal);

            EditorGUILayout.Space(8);
            _slotCount = Mathf.Max(1, EditorGUILayout.IntField(RemotePlaylistLocalization.L("cap.slotCount"), _slotCount));
            _perSlot = Mathf.Max(1, EditorGUILayout.IntField(RemotePlaylistLocalization.L("cap.perSlot"), _perSlot));

            int newTotal;
            bool overflow = !RemotePlaylistEditorUtils.TryGetPoolSize(_slotCount, _perSlot, out newTotal);
            if (overflow)
                EditorGUILayout.HelpBox(RemotePlaylistLocalization.L("cfg.overflow"), MessageType.Error);
            else
            {
                EditorGUILayout.LabelField(
                    RemotePlaylistLocalization.L("cap.total"),
                    newTotal.ToString() + "  (= " + _slotCount + " × " + _perSlot + ")");
                if (newTotal > RemotePlaylistEditorUtils.WarnLargeGlobalDlinks)
                    EditorGUILayout.HelpBox(RemotePlaylistLocalization.L("cfg.warnLarge"), MessageType.Warning);
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.HelpBox(RemotePlaylistLocalization.L("cap.hint"), MessageType.Info);

            if (!string.IsNullOrEmpty(_error))
                EditorGUILayout.HelpBox(_error, MessageType.Error);

            EditorGUI.BeginDisabledGroup(overflow || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating);
            if (GUILayout.Button(RemotePlaylistLocalization.L("cap.apply"), GUILayout.Height(32)))
                Apply();
            EditorGUI.EndDisabledGroup();
        }

        private void Apply()
        {
            _error = null;
            if (_loader == null)
            {
                _error = RemotePlaylistLocalization.L("cap.noLoader");
                return;
            }

            _slotCount = Mathf.Max(1, _slotCount);
            _perSlot = Mathf.Max(1, _perSlot);

            int newTotal;
            if (!RemotePlaylistEditorUtils.TryGetPoolSize(_slotCount, _perSlot, out newTotal))
            {
                _error = RemotePlaylistLocalization.L("cfg.overflow");
                return;
            }

            int oldSlots = _loader.playlistSlotCount > 0
                ? _loader.playlistSlotCount
                : (_loader.slots != null ? _loader.slots.Length : 0);
            if (_slotCount < oldSlots)
            {
                if (!EditorUtility.DisplayDialog(
                        RemotePlaylistLocalization.ProductName,
                        RemotePlaylistLocalization.L("cap.shrinkConfirm"),
                        RemotePlaylistLocalization.IsChinese ? "继续" : "Continue",
                        RemotePlaylistLocalization.IsChinese ? "取消" : "Cancel"))
                    return;
            }

            if (newTotal > RemotePlaylistEditorUtils.WarnLargeGlobalDlinks)
            {
                if (!EditorUtility.DisplayDialog(
                        RemotePlaylistLocalization.ProductName,
                        RemotePlaylistLocalization.L("cfg.warnLargeConfirm") + "\n" +
                        _slotCount + " × " + _perSlot + " = " + newTotal,
                        RemotePlaylistLocalization.IsChinese ? "继续" : "Continue",
                        RemotePlaylistLocalization.IsChinese ? "取消" : "Cancel"))
                    return;
            }

            string err;
            if (!RemotePlaylistEditorUtils.ApplyCapacity(_loader, _slotCount, _perSlot, out err))
            {
                _error = RemotePlaylistLocalization.L("cap.fail") + (string.IsNullOrEmpty(err) ? "" : " (" + err + ")");
                return;
            }

            int baked = _loader.globalDlinkUrls != null ? _loader.globalDlinkUrls.Length : 0;
            EditorUtility.DisplayDialog(
                RemotePlaylistLocalization.ProductName,
                RemotePlaylistLocalization.L("cap.done") + "\n" +
                _loader.playlistSlotCount + " × " + _loader.dlinksPerSlot + " = " + baked,
                "OK");
        }
    }
}

