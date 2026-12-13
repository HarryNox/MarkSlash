using System.Collections.Generic;
using UnityEngine;

namespace MarkSlash.Tests
{
    public static class StrokeFactory
    {
        public static List<Vector2> Densify(IReadOnlyList<Vector2> points, int perSegment = 20)
        {
            var result = new List<Vector2>();
            for (int i = 0; i < points.Count - 1; i++)
            {
                for (int k = 0; k < perSegment; k++)
                {
                    float t = (float)k / perSegment;
                    result.Add(points[i] + (points[i + 1] - points[i]) * t);
                }
            }
            result.Add(points[points.Count - 1]);
            return result;
        }

        public static List<Vector2> Transform(IReadOnlyList<Vector2> points, float scale = 1f, Vector2 offset = default,
            float rotationDeg = 0f, float stretchX = 1f, float stretchY = 1f)
        {
            float r = rotationDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(r), sin = Mathf.Sin(r);
            var result = new List<Vector2>(points.Count);
            foreach (var p in points)
            {
                var s = new Vector2(p.x * stretchX, p.y * stretchY) * scale;
                result.Add(new Vector2(s.x * cos - s.y * sin, s.x * sin + s.y * cos) + offset);
            }
            return result;
        }

        public static List<Vector2> Reverse(IReadOnlyList<Vector2> points)
        {
            var result = new List<Vector2>(points);
            result.Reverse();
            return result;
        }

        // Smooth low-frequency wobble plus small per-point noise, relative to the stroke size.
        public static List<Vector2> Distort(IReadOnlyList<Vector2> points, float amount, int seed)
        {
            var random = new System.Random(seed);
            float phaseX = (float)random.NextDouble() * 6.28f;
            float phaseY = (float)random.NextDouble() * 6.28f;
            var result = new List<Vector2>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                float t = (float)i / Mathf.Max(1, points.Count - 1);
                float wobbleX = Mathf.Sin(t * 7f + phaseX) * amount;
                float wobbleY = Mathf.Sin(t * 5f + phaseY) * amount;
                float noiseX = ((float)random.NextDouble() - 0.5f) * amount * 0.5f;
                float noiseY = ((float)random.NextDouble() - 0.5f) * amount * 0.5f;
                result.Add(points[i] + new Vector2(wobbleX + noiseX, wobbleY + noiseY));
            }
            return result;
        }

        public static List<Vector2> Zigzag(int teeth, float width, float height)
        {
            var points = new List<Vector2>();
            for (int i = 0; i <= teeth; i++)
                points.Add(new Vector2(width * i / teeth, i % 2 == 0 ? 0f : height));
            return Densify(points);
        }

        public static List<Vector2> Spiral(float turns, float radius)
        {
            var points = new List<Vector2>();
            int n = (int)(turns * 40);
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n;
                float a = t * turns * Mathf.PI * 2f;
                points.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius * t));
            }
            return points;
        }

        public static List<Vector2> RandomWalk(int steps, float stepSize, int seed)
        {
            var random = new System.Random(seed);
            var points = new List<Vector2> { Vector2.zero };
            var p = Vector2.zero;
            for (int i = 0; i < steps; i++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f;
                p = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * stepSize;
                points.Add(p);
            }
            return Densify(points, 6);
        }
    }
}
