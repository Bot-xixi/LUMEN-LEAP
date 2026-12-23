using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumenLeap
{
    public static class Palette
    {
        public static readonly Color Bg = H("#070A1C");
        public static readonly Color BgDeep = H("#040614");
        public static readonly Color Panel = H("#101731");
        public static readonly Color PanelAlt = H("#16204A");
        public static readonly Color PanelLight = H("#1C2A5D");
        public static readonly Color Border = H("#3853A5");
        public static readonly Color BorderSoft = H("#263562");
        public static readonly Color Text = H("#F4F7FF");
        public static readonly Color Muted = H("#91A4D6");
        public static readonly Color Dim = H("#56648F");
        public static readonly Color Blue = H("#4D6BFE");
        public static readonly Color Cyan = H("#3EDCFF");
        public static readonly Color Red = H("#FF4C70");
        public static readonly Color Pink = H("#FF82CC");
        public static readonly Color HotPink = H("#FF5BAE");
        public static readonly Color Gold = H("#FFD35C");
        public static readonly Color Violet = H("#9B7BFF");
        public static readonly Color Orange = H("#FF9C4D");
        public static readonly Color Green = H("#58E6B2");
        public static readonly Color Shadow = new Color(0f, 0f, 0f, 0.55f);

        public static Color H(string hex, float a = 1f)
        {
            Color c;
            if (!ColorUtility.TryParseHtmlString(hex, out c)) c = Color.white;
            c.a = a;
            return c;
        }

        public static Color WithA(Color c, float a) { c.a = a; return c; }
        public static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, t);
    }

    /// <summary>Runtime asset cache for textures, sprites, materials and fonts.</summary>
    public static class ArtLib
    {
        private static readonly Dictionary<string, Texture2D> _textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> _roundedCoverCache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Material> _glowMats = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> _faceMats = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> _standardMats = new Dictionary<string, Material>();
        private static Sprite _rounded, _outline, _circle, _circleOutline;
        private static Font _fontBody, _fontTitle, _fontNum;
        private static Shader _glowShader, _faceShader, _skyShader;
        private static Material _skyMat;
        private static string _stageLookKey = "";
        private static Mesh _cubeMesh, _quadMesh;

        public static Texture2D Tex(string name)
        {
            Texture2D t;
            if (_textures.TryGetValue(name, out t)) return t;
            t = Resources.Load<Texture2D>("Art/" + name);
            if (t == null) Debug.LogWarning("ArtLib: missing texture Art/" + name);
            if (t != null)
            {
                t.filterMode = FilterMode.Bilinear;
                t.wrapMode = TextureWrapMode.Clamp;
            }
            _textures[name] = t;
            return t;
        }

        public static Sprite Spr(string name)
        {
            Sprite s;
            if (_sprites.TryGetValue(name, out s)) return s;
            if (!string.IsNullOrEmpty(name) && (name.IndexOf('/') >= 0 || name.IndexOf('\\') >= 0))
            {
                // v9: custom jacket imported from a user image file (absolute path stored in ChartData.jacket)
                if (!File.Exists(name)) return null;
                try
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!tex.LoadImage(File.ReadAllBytes(name))) return null;
                    tex.filterMode = FilterMode.Bilinear;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    // v18: jacket files are always presented as a center-cropped 1:1 image so they fill the square
                    // cover frame completely (also fixes covers imported before this version without re-importing).
                    int side = Mathf.Min(tex.width, tex.height);
                    float cx = (tex.width - side) * 0.5f, cy = (tex.height - side) * 0.5f;
                    s = Sprite.Create(tex, new Rect(cx, cy, side, side), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                    s.name = name;
                    _sprites[name] = s;
                    return s;
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("ArtLib: custom jacket failed: " + e.Message);
                    return null;
                }
            }
            var t = Tex(name);
            if (t == null) return null;
            s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.name = name;
            _sprites[name] = s;
            return s;
        }

        /// <summary>v41: a jacket sprite whose own alpha is rounded so it can never leak past its 9-slice frame.
        /// radiusPx/displayPx are UI pixels, converted to source pixels for this sprite's resolution.</summary>
        public static Sprite RoundedCover(Sprite src, float radiusPx, float displayPx)
        {
            if (src == null || src.texture == null) return src;
            int w = Mathf.RoundToInt(src.rect.width), h = Mathf.RoundToInt(src.rect.height);
            if (w <= 0 || h <= 0) return src;
            string key = src.GetInstanceID() + "|" + w + "x" + h + "|" + radiusPx.ToString("0.0") + "/" + displayPx.ToString("0");
            Sprite cached;
            if (_roundedCoverCache.TryGetValue(key, out cached) && cached != null) return cached;
            Color32[] srcPx;
            try { srcPx = src.texture.GetPixels32(); } catch { return src; }
            int sx = Mathf.RoundToInt(src.rect.x), sy = Mathf.RoundToInt(src.rect.y);
            var outPx = new Color32[w * h];
            float r = Mathf.Max(1f, radiusPx * w / Mathf.Max(1f, displayPx));
            float rx = r, ry = Mathf.Max(1f, radiusPx * h / Mathf.Max(1f, displayPx));
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int si = Mathf.Clamp(sy + y, 0, src.texture.height - 1) * src.texture.width + Mathf.Clamp(sx + x, 0, src.texture.width - 1);
                    var c = srcPx[si];
                    float lx = x + 0.5f, ly = y + 0.5f;
                    float nx = Mathf.Clamp(lx, rx, w - rx), ny = Mathf.Clamp(ly, ry, h - ry);
                    float d = Mathf.Sqrt((lx - nx) * (lx - nx) + (ly - ny) * (ly - ny));
                    float cov = Mathf.Clamp01(rx - d + 0.5f);
                    c.a = (byte)Mathf.RoundToInt(c.a * cov);
                    outPx[y * w + x] = c;
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = src.texture.filterMode; tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(outPx); tex.Apply(false, true); tex.name = src.name + "_rounded";
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.name = src.name + "_rounded";
            _roundedCoverCache[key] = s;
            return s;
        }

        /// <summary>v18: center-crop any PNG/JPG to a square and write a compact PNG (512×512 by default).</summary>
        public static bool WriteSquareCover(string srcPath, string destPath, int outSize = 512)
        {
            Texture2D src = null, dst = null;
            try
            {
                if (string.IsNullOrEmpty(srcPath) || !File.Exists(srcPath)) return false;
                src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!src.LoadImage(File.ReadAllBytes(srcPath))) return false;
                int side = Mathf.Min(src.width, src.height);
                if (side < 8) return false;
                int n = Mathf.Clamp(outSize, 32, side);
                dst = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color[n * n];
                float x0 = (src.width - side) * 0.5f, y0 = (src.height - side) * 0.5f;
                for (int y = 0; y < n; y++)
                {
                    float v = (y + 0.5f) * side / n + y0;
                    for (int x = 0; x < n; x++)
                    {
                        float u = (x + 0.5f) * side / n + x0;
                        px[y * n + x] = src.GetPixelBilinear(u / src.width, v / src.height);
                    }
                }
                dst.SetPixels(px);
                dst.Apply(false, false);
                File.WriteAllBytes(destPath, dst.EncodeToPNG());
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("ArtLib: square cover crop failed: " + e.Message);
                return false;
            }
            finally
            {
                if (src != null) UnityEngine.Object.Destroy(src);
                if (dst != null) UnityEngine.Object.Destroy(dst);
            }
        }

        /// <summary>Remove cached texture/sprite after overwriting a custom image file in place.</summary>
        public static void Forget(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            Sprite oldSprite;
            if (_sprites.TryGetValue(name, out oldSprite) && oldSprite != null)
            {
                int sid = oldSprite.GetInstanceID();
                var deadKeys = new List<string>();
                foreach (var kv in _roundedCoverCache)
                    if (kv.Key.StartsWith(sid + "|", StringComparison.Ordinal)) deadKeys.Add(kv.Key);
                for (int i = 0; i < deadKeys.Count; i++)
                {
                    Sprite rs;
                    if (_roundedCoverCache.TryGetValue(deadKeys[i], out rs) && rs != null)
                    {
                        var rt = rs.texture;
                        UnityEngine.Object.Destroy(rs);
                        if (rt != null) UnityEngine.Object.Destroy(rt);
                    }
                    _roundedCoverCache.Remove(deadKeys[i]);
                }
                var ownedTex = oldSprite.texture;
                UnityEngine.Object.Destroy(oldSprite);
                if (ownedTex != null) UnityEngine.Object.Destroy(ownedTex);
            }
            _sprites.Remove(name);
            _textures.Remove(name);
        }

        public static Sprite SprPivot(string name, float pivotX, float pivotY)
        {
            string key = name + "@" + pivotX.ToString("F3") + "," + pivotY.ToString("F3");
            Sprite s;
            if (_sprites.TryGetValue(key, out s)) return s;
            var t = Tex(name);
            if (t == null) return null;
            s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(pivotX, pivotY), 100f, 0, SpriteMeshType.FullRect);
            _sprites[key] = s;
            return s;
        }

        private static Sprite SlicedSprite(string name, Vector4 border)
        {
            var t = Tex(name);
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        public static Sprite Rounded => _rounded ?? (_rounded = SlicedSprite("ui_rounded", new Vector4(22, 22, 22, 22)));
        public static Sprite Outline => _outline ?? (_outline = SlicedSprite("ui_outline", new Vector4(22, 22, 22, 22)));
        public static Sprite Circle => _circle ?? (_circle = Spr("ui_circle"));
        public static Sprite CircleOutline => _circleOutline ?? (_circleOutline = Spr("ui_circle_outline"));

        public static Font FontBody
        {
            get
            {
                if (_fontBody == null)
                {
                    var f = Resources.Load<Font>("Fonts/NotoSansSC-Regular");
                    _fontBody = f != null ? f : Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" }, 32);
                }
                return _fontBody;
            }
        }

        public static Font FontTitle
        {
            get
            {
                if (_fontTitle == null)
                {
                    var f = Resources.Load<Font>("Fonts/SmileySans-Oblique");
                    _fontTitle = f != null ? f : Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" }, 48);
                }
                return _fontTitle;
            }
        }

        public static Font FontNum
        {
            get
            {
                if (_fontNum == null) _fontNum = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI", "Arial" }, 48);
                return _fontNum;
            }
        }

        // ------------------------------------------------------------------
        // Materials
        // ------------------------------------------------------------------

        public static Shader GlowShader
        {
            get
            {
                if (_glowShader == null) _glowShader = Resources.Load<Shader>("Shaders/Glow");
                if (_glowShader == null) _glowShader = Shader.Find("Sprites/Default");
                return _glowShader;
            }
        }

        public static Material GlowMat(string textureName)
        {
            Material m;
            if (_glowMats.TryGetValue(textureName, out m)) return m;
            m = new Material(GlowShader);
            m.mainTexture = Tex(textureName);
            m.SetColor("_Color", Color.white);
            m.SetFloat("_Intensity", 1f);
            m.renderQueue = 3000;
            _glowMats[textureName] = m;
            return m;
        }

        public static Material MakeStandard(Color baseColor, Color emission, float metallic = 0.25f, float smoothness = 0.62f, float emissionBoost = 1.5f)
        {
            // A custom emission-lit shader keeps the cubes readable and guarantees
            // inclusion in player builds (no reliance on the built-in Standard shader).
            var flat = Resources.Load<Shader>("Shaders/Flat");
            if (flat == null) flat = Shader.Find("Standard");
            var m = new Material(flat);
            m.SetColor("_Color", baseColor);
            m.SetColor("_Emission", emission);
            m.SetFloat("_EmissionBoost", emissionBoost);
            if (flat.name == "Standard")
            {
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Glossiness", smoothness);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission * emissionBoost);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return m;
        }

        public static Material TileCube(string kind)
        {
            Material m;
            if (_standardMats.TryGetValue("tilecube_" + kind, out m)) return m;
            if (kind == "D") m = MakeStandard(Palette.H("#452716"), Palette.Orange, 0.15f, 0.45f, 0.9f);
            else if (kind == "U") m = MakeStandard(Palette.H("#2A205F"), Palette.Violet, 0.15f, 0.5f, 0.95f);
            else if (kind == "X") m = MakeStandard(Palette.H("#0E3B46"), Palette.H("#1FBCC8"), 0.20f, 0.55f, 0.95f);
            else m = MakeStandard(Palette.H("#132052"), Palette.H("#154887"), 0.25f, 0.58f, 0.85f);
            _standardMats["tilecube_" + kind] = m;
            return m;
        }

        public static Material TileFace(string kind)
        {
            Material m;
            if (_faceMats.TryGetValue("face_" + kind, out m)) return m;
            if (_faceShader == null) _faceShader = Resources.Load<Shader>("Shaders/TileFace");
            m = new Material(_faceShader);
            m.mainTexture = Tex("tile_top");
            Color tint = Color.white;
            if (kind == "D") tint = new Color(1.28f, 0.74f, 0.42f, 1f);
            else if (kind == "U") tint = new Color(0.94f, 0.72f, 1.28f, 1f);
            else if (kind == "X") tint = new Color(0.56f, 1.12f, 1.18f, 1f);
            else if (kind == "PAD") tint = new Color(1.05f, 1.10f, 0.96f, 1f);
            m.SetColor("_Color", tint);
            m.SetFloat("_Emission", 1f);
            _faceMats["face_" + kind] = m;
            return m;
        }

        public static Material NoteCube(int color)
        {
            string key = "notecube_" + color;
            Material m;
            if (_standardMats.TryGetValue(key, out m)) return m;
            if (color == 0)
                m = MakeStandard(Palette.H("#1D40BB"), Palette.H("#2A83FF"), 0.32f, 0.78f, 1.65f);
            else if (color == 1)
                m = MakeStandard(Palette.H("#8D163D"), Palette.H("#FF2C54"), 0.32f, 0.78f, 1.65f);
            else
                m = MakeStandard(Palette.H("#8C6A12"), Palette.Gold, 0.28f, 0.80f, 1.85f); // v39 yellow Drag note
            _standardMats[key] = m;
            return m;
        }

        public static Material PylonMat(int color)
        {
            string key = "pylon_" + color;
            Material m;
            if (_standardMats.TryGetValue(key, out m)) return m;
            Color c = color == 0 ? Palette.Cyan : Palette.Red;
            m = MakeStandard(c * 0.35f, c, 0.1f, 0.6f, 2.2f);
            _standardMats[key] = m;
            return m;
        }

        public static Material FinishMat => MakeStandard(Palette.H("#152052"), Palette.Gold, 0.3f, 0.7f, 2.2f);

        public static Material TrailMaterial => GlowMat("glow_soft");

        public static Material SoftAlphaMat
        {
            get
            {
                Material m;
                if (_glowMats.TryGetValue("__soft_alpha", out m)) return m;
                var sh = Shader.Find("Sprites/Default");
                if (sh == null) sh = Shader.Find("UI/Default");
                m = new Material(sh);
                m.mainTexture = Tex("glow_soft");
                m.SetColor("_Color", Color.white);
                m.renderQueue = 3000;
                _glowMats["__soft_alpha"] = m;
                return m;
            }
        }

        // ------------------------------------------------------------------
        // Sky + fog
        // ------------------------------------------------------------------

        public static Material SkyMaterial
        {
            get
            {
                if (_skyMat == null)
                {
                    if (_skyShader == null) _skyShader = Resources.Load<Shader>("Shaders/SkyPanorama");
                    _skyMat = new Material(_skyShader);
                    _skyMat.mainTexture = Tex("sky_panorama");
                    _skyMat.SetFloat("_Exposure", 1.0f);
                    _skyMat.SetColor("_Tint", Color.white);
                }
                return _skyMat;
            }
        }

        public static void ApplyEnvironment()
        {
            RenderSettings.skybox = SkyMaterial;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.25f, 0.28f, 0.48f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0068f;
            RenderSettings.fogColor = Palette.H("#0B0D28");
        }

        /// <summary>v40: runtime timeline cues. Brightness scales sky/ambient, background picks a sky tint, tilecolor tints the main tiles.</summary>
        public static void ApplyStageLook(float brightness, string background, string tileColour)
        {
            brightness = Mathf.Clamp(brightness, 0.25f, 2.2f);
            string key = brightness.ToString("0.000") + "|" + (background ?? "") + "|" + (tileColour ?? "");
            if (key == _stageLookKey) return;
            _stageLookKey = key;
            Color bg = Color.white;
            if (background == "sunset") bg = new Color(1.35f, 0.76f, 0.62f);
            else if (background == "ice") bg = new Color(0.68f, 0.96f, 1.30f);
            else if (background == "void") bg = new Color(0.48f, 0.48f, 0.78f);
            else if (background == "aurora") bg = new Color(0.66f, 1.22f, 0.94f);
            var sky = SkyMaterial;
            sky.SetFloat("_Exposure", brightness);
            sky.SetColor("_Tint", bg);
            RenderSettings.ambientLight = new Color(0.25f, 0.28f, 0.48f) * brightness * bg;
            RenderSettings.fogColor = Palette.H("#0B0D28") * brightness * bg;
            Color tint = Color.white;
            if (tileColour == "gold") tint = new Color(1.34f, 1.03f, 0.54f, 1f);
            else if (tileColour == "cyan") tint = new Color(0.62f, 1.16f, 1.34f, 1f);
            else if (tileColour == "rose") tint = new Color(1.32f, 0.70f, 0.92f, 1f);
            else if (tileColour == "violet") tint = new Color(0.90f, 0.74f, 1.34f, 1f);
            var face = TileFace("S");
            face.SetColor("_Color", tint);
            var cube = TileCube("S");
            var baseCol = Palette.H("#132052");
            cube.SetColor("_Color", new Color(baseCol.r * tint.r, baseCol.g * tint.g, baseCol.b * tint.b, 1f));
        }

        public static void ResetStageLook()
        {
            _stageLookKey = "";
            ApplyStageLook(1f, "", "");
        }

        // ------------------------------------------------------------------
        // Mesh helpers
        // ------------------------------------------------------------------

        public static Mesh CubeMesh
        {
            get
            {
                if (_cubeMesh == null)
                {
                    _cubeMesh = new Mesh { name = "LumenCube" };
                    var verts = new List<Vector3>(24);
                    var norms = new List<Vector3>(24);
                    var uvs = new List<Vector2>(24);
                    var tris = new List<int>(36);
                    // Each face gets its own vertices so normals and UVs stay crisp.
                    AddCubeFace(verts, norms, uvs, tris, new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1));
                    AddCubeFace(verts, norms, uvs, tris, new Vector3(-1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, -1));
                    AddCubeFace(verts, norms, uvs, tris, new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(1, 0, 0));
                    AddCubeFace(verts, norms, uvs, tris, new Vector3(0, -1, 0), new Vector3(0, 0, -1), new Vector3(1, 0, 0));
                    AddCubeFace(verts, norms, uvs, tris, new Vector3(0, 0, 1), new Vector3(1, 0, 0), new Vector3(0, 1, 0));
                    AddCubeFace(verts, norms, uvs, tris, new Vector3(0, 0, -1), new Vector3(-1, 0, 0), new Vector3(0, 1, 0));
                    _cubeMesh.SetVertices(verts);
                    _cubeMesh.SetNormals(norms);
                    _cubeMesh.SetUVs(0, uvs);
                    _cubeMesh.SetTriangles(tris, 0);
                    _cubeMesh.RecalculateBounds();
                }
                return _cubeMesh;
            }
        }

        private static void AddCubeFace(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            Vector3 normal, Vector3 uAxis, Vector3 vAxis)
        {
            int i0 = verts.Count;
            Vector3 center = normal * 0.5f;
            verts.Add(center - uAxis * 0.5f - vAxis * 0.5f);
            verts.Add(center - uAxis * 0.5f + vAxis * 0.5f);
            verts.Add(center + uAxis * 0.5f + vAxis * 0.5f);
            verts.Add(center + uAxis * 0.5f - vAxis * 0.5f);
            for (int i = 0; i < 4; i++) norms.Add(normal);
            uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(1, 0));
            // Unity uses clockwise front faces; detect the winding from the cross product.
            Vector3 cr = Vector3.Cross(uAxis, vAxis);
            if (Vector3.Dot(cr, normal) > 0f)
            {
                tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 1);
                tris.Add(i0); tris.Add(i0 + 3); tris.Add(i0 + 2);
            }
            else
            {
                tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
                tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);
            }
        }

        public static Mesh QuadMesh
        {
            get
            {
                if (_quadMesh == null)
                {
                    _quadMesh = new Mesh { name = "XZQuad" };
                    _quadMesh.vertices = new[]
                    {
                        new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
                        new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f)
                    };
                    _quadMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                    _quadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                    _quadMesh.RecalculateBounds();
                }
                return _quadMesh;
            }
        }

        public static GameObject Cube(Transform parent, string name, Material mat, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = rot;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = CubeMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        public static GameObject TopQuad(Transform parent, string name, Material mat, Vector3 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(size.x, 1f, size.y);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = QuadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        public static SpriteRenderer AddSprite(GameObject go, string spriteName, Color color, int sortingOrder, Material mat = null)
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Spr(spriteName);
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            if (mat != null) sr.sharedMaterial = mat;
            return sr;
        }

        public static SpriteRenderer AddSpriteChild(Transform parent, string name, string spriteName, Color color, Vector3 localPos, float scale, int sortingOrder, Material mat = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * scale;
            return AddSprite(go, spriteName, color, sortingOrder, mat);
        }
    }
}
