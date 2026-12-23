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
        private static Mesh _winterBladeMesh, _winterRidgeMesh, _winterShardMesh;
        private bool _winterStyle;
        public bool IsWinterStyle => _winterStyle;
        public Color Tint { get; private set; }
        private Material _coreMat;
        private Material _haloMat;
        private Material _gripMat;
        private Material _guardMat;
        private Material _gemMat, _ridgeMat;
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
            Tint = tint;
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

        /// <summary>v50 winter skin: a slim curved crystal katana in paired blue (left) / red (right) colours.
        /// Raised bright ridge, gem/orb lozenges, gold petal guard, navy wrapped grip, short tinted tassel and slim
        /// leaf-shaped frost shards along the cutting edge. The reference's chunky silver/gold block is intentionally
        /// kept narrow so it matches the original light-saber's visual weight.</summary>
        private void BuildWinter(Color tint)
        {
            if (_winterBladeMesh == null) _winterBladeMesh = BuildWinterBladeMesh(false);
            if (_winterRidgeMesh == null) _winterRidgeMesh = BuildWinterBladeMesh(true);
            if (_winterShardMesh == null) _winterShardMesh = BuildWinterShardMesh();
            bool warm = tint.r > tint.g;
            Color accent = warm ? new Color(1f, 0.25f, 0.36f) : new Color(0.24f, 0.68f, 1f);
            var core = new GameObject("WinterIceBlade");
            core.transform.SetParent(transform, false);
            core.AddComponent<MeshFilter>().sharedMesh = _winterBladeMesh;
            var cmr = core.AddComponent<MeshRenderer>();
            var shader = Resources.Load<Shader>("Shaders/Blade3D");
            if (shader == null) shader = Shader.Find("LumenLeap/Blade3D");
            _coreMat = new Material(shader);
            _coreMat.SetColor("_Color", Color.Lerp(tint, Color.white, 0.24f));
            _coreMat.SetColor("_Emission", tint);
            _coreMat.SetFloat("_Boost", 1.32f);
            cmr.sharedMaterial = _coreMat; NoShadow(cmr);

            // A fine raised ridge runs down the centre of both faces: the reference blade has a bright blue-white
            // crystalline spine inside a deeper saturated edge. It is a real mesh, not a pixel outline.
            var ridge = new GameObject("WinterCrystalRidge");
            ridge.transform.SetParent(transform, false);
            ridge.AddComponent<MeshFilter>().sharedMesh = _winterRidgeMesh;
            var rmr = ridge.AddComponent<MeshRenderer>();
            _ridgeMat = new Material(shader);
            _ridgeMat.SetColor("_Color", Color.Lerp(tint, Color.white, 0.82f));
            _ridgeMat.SetColor("_Emission", Color.Lerp(tint, Color.white, 0.28f));
            _ridgeMat.SetFloat("_Boost", 1.52f);
            rmr.sharedMaterial = _ridgeMat; NoShadow(rmr);

            var glowShader = Resources.Load<Shader>("Shaders/Glow");
            if (glowShader != null)
            {
                _halo = new GameObject("WinterFrostAura");
                _halo.transform.SetParent(transform, false);
                _halo.transform.localScale = new Vector3(1.56f, 1.012f, 1.6f);
                _halo.AddComponent<MeshFilter>().sharedMesh = _winterBladeMesh;
                var gr = _halo.AddComponent<MeshRenderer>();
                _haloMat = new Material(glowShader);
                _haloMat.mainTexture = Texture2D.whiteTexture;
                _haloMat.SetColor("_Color", new Color(accent.r, accent.g, accent.b, 0.23f));
                _haloMat.SetFloat("_Intensity", 1.25f);
                _haloMat.renderQueue = 3008;
                gr.sharedMaterial = _haloMat; NoShadow(gr);
            }

            _gripMat = ArtLib.MakeStandard(new Color(0.03f, 0.045f, 0.135f), Color.Lerp(tint, Color.black, 0.72f), 0.2f, 0.58f, 0.62f);
            _guardMat = ArtLib.MakeStandard(new Color(0.46f, 0.29f, 0.07f), new Color(1f, 0.66f, 0.20f), 0.25f, 0.62f, 1.5f);
            _gemMat = ArtLib.MakeStandard(new Color(tint.r * 0.38f, tint.g * 0.50f, tint.b * 0.76f), Color.Lerp(tint, Color.white, 0.08f), 0.1f, 0.82f, 2.0f);
            Quaternion d45 = Quaternion.Euler(0f, 0f, 45f);
            // Long navy wrapped grip with gold collars, slim gold rings and faceted coloured inlays.
            ArtLib.Cube(transform, "WinterGrip", _gripMat, new Vector3(0f, -0.125f, 0f), new Vector3(0.098f, 0.47f, 0.088f), Quaternion.identity);
            ArtLib.Cube(transform, "WinterPommel", _guardMat, new Vector3(0f, -0.38f, 0f), new Vector3(0.158f, 0.068f, 0.13f), Quaternion.identity);
            ArtLib.Cube(transform, "WinterGripCollar", _guardMat, new Vector3(0f, 0.092f, 0f), new Vector3(0.15f, 0.042f, 0.125f), Quaternion.identity);
            for (int i = 0; i < 3; i++)
            {
                float gy = -0.277f + i * 0.108f;
                ArtLib.Cube(transform, "WinterGripWrap" + i, _guardMat, new Vector3(0f, gy, 0f), new Vector3(0.116f, 0.016f, 0.116f), Quaternion.identity);
                ArtLib.Cube(transform, "WinterGripGemF" + i, _gemMat, new Vector3(0f, gy + 0.045f, -0.051f), new Vector3(0.043f, 0.060f, 0.020f), d45);
                ArtLib.Cube(transform, "WinterGripGemB" + i, _gemMat, new Vector3(0f, gy + 0.045f, 0.051f), new Vector3(0.043f, 0.060f, 0.020f), d45);
            }
            // Petal-shaped gold guard: central diamond, swept outer wings, gem studs and a fine raised rim.
            ArtLib.Cube(transform, "WinterGuardCore", _guardMat, new Vector3(0f, 0.079f, 0f), new Vector3(0.27f, 0.27f, 0.122f), d45);
            ArtLib.Cube(transform, "WinterGuardWingL", _guardMat, new Vector3(-0.195f, 0.079f, 0f), new Vector3(0.19f, 0.095f, 0.112f), Quaternion.Euler(0f, 0f, 24f));
            ArtLib.Cube(transform, "WinterGuardWingR", _guardMat, new Vector3(0.195f, 0.079f, 0f), new Vector3(0.19f, 0.095f, 0.112f), Quaternion.Euler(0f, 0f, -24f));
            ArtLib.Cube(transform, "WinterGuardWingTipL", _gemMat, new Vector3(-0.262f, 0.084f, 0f), new Vector3(0.058f, 0.058f, 0.126f), d45);
            ArtLib.Cube(transform, "WinterGuardWingTipR", _gemMat, new Vector3(0.262f, 0.084f, 0f), new Vector3(0.058f, 0.058f, 0.126f), d45);
            ArtLib.Cube(transform, "WinterGuardGemF", _gemMat, new Vector3(0f, 0.080f, -0.078f), new Vector3(0.128f, 0.128f, 0.042f), d45);
            ArtLib.Cube(transform, "WinterGuardGemB", _gemMat, new Vector3(0f, 0.080f, 0.078f), new Vector3(0.128f, 0.128f, 0.042f), d45);
            ArtLib.Cube(transform, "WinterGuardJewelF", _gemMat, new Vector3(0f, 0.080f, -0.100f), new Vector3(0.048f, 0.076f, 0.020f), d45);
            ArtLib.Cube(transform, "WinterGuardJewelB", _gemMat, new Vector3(0f, 0.080f, 0.100f), new Vector3(0.048f, 0.076f, 0.020f), d45);
            ArtLib.Cube(transform, "WinterEmitter", _guardMat, new Vector3(0f, 0.145f, 0f), new Vector3(0.172f, 0.058f, 0.105f), Quaternion.identity);
            ArtLib.Cube(transform, "WinterEmitterRim", _gemMat, new Vector3(0f, 0.174f, 0f), new Vector3(0.12f, 0.026f, 0.095f), Quaternion.identity);
            // Short tinted tassel hanging from the pommel.
            ArtLib.Cube(transform, "WinterTasselCord", _guardMat, new Vector3(0.098f, -0.295f, 0f), new Vector3(0.020f, 0.26f, 0.022f), Quaternion.Euler(0f, 0f, -11f));
            ArtLib.Cube(transform, "WinterTasselCollar", _guardMat, new Vector3(0.12f, -0.382f, 0f), new Vector3(0.066f, 0.040f, 0.060f), Quaternion.identity);
            ArtLib.Cube(transform, "WinterTassel", _gemMat, new Vector3(0.132f, -0.486f, 0f), new Vector3(0.054f, 0.20f, 0.050f), Quaternion.Euler(0f, 0f, -11f));

            // Slim tapered crystal shards riding both cutting edges — they read as flame tongues at gameplay distance.
            float[] st = { 0.09f, 0.17f, 0.28f, 0.39f, 0.50f, 0.61f, 0.71f, 0.80f, 0.88f, 0.94f };
            float[] sw = { 0.064f, 0.071f, 0.070f, 0.066f, 0.059f, 0.052f, 0.044f, 0.036f, 0.027f, 0.019f };
            float[] sl = { 0.155f, 0.175f, 0.205f, 0.235f, 0.25f, 0.23f, 0.20f, 0.165f, 0.13f, 0.10f };
            for (int i = 0; i < st.Length; i++)
            {
                int side = (i & 1) == 0 ? -1 : 1;
                float t = st[i], cx = -0.095f * t * t, xx = cx + side * sw[i] * 0.90f;
                float yy = 0.14f + t * (BladeLength - 0.14f) + sl[i] * 0.22f;
                AddWinterShard("WinterFrostFang" + i, _gemMat, new Vector3(xx, yy, 0f), sw[i] * 0.44f, sl[i], -side * 24f);
            }
            // Tiny inset veins near the blade root echo the reference's bright lightning-blue pattern.
            AddWinterShard("WinterRootVeinL", _gemMat, new Vector3(-0.025f, 0.27f, 0f), 0.018f, 0.22f, 15f);
            AddWinterShard("WinterRootVeinR", _gemMat, new Vector3(0.030f, 0.52f, 0f), 0.015f, 0.18f, -16f);

            var tip = new GameObject("WinterTrailTip");
            tip.transform.SetParent(transform, false);
            tip.transform.localPosition = new Vector3(-0.093f, BladeLength * 0.995f, 0f);
            _trail = tip.AddComponent<TrailRenderer>();
            _trail.time = 0.29f; _trail.startWidth = 0.45f; _trail.endWidth = 0f; _trail.minVertexDistance = 0.025f;
            _trail.alignment = LineAlignment.View; _trail.textureMode = LineTextureMode.Stretch; _trail.numCapVertices = 4;
            _trail.sharedMaterial = ArtLib.GlowMat("glow_soft"); _trail.sortingOrder = 28; NoShadowTrail(_trail);
            _trail.emitting = false;
            var g = new Gradient();
            Color ta = warm ? new Color(1f, 0.90f, 0.86f) : new Color(0.85f, 0.98f, 1f);
            Color tb = warm ? new Color(1f, 0.34f, 0.42f) : new Color(0.23f, 0.66f, 1f);
            Color tc = warm ? new Color(0.68f, 0.08f, 0.17f) : new Color(0.08f, 0.25f, 0.9f);
            g.SetKeys(new[] { new GradientColorKey(ta, 0f), new GradientColorKey(tb, 0.38f), new GradientColorKey(tc, 1f) },
                      new[] { new GradientAlphaKey(0.98f, 0f), new GradientAlphaKey(0.58f, 0.4f), new GradientAlphaKey(0f, 1f) });
            _trail.colorGradient = g;
        }

        private void AddWinterShard(string name, Material mat, Vector3 pos, float width, float length, float rotZ)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            go.transform.localScale = new Vector3(width, length, width);
            go.AddComponent<MeshFilter>().sharedMesh = _winterShardMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            NoShadow(mr);
        }

        private static void NoShadowTrail(TrailRenderer tr)
        {
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
        }

        public void SetEnergy(float drive)
        {
            if (_coreMat != null) _coreMat.SetFloat("_Boost", 1.35f + Mathf.Clamp01(drive) * 1.1f);
            if (_trail != null) _trail.startWidth = (_winterStyle ? 0.45f : 0.50f) + Mathf.Clamp01(drive) * (_winterStyle ? 0.22f : 0.30f);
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
        public Vector3 TipWorldPosition => _trail != null ? _trail.transform.position : transform.TransformPoint(new Vector3(0f, BladeLength * 0.985f, 0f));

        private void OnDestroy()
        {
            if (_coreMat != null) Destroy(_coreMat);
            if (_haloMat != null) Destroy(_haloMat);
            if (_gripMat != null) Destroy(_gripMat);
            if (_guardMat != null) Destroy(_guardMat);
            if (_gemMat != null) Destroy(_gemMat);
            if (_ridgeMat != null) Destroy(_ridgeMat);
        }

        private static Mesh BuildWinterBladeMesh(bool ridge)
        {
            // v50 slim crystal katana: narrow leaf silhouette with gentle curve; ridge=true exports the raised bright spine.
            float[] ts = { 0f, 0.05f, 0.12f, 0.22f, 0.34f, 0.46f, 0.58f, 0.69f, 0.79f, 0.87f, 0.94f, 0.985f, 1f };
            float[] ws = { 0.050f, 0.061f, 0.069f, 0.072f, 0.068f, 0.061f, 0.053f, 0.044f, 0.034f, 0.025f, 0.016f, 0.007f, 0.001f };
            float[] ds = { 0.020f, 0.023f, 0.025f, 0.024f, 0.022f, 0.019f, 0.016f, 0.013f, 0.010f, 0.0075f, 0.005f, 0.0025f, 0.0006f };
            float wMul = ridge ? 0.58f : 1f, dMul = ridge ? 1.30f : 1f;
            var verts = new List<Vector3>();
            for (int i = 0; i < ts.Length; i++)
            {
                float t = ts[i], y = 0.14f + t * (BladeLength - 0.14f), cx = -0.095f * t * t;
                float w = ws[i] * wMul, d = ds[i] * dMul;
                verts.Add(new Vector3(cx - w, y, 0f)); verts.Add(new Vector3(cx, y, d)); verts.Add(new Vector3(cx + w, y, 0f)); verts.Add(new Vector3(cx, y, -d));
            }
            var tris = new List<int>();
            for (int i = 0; i < ts.Length - 1; i++)
                for (int side = 0; side < 4; side++)
                {
                    int a = i * 4 + side, b = i * 4 + (side + 1) % 4, c = (i + 1) * 4 + side, d = (i + 1) * 4 + (side + 1) % 4;
                    tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
                }
            var m = new Mesh { name = ridge ? "Sword3D_WinterRidgeMesh" : "Sword3D_WinterBladeMesh" };
            m.SetVertices(verts); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildWinterShardMesh()
        {
            // Slender double-pointed crystal splinter used along the edge and as grip inlays.
            var v = new List<Vector3> { new Vector3(0f, 0f, 0f), new Vector3(-0.5f, 0.36f, 0f), new Vector3(0f, 0.36f, 0.5f), new Vector3(0.5f, 0.36f, 0f), new Vector3(0f, 0.36f, -0.5f), new Vector3(0f, 1f, 0f) };
            int[] t = { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1 };
            var m = new Mesh { name = "Sword3D_WinterShardMesh" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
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
