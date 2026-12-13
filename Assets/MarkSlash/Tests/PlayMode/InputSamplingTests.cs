using System.Collections;
using System.Collections.Generic;
using MarkSlash.Gameplay;
using MarkSlash.Input;
using MarkSlash.Recognition;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.TestTools;

namespace MarkSlash.Tests
{
    // Several pointer positions can arrive between two frames. A V drawn within a single frame
    // only looks like a V if every one of them is used; the last one alone makes a straight line.
    public class InputSamplingTests : GameTestBase
    {
        StrokeInput _input;
        Touchscreen _touchscreen;
        readonly List<int> _strokePoints = new List<int>();

        IEnumerator Prepare(bool touch)
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal, SymbolId.V, SymbolId.Vertical);
            _input = Object.FindAnyObjectByType<StrokeInput>();
            if (touch)
            {
                _touchscreen = InputSystem.AddDevice<Touchscreen>();
                // Restart touch tracking on this test's input system.
                _input.enabled = false;
                while (EnhancedTouchSupport.enabled)
                    EnhancedTouchSupport.Disable();
                _input.enabled = true;
            }
            _strokePoints.Clear();
            _input.StrokeEnded += points => _strokePoints.Add(points.Count);
            yield return null;
        }

        List<Vector2> Path(SymbolId symbol, Vector2 offset, float size = 4f)
        {
            var points = new List<Vector2>();
            foreach (var p in StrokeFactory.Densify(SymbolShapes.Get(symbol), 12))
                points.Add(ToScreen(p * size + offset));
            return points;
        }

        void Tick() => currentTime += 0.004;

        [UnityTest]
        public IEnumerator MouseMovesBetweenFramesAreAllUsed()
        {
            yield return Prepare(false);
            var path = Path(SymbolId.V, Vector2.zero);
            Move(_mouse.position, path[0]);
            yield return null;
            Press(_mouse.leftButton);
            for (int i = 1; i < path.Count; i++)
            {
                Tick();
                Move(_mouse.position, path[i]);
            }
            yield return null;
            Release(_mouse.leftButton);
            yield return null;

            Assert.AreEqual(1, _strokePoints.Count);
            Assert.Greater(_strokePoints[0], 10, "every position between the frames is a point");
            Assert.IsTrue(_game.LastRecognition.Success);
            Assert.AreEqual(SymbolId.V, _game.LastRecognition.Symbol);
        }

        [UnityTest]
        public IEnumerator TouchMovesBetweenFramesAreAllUsed()
        {
            yield return Prepare(true);
            var path = Path(SymbolId.V, Vector2.zero);
            BeginTouch(1, path[0]);
            for (int i = 1; i < path.Count; i++)
            {
                Tick();
                MoveTouch(1, path[i]);
            }
            yield return null;
            Assert.IsTrue(_input.IsDrawing);
            Tick();
            EndTouch(1, path[path.Count - 1]);
            yield return null;

            Assert.AreEqual(1, _strokePoints.Count);
            Assert.Greater(_strokePoints[0], 10);
            Assert.AreEqual(SymbolId.V, _game.LastRecognition.Symbol);
        }

        // The finger that started the stroke owns it; a second finger neither bends the line nor
        // starts a stroke of its own when the first one lifts.
        [UnityTest]
        public IEnumerator SecondFingerIsIgnored()
        {
            yield return Prepare(true);
            var v = Path(SymbolId.V, new Vector2(0f, 1f));
            var other = Path(SymbolId.Vertical, new Vector2(2.5f, -3f), 2f);
            BeginTouch(1, v[0]);
            yield return null;
            for (int i = 1; i < v.Count; i++)
            {
                Tick();
                MoveTouch(1, v[i]);
                if (i == 3)
                {
                    Tick();
                    BeginTouch(2, other[0]);
                }
                else if (i > 3 && i - 3 < other.Count)
                {
                    Tick();
                    MoveTouch(2, other[i - 3]);
                }
                yield return null;
            }
            Tick();
            EndTouch(1, v[v.Count - 1]);
            yield return null;
            Assert.AreEqual(1, _strokePoints.Count);
            Assert.AreEqual(SymbolId.V, _game.LastRecognition.Symbol);

            for (int i = 0; i < 6; i++)
            {
                Tick();
                MoveTouch(2, other[0] + new Vector2(0f, -30f * i));
                yield return null;
            }
            Assert.IsFalse(_input.IsDrawing, "the second finger was down before; it does not start a stroke");
            Tick();
            EndTouch(2, other[0]);
            yield return null;
            Assert.AreEqual(1, _strokePoints.Count);

            // A fresh touch afterwards draws normally.
            var line = Path(SymbolId.Horizontal, new Vector2(0f, -2f));
            BeginTouch(3, line[0]);
            yield return null;
            for (int i = 1; i < line.Count; i++)
            {
                Tick();
                MoveTouch(3, line[i]);
            }
            yield return null;
            Tick();
            EndTouch(3, line[line.Count - 1]);
            yield return null;
            Assert.AreEqual(2, _strokePoints.Count);
            Assert.AreEqual(SymbolId.Horizontal, _game.LastRecognition.Symbol);
        }

        [UnityTest]
        public IEnumerator MouseIsIgnoredWhileAFingerDraws()
        {
            yield return Prepare(true);
            var line = Path(SymbolId.Horizontal, Vector2.zero);
            BeginTouch(1, line[0]);
            yield return null;
            Move(_mouse.position, ToScreen(new Vector3(0f, 5f)));
            Press(_mouse.leftButton);
            for (int i = 1; i < line.Count; i++)
            {
                Tick();
                MoveTouch(1, line[i]);
                Move(_mouse.position, ToScreen(new Vector3(0f, 5f - i * 0.4f)));
                yield return null;
            }
            Tick();
            EndTouch(1, line[line.Count - 1]);
            yield return null;
            Assert.AreEqual(1, _strokePoints.Count);
            Assert.AreEqual(SymbolId.Horizontal, _game.LastRecognition.Symbol);

            Move(_mouse.position, ToScreen(new Vector3(2f, -5f)));
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            Assert.AreEqual(1, _strokePoints.Count, "the mouse button was already down; releasing it draws nothing");
            Assert.AreEqual(GameState.Playing, _game.State);
        }
    }
}
