using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumenLeap
{
    /// <summary>v48: winter weapon VFX — a layered blue/cyan brush crescent rebuilt as vertex-coloured mesh ribbons.
    /// It mirrors the reference's curling ink slash (deep blue outer streak, cyan core, ragged tapered ends).</summary>
    public class WinterSlashFx : MonoBehaviour
    {
        public const float Duration = 0.30f;
        private Mesh _mesh;
        private Material _material;
        private MeshRenderer _renderer;
        private float _t = -1f;
        private bool _left;
        private bool _warm;
        private Vector3 _anchorWorld;
        public bool Active => _t >= 0f;
        public bool Warm => _warm;
        public Vector3 AnchorWorld => _anchorWorld;

        public static WinterSlashFx Create(Transform parent, string name, bool left, bool warm = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<WinterSlashFx>();
            fx._left = left;
            fx._warm = warm;
            fx.Build();
            return fx;
        }

        private void Build()
        {
            _mesh = BuildMesh();
            var mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            var shader = Resources.Load<Shader>("Shaders/WinterSlash");
            if (shader == null) shader = Shader.Find("LumenLeap/WinterSlash");
            _material = new Material(shader);
            _material.SetColor("_Color", new Color(1f, 1f, 1f, 0f));
            _material.SetFloat("_Intensity", 1.45f);
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _renderer.sortingOrder = 31;
            transform.localPosition = new Vector3(_left ? -0.03f : 0.03f, 0.03f, -0.72f);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.zero;
            gameObject.SetActive(false);
        }

        public void Begin()
        {
            if (_material == null) return;
            _t = 0f;
            gameObject.SetActive(true);
        }

        /// <summary>v53: the caller passes the live blade-tip world position after posing arm + sword. The crescent is
        /// no longer pinned to the torso; it follows the actual tip each frame (still drawn in front via ZTest Always).</summary>
        public void Tick(float dt, Vector3 tipWorld)
        {
            if (_t < 0f) return;
            _t += dt;
            if (_t >= Duration) { _t = -1f; gameObject.SetActive(false); return; }
            _anchorWorld = tipWorld;
            Apply(_t / Duration);
        }

        public void ResetFx()
        {
            _t = -1f;
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        /// <summary>Deterministic still-frame QA: freeze the effect at normalized phase u while the game clock is paused.</summary>
        public void DevV53SetPhase(float u)
        {
            if (_material == null) return;
            _t = Mathf.Clamp01(u) * Duration;
            gameObject.SetActive(true);
        }

        private void Apply(float u)
        {
            float env = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
            float appear = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.16f));
            float fade = Mathf.Pow(Mathf.Clamp01(env), 0.58f);
            float s = Mathf.Lerp(0.96f, 1.40f, Mathf.SmoothStep(0f, 1f, u));
            transform.localScale = new Vector3(s, s, 1f);
            transform.position = _anchorWorld;
            transform.rotation = Quaternion.Euler(0f, 0f, (_left ? 1f : -1f) * Mathf.Lerp(-24f, 12f, Mathf.SmoothStep(0f, 1f, u)));
            if (_material != null)
            {
                _material.SetColor("_Color", new Color(1f, 1f, 1f, fade));
                _material.SetFloat("_Intensity", Mathf.Lerp(1.0f, 2.1f, appear) * (0.7f + 0.3f * fade));
            }
        }

        private Mesh BuildMesh()
        {
            var verts = new List<Vector3>(); var cols = new List<Color>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            float sign = _left ? 1f : -1f;
            // Outer ink stroke
            AddRibbon(verts, cols, uvs, tris, sign, 1.36f, 0.185f, 128f, 226f, 34,
                _warm ? new Color(0.66f, 0.05f, 0.16f, 0.92f) : new Color(0.03f, 0.12f, 0.66f, 0.92f),
                _warm ? new Color(1f, 0.24f, 0.34f, 0.92f) : new Color(0.07f, 0.34f, 1f, 0.92f), 0.075f, 1.1f);
            // Main crescent — deep blue at the outer rim fading to bright cyan at the cutting edge
            AddRibbon(verts, cols, uvs, tris, sign, 1.14f, 0.43f, 115f, 236f, 40,
                _warm ? new Color(0.86f, 0.09f, 0.20f, 0.96f) : new Color(0.07f, 0.36f, 1f, 0.96f),
                _warm ? new Color(1f, 0.54f, 0.56f, 0.98f) : new Color(0.40f, 0.84f, 1f, 0.98f), 0.10f, 2.6f);
            // Thin white-cyan inner highlight
            AddRibbon(verts, cols, uvs, tris, sign, 0.965f, 0.10f, 126f, 218f, 30,
                _warm ? new Color(1f, 0.42f, 0.48f, 0.96f) : new Color(0.28f, 0.74f, 1f, 0.96f),
                _warm ? new Color(1f, 0.95f, 0.90f, 0.98f) : new Color(0.93f, 0.99f, 1f, 0.98f), 0.045f, 4.4f);
            // Detached slash flecks on the outer rim
            AddRibbon(verts, cols, uvs, tris, sign, 1.55f, 0.055f, 144f, 190f, 12,
                _warm ? new Color(0.88f, 0.15f, 0.26f, 0.78f) : new Color(0.08f, 0.38f, 1f, 0.78f),
                _warm ? new Color(1f, 0.58f, 0.58f, 0.85f) : new Color(0.33f, 0.8f, 1f, 0.85f), 0.10f, 8.7f);
            var m = new Mesh { name = "WinterSlashCrescent_" + (_left ? "L" : "R") };
            m.SetVertices(verts); m.SetColors(cols); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static void AddRibbon(List<Vector3> verts, List<Color> cols, List<Vector2> uvs, List<int> tris,
            float sign, float radius, float thickness, float a0, float a1, int steps, Color edgeColor, Color coreColor, float ragged, float phase)
        {
            int b = verts.Count;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float a = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, t);
                float taper = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI)), 0.62f);
                float jitter = 1f + ragged * 0.03f * (Mathf.Sin(t * 23.4f + phase) * 0.55f + Mathf.Sin(t * 57.0f + phase * 1.7f) * 0.30f);
                float w = thickness * taper * jitter;
                float outer = radius + w * 0.56f, inner = radius - w * 0.44f;
                for (int k = 0; k < 2; k++)
                {
                    float r = k == 0 ? inner : outer;
                    float x = Mathf.Cos(a) * r * sign;
                    float y = Mathf.Sin(a) * r + 0.05f;
                    verts.Add(new Vector3(x, y, 0f));
                    float f = k == 0 ? 0f : 1f;
                    cols.Add(Color.Lerp(coreColor, edgeColor, f));
                    uvs.Add(new Vector2(t, f));
                }
                if (i == 0) continue;
                int p = b + (i - 1) * 2;
                tris.Add(p); tris.Add(p + 2); tris.Add(p + 1);
                tris.Add(p + 1); tris.Add(p + 2); tris.Add(p + 3);
            }
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
