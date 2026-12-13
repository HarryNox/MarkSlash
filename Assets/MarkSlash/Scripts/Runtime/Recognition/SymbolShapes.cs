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
