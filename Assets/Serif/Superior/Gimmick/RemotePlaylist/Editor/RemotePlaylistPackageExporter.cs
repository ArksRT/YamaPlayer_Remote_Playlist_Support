using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Serif.Gimmick.Editor
{
    public static class RemotePlaylistPackageExporter
    {
        public const string PackageRoot = "Assets/Serif/Superior/Gimmick/RemotePlaylist";
        public const string DefaultFileName = "YamaPlayer_Remote_Playlist_Support.unitypackage";
        public const string PatchRoot = PackageRoot + "/Editor/PortableYamaPatch";
        public const string SharedManagerPath = "Assets/ArksRT/Editor/ArksRTPluginManager.cs";
        private static readonly string[] PatchFiles =
            { "Apply-YamaPatch.ps1", "patch-manifest.json", "RemotePlaylistPatchCore.cs", "README.txt" };

        [MenuItem("ArksRT/播放器/高级/导出为 .unitypackage…", false, 100)]
        public static void ExportUnityPackage()
        {
            string defaultDir = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
            string path = EditorUtility.SaveFilePanel("导出在线歌单与 Yama 导入前补丁", defaultDir, DefaultFileName, "unitypackage");
            if (string.IsNullOrEmpty(path)) return;
            try { ExportTo(path); EditorUtility.RevealInFinder(path); }
            catch (Exception error) { EditorUtility.DisplayDialog("导出未完成", error.Message, "确定"); }
        }

        public static string[] GetExportRoots()
        {
            var roots = new List<string>
            {
                PackageRoot + "/Editor", PackageRoot + "/Docs", RemotePlaylistEditorUtils.PrefabPath,
                PackageRoot + "/Localization.Editor.json", PackageRoot + "/RemotePlaylistCompatibility.cs", PackageRoot + "/RemotePlaylistFooterMount.cs",
                PackageRoot + "/README.md", PackageRoot + "/README_zh.md",
                PackageRoot + "/RemotePlaylist_ServerGuide.md",
                PackageRoot + "/RemotePlaylistLoader.cs", PackageRoot + "/RemotePlaylistLoader.asset",
                PackageRoot + "/RemotePlaylistSlot.cs", PackageRoot + "/RemotePlaylistSlot.asset",
                PackageRoot + "/RemotePlaylistRefreshButton.cs"
            };
            if (File.Exists(SharedManagerPath)) roots.Add(SharedManagerPath);
            return roots.ToArray();
        }

        public static string[] CollectExportAssets()
        {
            var assets = new HashSet<string>(StringComparer.Ordinal);
            foreach (string root in GetExportRoots())
            {
                if (Directory.Exists(root))
                {
                    foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                    {
                        string asset = file.Replace('\\', '/');
                        if (asset.StartsWith(PatchRoot + "/", StringComparison.Ordinal) &&
                            !PatchFiles.Contains(asset.Substring(PatchRoot.Length + 1))) continue;
                        if (!asset.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) assets.Add(asset);
                    }
                }
                else if (File.Exists(root)) assets.Add(root);
                else throw new FileNotFoundException("导出资源不完整：" + root);
            }
            foreach (string asset in AssetDatabase.GetDependencies(assets.ToArray(), true))
            {
                if (!asset.StartsWith("Assets/", StringComparison.Ordinal) || AssetDatabase.IsValidFolder(asset)) continue;
                if (asset.StartsWith("Assets/VRCSDK/", StringComparison.Ordinal) || asset.StartsWith("Assets/UdonSharp/", StringComparison.Ordinal)) continue;
                if (asset.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) &&
                    !asset.StartsWith(PackageRoot + "/", StringComparison.Ordinal) && asset != SharedManagerPath)
                    throw new InvalidOperationException("歌单包引用了其他插件源码，请先检查依赖：" + asset);
                if (asset.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) ||
                    (asset.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) && asset != RemotePlaylistEditorUtils.PrefabPath) ||
                    asset.Contains("/Scenes/") || asset.Contains("UserData/"))
                    throw new InvalidOperationException("歌单程序资产意外引用场景/实例数据，已停止导出：" + asset);
                assets.Add(asset);
            }
            // Only the discoverable, unconfigured module prefab belongs in a reusable package.
            return assets.OrderBy(value => value, StringComparer.Ordinal).ToArray();
        }

        public static void ExportTo(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("请选择导出路径。");
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请退出运行模式并等待 Unity 完成编译/导入。");
            string absolute = Path.GetFullPath(path);
            if (!absolute.EndsWith(".unitypackage", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("扩展名必须为 .unitypackage。");
            if (PatchFiles.Any(name => !File.Exists(Path.Combine(PatchRoot, name))))
                throw new FileNotFoundException("缺少 Yama 导入前补丁文件。");
            string companion = Path.Combine(Path.GetDirectoryName(absolute), Path.GetFileNameWithoutExtension(absolute) + "-YamaPatch");
            if (Directory.Exists(companion) && Directory.GetFileSystemEntries(companion)
                    .Any(entry => !PatchFiles.Contains(Path.GetFileName(entry)) || Directory.Exists(entry)))
                throw new IOException("已有同名补丁目录包含其他文件。请选择新的导出目录。");
            string[] assets = CollectExportAssets();
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            AssetDatabase.ExportPackage(assets, absolute, ExportPackageOptions.Default);
            if (!File.Exists(absolute)) throw new IOException("Unity 未生成导出文件。");
            // This copy is intentionally outside the package so it works BEFORE extension C# compilation.
            Directory.CreateDirectory(companion);
            foreach (string name in PatchFiles)
            {
                File.Copy(Path.Combine(PatchRoot, name), Path.Combine(companion, name), true);
            }
            File.WriteAllLines(Path.ChangeExtension(absolute, ".assets.txt"), assets);
            Debug.Log("[YamaPlayer Remote Playlist] Exported: " + absolute + "\nPre-import patch: " + companion);
        }

        [MenuItem("ArksRT/播放器/高级/导出为 .unitypackage…", true)]
        private static bool ExportValidate() => AssetDatabase.IsValidFolder(PackageRoot);
    }
}

