using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MarkSlash.Audio;
using MarkSlash.Effects;
using MarkSlash.Flow;
using MarkSlash.Gameplay;
using MarkSlash.Stages;
using MarkSlash.Theming;
using MarkSlash.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    public class FeedbackTests : GameTestBase
    {
        GameHud Hud => UnityEngine.Object.FindAnyObjectByType<GameHud>();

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
                speed = 0.3f,
                knockback = 1f,
                summonCycle = 30f,
            });
            return stage;
        }

        Sprite MakeSprite(Color color, int size = 64)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = color;
            tex.SetPixels(pixels);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            _created.Add(tex);
            _created.Add(sprite);
            return sprite;
        }

        IEnumerator TakeHit()
        {
            while (_game.IsInvulnerable)
                yield return null;
            SpawnAround(SymbolId.Horizontal, 90f, 0.2f);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator ComboCountsMultiKillsAndQuickFollowUpsAndBreaksOnDamage()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal, SymbolId.V);
            Time.captureDeltaTime = 1f / 30f;
            for (int i = 0; i < 3; i++)
                SpawnAround(SymbolId.Horizontal, i * 120f, 6f);
            SpawnAround(SymbolId.V, 60f, 6f);
            SpawnAround(SymbolId.V, 300f, 6f);
            yield return null;
            Assert.IsNull(Hud.ComboText);
            Assert.AreEqual("0", Hud.ScoreText);

            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual("3", Hud.ComboText, "three enemies in one stroke");
            Assert.AreEqual(100 + 110 + 120, _game.Score.Score);
            Assert.AreEqual("330", Hud.ScoreText);
            yield return Screenshots.Capture(_camera, "combo", 720, 1280);

            yield return DrawSymbol(SymbolId.V);
            Assert.AreEqual("5", Hud.ComboText, "a quick follow-up keeps counting");
            Assert.AreEqual(330 + 130 + 140, _game.Score.Score);

            yield return TakeHit();
            Assert.AreEqual(_game.MaxHp - 1, _game.Hp);
            Assert.IsNull(Hud.ComboText, "damage breaks the combo");
            Assert.AreEqual(0, _game.Score.Combo);
            Assert.AreEqual(600, _game.Score.Score, "the score stays");

            SpawnAround(SymbolId.Horizontal, 0f, 5f);
            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual(1, _game.Score.Combo);
            Assert.IsNull(Hud.ComboText, "a single hit is not shown as a combo");
            Assert.AreEqual(700, _game.Score.Score);

            SpawnAround(SymbolId.Horizontal, 0f, 5f);
            SpawnAround(SymbolId.Horizontal, 180f, 5f);
            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual("3", Hud.ComboText);
            Assert.AreEqual(5, _game.Score.MaxCombo);

            float window = _game.Score.Rules.comboWindow;
            yield return new WaitForSeconds(window + 0.2f);
            Assert.IsNull(Hud.ComboText, "the combo ends when the window passes");
        }

        // The clear screen shows the longest combo of the stage, not the one running at the end
        // (a combo broken by damage, or one that ran out, still counts).
        [UnityTest]
        public IEnumerator ClearScreenShowsTheLongestComboOfTheStage()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal, SymbolId.V);
            Time.captureDeltaTime = 1f / 30f;
            for (int i = 0; i < 4; i++)
                SpawnAround(SymbolId.Horizontal, i * 90f, 6f);
            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual(4, _game.Score.Combo);

            yield return TakeHit();
            Assert.AreEqual(0, _game.Score.Combo, "damage breaks the combo");
            SpawnAround(SymbolId.V, 0f, 5f);
            SpawnAround(SymbolId.V, 180f, 5f);
            yield return DrawSymbol(SymbolId.V);
            Assert.AreEqual(2, _game.Score.Combo);
            int scoreBeforeClear = _game.Score.Score;

            _game.ForceClear();
            Assert.AreEqual(GameState.Cleared, _game.State);
            Assert.AreEqual(4, _game.Score.MaxCombo);
            Assert.AreEqual(Texts.MaxCombo(4), Hud.ClearComboText);
            Assert.AreEqual(scoreBeforeClear + _game.Hp * _game.Score.Rules.hpBonus, _game.LastClear.Score, "the HP bonus is added on top");
        }

        // Cleared without a single hit: the score is only the HP bonus, and there was no combo.
        [UnityTest]
        public IEnumerator ClearWithoutHitsShowsNoCombo()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            _game.ForceClear();
            Assert.AreEqual(_game.MaxHp * _game.Score.Rules.hpBonus, _game.LastClear.Score);
            Assert.AreEqual(Texts.MaxCombo(0), Hud.ClearComboText);
        }

        [UnityTest]
        public IEnumerator ComboTextIsOnlyRebuiltWhenTheComboChanges()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            SpawnAround(SymbolId.Horizontal, 0f, 6f);
            SpawnAround(SymbolId.Horizontal, 180f, 6f);
            yield return DrawSymbol(SymbolId.Horizontal);
            string shown = Hud.ComboText;
            Assert.AreEqual("2", shown);
            for (int i = 0; i < 5; i++)
            {
                yield return null;
                Assert.AreSame(shown, Hud.ComboText, "the same text is kept while the combo stands");
            }
            SpawnAround(SymbolId.Horizontal, 90f, 6f);
            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual("3", Hud.ComboText);
        }

        // Buttons that change scenes must not cut their own click sound short.
        [UnityTest]
        public IEnumerator ButtonSoundOutlivesTheSceneItLeaves()
        {
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            var set = ScriptableObject.CreateInstance<SoundSet>();
            _created.Add(set);
            var clip = AudioClip.Create("Button", 44100, 1, 44100, false);
            _created.Add(clip);
            set.Set(SoundCue.Button, clip);
            var title = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
            title.Sound.Sounds = set;
            int played = 0;
            AudioSource source = null;
            title.Sound.SoundPlayed += (cue, c) =>
            {
                played += cue == SoundCue.Button ? 1 : 0;
                source = SoundPlayer.ButtonSource;
            };

            yield return PressPlay(false);
            yield return WaitForScene(SceneFlow.GameScene);
            Assert.AreEqual(2, played, "Play, then No on the tutorial question");
            Assert.IsTrue(source != null, "the click is played from a source that outlives the title scene");
            Assert.AreEqual("DontDestroyOnLoad", source.gameObject.scene.name);
            Assert.IsTrue(source.enabled && source.gameObject.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator EmptySoundAndEffectSlotsPlayNothingWithoutErrors()
        {
            yield return LoadMain();
            var sounds = ScriptableObject.CreateInstance<SoundSet>();
            sounds.FillSlots();
            var effects = ScriptableObject.CreateInstance<EffectSet>();
            effects.FillSlots();
            _created.Add(sounds);
            _created.Add(effects);

            foreach (var assign in new Action[]
            {
                () => { _game.Sound.Sounds = sounds; _game.Effects.Effects = effects; },
                () => { _game.Sound.Sounds = null; _game.Effects.Effects = null; },
            })
            {
                assign();
                int requests = 0;
                Action<SoundCue, AudioClip> onSound = (c, a) => requests++;
                Action<EffectCue, GameObject> onEffect = (c, g) => requests++;
                _game.Sound.SoundPlayed += onSound;
                _game.Effects.Spawned += onEffect;

                UseStage(BossStage(SymbolId.V, SymbolId.V), SymbolId.Horizontal, SymbolId.V);
                SpawnAround(SymbolId.Horizontal, 90f, 5f);
                SpawnAround(SymbolId.Horizontal, 270f, 5f);
                yield return null;
                yield return DrawSymbol(SymbolId.Horizontal);
                yield return DrawWorld(StrokeFactory.Zigzag(8, 1f, 0.3f), 5f, new Vector2(-2.5f, 0f));
                yield return TakeHit();
                yield return Click("Canvas/Safe Area/Pause Button");
                yield return Click("Pause Panel/Resume Button");
                yield return DrawSymbol(SymbolId.V);
                yield return DrawSymbol(SymbolId.V);
                yield return null;
                Assert.AreEqual(GameState.Cleared, _game.State);

                UseIdleStage(SymbolId.Horizontal);
                for (int i = 0; i < _game.MaxHp; i++)
                    yield return TakeHit();
                Assert.AreEqual(GameState.GameOver, _game.State);

                Assert.AreEqual(0, requests);
                Assert.AreEqual(0, _game.Effects.transform.childCount);
                _game.Sound.SoundPlayed -= onSound;
                _game.Effects.Spawned -= onEffect;
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator EffectPrefabsSpawnWhereThingsHappenAndExpire()
        {
            yield return LoadMain();
            var template = new GameObject("Burst");
            template.SetActive(false);
            _created.Add(template);
            var set = ScriptableObject.CreateInstance<EffectSet>();
            _created.Add(set);
            foreach (EffectCue cue in Enum.GetValues(typeof(EffectCue)))
                set.Set(cue, template, 0.5f);
            _game.Effects.Effects = set;
            var spawned = new List<(EffectCue cue, Vector3 at, GameObject go)>();
            _game.Effects.Spawned += (cue, go) => spawned.Add((cue, go.transform.position, go));

            UseIdleStage(SymbolId.Horizontal, SymbolId.V);
            var single = SpawnAround(SymbolId.Horizontal, 0f, 5f);
            var multi = _game.SpawnAt(new[] { SymbolId.Horizontal, SymbolId.V }, new Vector3(0f, -5f), 0f);
            yield return null;
            var singleAt = single.transform.position;
            var multiAt = multi.transform.position;

            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual(2, spawned.Count);
            Assert.IsTrue(spawned.Any(s => s.cue == EffectCue.EnemyDefeat && Vector3.Distance(s.at, singleAt) < 0.01f));
            Assert.IsTrue(spawned.Any(s => s.cue == EffectCue.SymbolClear && Vector3.Distance(s.at, multiAt) < 0.01f));

            yield return new WaitForSeconds(0.7f);
            Assert.IsTrue(spawned.All(s => s.go == null), "effects are removed after their lifetime");

            spawned.Clear();
            var armored = _game.SpawnAt(new[] { SymbolId.Horizontal, SymbolId.V, SymbolId.Horizontal }, new Vector3(3f, 0f), 0f, EnemyKind.Armored);
            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual(EffectCue.ArmorBreak, spawned.Single().cue);
            Assert.Less(Vector3.Distance(spawned[0].at, armored.transform.position), 0.01f, "where the armored enemy is after the knockback");

            spawned.Clear();
            yield return TakeHit();
            Assert.AreEqual(EffectCue.Damage, spawned.Single().cue);
            Assert.Less(spawned[0].at.magnitude, 0.01f, "at the hero");

            spawned.Clear();
            UseStage(BossStage(SymbolId.V, SymbolId.Horizontal), SymbolId.Horizontal, SymbolId.V);
            yield return null;
            yield return DrawSymbol(SymbolId.V);
            yield return DrawSymbol(SymbolId.Horizontal);
            yield return null;
            CollectionAssert.AreEqual(new[] { EffectCue.BossHit, EffectCue.BossDefeat, EffectCue.StageClear }, spawned.Select(s => s.cue).ToList());
        }

        [UnityTest]
        public IEnumerator ThemeSwapsHeroEnemyBossSymbolAndBackgroundSprites()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal, SymbolId.V);
            var heroBody = _game.Hero.transform.Find("Body").GetComponent<SpriteRenderer>();
            var builtInHero = heroBody.sprite;
            Assert.AreEqual("body_hero", builtInHero.name, "the built-in neon hero");
            var background = GameObject.Find("Background").GetComponent<SpriteRenderer>();
            Assert.IsFalse(background.enabled, "no background until the theme has one");

            var heroSprite = MakeSprite(new Color(0.2f, 0.8f, 0.3f));
            var enemySprite = MakeSprite(new Color(0.9f, 0.3f, 0.2f));
            var bossSprite = MakeSprite(new Color(0.6f, 0.2f, 0.8f));
            var backgroundSprite = MakeSprite(new Color(0.15f, 0.15f, 0.3f), 16);
            var symbolSprite = MakeSprite(new Color(1f, 0.9f, 0.1f), 32);

            var art = ScriptableObject.CreateInstance<SymbolArt>();
            art.SetSprite(SymbolId.Horizontal, symbolSprite);
            var theme = ScriptableObject.CreateInstance<Theme>();
            theme.SymbolArt = art;
            theme.Set(ThemeSlot.Hero, heroSprite);
            theme.Set(ThemeSlot.Enemy, enemySprite);
            theme.Set(ThemeSlot.Boss, bossSprite);
            theme.Set(ThemeSlot.Background, backgroundSprite);
            _created.Add(art);
            _created.Add(theme);

            var original = _game.Theme;
            _game.ThemeApplier.SetTheme(theme);
            Assert.AreSame(heroSprite, heroBody.sprite);
            Assert.IsTrue(background.enabled);
            Assert.AreSame(backgroundSprite, background.sprite);

            var withSprite = SpawnAround(SymbolId.Horizontal, 45f, 5f);
            var withLine = SpawnAround(SymbolId.V, 225f, 5f);
            yield return null;
            Assert.AreSame(enemySprite, withSprite.Body.sprite);
            Assert.AreSame(enemySprite, withLine.Body.sprite);
            var next = withSprite.transform.Find("Symbols/Next");
            Assert.IsFalse(next.GetComponent<LineRenderer>().enabled, "a symbol with a sprite is not drawn as lines");
            var symbolRenderer = next.Find("Sprite").GetComponent<SpriteRenderer>();
            Assert.IsTrue(symbolRenderer.enabled);
            Assert.AreSame(symbolSprite, symbolRenderer.sprite);
            Assert.IsTrue(withLine.transform.Find("Symbols/Next").GetComponent<LineRenderer>().enabled, "symbols without a sprite keep the lines");
            yield return Screenshots.Capture(_camera, "theme_swapped", 720, 1280);

            // Armored enemies use the enemy body until the theme gives them their own.
            var armoredDefault = _game.SpawnAt(new[] { SymbolId.V, SymbolId.Horizontal, SymbolId.V }, new Vector3(-2f, -3f), 0f, Stages.EnemyKind.Armored);
            Assert.AreSame(enemySprite, armoredDefault.Body.sprite);
            var armoredSprite = MakeSprite(new Color(0.3f, 0.3f, 0.35f));
            theme.Set(ThemeSlot.ArmoredEnemy, armoredSprite);
            var armoredThemed = _game.SpawnAt(new[] { SymbolId.V, SymbolId.Horizontal, SymbolId.V }, new Vector3(2f, -3f), 0f, Stages.EnemyKind.Armored);
            Assert.AreSame(armoredSprite, armoredThemed.Body.sprite);

            UseStage(BossStage(SymbolId.V, SymbolId.V), SymbolId.Horizontal, SymbolId.V);
            yield return null;
            Assert.AreSame(bossSprite, _game.CurrentBoss.Body.sprite);

            _game.ThemeApplier.SetTheme(original);
            Assert.AreSame(builtInHero, heroBody.sprite, "an empty slot brings the built-in look back");
            Assert.IsFalse(background.enabled);
            var plain = SpawnAround(SymbolId.Horizontal, 90f, 5f);
            Assert.AreEqual("body_normal", plain.Body.sprite.name);
        }

        [UnityTest]
        public IEnumerator ThemeFillsTheLogoSlotAndUiSprites()
        {
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            var title = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
            Assert.AreEqual(MusicCue.Title, title.Sound.CurrentMusic);
            var logo = GameObject.Find("Main Menu/Logo").GetComponent<Image>();
            var play = GameObject.Find("Main Menu/Play Button").GetComponent<Image>();
            var defaultButton = play.sprite;
            var builtInLogo = logo.sprite;
            Assert.IsTrue(logo.enabled, "the built-in logo shows without a theme");
            Assert.AreEqual("logo", builtInLogo.name);

            var logoSprite = MakeSprite(new Color(0.9f, 0.6f, 0.1f));
            var buttonSprite = MakeSprite(new Color(0.3f, 0.5f, 0.9f), 16);
            var theme = ScriptableObject.CreateInstance<Theme>();
            theme.Set(ThemeSlot.Logo, logoSprite);
            theme.Set(ThemeSlot.Button, buttonSprite);
            _created.Add(theme);

            var applier = UnityEngine.Object.FindAnyObjectByType<ThemeApplier>();
            var original = applier.Theme;
            applier.SetTheme(theme);
            Assert.IsTrue(logo.enabled);
            Assert.AreSame(logoSprite, logo.sprite);
            Assert.AreSame(buttonSprite, play.sprite);
            yield return Screenshots.Capture(_camera, "title_themed", 720, 1280);

            var sounds = ScriptableObject.CreateInstance<SoundSet>();
            var click = AudioClip.Create("click", 441, 1, 44100, false);
            sounds.Set(SoundCue.Button, click);
            _created.Add(sounds);
            _created.Add(click);
            title.Sound.Sounds = sounds;
            var played = new List<SoundCue>();
            title.Sound.SoundPlayed += (cue, clip) => played.Add(cue);
            yield return Click("Main Menu/Settings Button");
            CollectionAssert.AreEqual(new[] { SoundCue.Button }, played);

            applier.SetTheme(original);
            Assert.IsTrue(logo.enabled);
            Assert.AreSame(builtInLogo, logo.sprite);
            Assert.AreSame(defaultButton, play.sprite);
        }
    }
}
