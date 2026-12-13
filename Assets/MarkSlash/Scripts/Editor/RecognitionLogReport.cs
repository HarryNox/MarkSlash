using System;
using System.Collections.Generic;
using System.IO;
using MarkSlash.Recognition;
using UnityEditor;
using UnityEngine;

namespace MarkSlash.Editor
{
    public static class RecognitionLogReport
    {
        public const string ReportPath = "Logs/RecognitionReport.txt";

        [MenuItem("Tools/MarkSlash/Analyze Recognition Log...")]
        static void AnalyzeFromMenu()
        {
            var folder = EditorUtility.OpenFolderPanel("Folder with recognition*.jsonl", "", "");
            if (string.IsNullOrEmpty(folder))
                return;
            var report = Analyze(folder);
            Debug.Log(report);
            EditorUtility.RevealInFinder(ReportPath);
        }

        // Unity -batchmode -quit -projectPath . -executeMethod MarkSlash.Editor.RecognitionLogReport.Run -recognitionLog <folder or file>
        public static void Run()
        {
            var source = BuildScript.ArgumentValue("-recognitionLog");
            if (string.IsNullOrEmpty(source))
                throw new ArgumentException("Pass -recognitionLog <folder or .jsonl file>");
            Debug.Log(Analyze(source));
        }

        public static string Analyze(string source)
        {
            var entries = Load(source);
            var report = new RecognitionLogAnalysis(entries, UnistrokeRecognizer.CreateDefault()).Report();
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, report);
            return report;
        }

        public static List<RecognitionLogEntry> Load(string source)
        {
            var entries = new List<RecognitionLogEntry>();
            if (File.Exists(source))
            {
                entries.AddRange(RecognitionLog.Read(source));
                return entries;
            }
            if (!Directory.Exists(source))
                throw new FileNotFoundException(source);
            var files = new List<string>(Directory.GetFiles(source, "recognition*.jsonl", SearchOption.AllDirectories));
            files.Sort(StringComparer.Ordinal);
            foreach (var f in files)
                entries.AddRange(RecognitionLog.Read(f));
            entries.Sort((a, b) => string.CompareOrdinal(a.time, b.time));
            return entries;
        }
    }
}
