using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using MarkSlash.Recognition;

namespace MarkSlash.Editor
{
    // Re-runs the current recognizer on logged strokes and shows how other thresholds would have
    // judged them. Tutorial strokes carry the symbol the player meant, so they also count mistakes.
    public sealed class RecognitionLogAnalysis
    {
        public struct Outcome
        {
            public float MinScore;
            public float MinMargin;
            public int Accepted;
            public int LabelledCorrect;
            public int LabelledWrong;
            public int LabelledRejected;
        }

        public struct Stroke
        {
            public RecognitionLogEntry Entry;
            public SymbolId Candidate;
            public float Score;
            public float Margin;
            public bool HasLabel;
            public SymbolId Label;
        }

        public static readonly float[] ScoreSteps = { 0.70f, 0.72f, 0.74f, 0.76f, 0.78f, 0.80f, 0.82f, 0.84f, 0.86f, 0.88f, 0.90f };
        public static readonly float[] MarginSteps = { 0f, 0.01f, 0.02f, 0.03f, 0.04f, 0.05f };

        public readonly List<Stroke> Strokes = new List<Stroke>();
        public readonly List<Outcome> Outcomes = new List<Outcome>();
        public float CurrentMinScore { get; }
        public float CurrentMinMargin { get; }

        public RecognitionLogAnalysis(IEnumerable<RecognitionLogEntry> entries, UnistrokeRecognizer recognizer)
        {
            CurrentMinScore = recognizer.MinScore;
            CurrentMinMargin = recognizer.MinMargin;
            foreach (var e in entries)
            {
                var points = e.Points();
                if (points.Count < 2)
                    continue;
                var r = recognizer.Recognize(points);
                var stroke = new Stroke { Entry = e, Candidate = r.Candidate, Score = r.Score, Margin = r.Margin };
                if (e.mode == "tutorial" && Enum.TryParse(e.expected, out SymbolId label))
                {
                    stroke.HasLabel = true;
                    stroke.Label = label;
                }
                Strokes.Add(stroke);
            }

            foreach (var minScore in ScoreSteps)
            {
                foreach (var minMargin in MarginSteps)
                    Outcomes.Add(Evaluate(minScore, minMargin));
            }
        }

        public static bool Accepts(Stroke s, float minScore, float minMargin) => s.Score >= minScore && s.Margin >= minMargin;

        public Outcome Evaluate(float minScore, float minMargin)
        {
            var o = new Outcome { MinScore = minScore, MinMargin = minMargin };
            foreach (var s in Strokes)
            {
                bool accepted = Accepts(s, minScore, minMargin);
                if (accepted)
                    o.Accepted++;
                if (!s.HasLabel)
                    continue;
                if (!accepted)
                    o.LabelledRejected++;
                else if (s.Candidate == s.Label)
                    o.LabelledCorrect++;
                else
                    o.LabelledWrong++;
            }
            return o;
        }

        public string Report()
        {
            var sb = new StringBuilder();
            var inv = CultureInfo.InvariantCulture;
            int labelled = 0;
            foreach (var s in Strokes)
                if (s.HasLabel)
                    labelled++;
            sb.AppendLine($"Strokes: {Strokes.Count} (tutorial, with the intended symbol: {labelled})");
            sb.AppendLine(string.Format(inv, "Current thresholds: MinScore {0:F2}, MinMargin {1:F2}", CurrentMinScore, CurrentMinMargin));
            sb.AppendLine();

            sb.AppendLine("Per candidate symbol: count / accepted now / score avg / margin avg");
            foreach (SymbolId id in Enum.GetValues(typeof(SymbolId)))
            {
                int n = 0, accepted = 0;
                float score = 0f, margin = 0f;
                foreach (var s in Strokes)
                {
                    if (s.Candidate != id)
                        continue;
                    n++;
                    score += s.Score;
                    margin += s.Margin;
                    if (Accepts(s, CurrentMinScore, CurrentMinMargin))
                        accepted++;
                }
                if (n > 0)
                    sb.AppendLine(string.Format(inv, "  {0,-10} {1,5} {2,5} {3,6:F3} {4,6:F3}", id, n, accepted, score / n, margin / n));
            }
            sb.AppendLine();

            sb.AppendLine("Threshold sweep: accepted (all strokes) | tutorial correct / wrong / rejected");
            foreach (var o in Outcomes)
            {
                string mark = Math.Abs(o.MinScore - CurrentMinScore) < 0.001f && Math.Abs(o.MinMargin - CurrentMinMargin) < 0.001f ? " <- current" : "";
                sb.AppendLine(string.Format(inv, "  score>={0:F2} margin>={1:F2}: {2,5} | {3,4} / {4,4} / {5,4}{6}",
                    o.MinScore, o.MinMargin, o.Accepted, o.LabelledCorrect, o.LabelledWrong, o.LabelledRejected, mark));
            }
            sb.AppendLine();

            sb.AppendLine("Near misses (rejected now, score within 0.1 of MinScore):");
            int shown = 0;
            foreach (var s in Strokes)
            {
                if (Accepts(s, CurrentMinScore, CurrentMinMargin) || s.Score < CurrentMinScore - 0.1f)
                    continue;
                sb.AppendLine(string.Format(inv, "  {0} stage {1} {2}: {3} score {4:F3} margin {5:F3}{6}",
                    s.Entry.time, s.Entry.stage, s.Entry.mode, s.Candidate, s.Score, s.Margin,
                    s.HasLabel ? $" (meant {s.Label})" : ""));
                if (++shown >= 50)
                {
                    sb.AppendLine("  ...");
                    break;
                }
            }
            return sb.ToString();
        }
    }
}
