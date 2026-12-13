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
            public int Waves;

            public override string ToString()
            {
                var c = CultureInfo.InvariantCulture;
                return string.Format(c,
                    "frames {0}, waves {1}, frame avg {2:0.00} ms p95 {3:0.00} ms max {4:0.00} ms, cpu avg {5:0.00} ms p95 {6:0.00} ms, gpu avg {7:0.00} ms p95 {8:0.00} ms, peak particles {9}",
                    Frames, Waves, AverageMs, P95Ms, MaxMs, AverageCpuMs, P95CpuMs, AverageGpuMs, P95GpuMs, PeakParticles);
            }
        }

        const int Ring = 12;

        public static IEnumerator Run(GameController game, float seconds, Action<Result> done, Action<int> onWave = null)
        {
            var frames = new List<float>();
            var cpu = new List<float>();
            var gpu = new List<float>();
            var timings = new FrameTiming[1];
            var systems = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude);
            int peak = 0;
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

                frames.Add(Time.unscaledDeltaTime * 1000f);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
                {
                    if (timings[0].cpuFrameTime > 0)
                        cpu.Add((float)timings[0].cpuFrameTime);
                    if (timings[0].gpuFrameTime > 0)
                        gpu.Add((float)timings[0].gpuFrameTime);
                }
                int particles = 0;
                foreach (var ps in systems)
                {
                    if (ps != null)
                        particles += ps.particleCount;
                }
                peak = Mathf.Max(peak, particles);
            }

            // The first frames include loading; leave them out.
            if (frames.Count > 10)
                frames.RemoveRange(0, 5);
            done?.Invoke(new Result
            {
                Frames = frames.Count,
                AverageMs = Average(frames),
                P95Ms = Percentile(frames, 0.95f),
                MaxMs = Percentile(frames, 1f),
                AverageCpuMs = Average(cpu),
                P95CpuMs = Percentile(cpu, 0.95f),
                AverageGpuMs = Average(gpu),
                P95GpuMs = Percentile(gpu, 0.95f),
                PeakParticles = peak,
                Waves = waves,
            });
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
