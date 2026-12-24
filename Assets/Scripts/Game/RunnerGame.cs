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
        /// <summary>Dev-QA only: force one visible swing so the effect can be captured deterministically.</summary>
        public void DevTriggerSlash(int color) { if (_avatar != null) _avatar.TriggerHand(color); }
        public void DevV53SetAttackPhase(float leftPhase, float rightPhase) { if (_avatar != null) _avatar.DevV53SetAttackPhase(leftPhase, rightPhase); }
        public void DevV53SpawnShardsForShot()
        {
            if (_fx == null || _playerRoot == null) return;
            _fx.ClearAll();
            _fx.SpawnShatter(_playerRoot.position + new Vector3(0f, 1.2f, -0.15f), 0, Judgement.Perfect);
        }
        public string DevV53ShardProbe() { return _fx == null ? "no-fx" : "shards=" + _fx.ActiveShardCountForQA + " lastSize=" + _fx.LastShardSize.ToString("0.000"); }
        public void DevV53ClearFxForShot() { if (_fx != null) _fx.ClearAll(); }
        // These read-only surface properties are bound to the live private state fields.
        public float Beat => _beat;
        public int Score => _score;
        public int Combo => _combo;
        public int MaxCombo => _maxCombo;
        public int PerfectCount => _perfect;
        public int GreatCount => _great;
        public int GoodCount => _good;
        public int BadCount => _bad;
        public int MissCount => _miss;
        public int TotalNotes => _totalNotes;
        public int JudgedCount => _perfect + _great + _good + _bad + _miss;
        /// <summary>Real-time HUD accuracy: weighted accuracy of only the notes judged so far (denominator = judged count).</summary>
        public float AccuracyLive => ComputeLiveAccuracy(_perfect, _great, _good, JudgedCount);
        public static float ComputeLiveAccuracy(int perfect, int great, int good, int judged)
        {
            if (judged <= 0) return 0f;
            return (perfect * 1f + great * 0.8f + good * 0.65f) / judged;
        }
        /// <summary>Final accuracy: weighted accuracy over the whole chart's note count (used by score & result).</summary>
        public float AccuracyFinal
        {
            get
            {
                if (TotalNotes <= 0) return 0f;
                return (PerfectCount * 1f + GreatCount * 0.8f + GoodCount * 0.65f) / TotalNotes;
            }
        }
        public float Progress => Mathf.Clamp01((Beat - _startBeat) / Mathf.Max(0.1f, _lengthBeats - _startBeat));
        public float SecondsRemaining => Mathf.Max(0f, Chart.SecondsAtBeat(_lengthBeats) - Chart.SecondsAtBeat(Beat));
        public float RunSpeed => _speed;
        public float PlaybackSpeed => _playbackSpeed;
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
        private float _lengthBeats, _rowStep, _speed, _startBeat, _startSec;
        private float _playbackSpeed = 1f;
        private float _musicOffsetSec;
        private float _runTime;     // seconds relative to _startBeat
        private float _chartTime;   // _startSec + _runTime
        private float _beat;
        private float _stageTime;
        private bool _running, _finished, _falling, _resultSent;
        private bool _audioStarted, _audioClockReady;
        private float _clockStartDelay;
        private float _finishDelay;
        private int _lastCountdownPhase = -1;
        private float _countdownLeft;
        private bool _skipCountdown;
        private float _resumeCountdownLeft;
        private int _resumeCountPhase = -1;
        private bool _tutTilesCollapse1, _tutTilesCollapse2;
        private float _fallTime;
        private float _fallVelocity;
        private float _fallVx;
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

        // ---------- Scoring ----------
        private int _score, _combo, _maxCombo;
        private int _perfect, _great, _good, _bad, _miss;
        private float _runMul = 1f;
        private const float AvatarBackViewOffset = 0.55f; // v17: place the avatar a little farther back in the frame

        // v2: ±60/100/160/180ms on the target lane; adjacent-lane inner 1/3 narrows only P/GREAT/GOOD
        // linearly to 40/80/120ms, while BAD stays 180ms everywhere inside the legal zone.
        private static void V2Windows(float dx, out float perfect, out float great, out float good)
        {
            float t = Mathf.Clamp01((dx - ChartData.LaneWidth * 0.5f) / (ChartData.LaneWidth / 3f));
            perfect = Mathf.Lerp(GameConstants.PerfectWindow, 0.040f, t);
            great = Mathf.Lerp(GameConstants.GreatWindow, 0.080f, t);
            good = Mathf.Lerp(GameConstants.GoodWindow, 0.120f, t);
        }
        private static Judgement V2Demote(Judgement j)
        {
            if (j == Judgement.Perfect) return Judgement.Great;
            if (j == Judgement.Great) return Judgement.Good;
            if (j == Judgement.Good) return Judgement.Bad;
            return j;
        }
        /// <summary>v2 judgement tier for a candidate: 0 Perfect, 1 Great, 2 Good, 3 Bad, -1 rejected.
        /// Same-lane windows are 60/100/160/180ms; inside the adjacent lane's inner third they narrow
        /// linearly to 40/80/120ms (BAD stays 180ms); a wrong-colour hit demotes one tier.</summary>
        public static int V2Tier(float dx, float absDt, bool wrongColor)
        {
            if (dx > ChartData.LaneWidth * 0.5f + ChartData.LaneWidth / 3f + 0.0001f) return -1;
            float wp, wg, wd;
            V2Windows(dx, out wp, out wg, out wd);
            int ti = absDt <= wp ? 0 : absDt <= wg ? 1 : absDt <= wd ? 2 : absDt <= GameConstants.BadWindow ? 3 : -1;
            if (ti < 0) return -1;
            if (!wrongColor) return ti;
            Judgement demoted = V2Demote(ti == 0 ? Judgement.Perfect : ti == 1 ? Judgement.Great : ti == 2 ? Judgement.Good : Judgement.Bad);
            return (int)demoted;
        }
        /// <summary>v64: HOLD heads never retain a BAD judgement. Perfect/Great/Good are kept
        /// (after the same wrong-colour demotion as taps); any BAD-tier hold head becomes an
        /// immediate MISS instead of starting a BAD hold.</summary>
        public static Judgement HoldHeadJudgement(int tier)
        {
            if (tier == 0) return Judgement.Perfect;
            if (tier == 1) return Judgement.Great;
            if (tier == 2) return Judgement.Good;
            return Judgement.Miss;
        }
        /// <summary>v2 score = round(50000 * maxCombo / total + 950000 * accuracy), clamped to 1,000,000.</summary>
        public static int ComputeV2Score(int totalNotes, int maxCombo, int perfect, int great, int good)
        {
            int total = Mathf.Max(1, totalNotes);
            float acc = (perfect * 1f + great * 0.8f + good * 0.65f) / total;
            float raw = 50000f * maxCombo / total + 950000f * acc;
            return Mathf.Clamp(Mathf.FloorToInt(raw + 0.5f), 0, 1000000);
        }
        private int V2Score()
        {
            return ComputeV2Score(_totalNotes, _maxCombo, _perfect, _great, _good);
        }
        private int _totalNotes;
        private float _hitPulse, _missFlash;

        // ---------- v2 HOLD state machine ----------
        private NoteView _holdNote;
        private int _holdSide = -1;
        private Judgement _holdKind;
        private float _holdEndBeat;
        private float _holdNextSlash;
        private Material _holdMatCyan, _holdMatRed, _holdCoreMat;
        private float _diagLastPanX = float.NaN;

        // ---------- Editable left/right movement keys (two slots per direction) ----------
        private KeyCode _keyL1 = KeyCode.A, _keyL2 = KeyCode.LeftArrow;
        private KeyCode _keyR1 = KeyCode.D, _keyR2 = KeyCode.RightArrow;
        private int _controlMode = 0;
        private KeyCode _slashBlue = KeyCode.Q, _slashRed = KeyCode.E;
        private bool MouseMoveMode => _controlMode == 1 || _controlMode == 3;       // B / D
        private bool KeyboardSlashMode => _controlMode == 1 || _controlMode == 2;   // B / C
        // ---- offset calibration probe: first manual hand action records its raw timing against one beat ----
        private bool _offsetProbeActive;
        private bool _offsetProbeHit;
        private float _offsetProbeBeat;
        private int _offsetProbeDeltaMs;
        public bool OffsetProbeHit => _offsetProbeHit;
        public int OffsetProbeDeltaMs => _offsetProbeDeltaMs;
        public void BeginOffsetProbe(float beat)
        {
            _offsetProbeActive = true;
            _offsetProbeHit = false;
            _offsetProbeBeat = beat;
            _offsetProbeDeltaMs = 0;
        }

        // ---------- World ----------
        private Transform _worldRoot, _tileRoot, _noteRoot, _pylonRoot, _moteRoot, _finishRoot;
        private readonly List<TileView> _tiles = new List<TileView>();
        private readonly Dictionary<int, TileView> _tileMap = new Dictionary<int, TileView>();
        private readonly List<KeyValuePair<float, TileView>> _fxEvents = new List<KeyValuePair<float, TileView>>();
        private int _fxCursor;
        private readonly List<NoteView> _noteViews = new List<NoteView>();
        private readonly List<YellowView> _yellowViews = new List<YellowView>();
        private readonly List<PadVisual> _padVisuals = new List<PadVisual>();
        private readonly HashSet<int> _triggeredPads = new HashSet<int>();
        private readonly List<Transform> _motes = new List<Transform>();
        private readonly List<Vector3> _moteBases = new List<Vector3>();
        private Material _padArrowMat, _finishBeamMat;
        private float _finishZ;
        private Camera _cam;
        private Vector3 _camPos, _camLook;
        private float _camFov = 59f;
        private FxManager _fx;
        private AudioSource _music;
        private bool _usingMetronome;
        private AudioClip _metronomeClip;

        // ---------- Autoplay bot (validation / demo capture) ----------
                private readonly List<AutoRoutePoint> _autoTargets = new List<AutoRoutePoint>();
        private int _autoTargetIndex;

        // ==================================================================
        // Setup
        // ==================================================================

        public void Initialize(GameApp app, ChartData sourceChart, bool testMode, float requestedStartBeat, bool autoplay, float playbackSpeed = 1f)
        {
            _app = app;
            _settings = SaveSystem.Settings;
            _playbackSpeed = Mathf.Clamp(playbackSpeed <= 0f ? 1f : playbackSpeed, 0.1f, 1.2f);
            LoadMoveKeys();
            Chart = sourceChart.Clone();
            Chart.EnsureDefaults();
            IsTestMode = testMode;
            IsAutoplay = autoplay;
            _lengthBeats = Chart.lengthBeats;
            _rowStep = Chart.rowStepBeats;
            _runMul = Mathf.Clamp(_settings.runSpeed <= 0f ? 1f : _settings.runSpeed, 0.5f, 3.0f);
            ArtLib.ResetStageLook();
            // v55: editor "谱面预览(Auto)" supplies the current 试听倍速. World flow speed (and the whole chart
            // clock/animation through dt below) uses the same multiplier instead of ignoring it at 1x.
            _speed = Chart.RunSpeed * _runMul * _playbackSpeed;
            _totalNotes = 0;

            // Choose a safe row/lane for the starting position.
            int startRow = 0;
            _startLane = ChartData.CenterLane;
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
            int[] lanePref = { 5, 4, 6, 3, 7, 2, 8, 1, 9, 0, 10 };
            bool laneFound = false;
            foreach (int l in lanePref)
            {
                if (l >= Chart.LaneMin && l <= Chart.LaneMax && (mask0 & (1 << l)) != 0) { _startLane = l; laneFound = true; break; }
            }
            if (!laneFound)
            {
                for (int l = Chart.LaneMin; l <= Chart.LaneMax; l++) if ((mask0 & (1 << l)) != 0) { _startLane = l; break; }
            }
            _startBeat = Chart.BeatOfRow(startRow);
            _startBeat = Mathf.Clamp(_startBeat, 0f, Mathf.Max(0f, _lengthBeats - _rowStep));
            _startSec = Chart.SecondsAtBeat(_startBeat);
            _beat = _startBeat;
            _padPrevBeat = _startBeat;
            _z = Chart.ZOfBeat(_startBeat) * _runMul;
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
            _holdMatCyan = ArtLib.MakeStandard(new Color(0.10f, 0.42f, 0.72f, 1f), Palette.Cyan, 0.1f, 0.5f, 1.9f);
            _holdMatRed = ArtLib.MakeStandard(new Color(0.55f, 0.10f, 0.25f, 1f), Palette.Red, 0.1f, 0.5f, 1.9f);
            _holdCoreMat = ArtLib.MakeStandard(new Color(0.72f, 0.9f, 1f, 1f), new Color(0.75f, 0.95f, 1f, 1f), 0.1f, 0.5f, 2.4f);

            BuildWorld(startRow);
            UpdateTiles(0f); // position configured slide tiles at the starting beat immediately
            BuildPlayer();
            SetupAudio();
            BuildAutoRoutePoints();

            _lastCountdownPhase = -1;
            _audioStarted = false;
            _audioClockReady = false;
            _clockStartDelay = 0f;
            _resultSent = false;
            _finished = false;
            _falling = false;
            _finishDelay = 0f;
            _holdNote = null;
            _holdSide = -1;
            _fallVx = 0f;
            _diagLastPanX = float.NaN;
            _fxCursor = 0;
            while (_fxCursor < _fxEvents.Count && _fxEvents[_fxCursor].Key < _startBeat) _fxCursor++;

            _skipCountdown = IsTestMode || requestedStartBeat > 0.001f;
            if (_skipCountdown)
            {
                // Start immediately from the chosen row (no countdown, no intro deck).
                _runTime = 0f;
                _running = true;
                _beat = _startBeat;
                _chartTime = _startSec;
                _countdownLeft = 0f;
                StartMusicNow();
            }
            else
            {
                // v2 static countdown: the clock/beat/camera stay at the start pose; only the number ticks.
                _runTime = 0f;
                _running = false;
                _beat = _startBeat;
                _chartTime = _startSec;
            // v9: a relaxed 3-2-1-GO countdown — one full second per number, independent of chart BPM
            _countdownLeft = 4f;
            }

            // v2: the very first camera pose IS the running pose (no sway, no cut at GO).
            _stageTime = 0f;
            // v17: framing is independent of the run-speed multiplier; speed only changes timing/track length.
            _camPos = new Vector3(_playerX * 0.42f, 7.40f, _z - 8.7f);
            // Pan-only camera: the look target shifts by the same x as the camera, so moving left/right
            // translates the view and never rotates it.
            _camLook = new Vector3(_playerX * 0.42f, 1.32f, _z + 8f);
            _camFov = 57f;
            ApplyCamera();
            _avatar.SetMode(_running ? AvatarMode.Run : AvatarMode.Idle);
            _avatar.AnimSpeed = _running ? _playbackSpeed : 0f;
            RefreshPlayerTransform();
            _avatar.AnimSpeed = _running ? _playbackSpeed : 0f;
            if (_app.Hud != null) _app.Hud.Refresh(this);
        }

        public static float LaneCenterX(int lane) => (lane - ChartData.CenterLane) * ChartData.LaneWidth;
        public static int NearestLane(float x) => Mathf.Clamp(Mathf.RoundToInt(x / ChartData.LaneWidth + ChartData.CenterLane), 0, ChartData.MaxLanes - 1);
        private int Nearest(float x) => Mathf.Clamp(Mathf.RoundToInt(x / ChartData.LaneWidth + ChartData.CenterLane), Chart.LaneMin, Chart.LaneMax);
        private void LoadMoveKeys()
        {
            _keyL1 = MoveKeys.Parse(_settings.leftKey1, KeyCode.A);
            _keyL2 = MoveKeys.Parse(_settings.leftKey2, KeyCode.LeftArrow);
            _keyR1 = MoveKeys.Parse(_settings.rightKey1, KeyCode.D);
            _keyR2 = MoveKeys.Parse(_settings.rightKey2, KeyCode.RightArrow);
            _controlMode = Mathf.Clamp(_settings.controlMode, 0, 3);
            // mode C (dual keyboard) has its own default J / L pair; mode B keeps Q / E.
            _slashBlue = MoveKeys.Parse(_settings.SlashBlueKey, KeyCode.J);
            _slashRed = MoveKeys.Parse(_settings.SlashRedKey, KeyCode.L);
        }
        private static bool KeyHeld(KeyCode k) => k != KeyCode.None && Input.GetKey(k);
        private static bool KeyDown(KeyCode k) => k != KeyCode.None && Input.GetKeyDown(k);
        private bool MoveLeftHeld => KeyHeld(_keyL1) || KeyHeld(_keyL2);
        private bool MoveRightHeld => KeyHeld(_keyR1) || KeyHeld(_keyR2);
        private bool IsOutOfTrackX(float x)
        {
            // v2: uniformly fall once the runner's centre is more than one full lane width beyond
            // the outermost column centre (= half a lane of tile edge + half a lane of overhang).
            return V2OutOfTrack(x, Chart.LaneMin, Chart.LaneMax);
        }
        public static bool V2OutOfTrack(float x, int laneMin, int laneMax)
        {
            float off = ChartData.LaneWidth * 0.5f + ChartData.LaneWidth * 0.5f;
            return x < LaneCenterX(laneMin) - off - 0.0001f || x > LaneCenterX(laneMax) + off + 0.0001f;
        }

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
            // v15: always prefer the attached recording (built-in or imported) even after a BPM edit.
            // The old sourceBpm guard silently replaced the user's music with a metronome.
            if (!string.IsNullOrEmpty(Chart.audioName))
            {
                clip = _app.Audio.Clip(Chart.audioName);
                if (clip != null) _usingMetronome = false;
            }
            if (clip == null)
            {
                _metronomeClip = AudioManager.CreateClickTrack(Chart, 0f, Chart.lengthBeats + 4f, "MetronomeGame");
                clip = _metronomeClip;
            }
            _music.clip = clip;
            _music.pitch = _playbackSpeed;
            _musicOffsetSec = _usingMetronome ? 0f : Mathf.Clamp(Chart.musicOffsetMs, -2000f, 2000f) * 0.001f;
        }

        private void StartMusicNow()
        {
            _audioStarted = true;
            _audioClockReady = false;
            _clockStartDelay = 0f;
            if (_music == null || _music.clip == null) return;
            float seek = _startSec + _musicOffsetSec;
            if (seek < 0f)
            {
                // the music begins a little after chart time zero for a negative offset
                _runTime = -seek;
                _chartTime = _startSec + _runTime;
                seek = 0f;
            }
            if (seek > 0.001f)
            {
                _music.timeSamples = Mathf.RoundToInt(Mathf.Min(seek, _music.clip.length - 0.1f) * _music.clip.frequency);
            }
            _music.pitch = _playbackSpeed;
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
        _yellowViews.Clear();
            _padVisuals.Clear();
            _triggeredPads.Clear();
            _motes.Clear();
            _moteBases.Clear();

            int firstRow = Mathf.Max(0, startRow - 3);
            int lastRow = Chart.RowCount - 1;
            _lengthBeats = Chart.lengthBeats;
            _finishZ = Chart.ZOfBeat(_lengthBeats) * _runMul;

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
                    for (int lane = Chart.LaneMin; lane <= Chart.LaneMax; lane++)
                {
                    if ((mask & (1 << lane)) == 0) continue;
                    char kind = fxs[lane];
                    if (kind != 'D' && kind != 'U' && kind != 'X') kind = 'S';
                    bool isPad = false;
                    List<PadData> padList;
                    if (padsByRow.TryGetValue(r, out padList))
                    {
                        for (int k = 0; k < padList.Count; k++) if (padList[k].lane == lane) { isPad = true; break; }
                    }

                    var root = new GameObject("Tile_" + r + "_" + lane);
                    root.transform.SetParent(_tileRoot, false);
                    Vector3 basePos = new Vector3(LaneCenterX(lane), 0f, (r * ChartData.RowDepth + ChartData.RowDepth * 0.5f) * _runMul);
                    root.transform.localPosition = basePos;
                    var tileBody = ArtLib.Cube(root.transform, "Body", ArtLib.TileCube(kind.ToString()), new Vector3(0f, -0.29f, 0f),
                        new Vector3(1.94f, 0.58f, 1.94f * _runMul), Quaternion.identity);
                    var tileFaceGo = ArtLib.TopQuad(root.transform, "TopFace", ArtLib.TileFace(isPad ? "PAD" : kind.ToString()), new Vector3(0f, 0.013f, 0f),
                        new Vector2(1.94f, 1.94f * _runMul));
                    string customHex = Chart.TileColorHex(r, lane);
                    Color customColor;
                    if (!string.IsNullOrEmpty(customHex) && ColorUtility.TryParseHtmlString(customHex, out customColor))
                        ApplyTileColor(tileBody, tileFaceGo, customColor);
                    if (kind == 'D') ArtLib.TopQuad(root.transform, "DropMark", ArtLib.TileFace("D"), new Vector3(0f, 0.016f, 0f), new Vector2(1.94f, 1.94f * _runMul));
                    if (kind == 'X') ArtLib.TopQuad(root.transform, "ShiftMark", ArtLib.TileFace("X"), new Vector3(0f, 0.016f, 0f), new Vector2(1.94f, 1.94f * _runMul));
                    SlideData slideCfg = kind == 'X' ? Chart.SlideAt(r, lane) : null;
                    TileEffectData tileFx = Chart.TileEffectAt(r, lane);
                    float slideDir = 0f;
                    if (kind == 'X' && slideCfg == null)
                    {
                        // v9: only slide toward an empty neighbouring lane; if both neighbours are solid the tile
                        // just wobbles in place (no overlap with any existing tile).
                        bool leftFree = lane > 0 && (mask & (1 << (lane - 1))) == 0;
                        bool rightFree = lane < ChartData.MaxLanes - 1 && (mask & (1 << (lane + 1))) == 0;
                        if (leftFree && rightFree) slideDir = lane >= ChartData.CenterLane ? 1f : -1f;
                        else if (leftFree) slideDir = -1f;
                        else if (rightFree) slideDir = 1f;
                    }
                    var tv = new TileView
                    {
                        go = root, tr = root.transform, row = r, lane = lane, kind = kind, basePos = basePos,
                        seed = r * 0.731f + lane * 1.913f, slideDir = slideDir, slide = slideCfg, fx = tileFx
                    };
                    _tiles.Add(tv);
                    _tileMap[r * 11 + lane] = tv;
                    if (kind == 'D' || kind == 'U' || (kind == 'X' && slideCfg == null))
                    {
                        float triggerBeat = Chart.BeatOfRow(r) + (kind == 'D' ? 0.76f : (kind == 'U' ? 0.55f : 0.70f)) * _rowStep;
                        _fxEvents.Add(new KeyValuePair<float, TileView>(triggerBeat, tv));
                    }

                    if (isPad)
                    {
                        var arrow = new GameObject("PadArrow");
                        arrow.transform.SetParent(root.transform, false);
                        arrow.transform.localPosition = new Vector3(0f, 0.030f, 0f);
                        arrow.transform.localScale = new Vector3(1.72f, 1f, 1.72f * _runMul);
                        arrow.AddComponent<MeshFilter>().sharedMesh = ArtLib.QuadMesh;
                        var mr = arrow.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = _padArrowMat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                        var halo = ArtLib.AddSpriteChild(root.transform, "PadHalo", "glow_soft",
                            new Color(1f, 0.82f, 0.36f, 0.42f), new Vector3(0f, 0.08f, 0f), 2.9f, 8, ArtLib.GlowMat("glow_soft"));
                        halo.transform.localScale = new Vector3(2.9f, 1.8f, 1f);
                        float padReveal = Chart.id == "tutorial-basic" ? 38f : 0f;
                        _padVisuals.Add(new PadVisual
                        {
                            index = _padVisuals.Count, data = padList.Find(p => p.lane == lane), row = r, lane = lane,
                            arrow = arrow.transform, halo = halo, phase = r * 0.87f + lane, revealBeat = padReveal
                        });
                        if (padReveal > 0f)
                        {
                            arrow.SetActive(false);
                            halo.gameObject.SetActive(false);
                        }
                    }
                }
            }
            _fxEvents.Sort((a, b) => a.Key.CompareTo(b.Key));

            // v2 intro deck: rows -10..-1 already exist behind the runner during the static countdown.
            if (!_skipCountdown)
            {
                for (int r = -10; r <= -1; r++)
                {
                    for (int lane = Chart.LaneMin; lane <= Chart.LaneMax; lane++)
                    {
                        var deck = new GameObject("IntroDeck_" + r + "_" + lane);
                        deck.transform.SetParent(_tileRoot, false);
                        deck.transform.localPosition = new Vector3(LaneCenterX(lane), 0f, (r * ChartData.RowDepth + ChartData.RowDepth * 0.5f) * _runMul);
                        ArtLib.Cube(deck.transform, "Body", ArtLib.TileCube("S"), new Vector3(0f, -0.29f, 0f),
                            new Vector3(1.94f, 0.58f, 1.94f * _runMul), Quaternion.identity);
                        ArtLib.TopQuad(deck.transform, "TopFace", ArtLib.TileFace("S"), new Vector3(0f, 0.013f, 0f), new Vector2(1.94f, 1.94f * _runMul));
                    }
                }
                var startGlow = ArtLib.AddSpriteChild(_tileRoot, "StartGlow", "glow_soft", new Color(0.36f, 0.72f, 1f, 0.30f),
                    new Vector3(_playerX, 0.04f, -2.2f * _runMul), 1f, 3, ArtLib.GlowMat("glow_soft"));
                startGlow.transform.localScale = new Vector3(9.5f, 3.4f, 1f);
            }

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
                    root.transform.localPosition = new Vector3(LaneCenterX(n.lane), y, Chart.ZOfBeat(n.beat) * _runMul);
                    float revealBeat = TutorialRevealBeat(n.beat);
                    if (revealBeat > 0f) root.SetActive(false);
                    Color main = n.color == 0 ? Palette.Cyan : Palette.Red;
                    var cube = ArtLib.Cube(root.transform, "CrystalCube", ArtLib.NoteCube(n.color), Vector3.zero,
                        new Vector3(0.56f, 0.56f, 0.56f), Quaternion.Euler(35f, 45f, 0f));
                    var halo = ArtLib.AddSpriteChild(root.transform, "Halo", "glow_soft", new Color(main.r, main.g, main.b, 0.50f),
                        new Vector3(0f, 0f, 0.05f), 3.25f, 10, ArtLib.GlowMat("glow_soft"));
                    var core = ArtLib.AddSpriteChild(root.transform, "CrystalFace", n.color == 0 ? "note_blue" : "note_red",
                        Color.white, new Vector3(0f, 0f, -0.05f), 0.68f, 12);
                    bool chord = HasChordPartner(Chart.notes, n);
                    Transform chordAura = null;
                    if (chord)
                    {
                        // v6: red+blue chord hint. Extra additive aura; visibility follows settings.chordGlow live.
                        var auraSr = ArtLib.AddSpriteChild(root.transform, "ChordAura", "glow_soft", new Color(1f, 0.86f, 0.72f, 0f),
                            new Vector3(0f, 0f, 0.08f), 5.4f, 9, ArtLib.GlowMat("glow_soft"));
                        chordAura = auraSr.transform;
                        chordAura.gameObject.SetActive(_settings.chordGlow);
                    }
                    _noteViews.Add(new NoteView
                    {
                        index = i, data = n, go = root, tr = root.transform, cube = cube.transform,
                        halo = halo, core = core, state = 0, baseY = y, phase = i * 0.73f, mainColor = main,
                        chord = chord, chordAura = chordAura, revealBeat = revealBeat
                    });
                }
            }
            // v39: yellow Drag-like tap notes — half-size, free X (including seam positions), touch-only.
            if (Chart.yellowNotes != null)
            {
                for (int i = 0; i < Chart.yellowNotes.Length; i++)
                {
                    var yd = Chart.yellowNotes[i];
                    if (yd == null || yd.beat < _startBeat - 0.35f || yd.beat > _lengthBeats + 0.01f) continue;
                    float yy = yd.height > 0f ? yd.height : 1.32f;
                    var root = new GameObject("Yellow_" + i);
                    root.transform.SetParent(_noteRoot, false);
                    root.transform.localPosition = new Vector3(yd.x, yy, Chart.ZOfBeat(yd.beat) * _runMul);
                    var cube = ArtLib.Cube(root.transform, "YellowCube", ArtLib.NoteCube(2), Vector3.zero,
                        new Vector3(0.28f, 0.28f, 0.28f), Quaternion.Euler(35f, 45f, 0f));
                    var halo = ArtLib.AddSpriteChild(root.transform, "YellowHalo", "glow_soft", new Color(1f, 0.84f, 0.30f, 0.52f),
                        new Vector3(0f, 0f, 0.05f), 1.95f, 10, ArtLib.GlowMat("glow_soft"));
                    var core = ArtLib.AddSpriteChild(root.transform, "YellowFace", "note_yellow", Color.white,
                        new Vector3(0f, 0f, -0.05f), 0.34f, 12);
                    _yellowViews.Add(new YellowView { data = yd, go = root, tr = root.transform, cube = cube.transform,
                        halo = halo, core = core, state = 0, baseY = yy, phase = i * 0.73f });
                }
            }
            // HOLD heads: one crystal at the head (the long ribbon is drawn separately in UpdateNotesVisuals).
            if (Chart.holds != null)
            {
                for (int i = 0; i < Chart.holds.Length; i++)
                {
                    var h = Chart.holds[i];
                    if (h == null || h.beat < _startBeat - 0.35f || h.beat > _lengthBeats + 0.01f) continue;
                    var nd = new NoteData { beat = h.beat, lane = h.lane, color = h.color, height = h.height > 0f ? h.height : 1.32f };
                    var root = new GameObject("Hold_" + i + "_" + h.color);
                    root.transform.SetParent(_noteRoot, false);
                    root.transform.localPosition = new Vector3(LaneCenterX(h.lane), nd.height, Chart.ZOfBeat(h.beat) * _runMul);
                    float revealBeat = TutorialRevealBeat(h.beat);
                    if (revealBeat > 0f) root.SetActive(false);
                    Color main = h.color == 0 ? Palette.Cyan : Palette.Red;
                    var cube = ArtLib.Cube(root.transform, "CrystalCube", ArtLib.NoteCube(h.color), Vector3.zero,
                        new Vector3(0.56f, 0.56f, 0.56f), Quaternion.Euler(35f, 45f, 0f));
                    var halo = ArtLib.AddSpriteChild(root.transform, "Halo", "glow_soft", new Color(main.r, main.g, main.b, 0.50f),
                        new Vector3(0f, 0f, 0.05f), 3.25f, 10, ArtLib.GlowMat("glow_soft"));
                    var core = ArtLib.AddSpriteChild(root.transform, "CrystalFace", h.color == 0 ? "note_blue" : "note_red",
                        Color.white, new Vector3(0f, 0f, -0.05f), 0.68f, 12);
                    var holdView = new NoteView
                    {
                        index = 1000 + i, data = nd, hold = h, go = root, tr = root.transform, cube = cube.transform,
                        halo = halo, core = core, state = 0, baseY = nd.height, phase = i * 0.73f, mainColor = main,
                        revealBeat = revealBeat
                    };
                    _noteViews.Add(holdView);

                    // The long hold ribbon along the lane (v2: shrinks from the head as the hold advances).
                    var ribbon = new GameObject("HoldRibbon");
                    ribbon.transform.SetParent(_noteRoot, false);
                    ArtLib.Cube(ribbon.transform, "Band", h.color == 0 ? _holdMatCyan : _holdMatRed, Vector3.zero, new Vector3(0.62f, 0.06f, 1f), Quaternion.identity);
                    ArtLib.Cube(ribbon.transform, "Core", _holdCoreMat, Vector3.zero, new Vector3(0.16f, 0.075f, 1f), Quaternion.identity);
                    holdView.ribbon = ribbon.transform;
                    UpdateHoldRibbon(holdView);
                }
            }
            _totalNotes = _noteViews.Count + _yellowViews.Count;

            BuildDecor(firstRow, lastRow);
            if (_app.Hud != null) _app.Hud.SetChart(Chart);
        }

        private void BuildDecor(int firstRow, int lastRow)
        {
            _pylonRoot = new GameObject("SideLights").transform;
            _pylonRoot.SetParent(_worldRoot, false);
            for (int r = Mathf.Max(0, firstRow - 4); r <= lastRow; r += 8)
            {
                float z = (r * ChartData.RowDepth + 1f) * _runMul;
                for (int side = 0; side < 2; side++)
                {
                    float x = side == 0 ? LaneCenterX(Chart.LaneMin) - 1.35f : LaneCenterX(Chart.LaneMax) + 1.35f;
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
            _finishRoot.localPosition = new Vector3(0f, 0f, _finishZ + 2.0f * _runMul);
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
                Vector3 basePos = new Vector3(Random.Range(-15f, 15f), Random.Range(-1.0f, 13f), _z + Random.Range(-8f, 95f) * _runMul);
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

        private void BuildAutoRoutePoints()
        {
            _autoTargets.Clear();
            _autoTargetIndex = 0;
            if (!IsAutoplay) return;
            if (Chart.autoRoute != null && Chart.autoRoute.Length > 0)
            {
                for (int i = 0; i < Chart.autoRoute.Length; i++)
                {
                    var p = Chart.autoRoute[i];
                    if (p != null && p.beat >= _startBeat - 0.001f)
                        _autoTargets.Add(new AutoRoutePoint { beat = p.beat, lane = p.lane, kind = p.kind });
                }
            }
            // Authored route first; a dynamic fallback keeps old/dev charts playable until they are validated & saved.
            if (_autoTargets.Count == 0) _autoTargets.AddRange(BuildAutoRoute(Chart, _startBeat));
        }

        /// <summary>Deterministic waypoint route used by the automatic player (from notes, holds and jump pads).</summary>
        public static List<AutoRoutePoint> BuildAutoRoute(ChartData chart, float startBeat = 0f)
        {
            var temp = new List<AutoRoutePoint>();
            if (chart == null) return temp;
            if (chart.notes != null)
                for (int i = 0; i < chart.notes.Length; i++)
                {
                    var n = chart.notes[i];
                    if (n != null && n.height < 1.9f && n.beat >= startBeat - 0.001f)
                        temp.Add(new AutoRoutePoint { beat = n.beat, lane = n.lane, kind = "note" });
                }
            if (chart.holds != null)
                for (int i = 0; i < chart.holds.Length; i++)
                {
                    var h = chart.holds[i];
                    if (h == null || h.beat < startBeat - 0.001f) continue;
                    temp.Add(new AutoRoutePoint { beat = h.beat, lane = h.lane, kind = "hold" });
                    temp.Add(new AutoRoutePoint { beat = h.beat + h.lengthBeats, lane = h.lane, kind = "hold-end" });
                }
            if (chart.yellowNotes != null)
                for (int i = 0; i < chart.yellowNotes.Length; i++)
                {
                    var y = chart.yellowNotes[i];
                    if (y == null || y.beat < startBeat - 0.001f) continue;
                    int lane = Mathf.Clamp(Mathf.RoundToInt(y.x / ChartData.LaneWidth + ChartData.CenterLane), chart.LaneMin, chart.LaneMax);
                    temp.Add(new AutoRoutePoint { beat = y.beat, lane = lane, kind = "yellow" });
                }
            if (chart.pads != null)
                for (int i = 0; i < chart.pads.Length; i++)
                {
                    var p = chart.pads[i];
                    if (p == null) continue;
                    float center = p.beat + chart.rowStepBeats * 0.5f;
                    if (center < startBeat - 0.001f) continue;
                    temp.Add(new AutoRoutePoint { beat = center, lane = p.lane, kind = "pad" });
                    temp.Add(new AutoRoutePoint { beat = center + chart.PadAirBeats(p), lane = p.lane, kind = "land" });
                }
            // Tutorial guides: reach the right-most safe lane before the left-side hole, then return to the centre.
            if (chart.id == "tutorial-basic")
            {
                temp.Add(new AutoRoutePoint { beat = 1f, lane = 7, kind = "tut-guide" });
                temp.Add(new AutoRoutePoint { beat = 24.7f, lane = 7, kind = "tut-guide" }); // hold right lane until after the left hole
                temp.Add(new AutoRoutePoint { beat = 25.4f, lane = 5, kind = "tut-guide" }); // after the strip ends, return to centre before the right hole
            }
            temp.Sort((a, b) => a.beat.CompareTo(b.beat));
            var result = new List<AutoRoutePoint>();
            for (int i = 0; i < temp.Count; i++)
            {
                if (result.Count == 0 || Mathf.Abs(result[result.Count - 1].beat - temp[i].beat) > 0.0005f ||
                    result[result.Count - 1].lane != temp[i].lane)
                    result.Add(temp[i]);
            }
            return result;
        }

        /// <summary>Re-generate the route from the current chart and store it in ChartData.</summary>
        public static bool RebuildAutoRoute(ChartData chart, out string error)
        {
            if (chart == null) { error = "没有谱面"; return false; }
            chart.autoRoute = BuildAutoRoute(chart, 0f).ToArray();
            return ValidateAutoRoute(chart, out error);
        }

        /// <summary>Fixed-step simulation of the autoplay movement: fails if the route would hit a void tile, leave the track, or land in a void after a pad jump.</summary>
        public static bool ValidateAutoRoute(ChartData chart, out string error)
        {
            error = "";
            if (chart == null) { error = "没有谱面"; return false; }
            var route = chart.autoRoute;
            if (route == null || route.Length == 0) { error = "没有自动路线"; return false; }
            float rowStep = Mathf.Max(0.01f, chart.rowStepBeats);
            float speed = GameConstants.BaseMoveSpeed * 1.2f; // same fixed speed the autoplay uses
            float dt = 1f / 240f;
            float x = 0f;
            int[] lanePref = { 5, 4, 6, 3, 7, 2, 8, 1, 9, 0, 10 };
            int row0 = chart.RowOfBeat(0f);
            int mask0 = chart.MaskAtRow(row0);
            bool foundLane = false;
            for (int k = 0; k < lanePref.Length; k++)
                if (lanePref[k] >= chart.LaneMin && lanePref[k] <= chart.LaneMax && (mask0 & (1 << lanePref[k])) != 0) { x = LaneCenterX(lanePref[k]); foundLane = true; break; }
            if (!foundLane) { error = "起点没有可站立的地砖"; return false; }
            bool inAir = false;
            float jumpEnd = 0f;
            float prevBeat = 0f;
            int ti = 0;
            bool[] padsHit = new bool[chart.pads != null ? chart.pads.Length : 0];
            float length = Mathf.Max(rowStep, chart.lengthBeats);
            for (float beat = 0f; beat <= length + 0.0001f; beat += dt * chart.TempoAtBeat(beat) / 60f)
            {
                while (ti < route.Length && route[ti].beat < beat - 0.02f) ti++;
                float desired = ti < route.Length ? LaneCenterX(route[ti].lane) : LaneCenterX(ChartData.CenterLane);
                x = Mathf.MoveTowards(x, desired, speed * dt);
                if (!inAir && chart.pads != null)
                {
                    for (int i = 0; i < chart.pads.Length; i++)
                    {
                        var p = chart.pads[i];
                        if (p == null || padsHit[i]) continue;
                        float center = p.beat + rowStep * 0.5f;
                        if (prevBeat < center - 0.0001f && beat >= center - 0.0001f && Mathf.Abs(x - LaneCenterX(p.lane)) <= 1.94f * 1.2f * 0.5f)
                        {
                            padsHit[i] = true;
                            inAir = true;
                            jumpEnd = center + chart.PadAirBeats(p);
                        }
                    }
                }
                prevBeat = beat;
                int row = chart.RowOfBeat(beat);
                int nearest = Mathf.Clamp(Mathf.RoundToInt(x / ChartData.LaneWidth + ChartData.CenterLane), chart.LaneMin, chart.LaneMax);
                float off = ChartData.LaneWidth;
                bool outOfTrack = x < LaneCenterX(chart.LaneMin) - off - 0.0001f || x > LaneCenterX(chart.LaneMax) + off + 0.0001f;
                if (inAir)
                {
                    if (beat >= jumpEnd - 0.0001f)
                    {
                        inAir = false;
                        if (outOfTrack) { error = "第 " + beat.ToString("0.00") + " 拍：跳板落点滑出光轨"; return false; }
                        if (!chart.HasTile(row, nearest)) { error = "第 " + beat.ToString("0.00") + " 拍：跳板落到虚空（轨道 " + (nearest + 1) + "）"; return false; }
                    }
                }
                else
                {
                    if (outOfTrack) { error = "第 " + beat.ToString("0.00") + " 拍：滑出光轨边缘"; return false; }
                    if (!chart.HasTile(row, nearest)) { error = "第 " + beat.ToString("0.00") + " 拍：路线会踩入虚空（轨道 " + (nearest + 1) + "）"; return false; }
                }
            }
            chart.autoRouteValid = true;
            chart.autoRouteError = "";
            return true;
        }
        // ==================================================================
        // Frame update
        // ==================================================================

        private void Update()
        {
            if (_app == null || _app.State != AppState.Playing) return;
            if (!IsAutoplay && MouseMoveMode)
            {
                // mode B: keep the pointer locked to the window centre so relative mouse motion never runs out of room
                if (Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked;
                if (Cursor.visible) Cursor.visible = false;
            }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            dt = Mathf.Min(dt, 0.08f);
            // v55: pause-free editor Auto preview runs the entire runner at the chosen preview multiplier.
            dt *= _playbackSpeed;

            // v4: after unpausing, a 3 second countdown with beat ticks before the music resumes.
            if (_resumeCountdownLeft > 0f)
            {
                UpdateResumeCountdown(dt);
                return;
            }

            // v2 static countdown: no beat advance, no camera motion, no stage-time advance, no avatar animation.
            // The only thing that changes is the countdown number.
            if (!_running)
            {
                UpdateCountdown(dt);
                PushHud();
                return;
            }

            _stageTime += dt;
            _hitPulse = Mathf.Max(0f, _hitPulse - dt * 4.8f);
            _missFlash = Mathf.Max(0f, _missFlash - dt * 3.8f);
            _fx.Tick(dt);
            UpdateMotes(dt);
            UpdatePadVisuals(dt);
            UpdateTiles(dt);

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
                RefreshPlayerTransform();
                UpdateNotesVisuals(dt);
                UpdateCamera(dt);
                PushHud();
                return;
            }

            // ---- timeline ----
            AdvanceClock(dt);
            _beat = Chart.BeatAtSeconds(_chartTime);
            ApplyStageEvents();
            float judgeNow = _chartTime - _settings.OffsetSec;
            _z = Chart.ZOfBeat(_beat) * _runMul;
            UpdateTutorialCollapse();

            // ---- lateral input ----
            float moveSpeed = GameConstants.BaseMoveSpeed * (IsAutoplay ? 1.2f : _settings.sensitivity);
            if (IsAutoplay)
            {
                while (_autoTargetIndex < _autoTargets.Count && _autoTargets[_autoTargetIndex].beat < _beat - 0.02f) _autoTargetIndex++;
                float desiredX;
                if (_autoTargetIndex < _autoTargets.Count) desiredX = LaneCenterX((int)_autoTargets[_autoTargetIndex].lane);
                else desiredX = LaneCenterX(ChartData.CenterLane);
                _playerX = Mathf.MoveTowards(_playerX, desiredX, moveSpeed * dt);
            }
            else if (_offsetProbeActive)
            {
                // calibration: keep the runner centred so the single note always arrives on the centre lane
                _playerX = LaneCenterX(ChartData.CenterLane);
            }
            else if (MouseMoveMode)
            {
                // mode B: relative horizontal mouse motion drives the runner
                // (the default Mouse X axis is pixel delta * 0.1; * 0.1 again gives ~1 world unit per 100px)
                float mouseDx = Input.GetAxisRaw("Mouse X");
                _playerX += mouseDx * 0.1f * _settings.sensitivity;
                _playerX = Mathf.Clamp(_playerX, LaneCenterX(Chart.LaneMin) - ChartData.LaneWidth * 1.15f, LaneCenterX(Chart.LaneMax) + ChartData.LaneWidth * 1.15f);
            }
            else
            {
                float axis = 0f;
                if (MoveRightHeld) axis += 1f;
                if (MoveLeftHeld) axis -= 1f;
                _playerX += axis * moveSpeed * dt;
                _playerX = Mathf.Clamp(_playerX, LaneCenterX(Chart.LaneMin) - ChartData.LaneWidth * 1.15f, LaneCenterX(Chart.LaneMax) + ChartData.LaneWidth * 1.15f);
            }
            int nearest = Nearest(_playerX);

            // ---- jump pads (crossing the row centre) ----
            if (!_inAir)
            {
                for (int i = 0; i < _padVisuals.Count; i++)
                {
                    var pv = _padVisuals[i];
                    float center = pv.data.beat + _rowStep * 0.5f;
                    if (_triggeredPads.Contains(i)) continue;
                    // v4: pad judgement width is 1.2x the tile width (1.94 * 1.2 / 2 = 1.164), so tapping near the tile edge still jumps
                    if (_padPrevBeat < center - 0.0001f && _beat >= center - 0.0001f && Mathf.Abs(_playerX - LaneCenterX(pv.lane)) <= 1.94f * 1.2f * 0.5f)
                    {
                        _triggeredPads.Add(i);
                        StartJump(center, pv.data);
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
                    _app.Audio.PlaySfx("sfx_land", 0.65f);
                    if (IsOutOfTrackX(_playerX))
                    {
                        BeginFall("落在虚空之中");
                        _fallVx = (_playerX > LaneCenterX(ChartData.CenterLane) ? 1f : -1f) * 3.1f;
                    }
                    else if (!Chart.HasTile(Chart.RowOfBeat(_beat), Nearest(_playerX)))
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
                    float nt = Chart.SecondsAtBeat(nv.data.beat);
                    if (judgeNow >= nt - 0.006f && judgeNow <= nt + GameConstants.BadWindow + 0.012f)
                    {
                        if (nv.hold != null)
                        {
                            if (_holdNote == null && Mathf.Abs(_playerX - LaneCenterX(nv.data.lane)) <= ChartData.LaneWidth * 0.55f + 0.01f)
                                ProcessHand(nv.data.color, judgeNow, nearest);
                        }
                        else
                        {
                            Candidate cand;
                            if (TryJudgeCandidate(nv, judgeNow, nv.data.color, out cand))
                            {
                                _avatar.TriggerHand(nv.data.color); // v11: autoplay also visibly swings the sabers
                                HitNote(nv, cand.kind);
                            }
                        }
                    }
                }
            }

            // ---- manual hands ----
            if (!IsAutoplay && !_falling)
            {
                if (KeyboardSlashMode)
                {
                    // mode B: two keyboard keys slash the blue / red sabers
                    if (KeyDown(_slashBlue))
                    {
                        if (GameApp.DevDiag) Debug.Log("[LumenLeap] modeB slash blue key=" + _slashBlue);
                        ProcessHand(0, judgeNow, nearest);
                    }
                    if (KeyDown(_slashRed))
                    {
                        if (GameApp.DevDiag) Debug.Log("[LumenLeap] modeB slash red key=" + _slashRed);
                        ProcessHand(1, judgeNow, nearest);
                    }
                }
                else
                {
                    if (Input.GetMouseButtonDown(0)) ProcessHand(0, judgeNow, nearest);
                    if (Input.GetMouseButtonDown(1)) ProcessHand(1, judgeNow, nearest);
                }
            }

            // ---- v2 HOLD maintenance: keep the starting hand held and stay inside the lane tolerance ----
            if (_holdNote != null)
            {
                var hv = _holdNote;
                bool down = IsAutoplay || (KeyboardSlashMode
                    ? KeyHeld(_holdSide == 0 ? _slashBlue : _slashRed)
                    : Input.GetMouseButton(_holdSide));
                float dxh = Mathf.Abs(_playerX - LaneCenterX(hv.data.lane));
                if (!down) FailHold();
                else if (dxh > ChartData.LaneWidth * 0.5f + ChartData.LaneWidth / 3f + 0.0001f) FailHold();
                else if (judgeNow >= Chart.SecondsAtBeat(_holdEndBeat) - 0.001f) CompleteHold();
                else if (_stageTime >= _holdNextSlash)
                {
                    _holdNextSlash = _stageTime + 0.19f;
                    _avatar.TriggerHand(_holdSide);
                    // v37: a HOLD should keep emitting the same shatter shards as a tap note while it is being cut.
                    _fx.SpawnShatter(HoldShatterPos(hv), hv.data.color, _holdKind);
                }
            }

            // ---- ground support ----
            if (!_inAir && !_falling)
            {
                int row = Chart.RowOfBeat(_beat);
                if (IsOutOfTrackX(_playerX))
                {
                    BeginFall("滑出光轨边缘，坠入虚空");
                    _fallVx = (_playerX > LaneCenterX(ChartData.CenterLane) ? 1f : -1f) * 3.4f;
                }
                else if (row >= 0 && !Chart.HasTile(row, nearest))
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

            // ---- v39 yellow touch notes (Drag-like): no click; overlap = PERFECT ----
            UpdateYellowTouchNotes(judgeNow);

            // ---- automatic misses ----
            if (!_falling)
            {
                for (int i = 0; i < _noteViews.Count; i++)
                {
                    var nv = _noteViews[i];
                    if (nv.state == 0)
                    {
                        float nt = Chart.SecondsAtBeat(nv.data.beat);
                        if (judgeNow > nt + GameConstants.BadWindow)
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
                    float t = _music.time - _musicOffsetSec - _startSec;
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
            _countdownLeft = Mathf.Max(0f, _countdownLeft - dt);
            float remaining = _countdownLeft;
            if (remaining > 0f)
            {
                int phase = Mathf.Clamp(Mathf.FloorToInt(remaining - 0.0001f), 0, 3);
                if (phase != _lastCountdownPhase)
                {
                    _lastCountdownPhase = phase;
                    string label = phase == 0 ? "GO!" : phase.ToString();
                    if (_app.Hud != null) _app.Hud.ShowCountdown(label);
                    _app.Audio.PlaySfx(phase == 0 ? "sfx_start" : "sfx_count", phase == 0 ? 0.7f : 0.62f);
                }
            }
            if (_countdownLeft <= 0f)
            {
                _countdownLeft = 0f;
                _runTime = 0f;
                _chartTime = _startSec;
                _beat = _startBeat;
                _padPrevBeat = _startBeat;
                _z = Chart.ZOfBeat(_beat) * _runMul;
                _running = true;
                _avatar.AnimSpeed = _playbackSpeed;
                _avatar.SetMode(AvatarMode.Run);
                StartMusicNow();
            }
        }

        /// <summary>Called by GameApp.ResumeGame(): show 3-2-1 + GO countdown with ticks, then unpause the song.</summary>
        public void BeginResumeCountdown()
        {
            _resumeCountdownLeft = 3f;
            _resumeCountPhase = -1;
            if (GameApp.DevDiag) Debug.Log("[LumenLeap] resumeCountdown start 3.0s");
        }

        private void UpdateResumeCountdown(float dt)
        {
            _resumeCountdownLeft -= dt;
            int phase = Mathf.CeilToInt(Mathf.Max(0f, _resumeCountdownLeft));
            if (phase != _resumeCountPhase)
            {
                _resumeCountPhase = phase;
                if (phase > 0)
                {
                    if (_app.Hud != null) _app.Hud.ShowCountdown(phase.ToString());
                    _app.Audio.PlaySfx("sfx_count", 0.62f);
                    if (GameApp.DevDiag) Debug.Log("[LumenLeap] resumeCountdown tick " + phase);
                }
            }
            if (_resumeCountdownLeft <= 0f)
            {
                _resumeCountdownLeft = 0f;
                if (_app.Hud != null) _app.Hud.ShowCountdown("GO!");
                _app.Audio.PlaySfx("sfx_start", 0.7f);
                if (GameApp.DevDiag) Debug.Log("[LumenLeap] resumeCountdown go");
                ResumeAudio();
            }
            PushHud();
        }

        private void StartJump(float centerBeat, PadData pad)
        {
            _inAir = true;
            _jumpStartBeat = centerBeat;
            _jumpEndBeat = centerBeat + Chart.PadAirBeats(pad);
            _playerY = 0f;
            _avatar.SetMode(AvatarMode.Jump);
            _app.Audio.PlaySfx("sfx_jump", 0.82f);
            var pos = new Vector3(_playerX, 0.05f, _z);
            _fx.SpawnPad(pos);
            _fx.SpawnJumpDust(pos);
        }

        // ==================================================================
        // Judging
        // ==================================================================

        private struct Candidate
        {
            public NoteView nv;
            public Judgement kind;
            public float absDt;
            public float dt;
            public float dx;
            public bool wrongColor;
        }

        /// <summary>v2 candidate test (mirrors judgeCandidate in Preview/js/app.js).</summary>
        private bool TryJudgeCandidate(NoteView nv, float judgeNow, int color, out Candidate cand)
        {
            cand = default(Candidate);
            if (nv.state != 0) return false;
            if (nv.hold != null && _holdNote != null) return false;
            bool airOk = nv.hold != null || nv.data.height < 1.9f || (_inAir && _playerY > 0.22f);
            if (!airOk) return false;
            float dx = Mathf.Abs(_playerX - LaneCenterX(nv.data.lane));
            if (dx > ChartData.LaneWidth * 0.5f + ChartData.LaneWidth / 3f + 0.0001f) return false;
            float dt = judgeNow - Chart.SecondsAtBeat(nv.data.beat);
            float adt = Mathf.Abs(dt);
            bool wrong = nv.data.color != color;
            int ti = V2Tier(dx, adt, wrong);
            if (ti < 0) return false;
            Judgement j = nv.hold != null
                ? HoldHeadJudgement(ti)
                : (ti == 0 ? Judgement.Perfect : ti == 1 ? Judgement.Great : ti == 2 ? Judgement.Good : Judgement.Bad);
            cand.nv = nv; cand.kind = j; cand.absDt = adt; cand.dt = dt; cand.dx = dx; cand.wrongColor = wrong;
            return true;
        }

        private void RegisterJudgement(Judgement j)
        {
            switch (j)
            {
                case Judgement.Perfect: _perfect++; break;
                case Judgement.Great: _great++; break;
                case Judgement.Good: _good++; break;
                case Judgement.Bad: _bad++; break;
                default: _miss++; break;
            }
            bool positive = j == Judgement.Perfect || j == Judgement.Great || j == Judgement.Good;
            if (positive) { _combo++; if (_combo > _maxCombo) _maxCombo = _combo; }
            else _combo = 0;
            _score = V2Score();
        }

        private void ProcessHand(int color, float judgeNow, int nearest)
        {
            if (_offsetProbeActive && !_offsetProbeHit)
            {
                // raw tap time vs the target beat (judgeNow already has the current offset subtracted; add it back)
                _offsetProbeDeltaMs = Mathf.RoundToInt((judgeNow + _settings.OffsetSec - Chart.SecondsAtBeat(_offsetProbeBeat)) * 1000f);
                _offsetProbeHit = true;
                if (GameApp.DevDiag) Debug.Log("[LumenLeap] offsetProbe rawDelta=" + _offsetProbeDeltaMs + "ms");
            }
            _avatar.TriggerHand(color);
            Candidate best = default(Candidate);
            bool has = false;
            for (int i = 0; i < _noteViews.Count; i++)
            {
                Candidate cand;
                if (!TryJudgeCandidate(_noteViews[i], judgeNow, color, out cand)) continue;
                int k1 = cand.wrongColor ? 1 : 0;
                int k0 = has ? (best.wrongColor ? 1 : 0) : 9;
                if (!has || k1 < k0 ||
                    (k1 == k0 && (cand.absDt < best.absDt - 1e-5f ||
                                  (Mathf.Abs(cand.absDt - best.absDt) <= 1e-5f && cand.dx < best.dx))))
                {
                    best = cand;
                    has = true;
                }
            }
            if (has)
            {
                if (best.nv.hold != null)
                {
                    if (best.kind == Judgement.Miss) MissNote(best.nv);
                    else StartHold(best.nv, best.kind, color);
                }
                else HitNote(best.nv, best.kind);
            }
            // An empty swing only plays the slash feedback (avatar + sfx); it is not punished.
        }

        private void HitNote(NoteView nv, Judgement kind)
        {
            if (nv.state != 0) return;
            nv.state = 1;
            nv.stateTime = 0f;
            nv.holdKind = (int)kind;
            RegisterJudgement(kind);
            Vector3 pos = new Vector3(LaneCenterX(nv.data.lane), nv.data.height, Chart.ZOfBeat(nv.data.beat) * _runMul);
            _fx.SpawnShatter(pos, nv.data.color, kind);
            _app.Audio.PlaySfx(kind == Judgement.Perfect ? "sfx_hit_perfect" : (kind == Judgement.Great ? "sfx_hit_great" : (kind == Judgement.Good ? "sfx_hit_good" : "sfx_miss")), kind == Judgement.Bad ? 0.6f : 0.82f);
            _hitPulse = 1f;
            nv.go.SetActive(false);
            if (nv.ribbon != null) nv.ribbon.gameObject.SetActive(false);
            if (_app.Hud != null) _app.Hud.ShowJudgement(kind, _combo);
        }

        private void StartHold(NoteView nv, Judgement kind, int color)
        {
            if (_holdNote != null) return;
            nv.state = 3; // holding
            nv.holdSide = color;
            nv.holdKind = (int)kind;
            nv.stateTime = 0f;
            // v4: once the hold head is judged (hold started) its crystal disappears; only the ribbon remains.
            if (nv.go != null) nv.go.SetActive(false);
            _holdNote = nv;
            _holdSide = color;
            _holdKind = kind;
            _holdEndBeat = nv.data.beat + nv.hold.lengthBeats;
            _holdNextSlash = _stageTime + 0.19f;
            if (_app.Hud != null) _app.Hud.ShowHold();
            _fx.SpawnShatter(new Vector3(LaneCenterX(nv.data.lane), nv.data.height, Chart.ZOfBeat(nv.data.beat) * _runMul), nv.data.color, _holdKind);
        }

        /// <summary>v37: shards should come from the part of the ribbon currently being held (between head and tail).</summary>
        private Vector3 HoldShatterPos(NoteView nv)
        {
            float endBeat = nv.data.beat + Mathf.Max(0.25f, nv.hold != null ? nv.hold.lengthBeats : 1f);
            float beat = Mathf.Clamp(_beat, nv.data.beat, endBeat);
            return new Vector3(LaneCenterX(nv.data.lane), nv.data.height, Chart.ZOfBeat(beat) * _runMul);
        }

        private void FailHold()
        {
            var nv = _holdNote;
            if (nv == null) return;
            _holdNote = null;
            if (nv.state == 3)
            {
                nv.state = 2; // missed (fade once)
                nv.stateTime = 0f;
                if (nv.halo != null) nv.halo.enabled = false;
                if (nv.ribbon != null) nv.ribbon.gameObject.SetActive(false);
            }
            RegisterJudgement(Judgement.Miss);
            _fx.SpawnMiss(new Vector3(LaneCenterX(nv.data.lane), nv.data.height, Chart.ZOfBeat(nv.data.beat) * _runMul));
            _app.Audio.PlaySfx("sfx_miss", 0.72f);
            _missFlash = 1f;
            if (_app.Hud != null) _app.Hud.ShowJudgement(Judgement.Miss, _combo);
        }

        private void CompleteHold()
        {
            var nv = _holdNote;
            if (nv == null) return;
            _holdNote = null;
            if (nv.state != 3) return;
            nv.state = 1; // hit
            nv.stateTime = 0f;
            RegisterJudgement(_holdKind);
            float endBeat = nv.data.beat + nv.hold.lengthBeats;
            _fx.SpawnShatter(new Vector3(LaneCenterX(nv.data.lane), nv.data.height, Chart.ZOfBeat(endBeat) * _runMul), nv.data.color, _holdKind);
            _app.Audio.PlaySfx(_holdKind == Judgement.Perfect ? "sfx_hit_perfect" : (_holdKind == Judgement.Great ? "sfx_hit_great" : (_holdKind == Judgement.Good ? "sfx_hit_good" : "sfx_miss")), _holdKind == Judgement.Bad ? 0.6f : 0.82f);
            nv.go.SetActive(false);
            if (nv.ribbon != null) nv.ribbon.gameObject.SetActive(false);
            if (_app.Hud != null) _app.Hud.ShowJudgement(_holdKind, _combo);
        }

        private void MissNote(NoteView nv)
        {
            if (nv.state != 0) return;
            nv.state = 2;
            nv.stateTime = 0f;
            RegisterJudgement(Judgement.Miss);
            if (nv.halo != null) nv.halo.enabled = false;
            if (nv.ribbon != null) nv.ribbon.gameObject.SetActive(false);
            _fx.SpawnMiss(new Vector3(LaneCenterX(nv.data.lane), nv.data.height, Chart.ZOfBeat(nv.data.beat) * _runMul));
            _app.Audio.PlaySfx("sfx_miss", 0.7f);
            _missFlash = 1f;
            if (_app.Hud != null) _app.Hud.ShowJudgement(Judgement.Miss, _combo);
        }

        private void UpdateYellowTouchNotes(float judgeNow)
        {
            for (int i = 0; i < _yellowViews.Count; i++)
            {
                var yv = _yellowViews[i];
                if (yv.state != 0) continue;
                float nt = Chart.SecondsAtBeat(yv.data.beat);
                if (judgeNow < nt - 0.06f) continue;
                bool touching = IsAutoplay || Mathf.Abs(_playerX - yv.data.x) <= 1.15f;
                if (touching && judgeNow <= nt + GameConstants.BadWindow)
                {
                    yv.state = 1;
                    yv.stateTime = 0f;
                    RegisterJudgement(Judgement.Perfect);
                    var pos = new Vector3(yv.data.x, yv.data.height > 0f ? yv.data.height : 1.32f, Chart.ZOfBeat(yv.data.beat) * _runMul);
                    _fx.SpawnShatter(pos, 2, Judgement.Perfect);
                    _app.Audio.PlaySfx("sfx_hit_perfect", 0.78f);
                    _hitPulse = 1f;
                    yv.go.SetActive(false);
                    if (_app.Hud != null) _app.Hud.ShowJudgement(Judgement.Perfect, _combo);
                }
                else if (judgeNow > nt + GameConstants.BadWindow)
                {
                    yv.state = 2;
                    yv.stateTime = 0f;
                    RegisterJudgement(Judgement.Miss);
                    if (yv.halo != null) yv.halo.enabled = false;
                    _fx.SpawnMiss(new Vector3(yv.data.x, yv.data.height > 0f ? yv.data.height : 1.32f, Chart.ZOfBeat(yv.data.beat) * _runMul));
                    _app.Audio.PlaySfx("sfx_miss", 0.7f);
                    _missFlash = 1f;
                    if (_app.Hud != null) _app.Hud.ShowJudgement(Judgement.Miss, _combo);
                }
            }
        }

        // ==================================================================
        // Falling / finishing
        // ==================================================================

        private void BeginFall(string reason)
        {
            if (_falling || _finished) return;
            if (GameApp.DevDiag)
            {
                string nt = _autoTargetIndex < _autoTargets.Count ? ("beat=" + _autoTargets[_autoTargetIndex].beat + ",lane=" + _autoTargets[_autoTargetIndex].lane) : "none";
                Debug.Log("[LumenLeap] fall reason=" + reason + " beat=" + _beat.ToString("0.00") + " x=" + _playerX.ToString("0.00") + " nearest=" + Nearest(_playerX) + " row=" + Chart.RowOfBeat(_beat) + " inAir=" + _inAir + " nextTarget=" + nt);
            }
            if (_holdNote != null) FailHold();
            _falling = true;
            _failReason = reason;
            _fallTime = 0f;
            _fallVelocity = _inAir ? -1.5f : -1.0f;
            _fallVx = 0f;
            _inAir = false;
            _avatar.SetMode(AvatarMode.Fall);
            _app.Audio.PlaySfx("sfx_fall", 0.9f);
            _app.Audio.StopPreview();
            if (_app.Hud != null) _app.Hud.ShowCountdown("");
        }

        private void TickFalling(float dt)
        {
            _fallTime += dt;
            _fallVelocity -= 25f * dt;
            _playerY += _fallVelocity * dt;
            if (_fallVx != 0f)
            {
                // v2: slide outward past the track edge, accelerating while falling.
                _playerX += _fallVx * dt;
                _fallVx *= (1f + dt * 2.2f);
            }
            _avatar.FallRotSign = _fallVx < -0.01f ? 1f : (_fallVx > 0.01f ? -1f : 1f);
            _z = Chart.ZOfBeat(_beat) * _runMul; // the forward beat is frozen once falling; only the drop + slide move
            if (_music != null && _music.isPlaying)
            {
                _music.pitch = _playbackSpeed * Mathf.Clamp(1f - _fallTime * 0.55f, 0.55f, 1f);
                _music.volume = Mathf.Clamp01(_settings.master * _settings.music * Mathf.Max(0.15f, 0.8f - _fallTime));
            }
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
            var center = new Vector3(_playerX, 2.2f, _z + 2.0f * _runMul);
            _fx.SpawnFinishConfetti(center);
            _app.Audio.PlaySfx("sfx_start", 0.8f);
            var res = BuildResult(true, false, "");
            res.newBest = (IsTestMode || IsAutoplay) ? false : SaveSystem.RecordBest(res); // auto-play / test runs never enter the best-score records
            _pendingResult = res;
            _resultSent = false;
        }

        private ResultData BuildResult(bool finished, bool failed, string reason)
        {
            float acc = AccuracyFinal;
            int score = V2Score();
            var res = new ResultData
            {
                chart = Chart, finished = finished, failed = failed, failReason = reason, isTest = IsTestMode, isAutoplay = IsAutoplay,
                score = score, accuracy = acc, maxCombo = _maxCombo, perfect = _perfect, great = _great,
                good = _good, bad = _bad, miss = _miss, totalNotes = _totalNotes,
                fullCombo = finished && _maxCombo == _totalNotes && _miss == 0 && _bad == 0,
                derivedRank = ResultData.RankFromScore(score)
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
        public AudioSource RunMusicSource => _music;

        public void ApplyLiveSettings()
        {
            _settings = SaveSystem.Settings;
            LoadMoveKeys();
            if (_music != null && !_falling)
            {
                _music.volume = Mathf.Clamp01(_settings.music) * 0.92f;
            }
        }

        public string FailReason => _failReason;
        public bool UsingMetronome => _usingMetronome;

        /// <summary>Dev-QA v34: sample a tile's runtime transform after a custom tile effect is applied.</summary>
        public string DevV36AvatarProbe() { return _avatar != null ? _avatar.DevV36Probe() : "no-avatar"; }
        public string DevV48WinterProbe() { return _avatar != null ? _avatar.DevV48WinterProbe() : "no-avatar"; }
        public string DevV48WinterBounds() { return _avatar != null ? _avatar.DevV48WinterBounds() : "no-avatar"; }
        public string DevV55SwingProbe() { return _avatar != null ? _avatar.DevV55SwingProbe() : "no-avatar"; }
        public string DevV55SpeedProbe()
        {
            return "playback=" + _playbackSpeed.ToString("0.000") + " runMul=" + _runMul.ToString("0.000") +
                   " baseRunSpeed=" + (Chart != null ? Chart.RunSpeed.ToString("0.000") : "?") +
                   " worldRunSpeed=" + _speed.ToString("0.000") + " audioPitch=" + (_music != null ? _music.pitch.ToString("0.000") : "?") +
                   " anim=" + (_avatar != null ? _avatar.AnimSpeed.ToString("0.000") : "?") +
                   " runTime=" + _runTime.ToString("0.000") + " musicTime=" + (_music != null ? _music.time.ToString("0.000") : "?") +
                   " beat=" + _beat.ToString("0.000") + " time=" + _chartTime.ToString("0.000") +
                   " z=" + (_playerRoot != null ? _playerRoot.position.z.ToString("0.000") : "?") +
                   " test=" + IsTestMode + " autoplay=" + IsAutoplay;
        }
        public string DevV58JumpProbe()
        {
            return "inAir=" + _inAir + " attacking=" + (_avatar != null && _avatar.IsAttacking);
        }
        /// <summary>v64 QA: invoke the real manual-hand judgement entry at a chosen judge time.</summary>
        public void DevV64Attempt(int color, float judgeNow)
        {
            ProcessHand(color, judgeNow, 0);
        }
        public string DevV64HoldStateProbe()
        {
            return "holding=" + (_holdNote != null) + " holdKind=" + (_holdNote != null ? _holdKind.ToString() : "-") +
                   " perfect=" + _perfect + " great=" + _great + " good=" + _good + " bad=" + _bad + " miss=" + _miss +
                   " combo=" + _combo + " maxCombo=" + _maxCombo + " beat=" + _beat.ToString("0.000");
        }
        public string DevV64HoldViewsProbe()
        {
            string s = "";
            for (int i = 0; i < _noteViews.Count; i++)
            {
                var nv = _noteViews[i];
                if (nv.hold == null) continue;
                s += " [beat=" + nv.data.beat.ToString("0.0") + " color=" + nv.data.color + " state=" + nv.state + " kind=" + nv.holdKind + "]";
            }
            return s;
        }
        /// <summary>v65 QA: force the real fall/result hand-off without waiting for a miss.</summary>
        public void DevV65BeginFall()
        {
            BeginFall("v65 QA 强制坠落");
        }
        public string DevV65RunMusicProbe()
        {
            if (_music == null) return "none";
            return "playing=" + _music.isPlaying + " time=" + _music.time.ToString("0.000") +
                   " vol=" + _music.volume.ToString("0.000") + " pitch=" + _music.pitch.ToString("0.000") +
                   " loop=" + _music.loop + " clip=" + (_music.clip != null ? _music.clip.name : "null");
        }
        public string DevV58TileColorProbe(int row, int lane)
        {
            TileView tv;
            if (_tileMap == null || !_tileMap.TryGetValue(row * 11 + lane, out tv) || tv == null || tv.go == null) return "missing";
            var body = tv.go.transform.Find("Body");
            var face = tv.go.transform.Find("TopFace");
            var bm = body != null ? body.GetComponent<MeshRenderer>() : null;
            var fm = face != null ? face.GetComponent<MeshRenderer>() : null;
            var bp = new MaterialPropertyBlock(); var fp = new MaterialPropertyBlock();
            if (bm != null) bm.GetPropertyBlock(bp);
            if (fm != null) fm.GetPropertyBlock(fp);
            return "body=" + bp.GetColor("_Color") + " emission=" + bp.GetColor("_Emission") + " face=" + fp.GetColor("_Color");
        }
        public bool DevV37Holding => _holdNote != null;
        public string DevV37HoldProbe()
        {
            return "beat=" + _beat.ToString("0.000") + " holding=" + (_holdNote != null) +
                   " shards=" + (_fx != null ? _fx.ActiveShardCount : -1);
        }
        public string DevV39YellowProbe()
        {
            int waiting = 0, hit = 0, missed = 0;
            for (int i = 0; i < _yellowViews.Count; i++)
            {
                int s = _yellowViews[i].state;
                if (s == 0) waiting++; else if (s == 1) hit++; else missed++;
            }
            return "beat=" + _beat.ToString("0.000") + " yellow=" + _yellowViews.Count + " hit=" + hit + " waiting=" + waiting +
                   " missed=" + missed + " total=" + _totalNotes + " perfect=" + _perfect + " miss=" + _miss + " falling=" + _falling;
        }

        public string DevV34TileProbe(int row, int lane)
        {
            TileView tv;
            if (_tileMap == null || !_tileMap.TryGetValue(row * 11 + lane, out tv) || tv == null) return "none";
            string fx = tv.fx != null ? tv.fx.kind : "none";
            return "beat=" + _beat.ToString("0.000") + " fx=" + fx + " active=" + tv.go.activeSelf +
                   " base=" + tv.basePos.x.ToString("0.00") + "," + tv.basePos.y.ToString("0.00") + "," + tv.basePos.z.ToString("0.00") +
                   " pos=" + tv.tr.localPosition.x.ToString("0.00") + "," + tv.tr.localPosition.y.ToString("0.00") + "," + tv.tr.localPosition.z.ToString("0.00") +
                   " rot=" + tv.tr.localEulerAngles.x.ToString("0") + "," + tv.tr.localEulerAngles.y.ToString("0") + "," + tv.tr.localEulerAngles.z.ToString("0");
        }

        /// <summary>Dev-QA: camera/FOV + avatar viewport bounds should stay identical when only runSpeed changes.</summary>
        public string DevCameraProbe()
        {
            if (_cam == null || _playerRoot == null || _avatar == null) return "no-camera";
            var sr = _avatar.GetComponent<SpriteRenderer>();
            string view = "no-sprite";
            if (sr != null && sr.sprite != null)
            {
                Bounds b = sr.bounds;
                Vector3 top = _cam.WorldToViewportPoint(b.center + Vector3.up * b.extents.y);
                Vector3 bot = _cam.WorldToViewportPoint(b.center - Vector3.up * b.extents.y);
                Vector3 lft = _cam.WorldToViewportPoint(b.center - Vector3.right * b.extents.x);
                Vector3 rgt = _cam.WorldToViewportPoint(b.center + Vector3.right * b.extents.x);
                view = "avatarTop=" + top.y.ToString("0.0000") + " avatarBottom=" + bot.y.ToString("0.0000") +
                       " avatarHeightVP=" + (top.y - bot.y).ToString("0.0000") + " avatarWidthVP=" + (rgt.x - lft.x).ToString("0.0000") +
                       " avatarCenterX=" + ((lft.x + rgt.x) * 0.5f).ToString("0.0000");
            }
            return "runMul=" + _runMul.ToString("0.00") + " fov=" + _camFov.ToString("0.000") +
                   " camPos=" + _cam.transform.position.x.ToString("0.000") + "," + _cam.transform.position.y.ToString("0.000") + "," + _cam.transform.position.z.ToString("0.000") +
                   " camLook=" + _camLook.x.ToString("0.000") + "," + _camLook.y.ToString("0.000") + "," + _camLook.z.ToString("0.000") +
                   " playerZ=" + _playerRoot.position.z.ToString("0.000") + " " + view;
        }

        /// <summary>Dev-QA: tutorial hit notes must be hidden (state 1 and go.activeSelf==false).</summary>
        public string DevNoteStateProbe()
        {
            int waiting = 0, hit = 0, hitStillVisible = 0, missed = 0, holding = 0, total = _noteViews != null ? _noteViews.Count : 0;
            if (_noteViews != null)
                for (int i = 0; i < _noteViews.Count; i++)
                {
                    var nv = _noteViews[i];
                    if (nv.state == 0) waiting++;
                    else if (nv.state == 1) { hit++; if (nv.go != null && nv.go.activeSelf) hitStillVisible++; }
                    else if (nv.state == 2) missed++;
                    else if (nv.state == 3) holding++;
                }
            return "beat=" + _beat.ToString("0.00") + " total=" + total + " waiting=" + waiting + " hit=" + hit +
                   " hitStillVisible=" + hitStillVisible + " missed=" + missed + " holding=" + holding;
        }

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
            _playerRoot.position = new Vector3(_playerX, _playerY, _z + AvatarBackViewOffset);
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
                if (!t.active) continue;
                if (t.fx != null) { ApplyCustomTileFx(t); continue; }
                if (t.kind == 'X' && t.slide != null)
                {
                    var s = t.slide;
                    float u = s.endBeat <= s.startBeat + 0.0001f
                        ? (_beat >= s.endBeat ? 1f : 0f)
                        : Mathf.Clamp01((_beat - s.startBeat) / (s.endBeat - s.startBeat));
                    float x = Mathf.Lerp(LaneCenterX(s.fromLane), LaneCenterX(s.toLane), u);
                    t.tr.localPosition = new Vector3(x, t.basePos.y, t.basePos.z);
                    continue;
                }
                if (t.triggered) t.Tick(dt);
            }
        }

        /// <summary>v34: evaluate the editor-authored tile program at the current chart beat.</summary>
        private void ApplyCustomTileFx(TileView t)
        {
            var fx = t.fx;
            if (fx == null || t.go == null || t.tr == null) return;
            Vector3 pos = t.basePos;
            Quaternion rot = Quaternion.identity;
            bool show = true;
            float start = fx.startBeat;
            if (fx.kind == "move")
            {
                float span = Mathf.Max(0.0001f, fx.endBeat - fx.startBeat);
                float phase = _beat - start;
                float u = phase < 0f ? 0f : (fx.loop != 0 ? Mathf.PingPong(phase / span, 1f) : Mathf.Clamp01(phase / span));
                u = EaseTileFx(u, fx.easing);
                Vector3 a = new Vector3(fx.startX, fx.startY, fx.startZ);
                Vector3 b = new Vector3(fx.endX, fx.endY, fx.endZ);
                pos = t.basePos + Vector3.LerpUnclamped(a, b, u);
            }
            else if (fx.kind == "flyup" || fx.kind == "fall")
            {
                float sec = Mathf.Max(0f, Chart.SecondsAtBeat(_beat) - Chart.SecondsAtBeat(start));
                Vector3 dir = TileFxDirection(fx.direction);
                pos = t.basePos + dir * (Mathf.Max(0.1f, fx.speed) * sec);
                if (fx.posture == 1) rot = Quaternion.AngleAxis(sec * 220f, Vector3.right);
                show = !(pos.y < -16f || pos.y > 40f || Mathf.Abs(pos.z - t.basePos.z) > 240f);
            }
            else if (fx.kind == "flyin")
            {
                Vector3 a = new Vector3(fx.startX, fx.startY, fx.startZ);
                float dist = a.magnitude;
                float dur = Mathf.Max(0.05f, dist / Mathf.Max(0.1f, fx.speed));
                float sec = Chart.SecondsAtBeat(_beat) - Chart.SecondsAtBeat(start);
                if (sec < 0f || dist < 0.01f) show = false;
                else
                {
                    float u = Mathf.Clamp01(sec / dur);
                    pos = t.basePos + Vector3.LerpUnclamped(a, Vector3.zero, u);
                    if (fx.posture == 1) rot = Quaternion.AngleAxis(360f * (1f - u), Vector3.right);
                }
            }
            t.tr.localPosition = pos;
            t.tr.localRotation = rot;
            t.tr.localScale = t.baseScale;
            if (t.go.activeSelf != show) t.go.SetActive(show);
        }

        private static float EaseTileFx(float u, int easing)
        {
            u = Mathf.Clamp01(u);
            switch (easing)
            {
                case 1: return u * u * u;                 // slow -> fast
                case 2: return 1f - Mathf.Pow(1f - u, 3f); // fast -> slow
                case 3: return u * u * (3f - 2f * u);     // ease-in-out
                default: return u;                         // linear
            }
        }

        private static Vector3 TileFxDirection(int direction)
        {
            switch (direction)
            {
                case 0: return Vector3.forward;
                case 1: return Vector3.back;
                case 2: return Vector3.up;
                case 3: return Vector3.down;
                default: return Vector3.up;
            }
        }

        private void UpdatePadVisuals(float dt)
        {
            for (int i = 0; i < _padVisuals.Count; i++)
            {
                var pv = _padVisuals[i];
                if (pv.arrow == null) continue;
                bool revealed = pv.revealBeat <= 0f || _beat >= pv.revealBeat;
                if (pv.arrow.gameObject.activeSelf != revealed) pv.arrow.gameObject.SetActive(revealed);
                if (pv.halo != null && pv.halo.gameObject.activeSelf != revealed) pv.halo.gameObject.SetActive(revealed);
                if (!revealed) continue;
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
            for (int i = 0; i < _noteViews.Count; i++)
            {
                var nv = _noteViews[i];
                if (nv.revealBeat > 0f)
                {
                    bool revealed = _beat >= nv.revealBeat;
                    // v17: only un-hit/miss-fading crystals are revealed. The old code re-activated a hit's root
                    // every frame (state==1, go already hidden by HitNote), so tutorial notes never disappeared.
                    bool show = revealed && (nv.state == 0 || nv.state == 2);
                    if (nv.go.activeSelf != show) nv.go.SetActive(show);
                    if (!revealed) continue;
                }
                if (nv.state == 0 || nv.state == 3)
                {
                    bool holding = nv.state == 3;
                    float bobY = nv.baseY;
                    if (nv.hold == null && !holding) bobY += Mathf.Sin(_stageTime * 2.6f + nv.phase) * 0.075f;
                    nv.tr.position = new Vector3(LaneCenterX(nv.data.lane), bobY, Chart.ZOfBeat(nv.data.beat) * _runMul);
                    if (nv.cube != null && !holding) nv.cube.localRotation = Quaternion.Euler(35f, 45f + _stageTime * 58f + nv.phase * 30f, 0f);
                    if (nv.halo != null)
                    {
                        float sc = 3.25f + 0.16f * Mathf.Sin(_stageTime * 4.0f + nv.phase);
                        nv.halo.transform.localScale = new Vector3(sc, sc, 1f);
                        Color c = nv.mainColor;
                        c.a = holding ? 0.28f : (0.48f + 0.10f * Mathf.Sin(_stageTime * 4.2f + nv.phase));
                        nv.halo.color = c;
                    }
                    if (nv.chord && nv.chordAura != null)
                    {
                        bool showAura = _settings.chordGlow && !holding;
                        if (nv.chordAura.gameObject.activeSelf != showAura) nv.chordAura.gameObject.SetActive(showAura);
                        if (showAura)
                        {
                            float beatPulse = 0.5f + 0.5f * Mathf.Sin(_stageTime * 7.2f + nv.phase);
                            float gs = 5.25f + 0.95f * beatPulse;
                            nv.chordAura.localScale = new Vector3(gs, gs, 1f);
                            Color gc = Color.Lerp(Palette.Cyan, Palette.Red, 0.5f + 0.5f * Mathf.Sin(_stageTime * 3.6f + nv.phase));
                            gc = Color.Lerp(gc, new Color(1f, 0.88f, 0.72f, 1f), 0.42f);
                            gc.a = 0.28f + 0.20f * beatPulse;
                            nv.chordAura.GetComponent<SpriteRenderer>().color = gc;
                        }
                    }
                    UpdateHoldRibbon(nv);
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
                        nv.state = 4;
                        nv.go.SetActive(false);
                    }
                }
            }
            UpdateYellowVisuals(dt);
        }

        private void UpdateYellowVisuals(float dt)
        {
            for (int i = 0; i < _yellowViews.Count; i++)
            {
                var yv = _yellowViews[i];
                if (yv.state == 0)
                {
                    float bobY = yv.baseY + Mathf.Sin(_stageTime * 3.2f + yv.phase) * 0.055f;
                    yv.tr.localPosition = new Vector3(yv.data.x, bobY, Chart.ZOfBeat(yv.data.beat) * _runMul);
                    if (yv.cube != null) yv.cube.localRotation = Quaternion.Euler(35f, 45f + _stageTime * 75f + yv.phase * 20f, 0f);
                    if (yv.halo != null)
                    {
                        float sc = 1.95f + 0.12f * Mathf.Sin(_stageTime * 4.0f + yv.phase);
                        yv.halo.transform.localScale = new Vector3(sc, sc, 1f);
                        yv.halo.color = new Color(1f, 0.84f, 0.30f, 0.48f + 0.10f * Mathf.Sin(_stageTime * 4.2f + yv.phase));
                    }
                }
                else if (yv.state == 2)
                {
                    yv.stateTime += dt;
                    float u = Mathf.Clamp01(yv.stateTime / 0.28f);
                    yv.tr.localScale = Vector3.one * Mathf.Lerp(1f, 0.25f, u);
                    if (yv.cube != null) yv.cube.Rotate(0f, 260f * dt, 180f * dt, Space.Self);
                    if (u >= 1f) { yv.state = 4; yv.go.SetActive(false); }
                }
            }
        }

        /// <summary>True when a red and a blue note share the same beat and lane (a chord / 双押).</summary>
        public static bool HasChordPartner(NoteData[] notes, NoteData n)
        {
            if (notes == null || n == null) return false;
            for (int i = 0; i < notes.Length; i++)
            {
                var o = notes[i];
                if (o == null || ReferenceEquals(o, n)) continue;
                if (o.lane == n.lane && o.color != n.color && Mathf.Abs(o.beat - n.beat) < 0.0005f) return true;
            }
            return false;
        }

        /// <summary>Tutorial staging: practice objects stay hidden until the matching explanation subtitle has finished.
        /// Returns 0 for normal charts (always visible).</summary>
        private float TutorialRevealBeat(float beat)
        {
            if (Chart.id != "tutorial-basic") return 0f;
            if (beat < 80f) return 66f;    // blue-note practice (intro caption 61..66)
            if (beat < 90f) return 80f;    // red-note practice (intro 75..80)
            if (beat < 105f) return 95f;   // chord practice (intro 90..95)
            if (beat < 124f) return 110f;  // holds 114 / 118 (intro 105..110)
            return 128f;                   // mixed finale (intro 124..128)
        }

        /// <summary>v7 tutorial: the terrain is full until the subtitle has been readable; then the two hole strips
        /// actually collapse (drop-animation tiles + collision mask removed at once) instead of having never existed.</summary>
        private void UpdateTutorialCollapse()
        {
            if (Chart.id != "tutorial-basic") return;
            if (!_tutTilesCollapse1 && _beat >= 13f)
            {
                _tutTilesCollapse1 = true;
                CollapseTutorialTiles(38, 50, 3, 5);   // left three columns; the runner reaches this strip at beat 19
                if (GameApp.DevDiag) Debug.Log("[LumenLeap] tutorialCollapse beat=13 rows38..49 lanes3..5");
            }
            if (!_tutTilesCollapse2 && _beat >= 23f)
            {
                _tutTilesCollapse2 = true;
                CollapseTutorialTiles(58, 70, 6, 7);   // right two columns; the runner reaches this strip at beat 29
                if (GameApp.DevDiag) Debug.Log("[LumenLeap] tutorialCollapse beat=23 rows58..69 lanes6..7");
            }
        }

        private void CollapseTutorialTiles(int rowFrom, int rowTo, int laneFrom, int laneTo)
        {
            for (int i = 0; i < _tiles.Count; i++)
            {
                var tv = _tiles[i];
                if (tv == null || !tv.active) continue;
                if (tv.row < rowFrom || tv.row >= rowTo || tv.lane < laneFrom || tv.lane > laneTo) continue;
                if (tv.row < Chart.rows.Length)
                    Chart.rows[tv.row].mask &= ~(1 << tv.lane);
                // Reuse the existing drop animation (wobble -> gravity fall + rotation -> hidden).
                tv.kind = 'D';
                tv.triggered = false;
                tv.state = 0;
                tv.timer = 0f;
                tv.moveTimer = 0f;
                tv.Trigger();
            }
        }

        private void UpdateHoldRibbon(NoteView nv)
        {
            if (nv.ribbon == null) return;
            bool show = (nv.revealBeat <= 0f || _beat >= nv.revealBeat) && (nv.state == 0 || nv.state == 3);
            if (nv.ribbon.gameObject.activeSelf != show) nv.ribbon.gameObject.SetActive(show);
            if (!show) return;
            float x = LaneCenterX(nv.data.lane);
            float h = nv.data.height;
            float b0 = nv.data.beat;
            float b1 = b0 + Mathf.Max(0.25f, nv.hold != null ? nv.hold.lengthBeats : 1f);
            float passed = nv.state == 3 ? Mathf.Clamp(_beat, b0, b1) : b0;
            float z0 = Chart.ZOfBeat(passed) * _runMul;
            float z1 = Chart.ZOfBeat(b1) * _runMul;
            float len = Mathf.Max(0.001f, z1 - z0);
            nv.ribbon.position = new Vector3(x, h, (z0 + z1) * 0.5f);
            if (nv.ribbon.childCount >= 2)
            {
                nv.ribbon.GetChild(0).localScale = new Vector3(0.62f, 0.06f, len);
                nv.ribbon.GetChild(1).localScale = new Vector3(0.16f, 0.075f, len);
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
                lx = tx;
                ly = 1.52f;
                lz = tz + 15.45f;
                fov = 55.5f;
            }
            else
            {
                float pxc = _playerX * 0.42f;
                tx = pxc;
                ty = 7.40f + _playerY * 0.22f;
                tz = _z - 8.7f;
                lx = pxc;
                ly = 1.32f + _playerY * 0.28f;
                lz = _z + 8.0f;
                fov = 57f + (_inAir ? 1.1f : 0f) + Mathf.Min(_combo, 40) * 0.025f;
                if (_finished) fov += 2.2f;
                if (_falling) fov -= 3.0f;
            }
            float k = 1f - Mathf.Exp(-dt * 7.5f);
            _camPos.x = Mathf.Lerp(_camPos.x, tx, k);
            _camPos.y = Mathf.Lerp(_camPos.y, ty, k * 0.8f);
            // v17: exact z lock to the player. A fixed-rate Lerp leaves a speed-dependent lag (higher speed -> camera
            // farther behind -> avatar smaller/higher in the frame), so z must follow the target directly.
            _camPos.z = tz;
            _camLook.x = Mathf.Lerp(_camLook.x, lx, k);
            _camLook.y = Mathf.Lerp(_camLook.y, ly, k * 0.85f);
            _camLook.z = lz;
            _camFov = Mathf.Lerp(_camFov, fov, 1f - Mathf.Exp(-dt * 4.5f));
            ApplyCamera();
            if (GameApp.DevDiag && _running && !_finished && !_falling &&
                (float.IsNaN(_diagLastPanX) || Mathf.Abs(_playerX - _diagLastPanX) >= 0.9f))
            {
                _diagLastPanX = _playerX;
                Vector3 fw = _cam.transform.forward;
                Debug.Log(string.Format(
                    "[LumenLeap] camPan playerX={0:0.00} camPosX={1:0.000} camLookX={2:0.000} forward=({3:0.000000},{4:0.000000},{5:0.000000})",
                    _playerX, _camPos.x, _camLook.x, fw.x, fw.y, fw.z));
            }
        }

        private void ApplyCamera()
        {
            if (_cam == null) return;
            // v2: no shake, ever — the camera only follows smoothly.
            _cam.transform.position = _camPos;
            Vector3 dir = _camLook - _camPos;
            if (dir.sqrMagnitude > 0.0001f)
            {
                _cam.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
            _cam.fieldOfView = _camFov;
        }

        private static void ApplyTileColor(GameObject body, GameObject face, Color color)
        {
            var bodyRenderer = body != null ? body.GetComponent<MeshRenderer>() : null;
            if (bodyRenderer != null)
            {
                var block = new MaterialPropertyBlock();
                block.SetColor("_Color", Color.Lerp(color, new Color(0.035f, 0.05f, 0.11f), 0.38f));
                block.SetColor("_Emission", color * 0.52f);
                bodyRenderer.SetPropertyBlock(block);
            }
            var faceRenderer = face != null ? face.GetComponent<MeshRenderer>() : null;
            if (faceRenderer != null)
            {
                var block = new MaterialPropertyBlock();
                block.SetColor("_Color", Color.Lerp(color, Color.white, 0.10f));
                faceRenderer.SetPropertyBlock(block);
            }
        }

        private void OnDestroy()
        {
            ArtLib.ResetStageLook();
            // Cleanup any material instances we created for this run.
            if (_padArrowMat != null) Destroy(_padArrowMat);
            if (_finishBeamMat != null) Destroy(_finishBeamMat);
            if (_holdMatCyan != null) Destroy(_holdMatCyan);
            if (_holdMatRed != null) Destroy(_holdMatRed);
            if (_holdCoreMat != null) Destroy(_holdCoreMat);
            if (_metronomeClip != null && (_app == null || _app.Audio == null || !_app.Audio.IsFailedThemeOwningClip(_metronomeClip))) Destroy(_metronomeClip);
        }

        /// <summary>v40: latest timeline cue of each kind wins; brightness is a sky/ambient exposure multiplier.</summary>
        private void ApplyStageEvents()
        {
            float brightness = 1f;
            string background = "", tileColour = "";
            float bestBrightness = -1f, bestBackground = -1f, bestTile = -1f;
            if (Chart.stageEvents != null)
            {
                for (int i = 0; i < Chart.stageEvents.Length; i++)
                {
                    var e = Chart.stageEvents[i];
                    if (e == null || e.beat > _beat + 0.0001f) continue;
                    if (e.kind == "brightness" && e.beat >= bestBrightness) { brightness = Mathf.Clamp(e.value, 0.25f, 2.2f); bestBrightness = e.beat; }
                    else if (e.kind == "background" && e.beat >= bestBackground) { background = e.text ?? ""; bestBackground = e.beat; }
                    else if (e.kind == "tilecolor" && e.beat >= bestTile) { tileColour = e.text ?? ""; bestTile = e.beat; }
                }
            }
            ArtLib.ApplyStageLook(brightness, background, tileColour);
        }
    }
}
