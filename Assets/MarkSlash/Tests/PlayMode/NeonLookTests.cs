using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarkSlash.Effects;
using MarkSlash.Flow;
using MarkSlash.Gameplay;
using MarkSlash.Progress;
using MarkSlash.Stages;
using MarkSlash.UI;
using MarkSlash.Visuals;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    // The built-in look: every screen at both phone shapes, the enemy kinds side by side, the hit
    // effects frame by frame, the reduced effects setting, and the cost of the busiest moment.
    public class NeonLookTests : GameTestBase
    {
        GameHud Hud => UnityEngine.Object.FindAnyObjectByType<GameHud>();
        FeedbackDirector Director => UnityEngine.Object.FindAnyObjectByType<FeedbackDirector>();

        // 9:16 and 20:9 phones.
        IEnumerator Shot(string name)
        {
            yield return Screenshots.Capture(_camera, $"screen_{name}_9x16", 720, 1280);
            yield return Screenshots.Capture(_camera, $"screen_{name}_20x9", 540, 1200);
        }

        IEnumerator Frames(float seconds)
        {
            for (float t = 0f; t < seconds; t += EffectClock.Delta)
                yield return null;
        }

        IEnumerator TakeHit()
        {
            while (_game.IsInvulnerable)
                yield return null;
            SpawnAround(SymbolId.Horizontal, 90f, 0.2f);
            yield return null;
            yield return null;
        }

        static StageData BossStage(float speed, params SymbolId[] symbols)
        {
            var stage = ScriptableObject.CreateInstance<StageData>();
            stage.SetSpawns(new SpawnEntry[0]);
            stage.SetBoss(new BossData
            {
                enabled = true,
                appearTime = 0f,
                angle = 0f,
                symbols = symbols.ToList(),
                speed = speed,
                knockback = 1f,
                summonCycle = 60f,
            });
            return stage;
        }

        static void SeeEveryTutorial()
        {
            var p = PlayerProgress.Current;
            foreach (SymbolId s in Enum.GetValues(typeof(SymbolId)))
                p.MarkTutorialSeen(s);
            p.MarkIntroSeen(PlayerProgress.ArmoredIntro);
        }

        [UnityTest]
        public IEnumerator EveryScreenAtBothPhoneShapes()
        {
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            yield return Frames(1f);
            yield return Shot("01_title");
            yield return Screenshots.Capture(_camera, "screen_01_title_pc", 1280, 720);
            var camera = _camera;
            Assert.AreEqual(NeonPalette.Background, camera.backgroundColor);
            Assert.IsTrue(camera.GetUniversalAdditionalCameraData().renderPostProcessing, "the glow is on");
            var volume = UnityEngine.Object.FindAnyObjectByType<Volume>();
            Assert.IsTrue(volume.isGlobal && volume.sharedProfile.TryGet(out Bloom _));

            PlayerProgress.Current.RecordClear(1, 3, 1200);
            PlayerProgress.Current.RecordClear(2, 2, 900);
            PlayerProgress.Current.RecordClear(3, 1, 400);
            yield return Click("Main Menu/Stage Select Button");
            yield return Shot("02_stage_select");
            yield return Click("Stage Select/Back Button");
            yield return Click("Main Menu/Settings Button");
            yield return Shot("03_settings");
            yield return Click("Settings/Back Button");

            yield return LoadMain();
            Time.captureDeltaTime = 1f / 60f;
            Assert.AreEqual(GameState.Tutorial, _game.State);
            yield return Frames(0.6f);
            yield return Shot("04_tutorial");
            yield return Screenshots.Capture(_camera, "screen_04_tutorial_pc", 1280, 720);

            SeeEveryTutorial();
            _game.LoadStage(14);
            yield return Frames(4.5f);
            yield return Shot("05_play");
            yield return Screenshots.Capture(_camera, "screen_05_play_pc", 1280, 720);

            UseIdleStage(SymbolId.Horizontal, SymbolId.V);
            yield return Frames(1.6f);
            for (int i = 0; i < 4; i++)
                SpawnAround(SymbolId.Horizontal, 20f + i * 90f, 4.6f);
            _game.SpawnAt(new[] { SymbolId.Horizontal, SymbolId.V }, new Vector3(0f, -5f), 0f);
            yield return Frames(0.4f);
            yield return DrawSymbol(SymbolId.Horizontal);
            yield return null;
            yield return null;
            Assert.AreEqual(Texts.MultiSlash(4), UnityEngine.Object.FindAnyObjectByType<Callout>().Shown);
            yield return Shot("06_multikill");

            _game.Score.BreakCombo();
            yield return Frames(1f);
            var armored = _game.SpawnAt(new[] { SymbolId.V, SymbolId.Horizontal, SymbolId.V }, new Vector3(0f, 4.5f), 0f, EnemyKind.Armored);
            yield return Frames(0.4f);
            yield return DrawSymbol(SymbolId.V);
            yield return null;
            yield return null;
            Assert.AreEqual(2, armored.ArmorLeft);
            yield return Shot("07_armor_break");

            UseIdleStage(SymbolId.Horizontal, SymbolId.V);
            var rusher = _game.Spawn(new SpawnEntry(0f, new[] { SymbolId.V }, 30f, 1.5f, EnemyKind.Normal, EnemyMotion.Rush));
            _game.Spawn(new SpawnEntry(0f, new[] { SymbolId.Horizontal }, 200f, 1.2f, EnemyKind.Normal, EnemyMotion.Swoop));
            _game.Spawn(new SpawnEntry(0f, new[] { SymbolId.Horizontal, SymbolId.V }, 300f, 0.6f));
            yield return WaitFor(() => rusher.IsWindingUp, 10f, "the rusher to wind up");
            yield return Frames(0.3f);
            Assert.IsTrue(rusher.View.WarningShown, "the line to the hero shows while it winds up");
            yield return Shot("08_rush_windup");

            UseStage(BossStage(0.9f, SymbolId.V, SymbolId.Horizontal, SymbolId.V, SymbolId.Horizontal), SymbolId.Horizontal, SymbolId.V);
            yield return Frames(1f);
            var banner = UnityEngine.Object.FindAnyObjectByType<Banner>();
            Assert.IsTrue(banner.Warning, "WARNING while the boss comes in");
            yield return Shot("09_boss_warning");
            yield return Frames(2.4f);
            yield return Shot("09_boss");

            UseIdleStage(SymbolId.Horizontal);
            yield return Frames(1.6f);
            yield return TakeHit();
            yield return null;
            yield return Shot("10_damage");

            yield return Frames(1f);
            _game.Pause();
            yield return Frames(PanelIntro.Duration + 0.1f);
            yield return Shot("11_pause");
            _game.Resume();

            UseIdleStage(SymbolId.Horizontal);
            yield return Frames(1.6f);
            for (int i = 0; i < 4; i++)
                SpawnAround(SymbolId.Horizontal, 45f + i * 90f, 5f);
            yield return Frames(0.3f);
            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual(4, _game.Score.Combo);
            _game.ForceClear();
            Assert.AreEqual(3, _game.LastClear.Stars);
            Assert.AreEqual(Texts.MaxCombo(4), Hud.ClearComboText);
            yield return WaitFor(() => Hud.PanelsSettled, 6f, "the clear screen");
            yield return Frames(0.3f);
            yield return Shot("12_clear");

            UseIdleStage(SymbolId.Horizontal);
            for (int i = 0; i < _game.MaxHp; i++)
                yield return TakeHit();
            Assert.AreEqual(GameState.GameOver, _game.State);
            yield return Frames(PanelIntro.Duration + 0.3f);
            yield return Shot("13_game_over");
        }

        [UnityTest]
        public IEnumerator EveryEnemyKindHasItsOwnColorAndShape()
        {
            yield return LoadMain();
            Time.captureDeltaTime = 1f / 60f;
            UseStage(BossStage(1.2f, SymbolId.V, SymbolId.Horizontal, SymbolId.V), SymbolId.Horizontal, SymbolId.V);
            yield return WaitFor(() => _game.CurrentBoss != null && _game.CurrentBoss.transform.position.y < 5.2f, 10f, "the boss to come in");

            var enemies = new[]
            {
                _game.SpawnAt(new[] { SymbolId.Horizontal }, new Vector3(-3.4f, 1.2f), 0f),
                _game.SpawnAt(new[] { SymbolId.V, SymbolId.Horizontal, SymbolId.V }, new Vector3(0f, -2.8f), 0f),
                _game.SpawnAt(new[] { SymbolId.V }, new Vector3(3.4f, 1.2f), 0f, EnemyKind.Normal, EnemyMotion.Rush),
                _game.SpawnAt(new[] { SymbolId.Horizontal }, new Vector3(-2.8f, -5.4f), 0f, EnemyKind.Normal, EnemyMotion.Swoop),
                _game.SpawnAt(new[] { SymbolId.V, SymbolId.Horizontal, SymbolId.V }, new Vector3(2.6f, -5.4f), 0f, EnemyKind.Armored),
            };
            yield return Frames(0.6f);
            yield return Screenshots.Capture(_camera, "enemy_lineup", 720, 1280);

            var looks = enemies.Select(e => e.Look).Append(EnemyLook.Boss).ToList();
            CollectionAssert.AreEqual(new[] { EnemyLook.Normal, EnemyLook.Multi, EnemyLook.Rush, EnemyLook.Swoop, EnemyLook.Armored, EnemyLook.Boss }, looks);
            var colors = looks.Select(NeonPalette.For).ToList();
            for (int i = 0; i < colors.Count; i++)
            {
                for (int j = i + 1; j < colors.Count; j++)
                {
                    float d = Mathf.Abs(colors[i].r - colors[j].r) + Mathf.Abs(colors[i].g - colors[j].g) + Mathf.Abs(colors[i].b - colors[j].b);
                    Assert.Greater(d, 0.3f, $"{looks[i]} and {looks[j]} are too close in color");
                }
            }
            var shapes = enemies.Select(e => e.Body.sprite.name).Append(_game.CurrentBoss.Body.sprite.name).ToList();
            CollectionAssert.AllItemsAreUnique(shapes, "each kind has its own outline: " + string.Join(", ", shapes));
            Assert.AreEqual(3, enemies[4].GetComponentInChildren<ArmorView>().Plates.Count(p => p.enabled), "three plates");
        }

        // One frame every 1/30 s from the stroke on, for each kind of hit.
        [UnityTest]
        public IEnumerator HitEffectsFrameByFrame()
        {
            yield return LoadMain();
            Time.captureDeltaTime = 1f / 60f;
            UseIdleStage(SymbolId.Horizontal, SymbolId.V);
            yield return Frames(1.6f);
            var director = Director;
            var log = new List<string>();

            IEnumerator Sequence(string name, int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    log.Add($"{name} {i:00}: timeScale {Time.timeScale:0.00} hitStop {director.HitStopActive} shake {director.ShakeOffset.magnitude:0.000} flash {director.FlashAlpha:0.00} edge {director.EdgeAlpha:0.00} popups {UnityEngine.Object.FindAnyObjectByType<ScorePopups>().Active} particles {Particles()}");
                    yield return Screenshots.Capture(_camera, $"fx_{name}_{i:00}", 540, 960);
                }
            }

            // Four at once and a two-symbol enemy losing its first symbol.
            for (int i = 0; i < 4; i++)
                SpawnAround(SymbolId.Horizontal, 20f + i * 90f, 4.4f);
            _game.SpawnAt(new[] { SymbolId.Horizontal, SymbolId.V }, new Vector3(0f, -5f), 0f);
            yield return Frames(0.4f);
            int shakes = director.ShakesRequested, flashes = director.FlashesRequested, stops = director.HitStops;
            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.IsTrue(director.HitStopActive, "the game freezes for a moment on the hit");
            Assert.Less(Time.timeScale, 0.1f);
            Assert.Greater(director.FlashAlpha, 0f);
            Assert.Greater(director.ShakesRequested, shakes);
            Assert.Greater(director.FlashesRequested, flashes);
            Assert.Greater(director.HitStops, stops);
            Assert.AreEqual(Texts.MultiSlash(4), UnityEngine.Object.FindAnyObjectByType<Callout>().Shown);
            Assert.GreaterOrEqual(UnityEngine.Object.FindAnyObjectByType<ScorePopups>().Active, 4, "a score flies off every enemy");
            yield return Sequence("multikill", 12);
            Assert.IsFalse(director.HitStopActive, "the freeze is short");
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(0f, director.FlashAlpha, "the flash has faded");

            // Armor: the plate splits into its eight sides.
            _game.Score.BreakCombo();
            var armored = _game.SpawnAt(new[] { SymbolId.V, SymbolId.Horizontal, SymbolId.V }, new Vector3(0f, 4.4f), 0f, EnemyKind.Armored);
            yield return Frames(0.5f);
            int shatters = director.PlateShatters;
            yield return DrawSymbol(SymbolId.V);
            Assert.AreEqual(shatters + 1, director.PlateShatters);
            Assert.IsFalse(armored.GetComponentInChildren<ArmorView>().Plates[2].enabled, "the outer plate is gone");
            yield return Sequence("armor", 8);

            // Rush: the wind-up warning.
            var rusher = _game.Spawn(new SpawnEntry(0f, new[] { SymbolId.V }, 60f, 1.5f, EnemyKind.Normal, EnemyMotion.Rush));
            yield return WaitFor(() => rusher.IsWindingUp, 10f, "the wind-up");
            Assert.IsTrue(rusher.View.WarningShown);
            yield return Sequence("rush_windup", 6);
            yield return WaitFor(() => rusher == null || rusher.IsCharging, 5f, "the charge");
            if (rusher != null)
            {
                yield return null;
                Assert.IsTrue(rusher.View.StreakShown, "a streak behind the charge");
            }

            // Damage: red edges, a red pulse in the floor, the hero loses an orb.
            UseIdleStage(SymbolId.Horizontal, SymbolId.V);
            yield return Frames(1.6f);
            yield return TakeHit();
            Assert.Greater(director.EdgeAlpha, 0f);
            Assert.AreEqual(_game.Hp, _game.Hero.View.OrbsShown, "one orb per HP left");
            Assert.AreEqual(_game.Hp, Hud.HpShown);
            yield return Sequence("damage", 8);

            // The boss: warning, impact, hit, fall.
            UseStage(BossStage(1f, SymbolId.V, SymbolId.Horizontal), SymbolId.Horizontal, SymbolId.V);
            yield return Sequence("boss_appear", 4);
            yield return WaitFor(() => _game.CurrentBoss != null && _game.CurrentBoss.transform.position.y < 5.5f && _game.StageTime > 2.6f, 10f, "the boss");
            yield return DrawSymbol(SymbolId.V);
            yield return Sequence("boss_hit", 6);
            yield return DrawSymbol(SymbolId.Horizontal);
            yield return Sequence("boss_defeat", 14);

            File.WriteAllLines(Path.Combine(Screenshots.Directory, "fx_frames.txt"), log);
            foreach (var line in log)
                TestContext.WriteLine(line);
        }

        static int Particles() => UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude).Sum(p => p.particleCount);

        [UnityTest]
        public IEnumerator ReducedEffectsStopShakeAndFlash()
        {
            yield return LoadMain();
            Time.captureDeltaTime = 1f / 60f;
            UseIdleStage(SymbolId.Horizontal);
            yield return Frames(1.6f);
            var director = Director;
            var cameraHome = _camera.transform.localPosition;
            var background = UnityEngine.Object.FindAnyObjectByType<BackgroundView>();

            IEnumerator Watch(Action<float, float, float, float, Vector3> frame)
            {
                for (int i = 0; i < 40; i++)
                {
                    frame(director.ShakeOffset.magnitude, director.FlashAlpha, director.EdgeAlpha, background.PulseLevel, _camera.transform.localPosition);
                    yield return null;
                }
            }

            IEnumerator HitsOfEveryKind()
            {
                for (int i = 0; i < 3; i++)
                    SpawnAround(SymbolId.Horizontal, i * 120f, 4.5f);
                yield return DrawSymbol(SymbolId.Horizontal);
            }

            // Full effects: the screen shakes and flashes.
            float maxShake = 0f, maxFlash = 0f, maxEdge = 0f;
            yield return HitsOfEveryKind();
            yield return Watch((s, f, e, p, c) => { maxShake = Mathf.Max(maxShake, s); maxFlash = Mathf.Max(maxFlash, f); });
            yield return TakeHit();
            yield return Watch((s, f, e, p, c) => { maxShake = Mathf.Max(maxShake, s); maxEdge = Mathf.Max(maxEdge, e); });
            Assert.Greater(maxShake, 0.02f);
            Assert.Greater(maxFlash, 0.05f);
            Assert.Greater(maxEdge, 0.1f);

            // Reduced: the same moments, still asked for, but nothing moves or flashes.
            yield return Frames(2.5f);
            PlayerProgress.Current.ReduceEffects = true;
            UseIdleStage(SymbolId.Horizontal);
            yield return Frames(1.6f);
            int shakes = director.ShakesRequested, flashes = director.FlashesRequested, particles = director.ParticlesEmitted, stops = director.HitStops;
            yield return HitsOfEveryKind();
            yield return Watch((s, f, e, p, c) =>
            {
                Assert.AreEqual(0f, s, "no shake");
                Assert.AreEqual(0f, f, "no flash");
                Assert.AreEqual(cameraHome, c, "the camera stays put");
            });
            yield return TakeHit();
            yield return Watch((s, f, e, p, c) =>
            {
                Assert.AreEqual(0f, s, "no shake on damage");
                Assert.AreEqual(0f, f, "no flash on damage");
                Assert.AreEqual(0f, e, "no red edges");
                Assert.AreEqual(0f, p, "no pulse in the floor");
            });
            Assert.Greater(director.ShakesRequested, shakes, "the game still asked for them");
            Assert.Greater(director.FlashesRequested, flashes);
            Assert.Greater(director.ParticlesEmitted, particles, "the bursts of light stay");
            Assert.Greater(director.HitStops, stops, "the short freeze stays (it is not a flash or a shake)");
            yield return Screenshots.Capture(_camera, "reduced_effects_damage", 540, 960);
        }

        [UnityTest]
        public IEnumerator ReduceEffectsIsASavedSetting()
        {
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            yield return Click("Main Menu/Settings Button");
            var toggle = GameObject.Find("Settings/Reduce Effects").GetComponent<Toggle>();
            Assert.IsFalse(toggle.isOn);
            yield return ClickRect((RectTransform)GameObject.Find("Settings/Reduce Effects/Background").transform);
            Assert.IsTrue(toggle.isOn);
            Assert.IsTrue(PlayerProgress.Current.ReduceEffects);
            yield return Click("Settings/Back Button");
            Relaunch();
            Assert.IsTrue(PlayerProgress.Current.ReduceEffects, "kept after a restart");
            yield return Click("Main Menu/Settings Button");
            Assert.IsTrue(GameObject.Find("Settings/Reduce Effects").GetComponent<Toggle>().isOn, "the switch shows the saved value");
        }

        IEnumerator ClickRect(RectTransform rect)
        {
            var screen = RectTransformUtility.WorldToScreenPoint(_camera, rect.TransformPoint(rect.rect.center));
            Move(_mouse.position, screen);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
        }

        // Real play of the densest stages since the pace went up (DifficultyModel.Pace): a quick
        // player strikes the most urgent enemy every 0.6 s while frame times, particles and the
        // number of enemies on screen are recorded. Editor frame times, as above.
        [UnityTest]
        public IEnumerator DenseStagesStayWellUnderAFrame([Values(100, 300)] int stage)
        {
            yield return LoadMain();
            _game.LoadStage(stage);
            Assert.AreEqual(GameState.Playing, _game.State);
            int vsync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var player = _game.StartCoroutine(StrikeMostUrgent(0.6f));
            Benchmark.Result result = default;
            try
            {
                yield return Benchmark.Watch(_game, 45f, r => result = r);
            }
            finally
            {
                _game.StopCoroutine(player);
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = target;
            }
            var line = $"stage {stage} ({_game.State}, HP {_game.Hp}) editor {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceName}: {result}";
            TestContext.WriteLine(line);
            File.WriteAllText(Path.Combine(Screenshots.Directory, $"benchmark_stage{stage}_editor.txt"), line + "\n");
            Assert.Greater(result.PeakEnemies, 6, "a crowded screen was measured");
            Assert.Less(result.P95Ms, 16.6f, "95% of frames inside one 60 Hz frame");
            int cap = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include).Sum(p => p.main.maxParticles);
            Assert.LessOrEqual(result.PeakParticles, cap);
        }

        IEnumerator StrikeMostUrgent(float interval)
        {
            while (_game != null && _game.State == GameState.Playing)
            {
                yield return new WaitForSeconds(interval);
                Enemy target = null;
                float best = float.MaxValue;
                foreach (var e in _game.Enemies)
                {
                    if (e == null || e.Distance > 7.5f)
                        continue;
                    float slack = e.TimeToReach(_game.Hero.Radius + e.Radius) - e.Remaining.Count;
                    if (slack < best)
                    {
                        best = slack;
                        target = e;
                    }
                }
                if (target != null)
                    _game.StrikeSymbol(target.Symbol);
                else if (_game.CurrentBoss != null && _game.CurrentBoss.Hp > 0)
                    _game.StrikeSymbol(_game.CurrentBoss.Symbol);
            }
        }

        // The busiest moment: twelve enemies of every kind cut down together, over and over, with
        // the glow on. Frame times are those of the editor, which is slower than a player build.
        [UnityTest]
        public IEnumerator BusiestMomentStaysWellUnderAFrame()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            yield return new WaitForSecondsRealtime(1.6f);
            int vsync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Benchmark.Result result = default;
            try
            {
                yield return Benchmark.Run(_game, 10f, r => result = r);
            }
            finally
            {
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = target;
            }
            var line = $"editor {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceName}: {result}";
            TestContext.WriteLine(line);
            File.WriteAllText(Path.Combine(Screenshots.Directory, "benchmark_editor.txt"), line + "\n");
            Assert.Greater(result.Waves, 8, "enough waves to measure");
            Assert.Less(result.P95Ms, 16.6f, "95% of frames inside one 60 Hz frame");
            int cap = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include).Sum(p => p.main.maxParticles);
            Assert.LessOrEqual(result.PeakParticles, cap);
            Assert.LessOrEqual(cap, 1000, "particles are capped");
        }
    }
}
