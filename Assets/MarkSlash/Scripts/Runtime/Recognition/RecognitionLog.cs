using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace MarkSlash.Recognition
{
    // One line of the recognition log (JSON Lines). See docs/BUILD.md for the field list.
    [Serializable]
    public class RecognitionLogEntry
    {
        public const int CurrentFormat = 1;

        public int v = CurrentFormat;
        public string time;
        public int stage;
        public string mode;
        public string expected;
        public bool success;
        public string symbol;
        public string candidate;
        public float score;
        public string runnerUp;
        public float runnerUpScore;
        public float margin;
        public float minScore;
        public float minMargin;
        public float duration;
        public float width;
        public float height;
        public float[] points;

        public static RecognitionLogEntry Create(RecognitionResult result, IReadOnlyList<Vector2> points, Rect viewport,
            int stage, bool tutorial, SymbolId? expected, float duration, float minScore, float minMargin, DateTime utcNow)
        {
            var flat = new float[points.Count * 2];
            for (int i = 0; i < points.Count; i++)
            {
                flat[i * 2] = Round(points[i].x - viewport.xMin);
                flat[i * 2 + 1] = Round(points[i].y - viewport.yMin);
            }
            return new RecognitionLogEntry
            {
                time = utcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                stage = stage,
                mode = tutorial ? "tutorial" : "play",
                expected = expected.HasValue ? expected.Value.ToString() : "",
                success = result.Success,
                symbol = result.Success ? result.Symbol.ToString() : "",
                candidate = result.Candidate.ToString(),
                score = Round3(result.Score),
                runnerUp = result.HasRunnerUp ? result.RunnerUp.ToString() : "",
                runnerUpScore = Round3(result.RunnerUpScore),
                margin = Round3(result.Margin),
                minScore = minScore,
                minMargin = minMargin,
                duration = Round3(duration),
                width = viewport.width,
                height = viewport.height,
                points = flat,
            };
        }

        public List<Vector2> Points()
        {
            var list = new List<Vector2>();
            if (points == null)
                return list;
            for (int i = 0; i + 1 < points.Length; i += 2)
                list.Add(new Vector2(points[i], points[i + 1]));
            return list;
        }

        static float Round(float value) => Mathf.Round(value * 10f) / 10f;
        static float Round3(float value) => Mathf.Round(value * 1000f) / 1000f;
    }

    // Appends recognition results to a file on the device. Nothing is written while disabled.
    // When the file would grow past MaxBytes it becomes recognition.1.jsonl, the older one
    // recognition.2.jsonl, and so on up to MaxFiles files in total.
    public sealed class RecognitionLog
    {
        public const string DirectoryName = "RecognitionLog";
        public const string FileName = "recognition.jsonl";
        public const long DefaultMaxBytes = 1024 * 1024;
        public const int DefaultMaxFiles = 3;

        public string Path { get; }
        public bool Enabled { get; set; }
        public long MaxBytes { get; set; } = DefaultMaxBytes;
        public int MaxFiles { get; set; } = DefaultMaxFiles;

        public RecognitionLog(string path)
        {
            Path = path;
        }

        // The log sits next to the save file.
        public static string PathNextTo(string saveFilePath)
        {
            var dir = System.IO.Path.GetDirectoryName(saveFilePath) ?? "";
            return System.IO.Path.Combine(dir, DirectoryName, FileName);
        }

        public string RotatedPath(int index) =>
            index == 0 ? Path : System.IO.Path.ChangeExtension(Path, null) + "." + index + ".jsonl";

        public bool Write(RecognitionLogEntry entry)
        {
            if (!Enabled || entry == null)
                return false;
            var line = JsonUtility.ToJson(entry) + "\n";
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
                var info = new FileInfo(Path);
                if (info.Exists && info.Length > 0 && info.Length + Encoding.UTF8.GetByteCount(line) > MaxBytes)
                    Rotate();
                File.AppendAllText(Path, line, new UTF8Encoding(false));
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not write the recognition log {Path}: {e.Message}");
                return false;
            }
        }

        void Rotate()
        {
            int last = Mathf.Max(1, MaxFiles) - 1;
            if (last == 0)
            {
                File.Delete(Path);
                return;
            }
            if (File.Exists(RotatedPath(last)))
                File.Delete(RotatedPath(last));
            for (int i = last - 1; i >= 0; i--)
            {
                if (File.Exists(RotatedPath(i)))
                    File.Move(RotatedPath(i), RotatedPath(i + 1));
            }
        }

        // Oldest first.
        public static List<RecognitionLogEntry> Read(string path)
        {
            var entries = new List<RecognitionLogEntry>();
            if (!File.Exists(path))
                return entries;
            foreach (var line in File.ReadAllLines(path))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;
                try
                {
                    var entry = JsonUtility.FromJson<RecognitionLogEntry>(line);
                    if (entry != null)
                        entries.Add(entry);
                }
                catch (ArgumentException)
                {
                }
            }
            return entries;
        }

        public List<RecognitionLogEntry> ReadAll()
        {
            var entries = new List<RecognitionLogEntry>();
            for (int i = Mathf.Max(1, MaxFiles) - 1; i >= 0; i--)
                entries.AddRange(Read(RotatedPath(i)));
            return entries;
        }
    }
}
