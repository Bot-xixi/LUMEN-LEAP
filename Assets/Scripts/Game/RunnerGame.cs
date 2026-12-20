using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumenLeap
{
    /// <summary>
    /// The whole 4-lane rhythm-runner simulation: tiles and gaps, jump pads,
    /// blue/red crystals, two-handed judging, falling, camera and effects.
    /// </summary>
    public class RunnerGame : MonoBehaviour
    {
        // ---------- Read-only surface for HUD / app ----------
        public ChartData Chart { get; private set; }
        public bool IsTestMode { get; private set; }
        public bool IsAutoplay { get; private set; }
        public float Beat { get; private set; }
        public int Score { get; private set; }
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public int PerfectCount { get; private set; }
        public int GreatCount { get; private set; }
        public int GoodCount { get; private set; }
        public int MissCount { get; private set; }
        public int TotalNotes { get; private set; }
        public float AccuracyLive
        {
            get
            {
                int total = PerfectCount + GreatCount + GoodCount + MissCount;
                if (total <= 0) return 1f;
                float earned = PerfectCount * 1000f + GreatCount * 700f + GoodCount * 400f;
                return earned / (total * 1000f);
            }
        }
        public float AccuracyFinal
        {
            get
            {
                if (TotalNotes <= 0) return 0f;
                float earned = PerfectCount * 1000f + GreatCount * 700f + GoodCount * 400f;
                return earned / (TotalNotes * 1000f);
            }
        }
        public float Progress => Mathf.Clamp01((Beat - _startBeat) / Mathf.Max(0.1f, _lengthBeats - _startBeat));
        public float SecondsRemaining => Mathf.Max(0f, (_lengthBeats - Beat) * _spb);
        public float RunSpeed => _speed;
        public float PlayerX => _playerX;
        public float PlayerY => _playerY;
        public bool InAir => _inAir;
        public bool IsFalling => _falling;
        public bool IsFinished => _finished;
        public bool IsRunning => _running;
        public float StageTime => _stageTime;
        public float StartBeat => _startBeat;
        public int StartLane => _startLane;
        public float ChartTime => _chartTime;

        // ---------- Configuration / clock ----------
        private GameApp _app;
        private SettingsData _settings;
        private float _spb, _lengthBeats, _rowStep, _jumpAir, _speed, _startBeat, _startSec;
        private float _runTime;     // seconds relative to _startBeat
        private float _chartTime;   // _startSec + _runTime
        private float _beat;
        private float _stageTime;
        private bool _running, _finished, _falling, _resultSent;
        private bool _audioStarted, _audioClockReady;
        private float _clockStartDelay;
        private float _finishDelay;
        private int _lastCountdownPhase = -1;
        private float _fallTime;
        private float _fallVelocity;
        private string _failReason = "";
        private ResultData _pendingResult;

        // ---------- Player ----------
        private Transform _playerRoot;
        private PlayerAvatar _avatar;
        private SpriteRenderer _shadow;
        private float _playerX;
        private float _playerY;
        private float _z;
        private int _startLane;
        private bool _inAir;
        private float _jumpStartBeat = -999f;
        private float _jumpEndBeat = -999f;
        private float _padPrevBeat;
        private const float PlayerXLimit = 3.16f;

        // ---------- Scoring ----------
        private int _score, _combo, _maxCombo;
        private int _perfect, _great, _good, _miss;
        private int _totalNotes;
        private float _hitPulse, _shake, _missFlash;

        // ---------- World ----------
        private Transform _worldRoot, _tileRoot, _noteRoot, _pylonRoot, _moteRoot, _finishRoot;
        private readonly List<TileView> _tiles = new List<TileView>();
        private readonly Dictionary<int, TileView> _tileMap = new Dictionary<int, TileView>();
        private readonly List<KeyValuePair<float, TileView>> _fxEvents = new List<KeyValuePair<float, TileView>>();
        private int _fxCursor;
        private readonly List<NoteView> _noteViews = new List<NoteView>();
        private readonly List<PadVisual> _padVisuals = new List<PadVisual>();
        private readonly HashSet<int> _triggeredPads = new HashSet<int>();
        private readonly List<Transform> _motes = new List<Transform>();
        private readonly List<Vector3> _moteBases = new List<Vector3>();
        private Material _padArrowMat, _finishBeamMat;
        private float _finishZ;
        private bool _finishBurst;
        private Camera _cam;
        private Vector3 _camPos, _camLook;
        private float _camFov = 59f;
        private FxManager _fx;
        private AudioSource _music;
        private bool _usingMetronome;
        private AudioClip _metronomeClip;

        // ---------- Autoplay bot (validation / demo capture) ----------
        private struct AutoTarget { public float beat; public float lane; public string kind; }
        private readonly List<AutoTarget> _autoTargets = new List<AutoTarget>();
        private int _autoTargetIndex;

        // ==================================================================
        // Setup
        // ==================================================================

        public void Initialize(GameApp app, ChartData sourceChart, bool testMode, float requestedStartBeat, bool autoplay)
        {
            _app = app;
            _settings = SaveSystem.Settings;
            Chart = sourceChart.Clone();
            Chart.EnsureDefaults();
            IsTestMode = testMode;
            IsAutoplay = autoplay;
            _lengthBeats = Chart.lengthBeats;
            _rowStep = Chart.rowStepBeats;
            _jumpAir = Chart.jumpAirBeats;
            _spb = Chart.SecondsPerBeat;
            _speed = Chart.RunSpeed;
            _totalNotes = 0;

            // Choose a safe row/lane for the starting position.
            int startRow = 0;
            _startLane = 1;
            if (testMode)
            {
                int wanted = Mathf.Clamp(Chart.RowOfBeat(requestedStartBeat), 0, Chart.RowCount - 1);
                startRow = -1;
                for (int off = 0; off <= 12 && startRow < 0; off++)
                {
                    int r = wanted - off;
                    if (r >= 0 && Chart.MaskAtRow(r) != 0) startRow = r;
                }
                if (startRow < 0)
                {
                    for (int r = wanted + 1; r < Chart.RowCount; r++)
                    {
                        if (Chart.MaskAtRow(r) != 0) { startRow = r; break; }
                    }
                }
                if (startRow < 0) startRow = 0;
            }
            int mask0 = Chart.MaskAtRow(startRow);
            int[] lanePref = { 1, 2, 0, 3 };
            bool laneFound = false;
            foreach (int l in lanePref)
            {
                if ((mask0 & (1 << l)) != 0) { _startLane = l; laneFound = true; break; }
            }
            if (!laneFound)
            {
                for (int l = 0; l < 4; l++) if ((mask0 & (1 << l)) != 0) { _startLane = l; break; }
            }
            _startBeat = Chart.BeatOfRow(startRow);
            _startBeat = Mathf.Clamp(_startBeat, 0f, _lengthBeats - 0.5f);
            _startSec = _startBeat * _spb;
            _beat = _startBeat;
            _padPrevBeat = _startBeat;
            _z = Chart.ZOfBeat(_startBeat);
            _playerX = LaneCenterX(_startLane);
            _playerY = 0f;

            _cam = _app.MainCamera;
            ArtLib.ApplyEnvironment();

            // World root and FX
            _worldRoot = new GameObject("RunnerWorld").transform;
            _worldRoot.SetParent(transform, false);
            _fx = gameObject.AddComponent<FxManager>();
            _fx.Initialize(transform);
            var shader = Resources.Load<Shader>("Shaders/AdditiveFace");
            _padArrowMat = new Material(shader);
            _padArrowMat.mainTexture = ArtLib.Tex("jump_pad");
            _padArrowMat.SetColor("_Color", new Color(1f, 0.87f, 0.48f, 1f));
            _padArrowMat.SetFloat("_Intensity", 1.25f);
            _finishBeamMat = new Material(shader);
            _finishBeamMat.mainTexture = ArtLib.Tex("glow_soft");
            _finishBeamMat.SetColor("_Color", new Color(0.35f, 0.9f, 1f, 0.35f));
            _finishBeamMat.SetFloat("_Intensity", 1.0f);

            BuildWorld(startRow);
            BuildPlayer();
            SetupAudio();
            BuildAutoTargets();

            _lastCountdownPhase = -1;
            _audioStarted = false;
            _audioClockReady = false;
            _clockStartDelay = 0f;
            _resultSent = false;
            _finished = false;
            _falling = false;
            _finishBurst = false;
            _finishDelay = 0f;
            _fxCursor = 0;
            while (_fxCursor < _fxEvents.Count && _fxEvents[_fxCursor].Key < _startBeat) _fxCursor++;

            if (IsTestMode)
            {
                // Start immediately from the chosen row (no countdown).
                _runTime = 0f;
                _running = true;
                _beat = _startBeat;
                _chartTime = _startSec;
                StartMusicNow();
            }
            else
            {
                _runTime = -4f * _spb;
                _running = false;
                _beat = _startBeat + _runTime / _spb;
                _chartTime = _startSec + _runTime;
            }

            // Establish the initial camera pose so nothing pops.
            _camPos = new Vector3(_playerX * 0.42f + Mathf.Sin(_stageTime * 0.35f) * (IsTestMode ? 0f : 0.7f), 6.75f, _z - 8.7f);
            _camLook = new Vector3(_playerX * 0.55f, 1.35f, _z + 8f);
            _camFov = 57f + Mathf.Clamp((_speed - 7f) * 1.15f, -1f, 3.5f);
            ApplyCamera(0f);
            _avatar.SetMode(IsTestMode ? AvatarMode.Run : AvatarMode.Idle);
            RefreshPlayerTransform();
            if (_app.Hud != null) _app.Hud.Refresh(this);
        }

        public static float LaneCenterX(int lane) => (lane - 1.5f) * ChartData.LaneWidth;
        public static int NearestLane(float x) => Mathf.Clamp(Mathf.RoundToInt(x / ChartData.LaneWidth + 1.5f), 0, 3);

        private void BuildPlayer()
        {
            var go = new GameObject("PlayerRoot");
            _playerRoot = go.transform;
            _playerRoot.SetParent(_worldRoot, false);
            _avatar = PlayerAvatar.Create(_playerRoot, "FatFishAvatar");

            var shGo = new GameObject("Shadow");
            shGo.transform.SetParent(_playerRoot, false);
            var sr = shGo.AddComponent<SpriteRenderer>();
            sr.sprite = ArtLib.Spr("glow_soft");
            sr.sharedMaterial = ArtLib.SoftAlphaMat;
            sr.color = new Color(0f, 0f, 0.03f, 0.42f);
            sr.sortingOrder = 4;
            _shadow = sr;
            _avatar.BindShadow(_shadow);
            _avatar.SetMode(AvatarMode.Run);
        }

        private void SetupAudio()
        {
            _music = gameObject.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.loop = false;
            _music.spatialBlend = 0f;
            _music.volume = Mathf.Clamp01(_settings.music) * 0.92f;
            _music.priority = 5;

            AudioClip clip = null;
            _usingMetronome = true;
            if (!string.IsNullOrEmpty(Chart.audioName) && Mathf.Abs(Chart.bpm - Chart.sourceBpm) <= 0.01f)
            {
                clip = _app.Audio.Clip(Chart.audioName);
                if (clip != null) _usingMetronome = false;
            }
            if (clip == null)
            {
                _metronomeClip = AudioManager.CreateClickTrack(Chart.bpm, Chart.lengthBeats + 4f, false, "MetronomeGame");
                clip = _metronomeClip;
            }
            _music.clip = clip;
        }

        private void StartMusicNow()
        {
            _audioStarted = true;
            _audioClockReady = false;
            _clockStartDelay = 0f;
            if (_music == null || _music.clip == null) return;
            if (_startSec > 0.001f)
            {
                _music.timeSamples = Mathf.RoundToInt(Mathf.Min(_startSec, _music.clip.length - 0.1f) * _music.clip.frequency);
            }
            _music.Play();
        }

        // ==================================================================
        // Chart → world
        // ==================================================================

        private void BuildWorld(int startRow)
        {
            _tiles.Clear();
            _tileMap.Clear();
            _fxEvents.Clear();
            _noteViews.Clear();
            _padVisuals.Clear();
            _triggeredPads.Clear();
            _motes.Clear();
            _moteBases.Clear();

            int firstRow = Mathf.Max(0, startRow - 3);
            int lastRow = Chart.RowCount - 1;
            _lengthBeats = Chart.lengthBeats;
            _finishZ = Chart.ZOfBeat(_lengthBeats);

            _tileRoot = new GameObject("Tiles").transform;
            _tileRoot.SetParent(_worldRoot, false);
            _noteRoot = new GameObject("Notes").transform;
            _noteRoot.SetParent(_worldRoot, false);

            var padsByRow = new Dictionary<int, List<PadData>>();
            if (Chart.pads != null)
            {
                for (int i = 0; i < Chart.pads.Length; i++)
                {
                    var p = Chart.pads[i];
                    if (p == null) continue;
                    float center = p.beat + _rowStep * 0.5f;
                    if (center < _startBeat - 0.001f) continue;
                    int row = Mathf.RoundToInt(p.beat / _rowStep);
                    List<PadData> list;
                    if (!padsByRow.TryGetValue(row, out list)) { list = new List<PadData>(); padsByRow[row] = list; }
                    list.Add(p);
                }
            }

            for (int r = firstRow; r <= lastRow; r++)
            {
                int mask = Chart.MaskAtRow(r);
                if (mask == 0) continue;
                string fxs = Chart.FxAt(r);
                for (int lane = 0; lane < 4; lane++)
                {
                    if ((mask & (1 << lane)) == 0) continue;
                    char kind = fxs[lane];
                    if (kind != 'D' && kind != 'U') kind = 'S';
                    bool isPad = false;
                    List<PadData> padList;
                    if (padsByRow.TryGetValue(r, out padList))
                    {
                        for (int k = 0; k < padList.Count; k++) if (padList[k].lane == lane) { isPad = true; break; }
                    }

                    var root = new GameObject("Tile_" + r + "_" + lane);
                    root.transform.SetParent(_tileRoot, false);
                    Vector3 basePos = new Vector3(LaneCenterX(lane), 0f, r * ChartData.RowDepth + ChartData.RowDepth * 0.5f);
                    root.transform.localPosition = basePos;
                    ArtLib.Cube(root.transform, "Body", ArtLib.TileCube(kind.ToString()), new Vector3(0f, -0.29f, 0f),
                        new Vector3(1.94f, 0.58f, 1.94f), Quaternion.identity);
                    ArtLib.TopQuad(root.transform, "TopFace", ArtLib.TileFace(isPad ? "PAD" : kind.ToString()), new Vector3(0f, 0.013f, 0f),
                        new Vector2(1.94f, 1.94f));
                    if (kind == 'D') ArtLib.TopQuad(root.transform, "DropMark", ArtLib.TileFace("D"), new Vector3(0f, 0.016f, 0f), new Vector2(1.94f, 1.94f));
                    var tv = new TileView
                    {
                        go = root, tr = root.transform, row = r, lane = lane, kind = kind, basePos = basePos,
                        seed = r * 0.731f + lane * 1.913f
                    };
                    _tiles.Add(tv);
                    _tileMap[r * 4 + lane] = tv;
                    if (kind == 'D' || kind == 'U')
                    {
                        float triggerBeat = Chart.BeatOfRow(r) + (kind == 'D' ? 0.76f : 0.55f) * _rowStep;
                        _fxEvents.Add(new KeyValuePair<float, TileView>(triggerBeat, tv));
                    }

                    if (isPad)
                    {
                        var arrow = new GameObject("PadArrow");
                        arrow.transform.SetParent(root.transform, false);
                        arrow.transform.localPosition = new Vector3(0f, 0.030f, 0f);
                        arrow.transform.localScale = new Vector3(1.72f, 1f, 1.72f);
                        arrow.AddComponent<MeshFilter>().sharedMesh = ArtLib.QuadMesh;
                        var mr = arrow.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = _padArrowMat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                        var halo = ArtLib.AddSpriteChild(root.transform, "PadHalo", "glow_soft",
                            new Color(1f, 0.82f, 0.36f, 0.42f), new Vector3(0f, 0.08f, 0f), 2.9f, 8, ArtLib.GlowMat("glow_soft"));
                        halo.transform.localScale = new Vector3(2.9f, 1.8f, 1f);
                        _padVisuals.Add(new PadVisual
                        {
                            index = _padVisuals.Count, data = padList.Find(p => p.lane == lane), row = r, lane = lane,
                            arrow = arrow.transform, halo = halo, phase = r * 0.87f + lane
                        });
                    }
                }
            }
            _fxEvents.Sort((a, b) => a.Key.CompareTo(b.Key));

            // Light crystals
            if (Chart.notes != null)
            {
                var sortedNotes = new List<NoteData>(Chart.notes);
                sortedNotes.Sort((a, b) => a.beat.CompareTo(b.beat));
                for (int i = 0; i < sortedNotes.Count; i++)
                {
                    var n = sortedNotes[i];
                    if (n.beat < _startBeat - 0.35f) continue;
                    if (n.beat > _lengthBeats + 0.01f) continue;
                    var root = new GameObject("Note_" + i + "_" + n.color);
                    root.transform.SetParent(_noteRoot, false);
                    float y = n.height;
                    root.transform.localPosition = new Vector3(LaneCenterX(n.lane), y, Chart.ZOfBeat(n.beat));
                    Color main = n.color == 0 ? Palette.Cyan : Palette.Red;
                    var cube = ArtLib.Cube(root.transform, "CrystalCube", ArtLib.NoteCube(n.color), Vector3.zero,
                        new Vector3(0.56f, 0.56f, 0.56f), Quaternion.Euler(35f, 45f, 0f));
                    var halo = ArtLib.AddSpriteChild(root.transform, "Halo", "glow_soft", new Color(main.r, main.g, main.b, 0.50f),
                        new Vector3(0f, 0f, 0.05f), 3.25f, 10, ArtLib.GlowMat("glow_soft"));
                    var core = ArtLib.AddSpriteChild(root.transform, "CrystalFace", n.color == 0 ? "note_blue" : "note_red",
                        Color.white, new Vector3(0f, 0f, -0.05f), 0.68f, 12);
                    _noteViews.Add(new NoteView
                    {
                        index = i, data = n, go = root, tr = root.transform, cube = cube.transform,
                        halo = halo, core = core, state = 0, baseY = y, phase = i * 0.73f, mainColor = main
                    });
                }
            }
            _totalNotes = _noteViews.Count;

            BuildDecor(firstRow, lastRow);
            if (_app.Hud != null) _app.Hud.SetChart(Chart);
        }

        private void BuildDecor(int firstRow, int lastRow)
        {
            _pylonRoot = new GameObject("SideLights").transform;
            _pylonRoot.SetParent(_worldRoot, false);
            for (int r = Mathf.Max(0, firstRow - 4); r <= lastRow; r += 8)
            {
                float z = r * ChartData.RowDepth + 1f;
                for (int side = 0; side < 2; side++)
                {
                    float x = side == 0 ? -5.35f : 5.35f;
                    Color c = side == 0 ? Palette.Cyan : Palette.HotPink;
                    var p = ArtLib.Cube(_pylonRoot, "Pylon", ArtLib.PylonMat(side), new Vector3(x, 0.15f, z),
                        new Vector3(0.14f, 1.35f, 0.32f), Quaternion.identity);
                    var glow = ArtLib.AddSpriteChild(p.transform, "Bloom", "glow_soft", new Color(c.r, c.g, c.b, 0.42f),
                        new Vector3(0f, 1.8f, 0f), 3.6f, 2, ArtLib.GlowMat("glow_soft"));
                    // sprites are sorted in screen space; keep this bloom gently elliptical
                    glow.transform.localScale = new Vector3(2.6f, 4.2f, 1f);
                    if (side == 1)
                    {
                        var e = ArtLib.Cube(_pylonRoot, "PylonCap", ArtLib.PylonMat(0), new Vector3(x, 0.86f, z),
                            new Vector3(0.22f, 0.12f, 0.4f), Quaternion.identity);
                    }
                }
            }

            // Finish gate
            _finishRoot = new GameObject("FinishGate").transform;
            _finishRoot.SetParent(_worldRoot, false);
            _finishRoot.localPosition = new Vector3(0f, 0f, _finishZ + 2.0f);
            ArtLib.Cube(_finishRoot, "LeftPillar", ArtLib.PylonMat(0), new Vector3(-4.85f, 2.55f, 0f), new Vector3(0.34f, 5.1f, 0.34f), Quaternion.identity);
            ArtLib.Cube(_finishRoot, "RightPillar", ArtLib.PylonMat(1), new Vector3(4.85f, 2.55f, 0f), new Vector3(0.34f, 5.1f, 0.34f), Quaternion.identity);
            ArtLib.Cube(_finishRoot, "TopBeam", ArtLib.PylonMat(0), new Vector3(0f, 5.12f, 0f), new Vector3(10.04f, 0.32f, 0.36f), Quaternion.identity);
            ArtLib.Cube(_finishRoot, "TopBeamWarm", ArtLib.PylonMat(1), new Vector3(0f, 5.38f, 0f), new Vector3(6.6f, 0.10f, 0.22f), Quaternion.identity);
            var beam = new GameObject("FinishBeam");
            beam.transform.SetParent(_finishRoot, false);
            beam.transform.localPosition = new Vector3(0f, 2.7f, 0f);
            beam.transform.localScale = new Vector3(9.6f, 5.5f, 1f);
            var bsr = beam.AddComponent<SpriteRenderer>();
            bsr.sprite = ArtLib.Spr("glow_soft");
            bsr.sharedMaterial = ArtLib.GlowMat("glow_soft");
            bsr.color = new Color(0.38f, 0.82f, 1f, 0.26f);
            bsr.sortingOrder = 1;
            var haloA = ArtLib.AddSpriteChild(_finishRoot, "GateGlowL", "glow_soft", new Color(0.26f, 0.86f, 1f, 0.55f), new Vector3(-4.85f, 2.7f, 0f), 3.5f, 3, ArtLib.GlowMat("glow_soft"));
            haloA.transform.localScale = new Vector3(2.8f, 6.2f, 1f);
            var haloB = ArtLib.AddSpriteChild(_finishRoot, "GateGlowR", "glow_soft", new Color(1f, 0.3f, 0.48f, 0.52f), new Vector3(4.85f, 2.7f, 0f), 3.5f, 3, ArtLib.GlowMat("glow_soft"));
            haloB.transform.localScale = new Vector3(2.8f, 6.2f, 1f);

            // Dust motes for a real sense of speed
            _moteRoot = new GameObject("SpeedMotes").transform;
            _moteRoot.SetParent(_worldRoot, false);
            Color[] cols = { Palette.Cyan, Palette.Pink, Palette.Blue, Palette.Violet, Color.white };
            for (int i = 0; i < 54; i++)
            {
                var go = new GameObject("Mote");
                go.transform.SetParent(_moteRoot, false);
                Vector3 basePos = new Vector3(Random.Range(-15f, 15f), Random.Range(-1.0f, 13f), _z + Random.Range(-8f, 95f));
                go.transform.localPosition = basePos;
                float sc = Random.Range(0.10f, 0.36f);
                go.transform.localScale = new Vector3(sc, sc, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtLib.Spr("glow_soft");
                sr.sharedMaterial = ArtLib.GlowMat("glow_soft");
                Color c = cols[i % cols.Length];
                float a = Random.Range(0.22f, 0.58f);
                sr.color = new Color(c.r, c.g, c.b, a);
                sr.sortingOrder = 3;
                _motes.Add(go.transform);
                _moteBases.Add(basePos);
            }
        }

        // ==================================================================
        // Autoplay targets
        // ==================================================================

        private void BuildAutoTargets()
        {
            _autoTargets.Clear();
            _autoTargetIndex = 0;
            if (!IsAutoplay) return;
            var temp = new List<AutoTarget>();
            for (int i = 0; i < _noteViews.Count; i++)
            {
                var n = _noteViews[i].data;
                if (n.height < 1.9f && n.beat >= _startBeat - 0.001f)
                    temp.Add(new AutoTarget { beat = n.beat, lane = n.lane, kind = "note" });
            }
            for (int i = 0; i < _padVisuals.Count; i++)
            {
                var p = _padVisuals[i].data;
                float center = p.beat + _rowStep * 0.5f;
                if (center < _startBeat - 0.001f) continue;
                temp.Add(new AutoTarget { beat = center, lane = p.lane, kind = "pad" });
                temp.Add(new AutoTarget { beat = center + _jumpAir, lane = p.lane, kind = "land" });
            }
            temp.Sort((a, b) => a.beat.CompareTo(b.beat));
            for (int i = 0; i < temp.Count; i++)
            {
                if (_autoTargets.Count == 0 || Mathf.Abs(_autoTargets[_autoTargets.Count - 1].beat - temp[i].beat) > 0.0005f ||
                    _autoTargets[_autoTargets.Count - 1].lane != temp[i].lane)
                    _autoTargets.Add(temp[i]);
            }
        }

        // ==================================================================
        // Frame update
        // ==================================================================

        private void Update()
        {
            if (_app == null || _app.State != AppState.Playing) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            dt = Mathf.Min(dt, 0.08f);
            _stageTime += dt;
            _hitPulse = Mathf.Max(0f, _hitPulse - dt * 4.8f);
            _missFlash = Mathf.Max(0f, _missFlash - dt * 3.8f);
            _shake = Mathf.Max(0f, _shake - dt * 0.52f * Mathf.Max(0.05f, _shake));
            _fx.Tick(dt);
            UpdateMotes(dt);
            UpdatePadVisuals(dt);
            UpdateTiles(dt);

            if (!_running)
            {
                UpdateCountdown(dt);
                UpdateNotesVisuals(dt);
                RefreshPlayerTransform();
                UpdateCamera(dt);
                PushHud();
                return;
            }

            if (_finished)
            {
                _finishDelay -= dt;
                UpdateNotesVisuals(dt);
                RefreshPlayerTransform();
                UpdateCamera(dt);
                if (_finishDelay <= 0f && !_resultSent)
                {
                    _resultSent = true;
                    FreezeForResult();
                    if (_pendingResult != null) _app.NotifyRunFinished(this, _pendingResult);
                }
                PushHud();
                return;
            }

            if (_falling)
            {
                TickFalling(dt);
                UpdateNotesVisuals(dt);
                UpdateCamera(dt);
                PushHud();
                return;
            }

            // ---- timeline ----
            AdvanceClock(dt);
            _beat = _chartTime / _spb;
            float judgeNow = _chartTime - _settings.OffsetSec;
            _z = Chart.ZOfBeat(_beat);

            // ---- lateral input ----
            float moveSpeed = GameConstants.BaseMoveSpeed * _settings.sensitivity;
            if (IsAutoplay)
            {
                while (_autoTargetIndex < _autoTargets.Count && _autoTargets[_autoTargetIndex].beat < _beat - 0.02f) _autoTargetIndex++;
                float desiredX;
                if (_autoTargetIndex < _autoTargets.Count) desiredX = LaneCenterX((int)_autoTargets[_autoTargetIndex].lane);
                else desiredX = LaneCenterX(1);
                _playerX = Mathf.MoveTowards(_playerX, desiredX, moveSpeed * dt);
            }
            else
            {
                float axis = 0f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) axis += 1f;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) axis -= 1f;
                _playerX += axis * moveSpeed * dt;
                _playerX = Mathf.Clamp(_playerX, -PlayerXLimit, PlayerXLimit);
            }
            int nearest = NearestLane(_playerX);

            // ---- jump pads (crossing the row centre) ----
            if (!_inAir)
            {
                for (int i = 0; i < _padVisuals.Count; i++)
                {
                    var pv = _padVisuals[i];
                    float center = pv.data.beat + _rowStep * 0.5f;
                    if (_triggeredPads.Contains(i)) continue;
                    if (_padPrevBeat < center - 0.0001f && _beat >= center - 0.0001f && nearest == pv.lane && Mathf.Abs(_playerX - LaneCenterX(pv.lane)) <= ChartData.LaneWidth * 0.52f)
                    {
                        _triggeredPads.Add(i);
                        StartJump(center);
                        pv.flash = 1f;
                    }
                }
            }
            _padPrevBeat = _beat;

            // ---- vertical jump arc / landing ----
            if (_inAir)
            {
                float u = Mathf.InverseLerp(_jumpStartBeat, _jumpEndBeat, _beat);
                _playerY = GameConstants.JumpHeight * 4f * u * (1f - u);
                if (_beat >= _jumpEndBeat - 0.0001f)
                {
                    _inAir = false;
                    _playerY = 0f;
                    _avatar.SetMode(AvatarMode.Run);
                    var landPos = new Vector3(_playerX, 0.02f, _z);
                    _fx.SpawnLand(landPos);
                    _app.Audio.PlaySfx("sfx_land", 0.65f);
                    if (!Chart.HasTile(Chart.RowOfBeat(_beat), NearestLane(_playerX)))
                    {
                        BeginFall("落在虚空之中");
                    }
                }
            }
            else
            {
                _playerY = 0f;
            }

            // ---- autoplay hits ----
            if (IsAutoplay && !_falling)
            {
                for (int i = 0; i < _noteViews.Count; i++)
                {
                    var nv = _noteViews[i];
                    if (nv.state != 0) continue;
                    float nt = nv.data.beat * _spb;
                    if (judgeNow >= nt - 0.006f && judgeNow <= nt + GameConstants.GoodWindow + 0.01f)
                    {
                        bool airOk = nv.data.height < 1.9f || _inAir;
                        if (nearest == nv.data.lane && airOk && Mathf.Abs(_playerX - LaneCenterX(nv.data.lane)) <= ChartData.LaneWidth * 0.55f)
                        {
                            HitNote(nv, judgeNow - nt);
                        }
                    }
                }
            }

            // ---- manual hands ----
            if (!IsAutoplay && !_falling)
            {
                if (Input.GetMouseButtonDown(0)) ProcessHand(0, judgeNow, nearest);
                if (Input.GetMouseButtonDown(1)) ProcessHand(1, judgeNow, nearest);
            }

            // ---- ground support ----
            if (!_inAir && !_falling)
            {
                int row = Chart.RowOfBeat(_beat);
                if (row >= 0 && !Chart.HasTile(row, nearest))
                {
                    BeginFall("踩空，坠入虚空");
                }
            }

            // ---- tile FX triggers ----
            while (_fxCursor < _fxEvents.Count && _fxEvents[_fxCursor].Key <= _beat)
            {
                _fxEvents[_fxCursor].Value.Trigger();
                _fxCursor++;
            }

            // ---- automatic misses ----
            if (!_falling)
            {
                for (int i = 0; i < _noteViews.Count; i++)
                {
                    var nv = _noteViews[i];
                    if (nv.state == 0)
                    {
                        float nt = nv.data.beat * _spb;
                        if (judgeNow > nt + GameConstants.GoodWindow)
                        {
                            MissNote(nv);
                        }
                    }
                }
            }

            // ---- finish ----
            if (!_falling && _beat >= _lengthBeats && !_finished)
            {
                FinishRun();
            }

            RefreshPlayerTransform();
            UpdateNotesVisuals(dt);
            UpdateCamera(dt);
            PushHud();
        }

        private void AdvanceClock(float dt)
        {
            if (_audioStarted && _music != null && _music.isPlaying)
            {
                if (_audioClockReady)
                {
                    float t = _music.time - _startSec;
                    if (t > _runTime - 0.35f && t < _runTime + 0.75f) _runTime = t;
                    else _runTime += dt;
                }
                else
                {
                    _runTime += dt;
                    _clockStartDelay += dt;
                    if (_clockStartDelay >= 0.06f) _audioClockReady = true;
                }
            }
            else
            {
                _runTime += dt;
            }
            _chartTime = _startSec + _runTime;
        }

        private void UpdateCountdown(float dt)
        {
            _runTime += dt;
            _chartTime = _startSec + _runTime;
            _beat = _chartTime / _spb;
            float remainingBeats = -_runTime / _spb;
            if (remainingBeats > 0f)
            {
                int phase = Mathf.Clamp(Mathf.FloorToInt((remainingBeats - 0.0001f)), 0, 3);
                if (phase != _lastCountdownPhase)
                {
                    _lastCountdownPhase = phase;
                    string label = phase == 0 ? "GO!" : phase.ToString();
                    if (_app.Hud != null) _app.Hud.ShowCountdown(label);
                    _app.Audio.PlaySfx(phase == 0 ? "sfx_start" : "sfx_count", phase == 0 ? 0.7f : 0.62f);
                }
            }
            if (_runTime >= 0f)
            {
                _runTime = 0f;
                _chartTime = _startSec;
                _beat = _startBeat;
                _padPrevBeat = _startBeat;
                _running = true;
                _avatar.SetMode(AvatarMode.Run);
                StartMusicNow();
            }
        }

        private void StartJump(float centerBeat)
        {
            _inAir = true;
            _jumpStartBeat = centerBeat;
            _jumpEndBeat = centerBeat + _jumpAir;
            _playerY = 0f;
            _avatar.SetMode(AvatarMode.Jump);
            _avatar.TriggerHand(0); // little stylish spin-up with the blue saber
            _app.Audio.PlaySfx("sfx_jump", 0.82f);
            var pos = new Vector3(_playerX, 0.05f, _z);
            _fx.SpawnPad(pos);
            _fx.SpawnJumpDust(pos);
            _shake = Mathf.Max(_shake, 0.075f);
        }

        // ==================================================================
        // Judging
        // ==================================================================

        private void ProcessHand(int color, float judgeNow, int nearest)
        {
            _avatar.TriggerHand(color);
            _app.Audio.PlaySfx(color == 0 ? "sfx_slash_blue" : "sfx_slash_red", 0.55f);
            NoteView best = null;
            float bestAbs = float.MaxValue;
            float bestDt = 0f;
            for (int i = 0; i < _noteViews.Count; i++)
            {
                var nv = _noteViews[i];
                if (nv.state != 0 || nv.data.color != color || nv.data.lane != nearest) continue;
                bool airOk = nv.data.height < 1.9f || (_inAir && _playerY > 0.22f);
                if (!airOk) continue;
                float dt = judgeNow - nv.data.beat * _spb;
                float adt = Mathf.Abs(dt);
                if (adt <= GameConstants.GoodWindow && adt < bestAbs)
                {
                    best = nv;
                    bestAbs = adt;
                    bestDt = dt;
                }
            }
            if (best != null)
            {
                HitNote(best, bestDt);
            }
            else
            {
                // Empty swing: small, non-punishing feedback at the hand.
                Vector3 handPos = _playerRoot.position + new Vector3(color == 0 ? -0.9f : 0.9f, 1.35f, 0f);
                _fx.SpawnMiss(handPos);
            }
        }

        private void HitNote(NoteView nv, float deltaSec)
        {
            if (nv.state != 0) return;
            float adt = Mathf.Abs(deltaSec);
            Judgement j = adt <= GameConstants.PerfectWindow ? Judgement.Perfect :
                (adt <= GameConstants.GreatWindow ? Judgement.Great : Judgement.Good);
            int baseScore;
            if (j == Judgement.Perfect) { _perfect++; _score += GameConstants.ScorePerfect; baseScore = GameConstants.ScorePerfect; }
            else if (j == Judgement.Great) { _great++; _score += GameConstants.ScoreGreat; baseScore = GameConstants.ScoreGreat; }
            else { _good++; _score += GameConstants.ScoreGood; baseScore = GameConstants.ScoreGood; }
            _combo++;
            if (_combo > _maxCombo) _maxCombo = _combo;
            nv.state = 1;
            nv.stateTime = 0f;
            Vector3 pos = nv.tr.position;
            Color c = nv.mainColor;
            _fx.SpawnHit(pos, nv.data.color, j, _playerRoot.position);
            _fx.SpawnLand(new Vector3(pos.x, pos.y - 0.2f, pos.z));
            if (!IsAutoplay || !_isSilentAuto)
            {
                _app.Audio.PlaySfx(j == Judgement.Perfect ? "sfx_hit_perfect" : (j == Judgement.Great ? "sfx_hit_great" : "sfx_hit_good"), 0.82f);
            }
            _shake = Mathf.Max(_shake, j == Judgement.Perfect ? 0.085f : 0.055f);
            _hitPulse = 1f;
            nv.go.SetActive(false);
            if (_app.Hud != null) _app.Hud.ShowJudgement(j, _combo, baseScore);
        }

        private bool _isSilentAuto;

        private void MissNote(NoteView nv)
        {
            if (nv.state != 0) return;
            nv.state = 2;
            nv.stateTime = 0f;
            _miss++;
            _combo = 0;
            if (nv.halo != null) nv.halo.enabled = false;
            _fx.SpawnMiss(nv.tr.position);
            _app.Audio.PlaySfx("sfx_miss", 0.7f);
            _shake = Mathf.Max(_shake, 0.055f);
            _missFlash = 1f;
            if (_app.Hud != null) _app.Hud.ShowJudgement(Judgement.Miss, 0, 0);
        }

        // ==================================================================
        // Falling / finishing
        // ==================================================================

        private void BeginFall(string reason)
        {
            if (_falling || _finished) return;
            _falling = true;
            _failReason = reason;
            _fallTime = 0f;
            _fallVelocity = _inAir ? -1.5f : -1.0f;
            _inAir = false;
            _avatar.SetMode(AvatarMode.Fall);
            _shake = Mathf.Max(_shake, 0.18f);
            _app.Audio.PlaySfx("sfx_fall", 0.9f);
            _app.Audio.StopPreview();
            if (_app.Hud != null) _app.Hud.ShowCountdown("");
        }

        private void TickFalling(float dt)
        {
            _fallTime += dt;
            _fallVelocity -= 25f * dt;
            _playerY += _fallVelocity * dt;
            _runTime += dt * Mathf.Lerp(0.8f, 0.12f, Mathf.Clamp01(_fallTime / 0.8f));
            _chartTime = _startSec + _runTime;
            _z = Chart.ZOfBeat(_beat); // horizontal advance stops once falling; only visual drop matters
            if (_music != null && _music.isPlaying)
            {
                float u = Mathf.Clamp01(_fallTime / 0.9f);
                _music.pitch = Mathf.Lerp(1f, 0.52f, u);
                _music.volume = Mathf.Clamp01(_settings.music) * 0.92f * Mathf.Lerp(1f, 0.18f, u);
            }
            UpdateNotesVisuals(dt);
            if (_fallTime >= 0.92f && !_resultSent)
            {
                var res = BuildResult(false, true, _failReason);
                _resultSent = true;
                _app.NotifyRunFailed(this, res);
            }
        }

        private void FinishRun()
        {
            if (_finished || _resultSent) return;
            _finished = true;
            _finishDelay = IsTestMode ? 0.35f : 0.65f;
            _avatar.SetMode(AvatarMode.Run);
            _finishBurst = true;
            var center = new Vector3(_playerX, 2.2f, _z + 2.0f);
            _fx.SpawnFinishConfetti(center);
            _fx.SpawnPad(new Vector3(_playerX, 0f, _z + 1.0f));
            _app.Audio.PlaySfx("sfx_start", 0.8f);
            var res = BuildResult(true, false, "");
            res.newBest = SaveSystem.RecordBest(res);
            _pendingResult = res;
            _resultSent = false;
        }

        private ResultData BuildResult(bool finished, bool failed, string reason)
        {
            int total = Mathf.Max(1, _totalNotes);
            float earned = _perfect * 1000f + _great * 700f + _good * 400f;
            float acc = earned / (total * 1000f);
            var res = new ResultData
            {
                chart = Chart, finished = finished, failed = failed, failReason = reason, isTest = IsTestMode,
                score = _score, accuracy = acc, maxCombo = _maxCombo, perfect = _perfect, great = _great,
                good = _good, miss = _miss, totalNotes = _totalNotes, fullCombo = finished && _miss == 0,
                derivedRank = ResultData.RankFromAccuracy(acc, failed)
            };
            return res;
        }

        /// <summary>Called by App just before displaying the result overlay so the world freezes gracefully.</summary>
        public void FreezeForResult()
        {
            if (_music != null) _music.Pause();
        }

        public void PauseAudio() { if (_music != null) _music.Pause(); }
        public void ResumeAudio() { if (_music != null) _music.UnPause(); }

        public void ApplyLiveSettings()
        {
            _settings = SaveSystem.Settings;
            if (_music != null && !_falling)
            {
                _music.volume = Mathf.Clamp01(_settings.music) * 0.92f;
            }
        }

        public string FailReason => _failReason;
        public bool UsingMetronome => _usingMetronome;

        // ==================================================================
        // Visual updates
        // ==================================================================

        private void PushHud()
        {
            if (_app.Hud != null) _app.Hud.Refresh(this);
        }

        private void RefreshPlayerTransform()
        {
            if (_playerRoot == null) return;
            _playerRoot.position = new Vector3(_playerX, _playerY, _z);
            if (_inAir)
            {
                _avatar.SetMode(AvatarMode.Jump);
            }
            else if (_falling)
            {
                _avatar.SetMode(AvatarMode.Fall);
            }
            else if (_running && !_finished)
            {
                _avatar.SetMode(AvatarMode.Run);
            }
            else if (!_running)
            {
                _avatar.SetMode(AvatarMode.Idle);
            }
        }

        private void UpdateTiles(float dt)
        {
            for (int i = 0; i < _tiles.Count; i++)
            {
                var t = _tiles[i];
                if (t.active && t.triggered) t.Tick(dt);
            }
        }

        private void UpdatePadVisuals(float dt)
        {
            for (int i = 0; i < _padVisuals.Count; i++)
            {
                var pv = _padVisuals[i];
                if (pv.arrow == null) continue;
                pv.flash = Mathf.Max(0f, pv.flash - dt * 2.5f);
                float s = 1.72f + 0.075f * Mathf.Sin(_stageTime * 6.2f + pv.phase) + pv.flash * 0.25f;
                pv.arrow.localScale = new Vector3(s, 1f, s);
                if (pv.halo != null)
                {
                    float pulse = 0.42f + 0.12f * Mathf.Sin(_stageTime * 5.0f + pv.phase) + pv.flash * 0.25f;
                    pv.halo.color = new Color(1f, 0.82f, 0.36f, pulse);
                }
            }
        }

        private void UpdateNotesVisuals(float dt)
        {
            float camZ = _cam != null ? _cam.transform.position.z : _z - 8f;
            for (int i = 0; i < _noteViews.Count; i++)
            {
                var nv = _noteViews[i];
                if (nv.state == 0)
                {
                    if (nv.tr.position.z > camZ - 3f && nv.tr.position.z < camZ + 82f)
                    {
                        float bobY = nv.baseY + Mathf.Sin(_stageTime * 2.6f + nv.phase) * 0.075f;
                        nv.tr.position = new Vector3(LaneCenterX(nv.data.lane), bobY, Chart.ZOfBeat(nv.data.beat));
                        if (nv.cube != null) nv.cube.localRotation = Quaternion.Euler(35f, 45f + _stageTime * 58f + nv.phase * 30f, 0f);
                        if (nv.halo != null)
                        {
                            float sc = 3.25f + 0.16f * Mathf.Sin(_stageTime * 4.0f + nv.phase);
                            nv.halo.transform.localScale = new Vector3(sc, sc, 1f);
                            Color c = nv.mainColor;
                            c.a = 0.48f + 0.10f * Mathf.Sin(_stageTime * 4.2f + nv.phase);
                            nv.halo.color = c;
                        }
                    }
                }
                else if (nv.state == 2)
                {
                    nv.stateTime += dt;
                    float u = Mathf.Clamp01(nv.stateTime / 0.28f);
                    nv.tr.localScale = Vector3.one * Mathf.Lerp(1f, 0.25f, u);
                    if (nv.cube != null) nv.cube.Rotate(0f, 260f * dt, 180f * dt, Space.Self);
                    Color c = Color.Lerp(Color.white, new Color(0.55f, 0.6f, 0.72f, 0.3f), u);
                    if (nv.core != null) nv.core.color = c;
                    if (u >= 1f)
                    {
                        nv.state = 3;
                        nv.go.SetActive(false);
                    }
                }
            }
        }

        private void UpdateMotes(float dt)
        {
            if (_cam == null) return;
            float cz = _cam.transform.position.z;
            for (int i = 0; i < _motes.Count; i++)
            {
                var tr = _motes[i];
                if (tr == null) continue;
                Vector3 p = tr.localPosition;
                if (p.z < cz - 11f)
                {
                    p.z += 103f;
                    p.x = Random.Range(-16f, 16f);
                    p.y = Random.Range(-1f, 14f);
                    tr.localPosition = p;
                }
            }
        }

        private void UpdateCamera(float dt)
        {
            if (_cam == null) return;
            float tx, ty, tz, lx, ly, lz, fov;
            if (!_running)
            {
                tx = _playerX * 0.36f + Mathf.Sin(_stageTime * 0.45f) * 0.8f;
                ty = 6.45f + Mathf.Sin(_stageTime * 0.6f) * 0.18f;
                tz = _z - 8.25f;
                lx = _playerX * 0.48f;
                ly = 1.52f;
                lz = _z + 7.2f;
                fov = 55.5f;
            }
            else
            {
                float pxc = _playerX * 0.42f;
                tx = pxc;
                ty = 6.95f + _playerY * 0.22f;
                tz = _z - 8.7f;
                lx = _playerX * 0.56f;
                ly = 1.32f + _playerY * 0.28f;
                lz = _z + 8.0f;
                fov = 57f + Mathf.Clamp((_speed - 7f) * 1.18f, -1f, 3.8f) + (_inAir ? 1.1f : 0f) + Mathf.Min(_combo, 40) * 0.025f;
                if (_finished) fov += 2.2f;
                if (_falling) fov -= 3.0f;
            }
            float k = 1f - Mathf.Exp(-dt * 7.5f);
            _camPos.x = Mathf.Lerp(_camPos.x, tx, k);
            _camPos.y = Mathf.Lerp(_camPos.y, ty, k * 0.8f);
            _camPos.z = Mathf.Lerp(_camPos.z, tz, 1f - Mathf.Exp(-dt * 16f));
            _camLook.x = Mathf.Lerp(_camLook.x, lx, k);
            _camLook.y = Mathf.Lerp(_camLook.y, ly, k * 0.85f);
            _camLook.z = Mathf.Lerp(_camLook.z, lz, k);
            _camFov = Mathf.Lerp(_camFov, fov, 1f - Mathf.Exp(-dt * 4.5f));
            ApplyCamera(dt);
        }

        private void ApplyCamera(float dt)
        {
            if (_cam == null) return;
            float sh = _shake * (_settings != null ? _settings.shake : 1f);
            float ox = (Mathf.PerlinNoise(Time.unscaledTime * 43f, 1.7f) - 0.5f) * 2f * sh;
            float oy = (Mathf.PerlinNoise(Time.unscaledTime * 39f, 8.3f) - 0.5f) * 2f * sh;
            Vector3 pos = _camPos + new Vector3(ox, oy, 0f);
            _cam.transform.position = pos;
            Vector3 dir = _camLook - pos;
            if (dir.sqrMagnitude > 0.0001f)
            {
                _cam.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up) *
                    Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 27f) * sh * 2.2f);
            }
            _cam.fieldOfView = _camFov;
        }

        private void OnDestroy()
        {
            // Cleanup any material instances we created for this run.
            if (_padArrowMat != null) Destroy(_padArrowMat);
            if (_finishBeamMat != null) Destroy(_finishBeamMat);
            if (_metronomeClip != null) Destroy(_metronomeClip);
        }
    }
}
