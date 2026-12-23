using System.Collections.Generic;
using UnityEngine;

namespace LumenLeap
{
    /// <summary>Interactive 3D title-scene backdrop with the whale runner, floating crystals and a neon runway.</summary>
    public class MenuStage : MonoBehaviour
    {
        private GameApp _app;
        private Camera _cam;
        private PlayerAvatar _avatar;
        private float _t;
        private Vector3 _camBasePos, _camLook;
        private readonly List<Transform> _notes = new List<Transform>();
        private readonly List<float> _noteBaseY = new List<float>();
        private readonly List<float> _notePhase = new List<float>();
        private readonly List<Transform> _arrows = new List<Transform>();
        private readonly List<float> _arrowPhase = new List<float>();
        private readonly List<Transform> _motes = new List<Transform>();
        private readonly List<Vector3> _moteBase = new List<Vector3>();
        private Transform _root;
        private Material _arrowMat;

        public void Initialize(GameApp app)
        {
            _app = app;
            _cam = app.MainCamera;
            ArtLib.ApplyEnvironment();
            _root = new GameObject("MenuStage").transform;
            _root.SetParent(transform, false);
            var shader = Resources.Load<Shader>("Shaders/AdditiveFace");
            _arrowMat = new Material(shader);
            _arrowMat.mainTexture = ArtLib.Tex("jump_pad");
            _arrowMat.SetColor("_Color", new Color(1f, 0.87f, 0.48f, 1f));
            _arrowMat.SetFloat("_Intensity", 1.35f);

            BuildRunway();
            BuildHero();
            BuildNotes();
            BuildMotes();
            SetupCamera();
            // The menu is a front-facing character showcase (idle); running in
            // gameplay uses the rear-view sprites because the camera is behind her.
            _avatar.FrontShowcase = true;
            _avatar.SetMode(AvatarMode.Idle);
        }

        private void BuildRunway()
        {
            var tiles = new GameObject("Runway").transform;
            tiles.SetParent(_root, false);
            for (int r = 0; r <= 16; r++)
            {
                int mask = 15;
                if (r == 7) mask = 14;
                if (r == 8) mask = 13;
                if (r == 9) mask = 7;
                if (r == 11) mask = 14;
                for (int lane = 0; lane < 4; lane++)
                {
                    if ((mask & (1 << lane)) == 0) continue;
                    bool pad = (r == 4 && lane == 2) || (r == 12 && lane == 1);
                    string kind = (r == 6 && lane == 3) ? "U" : ((r == 10 && lane == 0) ? "D" : "S");
                    var go = new GameObject("tile");
                    go.transform.SetParent(tiles, false);
                    // The menu runway is a decorative four-lane strip (same as Preview world.js drawMenu),
                    // independent from the gameplay chart's v2 11-slot coordinate system.
                    go.transform.localPosition = new Vector3((lane - 1.5f) * 2f, 0f, r * 2f + 1f);
                    ArtLib.Cube(go.transform, "body", ArtLib.TileCube(kind), new Vector3(0f, -0.29f, 0f), new Vector3(1.94f, 0.58f, 1.94f), Quaternion.identity);
                    ArtLib.TopQuad(go.transform, "top", ArtLib.TileFace(pad ? "PAD" : kind), new Vector3(0f, 0.013f, 0f), new Vector2(1.94f, 1.94f));
                    if (pad)
                    {
                        var arrow = new GameObject("arrow");
                        arrow.transform.SetParent(go.transform, false);
                        arrow.transform.localPosition = new Vector3(0f, 0.032f, 0f);
                        arrow.transform.localScale = new Vector3(1.72f, 1f, 1.72f);
                        arrow.AddComponent<MeshFilter>().sharedMesh = ArtLib.QuadMesh;
                        var mr = arrow.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = _arrowMat;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        _arrows.Add(arrow.transform);
                        _arrowPhase.Add(r * 0.8f + lane);
                        var halo = ArtLib.AddSpriteChild(go.transform, "padGlow", "glow_soft", new Color(1f, 0.82f, 0.36f, 0.35f), new Vector3(0f, 0.1f, 0f), 3f, 8, ArtLib.GlowMat("glow_soft"));
                        halo.transform.localScale = new Vector3(2.9f, 1.8f, 1f);
                    }
                }
            }

            // neon side pylons
            var py = new GameObject("SideLights").transform;
            py.SetParent(_root, false);
            for (int r = 0; r <= 18; r += 3)
            {
                for (int side = 0; side < 2; side++)
                {
                    Color c = side == 0 ? Palette.Cyan : Palette.HotPink;
                    float x = side == 0 ? -5.35f : 5.35f;
                    var p = ArtLib.Cube(py, "pylon", ArtLib.PylonMat(side), new Vector3(x, 0.2f, r * 2f + 1f), new Vector3(0.14f, 1.4f, 0.32f), Quaternion.identity);
                    var glow = ArtLib.AddSpriteChild(p.transform, "bloom", "glow_soft", new Color(c.r, c.g, c.b, 0.42f), new Vector3(0f, 1.9f, 0f), 3f, 2, ArtLib.GlowMat("glow_soft"));
                    glow.transform.localScale = new Vector3(2.5f, 4.2f, 1f);
                }
            }

            // Hero spotlight ring on the runway
            var spot = ArtLib.TopQuad(_root, "HeroGlow", ArtLib.TileFace("PAD"), new Vector3(1.0f, 0.024f, 2.0f), new Vector2(3.4f, 3.4f));
            spot.GetComponent<MeshRenderer>().sharedMaterial = _arrowMat;
            spot.transform.localPosition = new Vector3(1.0f, 0.025f, 2.2f);
            spot.transform.localScale = new Vector3(3.2f, 1f, 3.2f);
        }

        private void BuildHero()
        {
            var hero = new GameObject("HeroRoot").transform;
            hero.SetParent(_root, false);
            hero.localPosition = new Vector3(1.0f, 0f, 2.0f);
            _avatar = PlayerAvatar.Create(hero, "FatFishHero");
            var shGo = new GameObject("Shadow");
            shGo.transform.SetParent(hero, false);
            var sr = shGo.AddComponent<SpriteRenderer>();
            sr.sprite = ArtLib.Spr("glow_soft");
            sr.sharedMaterial = ArtLib.SoftAlphaMat;
            sr.color = new Color(0f, 0f, 0.04f, 0.5f);
            sr.sortingOrder = 4;
            _avatar.BindShadow(sr);
            _avatar.transform.localScale = Vector3.one * 1.16f;
        }

        private void BuildNotes()
        {
            var root = new GameObject("FloatingLights").transform;
            root.SetParent(_root, false);
            (float x, float y, float z, int color)[] defs =
            {
                (-1.0f, 1.8f, 6.0f, 0), (3.0f, 2.25f, 8.5f, 1), (-3.0f, 2.6f, 12f, 1),
                (1.0f, 2.2f, 13.5f, 0), (-1.0f, 3.1f, 17.5f, 0), (3.0f, 1.75f, 19f, 1),
                (-3.0f, 2.15f, 23f, 0), (1.0f, 2.7f, 25f, 1)
            };
            for (int i = 0; i < defs.Length; i++)
            {
                var d = defs[i];
                Color c = d.color == 0 ? Palette.Cyan : Palette.Red;
                var go = new GameObject("menuNote");
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(d.x, d.y, d.z);
                ArtLib.Cube(go.transform, "cube", ArtLib.NoteCube(d.color), Vector3.zero, new Vector3(0.52f, 0.52f, 0.52f), Quaternion.Euler(35f, 45f, 0f));
                var halo = ArtLib.AddSpriteChild(go.transform, "halo", "glow_soft", new Color(c.r, c.g, c.b, 0.46f), new Vector3(0f, 0f, 0.04f), 3.0f, 10, ArtLib.GlowMat("glow_soft"));
                ArtLib.AddSpriteChild(go.transform, "face", d.color == 0 ? "note_blue" : "note_red", Color.white, new Vector3(0f, 0f, -0.05f), 0.64f, 12);
                _notes.Add(go.transform);
                _noteBaseY.Add(d.y);
                _notePhase.Add(i * 0.97f);
            }
        }

        private void BuildMotes()
        {
            var root = new GameObject("Motes").transform;
            root.SetParent(_root, false);
            Color[] cols = { Palette.Cyan, Palette.Pink, Palette.Violet, Color.white };
            for (int i = 0; i < 28; i++)
            {
                var go = new GameObject("mote");
                go.transform.SetParent(root, false);
                Vector3 pos = new Vector3(Random.Range(-10f, 10f), Random.Range(0.2f, 10f), Random.Range(-3f, 28f));
                go.transform.localPosition = pos;
                float sc = Random.Range(0.12f, 0.42f);
                go.transform.localScale = Vector3.one * sc;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtLib.Spr("glow_soft");
                sr.sharedMaterial = ArtLib.GlowMat("glow_soft");
                Color c = cols[i % cols.Length];
                sr.color = new Color(c.r, c.g, c.b, Random.Range(0.25f, 0.55f));
                sr.sortingOrder = 3;
                _motes.Add(go.transform);
                _moteBase.Add(pos);
            }
        }

        private void SetupCamera()
        {
            _camBasePos = new Vector3(1.15f, 3.35f, -7.3f);
            _camLook = new Vector3(-2.05f, 1.8f, 2.1f);
            _cam.transform.position = _camBasePos;
            _cam.transform.rotation = Quaternion.LookRotation((_camLook - _camBasePos).normalized, Vector3.up);
            _cam.fieldOfView = 42f;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float t = _t;
            // slow breathing drift keeps the scene alive without stealing attention from the UI
            Vector3 p = _camBasePos + new Vector3(Mathf.Sin(t * 0.27f) * 0.28f, Mathf.Sin(t * 0.4f) * 0.12f, Mathf.Sin(t * 0.2f) * 0.16f);
            Vector3 look = _camLook + new Vector3(Mathf.Sin(t * 0.23f + 0.6f) * 0.15f, Mathf.Sin(t * 0.31f) * 0.08f, 0f);
            _cam.transform.position = p;
            _cam.transform.rotation = Quaternion.LookRotation((look - p).normalized, Vector3.up);
            _cam.fieldOfView = 42f;

            for (int i = 0; i < _notes.Count; i++)
            {
                var tr = _notes[i];
                Vector3 lp = tr.localPosition;
                lp.y = _noteBaseY[i] + Mathf.Sin(t * 2.1f + _notePhase[i]) * 0.13f;
                tr.localPosition = lp;
                var cube = tr.GetChild(0);
                cube.localRotation = Quaternion.Euler(35f, 45f + t * 54f + _notePhase[i] * 40f, 0f);
                tr.GetChild(1).localScale = Vector3.one * (3.0f + 0.18f * Mathf.Sin(t * 3.7f + _notePhase[i]));
            }
            for (int i = 0; i < _arrows.Count; i++)
            {
                float s = 1.72f + 0.085f * Mathf.Sin(t * 6.0f + _arrowPhase[i]);
                _arrows[i].localScale = new Vector3(s, 1f, s);
            }
            for (int i = 0; i < _motes.Count; i++)
            {
                Vector3 lp = _moteBase[i] + new Vector3(Mathf.Sin(t * 0.35f + i) * 0.45f, Mathf.Sin(t * 0.5f + i * 1.3f) * 0.35f, Mathf.Sin(t * 0.22f + i * 0.7f) * 0.7f);
                _motes[i].localPosition = lp;
            }
        }

        private void OnDestroy()
        {
            if (_arrowMat != null) Destroy(_arrowMat);
        }

        public string DevV50ShowcaseProbe() { return _avatar != null ? _avatar.DevV50ShowcaseProbe() : "no-avatar"; }
    }
}
