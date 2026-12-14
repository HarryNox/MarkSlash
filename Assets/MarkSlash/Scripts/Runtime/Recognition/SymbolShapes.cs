using System.Collections.Generic;
using UnityEngine;

namespace MarkSlash.Recognition
{
    // Canonical stroke for each symbol, in a y-up space roughly within [-0.5, 0.5].
    // Used both as recognition templates and as placeholder graphics.
    public static class SymbolShapes
    {
        public static readonly SymbolId[] All =
        {
            SymbolId.Horizontal, SymbolId.Vertical, SymbolId.V, SymbolId.Caret,
            SymbolId.Circle, SymbolId.Z, SymbolId.Corner, SymbolId.Triangle,
        };

        static readonly Dictionary<SymbolId, Vector2[]> Shapes = new Dictionary<SymbolId, Vector2[]>
        {
            { SymbolId.Horizontal, new[] { new Vector2(-0.5f, 0f), new Vector2(0.5f, 0f) } },
            { SymbolId.Vertical, new[] { new Vector2(0f, 0.5f), new Vector2(0f, -0.5f) } },
            { SymbolId.V, new[] { new Vector2(-0.4f, 0.5f), new Vector2(0f, -0.5f), new Vector2(0.4f, 0.5f) } },
            { SymbolId.Caret, new[] { new Vector2(-0.4f, -0.5f), new Vector2(0f, 0.5f), new Vector2(0.4f, -0.5f) } },
            { SymbolId.Circle, Circle(32) },
            { SymbolId.Z, new[] { new Vector2(-0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f) } },
            { SymbolId.Corner, new[] { new Vector2(-0.5f, -0.25f), new Vector2(-0.5f, 0.25f), new Vector2(0.5f, 0.25f) } },
            { SymbolId.Triangle, new[] { new Vector2(0f, 0.5f), new Vector2(-0.5f, -0.4f), new Vector2(0.5f, -0.4f), new Vector2(0f, 0.5f) } },
        };

        public static IReadOnlyList<Vector2> Get(SymbolId id) => Shapes[id];

        public static bool IsClosed(SymbolId id) => id == SymbolId.Circle || id == SymbolId.Triangle;

        // Players rarely draw the two ends of V, ^ and Z the same length: a V often has a short
        // left arm and a long right one, a Z a short top bar. The recognizer compares points at the
        // same fraction of the path, so a corner at another fraction costs every point after it.
        // These extra templates move that corner by shortening the first or the last segment.
        static readonly float[] EndSegmentScales = { 0.7f, 0.45f };

        public static IEnumerable<IReadOnlyList<Vector2>> Variants(SymbolId id)
        {
            if (id != SymbolId.V && id != SymbolId.Caret && id != SymbolId.Z)
                yield break;

            var shape = Shapes[id];
            foreach (var scale in EndSegmentScales)
            {
                yield return WithEndSegmentScaled(shape, true, scale);
                yield return WithEndSegmentScaled(shape, false, scale);
            }
        }

        static Vector2[] WithEndSegmentScaled(Vector2[] shape, bool first, float scale)
        {
            var points = (Vector2[])shape.Clone();
            int end = first ? 0 : points.Length - 1;
            int inner = first ? 1 : points.Length - 2;
            points[end] = points[inner] + (points[end] - points[inner]) * scale;
            return points;
        }

        static Vector2[] Circle(int segments)
        {
            var points = new Vector2[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI * 2f / segments;
                points[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.5f;
            }
            return points;
        }
    }
}
