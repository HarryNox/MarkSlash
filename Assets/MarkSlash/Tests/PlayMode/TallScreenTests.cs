using System.Collections;
using System.Linq;
using MarkSlash.Gameplay;
using MarkSlash.Progress;
using MarkSlash.Stages;
using MarkSlash.UI;
using MarkSlash.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    public class TallScreenTests : GameTestBase
    {
        RenderTexture _target;

        // Renders the game into a 20:9 target, as a tall phone screen would show it.
        IEnumerator UseScreen(int width, int height)
        {
            ReleaseTarget();
            _target = new RenderTexture(width, height, 24);
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
                c.targetTexture = _target;
            _camera.GetComponent<PortraitViewport>().Apply();
            Canvas.ForceUpdateCanvases();
            yield return null;
            yield return null;
        }

        void ReleaseTarget()
        {
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
                c.targetTexture = null;
            if (_target != null)
            {
                _target.Release();
                Object.Destroy(_target);
                _target = null;
            }
        }

        public override void TearDown()
        {
            ReleaseTarget();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator EnemiesArriveOnTheDesignedBeatOnATallScreen()
        {
            yield return LoadMain();
            yield return UseScreen(1080, 2400);
            var arena = _game.Arena;
            var designed = Arena.Reference;
            Assert.AreEqual(10f, arena.halfHeight, 0.01f);
            Assert.Greater(arena.SpawnDistance, designed.SpawnDistance + 1.5f);

            _game.LoadStage(5);
            var data = _game.Database.Get(5);
            var before = data.Spawns.Select(s => s.time + designed.SpawnDistance / s.speed).OrderBy(t => t).ToList();
            var after = _game.Stage.Spawns.Select(s => s.time + arena.SpawnDistance / s.speed).OrderBy(t => t).ToList();
            float lead = after[0] - before[0];
            Assert.GreaterOrEqual(lead, 0f);
            for (int i = 0; i < before.Count; i++)
                Assert.AreEqual(before[i] + lead, after[i], 1e-3f, $"arrival {i}");

            // The first enemy starts where it would be after walking in from the far edge since
            // it was due, so it still reaches the hero on time.
            Time.captureDeltaTime = 1f / 30f;
            var first = _game.Stage.Spawns[0];
            float start = _game.Stage.StartTime(arena);
            yield return WaitFor(() => _game.Enemies.Count > 0, 30f, "the first enemy");
            var enemy = _game.Enemies[0];
            float expected = arena.SpawnDistance - Mathf.Max(0f, start - first.time) * first.speed;
            Assert.AreEqual(expected, enemy.transform.position.magnitude, first.speed * 0.1f);
        }

        // Stage 1's first enemy walks in from the side at the lowest speed. Counted from the
        // corners of a 20:9 screen it used to stay out of sight for over 10 seconds after the
        // tutorial, which looked like the game had stopped.
        [UnityTest]
        public IEnumerator FirstEnemyShowsRightAfterTheTutorialOnATallScreen([Values(1280, 2340, 2400)] int height)
        {
            int width = height == 1280 ? 720 : 1080;
            yield return LoadMain();
            yield return UseScreen(width, height);
            _game.LoadStage(1);
            Assert.AreEqual(GameState.Tutorial, _game.State);
            yield return Screenshots.Capture(_camera, $"stage1_tutorial_{width}x{height}", width, height);
            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual(GameState.Playing, _game.State);

            Time.captureDeltaTime = 1f / 30f;
            float playStart = Time.time;
            yield return UseScreen(width, height);
            var arena = _game.Arena;
            Assert.AreEqual(4.5f * height / width, arena.halfHeight, 0.01f);
            Assert.IsFalse(AnyEnemyOnScreen(arena), "nothing is on screen the moment play starts");
            yield return WaitFor(() => AnyEnemyOnScreen(arena), 30f, "an enemy on screen");
            float quiet = Time.time - playStart;
            TestContext.WriteLine($"{height}: first enemy on screen {quiet:0.00}s after the tutorial");
            Assert.AreEqual(StageContent.LeadIn, quiet, 0.2f);
            Assert.AreEqual(3, _game.Hp);

            // A moment later the enemy is well inside the screen.
            for (int i = 0; i < 45; i++)
                yield return null;
            yield return Screenshots.Capture(_camera, $"stage1_first_enemy_{width}x{height}", width, height);
        }

        bool AnyEnemyOnScreen(Arena arena)
        {
            var center = _game.Hero.transform.position;
            return _game.Enemies.Any(e =>
            {
                var p = e.transform.position - center;
                return Mathf.Abs(p.x) <= arena.halfWidth + e.Radius && Mathf.Abs(p.y) <= arena.halfHeight + e.Radius;
            });
        }

        [UnityTest]
        public IEnumerator TutorialTextSitsBelowTheGuideOnAnyScreen([Values(720, 1080)] int width)
        {
            int height = width == 720 ? 1280 : 2400;
            yield return LoadMain();
            Assert.AreEqual(GameState.Tutorial, _game.State);
            var hud = Object.FindAnyObjectByType<GameHud>();
            Assert.IsTrue(hud.RulesShown, "stage 1 explains the rules");
            var guide = GameObject.Find("Tutorial Guide").transform;
            var message = hud.transform.Find("Safe Area/Tutorial/Text/Message").GetComponent<Text>();
            var rules = hud.transform.Find("Safe Area/Tutorial/Text/Rules").GetComponent<Text>();

            string name = width == 720 ? "tutorial_stage1_9x16" : "tutorial_stage1_20x9";
            yield return Screenshots.Capture(_camera, name, width, height, null, tex =>
            {
                float guideBottom = _camera.WorldToScreenPoint(guide.position - new Vector3(0f, 1.25f, 0f)).y;
                float heroTop = _camera.WorldToScreenPoint(_game.Hero.transform.position + new Vector3(0f, _game.Hero.Radius, 0f)).y;
                float messageTop = Top(message), messageBottom = Bottom(message);
                float rulesTop = Top(rules), rulesBottom = Bottom(rules);
                TestContext.WriteLine($"{width}x{height}: guide bottom {guideBottom:0}, message {messageTop:0}-{messageBottom:0}, rules {rulesTop:0}-{rulesBottom:0}, hero top {heroTop:0}");
                Assert.Less(messageTop, guideBottom, "the message is below the guide");
                Assert.LessOrEqual(rulesTop, messageBottom + 1f, "the rules are below the message");
                Assert.Greater(rulesBottom, heroTop, "the rules stay above the hero");
            });

            // Later tutorials only ask for the symbol.
            yield return DrawSymbol(SymbolId.Horizontal);
            PlayerProgress.Current.RecordClear(1, 3, 0);
            _game.LoadStage(2);
            Assert.AreEqual(GameState.Tutorial, _game.State);
            Assert.IsFalse(hud.RulesShown);
            Assert.IsTrue(message.gameObject.activeInHierarchy);
        }

        float Top(Graphic g) => Corner(g, 1);
        float Bottom(Graphic g) => Corner(g, 0);

        float Corner(Graphic g, int index)
        {
            var corners = new Vector3[4];
            g.rectTransform.GetWorldCorners(corners);
            return RectTransformUtility.WorldToScreenPoint(_camera, corners[index]).y;
        }
    }
}
