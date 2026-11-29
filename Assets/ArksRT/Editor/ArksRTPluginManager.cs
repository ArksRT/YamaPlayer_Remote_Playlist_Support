using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArksRT.Editor
{
    /// <summary>One starting point for the optional ArksRT world tools.</summary>
    public sealed class ArksRTPluginManager : EditorWindow
    {
        private Vector2 scroll;
        private int frames, playlists, coffees, doors, roses;
        private MonoBehaviour[] managers = Array.Empty<MonoBehaviour>();
        private string[] managerNames = Array.Empty<string>();
        private readonly HashSet<string> availableTypes = new HashSet<string>();
        private MonoBehaviour playerManager;
        private string environment;
        private bool showEnvironment;
        private string sceneName;

        [MenuItem("ArksRT/插件管理…", false, 0)]
        public static void Open()
        {
            var window = GetWindow<ArksRTPluginManager>("ArksRT 插件管理");
            window.minSize = new Vector2(440, 470);
            window.RefreshStatus();
        }

        private void OnEnable()
        {
            EditorApplication.hierarchyChanged += RefreshStatus;
            EditorApplication.projectChanged += RefreshEnvironment;
            EditorSceneManager.activeSceneChangedInEditMode += OnSceneChanged;
            RefreshEnvironment();
        }

        private void OnDisable()
        {
            EditorApplication.hierarchyChanged -= RefreshStatus;
            EditorApplication.projectChanged -= RefreshEnvironment;
            EditorSceneManager.activeSceneChangedInEditMode -= OnSceneChanged;
        }

        private void OnSceneChanged(Scene before, Scene after) { RefreshStatus(); }

        private void RefreshStatus()
        {
            var scene = SceneManager.GetActiveScene();
            sceneName = string.IsNullOrEmpty(scene.name) ? "未保存场景" : scene.name;
            var components = scene.isLoaded ? scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)).Where(c => c != null).ToArray() : Array.Empty<MonoBehaviour>();
            managers = components.Where(c => c.GetType().FullName == "Yamadev.YamaStream.ModuleManager").ToArray();
            managerNames = managers.Select(m => AnimationUtility.CalculateTransformPath(m.transform, null)).ToArray();
            if (!managers.Contains(playerManager)) playerManager = managers.FirstOrDefault();
            frames = components.Count(c => c.GetType().FullName == "ArksRT.RemoteFrames.RemoteFrameController");
            playlists = components.Count(c => c.GetType().FullName == "Serif.Gimmick.RemotePlaylistLoader");
            coffees = components.Count(c => c.GetType().FullName == "Serif.Presso.StudioOnlineRecipes");
            doors = components.Count(c => c.GetType().FullName == "Serif.Gimmick.AutoDoorController");
            roses = components.Count(c => c.GetType().FullName == "ArksRT.GlassRose.GlassRoseWorldProp");
            Repaint();
        }

        private void RefreshEnvironment()
        {
            availableTypes.Clear();
            foreach (var type in new[] { "ArksRT.RemoteFrames.Editor.RemoteFrameManagerWindow", "Serif.Gimmick.Editor.RemotePlaylistSetupWizard",
                "ArksRT.Coffee.Editor.ArksRTCoffeeWizard", "ArksRT.AutoDoor.Editor.AutoDoorInstallWindow", "ArksRT.GlassRose.Editor.GlassRoseWorldInstaller",
                "Serif.Gimmick.Editor.YamaViewSetup" })
                if (AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType(type, false) != null)) availableTypes.Add(type);
            var packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages();
            string Version(string id) => packages.FirstOrDefault(p => p.name == id)?.version ?? "未检测到";
            environment = "Unity " + Application.unityVersion + "\nVRChat Worlds SDK  " + Version("com.vrchat.worlds") +
                "\nYamaPlayer  " + Version("net.kwxxw.yama-stream") + "\nFilamented（门禁材质）  " + Version("s-ilent.filamented");
            RefreshStatus();
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField("ArksRT 插件管理", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("当前场景：" + sceneName, EditorStyles.miniLabel);
            showEnvironment = EditorGUILayout.Foldout(showEnvironment, "安装环境和依赖", true);
            if (showEnvironment)
            {
                EditorGUILayout.HelpBox(environment, MessageType.Info);
                EditorGUILayout.LabelField("在 Creator Companion 的 Manage Project 中添加 Worlds SDK。播放器模块使用 YamaPlayer 2.0.0-beta.7。安装后回到 Unity 等待编译完成。", EditorStyles.wordWrappedLabel);
                if (GUILayout.Button("打开 Package Manager")) UnityEditor.PackageManager.UI.Window.Open("");
                if (GUILayout.Button("从本地导入组件包…"))
                {
                    string path = EditorUtility.OpenFilePanel("选择 ArksRT 组件包", "", "unitypackage");
                    if (!string.IsNullOrEmpty(path)) AssetDatabase.ImportPackage(path, true);
                }
            }
            EditorGUILayout.Space(8);
            DrawTool("相框", "新建相框、管理已有相框、导入网站配置和绑定门禁。", frames,
                "ArksRT/相框/打开管理…", "ArksRT.RemoteFrames.Editor.RemoteFrameManagerWindow");
            DrawYamaModules();
            DrawTool("YamaPlayer_Remote_Playlist_Support", "设置在线歌单地址和曲目容量，或迁移已安装的歌单。", playlists,
                "ArksRT/播放器/打开管理…", "Serif.Gimmick.Editor.RemotePlaylistSetupWizard");
            DrawTool("咖啡机", "选择 Serifpresso Studio，连接在线配方并检查安装状态。", coffees,
                "ArksRT/咖啡机/打开管理…", "ArksRT.Coffee.Editor.ArksRTCoffeeWizard");
            DrawTool("门禁", "放置完整 AutoDoor，设置管理员、名单地址与踢出落点。", doors,
                "ArksRT/门禁/打开管理…", "ArksRT.AutoDoor.Editor.AutoDoorInstallWindow");
            DrawTool("玻璃玫瑰", "放置带固定回位点的 Orbital 动画道具。", roses,
                "ArksRT/道具/放置 Orbital 玻璃玫瑰…", "ArksRT.GlassRose.Editor.GlassRoseWorldInstaller");
            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox("从对应管理窗口开始即可。导出、旧版兼容及维护工具在各插件的“高级”菜单中。", MessageType.Info);
            if (GUILayout.Button("刷新场景状态")) RefreshStatus();
            EditorGUILayout.EndScrollView();
        }

        private void DrawYamaModules()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("YamaPlayer 模块", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Yamaplayer_Fullscreen_Support  ·  " + (availableTypes.Contains("Serif.Gimmick.Editor.YamaViewSetup") ? "已导入" : "待导入"));
            EditorGUILayout.LabelField("YamaPlayer_Remote_Playlist_Support  ·  " + (availableTypes.Contains("Serif.Gimmick.Editor.RemotePlaylistSetupWizard") ? "已导入" : "待导入"));
            if (managers.Length == 0)
                EditorGUILayout.HelpBox("将 YamaPlayer 预制体放入当前场景后，即可在模块管理器中添加、设置、启停或删除模块。", MessageType.Info);
            else
            {
                int index = Array.IndexOf(managers, playerManager);
                playerManager = managers[EditorGUILayout.Popup("目标播放器", Math.Max(0, index), managerNames)];
                if (GUILayout.Button("打开此播放器的模块管理器", GUILayout.Height(28)))
                {
                    if (ActiveEditorTracker.sharedTracker.isLocked) ShowNotification(new GUIContent("请先解锁 Inspector。"));
                    else { Selection.activeGameObject = playerManager.gameObject; EditorGUIUtility.PingObject(playerManager.gameObject); }
                }
            }
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(6);
        }

        private void DrawTool(string title, string description, int count, string menu, string windowType)
        {
            bool available = availableTypes.Contains(windowType);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(description, EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField(!available ? "尚未导入插件" : count == 0 ? "当前场景尚未安装" : "当前场景已安装：" + count, EditorStyles.miniLabel);
            using (new EditorGUI.DisabledScope(!available || EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("管理" + title, GUILayout.Height(28)))
                    if (!EditorApplication.ExecuteMenuItem(menu))
                        ShowNotificationOnFocusedWindow("入口尚未就绪，请等待 Unity 编译完成。");
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(6);
        }

        private static void ShowNotificationOnFocusedWindow(string text)
        {
            if (focusedWindow != null) focusedWindow.ShowNotification(new GUIContent(text));
        }
    }
}
