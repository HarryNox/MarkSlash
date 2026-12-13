using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarkSlash.Flow;
using MarkSlash.Progress;
using MarkSlash.UI;
using MarkSlash.View;
using MarkSlash.Visuals;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    // The enemy outlines drifting behind the menus never lie over anything of the menu: on every
    // page, at every screen shape, frame after frame for half a minute each.
    public class MenuDecorationTests : GameTestBase
    {
        static readonly (string name, int width, int height)[] Shapes =
        {
            ("9x16", 720, 1280),
            ("20x9", 540, 1200),
            ("3x4", 768, 1024),
            ("pc", 1280, 720),
        };

        static readonly TitlePage[] Pages = { TitlePage.Main, TitlePage.StageSelect, TitlePage.Settings };

        // Soft glows of the menu that the drifters may pass behind.
        static readonly string[] PassThrough = { "Logo Halo" };

        // Beyond the body sprite, the glow of a drifter is still faintly seen this far out (world units).
        const float GlowTail = 0.1f;

        const int Frames = 900;
        static readonly int[] ShotFrames = { 60, 450, 900 };

        TitleScreen _title;
        TitleAmbience _ambience;
        Transform _menu;

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null && t.name != "Safe Area"; t = t.parent)
                parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        static Rect WorldRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
        }

        static float Distance(Rect r, Vector2 p)
        {
            float dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax);
            float dy = Mathf.Max(r.yMin - p.y, 0f, p.y - r.yMax);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // Everything of the open page that is drawn: buttons, cells, texts, the logo, sliders, check boxes.
        List<(string path, Rect rect)> MenuRects()
        {
            var list = new List<(string, Rect)>();
            foreach (var g in _menu.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.enabled || PassThrough.Contains(g.name))
                    continue;
                list.Add((PathOf(g.transform), WorldRect(g.rectTransform)));
            }
            return list;
        }

        static IEnumerable<SpriteRenderer> Drawn(SpriteRenderer body) =>
            body.GetComponentsInChildren<SpriteRenderer>().Where(r => r.enabled && r.color.a > 0f);

        // The circle around a drifter that holds its whole body sprite at any angle and its glow.
        static float Reach(SpriteRenderer body)
        {
            var e = body.sprite.bounds.extents;
            return new Vector2(e.x, e.y).magnitude * Mathf.Abs(body.transform.lossyScale.x) + GlowTail;
        }

        int CheckFrame(string where, List<(string path, Rect rect)> menu)
        {
            int shown = 0;
            for (int i = 0; i < _ambience.Count; i++)
            {
                var body = _ambience.Body(i);
                if (!Drawn(body).Any())
                {
                    Assert.IsFalse(_ambience.IsShown(i), $"{where}: {body.name} is reported shown but nothing of it is drawn");
                    continue;
                }
                shown++;
                Assert.IsTrue(_ambience.IsShown(i), $"{where}: {body.name} is drawn while hidden");
                Vector2 at = body.transform.position;
                float reach = Reach(body);
                foreach (var (path, rect) in menu)
                {
                    float gap = Distance(rect, at);
                    if (gap < reach)
                        Assert.Fail($"{where}: {body.name} at {at} (reach {reach:0.00}) overlaps {path} {rect} by {reach - gap:0.00}");
                }
            }
            return shown;
        }

        static void Save(RenderTexture rt, string name)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(Screenshots.Directory, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        static void Target(RenderTexture rt)
        {
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
                c.targetTexture = rt;
            var viewport = Camera.main.GetComponent<PortraitViewport>();
            if (viewport != null)
                viewport.Apply();
            Canvas.ForceUpdateCanvases();
        }

        [UnityTest]
        public IEnumerator DriftersStayClearOfTheMenuOnEveryPageAndScreenShape()
        {
            PlayerProgress.Current.RecordClear(1, 3, 1200);
            PlayerProgress.Current.RecordClear(2, 2, 900);
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            _title = Object.FindAnyObjectByType<TitleScreen>();
            _ambience = Object.FindAnyObjectByType<TitleAmbience>();
            Assert.IsNotNull(_ambience);
            Assert.AreEqual(6, _ambience.Count, "one of each enemy kind");
            _menu = GameObject.Find("Safe Area").transform;
            Time.captureDeltaTime = 1f / 30f;

            var seen = new Dictionary<string, int>();
            foreach (var shape in Shapes)
            {
                var rt = new RenderTexture(shape.width, shape.height, 24);
                Target(rt);
                // The canvas takes the new size over a frame or two.
                for (int i = 0; i < 3; i++)
                    yield return null;
                try
                {
                    foreach (var page in Pages)
                    {
                        PlayerProgress.Current.RecognitionLogEnabled = false;
                        _title.Show(page);
                        int most = 0;
                        for (int f = 1; f <= Frames; f++)
                        {
                            // Halfway, the hidden recognition log row opens under the settings.
                            if (page == TitlePage.Settings && f == Frames / 2)
                            {
                                PlayerProgress.Current.RecognitionLogEnabled = true;
                                _title.Show(TitlePage.Settings);
                                Assert.IsTrue(_title.Settings.RecognitionLogRowVisible);
                            }
                            yield return null;
                            string where = $"{page} {shape.name} frame {f}";
                            most = Mathf.Max(most, CheckFrame(where, MenuRects()));
                            if (ShotFrames.Contains(f))
                                Save(rt, $"menu_{page.ToString().ToLowerInvariant()}_{shape.name}_{f / 30:00}s");
                        }
                        seen[$"{page} {shape.name}"] = most;
                        TestContext.WriteLine($"{page} {shape.name}: up to {most} drifters shown at once");
                    }
                }
                finally
                {
                    Target(null);
                    rt.Release();
                    Object.Destroy(rt);
                }
                yield return null;
            }

            // They do show where the screen has room for them.
            foreach (var shape in Shapes)
            {
                Assert.Greater(seen[$"Main {shape.name}"], 0, $"drifters on the main menu at {shape.name}");
                Assert.Greater(seen[$"Settings {shape.name}"], 0, $"drifters behind the settings at {shape.name}");
            }
            Assert.Greater(seen["StageSelect 20x9"], 0, "the tall phone has room above and below the stage grid");
            PlayerProgress.Current.RecognitionLogEnabled = false;
        }

        // A drifter put right on a button is taken off the screen before it is drawn, and comes
        // back somewhere clear.
        [UnityTest]
        public IEnumerator DrifterUnderTheMenuGoesOutAndComesBackClear()
        {
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            _ambience = Object.FindAnyObjectByType<TitleAmbience>();
            _menu = GameObject.Find("Safe Area").transform;
            yield return null;

            var play = GameObject.Find("Main Menu/Play Button").transform;
            var body = _ambience.Body(0);
            body.transform.position = new Vector3(play.position.x, play.position.y, body.transform.position.z);
            yield return null;
            CheckFrame("moved onto Play", MenuRects());
            Assert.IsTrue(!_ambience.IsShown(0) || (Vector2)play.position != (Vector2)body.transform.position, "out, or placed elsewhere");
            for (int f = 0; f < 60; f++)
            {
                yield return null;
                CheckFrame($"after the move, frame {f}", MenuRects());
            }
            Assert.IsTrue(_ambience.IsShown(0), "the main menu has room for it");
        }
    }
}
