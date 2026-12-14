using System.Collections.Generic;
using MarkSlash.Audio;
using MarkSlash.Effects;
using MarkSlash.Flow;
using MarkSlash.Input;
using MarkSlash.Progress;
using MarkSlash.Recognition;
using MarkSlash.Scoring;
using MarkSlash.Stages;
using MarkSlash.Theming;
using MarkSlash.UI;
using MarkSlash.Visuals;
using UnityEngine;

namespace MarkSlash.Gameplay
{
    public enum GameState
    {
        Tutorial,
        Playing,
        Paused,
        GameOver,
        Cleared,
    }

    public class GameController : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] StageDatabase stageDatabase;
        [Tooltip("Stage played when the scene is opened directly rather than from the title screen.")]
        [SerializeField] int startStage = 1;

        [Header("Scene")]
        [SerializeField] Camera gameCamera;
        [SerializeField] Hero hero;
        [SerializeField] Enemy enemyPrefab;
        [Tooltip("Used for armored enemies. Falls back to the enemy prefab when empty.")]
        [SerializeField] Enemy armoredPrefab;
        [SerializeField] Boss bossPrefab;
        [SerializeField] Transform enemyRoot;
        [SerializeField] StrokeInput strokeInput;
        [SerializeField] MissMarker missMarker;
        [SerializeField] SymbolGraphic tutorialGuide;
        [SerializeField] GameHud hud;
        [SerializeField] ThemeApplier themeApplier;
        [SerializeField] SoundPlayer sound;
        [SerializeField] EffectPlayer effects;
        [Tooltip("The tutorial played from the title screen's Play question or from the settings.")]
        [SerializeField] TutorialLesson lesson;

        [Header("Rules")]
        [SerializeField] int maxHp = 3;
        [SerializeField] float invulnerableDuration = 1.5f;
        [SerializeField, Range(0.05f, 1f)] float drawingSlowFactor = 0.35f;
        [SerializeField] float spawnMargin = 1f;
        [Tooltip("Strokes shorter than this fraction of the view height are treated as taps.")]
        [SerializeField] float minStrokeLength = 0.05f;
        [SerializeField] ScoreRules scoreRules = new ScoreRules();
        [Tooltip("Seconds between the boss appearing and its music starting (the alarm plays first).")]
        [SerializeField] float bossMusicDelay = 2.3f;

        public GameState State { get; private set; }
        public int StageNumber { get; private set; }
        public int Hp { get; private set; }
        public int MaxHp => maxHp;
        public IReadOnlyList<Enemy> Enemies => _enemies;
        public bool IsInvulnerable => Time.time < _invulnerableUntil;
        public float EnemyTimeScale => strokeInput != null && strokeInput.IsDrawing ? drawingSlowFactor : 1f;
        public SymbolId? TutorialSymbol => State == GameState.Tutorial && _tutorialQueue.Count > 0 ? _tutorialQueue.Peek() : (SymbolId?)null;
        // The armored enemy shown when armored enemies first appear, while that explanation is up.
        public Enemy TutorialEnemy => State == GameState.Tutorial ? _tutorialEnemy : null;
        public bool ArmorTutorialPending => _armorTutorialPending;
        public RecognitionResult LastRecognition { get; private set; }
        public int MissCount { get; private set; }
        public StageContent Stage => _stage;
        public Boss CurrentBoss => _boss;
        public bool BossDefeated => _bossDefeated;
        public float StageTime => _stageTime;
        public ScoreKeeper Score => _score;
        public ClearRecord LastClear { get; private set; }
        public Theme Theme => themeApplier != null ? themeApplier.Theme : null;
        public ThemeApplier ThemeApplier => themeApplier;
        public SoundPlayer Sound => sound;
        public EffectPlayer Effects => effects;
        public Hero Hero => hero;
        public StageDatabase Database => stageDatabase;
        public StrokeInput StrokeInput => strokeInput;
        public TutorialLesson Lesson => lesson;
        // Playing the tutorial: no stage, and hits never bring HP below 1.
        public bool InLesson { get; private set; }
        SymbolArt Art => Theme != null ? Theme.SymbolArt : null;
        PlayerProgress Progress => PlayerProgress.Current;

        public Arena Arena
        {
            get
            {
                var arena = Arena.Reference;
                arena.halfHeight = gameCamera.orthographicSize;
                arena.halfWidth = arena.halfHeight * gameCamera.aspect;
                arena.spawnMargin = spawnMargin;
                arena.heroRadius = hero.Radius;
                arena.enemyRadius = enemyPrefab.Radius;
                if (armoredPrefab != null)
                    arena.armoredRadius = armoredPrefab.Radius;
                if (bossPrefab != null)
                    arena.bossRadius = bossPrefab.Radius;
                arena.invulnerableDuration = invulnerableDuration;
                arena.maxHp = maxHp;
                return arena;
            }
        }

        // An armored enemy lost a plate and still stands.
        public event System.Action<Enemy> ArmorBroken;
        // An enemy fell to a stroke (not to touching the hero).
        public event System.Action<Enemy> EnemyDefeated;
        // A stroke was recognized and struck (also when it hit nothing). Comes after the two above.
        public event System.Action<StrokeReport> StrokeStruck;
        // A stroke ended: whether it was recognized, and its points on the screen. Not for taps.
        public event System.Action<bool, IReadOnlyList<Vector2>> StrokeJudged;
        // A stroke matched nothing; the cross is shown here.
        public event System.Action<Vector3> Missed;
        // The hero lost one HP.
        public event System.Action<Vector3> Damaged;
        public event System.Action<Boss> BossAppeared;
        // The stage's play begins (after any tutorial).
        public event System.Action StageStarted;
        public event System.Action StageCleared;
        public event System.Action StageFailed;

        readonly List<Enemy> _enemies = new List<Enemy>();
        readonly Queue<SymbolId> _tutorialQueue = new Queue<SymbolId>();
        bool _armorTutorialPending;
        Enemy _tutorialEnemy;
        UnistrokeRecognizer _recognizer;
        RecognitionLog _recognitionLog;
        ScoreKeeper _score;
        StageContent _stage;
        Boss _boss;
        bool _bossDefeated;
        SummonSchedule _summons;
        readonly List<SpawnEntry> _dueSummons = new List<SpawnEntry>();
        int _spawnIndex;
        float _stageTime;
        float _invulnerableUntil;
        float _bossMusicAt = -1f;
        GameState _stateBeforePause;

        void Awake()
        {
            _recognizer = UnistrokeRecognizer.CreateDefault();
            _score = new ScoreKeeper(scoreRules);
        }

        void OnEnable()
        {
            strokeInput.StrokeBegan += OnStrokeBegan;
            strokeInput.StrokeEnded += OnStrokeEnded;
            if (hud != null)
            {
                hud.QuitTutorialClicked += QuitLesson;
                hud.PauseClicked += Pause;
                hud.ResumeClicked += Resume;
                hud.RetryClicked += Retry;
                hud.NextClicked += NextStage;
                hud.StagesClicked += GoToStageSelect;
            }
        }

        void OnDisable()
        {
            strokeInput.StrokeBegan -= OnStrokeBegan;
            strokeInput.StrokeEnded -= OnStrokeEnded;
            if (hud != null)
            {
                hud.QuitTutorialClicked -= QuitLesson;
                hud.PauseClicked -= Pause;
                hud.ResumeClicked -= Resume;
                hud.RetryClicked -= Retry;
                hud.NextClicked -= NextStage;
                hud.StagesClicked -= GoToStageSelect;
            }
            Time.timeScale = 1f;
        }

        void Start()
        {
            var tutorial = SceneFlow.TakePendingTutorial();
            if (tutorial.HasValue && lesson != null)
            {
                lesson.Begin(tutorial.Value.thenStage);
                return;
            }
            var requested = SceneFlow.TakePendingStage();
            int stage = requested ?? startStage;
            if (requested.HasValue && !Progress.IsUnlocked(stage))
                stage = Progress.UnlockedThrough;
            LoadStage(stage);
        }

        public void SetStageDatabase(StageDatabase database)
        {
            stageDatabase = database;
        }

        public void LoadStage(int stageNumber)
        {
            if (InLesson && lesson != null)
                lesson.Stop();
            InLesson = false;
            ResetPlay(stageNumber);
            hud.SetStage(stageNumber);
            hud.SetLessonMode(false);

            _tutorialQueue.Clear();
            RemoveTutorialEnemy();
            _armorTutorialPending = false;
            if (stageDatabase != null)
            {
                foreach (var symbol in stageDatabase.NewSymbolsIn(stageNumber))
                {
                    if (!Progress.HasSeenTutorial(symbol))
                        _tutorialQueue.Enqueue(symbol);
                }
                _armorTutorialPending = stageDatabase.IntroducesArmored(stageNumber) && !Progress.HasSeenIntro(PlayerProgress.ArmoredIntro);
            }
            if (sound != null)
                sound.PlayMusic(MusicCue.Stage);
            AdvanceTutorial();
            if (Progress.NoteReached(stageNumber))
                Progress.Save();
        }

        // An empty field for the tutorial to bring its own enemies into. It never clears by itself.
        public void BeginLesson()
        {
            InLesson = true;
            ResetPlay(0);
            _stage = null;
            _stageTime = 0f;
            hud.SetStageText(Texts.Tutorial);
            hud.SetLessonMode(true);
            _tutorialQueue.Clear();
            RemoveTutorialEnemy();
            _armorTutorialPending = false;
            tutorialGuide.gameObject.SetActive(false);
            hud.ShowTutorial(false, false);
            State = GameState.Playing;
            if (sound != null)
                sound.PlayMusic(MusicCue.Stage);
        }

        // The tutorial's last step is done: play stops and its own panel takes over.
        public void EndLesson()
        {
            if (!InLesson)
                return;
            State = GameState.Cleared;
            strokeInput.AcceptInput = false;
            hero.SetBlinking(false, 0f);
            hud.SetPauseButtonVisible(false);
            hud.SetCombo(0);
            ClearEnemies();
            PlaySound(SoundCue.StageClear);
            SpawnEffect(EffectCue.StageClear, hero.transform.position);
        }

        void QuitLesson()
        {
            if (InLesson && lesson != null)
                lesson.Leave();
        }

        void ResetPlay(int stageNumber)
        {
            Time.timeScale = 1f;
            ClearEnemies();
            RemoveBoss();
            _bossDefeated = false;
            _summons = null;
            StageNumber = stageNumber;
            var data = stageDatabase != null ? stageDatabase.Get(stageNumber) : null;
            _stage = data != null ? data.ToContent().FitTo(Arena.Reference, Arena) : null;
            _spawnIndex = 0;
            _stageTime = _stage != null ? _stage.StartTime(Arena) : 0f;
            _invulnerableUntil = 0f;
            Hp = maxHp;
            MissCount = 0;
            LastClear = default;
            _score.Reset();
            hero.SetBlinking(false, 0f);
            hero.SetHp(Hp);
            _bossMusicAt = -1f;
            if (effects != null)
                effects.Clear();

            hud.SetHp(Hp, maxHp);
            hud.HideBoss();
            hud.ShowGameOver(false);
            hud.HideClear();
            hud.ShowPause(false);
            hud.SetScore(0);
            hud.SetCombo(0);
            hud.SetPauseButtonVisible(true);
            strokeInput.AcceptInput = true;
        }

        public void Retry()
        {
            if (InLesson && lesson != null)
                lesson.Restart();
            else
                LoadStage(StageNumber);
        }

        public void NextStage()
        {
            if (stageDatabase != null && stageDatabase.Has(StageNumber + 1))
                LoadStage(StageNumber + 1);
        }

        public void Pause()
        {
            if (State != GameState.Playing && State != GameState.Tutorial)
                return;
            _stateBeforePause = State;
            State = GameState.Paused;
            Time.timeScale = 0f;
            strokeInput.AcceptInput = false;
            hud.ShowPause(true);
            if (sound != null)
                sound.PauseMusic(true);
        }

        public void Resume()
        {
            if (State != GameState.Paused)
                return;
            State = _stateBeforePause;
            Time.timeScale = 1f;
            strokeInput.AcceptInput = true;
            hud.ShowPause(false);
            if (sound != null)
                sound.PauseMusic(false);
        }

        public void GoToStageSelect()
        {
            if (InLesson)
                QuitLesson();
            else
                SceneFlow.LoadTitle(TitlePage.StageSelect);
        }

        // Going to the background or losing focus pauses, which also drops a half-drawn stroke.
        void OnApplicationPause(bool paused)
        {
            if (paused)
                Pause();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused)
                Pause();
        }

        // Back pauses during play, resumes when paused, and leaves the result screens.
        public void Back()
        {
            if (SceneFlow.IsLoading)
                return;
            switch (State)
            {
                case GameState.Playing:
                case GameState.Tutorial:
                    Pause();
                    break;
                case GameState.Paused:
                    Resume();
                    break;
                case GameState.Cleared:
                case GameState.GameOver:
                    GoToStageSelect();
                    break;
            }
        }

        void Update()
        {
            if (BackInput.WasPressed())
                Back();

            if (State == GameState.Tutorial && _tutorialEnemy != null)
                _tutorialEnemy.Step(hero.transform.position, Time.deltaTime);

            if (sound != null)
                sound.SetLoop(SoundCue.StrokeLoop, strokeInput.IsDrawing && (State == GameState.Playing || State == GameState.Tutorial));

            if (State != GameState.Playing)
                return;

            float dt = Time.deltaTime * EnemyTimeScale;
            _stageTime += dt;
            if (_bossMusicAt >= 0f && _stageTime >= _bossMusicAt)
            {
                _bossMusicAt = -1f;
                if (sound != null)
                    sound.PlayMusic(MusicCue.Boss);
            }
            SpawnDue(dt);
            UpdateBoss(dt);
            MoveEnemies(dt);
            ResolveHits();
            hero.SetBlinking(IsInvulnerable, Time.time);

            hud.SetCombo(_score.ComboAt(Time.time));

            if (State == GameState.Playing && IsStageFinished())
                Clear();
        }

        // Measured from the start of the frame, so an enemy due during the frame starts at the
        // spawn distance as before and only ones due before the stage clock began start part way in.
        void SpawnDue(float dt)
        {
            if (_stage == null)
                return;
            var spawns = _stage.Spawns;
            while (_spawnIndex < spawns.Count && spawns[_spawnIndex].time <= _stageTime)
            {
                Spawn(spawns[_spawnIndex], _stageTime - dt - spawns[_spawnIndex].time);
                _spawnIndex++;
            }
        }

        public Enemy Spawn(SpawnEntry entry) => Spawn(entry, 0f);

        // An enemy that was due some time ago starts as far in as it would have walked by now.
        public Enemy Spawn(SpawnEntry entry, float late)
        {
            if (entry.SymbolCount == 0)
                return null;
            Arena.Direction(entry.angle, out float x, out float y);
            var approach = Approach.Start(entry, Arena.SpawnDistance);
            approach.Advance(Mathf.Max(0f, late));
            var position = hero.transform.position + new Vector3(x, y, 0f) * approach.Distance;
            var enemy = SpawnAt(entry.symbols, position, entry.speed, entry.kind, entry.motion);
            return enemy;
        }

        public Enemy SpawnAt(SymbolId symbol, Vector3 position, float speed) => SpawnAt(new[] { symbol }, position, speed);

        public Enemy SpawnAt(IReadOnlyList<SymbolId> symbols, Vector3 position, float speed,
            EnemyKind kind = EnemyKind.Normal, EnemyMotion motion = EnemyMotion.Steady)
        {
            var enemy = CreateEnemy(symbols, position, speed, kind, motion);
            _enemies.Add(enemy);
            return enemy;
        }

        Enemy CreateEnemy(IReadOnlyList<SymbolId> symbols, Vector3 position, float speed, EnemyKind kind, EnemyMotion motion)
        {
            bool armored = kind == EnemyKind.Armored;
            var prefab = armored && armoredPrefab != null ? armoredPrefab : enemyPrefab;
            var enemy = Instantiate(prefab, position, Quaternion.identity, enemyRoot);
            var sprite = Theme != null ? Theme.Get(armored ? ThemeSlot.ArmoredEnemy : ThemeSlot.Enemy) : null;
            if (armored && sprite == null && Theme != null)
                sprite = Theme.Get(ThemeSlot.Enemy);
            var center = hero.transform.position;
            enemy.Init(symbols, kind, motion, speed, center, Art, sprite);
            if (armored)
            {
                var arena = Arena;
                var offset = position - center;
                float angle = Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg;
                enemy.SetRecoil(arena.armorKnockback, arena.armorStagger, arena.RecoilLimit(angle));
            }
            return enemy;
        }

        void UpdateBoss(float dt)
        {
            if (_stage == null || !_stage.HasBoss || _bossDefeated)
                return;
            var data = _stage.Boss;
            var arena = Arena;
            var center = hero.transform.position;

            if (_boss == null)
            {
                if (_stageTime < data.appearTime)
                    return;
                _boss = Instantiate(bossPrefab, enemyRoot);
                _boss.Init(data, Art, center, arena.BossSpawnDistance, Theme != null ? Theme.Get(ThemeSlot.Boss) : null);
                _summons = new SummonSchedule(data, data.appearTime);
                hud.SetBoss(_boss.Hp, _boss.MaxHp);
                // The alarm plays over silence, the boss music starts with its impact.
                if (sound != null)
                    sound.StopMusic();
                PlaySound(SoundCue.BossAppear);
                _bossMusicAt = _stageTime + bossMusicDelay;
                BossAppeared?.Invoke(_boss);
            }

            _dueSummons.Clear();
            _summons.TakeDue(_stageTime, _dueSummons);
            foreach (var summon in _dueSummons)
                Spawn(summon);

            _boss.Step(center, dt, arena);
        }

        void MoveEnemies(float dt)
        {
            var target = hero.transform.position;
            foreach (var e in _enemies)
                e.Step(target, dt);
        }

        void ResolveHits()
        {
            var center = hero.transform.position;
            bool touched = false;
            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                var e = _enemies[i];
                if (Vector3.Distance(e.transform.position, center) > hero.Radius + e.Radius)
                    continue;
                RemoveEnemyAt(i);
                touched = true;
            }

            if (_boss != null && _boss.Distance <= hero.Radius + _boss.Radius)
            {
                _boss.Retreat(center, Arena);
                touched = true;
            }

            if (touched && !IsInvulnerable && Hp > (InLesson ? 1 : 0))
            {
                Hp--;
                _invulnerableUntil = Time.time + invulnerableDuration;
                hud.SetHp(Hp, maxHp);
                hero.SetHp(Hp);
                _score.BreakCombo();
                hud.SetCombo(0);
                PlaySound(SoundCue.Damage);
                SpawnEffect(EffectCue.Damage, center);
                Damaged?.Invoke(center);
            }

            if (Hp <= 0)
                GameOver();
        }

        bool IsStageFinished()
        {
            if (_stage == null)
                return false;
            if (_stage.HasBoss)
                return _bossDefeated;
            return _spawnIndex >= _stage.Spawns.Count && _enemies.Count == 0;
        }

        void GameOver()
        {
            State = GameState.GameOver;
            strokeInput.AcceptInput = false;
            hero.SetBlinking(false, 0f);
            hud.SetPauseButtonVisible(false);
            hud.SetCombo(0);
            hud.ShowGameOver(true);
            if (sound != null)
                sound.StopMusic();
            _bossMusicAt = -1f;
            PlaySound(SoundCue.GameOver);
            StageFailed?.Invoke();
        }

        void Clear()
        {
            State = GameState.Cleared;
            strokeInput.AcceptInput = false;
            hero.SetBlinking(false, 0f);
            hud.SetPauseButtonVisible(false);
            hud.SetCombo(0);

            int stars = StarRating.ForClear(Hp, maxHp);
            _score.AddClearBonus(Hp);
            LastClear = Progress.RecordClear(StageNumber, stars, _score.Score);

            bool hasNext = stageDatabase != null && stageDatabase.Has(StageNumber + 1);
            hud.SetScore(_score.Score);
            // After a boss, the panel waits a moment so its fall can be seen.
            hud.ShowClear(LastClear, _score.MaxCombo, hasNext, Theme, _stage != null && _stage.HasBoss ? 1.1f : 0f);
            if (sound != null)
                sound.StopMusic();
            _bossMusicAt = -1f;
            PlaySound(SoundCue.StageClear);
            SpawnEffect(EffectCue.StageClear, hero.transform.position);
            StageCleared?.Invoke();

            Progress.Save();
            if (hasNext)
                stageDatabase.Prepare(StageNumber + 1);
        }

        void AdvanceTutorial()
        {
            if (_tutorialQueue.Count > 0)
            {
                State = GameState.Tutorial;
                tutorialGuide.gameObject.SetActive(true);
                tutorialGuide.Show(_tutorialQueue.Peek(), Art);
                hud.ShowTutorial(true, StageNumber == 1);
                return;
            }

            if (_armorTutorialPending)
            {
                State = GameState.Tutorial;
                tutorialGuide.gameObject.SetActive(false);
                if (_tutorialEnemy == null)
                    _tutorialEnemy = CreateEnemy(ArmorTutorialPlates(), tutorialGuide.transform.position, 0f, EnemyKind.Armored, EnemyMotion.Steady);
                hud.ShowTutorial(true, false, true);
                return;
            }

            RemoveTutorialEnemy();
            tutorialGuide.gameObject.SetActive(false);
            hud.ShowTutorial(false, false);
            State = GameState.Playing;
            PlaySound(SoundCue.StageStart);
            StageStarted?.Invoke();
        }

        // The plates of the first armored enemy in the stage, so the explanation shows what is coming.
        IReadOnlyList<SymbolId> ArmorTutorialPlates()
        {
            if (_stage != null)
            {
                foreach (var s in _stage.Spawns)
                {
                    if (s.IsArmored && s.SymbolCount > 0)
                        return s.symbols;
                }
            }
            return new[] { SymbolId.Horizontal, SymbolId.Vertical, SymbolId.V };
        }

        // During the explanation the shown armored enemy takes strokes like in play; once it
        // falls the explanation is done.
        void StrikeTutorialEnemy(SymbolId symbol, IReadOnlyList<Vector2> points)
        {
            if (_tutorialEnemy == null || !_tutorialEnemy.Strike(symbol, out bool defeated))
            {
                ShowMiss(points);
                return;
            }
            var report = new StrokeReport { Symbol = symbol };
            var at = _tutorialEnemy.transform.position;
            if (!defeated)
            {
                SpawnEffect(EffectCue.ArmorBreak, at);
                PlaySound(SoundCue.ArmorBreak, _tutorialEnemy.ArmorMax - _tutorialEnemy.ArmorLeft - 1);
                ArmorBroken?.Invoke(_tutorialEnemy);
                report.Hits.Add(Hit(HitKind.PlateBroken, _tutorialEnemy, 0));
                StrokeStruck?.Invoke(report);
                return;
            }

            SpawnEffect(EffectCue.EnemyDefeat, at);
            PlaySound(SoundCue.EnemyDefeat);
            PlaySound(SoundCue.ArmorBreak, _tutorialEnemy.ArmorMax - 1);
            report.Hits.Add(Hit(HitKind.ArmoredDefeat, _tutorialEnemy, 0));
            StrokeStruck?.Invoke(report);
            RemoveTutorialEnemy();
            _armorTutorialPending = false;
            if (Progress.MarkIntroSeen(PlayerProgress.ArmoredIntro))
                Progress.Save();
            AdvanceTutorial();
        }

        void RemoveTutorialEnemy()
        {
            if (_tutorialEnemy != null)
                Destroy(_tutorialEnemy.gameObject);
            _tutorialEnemy = null;
        }

        void OnStrokeBegan()
        {
            if (State == GameState.Playing || State == GameState.Tutorial)
                PlaySound(SoundCue.StrokeStart);
        }

        void OnStrokeEnded(IReadOnlyList<Vector2> points)
        {
            // The hiss ends with the stroke, before its result sounds.
            if (sound != null)
                sound.SetLoop(SoundCue.StrokeLoop, false);
            if (State != GameState.Playing && State != GameState.Tutorial)
                return;
            if (IsTap(points))
                return;

            var result = _recognizer.Recognize(points);
            LastRecognition = result;
            LogRecognition(result, points);
            PlaySound(result.Success ? SoundCue.RecognizeSuccess : SoundCue.RecognizeFail);
            StrokeJudged?.Invoke(result.Success, points);

            if (State == GameState.Tutorial && _tutorialQueue.Count == 0)
            {
                if (result.Success)
                    StrikeTutorialEnemy(result.Symbol, points);
                else
                    ShowMiss(points);
                return;
            }

            if (State == GameState.Tutorial)
            {
                var expected = _tutorialQueue.Peek();
                if (result.Success && result.Symbol == expected)
                {
                    if (Progress.MarkTutorialSeen(_tutorialQueue.Dequeue()))
                        Progress.Save();
                    AdvanceTutorial();
                }
                else
                {
                    ShowMiss(points);
                }
                return;
            }

            if (!result.Success)
            {
                ShowMiss(points);
                return;
            }

            Strike(result.Symbol);
        }

        // One stroke clears the next symbol of every enemy whose next symbol it is, and of the boss.
        void Strike(SymbolId symbol)
        {
            var hits = new StrokeHits();
            var broken = new List<Enemy>();
            var fallen = new List<Enemy>();
            // For the report, in the order the score counts hits: enemies, armored, plates, boss.
            var defeats = new List<HitInfo>();
            var armoredDefeats = new List<HitInfo>();
            var plates = new List<HitInfo>();
            var cleared = new List<HitInfo>();
            int topPlateStep = -1;
            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                var enemy = _enemies[i];
                if (!enemy.Strike(symbol, out bool defeated))
                    continue;
                if (defeated)
                {
                    if (enemy.IsArmored)
                    {
                        hits.armoredDefeated++;
                        armoredDefeats.Add(Hit(HitKind.ArmoredDefeat, enemy, 0));
                    }
                    else
                    {
                        hits.enemiesDefeated++;
                        defeats.Add(Hit(HitKind.Defeat, enemy, 0));
                    }
                    SpawnEffect(EffectCue.EnemyDefeat, enemy.transform.position);
                    _enemies.RemoveAt(i);
                    fallen.Add(enemy);
                }
                else if (enemy.IsArmored)
                {
                    hits.armorBroken++;
                    topPlateStep = Mathf.Max(topPlateStep, enemy.ArmorMax - enemy.ArmorLeft - 1);
                    plates.Add(Hit(HitKind.PlateBroken, enemy, 0));
                    SpawnEffect(EffectCue.ArmorBreak, enemy.transform.position);
                    broken.Add(enemy);
                }
                else
                {
                    hits.symbolsCleared++;
                    cleared.Add(Hit(HitKind.SymbolCleared, enemy, scoreRules.symbolPoints));
                    SpawnEffect(EffectCue.SymbolClear, enemy.transform.position);
                }
            }
            foreach (var enemy in broken)
                ArmorBroken?.Invoke(enemy);
            foreach (var enemy in fallen)
            {
                EnemyDefeated?.Invoke(enemy);
                if (enemy != null)
                    Destroy(enemy.gameObject);
            }

            bool bossDefeated = false;
            var bossHits = new List<HitInfo>();
            if (_boss != null && _boss.Strike(symbol, hero.transform.position, Arena))
            {
                hits.bossHits = 1;
                hud.SetBoss(_boss.Hp, _boss.MaxHp);
                var bossAt = _boss.transform.position;
                SpawnEffect(_boss.Hp == 0 ? EffectCue.BossDefeat : EffectCue.BossHit, bossAt);
                bossHits.Add(new HitInfo { kind = HitKind.BossHit, position = bossAt, look = EnemyLook.Boss, color = NeonPalette.Boss });
                if (_boss.Hp == 0)
                {
                    bossDefeated = true;
                    bossHits.Add(new HitInfo { kind = HitKind.BossDefeat, position = bossAt, points = scoreRules.bossDefeatPoints, look = EnemyLook.Boss, color = NeonPalette.Boss });
                    DefeatBoss();
                }
            }

            hits.bossDefeated = bossDefeated;
            int comboBefore = _score.ComboAt(Time.time);
            var stroke = _score.AddStroke(Time.time, hits);
            hud.SetScore(_score.Score);
            hud.SetCombo(_score.ComboAt(Time.time));

            var report = new StrokeReport { Symbol = symbol, Combo = stroke.Combo, Points = stroke.Points };
            int n = 0;
            foreach (var list in new[] { defeats, armoredDefeats, plates })
            {
                foreach (var h in list)
                {
                    var hit = h;
                    int basePoints = hit.kind == HitKind.Defeat ? scoreRules.enemyPoints
                        : hit.kind == HitKind.ArmoredDefeat ? scoreRules.armoredEnemyPoints : scoreRules.armorPoints;
                    hit.points = Mathf.RoundToInt(basePoints * _score.Multiplier(comboBefore + ++n));
                    report.Hits.Add(hit);
                }
            }
            foreach (var h in bossHits)
            {
                var hit = h;
                if (hit.kind == HitKind.BossHit)
                    hit.points = Mathf.RoundToInt(scoreRules.bossSymbolPoints * _score.Multiplier(comboBefore + ++n));
                report.Hits.Add(hit);
            }
            report.Hits.AddRange(cleared);

            int defeatedCount = hits.enemiesDefeated + hits.armoredDefeated;
            if (defeatedCount >= 2)
                PlaySound(SoundCue.DefeatMulti);
            else if (defeatedCount == 1)
                PlaySound(SoundCue.EnemyDefeat);
            if (hits.armoredDefeated > 0)
                PlaySound(SoundCue.ArmorBreak, 2);
            else if (hits.armorBroken > 0)
                PlaySound(SoundCue.ArmorBreak, topPlateStep);
            if (hits.bossHits > 0 && !bossDefeated)
                PlaySound(SoundCue.BossHit);
            if (stroke.ComboRaised)
                PlaySound(SoundCue.Combo, stroke.Combo - 2);
            if (bossDefeated)
                PlaySound(SoundCue.BossDefeat);
            StrokeStruck?.Invoke(report);
        }

        static HitInfo Hit(HitKind kind, Enemy enemy, int points)
        {
            return new HitInfo
            {
                kind = kind,
                position = enemy.transform.position,
                points = points,
                look = enemy.Look,
                color = NeonPalette.For(enemy.Look),
                platesLeft = enemy.ArmorLeft,
            };
        }

        void PlaySound(SoundCue cue, int step)
        {
            if (sound != null)
                sound.Play(cue, step);
        }

        void PlaySound(SoundCue cue)
        {
            if (sound != null)
                sound.Play(cue);
        }

        void SpawnEffect(EffectCue cue, Vector3 position)
        {
            if (effects != null)
                effects.Spawn(cue, position);
        }

        void DefeatBoss()
        {
            _bossDefeated = true;
            RemoveBoss();
            ClearEnemies();
            hud.HideBoss();
        }

        // Strikes as if the symbol had been drawn and recognized. For the benchmark and the demo.
        internal void StrikeSymbol(SymbolId symbol)
        {
            if (State == GameState.Playing)
                Strike(symbol);
        }

        // Ends the current stage as cleared. For development tools and tests.
        internal void ForceClear()
        {
            if (State != GameState.Playing && State != GameState.Tutorial)
                return;
            if (_stage != null)
                _spawnIndex = _stage.Spawns.Count;
            if (_stage != null && _stage.HasBoss)
                DefeatBoss();
            ClearEnemies();
            RemoveTutorialEnemy();
            _armorTutorialPending = false;
            tutorialGuide.gameObject.SetActive(false);
            hud.ShowTutorial(false, false);
            Clear();
        }

        public RecognitionLog RecognitionLog
        {
            get
            {
                var path = RecognitionLog.PathNextTo(Progress.Path);
                if (_recognitionLog == null || _recognitionLog.Path != path)
                    _recognitionLog = new RecognitionLog(path);
                _recognitionLog.Enabled = Progress.RecognitionLogEnabled;
                return _recognitionLog;
            }
        }

        void LogRecognition(RecognitionResult result, IReadOnlyList<Vector2> points)
        {
            if (!Progress.RecognitionLogEnabled)
                return;
            bool tutorial = State == GameState.Tutorial;
            var entry = RecognitionLogEntry.Create(result, points, gameCamera.pixelRect, StageNumber, tutorial,
                tutorial && _tutorialQueue.Count > 0 ? _tutorialQueue.Peek() : (SymbolId?)null, strokeInput.StrokeDuration,
                _recognizer.MinScore, _recognizer.MinMargin, System.DateTime.UtcNow);
            RecognitionLog.Write(entry);
        }

        bool IsTap(IReadOnlyList<Vector2> points)
        {
            float length = 0f;
            for (int i = 1; i < points.Count; i++)
                length += Vector2.Distance(points[i - 1], points[i]);
            return length < minStrokeLength * gameCamera.pixelHeight;
        }

        void ShowMiss(IReadOnlyList<Vector2> points)
        {
            MissCount++;
            if (missMarker == null || points.Count == 0)
                return;
            var sum = Vector2.zero;
            foreach (var p in points)
                sum += p;
            var at = strokeInput.ToWorld(sum / points.Count);
            missMarker.ShowAt(at);
            Missed?.Invoke(at);
        }

        void RemoveEnemyAt(int index)
        {
            var e = _enemies[index];
            _enemies.RemoveAt(index);
            if (e != null)
                Destroy(e.gameObject);
        }

        void RemoveBoss()
        {
            if (_boss != null)
                Destroy(_boss.gameObject);
            _boss = null;
        }

        void ClearEnemies()
        {
            foreach (var e in _enemies)
            {
                if (e != null)
                    Destroy(e.gameObject);
            }
            _enemies.Clear();
        }
    }
}
