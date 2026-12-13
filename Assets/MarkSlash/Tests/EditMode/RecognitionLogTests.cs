using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MarkSlash.Editor;
using MarkSlash.Recognition;
using NUnit.Framework;
using UnityEngine;

namespace MarkSlash.Tests
{
    public class RecognitionLogTests
    {
        string _dir;
        UnistrokeRecognizer _recognizer;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Application.temporaryCachePath, "markslash-log-tests", Guid.NewGuid().ToString("N"));
            _recognizer = UnistrokeRecognizer.CreateDefault();
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir))
                Directory.Delete(_dir, true);
        }

        string SavePath => Path.Combine(_dir, "progress.json");
        List<Vector2> _lastStroke;

        RecognitionLogEntry Entry(SymbolId drawn, bool tutorial = false, SymbolId? expected = null)
        {
            var points = StrokeFactory.Transform(StrokeFactory.Densify(SymbolShapes.Get(drawn)), 300f, new Vector2(400f, 700f));
            _lastStroke = points;
            var result = _recognizer.Recognize(points);
            return RecognitionLogEntry.Create(result, points, new Rect(40f, 0f, 720f, 1280f), 3, tutorial, expected, 0.42f,
                _recognizer.MinScore, _recognizer.MinMargin, new DateTime(2026, 12, 13, 1, 2, 3, DateTimeKind.Utc));
        }

        [Test]
        public void NothingIsWrittenWhileDisabled()
        {
            var log = new RecognitionLog(RecognitionLog.PathNextTo(SavePath));
            Assert.IsFalse(log.Enabled, "off by default");
            Assert.IsFalse(log.Write(Entry(SymbolId.V)));
            Assert.IsFalse(Directory.Exists(Path.Combine(_dir, RecognitionLog.DirectoryName)), "not even the folder is made");
        }

        [Test]
        public void FirstWriteCreatesTheFolderNextToTheSaveFile()
        {
            Assert.IsFalse(Directory.Exists(_dir), "a first launch has no folder at all");
            var log = new RecognitionLog(RecognitionLog.PathNextTo(SavePath)) { Enabled = true };
            Assert.AreEqual(Path.Combine(_dir, "RecognitionLog", "recognition.jsonl"), log.Path);
            Assert.IsTrue(log.Write(Entry(SymbolId.V)));
            Assert.IsTrue(log.Write(Entry(SymbolId.Circle)));
            var lines = File.ReadAllLines(log.Path);
            Assert.AreEqual(2, lines.Length, "one JSON object per line");
            var entries = RecognitionLog.Read(log.Path);
            Assert.AreEqual("V", entries[0].symbol);
            Assert.AreEqual("Circle", entries[1].symbol);
        }

        [Test]
        public void EntryKeepsStrokeResultAndRunnerUp()
        {
            var e = Entry(SymbolId.Triangle, true, SymbolId.Triangle);
            Assert.AreEqual(RecognitionLogEntry.CurrentFormat, e.v);
            Assert.AreEqual("2026-12-13T01:02:03.000Z", e.time);
            Assert.AreEqual(3, e.stage);
            Assert.AreEqual("tutorial", e.mode);
            Assert.AreEqual("Triangle", e.expected);
            Assert.IsTrue(e.success);
            Assert.AreEqual("Triangle", e.symbol);
            Assert.AreEqual("Triangle", e.candidate);
            Assert.Greater(e.score, 0.8f);
            Assert.IsNotEmpty(e.runnerUp);
            Assert.AreNotEqual("Triangle", e.runnerUp);
            Assert.AreEqual(e.score - e.runnerUpScore, e.margin, 0.002f);
            Assert.AreEqual(0.8f, e.minScore);
            Assert.AreEqual(0.03f, e.minMargin);
            Assert.AreEqual(0.42f, e.duration);
            Assert.AreEqual(720f, e.width);
            Assert.AreEqual(1280f, e.height);
            var points = e.Points();
            Assert.Greater(points.Count, 10);
            Assert.AreEqual(_lastStroke.Count, points.Count);
            Assert.AreEqual(_lastStroke[0].x - 40f, points[0].x, 0.06f, "points are relative to the game view");
            Assert.AreEqual(_lastStroke[0].y, points[0].y, 0.06f);

            var replay = _recognizer.Recognize(points);
            Assert.AreEqual(SymbolId.Triangle, replay.Symbol, "a logged stroke can be recognized again");
        }

        [Test]
        public void RejectedStrokeStillNamesTheClosestSymbol()
        {
            var zigzag = StrokeFactory.Transform(StrokeFactory.Zigzag(6, 1f, 0.4f), 300f);
            var result = _recognizer.Recognize(zigzag);
            Assert.IsFalse(result.Success);
            var e = RecognitionLogEntry.Create(result, zigzag, new Rect(0, 0, 720, 1280), 1, false, null, 0.3f, 0.8f, 0.03f, DateTime.UtcNow);
            Assert.AreEqual("play", e.mode);
            Assert.AreEqual("", e.expected);
            Assert.AreEqual("", e.symbol);
            Assert.IsNotEmpty(e.candidate);
            Assert.IsNotEmpty(e.runnerUp);
        }

        [Test]
        public void FieldsMatchTheTableInBuildDoc()
        {
            var doc = File.ReadAllText(Path.Combine(Application.dataPath, "..", "docs", "BUILD.md"));
            var section = Regex.Match(doc, "<!-- recognition-log-fields -->(.*?)<!-- /recognition-log-fields -->", RegexOptions.Singleline);
            Assert.IsTrue(section.Success, "docs/BUILD.md has the field table");
            var documented = Regex.Matches(section.Groups[1].Value, @"^\|\s*`(\w+)`", RegexOptions.Multiline)
                .Cast<Match>().Select(m => m.Groups[1].Value).ToList();

            var line = JsonUtility.ToJson(Entry(SymbolId.Z));
            var written = Regex.Matches(line, "\"(\\w+)\":").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            CollectionAssert.AreEqual(written, documented, "same fields, same order");
        }

        [Test]
        public void FileSizeIsCappedByRotation()
        {
            var log = new RecognitionLog(RecognitionLog.PathNextTo(SavePath)) { Enabled = true, MaxBytes = 64 * 1024, MaxFiles = 3 };
            var entry = Entry(SymbolId.Circle);
            for (int i = 0; i < 300; i++)
            {
                entry.stage = i + 1;
                Assert.IsTrue(log.Write(entry));
            }

            var files = Directory.GetFiles(Path.GetDirectoryName(log.Path));
            CollectionAssert.AreEquivalent(new[] { log.RotatedPath(0), log.RotatedPath(1), log.RotatedPath(2) }, files);
            foreach (var f in files)
                Assert.LessOrEqual(new FileInfo(f).Length, log.MaxBytes, f);

            var all = log.ReadAll();
            Assert.Greater(all.Count, 3);
            Assert.AreEqual(300, all[all.Count - 1].stage, "the newest stroke is kept");
            for (int i = 1; i < all.Count; i++)
                Assert.AreEqual(all[i - 1].stage + 1, all[i].stage, "oldest first, nothing lost between files");
        }

        [Test]
        public void DefaultCapIsAFewMegabytes()
        {
            var log = new RecognitionLog("unused");
            Assert.LessOrEqual(log.MaxBytes * log.MaxFiles, 4L * 1024 * 1024);
        }

        [Test]
        public void ReadSkipsBrokenLines()
        {
            Directory.CreateDirectory(_dir);
            var path = Path.Combine(_dir, "recognition.jsonl");
            File.WriteAllText(path, JsonUtility.ToJson(Entry(SymbolId.V)) + "\n{broken\n\n" + JsonUtility.ToJson(Entry(SymbolId.Z)).Substring(0, 30));
            var entries = RecognitionLog.Read(path);
            Assert.AreEqual("V", entries[0].symbol);
            Assert.LessOrEqual(entries.Count, 2);
        }

        [Test]
        public void AnalysisSweepsThresholdsAndCountsTutorialMistakes()
        {
            var entries = new List<RecognitionLogEntry>
            {
                Entry(SymbolId.V, true, SymbolId.V),
                Entry(SymbolId.Caret, true, SymbolId.V),
                Entry(SymbolId.Circle),
            };
            var analysis = new RecognitionLogAnalysis(entries, _recognizer);
            Assert.AreEqual(3, analysis.Strokes.Count);
            var current = analysis.Evaluate(0.8f, 0.03f);
            Assert.AreEqual(3, current.Accepted);
            Assert.AreEqual(1, current.LabelledCorrect);
            Assert.AreEqual(1, current.LabelledWrong, "a caret drawn when V was asked for");
            Assert.AreEqual(0, current.LabelledRejected);
            var strict = analysis.Evaluate(1.01f, 0f);
            Assert.AreEqual(0, strict.Accepted);
            Assert.AreEqual(2, strict.LabelledRejected);

            var report = analysis.Report();
            StringAssert.Contains("Strokes: 3", report);
            StringAssert.Contains("<- current", report);
        }

        [Test]
        public void ReportReadsAFolderOfRotatedFiles()
        {
            var log = new RecognitionLog(RecognitionLog.PathNextTo(SavePath)) { Enabled = true, MaxBytes = 8 * 1024 };
            for (int i = 0; i < 20; i++)
                log.Write(Entry(SymbolId.Horizontal));
            var entries = RecognitionLogReport.Load(Path.GetDirectoryName(log.Path));
            Assert.AreEqual(log.ReadAll().Count, entries.Count);
        }
    }
}
