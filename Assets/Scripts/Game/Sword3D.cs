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
        private Material _coreMat;
        private Material _haloMat;
        private Material _gripMat;
        private Material _guardMat;
        private TrailRenderer _trail;
        private GameObject _halo;

        public static Sword3D Create(Transform parent, string name, Color tint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<Sword3D>();
            s.Build(tint);
            return s;
        }

        private void Build(Color tint)
        {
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

        public void SetEnergy(float drive)
        {
            if (_coreMat != null) _coreMat.SetFloat("_Boost", 1.35f + Mathf.Clamp01(drive) * 1.1f);
            if (_trail != null) _trail.startWidth = 0.50f + Mathf.Clamp01(drive) * 0.30f;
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
