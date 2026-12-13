using System;

namespace MarkSlash.Stages
{
    // Play area geometry and hit rules, shared by the game and the stage simulator.
    // Angles are degrees clockwise from straight up.
    [Serializable]
    public struct Arena
    {
        public float halfWidth;
        public float halfHeight;
        public float spawnMargin;
        public float heroRadius;
        public float enemyRadius;
        public float armoredRadius;
        public float armorKnockback;
        public float armorStagger;
        public float bossRadius;
        public float bossEdgeGap;
        public float bossEntrySpeed;
        public float invulnerableDuration;
        public int maxHp;

        // The 9:16 view the game is designed for. Taller screens only see more, so this is the hardest case.
        public static Arena Reference => new Arena
        {
            halfWidth = 4.5f,
            halfHeight = 8f,
            spawnMargin = 1f,
            heroRadius = 0.5f,
            enemyRadius = 0.45f,
            armoredRadius = 0.62f,
            armorKnockback = 0.8f,
            armorStagger = 0.35f,
            bossRadius = 1.4f,
            bossEdgeGap = 2.0f,
            bossEntrySpeed = 2.5f,
            invulnerableDuration = 1.5f,
            maxHp = 3,
        };

        // The tallest common phone shape (20:9): same width, more height.
        public static Arena TallReference
        {
            get
            {
                var arena = Reference;
                arena.halfHeight = arena.halfWidth * 20f / 9f;
                return arena;
            }
        }

        public float SpawnDistance => MathF.Sqrt(halfWidth * halfWidth + halfHeight * halfHeight) + spawnMargin;
        public float BossSpawnDistance => SpawnDistance + bossRadius;
        public float EnemyContactDistance => heroRadius + enemyRadius;
        public float BossContactDistance => heroRadius + bossRadius;

        public float RadiusOf(EnemyKind kind) => kind == EnemyKind.Armored ? armoredRadius : enemyRadius;
        public float ContactDistance(EnemyKind kind) => heroRadius + RadiusOf(kind);

        // Losing a plate pushes an armored enemy back, but never off screen.
        public float RecoilLimit(float angleDeg) => EdgeDistance(angleDeg);

        public static void Direction(float angleDeg, out float x, out float y)
        {
            float rad = angleDeg * (MathF.PI / 180f);
            x = MathF.Sin(rad);
            y = MathF.Cos(rad);
        }

        // Distance from the hero to the edge of the view along the angle.
        public float EdgeDistance(float angleDeg)
        {
            Direction(angleDeg, out float x, out float y);
            float ax = MathF.Abs(x), ay = MathF.Abs(y);
            float dx = ax > 1e-5f ? halfWidth / ax : float.MaxValue;
            float dy = ay > 1e-5f ? halfHeight / ay : float.MaxValue;
            return MathF.Min(dx, dy);
        }

        // Distance from the hero at which a body of this radius starts to show along the angle.
        public float EntryDistance(float angleDeg, float radius)
        {
            Direction(angleDeg, out float x, out float y);
            float ax = MathF.Abs(x), ay = MathF.Abs(y);
            float dx = ax > 1e-5f ? (halfWidth + radius) / ax : float.MaxValue;
            float dy = ay > 1e-5f ? (halfHeight + radius) / ay : float.MaxValue;
            return MathF.Min(dx, dy);
        }

        // Farthest the boss can be pushed back: fully on screen and clear of the HUD along the top.
        public float BossHoldDistance(float angleDeg)
        {
            return MathF.Max(BossContactDistance + 1f, EdgeDistance(angleDeg) - bossRadius - bossEdgeGap);
        }

        // The boss walks in quickly until it reaches its hold distance, then slowly closes in.
        public float BossSpeed(float angleDeg, float distance, float approachSpeed)
        {
            return distance > BossHoldDistance(angleDeg) ? MathF.Max(approachSpeed, bossEntrySpeed) : approachSpeed;
        }

        // True once any part of a body at this distance is on screen.
        public bool IsVisible(float angleDeg, float distance, float radius)
        {
            Direction(angleDeg, out float x, out float y);
            return MathF.Abs(x * distance) <= halfWidth + radius && MathF.Abs(y * distance) <= halfHeight + radius;
        }
    }
}
