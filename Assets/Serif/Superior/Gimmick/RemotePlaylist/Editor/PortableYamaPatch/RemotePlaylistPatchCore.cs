using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ArksRT.RemotePlaylist.Compatibility
{
    // Kept free of Unity APIs so the same validation and write path also works before import.
    [Serializable]
    public class PatchManifest
    {
        public int formatVersion;
        public string package;
        public string version;
        public PatchEntry[] files;
    }

    [Serializable]
    public class PatchEntry
    {
        public string path;
        public string beforeSha256;
        public string afterSha256;
        public PatchEdit[] edits;
    }

    [Serializable]
    public class PatchEdit
    {
        public int offset;
        public int remove;
        public string insert;
    }

    public class PatchChange
    {
        public string RelativePath { get; private set; }
        internal readonly string Target;
        internal readonly byte[] Original;
        internal readonly byte[] Updated;

        internal PatchChange(string relative, string target, byte[] original, byte[] updated)
        {
            RelativePath = relative;
            Target = target;
            Original = original;
            Updated = updated;
        }
    }

    public static class PatchTools
    {
        private static readonly string[] Paths = {
            "Runtime/Internal/Playlist/Playlist.cs",
            "Runtime/Internal/UI/UIController.cs",
            "Runtime/Internal/UI/UIController.Playlist.cs",
            "Editor/Playlist/PlaylistBuildProcess.cs"
        };

        private static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        public static PatchChange[] Prepare(string packageRoot, PatchManifest manifest, string package, string version)
        {
            if (manifest == null || manifest.formatVersion != 1 || manifest.package != "net.kwxxw.yama-stream" ||
                manifest.version != "2.0.0-beta.7" || manifest.package != package || manifest.version != version)
                throw new InvalidDataException("This patch requires net.kwxxw.yama-stream 2.0.0-beta.7.");
            var remaining = new HashSet<string>(Paths, StringComparer.Ordinal);
            if (manifest.files == null || manifest.files.Length != remaining.Count)
                throw new InvalidDataException("Invalid patch manifest. Download a fresh copy of the extension.");

            var changes = new List<PatchChange>();
            foreach (var entry in manifest.files)
            {
                if (entry == null || !remaining.Remove(entry.path) || entry.edits == null || entry.edits.Length == 0)
                    throw new InvalidDataException("Unexpected patch file or missing edits in manifest.");
                string target = Path.Combine(packageRoot, entry.path);
                byte[] original = File.ReadAllBytes(target);
                string hash = Hash(original);
                if (hash == entry.afterSha256) continue;
                if (hash != entry.beforeSha256)
                    throw new InvalidDataException("Unrecognized or locally modified file: " + entry.path +
                        ". Preserve your changes and restore the official beta.7 file before applying the patch.");
                using (var output = new MemoryStream())
                {
                    int position = 0;
                    foreach (var edit in entry.edits)
                    {
                        if (edit == null || edit.offset < position || edit.offset > original.Length || edit.remove < 0 ||
                            edit.remove > original.Length - edit.offset || edit.insert == null)
                            throw new InvalidDataException("Invalid patch edit for " + entry.path);
                        output.Write(original, position, edit.offset - position);
                        byte[] added = Encoding.UTF8.GetBytes(edit.insert);
                        output.Write(added, 0, added.Length);
                        position = edit.offset + edit.remove;
                    }
                    output.Write(original, position, original.Length - position);
                    byte[] updated = output.ToArray();
                    if (Hash(updated) != entry.afterSha256)
                        throw new InvalidDataException("Patch output checksum failed for " + entry.path);
                    changes.Add(new PatchChange(entry.path, target, original, updated));
                }
            }
            return changes.ToArray();
        }

        private static void VerifyCurrent(string path, byte[] expected)
        {
            if (Hash(File.ReadAllBytes(path)) != Hash(expected))
                throw new IOException("File changed since verification: " + path);
        }

        private static void ReplaceFile(string target, byte[] expected, byte[] updated)
        {
            string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, updated);
                VerifyCurrent(target, expected);
                File.Replace(temporary, target, null);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        public static void Apply(string backupRoot, PatchChange[] changes)
        {
            if (changes.Length == 0) return;
            if (Directory.Exists(backupRoot)) throw new IOException("Backup directory already exists: " + backupRoot);
            foreach (var change in changes)
            {
                VerifyCurrent(change.Target, change.Original);
                string backup = Path.Combine(backupRoot, change.RelativePath);
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                using (var file = new FileStream(backup, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    file.Write(change.Original, 0, change.Original.Length);
            }
            int applied = 0;
            try
            {
                foreach (var change in changes)
                {
                    ReplaceFile(change.Target, change.Original, change.Updated);
                    applied++;
                }
            }
            catch (Exception failure)
            {
                var rollbackErrors = new List<Exception>();
                while (applied > 0)
                {
                    var change = changes[--applied];
                    try { ReplaceFile(change.Target, change.Updated, change.Original); }
                    catch (Exception rollback) { rollbackErrors.Add(rollback); }
                }
                if (rollbackErrors.Count == 0) throw;
                rollbackErrors.Insert(0, failure);
                throw new AggregateException("Patch failed. Check the originals in " + backupRoot, rollbackErrors);
            }
        }
    }
}
