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

        readonly List<Enemy> _enemies = new List<Enemy>();
        readonly Queue<SymbolId> _tutorialQueue = new Queue<SymbolId>();
        readonly HashSet<SymbolId> _tutorialsShown = new HashSet<SymbolId>();
        UnistrokeRecognizer _recognizer;
        StageData _stage;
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
            StageNumber = stageNumber;
            _stage = stageDatabase != null ? stageDatabase.Get(stageNumber) : null;
            _spawnIndex = 0;
            _stageTime = 0f;
            _invulnerableUntil = 0f;
            Hp = maxHp;
            MissCount = 0;
            hero.SetBlinking(false, 0f);

            hud.SetStage(stageNumber);
            hud.SetHp(Hp, maxHp);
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
            float distance = SpawnDistance();
            float rad = entry.angle * Mathf.Deg2Rad;
            var direction = new Vector3(Mathf.Sin(rad), Mathf.Cos(rad), 0f);
            return SpawnAt(entry.symbol, hero.transform.position + direction * distance, entry.speed);
        }

        public Enemy SpawnAt(SymbolId symbol, Vector3 position, float speed)
        {
            var enemy = Instantiate(enemyPrefab, position, Quaternion.identity, enemyRoot);
            enemy.Init(symbol, speed, symbolArt);
            _enemies.Add(enemy);
            return enemy;
        }

        float SpawnDistance()
        {
            float halfHeight = gameCamera.orthographicSize;
            float halfWidth = halfHeight * gameCamera.aspect;
            return Mathf.Sqrt(halfWidth * halfWidth + halfHeight * halfHeight) + spawnMargin;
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
            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                var e = _enemies[i];
                if (Vector3.Distance(e.transform.position, center) > hero.Radius + e.Radius)
                    continue;

                RemoveEnemyAt(i);
                if (IsInvulnerable || Hp <= 0)
                    continue;

                Hp--;
                _invulnerableUntil = Time.time + invulnerableDuration;
                hud.SetHp(Hp, maxHp);
            }

            if (Hp <= 0)
                GameOver();
        }

        bool IsStageFinished()
        {
            return _stage != null && _spawnIndex >= _stage.Spawns.Count && _enemies.Count == 0;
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

            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                if (_enemies[i].Symbol == result.Symbol)
                    RemoveEnemyAt(i);
            }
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
