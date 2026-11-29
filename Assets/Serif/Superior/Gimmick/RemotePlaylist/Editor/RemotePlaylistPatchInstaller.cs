using System;
using System.IO;
using System.Linq;
using ArksRT.RemotePlaylist.Compatibility;
using UnityEditor;
using UnityEngine;

namespace Serif.Gimmick.Editor
{
    internal static class RemotePlaylistPatchInstaller
    {
        [Serializable] private class PackageInfo { public string name; public string version; }

        public static string Inspect()
        {
            bool chinese = RemotePlaylistLocalization.IsChinese;
            string project = Path.GetDirectoryName(Application.dataPath);
            string patchRoot = Path.Combine(project, RemotePlaylistPackageExporter.PatchRoot);
            var manifest = JsonUtility.FromJson<PatchManifest>(File.ReadAllText(Path.Combine(patchRoot, "patch-manifest.json")));
            string packageRoot = Path.Combine(project, "Packages", "net.kwxxw.yama-stream");
            string packageJson = Path.Combine(packageRoot, "package.json");
            if (!File.Exists(packageJson))
                throw new InvalidOperationException(chinese ? "请先在 Packages/net.kwxxw.yama-stream 安装官方 beta.7 可编辑副本。" :
                    "Install an editable copy of the official beta.7 package under Packages/net.kwxxw.yama-stream.");
            var info = JsonUtility.FromJson<PackageInfo>(File.ReadAllText(packageJson));
            var changes = PatchTools.Prepare(packageRoot, manifest, info.name, info.version);
            if (changes.Length == 0) return chinese ? "四个文件均已通过兼容补丁校验。" : "All four files match the verified patch.";
            string backupRoot = Path.Combine(project, "Backups", "ArksRTYamaPatch", Guid.NewGuid().ToString("N"));
            string description = chinese ? "下列原版文件可以应用增量补丁。原件将备份至" :
                "These original files can be patched. Originals will be backed up to";
            if (!EditorUtility.DisplayDialog("YamaPlayer beta.7", description + "\n" + backupRoot + "\n\n" +
                    string.Join("\n", changes.Select(item => item.RelativePath)), chinese ? "备份并应用" : "Back up and apply",
                    chinese ? "取消" : "Cancel"))
                return chinese ? "检查已完成，当前文件已保留。" : "Check complete. Current files retained.";

            AssetDatabase.StartAssetEditing();
            try { PatchTools.Apply(backupRoot, changes); }
            finally { AssetDatabase.StopAssetEditing(); AssetDatabase.Refresh(); }
            return (chinese ? "补丁已应用。原文件备份在 " : "Patch applied. Original files are in ") + backupRoot;
        }
    }
}
