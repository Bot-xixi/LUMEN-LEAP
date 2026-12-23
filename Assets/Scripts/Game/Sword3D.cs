using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumenLeap
{
    /// <summary>v36: a real 3D emissive sword mesh with a faceted prism blade, guard/grip and additive glow + trail.
    /// PlayerAvatar positions the root at the hand bone and drives its local rotation for the slash animation.</summary>
    public class Sword3D : MonoBehaviour
    {
        public const float BladeLength = 2.25f;
        private static Mesh _bladeMesh;
        private static Mesh _winterBladeMesh;
        private bool _winterStyle;
        public bool IsWinterStyle => _winterStyle;
        private Material _coreMat;
        private Material _haloMat;
        private Material _gripMat;
        private Material _guardMat;
        private Material _gemMat;
        private TrailRenderer _trail;
        private GameObject _halo;

        public static Sword3D Create(Transform parent, string name, Color tint, bool winterStyle = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<Sword3D>();
            s.Build(tint, winterStyle);
            return s;
        }

        private void Build(Color tint, bool winterStyle)
        {
            _winterStyle = winterStyle;
            if (winterStyle) { BuildWinter(tint); return; }
            if (_bladeMesh == null) _bladeMesh = BuildBladeMesh();
            var core = new GameObject("Blade3D");
            core.transform.SetParent(transform, false);
            core.AddComponent<MeshFilter>().sharedMesh = _bladeMesh;
            var mr = core.AddComponent<MeshRenderer>();
            var shader = Resources.Load<Shader>("Shaders/Blade3D");
            if (shader == null) shader = Shader.Find("LumenLeap/Blade3D");
            _coreMat = new Material(shader);
            _coreMat.SetColor("_Color", Color.Lerp(tint, Color.white, 0.58f));
            _coreMat.SetColor("_Emission", tint);
            _coreMat.SetFloat("_Boost", 1.35f);
            mr.sharedMaterial = _coreMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var glowShader = Resources.Load<Shader>("Shaders/Glow");
            if (glowShader != null)
            {
                _halo = new GameObject("BladeHalo3D");
                _halo.transform.SetParent(transform, false);
                _halo.transform.localScale = new Vector3(1.62f, 1.012f, 1.62f);
                _halo.AddComponent<MeshFilter>().sharedMesh = _bladeMesh;
                var gr = _halo.AddComponent<MeshRenderer>();
                var gm = new Material(glowShader);
                _haloMat = gm;
                gm.mainTexture = Texture2D.whiteTexture;
                gm.SetColor("_Color", new Color(tint.r, tint.g, tint.b, 0.30f));
                gm.SetFloat("_Intensity", 1.25f);
                gm.renderQueue = 3008;
                gr.sharedMaterial = gm;
                gr.shadowCastingMode = ShadowCastingMode.Off;
                gr.receiveShadows = false;
                gr.lightProbeUsage = LightProbeUsage.Off;
                gr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            _gripMat = ArtLib.MakeStandard(new Color(0.055f, 0.075f, 0.15f), Color.Lerp(tint, Color.black, 0.62f), 0.2f, 0.58f, 0.65f);
            _guardMat = ArtLib.MakeStandard(new Color(0.09f, 0.11f, 0.18f), Color.Lerp(tint, Color.black, 0.32f), 0.25f, 0.65f, 1.25f);
            ArtLib.Cube(transform, "Grip", _gripMat, new Vector3(0f, -0.11f, 0f), new Vector3(0.115f, 0.29f, 0.105f), Quaternion.identity);
            ArtLib.Cube(transform, "Pommel", _gripMat, new Vector3(0f, -0.265f, 0f), new Vector3(0.19f, 0.07f, 0.16f), Quaternion.identity);
            ArtLib.Cube(transform, "Guard", _guardMat, new Vector3(0f, 0.065f, 0f), new Vector3(0.35f, 0.065f, 0.19f), Quaternion.identity);
            ArtLib.Cube(transform, "Emitter", _guardMat, new Vector3(0f, 0.115f, 0f), new Vector3(0.23f, 0.095f, 0.13f), Quaternion.identity);

            var tip = new GameObject("TrailTip");
            tip.transform.SetParent(transform, false);
            tip.transform.localPosition = new Vector3(0f, BladeLength * 0.985f, 0f);
            _trail = tip.AddComponent<TrailRenderer>();
            _trail.time = 0.27f;
            _trail.startWidth = 0.50f;
            _trail.endWidth = 0f;
            _trail.minVertexDistance = 0.025f;
            _trail.alignment = LineAlignment.View;
            _trail.textureMode = LineTextureMode.Stretch;
            _trail.numCapVertices = 4;
            _trail.sharedMaterial = ArtLib.GlowMat("glow_soft");
            _trail.sortingOrder = 28;
            _trail.shadowCastingMode = ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.emitting = false;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.Lerp(tint, Color.white, 0.60f), 0f), new GradientColorKey(tint, 0.35f), new GradientColorKey(tint, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.55f, 0.4f), new GradientAlphaKey(0f, 1f) });
            _trail.colorGradient = g;
        }

        private static void NoShadow(MeshRenderer mr)
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>v48 winter skin: slender curved ice-katana with gold petals around a blue gem, navy wrapped grip,
        /// gold pommel, small tassel and jagged frost shards. Both hands use the blue reference weapon (left slightly lighter).</summary>
        private void BuildWinter(Color tint)
        {
            if (_winterBladeMesh == null) _winterBladeMesh = BuildWinterBladeMesh();
            var core = new GameObject("WinterIceBlade");
            core.transform.SetParent(transform, false);
            core.AddComponent<MeshFilter>().sharedMesh = _winterBladeMesh;
            var cmr = core.AddComponent<MeshRenderer>();
            var shader = Resources.Load<Shader>("Shaders/Blade3D");
            if (shader == null) shader = Shader.Find("LumenLeap/Blade3D");
            _coreMat = new Material(shader);
            _coreMat.SetColor("_Color", Color.Lerp(tint, Color.white, 0.64f));
            _coreMat.SetColor("_Emission", tint);
            _coreMat.SetFloat("_Boost", 1.55f);
            cmr.sharedMaterial = _coreMat;
            NoShadow(cmr);

            var glowShader = Resources.Load<Shader>("Shaders/Glow");
            if (glowShader != null)
            {
                _halo = new GameObject("WinterFrostAura");
                _halo.transform.SetParent(transform, false);
                _halo.transform.localScale = new Vector3(1.72f, 1.015f, 1.9f);
                _halo.AddComponent<MeshFilter>().sharedMesh = _winterBladeMesh;
                var gr = _halo.AddComponent<MeshRenderer>();
                _haloMat = new Material(glowShader);
                _haloMat.mainTexture = Texture2D.whiteTexture;
                _haloMat.SetColor("_Color", new Color(0.20f, 0.58f, 1f, 0.28f));
                _haloMat.SetFloat("_Intensity", 1.45f);
                _haloMat.renderQueue = 3008;
                gr.sharedMaterial = _haloMat; NoShadow(gr);
            }

            _gripMat = ArtLib.MakeStandard(new Color(0.030f, 0.052f, 0.15f), new Color(0.05f, 0.15f, 0.44f), 0.2f, 0.6f, 0.65f);
            _guardMat = ArtLib.MakeStandard(new Color(0.46f, 0.29f, 0.07f), new Color(1f, 0.66f, 0.20f), 0.25f, 0.62f, 1.5f);
            _gemMat = ArtLib.MakeStandard(new Color(0.10f, 0.35f, 0.72f), new Color(0.32f, 0.84f, 1f), 0.1f, 0.82f, 2.15f);
            Quaternion d45 = Quaternion.Euler(0f, 0f, 45f);
            // Navy grip with gold collars and ice-blue inlays (front and back so both camera sides read identically).
            ArtLib.Cube(transform, "WinterGrip", _gripMat, new Vector3(0f, -0.12f, 0f), new Vector3(0.108f, 0.44f, 0.10f), Quaternion.identity);
            ArtLib.Cube(transform, "WinterPommel", _guardMat, new Vector3(0f, -0.365f, 0f), new Vector3(0.17f, 0.07f, 0.14f), Quaternion.identity);
            ArtLib.Cube(transform, "WinterGripCollar", _guardMat, new Vector3(0f, 0.085f, 0f), new Vector3(0.16f, 0.045f, 0.135f), Quaternion.identity);
            for (int i = 0; i < 3; i++)
            {
                float gy = -0.27f + i * 0.105f;
                ArtLib.Cube(transform, "WinterGripWrap" + i, _guardMat, new Vector3(0f, gy, 0f), new Vector3(0.125f, 0.018f, 0.125f), Quaternion.identity);
                ArtLib.Cube(transform, "WinterGripGemF" + i, _gemMat, new Vector3(0f, gy + 0.045f, -0.056f), new Vector3(0.048f, 0.068f, 0.022f), d45);
                ArtLib.Cube(transform, "WinterGripGemB" + i, _gemMat, new Vector3(0f, gy + 0.045f, 0.056f), new Vector3(0.048f, 0.068f, 0.022f), d45);
            }
            // Ornate gold five-petal guard with a central sapphire lozenge.
            ArtLib.Cube(transform, "WinterGuardCore", _guardMat, new Vector3(0f, 0.075f, 0f), new Vector3(0.27f, 0.27f, 0.125f), d45);
            ArtLib.Cube(transform, "WinterGuardWingL", _guardMat, new Vector3(-0.205f, 0.078f, 0f), new Vector3(0.19f, 0.105f, 0.115f), Quaternion.Euler(0f, 0f, 22f));
            ArtLib.Cube(transform, "WinterGuardWingR", _guardMat, new Vector3(0.205f, 0.078f, 0f), new Vector3(0.19f, 0.105f, 0.115f), Quaternion.Euler(0f, 0f, -22f));
            ArtLib.Cube(transform, "WinterGuardGemF", _gemMat, new Vector3(0f, 0.078f, -0.080f), new Vector3(0.126f, 0.126f, 0.042f), d45);
            ArtLib.Cube(transform, "WinterGuardGemB", _gemMat, new Vector3(0f, 0.078f, 0.080f), new Vector3(0.126f, 0.126f, 0.042f), d45);
            ArtLib.Cube(transform, "WinterEmitter", _guardMat, new Vector3(0f, 0.143f, 0f), new Vector3(0.19f, 0.06f, 0.115f), Quaternion.identity);
            // Short blue tassel hanging from the pommel.
            ArtLib.Cube(transform, "WinterTasselCord", _guardMat, new Vector3(0.102f, -0.285f, 0f), new Vector3(0.023f, 0.26f, 0.025f), Quaternion.Euler(0f, 0f, -11f));
            ArtLib.Cube(transform, "WinterTasselCollar", _guardMat, new Vector3(0.124f, -0.37f, 0f), new Vector3(0.072f, 0.045f, 0.065f), Quaternion.identity);
            ArtLib.Cube(transform, "WinterTassel", _gemMat, new Vector3(0.137f, -0.475f, 0f), new Vector3(0.065f, 0.20f, 0.055f), Quaternion.Euler(0f, 0f, -11f));
            // Frost fangs riding the blade edges (clear crystal blue, like the reference's flame tongues).
            float[] sy = { 0.46f, 0.68f, 0.93f, 1.19f, 1.46f, 1.73f, 1.95f };
            float[] sx = { -0.105f, 0.115f, -0.12f, 0.125f, -0.115f, 0.10f, -0.065f };
            float[] sl = { 0.20f, 0.27f, 0.24f, 0.30f, 0.27f, 0.22f, 0.16f };
            float[] sr = { -24f, 22f, -25f, 24f, -25f, 22f, -18f };
            for (int i = 0; i < sy.Length; i++)
                ArtLib.Cube(transform, "WinterFrostFang" + i, _gemMat, new Vector3(sx[i], sy[i], 0f), new Vector3(0.038f, sl[i], 0.035f), Quaternion.Euler(0f, 0f, sr[i]));

            var tip = new GameObject("WinterTrailTip");
            tip.transform.SetParent(transform, false);
            tip.transform.localPosition = new Vector3(-0.105f, BladeLength * 0.995f, 0f);
            _trail = tip.AddComponent<TrailRenderer>();
            _trail.time = 0.32f; _trail.startWidth = 0.63f; _trail.endWidth = 0f; _trail.minVertexDistance = 0.025f;
            _trail.alignment = LineAlignment.View; _trail.textureMode = LineTextureMode.Stretch; _trail.numCapVertices = 4;
            _trail.sharedMaterial = ArtLib.GlowMat("glow_soft"); _trail.sortingOrder = 28; NoShadowTrail(_trail);
            _trail.emitting = false;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.85f, 0.98f, 1f), 0f), new GradientColorKey(new Color(0.23f, 0.66f, 1f), 0.38f), new GradientColorKey(new Color(0.08f, 0.25f, 0.9f), 1f) },
                      new[] { new GradientAlphaKey(0.98f, 0f), new GradientAlphaKey(0.62f, 0.4f), new GradientAlphaKey(0f, 1f) });
            _trail.colorGradient = g;
        }

        private static void NoShadowTrail(TrailRenderer tr)
        {
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
        }

        public void SetEnergy(float drive)
        {
            if (_coreMat != null) _coreMat.SetFloat("_Boost", 1.35f + Mathf.Clamp01(drive) * 1.1f);
            if (_trail != null) _trail.startWidth = (_winterStyle ? 0.63f : 0.50f) + Mathf.Clamp01(drive) * 0.30f;
        }

        public void BeginSlash()
        {
            if (_trail == null) return;
            _trail.Clear();
            _trail.emitting = true;
        }

        public void SetTrail(bool on)
        {
            if (_trail != null) _trail.emitting = on;
        }

        public void ResetSlash()
        {
            if (_trail != null) { _trail.emitting = false; _trail.Clear(); }
        }

        public bool TrailEmitting => _trail != null && _trail.emitting;

        private void OnDestroy()
        {
            if (_coreMat != null) Destroy(_coreMat);
            if (_haloMat != null) Destroy(_haloMat);
            if (_gripMat != null) Destroy(_gripMat);
            if (_guardMat != null) Destroy(_guardMat);
            if (_gemMat != null) Destroy(_gemMat);
        }

        private static Mesh BuildWinterBladeMesh()
        {
            // Slim curved katana silhouette: broad frost shoulder, long leaf-like taper, slight backward sweep.
            float[] ts = { 0f, 0.06f, 0.18f, 0.36f, 0.55f, 0.72f, 0.87f, 0.96f, 1f };
            float[] ws = { 0.050f, 0.090f, 0.130f, 0.150f, 0.140f, 0.115f, 0.080f, 0.043f, 0.004f };
            float[] ds = { 0.024f, 0.040f, 0.048f, 0.050f, 0.045f, 0.036f, 0.026f, 0.014f, 0.002f };
            var verts = new List<Vector3>();
            for (int i = 0; i < ts.Length; i++)
            {
                float t = ts[i], y = 0.14f + t * (BladeLength - 0.14f);
                float cx = -0.115f * t * t;
                verts.Add(new Vector3(cx - ws[i], y, 0f));
                verts.Add(new Vector3(cx, y, ds[i]));
                verts.Add(new Vector3(cx + ws[i], y, 0f));
                verts.Add(new Vector3(cx, y, -ds[i]));
            }
            var tris = new List<int>();
            for (int i = 0; i < ts.Length - 1; i++)
                for (int s = 0; s < 4; s++)
                {
                    int a = i * 4 + s, b = i * 4 + (s + 1) % 4, c = (i + 1) * 4 + s, d = (i + 1) * 4 + (s + 1) % 4;
                    tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
                }
            var m = new Mesh { name = "Sword3D_WinterBladeMesh" };
            m.SetVertices(verts); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildBladeMesh()
        {
            // Tapered diamond-section prism: real 3D thickness with a bright camera-facing ridge and dark facets.
            // v37: constant-width lightsaber silhouette; only the emitter shoulder and the tiny rounded tip taper.
            float[] ys = { 0.14f, 0.28f, 0.82f, 1.55f, 2.08f, 2.25f };
            float[] ws = { 0.075f, 0.125f, 0.125f, 0.125f, 0.125f, 0.018f };
            float[] ds = { 0.050f, 0.075f, 0.075f, 0.075f, 0.075f, 0.010f };
            var verts = new List<Vector3>();
            for (int i = 0; i < ys.Length; i++)
            {
                verts.Add(new Vector3(ws[i], ys[i], 0f));
                verts.Add(new Vector3(0f, ys[i], ds[i]));
                verts.Add(new Vector3(-ws[i], ys[i], 0f));
                verts.Add(new Vector3(0f, ys[i], -ds[i]));
            }
            var tris = new List<int>();
            for (int i = 0; i < ys.Length - 1; i++)
            {
                for (int s = 0; s < 4; s++)
                {
                    int a = i * 4 + s, b = i * 4 + (s + 1) % 4;
                    int c = (i + 1) * 4 + s, d = (i + 1) * 4 + (s + 1) % 4;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }
            var m = new Mesh { name = "Sword3D_BladeMesh" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
