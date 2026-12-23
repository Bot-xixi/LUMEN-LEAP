using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumenLeap
{
    /// <summary>v48/v55: winter weapon VFX — layered blue/cyan vertex-coloured mesh ribbons.
    /// v55 replaces the face-on semicircular crescent with a tapered, straight slash streak. Its long axis follows
    /// the actual 3D swing's rear-camera diagonal and its leading/glowing region stays centered on the live sword tip.
    /// The old crescent read as a flat 2D half-circle even when the arm moved through depth; this ribbon lies along
    /// the screen projection of the real 3D sweep plane.</summary>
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
        public Vector3 StreakAxisWorld => transform.right;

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
            // v55: rear-view diagonal of the real 3D swing plane. Left blue sweeps down-left (upper-right to
            // lower-left), right red sweeps down-right. The ribbon is perpendicular to the view and is aligned
            // to the sweep chord, so its long axis is always the straight slash trajectory, not an arc.
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 dir = (cam.transform.right * (_left ? -1f : 1f) * 0.70f - cam.transform.up * 0.714f).normalized;
                Vector3 zAxis = -cam.transform.forward;
                Vector3 yAxis = Vector3.Cross(zAxis, dir).normalized;
                transform.rotation = Quaternion.LookRotation(zAxis, yAxis);
            }
            else transform.rotation = Quaternion.Euler(0f, 0f, _left ? 45f : -45f);
            if (_material != null)
            {
                _material.SetColor("_Color", new Color(1f, 1f, 1f, fade));
                _material.SetFloat("_Intensity", Mathf.Lerp(1.0f, 2.1f, appear) * (0.7f + 0.3f * fade));
            }
        }

        private Mesh BuildMesh()
        {
            var verts = new List<Vector3>(); var cols = new List<Color>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            Color deep = _warm ? new Color(0.66f, 0.04f, 0.15f, 0.72f) : new Color(0.03f, 0.12f, 0.68f, 0.72f);
            Color mid = _warm ? new Color(1f, 0.18f, 0.27f, 0.94f) : new Color(0.07f, 0.38f, 1f, 0.94f);
            Color bright = _warm ? new Color(1f, 0.68f, 0.65f, 0.98f) : new Color(0.55f, 0.90f, 1f, 0.98f);
            Color hot = _warm ? new Color(1f, 0.96f, 0.90f, 1f) : new Color(0.94f, 0.99f, 1f, 1f);
            // Long straight afterimage, with a hotter narrow core. Each pass is tapered to a point at both ends.
            AddStreak(verts, cols, uvs, tris, 0f, 0f, 1.32f, 0.245f, 1.05f, deep, mid, 0.16f, 1.1f);
            AddStreak(verts, cols, uvs, tris, 0f, 0f, 1.24f, 0.105f, 0.82f, mid, bright, 0.08f, 2.6f);
            AddStreak(verts, cols, uvs, tris, 0f, 0f, 1.06f, 0.032f, 0.68f, bright, hot, 0.035f, 4.4f);
            // Two fine parallel tail sparks keep the slash energy without bending the silhouette into a crescent.
            AddStreak(verts, cols, uvs, tris, 0.04f, -0.19f, 0.47f, 0.024f, 0.86f, deep, bright, 0.03f, 8.1f);
            AddStreak(verts, cols, uvs, tris, -0.10f, 0.20f, 0.34f, 0.022f, 0.86f, deep, bright, 0.03f, 5.3f);
            var m = new Mesh { name = "WinterSlashStreak_" + (_left ? "L" : "R") };
            m.SetVertices(verts); m.SetColors(cols); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static void AddStreak(List<Vector3> verts, List<Color> cols, List<Vector2> uvs, List<int> tris,
            float centerX, float centerY, float halfLength, float halfWidth, float taperPower,
            Color edgeColor, Color coreColor, float ragged, float phase)
        {
            int b = verts.Count;
            const int steps = 44;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float taper = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI)), taperPower);
                float jitter = 1f + ragged * 0.6f * (Mathf.Sin(t * 31.4f + phase) * 0.62f + Mathf.Sin(t * 73f + phase * 1.7f) * 0.25f);
                float w = Mathf.Max(0.0005f, halfWidth * taper * jitter);
                float x = centerX + Mathf.Lerp(-halfLength, halfLength, t);
                for (int k = -1; k <= 1; k++)
                {
                    verts.Add(new Vector3(x, centerY + k * w, 0f));
                    cols.Add(k == 0 ? coreColor : Color.Lerp(coreColor, edgeColor, 0.86f));
                    uvs.Add(new Vector2(t, k == 0 ? 0.5f : (k < 0 ? 0f : 1f)));
                }
                if (i == 0) continue;
                int p = b + (i - 1) * 3;
                for (int k = 0; k < 2; k++)
                {
                    tris.Add(p + k); tris.Add(p + 3 + k); tris.Add(p + 1 + k);
                    tris.Add(p + 1 + k); tris.Add(p + 3 + k); tris.Add(p + 4 + k);
                }
            }
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
