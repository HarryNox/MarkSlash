using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MarkSlash.Audio;
using MarkSlash.Flow;
using MarkSlash.Gameplay;
using MarkSlash.Progress;
using MarkSlash.Stages;
using MarkSlash.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MarkSlash.Tests
{
    // Each sound is asked for at its moment with its own clip (the clip handed to the audio source
    // is checked, step by step for the graded ones), the music follows the screen and loops, and
    // the volume sliders reach the audio sources.
    public class AudioTests : GameTestBase
    {
        GameHud Hud => UnityEngine.Object.FindAnyObjectByType<GameHud>();

        static readonly Dictionary<SoundCue, int> Steps = new Dictionary<SoundCue, int>
        {
            { SoundCue.Combo, 8 }, { SoundCue.ArmorBreak, 3 }, { SoundCue.Star, 3 },
        };

        // One distinct clip per cue, and per step for the graded cues.
        Dictionary<SoundCue, AudioClip[]> _clips;
        Dictionary<MusicCue, AudioClip> _music;
        readonly List<(SoundCue cue, AudioClip clip)> _played = new List<(SoundCue, AudioClip)>();
        readonly List<(SoundCue cue, bool on)> _loops = new List<(SoundCue, bool)>();
        readonly List<MusicCue> _started = new List<MusicCue>();

        SoundSet MakeSet(float musicSeconds = 0.01f)
        {
            var set = ScriptableObject.CreateInstance<SoundSet>();
            _created.Add(set);
            _clips = new Dictionary<SoundCue, AudioClip[]>();
            foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue)))
            {
                int n = Steps.TryGetValue(cue, out int s) ? s : 1;
                var clips = new AudioClip[n];
                for (int i = 0; i < n; i++)
                {
                    clips[i] = AudioClip.Create($"{cue} {i + 1}", 4410, 1, 44100, false);
                    _created.Add(clips[i]);
                }
                _clips[cue] = clips;
                if (n > 1)
                    set.SetSteps(cue, clips);
                else
                    set.Set(cue, clips[0]);
            }
            _music = new Dictionary<MusicCue, AudioClip>();
            foreach (MusicCue cue in Enum.GetValues(typeof(MusicCue)))
            {
                if (cue == MusicCue.None)
                    continue;
                var clip = AudioClip.Create(cue.ToString(), Mathf.Max(1, (int)(44100 * musicSeconds)), 1, 44100, false);
                _music[cue] = clip;
                set.Set(cue, clip);
                _created.Add(clip);
            }
            return set;
        }

        void Listen(SoundPlayer player)
        {
            player.SoundPlayed += (cue, clip) => _played.Add((cue, clip));
            player.LoopChanged += (cue, clip, on) =>
            {
                Assert.AreSame(_clips[cue][0], clip);
                _loops.Add((cue, on));
            };
            player.MusicStarted += (cue, clip) =>
            {
                Assert.AreSame(_music[cue], clip, cue.ToString());
                _started.Add(cue);
            };
        }

        AudioClip Clip(SoundCue cue, int step = 0) => _clips[cue][step];

        // A point on the game view as a fraction of its size, away from the buttons.
        Vector2 At(float x, float y) => new Vector2(_camera.pixelRect.xMin + _camera.pixelRect.width * x, _camera.pixelRect.yMin + _camera.pixelRect.height * y);

        void AssertPlayed(string what, params (SoundCue cue, int step)[] expected)
        {
            var want = expected.Select(e => $"{e.cue} {e.step + 1}").ToList();
            var got = _played.Select(p => p.clip.name).ToList();
            CollectionAssert.AreEqual(want, got, what);
            _played.Clear();
        }

        static (SoundCue, int) S(SoundCue cue, int step = 0) => (cue, step);

        IEnumerator TakeHit()
        {
            while (_game.IsInvulnerable)
                yield return null;
            SpawnAround(SymbolId.Horizontal, 90f, 0.2f);
            yield return null;
            yield return null;
        }

        static StageData BossStage(params SymbolId[] symbols)
        {
            var stage = ScriptableObject.CreateInstance<StageData>();
            stage.SetSpawns(new SpawnEntry[0]);
            stage.SetBoss(new BossData
            {
                enabled = true,
                appearTime = 0f,
                angle = 0f,
                symbols = symbols.ToList(),
                speed = 0.2f,
                knockback = 1f,
                summonCycle = 30f,
            });
            return stage;
        }

        [UnityTest]
        public IEnumerator EverySoundPlaysItsClipAtItsMoment()
        {
            yield return LoadMain();
            _game.Sound.Sounds = MakeSet();
            Listen(_game.Sound);

            UseIdleStage(SymbolId.Horizontal, SymbolId.V);
            CollectionAssert.AreEqual(new[] { MusicCue.Stage }, _started);
            AssertPlayed("play begins", S(SoundCue.StageStart));

            // Two at once: the multi-kill sound, with the first combo step layered over it.
            SpawnAround(SymbolId.Horizontal, 0f, 5f);
            SpawnAround(SymbolId.Horizontal, 180f, 5f);
            yield return DrawSymbol(SymbolId.Horizontal);
            AssertPlayed("two defeated by one stroke", S(SoundCue.StrokeStart), S(SoundCue.RecognizeSuccess), S(SoundCue.DefeatMulti), S(SoundCue.Combo, 0));
            CollectionAssert.AreEqual(new[] { (SoundCue.StrokeLoop, true), (SoundCue.StrokeLoop, false) }, _loops, "the drawing hiss runs only while drawing");
            _loops.Clear();

            // A quick follow-up: one enemy, the combo climbs a step.
            SpawnAround(SymbolId.Horizontal, 90f, 5f);
            yield return DrawSymbol(SymbolId.Horizontal);
            AssertPlayed("combo of 3", S(SoundCue.StrokeStart), S(SoundCue.RecognizeSuccess), S(SoundCue.EnemyDefeat), S(SoundCue.Combo, 1));

            // Combos past 9 stay on the last step.
            for (int combo = 4; combo <= 10; combo++)
            {
                SpawnAround(SymbolId.Horizontal, combo * 30f, 5f);
                yield return DrawSymbol(SymbolId.Horizontal);
                Assert.AreEqual(combo, _game.Score.Combo);
                Assert.AreSame(Clip(SoundCue.Combo, Mathf.Min(combo - 2, 7)), _played.Last().clip, $"combo {combo}");
                _played.Clear();
            }

            _game.Score.BreakCombo();
            SpawnAround(SymbolId.Horizontal, 45f, 5f);
            yield return DrawSymbol(SymbolId.Horizontal);
            AssertPlayed("a single defeat, no combo", S(SoundCue.StrokeStart), S(SoundCue.RecognizeSuccess), S(SoundCue.EnemyDefeat));

            yield return DrawWorld(StrokeFactory.Zigzag(8, 1f, 0.3f), 5f, new Vector2(-2.5f, 0f));
            AssertPlayed("not recognized", S(SoundCue.StrokeStart), S(SoundCue.RecognizeFail));

            yield return DrawSymbol(SymbolId.V);
            AssertPlayed("recognized, nothing to hit", S(SoundCue.StrokeStart), S(SoundCue.RecognizeSuccess));

            yield return TakeHit();
            AssertPlayed("hit", S(SoundCue.Damage));

            // Armor: one step per plate, the third when the enemy falls with it.
            _game.SpawnAt(new[] { SymbolId.V, SymbolId.Horizontal, SymbolId.V }, new Vector3(0f, 5f), 0f, EnemyKind.Armored);
            yield return DrawSymbol(SymbolId.V);
            AssertPlayed("first plate", S(SoundCue.StrokeStart), S(SoundCue.RecognizeSuccess), S(SoundCue.ArmorBreak, 0));
            _game.Score.BreakCombo();
            yield return DrawSymbol(SymbolId.Horizontal);
            AssertPlayed("second plate", S(SoundCue.StrokeStart), S(SoundCue.RecognizeSuccess), S(SoundCue.ArmorBreak, 1));
            _game.Score.BreakCombo();
            yield return DrawSymbol(SymbolId.V);
            AssertPlayed("last plate, enemy down", S(SoundCue.StrokeStart), S(SoundCue.RecognizeSuccess), S(SoundCue.EnemyDefeat), S(SoundCue.ArmorBreak, 2));
            Assert.AreEqual(0, _game.Enemies.Count);

            yield return Click("Canvas/Safe Area/Pause Button");
            AssertPlayed("pause", S(SoundCue.Button));
            yield return Click("Pause Panel/Resume Button");
            AssertPlayed("resume", S(SoundCue.Button));

            // The boss: its alarm over silence, its music from the impact on.
            _game.Score.BreakCombo();
            _started.Clear();
            UseStage(BossStage(SymbolId.V, SymbolId.Horizontal), SymbolId.Horizontal, SymbolId.V);
            yield return null;
            Assert.IsNotNull(_game.CurrentBoss);
            AssertPlayed("boss stage begins", S(SoundCue.StageStart), S(SoundCue.BossAppear));
            Assert.AreEqual(MusicCue.None, _game.Sound.CurrentMusic, "the alarm plays alone");
            float appeared = _game.StageTime;
            yield return WaitFor(() => _game.Sound.CurrentMusic == MusicCue.Boss, 5f, "the boss music");
            Assert.GreaterOrEqual(_game.StageTime - appeared, 2.2f, "after the alarm's impact");
            // The stage music carried on from the last stage, so only the boss music starts.
            CollectionAssert.AreEqual(new[] { MusicCue.Boss }, _started);

            yield return DrawSymbol(SymbolId.V);
            AssertPlayed("boss hit", S(SoundCue.StrokeStart), S(SoundCue.RecognizeSuccess), S(SoundCue.BossHit));
            _game.Score.BreakCombo();
            yield return DrawSymbol(SymbolId.Horizontal);
            yield return null;
            Assert.AreEqual(GameState.Cleared, _game.State);
            AssertPlayed("boss down", S(SoundCue.StrokeStart), S(SoundCue.RecognizeSuccess), S(SoundCue.BossDefeat), S(SoundCue.StageClear));
            Assert.AreEqual(MusicCue.None, _game.Sound.CurrentMusic, "music stops for the clear jingle");

            // The stars land one by one, each with its own sound.
            int stars = _game.LastClear.Stars;
            Assert.AreEqual(_game.Hp, stars, "one star per HP left");
            Assert.Greater(stars, 0);
            yield return WaitFor(() => Hud.PanelsSettled, 6f, "the stars");
            AssertPlayed("stars", Enumerable.Range(0, stars).Select(i => S(SoundCue.Star, i)).ToArray());

            yield return Click("Clear Panel/Stages Button");
            CollectionAssert.AreEquivalent(new[] { "Button 1", "Transition 1" }, _played.Select(p => p.clip.name).ToList(), "a button and the screen change");
            _played.Clear();
            yield return WaitForScene(SceneFlow.TitleScene);

            var title = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
            title.Sound.Sounds = MakeSet();
            Listen(title.Sound);
            Assert.AreEqual(TitlePage.StageSelect, title.Page, "the clear panel leads to the stage list");
            yield return Click("Stage Select/Back Button");
            AssertPlayed("back to the menu", S(SoundCue.UiBack));
            yield return Click("Main Menu/Settings Button");
            yield return Click("Settings/Back Button");
            AssertPlayed("forward and back", S(SoundCue.Button), S(SoundCue.UiBack));
            yield return Click("Main Menu/Stage Select Button");
            yield return PressBack();
            AssertPlayed("the back key", S(SoundCue.Button), S(SoundCue.UiBack));
        }

        [UnityTest]
        public IEnumerator MusicFollowsTheScreenAndLoops()
        {
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            var title = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
            Assert.AreEqual(MusicCue.Title, title.Sound.CurrentMusic);
            Assert.AreEqual("title_bgm", title.Sound.MusicSource.clip.name, "the real title music");
            Assert.IsTrue(title.Sound.MusicSource.loop);

            // A short clip shows the loop: it keeps playing past its own length.
            title.Sound.Sounds = MakeSet(0.25f);
            title.Sound.StopMusic();
            title.Sound.PlayMusic(MusicCue.Title);
            var source = title.Sound.MusicSource;
            Assert.AreSame(_music[MusicCue.Title], source.clip);
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.IsTrue(source.isPlaying, "still playing after three lengths of the clip");
            Assert.IsTrue(source.loop);

            yield return Click("Main Menu/Play Button");
            yield return WaitForScene(SceneFlow.GameScene);
            Assert.AreEqual(MusicCue.Stage, _game.Sound.CurrentMusic);
            Assert.AreEqual("stage_bgm", _game.Sound.MusicSource.clip.name);
            Assert.IsTrue(_game.Sound.MusicSource.loop);

            _game.Pause();
            Assert.IsFalse(_game.Sound.MusicSource.isPlaying, "paused with the game");
            _game.Resume();
            Assert.IsTrue(_game.Sound.MusicSource.isPlaying);

            UseStage(BossStage(SymbolId.V), SymbolId.Horizontal, SymbolId.V);
            yield return WaitFor(() => _game.Sound.CurrentMusic == MusicCue.Boss, 5f, "the boss music");
            Assert.AreEqual("boss_bgm", _game.Sound.MusicSource.clip.name);
            Assert.IsTrue(_game.Sound.MusicSource.loop);

            for (int i = 0; i < _game.MaxHp; i++)
                yield return TakeHit();
            Assert.AreEqual(GameState.GameOver, _game.State);
            Assert.AreEqual(MusicCue.None, _game.Sound.CurrentMusic);
            Assert.IsFalse(_game.Sound.MusicSource.isPlaying);
        }

        [UnityTest]
        public IEnumerator StrokeHissLoopsOnlyWhileDrawingAndStopsOnPause()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            var loop = _game.Sound.LoopSource;
            Assert.IsFalse(loop.isPlaying);

            Move(_mouse.position, At(0.3f, 0.4f));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Move(_mouse.position, At(0.45f, 0.4f));
            yield return null;
            yield return null;
            Assert.IsTrue(loop.isPlaying, "plays while the finger is down");
            Assert.IsTrue(loop.loop);
            Assert.AreEqual("stroke_loop", loop.clip.name);
            Assert.AreEqual(SoundCue.StrokeLoop, _game.Sound.CurrentLoop);
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
            Assert.IsFalse(loop.isPlaying, "stops when the finger lifts");

            Press(_mouse.leftButton);
            yield return null;
            Move(_mouse.position, At(0.6f, 0.42f));
            yield return null;
            yield return null;
            Assert.IsTrue(loop.isPlaying);
            _game.Pause();
            yield return null;
            Assert.IsFalse(loop.isPlaying, "pause silences it");
            Release(_mouse.leftButton);
            yield return null;
        }

        [UnityTest]
        public IEnumerator VolumeSlidersSetEverySource()
        {
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            var title = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
            yield return Click("Main Menu/Settings Button");
            var sound = title.Sound;
            Assert.AreEqual(SaveData.DefaultMusicVolume, sound.MusicSource.volume, 1e-3f, "starts at the saved default");

            title.Settings.MusicSlider.value = 0.3f;
            title.Settings.SoundSlider.value = 0.6f;
            yield return null;
            Assert.AreEqual(0.3f, sound.MusicSource.volume, 1e-3f, "music follows its slider right away");
            Assert.AreEqual(0.6f, sound.EffectSource.volume, 1e-3f);
            Assert.AreEqual(0.6f, sound.LoopSource.volume, 1e-3f);
            Assert.AreEqual(0.6f, SoundPlayer.ButtonSource.volume, 1e-3f);
            Assert.AreEqual("30%", GameObject.Find("Settings/Music Value").GetComponent<UnityEngine.UI.Text>().text);

            yield return Click("Settings/Back Button");
            Relaunch();
            Assert.AreEqual(0.3f, PlayerProgress.Current.MusicVolume, 1e-3f, "saved");
            Assert.AreEqual(0.6f, PlayerProgress.Current.SoundVolume, 1e-3f);

            yield return Click("Main Menu/Play Button");
            yield return WaitForScene(SceneFlow.GameScene);
            Assert.AreEqual(0.3f, _game.Sound.MusicSource.volume, 1e-3f, "the game scene starts at the saved volume");
            Assert.AreEqual(0.6f, _game.Sound.EffectSource.volume, 1e-3f);
            Assert.AreEqual(0.6f, _game.Sound.LoopSource.volume, 1e-3f);
        }
    }
}
