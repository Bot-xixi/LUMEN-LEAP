using System.Collections.Generic;
using UnityEngine;

namespace LumenLeap
{
    /// <summary>Lightweight pooled sprite particle system for hits, pads and tiles.</summary>
    public class FxManager : MonoBehaviour
    {
        private class P
        {
            public GameObject go;
            public Transform tr;
            public SpriteRenderer sr;
            public Vector3 vel;
            public float gravity;
            public float drag;
            public float life;
            public float maxLife;
            public float scale0;
            public float scale1;
            public float rotSpeed;
            public Color color;
            public bool active;
            public bool stretchY;
        }

        private readonly List<P> _pool = new List<P>();
        private readonly List<P> _active = new List<P>();

        // v2 hit effect: only nine crystal shards (the old ring + flash + burst particles are gone).
        private class Shard
        {
            public GameObject go;
            public Transform tr;
            public SpriteRenderer sr;
            public Vector3 vel;
            public float rot;
            public float vr;
            public float life;
            public float maxLife;
            public float size;
            public Color color;
            public bool active;
        }
        private readonly List<Shard> _shardPool = new List<Shard>();
        private readonly List<Shard> _activeShards = new List<Shard>();
        public int ActiveShardCount => _activeShards.Count;
        private Transform _shardRoot;
        private Transform _root;
        private int _seed = 7;
        private float _lastShardSize;
        public float LastShardSize => _lastShardSize;
        public int ActiveShardCountForQA => _activeShards.Count;

        public void Initialize(Transform parent)
        {
            _root = new GameObject("Fx").transform;
            _root.SetParent(parent, false);
            _shardRoot = new GameObject("Shards").transform;
            _shardRoot.SetParent(parent, false);
        }

        private float Rand() // deterministic xorshift-ish
        {
            _seed = (_seed * 1103515245 + 12345) & 0x7fffffff;
            return (_seed % 10000) / 10000f;
        }

        private P Next()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].active) return _pool[i];
            }
            var go = new GameObject("p");
            go.transform.SetParent(_root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = ArtLib.GlowMat("glow_soft");
            sr.sortingOrder = 32;
            var p = new P { go = go, tr = go.transform, sr = sr };
            _pool.Add(p);
            return p;
        }

        private void Emit(Vector3 pos, string spriteName, Color color, float scale0, float scale1, float life,
            Vector3 vel, float gravity, float drag, float rotSpeed, int order, bool stretchY = false)
        {
            var p = Next();
            p.active = true;
            p.go.SetActive(true);
            p.tr.position = pos;
            p.tr.localScale = new Vector3(scale0, scale0, 1f);
            p.tr.localRotation = Quaternion.Euler(0, 0, rotSpeed == 0 ? 0 : Rand() * 360f);
            p.sr.sprite = ArtLib.Spr(spriteName);
            p.sr.color = color;
            p.sr.sortingOrder = order;
            p.sr.sharedMaterial = ArtLib.GlowMat(spriteName == "spark" ? "spark" : (spriteName == "ring" ? "ring" : "glow_soft"));
            p.vel = vel;
            p.gravity = gravity;
            p.drag = drag;
            p.life = 0f;
            p.maxLife = Mathf.Max(0.03f, life);
            p.scale0 = scale0;
            p.scale1 = scale1;
            p.rotSpeed = rotSpeed;
            p.color = color;
            p.stretchY = stretchY;
            _active.Add(p);
        }

        private void OnDisable()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (_root != null) _root.gameObject.SetActive(true);
        }

        public void ClearAll()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                _active[i].active = false;
                _active[i].go.SetActive(false);
            }
            _active.Clear();
            for (int i = 0; i < _activeShards.Count; i++)
            {
                _activeShards[i].active = false;
                _activeShards[i].go.SetActive(false);
            }
            _activeShards.Clear();
        }

        public void Tick(float dt)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var p = _active[i];
                p.life += dt;
                float u = p.life / p.maxLife;
                if (u >= 1f)
                {
                    p.active = false;
                    p.go.SetActive(false);
                    _active.RemoveAt(i);
                    continue;
                }
                p.vel += Vector3.down * p.gravity * dt;
                if (p.drag > 0f) p.vel *= Mathf.Max(0f, 1f - p.drag * dt);
                p.tr.position += p.vel * dt;
                float sc = Mathf.Lerp(p.scale0, p.scale1, 1f - (1f - u) * (1f - u));
                p.tr.localScale = new Vector3(sc, sc * (p.stretchY ? Mathf.Lerp(1f, 0.4f, u) : 1f), 1f);
                if (p.rotSpeed != 0f) p.tr.Rotate(0, 0, p.rotSpeed * dt);
                var c = p.color;
                c.a *= (1f - u) * (1f - u * 0.3f);
                p.sr.color = c;
            }
            for (int i = _activeShards.Count - 1; i >= 0; i--)
            {
                var s = _activeShards[i];
                s.life -= dt;
                if (s.life <= 0f)
                {
                    s.active = false;
                    s.go.SetActive(false);
                    _activeShards.RemoveAt(i);
                    continue;
                }
                s.vel.y -= 10.5f * dt;
                Vector3 p = s.tr.position;
                p += s.vel * dt;
                if (p.y < 0.04f)
                {
                    p.y = 0.04f;
                    s.vel.y = Mathf.Abs(s.vel.y) * 0.32f;
                    s.vel.x *= 0.72f;
                    s.vel.z *= 0.72f;
                }
                s.tr.position = p;
                s.rot += s.vr * dt;
                s.tr.localRotation = Quaternion.Euler(0f, 0f, s.rot * Mathf.Rad2Deg);
                Color c = s.color;
                c.a = Mathf.Clamp01(s.life / s.maxLife);
                s.sr.color = c;
            }
        }

        private Shard NextShard()
        {
            for (int i = 0; i < _shardPool.Count; i++) if (!_shardPool[i].active) return _shardPool[i];
            var go = new GameObject("shard");
            go.transform.SetParent(_shardRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtLib.Spr("spark");
            sr.sharedMaterial = ArtLib.GlowMat("spark");
            sr.sortingOrder = 34;
            var s = new Shard { go = go, tr = go.transform, sr = sr };
            _shardPool.Add(s);
            return s;
        }

        /// <summary>v2: a hit breaks the crystal into exactly nine rotating shards that scatter, bounce and fade.
        /// v53: larger fragments (0.24–0.46 instead of 0.14–0.30) so the break is readable on the wide gameplay camera.</summary>
        public void SpawnShatter(Vector3 pos, int color, Judgement judge)
        {
            Color col = judge == Judgement.Bad ? Palette.H("#AEB7D6") : (color == 0 ? Palette.Cyan : Palette.Red);
            for (int i = 0; i < 9; i++)
            {
                var s = NextShard();
                s.active = true;
                s.go.SetActive(true);
                s.tr.position = pos;
                float a = Rand() * Mathf.PI * 2f;
                float sp = 2.4f + Rand() * 5.5f;
                s.vel = new Vector3(Mathf.Cos(a) * sp, 1.8f + Rand() * 5.2f, (Rand() - 0.2f) * 3.2f);
                s.rot = Rand() * 6.28f;
                s.vr = (Rand() - 0.5f) * 15f;
                s.life = 0.34f + Rand() * 0.22f;
                s.maxLife = 0.56f;
                s.size = 0.24f + Rand() * 0.22f;
                _lastShardSize = s.size;
                s.color = i % 4 == 0 ? Color.white : col;
                s.tr.localScale = Vector3.one * (s.size * 1.1f);
                s.tr.localRotation = Quaternion.Euler(0f, 0f, s.rot * Mathf.Rad2Deg);
                s.sr.color = s.color;
                _activeShards.Add(s);
            }
        }

        public void SpawnMiss(Vector3 pos)
        {
            for (int i = 0; i < 5; i++)
            {
                float a = Rand() * Mathf.PI * 2f;
                Vector3 v = new Vector3(Mathf.Cos(a) * 1.2f, Mathf.Sin(a) * 0.8f - 0.4f, 0);
                Emit(pos + new Vector3((Rand() - 0.5f) * 0.35f, (Rand() - 0.5f) * 0.35f, 0), "glow_soft",
                    new Color(0.62f, 0.68f, 0.86f, 0.55f), 0.55f, 0.05f, 0.30f, v, -1.2f, 2f, 0, 28);
            }
        }

        public void SpawnLand(Vector3 pos)
        {
            Emit(pos + Vector3.up * 0.08f, "ring", new Color(0.58f, 0.9f, 1f, 0.65f), 0.4f, 1.5f, 0.25f, Vector3.zero, 0, 0, 0, 29);
            for (int i = 0; i < 6; i++)
            {
                float sgn = i % 2 == 0 ? -1f : 1f;
                Emit(pos + new Vector3(sgn * 0.2f, 0.08f, 0), "glow_soft", new Color(0.55f, 0.85f, 1f, 0.45f),
                    0.25f, 0.05f, 0.26f, new Vector3(sgn * Mathf.Lerp(1.0f, 2.4f, Rand()), 0.8f, 0), 1.5f, 1f, 0, 28);
            }
        }

        public void SpawnPad(Vector3 pos)
        {
            Emit(pos + Vector3.up * 0.25f, "ring", new Color(1f, 0.84f, 0.38f, 0.9f), 0.5f, 2.0f, 0.32f, Vector3.zero, 0, 0, 0, 30);
            for (int i = 0; i < 10; i++)
            {
                float sgn = i % 2 == 0 ? -1f : 1f;
                Emit(pos + new Vector3(sgn * 0.65f * Rand(), 0.1f, (Rand() - 0.5f) * 1.2f), "spark", new Color(1f, 0.85f, 0.42f, 0.95f),
                    0.28f, 0.05f, Mathf.Lerp(0.35f, 0.55f, Rand()), new Vector3(sgn * 0.5f, Mathf.Lerp(6f, 11f, Rand()), 0f), 8f, 0.8f, 160f, 32);
            }
        }

        public void SpawnJumpDust(Vector3 pos)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = Rand() * Mathf.PI * 2f;
                Emit(pos + new Vector3(Mathf.Cos(a) * 0.5f, 0.08f, Mathf.Sin(a) * 0.5f), "glow_soft",
                    new Color(1f, 0.78f, 0.4f, 0.5f), 0.4f, 0.05f, 0.32f, new Vector3(Mathf.Cos(a) * 2.2f, 0.6f, Mathf.Abs(Mathf.Sin(a)) * 1.2f), 2f, 2.5f, 0, 28);
            }
        }

        public void SpawnTilePoof(Vector3 pos, bool up, Color color)
        {
            for (int i = 0; i < 5; i++)
            {
                float sgn = i % 2 == 0 ? -1f : 1f;
                Emit(pos + new Vector3(sgn * 0.6f * Rand(), 0.1f, (Rand() - 0.5f) * 1.4f), "glow_soft",
                    new Color(color.r, color.g, color.b, 0.44f), 0.35f, 0.05f, 0.36f, new Vector3(sgn * 0.4f, (up ? 2.2f : -1.2f), 0.2f), up ? 2f : 6f, 1.4f, 0, 20);
            }
        }

        public void SpawnFinishConfetti(Vector3 pos)
        {
            Color[] cols = { Palette.Cyan, Palette.Pink, Palette.Gold, Palette.Blue, Palette.Text };
            for (int i = 0; i < 30; i++)
            {
                float a = Rand() * Mathf.PI * 2f;
                float sp = Mathf.Lerp(3f, 11f, Rand());
                Color c = cols[i % cols.Length];
                Emit(pos + new Vector3((Rand() - 0.5f) * 5f, Rand() * 3f, (Rand() - 0.5f) * 1.5f), i % 4 == 0 ? "spark" : "glow_soft",
                    new Color(c.r, c.g, c.b, 0.95f), Mathf.Lerp(0.2f, 0.48f, Rand()), 0.05f, Mathf.Lerp(0.7f, 1.4f, Rand()),
                    new Vector3(Mathf.Cos(a) * sp, Mathf.Sin(a) * sp + 4f, 1f), 9f, 0.8f, Rand() * 300f - 150f, 35);
            }
        }
    }
}
