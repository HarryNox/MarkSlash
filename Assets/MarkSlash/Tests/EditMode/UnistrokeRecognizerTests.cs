using System.Collections.Generic;
using MarkSlash.Recognition;
using NUnit.Framework;
using UnityEngine;

namespace MarkSlash.Tests
{
    public class UnistrokeRecognizerTests
    {
        UnistrokeRecognizer _recognizer;

        [SetUp]
        public void SetUp()
        {
            _recognizer = UnistrokeRecognizer.CreateDefault();
        }

        static IEnumerable<SymbolId> Symbols => SymbolShapes.All;

        static List<Vector2> Base(SymbolId id) => StrokeFactory.Densify(SymbolShapes.Get(id));

        void AssertRecognized(SymbolId expected, IReadOnlyList<Vector2> stroke)
        {
            var result = _recognizer.Recognize(stroke);
            Assert.IsTrue(result.Success, $"{expected} was rejected (score {result.Score:F3})");
            Assert.AreEqual(expected, result.Symbol, $"score {result.Score:F3}");
        }

        void AssertRejected(IReadOnlyList<Vector2> stroke)
        {
            var result = _recognizer.Recognize(stroke);
            Assert.IsFalse(result.Success, $"matched {result.Symbol} with score {result.Score:F3}");
        }

        [TestCaseSource(nameof(Symbols))]
        public void Clean(SymbolId id)
        {
            AssertRecognized(id, Base(id));
        }

        [TestCaseSource(nameof(Symbols))]
        public void ScaledUpAndMoved(SymbolId id)
        {
            AssertRecognized(id, StrokeFactory.Transform(Base(id), 420f, new Vector2(540f, 960f)));
        }

        [TestCaseSource(nameof(Symbols))]
        public void ScaledDownAndMoved(SymbolId id)
        {
            AssertRecognized(id, StrokeFactory.Transform(Base(id), 0.05f, new Vector2(-3f, 2f)));
        }

        [TestCaseSource(nameof(Symbols))]
        public void Rotated(SymbolId id)
        {
            foreach (var angle in new[] { -20f, -10f, 10f, 20f })
                AssertRecognized(id, StrokeFactory.Transform(Base(id), 200f, Vector2.zero, angle));
        }

        [TestCaseSource(nameof(Symbols))]
        public void DrawnInReverse(SymbolId id)
        {
            AssertRecognized(id, StrokeFactory.Reverse(Base(id)));
        }

        [TestCaseSource(nameof(Symbols))]
        public void Stretched(SymbolId id)
        {
            AssertRecognized(id, StrokeFactory.Transform(Base(id), 300f, Vector2.zero, 0f, 1.2f, 0.85f));
            AssertRecognized(id, StrokeFactory.Transform(Base(id), 300f, Vector2.zero, 0f, 0.85f, 1.15f));
        }

        [TestCaseSource(nameof(Symbols))]
        public void Distorted(SymbolId id)
        {
            for (int seed = 0; seed < 5; seed++)
            {
                var stroke = StrokeFactory.Distort(Base(id), 0.05f, seed);
                AssertRecognized(id, StrokeFactory.Transform(stroke, 250f, new Vector2(100f, 300f)));
            }
        }

        [TestCase(SymbolId.Circle)]
        [TestCase(SymbolId.Triangle)]
        public void ClosedShapeFromAnotherStartPoint(SymbolId id)
        {
            var shape = new List<Vector2>(SymbolShapes.Get(id));
            shape.RemoveAt(shape.Count - 1);
            for (int offset = 1; offset < shape.Count; offset++)
            {
                var rotated = new List<Vector2>();
                for (int i = 0; i <= shape.Count; i++)
                    rotated.Add(shape[(i + offset) % shape.Count]);
                AssertRecognized(id, StrokeFactory.Densify(rotated));
            }
        }

        [Test]
        public void ZigzagIsRejected()
        {
            AssertRejected(StrokeFactory.Zigzag(8, 1f, 0.3f));
            AssertRejected(StrokeFactory.Zigzag(5, 1f, 1f));
        }

        [Test]
        public void SpiralIsRejected()
        {
            AssertRejected(StrokeFactory.Spiral(3f, 1f));
        }

        [Test]
        public void RandomScribblesAreRejected()
        {
            for (int seed = 0; seed < 20; seed++)
                AssertRejected(StrokeFactory.RandomWalk(12, 1f, seed));
        }

        [Test]
        public void DiagonalLineIsRejected()
        {
            AssertRejected(StrokeFactory.Densify(new List<Vector2> { Vector2.zero, new Vector2(1f, 1f) }));
            AssertRejected(StrokeFactory.Densify(new List<Vector2> { new Vector2(0f, 1f), new Vector2(1f, 0f) }));
        }

        [Test]
        public void DegenerateInputIsRejected()
        {
            AssertRejected(null);
            AssertRejected(new List<Vector2>());
            AssertRejected(new List<Vector2> { new Vector2(3f, 4f) });
            AssertRejected(new List<Vector2> { new Vector2(3f, 4f), new Vector2(3f, 4f), new Vector2(3f, 4f) });
        }

        [Test]
        public void VerticalAndHorizontalStayDistinct()
        {
            AssertRecognized(SymbolId.Horizontal, StrokeFactory.Densify(new List<Vector2> { Vector2.zero, new Vector2(1f, 0.1f) }));
            AssertRecognized(SymbolId.Vertical, StrokeFactory.Densify(new List<Vector2> { Vector2.zero, new Vector2(0.1f, -1f) }));
        }

        [Test]
        public void VAndCaretStayDistinct()
        {
            var v = StrokeFactory.Densify(new List<Vector2> { new Vector2(0f, 1f), new Vector2(0.5f, 0f), new Vector2(1f, 1f) });
            AssertRecognized(SymbolId.V, v);
            AssertRecognized(SymbolId.Caret, StrokeFactory.Transform(v, 1f, Vector2.zero, 0f, 1f, -1f));
        }
    }
}
