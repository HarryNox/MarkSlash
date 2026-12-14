using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarkSlash.Progress
{
    public struct ClearRecord
    {
        public int Stage;
        public int Stars;
        public int Score;
        public int BestStars;
        public int BestScore;
        public bool FirstClear;
        public bool NewBestScore;
    }

    public class PlayerProgress
    {
        public const string FileName = "progress.json";

        static PlayerProgress _current;

        public static string DefaultPath => System.IO.Path.Combine(Application.persistentDataPath, FileName);

        public static PlayerProgress Current
        {
            get
            {
                if (_current == null)
                    _current = Load(DefaultPath);
                return _current;
            }
            set => _current = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCurrent() => _current = null;

        public static PlayerProgress Load(string path)
        {
            var data = SaveFile.Load(path, out var status);
            if (status == LoadStatus.Corrupt || status == LoadStatus.UnsupportedVersion || status == LoadStatus.RestoredFromBackup)
                Debug.LogWarning($"Save file {path}: {status}");
            return new PlayerProgress(path, data, status);
        }

        readonly SaveData _data;
        readonly Dictionary<int, StageRecord> _records = new Dictionary<int, StageRecord>();

        public string Path { get; }
        public LoadStatus LoadStatus { get; }
        public SaveData Data => _data;
        public int HighestCleared { get; private set; }
        public int UnlockedThrough => HighestCleared + 1;
        public int MaxReachedStage => _data.maxReachedStage;
        public int ClearedCount => _records.Count;

        public PlayerProgress(string path, SaveData data, LoadStatus status = LoadStatus.Loaded)
        {
            Path = path;
            LoadStatus = status;
            _data = data ?? new SaveData();
            _data.Sanitize();
            foreach (var r in _data.stages)
            {
                _records[r.stage] = r;
                HighestCleared = Mathf.Max(HighestCleared, r.stage);
            }
        }

        public bool IsCleared(int stage) => _records.ContainsKey(stage);
        public bool IsUnlocked(int stage) => stage >= 1 && stage <= UnlockedThrough;
        public int StarsFor(int stage) => _records.TryGetValue(stage, out var r) ? r.stars : 0;
        public int BestScoreFor(int stage) => _records.TryGetValue(stage, out var r) ? r.bestScore : 0;

        // Keeps the best stars and the best score separately; neither ever goes down.
        public ClearRecord RecordClear(int stage, int stars, int score)
        {
            if (stage < 1)
                throw new ArgumentOutOfRangeException(nameof(stage));
            stars = Mathf.Clamp(stars, 1, Scoring.StarRating.MaxStars);
            score = Mathf.Max(0, score);

            var result = new ClearRecord { Stage = stage, Stars = stars, Score = score };
            if (!_records.TryGetValue(stage, out var record))
            {
                record = new StageRecord { stage = stage, stars = stars, bestScore = score };
                _records[stage] = record;
                _data.stages.Add(record);
                _data.stages.Sort((a, b) => a.stage.CompareTo(b.stage));
                result.FirstClear = true;
                result.NewBestScore = true;
            }
            else
            {
                result.NewBestScore = score > record.bestScore;
                record.stars = Mathf.Max(record.stars, stars);
                record.bestScore = Mathf.Max(record.bestScore, score);
            }
            HighestCleared = Mathf.Max(HighestCleared, stage);
            result.BestStars = record.stars;
            result.BestScore = record.bestScore;
            return result;
        }

        // Returns true when this is further than any stage started before.
        public bool NoteReached(int stage)
        {
            if (stage <= _data.maxReachedStage || !IsUnlocked(stage))
                return false;
            _data.maxReachedStage = stage;
            return true;
        }

        public const string ArmoredIntro = "Armored";
        // The tutorial played through to the end (from Play or from the settings).
        public const string TutorialIntro = "Tutorial";

        public bool HasSeenIntro(string intro) => _data.introsSeen.Contains(intro);

        public bool MarkIntroSeen(string intro)
        {
            if (HasSeenIntro(intro))
                return false;
            _data.introsSeen.Add(intro);
            return true;
        }

        public bool HasSeenTutorial(SymbolId symbol) => _data.tutorialsSeen.Contains(symbol.ToString());

        public bool MarkTutorialSeen(SymbolId symbol)
        {
            if (HasSeenTutorial(symbol))
                return false;
            _data.tutorialsSeen.Add(symbol.ToString());
            return true;
        }

        public float MusicVolume
        {
            get => _data.musicVolume;
            set => _data.musicVolume = Mathf.Clamp01(value);
        }

        public float SoundVolume
        {
            get => _data.soundVolume;
            set => _data.soundVolume = Mathf.Clamp01(value);
        }

        // No screen shake or flashes, for players who find them uncomfortable.
        public bool ReduceEffects
        {
            get => _data.reduceEffects;
            set => _data.reduceEffects = value;
        }

        public bool RecognitionLogEnabled
        {
            get => _data.recognitionLog;
            set => _data.recognitionLog = value;
        }

        // Never throws: a failed save only logs a warning, and the game goes on.
        public bool Save()
        {
            try
            {
                SaveFile.Write(Path, _data);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not save progress to {Path}: {e.Message}");
                return false;
            }
        }
    }
}
