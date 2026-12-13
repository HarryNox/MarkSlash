using System.Collections.Generic;
using MarkSlash.Stages;

namespace MarkSlash.Editor
{
    // Hand-written stages for trying out the core loop.
    static class SampleStages
    {
        public static IEnumerable<SpawnEntry> Stage1()
        {
            var symbols = new[] { SymbolId.Horizontal, SymbolId.Vertical };
            for (int i = 0; i < 10; i++)
                yield return new SpawnEntry(1f + i * 1.8f, symbols[i % 2], i * 135f % 360f, 1.2f);
        }

        public static IEnumerable<SpawnEntry> Stage2()
        {
            var symbols = new[] { SymbolId.Horizontal, SymbolId.V, SymbolId.Vertical, SymbolId.Caret, SymbolId.V, SymbolId.Caret };
            for (int i = 0; i < 14; i++)
                yield return new SpawnEntry(1f + i * 1.5f, symbols[i % symbols.Length], (i * 67.5f + 22.5f) % 360f, 1.35f);
        }

        public static IEnumerable<SpawnEntry> Stage3()
        {
            var symbols = new[] { SymbolId.Circle, SymbolId.V, SymbolId.Z, SymbolId.Horizontal, SymbolId.Circle, SymbolId.Caret, SymbolId.Z, SymbolId.Vertical };
            float time = 1f;
            for (int i = 0; i < 16; i++)
            {
                float angle = (i * 157.5f) % 360f;
                yield return new SpawnEntry(time, symbols[i % symbols.Length], angle, 1.45f);
                if (i % 4 == 3)
                    yield return new SpawnEntry(time, symbols[(i + 3) % symbols.Length], (angle + 180f) % 360f, 1.45f);
                time += 1.3f;
            }
        }
    }
}
