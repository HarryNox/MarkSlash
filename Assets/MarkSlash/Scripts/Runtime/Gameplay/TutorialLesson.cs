using System.Collections;
using System.Collections.Generic;
using MarkSlash.Audio;
using MarkSlash.Flow;
using MarkSlash.Progress;
using MarkSlash.Stages;
using MarkSlash.UI;
using MarkSlash.Visuals;
using UnityEngine;

namespace MarkSlash.Gameplay
{
    public enum LessonStep
    {
        None,
        Draw,
        Multi,
        Damage,
        Armor,
        Done,
    }

    // The tutorial: four short steps played for real in the game scene. Each brings its own slow
    // enemies and moves on once the player has done what it asks.
    //   1. Draw an enemy's symbol to defeat it.
    //   2. One stroke defeats every enemy with that symbol.
    //   3. An enemy that reaches the hero takes one HP.
    //   4. An armored enemy needs three strokes, and shows its next symbol after each.
    public class TutorialLesson : MonoBehaviour
    {
        public const int StepCount = 4;

        [SerializeField] GameController game;
        [SerializeField] LessonView view;
        [Tooltip("Shows the symbol to draw next.")]
        [SerializeField] SymbolGraphic guide;
        [SerializeField] Callout callout;

        [Header("Enemies")]
        [Tooltip("How far from the hero the tutorial's enemies come in.")]
        [SerializeField] float spawnDistance = 6f;
        [SerializeField] float speed = 0.9f;
        [Tooltip("Where they stop and wait to be drawn (all but the one that is meant to hit).")]
        [SerializeField] float holdDistance = 2.4f;
        [SerializeField] float hitterSpeed = 1.6f;
        [Tooltip("Seconds between a step done and the next one.")]
        [SerializeField] float pauseBetween = 1.1f;

        readonly List<Enemy> _enemies = new List<Enemy>();
        readonly List<Enemy> _held = new List<Enemy>();
        int? _thenStage;
        bool _damaged;
        bool _leaving;
        SymbolId? _guideShown;

        public LessonStep Step { get; private set; }
        public bool Active => Step != LessonStep.None;
        public int? ThenStage => _thenStage;
        public IReadOnlyList<Enemy> Enemies => _enemies;
        // The most enemies one stroke has defeated during the tutorial.
        public int MostAtOnce { get; private set; }
        public SymbolId? GuideSymbol => guide != null && guide.gameObject.activeSelf ? _guideShown : null;

        void OnEnable()
        {
            if (game != null)
            {
                game.Damaged += OnDamaged;
                game.StrokeStruck += OnStruck;
            }
            if (view != null)
            {
                view.SkipClicked += Leave;
                view.DoneClicked += Leave;
            }
        }

        void OnDisable()
        {
            if (game != null)
            {
                game.Damaged -= OnDamaged;
                game.StrokeStruck -= OnStruck;
            }
            if (view != null)
            {
                view.SkipClicked -= Leave;
                view.DoneClicked -= Leave;
            }
        }

        public void Begin(int? thenStage)
        {
            _thenStage = thenStage;
            _leaving = false;
            StopAllCoroutines();
            game.BeginLesson();
            ResetView();
            MostAtOnce = 0;
            StartCoroutine(Run());
        }

        public void Restart() => Begin(_thenStage);

        // Leaves the tutorial before its end.
        public void Stop()
        {
            StopAllCoroutines();
            ResetView();
            Step = LessonStep.None;
        }

        // Skip, quit from the pause panel, or the button at the end: on to the game (when it was
        // asked from Play) or back to the settings.
        public void Leave()
        {
            if (_leaving)
                return;
            _leaving = SceneFlow.LoadNext(_thenStage);
        }

        void ResetView()
        {
            _enemies.Clear();
            _held.Clear();
            _damaged = false;
            ShowGuide(null);
            if (view != null)
                view.Hide();
        }

        IEnumerator Run()
        {
            yield return DrawStep();
            yield return MultiStep();
            yield return DamageStep();
            yield return ArmorStep();
            Finish();
        }

        IEnumerator DrawStep()
        {
            Show(LessonStep.Draw, 1, Texts.LessonDrawTitle, Texts.LessonDrawBody);
            Bring(SymbolId.Horizontal, 90f, true);
            yield return UntilAllDown();
            yield return Praise();
        }

        IEnumerator MultiStep()
        {
            Show(LessonStep.Multi, 2, Texts.LessonMultiTitle, Texts.LessonMultiBody);
            foreach (float angle in new[] { 60f, 240f, 300f })
                Bring(SymbolId.Vertical, angle, true);
            Bring(SymbolId.Horizontal, 120f, true);
            yield return UntilAllDown();
            yield return Praise();
        }

        // This one is meant to reach the hero. If it is drawn away first, another comes.
        IEnumerator DamageStep()
        {
            Show(LessonStep.Damage, 3, Texts.LessonDamageTitle, Texts.LessonDamageBody);
            ShowGuide(null);
            _damaged = false;
            while (!_damaged)
            {
                _enemies.RemoveAll(Gone);
                if (_enemies.Count == 0)
                    Bring(SymbolId.V, 135f, false);
                yield return null;
            }
            yield return new WaitForSeconds(pauseBetween * 1.5f);
        }

        IEnumerator ArmorStep()
        {
            Show(LessonStep.Armor, 4, Texts.LessonArmorTitle, Texts.LessonArmorBody);
            var enemy = game.SpawnAt(new[] { SymbolId.Horizontal, SymbolId.Vertical, SymbolId.Caret },
                Around(270f, spawnDistance), speed * 0.7f, EnemyKind.Armored);
            _enemies.Add(enemy);
            _held.Add(enemy);
            yield return UntilAllDown();
            yield return Praise();
        }

        void Finish()
        {
            Step = LessonStep.Done;
            ShowGuide(null);
            var progress = PlayerProgress.Current;
            bool changed = progress.MarkIntroSeen(PlayerProgress.TutorialIntro);
            // The symbols drawn here need no separate demonstration when their stage comes.
            foreach (var symbol in new[] { SymbolId.Horizontal, SymbolId.Vertical })
                changed |= progress.MarkTutorialSeen(symbol);
            if (changed)
                progress.Save();
            game.EndLesson();
            view.ShowDone(_thenStage.HasValue);
        }

        void Show(LessonStep step, int number, string title, string body)
        {
            Step = step;
            view.ShowStep(number, StepCount, title, body);
        }

        IEnumerator UntilAllDown()
        {
            while (true)
            {
                _enemies.RemoveAll(Gone);
                if (_enemies.Count == 0)
                    break;
                ShowGuide(_enemies[0].Symbol);
                yield return null;
            }
            ShowGuide(null);
        }

        IEnumerator Praise()
        {
            if (callout != null)
                callout.Show(Texts.Nice, NeonPalette.Gold);
            if (game.Sound != null)
                game.Sound.Play(SoundCue.Star, 2);
            yield return new WaitForSeconds(pauseBetween);
        }

        // Destroyed, or defeated this frame and destroyed at its end.
        static bool Gone(Enemy e) => e == null || e.Remaining.Count == 0;

        Enemy Bring(SymbolId symbol, float angle, bool hold)
        {
            var enemy = game.SpawnAt(symbol, Around(angle, spawnDistance), hold ? speed : hitterSpeed);
            _enemies.Add(enemy);
            if (hold)
                _held.Add(enemy);
            return enemy;
        }

        Vector3 Around(float angle, float distance)
        {
            float rad = angle * Mathf.Deg2Rad;
            return game.Hero.transform.position + new Vector3(Mathf.Sin(rad), Mathf.Cos(rad), 0f) * distance;
        }

        void Update()
        {
            if (!Active)
                return;
            _held.RemoveAll(Gone);
            foreach (var e in _held)
            {
                if (e.Distance <= holdDistance && e.Speed > 0f)
                    e.Halt();
            }
        }

        void ShowGuide(SymbolId? symbol)
        {
            if (guide == null)
                return;
            if (symbol.HasValue && symbol != _guideShown)
                guide.Show(symbol.Value, game.Theme != null ? game.Theme.SymbolArt : null);
            _guideShown = symbol;
            guide.gameObject.SetActive(symbol.HasValue);
            if (view != null)
                view.SetGuideCaption(symbol.HasValue);
        }

        void OnDamaged(Vector3 at)
        {
            if (Step == LessonStep.Damage)
                _damaged = true;
        }

        void OnStruck(StrokeReport report)
        {
            if (!Active)
                return;
            int down = 0;
            foreach (var hit in report.Hits)
            {
                if (hit.kind == HitKind.Defeat || hit.kind == HitKind.ArmoredDefeat)
                    down++;
            }
            MostAtOnce = Mathf.Max(MostAtOnce, down);
        }
    }
}
