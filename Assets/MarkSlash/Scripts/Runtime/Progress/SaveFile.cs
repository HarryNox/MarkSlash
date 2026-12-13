using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace MarkSlash.Progress
{
    public enum LoadStatus
    {
        Loaded,
        Missing,
        Corrupt,
        UnsupportedVersion,
        RestoredFromBackup,
    }

    // Reads and writes SaveData as JSON. Writes go to a temporary file that then replaces the
    // save, so a crash mid-write leaves either the old or the new file, never a partial one.
    public static class SaveFile
    {
        public static string TempPath(string path) => path + ".tmp";
        public static string BackupPath(string path) => path + ".bak";

        // Never throws for bad content; falls back to the backup, then to defaults.
        public static SaveData Load(string path, out LoadStatus status)
        {
            var data = TryRead(path, out status);
            if (data != null)
                return data;

            var backup = TryRead(BackupPath(path), out var backupStatus);
            if (backup != null)
            {
                status = LoadStatus.RestoredFromBackup;
                return backup;
            }
            if (status == LoadStatus.Missing && backupStatus != LoadStatus.Missing)
                status = backupStatus;
            return new SaveData();
        }

        public static SaveData Parse(string json, out LoadStatus status)
        {
            status = LoadStatus.Corrupt;
            if (string.IsNullOrWhiteSpace(json))
                return null;

            var probe = new VersionProbe();
            try
            {
                JsonUtility.FromJsonOverwrite(json, probe);
            }
            catch (Exception)
            {
                return null;
            }
            if (probe.version != SaveData.CurrentVersion)
            {
                status = LoadStatus.UnsupportedVersion;
                return null;
            }

            var data = new SaveData();
            try
            {
                JsonUtility.FromJsonOverwrite(json, data);
            }
            catch (Exception)
            {
                return null;
            }
            data.Sanitize();
            status = LoadStatus.Loaded;
            return data;
        }

        public static void Write(string path, SaveData data)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var tmp = TempPath(path);
            var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data, true));
            using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            if (!File.Exists(path))
            {
                File.Move(tmp, path);
                return;
            }

            try
            {
                File.Replace(tmp, path, BackupPath(path));
            }
            catch (Exception)
            {
                // Some runtimes do not support File.Replace.
                ReplaceByMove(tmp, path, BackupPath(path));
            }
        }

        // The save becomes the backup, then the new file takes its place. A crash in between
        // leaves the backup, which Load falls back to.
        internal static void ReplaceByMove(string tmp, string path, string backup)
        {
            if (File.Exists(path))
            {
                if (File.Exists(backup))
                    File.Delete(backup);
                File.Move(path, backup);
            }
            File.Move(tmp, path);
        }

        static SaveData TryRead(string path, out LoadStatus status)
        {
            if (!File.Exists(path))
            {
                status = LoadStatus.Missing;
                return null;
            }

            string json;
            try
            {
                json = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception)
            {
                status = LoadStatus.Corrupt;
                return null;
            }
            return Parse(json, out status);
        }

        [Serializable]
        class VersionProbe
        {
            public int version;
        }
    }
}
