using System.Linq;
using System.Collections;
using MarkSlash.Flow;
using MarkSlash.Gameplay;
using MarkSlash.Progress;
using MarkSlash.Stages;
using MarkSlash.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    public class VisualStateTests : GameTestBase
    {
        const int Width = 720;
        const int Height = 1280;

        static readonly Color Marker = new Color(1f, 0f, 0f, 1f);

        Color _sample;

        static bool IsMarker(Color c) => c.r > 0.6f && c.g < 0.3f && c.b < 0.3f;
        static bool IsDark(Color c) => c.r < 0.35f && c.g < 0.35f && c.b < 0.35f;
        static bool IsGold(Color c) => c.r > 0.6f && c.g > 0.45f && c.b < 0.55f && c.r > c.b + 0.3f;

        // The brightest pixel inside a graphic's rectangle on screen.
        static float Brightest(Texture2D tex, Camera camera, Graphic graphic)
        {
            var corners = new Vector3[4];
            graphic.rectTransform.GetWorldCorners(corners);
            var min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            float best = 0f;
            for (int y = Mathf.CeilToInt(min.y) + 2; y < Mathf.FloorToInt(max.y) - 2; y++)
            {
                for (int x = Mathf.CeilToInt(min.x) + 2; x < Mathf.FloorToInt(max.x) - 2; x++)
                    best = Mathf.Max(best, tex.GetPixel(x, y).grayscale);
            }
            return best;
        }

        static Color Average(Texture2D tex, Vector2 center, int radius)
        {
            var sum = Color.clear;
            int n = 0;
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    sum += tex.GetPixel(Mathf.RoundToInt(center.x) + x, Mathf.RoundToInt(center.y) + y);
                    n++;
                }
            }
            return sum / n;
        }

        IEnumerator CaptureAtWorld(string name, Vector3 world)
        {
            yield return Screenshots.Capture(_camera, name, Width, Height, null, tex =>
            {
                var v = _camera.WorldToViewportPoint(world);
                _sample = Average(tex, new Vector2(v.x * Width, v.y * Height), 4);
            });
        }

        static Vector2 UiPoint(Camera camera, Graphic graphic) =>
            RectTransformUtility.WorldToScreenPoint(camera, graphic.rectTransform.position);

        void PaintHero(Color color)
        {
            // The hero's own animation colors it every frame; hold it still for the marker.
            _game.Hero.View.enabled = false;
            foreach (var r in _game.Hero.GetComponentsInChildren<SpriteRenderer>())
                r.color = color;
        }

        IEnumerator AssertWorldHidden(string panel, string shot)
        {
            var root = GameObject.Find(panel);
            Assert.IsNotNull(root, $"{panel} should be open");
            Assert.AreEqual(1f, root.transform.Find("Card").GetComponent<Image>().color.a, "the card behind the contents is opaque");
            Assert.GreaterOrEqual(root.GetComponent<Image>().color.a, 0.5f, "the backdrop dims the game");
            // Panels fade in; judge them once they are fully in.
            yield return new WaitForSecondsRealtime(PanelIntro.Duration + 0.1f);
            Assert.AreEqual(1f, root.GetComponent<CanvasGroup>().alpha, 1e-3f);

            // The panel's own words may sit over the hero; the card under them is what is judged.
            var words = root.GetComponentsInChildren<Text>().Where(t => t.enabled).ToList();
            foreach (var t in words)
                t.enabled = false;
            yield return CaptureAtWorld(shot, _game.Hero.transform.position);
            foreach (var t in words)
                t.enabled = true;
            Assert.IsFalse(IsMarker(_sample), $"hero shows through {panel}: {_sample}");
            Assert.IsTrue(_sample.grayscale < 0.2f, $"the dark card covers the hero under {panel}: {_sample}");
        }

        [UnityTest]
        public IEnumerator PanelsHideTheGameBehindThem()
        {
            yield return LoadMain();
            var canvas = Object.FindAnyObjectByType<GameHud>().GetComponent<Canvas>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (r.GetComponentInParent<Canvas>() == null)
                    Assert.Less(r.sortingOrder, canvas.sortingOrder, $"{r.name} would draw over the panels");
            }

            UseIdleStage(SymbolId.Horizontal);
            PaintHero(Marker);
            yield return CaptureAtWorld("hero_marker", _game.Hero.transform.position);
            Assert.IsTrue(IsMarker(_sample), $"the hero is visible while playing: {_sample}");

            _game.Pause();
            yield return AssertWorldHidden("Pause Panel", "paused_panel");
            _game.Resume();
            yield return null;

            for (int i = 0; i < _game.MaxHp; i++)
            {
                while (_game.IsInvulnerable)
                    yield return null;
                SpawnAround(SymbolId.V, 90f, 0.2f);
                yield return null;
                yield return null;
            }
            Assert.AreEqual(GameState.GameOver, _game.State);
            yield return AssertWorldHidden("Game Over Panel", "game_over_panel");

            var stage = ScriptableObject.CreateInstance<StageData>();
            stage.SetSpawns(new[] { new SpawnEntry(0f, SymbolId.V, 0f, 0.5f) });
            UseStage(stage, SymbolId.V);
            PaintHero(Marker);
            yield return null;
            yield return DrawSymbol(SymbolId.V);
            yield return null;
            Assert.AreEqual(GameState.Cleared, _game.State);
            yield return AssertWorldHidden("Clear Panel", "clear_panel");
        }

        [UnityTest]
        public IEnumerator ClearStarsShowEarnedAndMissingWithoutThemeSprites()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            var hud = Object.FindAnyObjectByType<GameHud>();
            hud.ShowClear(new ClearRecord { Stage = 2, Stars = 1, Score = 100, BestStars = 1, BestScore = 100 }, 0, true, null);
            yield return WaitFor(() => hud.PanelsSettled, 5f, "the clear panel and its stars to settle");

            var stars = GameObject.Find("Clear Panel/Stars").GetComponent<StarsView>();
            Assert.AreEqual(1, stars.Shown);
            var images = stars.Images;
            var colors = new Color[images.Length];
            yield return Screenshots.Capture(_camera, "clear_one_star", Width, Height, null, tex =>
            {
                for (int i = 0; i < images.Length; i++)
                    colors[i] = Average(tex, UiPoint(_camera, images[i]), 3);
            });
            Assert.IsTrue(IsGold(colors[0]), $"earned star is lit gold: {colors[0]}");
            Assert.IsFalse(IsGold(colors[1]), $"missing star: {colors[1]}");
            Assert.IsFalse(IsGold(colors[2]), $"missing star: {colors[2]}");
            Assert.Less(colors[1].grayscale, colors[0].grayscale - 0.25f, "a missing star is far darker than an earned one");
            Assert.AreEqual("star_empty", images[1].sprite.name);
            Assert.AreEqual("star_filled", images[0].sprite.name);
        }

        [UnityTest]
        public IEnumerator LockedStagesAndStarsAreTellableApartAtAGlance()
        {
            PlayerProgress.Current.RecordClear(1, 3, 1000);
            PlayerProgress.Current.RecordClear(2, 1, 200);
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            yield return Click("Main Menu/Stage Select Button");
            var view = Object.FindAnyObjectByType<TitleScreen>().StageSelect;

            var open = view.CellFor(3);
            var locked = view.CellFor(4);
            Assert.IsTrue(open.Selectable);
            Assert.IsFalse(locked.Selectable);
            Assert.IsFalse(locked.Button.interactable);

            var disabled = locked.Button.colors.disabledColor;
            Assert.AreEqual(disabled.a, locked.Button.targetGraphic.canvasRenderer.GetColor().a, 0.01f,
                "the disabled tint is shown right away, not after a fade");
            Assert.AreEqual(1f, open.Button.targetGraphic.canvasRenderer.GetColor().a, 0.01f);
            Assert.Less(locked.Label.color.a, 0.5f);
            Assert.AreEqual(1f, open.Label.color.a, 0.01f);
            Assert.IsFalse(locked.StarsView.gameObject.activeSelf);
            Assert.IsTrue(locked.LockedMark.enabled, "locked stages show the built-in lock");
            Assert.AreEqual("lock", locked.LockedMark.sprite.name);
            Assert.IsFalse(open.LockedMark.enabled);

            foreach (var path in new[] { "Stage Select/First Page Button", "Stage Select/Previous Page Button" })
            {
                var nav = GameObject.Find(path).GetComponent<Button>();
                Assert.IsFalse(nav.interactable, path);
                Assert.AreEqual(disabled.a, nav.targetGraphic.canvasRenderer.GetColor().a, 0.01f, path);
            }

            var one = view.CellFor(1).StarsView.Images;
            var two = view.CellFor(2).StarsView.Images;
            Color openColor = default, lockedColor = default;
            var oneColors = new Color[3];
            var twoColors = new Color[3];
            yield return Screenshots.Capture(_camera, "stage_select_states", Width, Height, null, tex =>
            {
                // The stage number: lit on an open stage, faded on a locked one (the lock itself is white).
                openColor = Color.white * Brightest(tex, _camera, open.Label);
                lockedColor = Color.white * Brightest(tex, _camera, locked.Label);
                for (int i = 0; i < 3; i++)
                {
                    oneColors[i] = Average(tex, UiPoint(_camera, one[i]), 2);
                    twoColors[i] = Average(tex, UiPoint(_camera, two[i]), 2);
                }
            });

            float gap = Mathf.Abs(openColor.grayscale - lockedColor.grayscale);
            Assert.Greater(gap, 0.2f, $"locked {lockedColor} vs open {openColor}");
            for (int i = 0; i < 3; i++)
                Assert.IsTrue(IsGold(oneColors[i]), $"stage 1 star {i + 1}: {oneColors[i]}");
            Assert.IsTrue(IsGold(twoColors[0]), $"stage 2 star 1: {twoColors[0]}");
            Assert.IsFalse(IsGold(twoColors[1]), $"stage 2 star 2: {twoColors[1]}");
            Assert.IsFalse(IsGold(twoColors[2]), $"stage 2 star 3: {twoColors[2]}");
        }
    }
}
