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
        [SerializeField] Boss bossPrefab;
        [SerializeField] Transform enemyRoot;
        [SerializeField] StrokeInput strokeInput;
        [SerializeField] MissMarker missMarker;
        [SerializeField] SymbolGraphic tutorialGuide;
        [SerializeField] GameHud hud;
        [SerializeField] ThemeApplier themeApplier;
        [SerializeField] SoundPlayer sound;
        [SerializeField] EffectPlayer effects;

        [Header("Rules")]
        [SerializeField] int maxHp = 3;
        [SerializeField] float invulnerableDuration = 1.5f;
        [SerializeField, Range(0.05f, 1f)] float drawingSlowFactor = 0.35f;
        [SerializeField] float spawnMargin = 1f;
        [Tooltip("Strokes shorter than this fraction of the view height are treated as taps.")]
        [SerializeField] float minStrokeLength = 0.05f;
        [SerializeField] ScoreRules scoreRules = new ScoreRules();

        public GameState State { get; private set; }
        public int StageNumber { get; private set; }
        public int Hp { get; private set; }
        public int MaxHp => maxHp;
        public IReadOnlyList<Enemy> Enemies => _enemies;
        public bool IsInvulnerable => Time.time < _invulnerableUntil;
        public float EnemyTimeScale => strokeInput != null && strokeInput.IsDrawing ? drawingSlowFactor : 1f;
        public SymbolId? TutorialSymbol => State == GameState.Tutorial && _tutorialQueue.Count > 0 ? _tutorialQueue.Peek() : (SymbolId?)null;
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
                if (bossPrefab != null)
                    arena.bossRadius = bossPrefab.Radius;
                arena.invulnerableDuration = invulnerableDuration;
                arena.maxHp = maxHp;
                return arena;
            }
        }

        readonly List<Enemy> _enemies = new List<Enemy>();
        readonly Queue<SymbolId> _tutorialQueue = new Queue<SymbolId>();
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
            if (effects != null)
                effects.Clear();

            hud.SetStage(stageNumber);
            hud.SetHp(Hp, maxHp);
            hud.HideBoss();
            hud.ShowGameOver(false);
            hud.HideClear();
            hud.ShowPause(false);
            hud.SetScore(0);
            hud.SetCombo(0);
            hud.SetPauseButtonVisible(true);
            strokeInput.AcceptInput = true;

            _tutorialQueue.Clear();
            if (stageDatabase != null)
            {
                foreach (var symbol in stageDatabase.NewSymbolsIn(stageNumber))
                {
                    if (!Progress.HasSeenTutorial(symbol))
                        _tutorialQueue.Enqueue(symbol);
                }
            }
            AdvanceTutorial();
            if (sound != null)
                sound.PlayMusic(MusicCue.Stage);
            if (Progress.NoteReached(stageNumber))
                Progress.Save();
        }

        public void Retry() => LoadStage(StageNumber);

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

        public void GoToStageSelect() => SceneFlow.LoadTitle(TitlePage.StageSelect);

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

            if (State != GameState.Playing)
                return;

            float dt = Time.deltaTime * EnemyTimeScale;
            _stageTime += dt;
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
            float distance = Arena.SpawnDistance - Mathf.Max(0f, late) * entry.speed;
            var position = hero.transform.position + new Vector3(x, y, 0f) * distance;
            return SpawnAt(entry.symbols, position, entry.speed);
        }

        public Enemy SpawnAt(SymbolId symbol, Vector3 position, float speed) => SpawnAt(new[] { symbol }, position, speed);

        public Enemy SpawnAt(IReadOnlyList<SymbolId> symbols, Vector3 position, float speed)
        {
            var enemy = Instantiate(enemyPrefab, position, Quaternion.identity, enemyRoot);
            enemy.Init(symbols, speed, Art, Theme != null ? Theme.Get(ThemeSlot.Enemy) : null);
            _enemies.Add(enemy);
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
                if (sound != null)
                    sound.PlayMusic(MusicCue.Boss);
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

            if (touched && !IsInvulnerable && Hp > 0)
            {
                Hp--;
                _invulnerableUntil = Time.time + invulnerableDuration;
                hud.SetHp(Hp, maxHp);
                _score.BreakCombo();
                hud.SetCombo(0);
                PlaySound(SoundCue.Damage);
                SpawnEffect(EffectCue.Damage, center);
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
            PlaySound(SoundCue.GameOver);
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
            hud.ShowClear(LastClear, _score.MaxCombo, hasNext, Theme);
            if (sound != null)
                sound.StopMusic();
            PlaySound(SoundCue.StageClear);
            SpawnEffect(EffectCue.StageClear, hero.transform.position);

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

            tutorialGuide.gameObject.SetActive(false);
            hud.ShowTutorial(false, false);
            State = GameState.Playing;
        }

        void OnStrokeBegan()
        {
            if (State == GameState.Playing || State == GameState.Tutorial)
                PlaySound(SoundCue.StrokeStart);
        }

        void OnStrokeEnded(IReadOnlyList<Vector2> points)
        {
            if (State != GameState.Playing && State != GameState.Tutorial)
                return;
            if (IsTap(points))
                return;

            var result = _recognizer.Recognize(points);
            LastRecognition = result;
            LogRecognition(result, points);
            PlaySound(result.Success ? SoundCue.RecognizeSuccess : SoundCue.RecognizeFail);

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
            int defeatedCount = 0;
            int symbolsCleared = 0;
            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                var enemy = _enemies[i];
                if (!enemy.Strike(symbol, out bool defeated))
                    continue;
                if (defeated)
                {
                    defeatedCount++;
                    SpawnEffect(EffectCue.EnemyDefeat, enemy.transform.position);
                    RemoveEnemyAt(i);
                }
                else
                {
                    symbolsCleared++;
                    SpawnEffect(EffectCue.SymbolClear, enemy.transform.position);
                }
            }

            int bossHits = 0;
            bool bossDefeated = false;
            if (_boss != null && _boss.Strike(symbol, hero.transform.position, Arena))
            {
                bossHits = 1;
                hud.SetBoss(_boss.Hp, _boss.MaxHp);
                SpawnEffect(_boss.Hp == 0 ? EffectCue.BossDefeat : EffectCue.BossHit, _boss.transform.position);
                if (_boss.Hp == 0)
                {
                    bossDefeated = true;
                    DefeatBoss();
                }
            }

            var stroke = _score.AddStroke(Time.time, defeatedCount, symbolsCleared, bossHits, bossDefeated);
            hud.SetScore(_score.Score);
            hud.SetCombo(_score.ComboAt(Time.time));
            if (defeatedCount > 0)
                PlaySound(SoundCue.EnemyDefeat);
            if (stroke.ComboRaised)
                PlaySound(SoundCue.Combo);
            if (bossDefeated)
                PlaySound(SoundCue.BossDefeat);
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
                tutorial ? _tutorialQueue.Peek() : (SymbolId?)null, strokeInput.StrokeDuration,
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
            missMarker.ShowAt(strokeInput.ToWorld(sum / points.Count));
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
