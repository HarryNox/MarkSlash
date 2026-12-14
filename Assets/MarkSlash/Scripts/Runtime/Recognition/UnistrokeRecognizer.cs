using System.Collections.Generic;
using UnityEngine;

namespace MarkSlash.Recognition
{
    public readonly struct RecognitionResult
    {
        public readonly bool Success;
        public readonly SymbolId Symbol;
        public readonly float Score;
        // The closest symbol even when the stroke was rejected, and the closest different symbol.
        public readonly SymbolId Candidate;
        public readonly bool HasRunnerUp;
        public readonly SymbolId RunnerUp;
        public readonly float RunnerUpScore;

        public RecognitionResult(bool success, SymbolId symbol, float score)
            : this(success, symbol, score, symbol, false, default, 0f)
        {
        }

        public RecognitionResult(bool success, SymbolId symbol, float score, SymbolId candidate, bool hasRunnerUp, SymbolId runnerUp, float runnerUpScore)
        {
            Success = success;
            Symbol = symbol;
            Score = score;
            Candidate = candidate;
            HasRunnerUp = hasRunnerUp;
            RunnerUp = runnerUp;
            RunnerUpScore = runnerUpScore;
        }

        public float Margin => HasRunnerUp ? Score - RunnerUpScore : Score;

        public static RecognitionResult Fail(float score = 0f) => new RecognitionResult(false, default, score);
    }

    // Based on the $1 Unistroke Recognizer (Wobbrock et al. 2007). Differences:
    // - strokes are scaled uniformly by their RMS radius, so lines keep their orientation
    // - rotation is searched only within +-AngleRange, since | and - must stay distinct
    // - templates are also matched reversed, and closed shapes from several start points
    // - V, ^ and Z also have templates with a shorter first or last segment (SymbolShapes.Variants)
    // - the distance includes a small direction term, which rejects zigzags
    // - a match that is too close to a different symbol is rejected
    public sealed class UnistrokeRecognizer
    {
        public const int SampleCount = 64;

        static readonly float Phi = 0.5f * (-1f + Mathf.Sqrt(5f));
        static readonly float HalfDiagonal = 0.5f * Mathf.Sqrt(2f);

        public float AngleRange { get; set; } = 30f * Mathf.Deg2Rad;
        public float AnglePrecision { get; set; } = 2f * Mathf.Deg2Rad;
        public float MinScore { get; set; } = 0.8f;
        public float MinMargin { get; set; } = 0.03f;

        const float NormalizedRadius = 0.35f;
        const float DirectionWeight = 0.25f;

        readonly List<Template> _templates = new List<Template>();

        sealed class Template
        {
            public SymbolId Id;
            public Vector2[] Points;
        }

        public static UnistrokeRecognizer CreateDefault()
        {
            var recognizer = new UnistrokeRecognizer();
            foreach (var id in SymbolShapes.All)
            {
                recognizer.AddTemplate(id, SymbolShapes.Get(id), SymbolShapes.IsClosed(id));
                foreach (var variant in SymbolShapes.Variants(id))
                    recognizer.AddTemplate(id, variant, false);
            }
            return recognizer;
        }

        public void AddTemplate(SymbolId id, IReadOnlyList<Vector2> points, bool closed)
        {
            var normalized = Normalize(points);
            if (normalized == null)
                return;

            AddVariant(id, normalized);
            AddVariant(id, Reversed(normalized));

            if (!closed)
                return;

            const int shifts = 16;
            for (int s = 1; s < shifts; s++)
            {
                var shifted = Shifted(normalized, s * SampleCount / shifts);
                AddVariant(id, shifted);
                AddVariant(id, Reversed(shifted));
            }
        }

        public RecognitionResult Recognize(IReadOnlyList<Vector2> points)
        {
            var normalized = Normalize(points);
            if (normalized == null || _templates.Count == 0)
                return RecognitionResult.Fail();

            float best = float.MaxValue;
            float runnerUp = float.MaxValue;
            SymbolId bestId = default;
            SymbolId runnerUpId = default;
            foreach (var t in _templates)
            {
                float d = DistanceAtBestAngle(normalized, t.Points, -AngleRange, AngleRange, AnglePrecision);
                if (d < best)
                {
                    if (t.Id != bestId)
                    {
                        runnerUp = best;
                        runnerUpId = bestId;
                    }
                    best = d;
                    bestId = t.Id;
                }
                else if (d < runnerUp && t.Id != bestId)
                {
                    runnerUp = d;
                    runnerUpId = t.Id;
                }
            }

            float score = ToScore(best);
            bool hasRunnerUp = runnerUp < float.MaxValue;
            float runnerUpScore = hasRunnerUp ? ToScore(runnerUp) : 0f;
            bool ambiguous = hasRunnerUp && runnerUpScore > score - MinMargin;
            bool success = score >= MinScore && !ambiguous;
            return new RecognitionResult(success, success ? bestId : default, score, bestId, hasRunnerUp, runnerUpId, runnerUpScore);
        }

        static float ToScore(float distance) => 1f - distance / HalfDiagonal;

        void AddVariant(SymbolId id, Vector2[] points)
        {
            _templates.Add(new Template { Id = id, Points = points });
        }

        public static Vector2[] Normalize(IReadOnlyList<Vector2> points)
        {
            if (points == null || points.Count < 2 || PathLength(points) <= Mathf.Epsilon)
                return null;

            var resampled = Resample(points, SampleCount);
            var centroid = Centroid(resampled);

            float sq = 0f;
            foreach (var p in resampled)
            {
                var d = p - centroid;
                sq += d.x * d.x + d.y * d.y;
            }

            float size = Mathf.Sqrt(sq / resampled.Length) / NormalizedRadius;
            if (size <= Mathf.Epsilon)
                return null;

            for (int i = 0; i < resampled.Length; i++)
                resampled[i] = (resampled[i] - centroid) / size;
            return resampled;
        }

        static Vector2[] Resample(IReadOnlyList<Vector2> points, int n)
        {
            float interval = PathLength(points) / (n - 1);
            var result = new Vector2[n];
            int count = 0;
            result[count++] = points[0];

            float accumulated = 0f;
            Vector2 prev = points[0];
            int i = 1;
            while (i < points.Count && count < n)
            {
                Vector2 cur = points[i];
                float d = Vector2.Distance(prev, cur);
                if (d > 0f && accumulated + d >= interval)
                {
                    float t = (interval - accumulated) / d;
                    var q = prev + (cur - prev) * t;
                    result[count++] = q;
                    prev = q;
                    accumulated = 0f;
                }
                else
                {
                    accumulated += d;
                    prev = cur;
                    i++;
                }
            }

            while (count < n)
                result[count++] = points[points.Count - 1];
            return result;
        }

        static float DistanceAtBestAngle(Vector2[] points, Vector2[] template, float a, float b, float threshold)
        {
            float x1 = Phi * a + (1f - Phi) * b;
            float f1 = DistanceAtAngle(points, template, x1);
            float x2 = (1f - Phi) * a + Phi * b;
            float f2 = DistanceAtAngle(points, template, x2);

            while (Mathf.Abs(b - a) > threshold)
            {
                if (f1 < f2)
                {
                    b = x2;
                    x2 = x1;
                    f2 = f1;
                    x1 = Phi * a + (1f - Phi) * b;
                    f1 = DistanceAtAngle(points, template, x1);
                }
                else
                {
                    a = x1;
                    x1 = x2;
                    f1 = f2;
                    x2 = (1f - Phi) * a + Phi * b;
                    f2 = DistanceAtAngle(points, template, x2);
                }
            }
            return Mathf.Min(f1, f2);
        }

        static float DistanceAtAngle(Vector2[] points, Vector2[] template, float radians)
        {
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            float sum = 0f;
            float turn = 0f;
            Vector2 prev = default;
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i];
                var r = new Vector2(p.x * cos - p.y * sin, p.x * sin + p.y * cos);
                sum += Vector2.Distance(r, template[i]);
                if (i > 0)
                {
                    var a = r - prev;
                    var b = template[i] - template[i - 1];
                    float la = a.magnitude, lb = b.magnitude;
                    if (la > 0f && lb > 0f)
                        turn += 1f - (a.x * b.x + a.y * b.y) / (la * lb);
                }
                prev = r;
            }
            return sum / points.Length + DirectionWeight * turn / (points.Length - 1);
        }

        static Vector2 Centroid(Vector2[] points)
        {
            var sum = Vector2.zero;
            foreach (var p in points)
                sum += p;
            return sum / points.Length;
        }

        static float PathLength(IReadOnlyList<Vector2> points)
        {
            float length = 0f;
            for (int i = 1; i < points.Count; i++)
                length += Vector2.Distance(points[i - 1], points[i]);
            return length;
        }

        static Vector2[] Reversed(Vector2[] points)
        {
            var result = (Vector2[])points.Clone();
            System.Array.Reverse(result);
            return result;
        }

        static Vector2[] Shifted(Vector2[] points, int offset)
        {
            // The first and last samples of a closed stroke coincide, so rotate the
            // ring without the duplicated end point and close it again.
            int ring = points.Length - 1;
            var result = new Vector2[points.Length];
            for (int i = 0; i < ring; i++)
                result[i] = points[(i + offset) % ring];
            result[ring] = result[0];
            return result;
        }
    }
}
