using System.Collections.Generic;
using MarkSlash.Input;
using MarkSlash.Recognition;
using MarkSlash.Stages;
using MarkSlash.UI;
using UnityEngine;
using UnityEngine.InputSystem;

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
        [SerializeField] SymbolArt symbolArt;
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

        [Header("Rules")]
        [SerializeField] int maxHp = 3;
        [SerializeField] float invulnerableDuration = 1.5f;
        [SerializeField, Range(0.05f, 1f)] float drawingSlowFactor = 0.35f;
        [SerializeField] float spawnMargin = 1f;
        [Tooltip("Strokes shorter than this fraction of the view height are treated as taps.")]
        [SerializeField] float minStrokeLength = 0.05f;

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
        readonly HashSet<SymbolId> _tutorialsShown = new HashSet<SymbolId>();
        UnistrokeRecognizer _recognizer;
        StageContent _stage;
        Boss _boss;
        bool _bossDefeated;
        int _summonIndex;
        float _cycleStart;
        int _spawnIndex;
        float _stageTime;
        float _invulnerableUntil;
        GameState _stateBeforePause;

        void Awake()
        {
            _recognizer = UnistrokeRecognizer.CreateDefault();
        }

        void OnEnable()
        {
            strokeInput.StrokeEnded += OnStrokeEnded;
            if (hud != null)
            {
                hud.PauseClicked += Pause;
                hud.ResumeClicked += Resume;
                hud.RetryClicked += Retry;
                hud.NextClicked += NextStage;
                hud.QuitClicked += Quit;
            }
        }

        void OnDisable()
        {
            strokeInput.StrokeEnded -= OnStrokeEnded;
            if (hud != null)
            {
                hud.PauseClicked -= Pause;
                hud.ResumeClicked -= Resume;
                hud.RetryClicked -= Retry;
                hud.NextClicked -= NextStage;
                hud.QuitClicked -= Quit;
            }
            Time.timeScale = 1f;
        }

        void Start()
        {
            LoadStage(startStage);
        }

        public void SetStageDatabase(StageDatabase database)
        {
            stageDatabase = database;
            _tutorialsShown.Clear();
        }

        public void LoadStage(int stageNumber)
        {
            Time.timeScale = 1f;
            ClearEnemies();
            RemoveBoss();
            _bossDefeated = false;
            _summonIndex = 0;
            _cycleStart = 0f;
            StageNumber = stageNumber;
            var data = stageDatabase != null ? stageDatabase.Get(stageNumber) : null;
            _stage = data != null ? data.ToContent() : null;
            _spawnIndex = 0;
            _stageTime = 0f;
            _invulnerableUntil = 0f;
            Hp = maxHp;
            MissCount = 0;
            hero.SetBlinking(false, 0f);

            hud.SetStage(stageNumber);
            hud.SetHp(Hp, maxHp);
            hud.HideBoss();
            hud.ShowGameOver(false);
            hud.ShowClear(false, false);
            hud.ShowPause(false);
            hud.SetPauseButtonVisible(true);
            strokeInput.AcceptInput = true;

            _tutorialQueue.Clear();
            if (stageDatabase != null)
            {
                foreach (var symbol in stageDatabase.NewSymbolsIn(stageNumber))
                {
                    if (!_tutorialsShown.Contains(symbol))
                        _tutorialQueue.Enqueue(symbol);
                }
            }
            AdvanceTutorial();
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
        }

        public void Resume()
        {
            if (State != GameState.Paused)
                return;
            State = _stateBeforePause;
            Time.timeScale = 1f;
            strokeInput.AcceptInput = true;
            hud.ShowPause(false);
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if (State == GameState.Paused)
                    Resume();
                else
                    Pause();
            }

            if (State != GameState.Playing)
                return;

            float dt = Time.deltaTime * EnemyTimeScale;
            _stageTime += dt;
            SpawnDue();
            UpdateBoss(dt);
            MoveEnemies(dt);
            ResolveHits();
            hero.SetBlinking(IsInvulnerable, Time.time);

            if (State == GameState.Playing && IsStageFinished())
                Clear();
        }

        void SpawnDue()
        {
            if (_stage == null)
                return;
            var spawns = _stage.Spawns;
            while (_spawnIndex < spawns.Count && spawns[_spawnIndex].time <= _stageTime)
            {
                Spawn(spawns[_spawnIndex]);
                _spawnIndex++;
            }
        }

        public Enemy Spawn(SpawnEntry entry)
        {
            if (entry.SymbolCount == 0)
                return null;
            Arena.Direction(entry.angle, out float x, out float y);
            var position = hero.transform.position + new Vector3(x, y, 0f) * Arena.SpawnDistance;
            return SpawnAt(entry.symbols, position, entry.speed);
        }

        public Enemy SpawnAt(SymbolId symbol, Vector3 position, float speed) => SpawnAt(new[] { symbol }, position, speed);

        public Enemy SpawnAt(IReadOnlyList<SymbolId> symbols, Vector3 position, float speed)
        {
            var enemy = Instantiate(enemyPrefab, position, Quaternion.identity, enemyRoot);
            enemy.Init(symbols, speed, symbolArt);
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
                _boss.Init(data, symbolArt, center, arena.BossSpawnDistance);
                _cycleStart = data.appearTime;
                _summonIndex = 0;
                hud.SetBoss(_boss.Hp, _boss.MaxHp);
            }

            var summons = data.summons;
            if (summons.Count > 0)
            {
                while (_cycleStart + summons[_summonIndex].time <= _stageTime)
                {
                    Spawn(summons[_summonIndex]);
                    _summonIndex++;
                    if (_summonIndex >= summons.Count)
                    {
                        _summonIndex = 0;
                        _cycleStart += data.summonCycle;
                    }
                }
            }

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
            hud.ShowGameOver(true);
        }

        void Clear()
        {
            State = GameState.Cleared;
            strokeInput.AcceptInput = false;
            hero.SetBlinking(false, 0f);
            hud.SetPauseButtonVisible(false);
            hud.ShowClear(true, stageDatabase != null && stageDatabase.Has(StageNumber + 1));
        }

        void AdvanceTutorial()
        {
            if (_tutorialQueue.Count > 0)
            {
                State = GameState.Tutorial;
                tutorialGuide.gameObject.SetActive(true);
                tutorialGuide.Show(_tutorialQueue.Peek(), symbolArt);
                hud.ShowTutorial(true);
                return;
            }

            tutorialGuide.gameObject.SetActive(false);
            hud.ShowTutorial(false);
            State = GameState.Playing;
        }

        void OnStrokeEnded(IReadOnlyList<Vector2> points)
        {
            if (State != GameState.Playing && State != GameState.Tutorial)
                return;
            if (IsTap(points))
                return;

            var result = _recognizer.Recognize(points);
            LastRecognition = result;

            if (State == GameState.Tutorial)
            {
                var expected = _tutorialQueue.Peek();
                if (result.Success && result.Symbol == expected)
                {
                    _tutorialsShown.Add(_tutorialQueue.Dequeue());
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
            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                if (_enemies[i].Strike(symbol, out bool defeated) && defeated)
                    RemoveEnemyAt(i);
            }

            if (_boss != null && _boss.Strike(symbol, hero.transform.position, Arena))
            {
                hud.SetBoss(_boss.Hp, _boss.MaxHp);
                if (_boss.Hp == 0)
                    DefeatBoss();
            }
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
            hud.ShowTutorial(false);
            Clear();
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
