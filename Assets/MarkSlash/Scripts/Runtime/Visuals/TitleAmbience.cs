using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.Visuals
{
    // Enemy outlines drifting slowly behind the title menu, one of each kind, faint.
    // They only move through the empty parts of the screen: each one bounces off the screen's
    // edges, off the menu (every graphic on the open page) and off the others. When the page or
    // the screen changes and one finds itself under the menu, it goes out at once and comes back,
    // fading in, at a free place; while there is no place where it fits, it stays out.
    [DefaultExecutionOrder(100)]
    public class TitleAmbience : MonoBehaviour
    {
        [SerializeField] SpriteRenderer[] drifters;
        [SerializeField] float speed = 0.35f;
        [SerializeField] float alpha = 0.32f;
        [Tooltip("The menu to keep clear of: every graphic shown under it.")]
        [SerializeField] RectTransform menu;
        [Tooltip("Graphics under the menu that may lie under the drifters (soft glows).")]
        [SerializeField] Graphic[] passThrough;
        [Tooltip("Space kept between a drifter's outline and the menu or the screen edge, in world units.")]
        [SerializeField] float margin = 0.15f;
        [SerializeField] float fadeIn = 0.8f;

        const int Tries = 48;

        Drifter[] _items;
        System.Random _rng;
        readonly List<Graphic> _graphics = new List<Graphic>();
        readonly List<Rect> _blocked = new List<Rect>();
        readonly Vector3[] _corners = new Vector3[4];
        Rect _room;

        class Drifter
        {
            public SpriteRenderer body;
            public SpriteRenderer[] renderers;
            public Color[] colors;
            public Vector2 velocity;
            public float spin;
            public float radius;
            public float shown;
            public bool visible;
        }

        public int Count => _items != null ? _items.Length : 0;
        public bool IsShown(int i) => _items != null && _items[i].visible && _items[i].shown > 0f;
        public SpriteRenderer Body(int i) => _items[i].body;

        // The circle a drifter keeps clear of the menu: the whole body sprite at any angle, and
        // its glow out to where it is no longer seen.
        public float Radius(int i) => _items[i].radius;

        void Start()
        {
            if (drifters == null)
                return;
            _rng = new System.Random(11);
            _items = new Drifter[drifters.Length];
            var looks = (EnemyLook[])System.Enum.GetValues(typeof(EnemyLook));
            for (int i = 0; i < drifters.Length; i++)
            {
                var d = drifters[i];
                var item = new Drifter { body = d };
                _items[i] = item;
                if (d == null)
                    continue;
                float a = (float)_rng.NextDouble() * Mathf.PI * 2f;
                item.velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed * (0.5f + (float)_rng.NextDouble());
                item.spin = ((float)_rng.NextDouble() - 0.5f) * 40f;
                var c = NeonPalette.For(looks[i % looks.Length]);
                item.renderers = d.GetComponentsInChildren<SpriteRenderer>();
                item.colors = new Color[item.renderers.Length];
                for (int k = 0; k < item.renderers.Length; k++)
                    item.colors[k] = NeonPalette.WithAlpha(c, item.renderers[k] == d ? alpha : alpha * 0.8f);
                var size = d.sprite != null ? d.sprite.bounds.extents : new Vector3(0.5f, 0.5f);
                item.radius = new Vector2(size.x, size.y).magnitude * Mathf.Abs(d.transform.lossyScale.x);
                // Shown from the start where it already fits; the first frame checks it.
                item.visible = true;
                item.shown = 1f;
                Apply(item);
            }
        }

        // After the menu has moved for this frame (pages, buttons, the logo), before drawing.
        void LateUpdate()
        {
            if (_items == null)
                return;
            Measure();
            float dt = Time.deltaTime;
            for (int i = 0; i < _items.Length; i++)
            {
                var item = _items[i];
                if (item.body == null)
                    continue;
                if (item.visible && !Fits(i, item.body.transform.position, false))
                    Hide(item);
                if (!item.visible && !Place(i))
                    continue;
                Move(i, dt);
                item.shown = fadeIn > 0f ? Mathf.Min(1f, item.shown + dt / fadeIn) : 1f;
                item.body.transform.Rotate(0f, 0f, item.spin * dt);
                Apply(item);
            }
        }

        // The free room (the camera's view) and the rectangles of the menu, in world units.
        void Measure()
        {
            var cam = Camera.main;
            float h = cam != null ? cam.orthographicSize : 8f;
            float w = cam != null ? h * cam.aspect : 4.5f;
            var c = cam != null ? (Vector2)cam.transform.position : Vector2.zero;
            _room = new Rect(c.x - w, c.y - h, w * 2f, h * 2f);

            _blocked.Clear();
            if (menu == null)
                return;
            menu.GetComponentsInChildren(false, _graphics);
            foreach (var g in _graphics)
            {
                if (!g.enabled || (passThrough != null && System.Array.IndexOf(passThrough, g) >= 0))
                    continue;
                g.rectTransform.GetWorldCorners(_corners);
                float xMin = _corners[0].x, xMax = _corners[0].x, yMin = _corners[0].y, yMax = _corners[0].y;
                for (int k = 1; k < 4; k++)
                {
                    xMin = Mathf.Min(xMin, _corners[k].x);
                    xMax = Mathf.Max(xMax, _corners[k].x);
                    yMin = Mathf.Min(yMin, _corners[k].y);
                    yMax = Mathf.Max(yMax, _corners[k].y);
                }
                _blocked.Add(Rect.MinMaxRect(xMin, yMin, xMax, yMax));
            }
        }

        // Clear of the menu, at least half on the screen, and (when asked) clear of the others.
        bool Fits(int index, Vector2 at, bool apartFromOthers)
        {
            float r = _items[index].radius + margin;
            if (!_room.Contains(at))
                return false;
            foreach (var b in _blocked)
            {
                if (Distance(b, at) < r)
                    return false;
            }
            if (apartFromOthers && Touching(index, at) >= 0)
                return false;
            return true;
        }

        int Touching(int index, Vector2 at)
        {
            for (int j = 0; j < _items.Length; j++)
            {
                var other = _items[j];
                if (j == index || other.body == null || !other.visible)
                    continue;
                if (Vector2.Distance(at, other.body.transform.position) < _items[index].radius + other.radius)
                    return j;
            }
            return -1;
        }

        static float Distance(Rect r, Vector2 p)
        {
            float dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax);
            float dy = Mathf.Max(r.yMin - p.y, 0f, p.y - r.yMax);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        static Vector2 Closest(Rect r, Vector2 p) => new Vector2(Mathf.Clamp(p.x, r.xMin, r.xMax), Mathf.Clamp(p.y, r.yMin, r.yMax));

        void Hide(Drifter item)
        {
            item.visible = false;
            item.shown = 0f;
            Apply(item);
        }

        // Looks for a free place; it fades in from there.
        bool Place(int index)
        {
            var item = _items[index];
            for (int t = 0; t < Tries; t++)
            {
                var at = new Vector2(
                    Mathf.Lerp(_room.xMin, _room.xMax, (float)_rng.NextDouble()),
                    Mathf.Lerp(_room.yMin, _room.yMax, (float)_rng.NextDouble()));
                if (!Fits(index, at, true))
                    continue;
                var p = item.body.transform.position;
                item.body.transform.position = new Vector3(at.x, at.y, p.z);
                item.visible = true;
                item.shown = 0f;
                return true;
            }
            return false;
        }

        // A step forward if it stays clear; otherwise it turns away from what it would touch
        // and waits for the next frame where it is.
        void Move(int index, float dt)
        {
            var item = _items[index];
            var from = (Vector2)item.body.transform.position;
            var to = from + item.velocity * dt;
            float r = item.radius + margin;
            bool blocked = false;

            if ((to.x < _room.xMin && item.velocity.x < 0f) || (to.x > _room.xMax && item.velocity.x > 0f))
            {
                item.velocity.x = -item.velocity.x;
                blocked = true;
            }
            if ((to.y < _room.yMin && item.velocity.y < 0f) || (to.y > _room.yMax && item.velocity.y > 0f))
            {
                item.velocity.y = -item.velocity.y;
                blocked = true;
            }
            foreach (var b in _blocked)
            {
                if (Distance(b, to) >= r)
                    continue;
                var q = Closest(b, to);
                var n = to - q;
                if (n.sqrMagnitude < 1e-8f)
                    n = from - Closest(b, from);
                Bounce(item, n);
                blocked = true;
            }
            int other = Touching(index, to);
            if (other >= 0)
            {
                // Two that already touch may still part.
                var at = (Vector2)_items[other].body.transform.position;
                if (Vector2.Distance(to, at) < Vector2.Distance(from, at))
                {
                    Bounce(item, to - at);
                    blocked = true;
                }
            }
            if (blocked)
                return;
            var p = item.body.transform.position;
            item.body.transform.position = new Vector3(to.x, to.y, p.z);
        }

        static void Bounce(Drifter item, Vector2 normal)
        {
            if (normal.sqrMagnitude < 1e-8f)
            {
                item.velocity = -item.velocity;
                return;
            }
            normal.Normalize();
            float along = Vector2.Dot(item.velocity, normal);
            if (along < 0f)
                item.velocity -= 2f * along * normal;
        }

        void Apply(Drifter item)
        {
            if (item.renderers == null)
                return;
            bool on = item.visible && item.shown > 0f;
            for (int k = 0; k < item.renderers.Length; k++)
            {
                var r = item.renderers[k];
                if (r == null)
                    continue;
                r.enabled = on;
                var c = item.colors[k];
                c.a *= item.shown;
                r.color = c;
            }
        }
    }
}
