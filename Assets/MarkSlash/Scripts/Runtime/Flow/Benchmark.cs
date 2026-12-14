using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using MarkSlash.Gameplay;
using MarkSlash.Stages;
using UnityEngine;

namespace MarkSlash.Flow
{
    // The heaviest moment the game can make, over and over: a ring of every kind of enemy, then
    // one stroke that takes them all (bursts, cuts, shatters, popups, the callout, shake, flash
    // and Bloom at once). Records how long each frame took. Used by the frame time test in the
    // editor and by the desktop player's -benchmark option.
    public static class Benchmark
    {
        public struct Result
        {
            public int Frames;
            public float AverageMs;
            public float P95Ms;
            public float MaxMs;
            public float AverageCpuMs;
            public float P95CpuMs;
            public float AverageGpuMs;
            public float P95GpuMs;
            public int PeakParticles;
            public int PeakEnemies;
            public int Waves;

            public override string ToString()
            {
                var c = CultureInfo.InvariantCulture;
                return string.Format(c,
                    "frames {0}, waves {1}, frame avg {2:0.00} ms p95 {3:0.00} ms max {4:0.00} ms, cpu avg {5:0.00} ms p95 {6:0.00} ms, gpu avg {7:0.00} ms p95 {8:0.00} ms, peak particles {9}, peak enemies {10}",
                    Frames, Waves, AverageMs, P95Ms, MaxMs, AverageCpuMs, P95CpuMs, AverageGpuMs, P95GpuMs, PeakParticles, PeakEnemies);
            }
        }

        const int Ring = 12;

        public static IEnumerator Run(GameController game, float seconds, Action<Result> done, Action<int> onWave = null)
        {
            var sampler = new Sampler();
            int waves = 0;
            float end = Time.unscaledTime + seconds;
            float nextWave = Time.unscaledTime;
            float strikeAt = -1f;
            int strikeStep = 0;

            while (Time.unscaledTime < end && game != null)
            {
                float now = Time.unscaledTime;
                if (now >= nextWave && strikeAt < 0f && game.State == GameState.Playing)
                {
                    SpawnRing(game, waves);
                    strikeAt = now + 0.35f;
                    strikeStep = 0;
                }
                if (strikeAt >= 0f && now >= strikeAt)
                {
                    // Horizontal three times: the first takes every plain enemy and a plate off each
                    // armored one, the next two finish the armored ones.
                    game.StrikeSymbol(SymbolId.Horizontal);
                    strikeStep++;
                    if (strikeStep >= 3)
                    {
                        strikeAt = -1f;
                        nextWave = now + 0.25f;
                        waves++;
                        onWave?.Invoke(waves);
                    }
                    else
                    {
                        strikeAt = now + 0.2f;
                    }
                }
                yield return null;
                sampler.Sample(game);
            }

            var result = sampler.Finish();
            result.Waves = waves;
            done?.Invoke(result);
        }

        // Real play of a stage: whatever the game is doing, sampled every frame for the given
        // time or until the stage ends. Someone else does the drawing.
        public static IEnumerator Watch(GameController game, float seconds, Action<Result> done)
        {
            var sampler = new Sampler();
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end && game != null &&
                (game.State == GameState.Playing || game.State == GameState.Tutorial || game.State == GameState.Paused))
            {
                yield return null;
                sampler.Sample(game);
            }
            done?.Invoke(sampler.Finish());
        }

        class Sampler
        {
            readonly List<float> _frames = new List<float>();
            readonly List<float> _cpu = new List<float>();
            readonly List<float> _gpu = new List<float>();
            readonly FrameTiming[] _timings = new FrameTiming[1];
            readonly ParticleSystem[] _systems = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude);
            int _peak;
            int _peakEnemies;

            public void Sample(GameController game)
            {
                _frames.Add(Time.unscaledDeltaTime * 1000f);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, _timings) > 0)
                {
                    if (_timings[0].cpuFrameTime > 0)
                        _cpu.Add((float)_timings[0].cpuFrameTime);
                    if (_timings[0].gpuFrameTime > 0)
                        _gpu.Add((float)_timings[0].gpuFrameTime);
                }
                int particles = 0;
                foreach (var ps in _systems)
                {
                    if (ps != null)
                        particles += ps.particleCount;
                }
                _peak = Mathf.Max(_peak, particles);
                if (game != null)
                    _peakEnemies = Mathf.Max(_peakEnemies, game.Enemies.Count);
            }

            public Result Finish()
            {
                // The first frames include loading; leave them out.
                if (_frames.Count > 10)
                    _frames.RemoveRange(0, 5);
                return new Result
                {
                    Frames = _frames.Count,
                    AverageMs = Average(_frames),
                    P95Ms = Percentile(_frames, 0.95f),
                    MaxMs = Percentile(_frames, 1f),
                    AverageCpuMs = Average(_cpu),
                    P95CpuMs = Percentile(_cpu, 0.95f),
                    AverageGpuMs = Average(_gpu),
                    P95GpuMs = Percentile(_gpu, 0.95f),
                    PeakParticles = _peak,
                    PeakEnemies = _peakEnemies,
                };
            }
        }

        static void SpawnRing(GameController game, int wave)
        {
            for (int i = 0; i < Ring; i++)
            {
                float a = (i + wave * 0.5f) * Mathf.PI * 2f / Ring;
                var at = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * (3.6f + (i % 3) * 0.9f);
                switch (i % 6)
                {
                    case 0:
                        game.SpawnAt(new[] { SymbolId.Horizontal, SymbolId.Horizontal, SymbolId.Horizontal }, at, 0f, EnemyKind.Armored);
                        break;
                    case 1:
                        game.SpawnAt(new[] { SymbolId.Horizontal, SymbolId.Horizontal }, at, 0.2f);
                        break;
                    case 2:
                        game.SpawnAt(new[] { SymbolId.Horizontal }, at, 0.3f, EnemyKind.Normal, EnemyMotion.Rush);
                        break;
                    case 3:
                        game.SpawnAt(new[] { SymbolId.Horizontal }, at, 0.3f, EnemyKind.Normal, EnemyMotion.Swoop);
                        break;
                    default:
                        game.SpawnAt(new[] { SymbolId.Horizontal }, at, 0.2f);
                        break;
                }
            }
        }

        static float Average(List<float> values)
        {
            if (values.Count == 0)
                return 0f;
            float sum = 0f;
            foreach (var v in values)
                sum += v;
            return sum / values.Count;
        }

        static float Percentile(List<float> values, float p)
        {
            if (values.Count == 0)
                return 0f;
            var sorted = new List<float>(values);
            sorted.Sort();
            return sorted[Mathf.Clamp(Mathf.CeilToInt(p * sorted.Count) - 1, 0, sorted.Count - 1)];
        }
    }
}
