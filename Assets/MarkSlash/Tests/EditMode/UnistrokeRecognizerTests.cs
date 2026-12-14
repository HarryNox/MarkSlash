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

        static List<Vector2> V(float leftArm, float rightArm) => StrokeFactory.Densify(new List<Vector2>
        {
            new Vector2(-0.4f * leftArm, -0.5f + leftArm), new Vector2(0f, -0.5f), new Vector2(0.4f * rightArm, -0.5f + rightArm),
        });

        static List<Vector2> Z(float topBar, float bottomBar, float height = 1f) => StrokeFactory.Densify(new List<Vector2>
        {
            new Vector2(-0.5f * topBar, 0.5f * height), new Vector2(0.5f * topBar, 0.5f * height),
            new Vector2(-0.5f * bottomBar, -0.5f * height), new Vector2(0.5f * bottomBar, -0.5f * height),
        });

        void AssertBothDirections(SymbolId expected, List<Vector2> stroke)
        {
            AssertRecognized(expected, StrokeFactory.Transform(stroke, 300f, new Vector2(500f, 900f)));
            AssertRecognized(expected, StrokeFactory.Transform(StrokeFactory.Reverse(stroke), 300f, new Vector2(500f, 900f)));
        }

        [TestCase(0.6f, 1f)]
        [TestCase(1f, 0.6f)]
        [TestCase(0.45f, 1f)]
        [TestCase(0.75f, 1.2f)]
        public void VWithUnevenArms(float leftArm, float rightArm)
        {
            AssertBothDirections(SymbolId.V, V(leftArm, rightArm));
            AssertBothDirections(SymbolId.V, StrokeFactory.Transform(V(leftArm, rightArm), 1f, Vector2.zero, 15f));
            AssertBothDirections(SymbolId.V, StrokeFactory.Transform(V(leftArm, rightArm), 1f, Vector2.zero, -15f));
        }

        [TestCase(0.6f, 1f)]
        [TestCase(1f, 0.6f)]
        public void CaretWithUnevenArms(float leftArm, float rightArm)
        {
            AssertBothDirections(SymbolId.Caret, StrokeFactory.Transform(V(leftArm, rightArm), 1f, Vector2.zero, 0f, 1f, -1f));
        }

        [TestCase(0.6f, 1f, 1f)]
        [TestCase(1f, 0.6f, 1f)]
        [TestCase(0.7f, 1f, 1.3f)]
        [TestCase(1f, 0.7f, 0.8f)]
        public void ZWithUnevenBars(float topBar, float bottomBar, float height)
        {
            AssertBothDirections(SymbolId.Z, Z(topBar, bottomBar, height));
            AssertBothDirections(SymbolId.Z, StrokeFactory.Transform(Z(topBar, bottomBar, height), 1f, Vector2.zero, 12f));
            AssertBothDirections(SymbolId.Z, StrokeFactory.Distort(Z(topBar, bottomBar, height), 0.04f, 3));
        }

        // V strokes recorded on a phone (screen pixels, y up) that the recognizer used to reject:
        // a short steep left arm, a rounded bottom and a long right arm ending above the start.
        static readonly float[][] DeviceVStrokes =
        {
            new[] { 466f, 865f, 469f, 859f, 472f, 844f, 484f, 783f, 499f, 704f, 518f, 640f, 537f, 599f, 550f, 574f, 560f, 560f, 568f, 553f, 576f, 551f, 582f, 554f, 591f, 571f, 602f, 612f, 612f, 680f, 623f, 763f, 642f, 839f, 673f, 894f, 708f, 939f, 746f, 987f, 813f, 1015f },
            new[] { 440f, 868f, 446f, 852f, 463f, 813f, 495f, 739f, 519f, 690f, 537f, 659f, 552f, 638f, 567f, 624f, 577f, 619f, 583f, 620f, 586f, 630f, 588f, 673f, 594f, 739f, 609f, 812f, 636f, 876f, 668f, 927f, 705f, 968f, 738f, 1000f, 768f, 999f },
            new[] { 405f, 781f, 410f, 768f, 419f, 746f, 434f, 714f, 473f, 635f, 501f, 588f, 518f, 574f, 534f, 574f, 551f, 604f, 560f, 671f, 566f, 748f, 579f, 812f, 604f, 874f, 643f, 939f, 714f, 992f },
        };

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void VDrawnOnDevice(int index)
        {
            var p = DeviceVStrokes[index];
            var stroke = new List<Vector2>();
            for (int i = 0; i + 1 < p.Length; i += 2)
                stroke.Add(new Vector2(p[i], p[i + 1]));
            AssertRecognized(SymbolId.V, stroke);
        }

        [Test]
        public void LinesWithASmallHookStayLines()
        {
            AssertRecognized(SymbolId.Vertical, StrokeFactory.Densify(new List<Vector2> { new Vector2(-0.08f, 0.42f), new Vector2(0f, 0.5f), new Vector2(0f, -0.5f) }));
            AssertRecognized(SymbolId.Horizontal, StrokeFactory.Densify(new List<Vector2> { new Vector2(-0.42f, -0.08f), new Vector2(-0.5f, 0f), new Vector2(0.5f, 0f) }));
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
