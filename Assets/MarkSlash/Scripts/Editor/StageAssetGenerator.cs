using System.Collections.Generic;
using System.IO;
using MarkSlash.Stages;
using UnityEditor;
using UnityEngine;

namespace MarkSlash.Editor
{
    // Writes stage assets from the difficulty settings. A stage that is marked hand tuned, or
    // that was edited after it was generated, is left as it is (and gets marked hand tuned).
    public static class StageAssetGenerator
    {
        public struct Report
        {
            public int written;
            public int unchanged;
            public int keptHandTuned;
            public int newlyMarkedHandTuned;

            public override string ToString() =>
                $"{written} written, {unchanged} unchanged, {keptHandTuned} hand tuned kept ({newlyMarkedHandTuned} newly marked)";
        }

        public static string StagePath(string folder, int stageNumber) => $"{folder}/Stage{stageNumber:000}.asset";

        public static Report Generate(DifficultySettings settings, string folder, int first, int last, List<StageData> stages)
        {
            var report = new Report();
            EnsureFolder(folder);
            for (int n = first; n <= last; n++)
            {
                string path = StagePath(folder, n);
                var stage = AssetDatabase.LoadAssetAtPath<StageData>(path);
                if (stage != null && !AssetDatabase.Contains(stage))
                    stage = null;

                if (stage != null && IsHandTuned(stage, ref report))
                {
                    stages?.Add(stage);
                    continue;
                }

                var content = StageGenerator.Generate(settings.Evaluate(n));
                string fingerprint = content.Fingerprint();
                if (stage != null && stage.GeneratedFingerprint == fingerprint && stage.ToContent().Fingerprint() == fingerprint)
                {
                    report.unchanged++;
                    stages?.Add(stage);
                    continue;
                }

                if (stage == null)
                {
                    stage = ScriptableObject.CreateInstance<StageData>();
                    AssetDatabase.CreateAsset(stage, path);
                }
                stage.SetContent(content);
                stage.GeneratedFingerprint = fingerprint;
                EditorUtility.SetDirty(stage);
                report.written++;
                stages?.Add(stage);
            }
            AssetDatabase.SaveAssets();
            return report;
        }

        static bool IsHandTuned(StageData stage, ref Report report)
        {
            if (stage.HandTuned)
            {
                report.keptHandTuned++;
                return true;
            }

            string generated = stage.GeneratedFingerprint;
            if (!string.IsNullOrEmpty(generated) && stage.ToContent().Fingerprint() != generated)
            {
                stage.HandTuned = true;
                EditorUtility.SetDirty(stage);
                report.keptHandTuned++;
                report.newlyMarkedHandTuned++;
                return true;
            }
            return false;
        }

        public static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
