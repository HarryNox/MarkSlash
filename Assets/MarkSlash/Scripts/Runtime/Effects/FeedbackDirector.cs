using System.Collections;
using System.Collections.Generic;
using MarkSlash.Gameplay;
using MarkSlash.Progress;
using MarkSlash.UI;
using MarkSlash.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.Effects
{
    // The game feel: bursts of light where enemies fall, the cut across them, a short freeze on
    // every hit, the screen shake and flash, the score that flies off, the callouts for several
    // at once, the plates that shatter, the rush warning, the hit on the hero, the boss's
    // entrance and fall, and the afterglow of every stroke. It only reacts to GameController's
    // events and never changes the game's state.
    //
    // With "Reduce effects" on (settings), there is no shake and no flash; the rest stays.
    public class FeedbackDirector : MonoBehaviour
    {
        [SerializeField] GameController game;
        [SerializeField] Camera shakeCamera;
        [SerializeField] BackgroundView background;

        [Header("Particles (one shared system each)")]
        [SerializeField] ParticleSystem sparks;
        [SerializeField] ParticleSystem shards;
        [SerializeField] ParticleSystem rings;
        [SerializeField] ParticleSystem segments;

        [Header("Lines")]
        [Tooltip("Pool of short lines drawn across defeated enemies.")]
        [SerializeField] LineRenderer[] cuts;
        [Tooltip("The fading copy of a finished stroke: core and glow.")]
        [SerializeField] LineRenderer afterglowCore;
        [SerializeField] LineRenderer afterglowGlow;

        [Header("Screen")]
        [SerializeField] Image flash;
        [SerializeField] Image edge;
        [SerializeField] ScorePopups popups;
        [SerializeField] Callout callout;
        [SerializeField] Banner banner;

        [Header("Strength")]
        [SerializeField] float maxShake = 0.45f;
        [SerializeField] float hitStopScale = 0.04f;
        [Tooltip("Particles emitted with reduced effects, as a share of the full amount.")]
        [SerializeField, Range(0f, 1f)] float reducedParticles = 0.6f;

        static readonly Color CutColor = new Color(1f, 1f, 1f, 1f);

        readonly List<Vector3> _strokeWorld = new List<Vector3>();
        Vector3 _cameraBase;
        bool _cameraCaptured;
        float _trauma;
        float _flashAlpha;
        Color _flashColor = Color.white;
        float _edgeAlpha;
        Color _edgeColor = Color.red;
        float _hitStopUntil = -1f;
        float _appliedScale = -1f;
        float[] _cutAge;
        float _afterglowAge = -1f;
        Color _afterglowColor;
        int _nextCut;

        public bool Reduced => PlayerProgress.Current != null && PlayerProgress.Current.ReduceEffects;
        public Vector3 ShakeOffset { get; private set; }
        // The light being shown now (0 with reduced effects); the image takes it at the end of the frame.
        public float FlashAlpha => flash != null ? _flashAlpha : 0f;
        public float EdgeAlpha => edge != null ? _edgeAlpha : 0f;
        public bool HitStopActive => _appliedScale > 0f;
        // Every shake, flash and freeze asked for since the scene started (they are asked for
        // even with reduced effects, which then leaves them out).
        public int ShakesRequested { get; private set; }
        public int FlashesRequested { get; private set; }
        public int HitStops { get; private set; }
        public int Bursts { get; private set; }
        public int PlateShatters { get; private set; }
        public int ParticlesEmitted { get; private set; }

        void Awake()
        {
            _cutAge = new float[cuts != null ? cuts.Length : 0];
            for (int i = 0; i < _cutAge.Length; i++)
            {
                _cutAge[i] = -1f;
                if (cuts[i] != null)
                    cuts[i].enabled = false;
            }
            SetLine(afterglowCore, false);
            SetLine(afterglowGlow, false);
            if (flash != null)
                flash.enabled = false;
            if (edge != null)
                edge.enabled = false;
        }

        void OnEnable()
        {
            if (game == null)
                return;
            game.StrokeStruck += OnStroke;
            game.StrokeJudged += OnJudged;
            game.Missed += OnMissed;
            game.Damaged += OnDamaged;
            game.BossAppeared += OnBossAppeared;
            game.StageStarted += OnStageStarted;
            game.StageCleared += OnCleared;
            game.StageFailed += OnFailed;
        }

        void OnDisable()
        {
            if (game != null)
            {
                game.StrokeStruck -= OnStroke;
                game.StrokeJudged -= OnJudged;
                game.Missed -= OnMissed;
                game.Damaged -= OnDamaged;
                game.BossAppeared -= OnBossAppeared;
                game.StageStarted -= OnStageStarted;
                game.StageCleared -= OnCleared;
                game.StageFailed -= OnFailed;
            }
            EndHitStop();
            if (shakeCamera != null && _cameraCaptured)
                shakeCamera.transform.localPosition = _cameraBase;
        }

        // ------------------------------------------------------------ game events

        void OnStroke(StrokeReport report)
        {
            int defeated = report.Defeated;
            bool boss = false;
            foreach (var hit in report.Hits)
            {
                switch (hit.kind)
                {
                    case HitKind.Defeat:
                        Defeat(hit.position, hit.color, 1f);
                        break;
                    case HitKind.ArmoredDefeat:
                        Defeat(hit.position, hit.color, 1.35f);
                        Shatter(hit.position, hit.color, 0.84f * 1.24f, 8);
                        break;
                    case HitKind.PlateBroken:
                        Shatter(hit.position, hit.color, (0.6f + 0.12f * hit.platesLeft) * 1.24f, 8);
                        Ring(hit.position, hit.color, 3.2f, 0.35f);
                        Sparks(hit.position, hit.color, 14, 5f);
                        break;
                    case HitKind.SymbolCleared:
                        Sparks(hit.position, hit.color, 10, 4f);
                        Ring(hit.position, hit.color, 1.8f, 0.25f);
                        break;
                    case HitKind.BossHit:
                        boss = true;
                        Sparks(hit.position, NeonPalette.Boss, 28, 9f);
                        Shards(hit.position, Color.white, 8, 6f);
                        Ring(hit.position, NeonPalette.Boss, 6f, 0.4f);
                        break;
                    case HitKind.BossDefeat:
                        StartCoroutine(BossFall(hit.position));
                        break;
                }
                if (hit.points > 0 && popups != null)
                    popups.Show(hit.position, hit.points, hit.kind == HitKind.SymbolCleared ? 0 : report.Combo);
            }

            if (game != null && game.Hero != null && game.Hero.View != null && report.Any)
                game.Hero.View.Kick(defeated >= 2 ? 0.2f : 0.1f);

            if (defeated >= 2)
            {
                HitStop(0.075f + 0.012f * Mathf.Min(defeated, 6));
                Shake(0.32f + 0.05f * Mathf.Min(defeated, 6));
                Flash(Color.white, 0.22f);
                if (callout != null)
                    callout.Show(MultiName(defeated), defeated >= 4 ? NeonPalette.Gold : NeonPalette.AccentHot);
            }
            else if (defeated == 1)
            {
                HitStop(0.05f);
                Shake(0.2f);
                Flash(Color.white, 0.08f);
            }
            else if (report.Count(HitKind.PlateBroken) > 0)
            {
                HitStop(0.04f);
                Shake(0.16f);
            }
            if (boss)
            {
                HitStop(0.06f);
                Shake(0.28f);
                Flash(NeonPalette.Boss, 0.14f);
                if (background != null && !Reduced)
                    background.Pulse(NeonPalette.Boss, 0.6f);
            }
        }

        public static string MultiName(int count)
        {
            switch (count)
            {
                case 2: return "DOUBLE SLASH";
                case 3: return "TRIPLE SLASH";
                case 4: return "QUAD SLASH";
                default: return $"{count}x SLASH";
            }
        }

        void OnJudged(bool success, IReadOnlyList<Vector2> points)
        {
            if (afterglowCore == null || points.Count < 2 || game == null)
                return;
            _strokeWorld.Clear();
            var input = game.StrokeInput;
            foreach (var p in points)
                _strokeWorld.Add(input.ToWorld(p));
            foreach (var line in new[] { afterglowCore, afterglowGlow })
            {
                if (line == null)
                    continue;
                line.positionCount = _strokeWorld.Count;
                for (int i = 0; i < _strokeWorld.Count; i++)
                    line.SetPosition(i, _strokeWorld[i]);
                line.enabled = true;
            }
            _afterglowColor = success ? NeonPalette.Hero : NeonPalette.Danger;
            _afterglowAge = 0f;
            if (success)
                Sparks(_strokeWorld[_strokeWorld.Count - 1], NeonPalette.Hero, 8, 3f);
        }

        void OnMissed(Vector3 at)
        {
            Sparks(at, NeonPalette.Danger, 10, 3.5f);
        }

        void OnDamaged(Vector3 at)
        {
            HitStop(0.11f);
            Shake(0.75f);
            Flash(NeonPalette.Danger, 0.14f);
            EdgeLight(NeonPalette.Danger, 0.7f);
            if (background != null && !Reduced)
                background.Pulse(NeonPalette.Danger, 0.7f);
            Shards(at, NeonPalette.Danger, 14, 7f);
            Sparks(at, NeonPalette.Hero, 16, 6f);
            Ring(at, NeonPalette.Danger, 5f, 0.4f);
        }

        void OnBossAppeared(Boss boss)
        {
            if (banner != null)
                banner.ShowWarning();
            StartCoroutine(BossEntrance(boss));
        }

        // The alarm builds for a little over two seconds, then lands with a hit.
        IEnumerator BossEntrance(Boss boss)
        {
            float start = Time.time;
            while (Time.time - start < 2.3f)
            {
                if (background != null && !Reduced)
                    background.Pulse(NeonPalette.Boss, 0.25f + 0.25f * Mathf.Sin((Time.time - start) * 9f));
                Shake(0.05f * (Time.time - start));
                yield return null;
            }
            Shake(0.6f);
            Flash(NeonPalette.Boss, 0.3f);
            if (boss != null)
            {
                Ring(boss.transform.position, NeonPalette.Boss, 9f, 0.6f);
                Sparks(boss.transform.position, NeonPalette.Boss, 40, 10f);
            }
        }

        IEnumerator BossFall(Vector3 at)
        {
            HitStop(0.9f, 0.18f);
            Flash(Color.white, 0.6f);
            Shake(1f);
            if (callout != null)
                callout.Show("BOSS DOWN", NeonPalette.Gold);
            Sparks(at, NeonPalette.Boss, 60, 14f);
            Shards(at, Color.white, 24, 10f);
            Ring(at, Color.white, 10f, 0.7f);
            var rng = new System.Random(7);
            for (int i = 0; i < 6; i++)
            {
                float wait = 0.12f;
                for (float t = 0f; t < wait; t += EffectClock.Delta)
                    yield return null;
                var offset = new Vector3((float)rng.NextDouble() * 3f - 1.5f, (float)rng.NextDouble() * 3f - 1.5f, 0f);
                var c = i % 2 == 0 ? NeonPalette.Boss : NeonPalette.AccentHot;
                Sparks(at + offset, c, 22, 8f);
                Ring(at + offset, c, 4f, 0.35f);
                Shake(0.35f);
            }
        }

        void OnStageStarted()
        {
            if (banner != null && game != null)
                banner.ShowStage(game.StageNumber);
        }

        void OnCleared()
        {
            if (banner != null)
                banner.Hide();
            if (game == null || game.Hero == null)
                return;
            var at = game.Hero.transform.position;
            Ring(at, NeonPalette.Gold, 8f, 0.7f);
            Sparks(at, NeonPalette.Gold, 40, 9f);
            Sparks(at, NeonPalette.Hero, 30, 7f);
        }

        void OnFailed()
        {
            if (banner != null)
                banner.Hide();
            if (game == null || game.Hero == null)
                return;
            var at = game.Hero.transform.position;
            Shards(at, NeonPalette.Hero, 30, 9f);
            Ring(at, NeonPalette.Danger, 7f, 0.6f);
            Flash(NeonPalette.Danger, 0.35f);
            Shake(0.6f);
        }

        // ------------------------------------------------------------ building blocks

        void Defeat(Vector3 at, Color color, float scale)
        {
            Bursts++;
            Sparks(at, color, Mathf.RoundToInt(24 * scale), 8f * scale);
            Sparks(at, Color.white, Mathf.RoundToInt(8 * scale), 5f * scale);
            Shards(at, color, Mathf.RoundToInt(9 * scale), 5.5f * scale);
            Ring(at, color, 3.6f * scale, 0.32f);
            Cut(at, color, 1.6f * scale);
        }

        // An armored plate splits into its eight sides, which fly out spinning.
        void Shatter(Vector3 at, Color color, float radius, int sides)
        {
            PlateShatters++;
            if (segments == null)
                return;
            var p = new ParticleSystem.EmitParams();
            for (int k = 0; k < sides; k++)
            {
                float a = (k + 0.5f) * Mathf.PI * 2f / sides + Mathf.PI / sides;
                var outward = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                p.position = at + outward * radius;
                p.velocity = outward * Random.Range(3f, 5.5f) + (Vector3)Random.insideUnitCircle * 0.8f;
                p.rotation = -a * Mathf.Rad2Deg + 90f;
                p.angularVelocity = Random.Range(-540f, 540f);
                p.startSize = radius * 0.8f;
                p.startColor = color;
                p.startLifetime = Random.Range(0.45f, 0.7f);
                segments.Emit(p, 1);
                ParticlesEmitted++;
            }
        }

        void Sparks(Vector3 at, Color color, int count, float speed)
        {
            if (sparks == null)
                return;
            count = Scaled(count);
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                var dir = Random.insideUnitCircle.normalized;
                p.position = at + (Vector3)(dir * 0.15f);
                p.velocity = dir * speed * Random.Range(0.35f, 1f);
                p.startSize = Random.Range(0.12f, 0.24f);
                p.startColor = Color.Lerp(color, Color.white, Random.Range(0f, 0.35f));
                p.startLifetime = Random.Range(0.3f, 0.6f);
                sparks.Emit(p, 1);
            }
            ParticlesEmitted += count;
        }

        void Shards(Vector3 at, Color color, int count, float speed)
        {
            if (shards == null)
                return;
            count = Scaled(count);
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                var dir = Random.insideUnitCircle.normalized;
                p.position = at + (Vector3)(dir * 0.2f);
                p.velocity = dir * speed * Random.Range(0.4f, 1f);
                p.rotation = Random.Range(0f, 360f);
                p.angularVelocity = Random.Range(-720f, 720f);
                p.startSize = Random.Range(0.18f, 0.36f);
                p.startColor = color;
                p.startLifetime = Random.Range(0.4f, 0.75f);
                shards.Emit(p, 1);
            }
            ParticlesEmitted += count;
        }

        void Ring(Vector3 at, Color color, float size, float life)
        {
            if (rings == null)
                return;
            var p = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = Vector3.zero,
                startSize = size,
                startColor = color,
                startLifetime = life,
            };
            rings.Emit(p, 1);
            ParticlesEmitted++;
        }

        void Cut(Vector3 at, Color color, float length)
        {
            if (cuts == null || cuts.Length == 0)
                return;
            int i = _nextCut;
            _nextCut = (_nextCut + 1) % cuts.Length;
            var line = cuts[i];
            if (line == null)
                return;
            float a = Random.Range(-0.9f, 0.9f) + Mathf.PI * 0.25f;
            var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * length;
            line.positionCount = 2;
            line.SetPosition(0, at - d);
            line.SetPosition(1, at + d);
            line.startColor = CutColor;
            line.endColor = color;
            line.enabled = true;
            _cutAge[i] = 0f;
        }

        int Scaled(int count) => Reduced ? Mathf.Max(1, Mathf.RoundToInt(count * reducedParticles)) : count;

        public void Shake(float amount)
        {
            ShakesRequested++;
            if (Reduced)
                return;
            _trauma = Mathf.Clamp01(Mathf.Max(_trauma, amount));
        }

        public void Flash(Color color, float alpha)
        {
            FlashesRequested++;
            if (Reduced || flash == null)
                return;
            if (alpha < _flashAlpha)
                return;
            _flashColor = color;
            _flashAlpha = alpha;
        }

        void EdgeLight(Color color, float alpha)
        {
            if (Reduced || edge == null)
                return;
            _edgeColor = color;
            _edgeAlpha = Mathf.Max(_edgeAlpha, alpha);
        }

        // Freezes the game for a moment (in real seconds). Never touches a paused game.
        public void HitStop(float seconds, float scale = -1f)
        {
            if (scale < 0f)
                scale = hitStopScale;
            HitStops++;
            if (game != null && game.State == GameState.Paused)
                return;
            bool ours = _appliedScale > 0f && Mathf.Approximately(Time.timeScale, _appliedScale);
            if (!ours && !Mathf.Approximately(Time.timeScale, 1f))
                return;
            _hitStopUntil = Mathf.Max(_hitStopUntil, EffectClock.Now + seconds);
            _appliedScale = ours ? Mathf.Min(_appliedScale, scale) : scale;
            Time.timeScale = _appliedScale;
        }

        void EndHitStop()
        {
            if (_appliedScale > 0f && Mathf.Approximately(Time.timeScale, _appliedScale))
                Time.timeScale = 1f;
            _appliedScale = -1f;
            _hitStopUntil = -1f;
        }

        // ------------------------------------------------------------ per frame

        void Update()
        {
            if (_appliedScale > 0f && (EffectClock.Now >= _hitStopUntil || (game != null && game.State == GameState.Paused)))
                EndHitStop();
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(EffectClock.Delta, 0.1f);
            UpdateShake(dt);
            UpdateFlash(flash, ref _flashAlpha, _flashColor, dt * 3.2f, true);
            UpdateFlash(edge, ref _edgeAlpha, _edgeColor, dt * 2.2f, false);

            if (_cutAge != null)
            {
                for (int i = 0; i < _cutAge.Length; i++)
                {
                    if (_cutAge[i] < 0f || cuts[i] == null)
                        continue;
                    _cutAge[i] += Time.deltaTime;
                    float k = _cutAge[i] / 0.22f;
                    if (k >= 1f)
                    {
                        cuts[i].enabled = false;
                        _cutAge[i] = -1f;
                        continue;
                    }
                    cuts[i].widthMultiplier = Mathf.Lerp(0.5f, 0.02f, k);
                }
            }

            if (_afterglowAge >= 0f)
            {
                _afterglowAge += dt;
                float k = _afterglowAge / 0.35f;
                if (k >= 1f)
                {
                    _afterglowAge = -1f;
                    SetLine(afterglowCore, false);
                    SetLine(afterglowGlow, false);
                }
                else
                {
                    float a = 1f - k;
                    SetLineColor(afterglowCore, Color.Lerp(_afterglowColor, Color.white, 0.6f), a);
                    SetLineColor(afterglowGlow, _afterglowColor, a * 0.8f);
                }
            }
        }

        void UpdateShake(float dt)
        {
            if (shakeCamera == null)
                return;
            if (!_cameraCaptured)
            {
                _cameraBase = shakeCamera.transform.localPosition;
                _cameraCaptured = true;
            }
            if (Reduced)
                _trauma = 0f;
            _trauma = Mathf.MoveTowards(_trauma, 0f, dt * 1.6f);
            float t = EffectClock.Now * 28f;
            float k = _trauma * _trauma * maxShake;
            ShakeOffset = new Vector3((Mathf.PerlinNoise(t, 0.3f) * 2f - 1f) * k, (Mathf.PerlinNoise(0.7f, t) * 2f - 1f) * k, 0f);
            shakeCamera.transform.localPosition = _cameraBase + ShakeOffset;
        }

        // The whole-screen flash is blended in linear color, where a small amount already reads as
        // a strong grey over the dark field; squaring it keeps the values above close to how bright
        // the flash looks.
        static void UpdateFlash(Image image, ref float alpha, Color color, float fade, bool perceptual)
        {
            if (image == null)
                return;
            alpha = Mathf.MoveTowards(alpha, 0f, fade);
            bool on = alpha > 0.001f;
            if (image.enabled != on)
                image.enabled = on;
            if (on)
            {
                color.a = perceptual ? alpha * alpha : alpha;
                image.color = color;
            }
        }

        static void SetLine(LineRenderer line, bool on)
        {
            if (line != null)
                line.enabled = on;
        }

        static void SetLineColor(LineRenderer line, Color color, float alpha)
        {
            if (line == null)
                return;
            color.a = alpha;
            line.startColor = color;
            line.endColor = color;
        }
    }
}
