using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumenLeap
{
    /// <summary>Application root: owns the state machine, camera, audio and UI.</summary>
    public class GameApp : MonoBehaviour
    {
        public static GameApp Instance { get; private set; }
        public AppState State { get; private set; } = AppState.Boot;
        /// <summary>--diag: extra QA diagnostics (e.g. camera pan samples) in the player log.</summary>
        public static bool DevDiag { get; private set; }
        public AudioManager Audio { get; private set; }
        public GameUi Ui { get; private set; }
        public HudUi Hud => Ui != null ? Ui.Hud : null;
        public Camera MainCamera { get; private set; }
        public RunnerGame Runner { get; private set; }
        public ChartData SelectedChart { get; private set; }
        public SettingsData Settings => SaveSystem.Settings;
        public AppState OverlayReturnState => _overlayReturn;

        private MenuStage _stage;
        private ChartEditorController _editor;
        private AppState _overlayReturn = AppState.Menu;
        private ChartData _playChart;
        private bool _playTest;
        private float _playStartBeat;
        private bool _autoPlay;
        private bool _offsetCalibrating;

        // Developer switches (only active when explicitly passed on the command line)
        private bool _devAutoPlay;
        private string _devDemoChart;
        private string _devLabChart;
        private string _devShotsDir;
        private bool _devSelfTest;
        private int _devShotIndex;
        private float _devClock;
        private bool _devDemoSongShotDone;
        private bool _devDemoEditShotDone;
        private bool _devDemoPlayShotDone;
        private bool _devDemoResultShotDone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("GameApp");
            go.AddComponent<GameApp>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 120;
            QualitySettings.vSyncCount = 1;
            ParseArgs();

            SaveSystem.LoadSettings();
            // The bootstrap scene starts from Unity's empty template scene (camera + light).
            // Remove the template camera/listener before building our own presentation root.
            var oldCameras = FindObjectsOfType<Camera>();
            foreach (var c in oldCameras) if (c != null) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
            var oldListeners = FindObjectsOfType<AudioListener>();
            foreach (var l in oldListeners) if (l != null) { l.enabled = false; Destroy(l); }
            // camera
            var cgo = new GameObject("MainCamera");
            cgo.tag = "MainCamera";
            MainCamera = cgo.AddComponent<Camera>();
            cgo.AddComponent<AudioListener>();
            MainCamera.clearFlags = CameraClearFlags.Skybox;
            MainCamera.nearClipPlane = 0.12f;
            MainCamera.farClipPlane = 420f;
            MainCamera.fieldOfView = 58f;
            MainCamera.allowMSAA = true;
            MainCamera.allowHDR = false;
            ArtLib.ApplyEnvironment();

            Audio = gameObject.AddComponent<AudioManager>();
            Audio.Initialize();
            Ui = new GameUi();
            Ui.Initialize(this);
            Audio.ApplySettings();

            var charts = SaveSystem.LoadAllCharts(true);
            SelectedChart = SaveSystem.GetChart(SaveSystem.SelectedChartId);
            if (SelectedChart == null && charts.Count > 0) SelectedChart = charts[0];
            if (SelectedChart != null) SaveSystem.SelectedChartId = SelectedChart.id;
        }

        private void Start()
        {
            if (_devSelfTest)
            {
                RunSelfTest();
                return;
            }
            if (!string.IsNullOrEmpty(_devLabChart))
            {
                var c = _devLabChart == "blank" ? SaveSystem.CreateBlankChart() : SaveSystem.GetChart(_devLabChart);
                EnterEditor(c);
                return;
            }
            if (!string.IsNullOrEmpty(_devDemoChart))
            {
                var c = SaveSystem.GetChart(_devDemoChart);
                if (c != null) SelectedChart = c;
                StartGame(SelectedChart, false, 0f, _devAutoPlay);
                return;
            }
            EnterMenu();
        }

        private void ParseArgs()
        {
            string[] args;
            try { args = Environment.GetCommandLineArgs(); } catch { args = new string[0]; }
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i] ?? "";
                if (a == "--autoplay") _devAutoPlay = true;
                else if (a.StartsWith("--demo=")) { _devDemoChart = a.Substring("--demo=".Length); _devAutoPlay = true; }
                else if (a.StartsWith("--lab=")) _devLabChart = a.Substring("--lab=".Length);
                else if (a.StartsWith("--shots=")) _devShotsDir = a.Substring("--shots=".Length).Trim('"');
                else if (a == "--selftest") _devSelfTest = true;
                else if (a == "--diag") DevDiag = true;
            }
            _autoPlay = _devAutoPlay;
            if (!string.IsNullOrEmpty(_devShotsDir))
            {
                Directory.CreateDirectory(_devShotsDir);
                StartCoroutine(DemoShotsRoutine());
            }
        }

        // ==================================================================
        // Screen transitions
        // ==================================================================

        private void DestroyStage()
        {
            if (_stage != null) Destroy(_stage.gameObject);
            _stage = null;
        }

        private void DestroyRunner()
        {
            if (Runner != null) Destroy(Runner.gameObject);
            Runner = null;
        }

        private void EnsureStage()
        {
            if (_stage != null) return;
            var go = new GameObject("MenuStage");
            _stage = go.AddComponent<MenuStage>();
            _stage.Initialize(this);
        }

        public void EnterMenu()
        {
            State = AppState.Menu;
            DestroyRunner();
            if (_editor != null) { Destroy(_editor.gameObject); _editor = null; }
            Ui.ClearScreen();
            Ui.ClearOverlay();
            Ui.HideHud();
            EnsureStage();
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Time.timeScale = 1f;
            Ui.ShowMainMenu(SelectedChart, SaveSystem.GetBest(SelectedChart != null ? SelectedChart.id : ""));
            if (SelectedChart != null) Audio.PlayPreview(SelectedChart, true);
        }

        public void OpenSongSelect()
        {
            if (State != AppState.Menu && State != AppState.SongSelect) return;
            State = AppState.SongSelect;
            EnsureStage();
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Ui.ResetSongSelectPage(SelectedChart);
            Ui.ShowSongSelect(SaveSystem.LoadAllCharts(true), SelectedChart);
            if (SelectedChart != null) Audio.PlayPreview(SelectedChart);
        }

        public void SelectChart(ChartData chart)
        {
            if (chart == null) return;
            SelectedChart = SaveSystem.GetChart(chart.id) ?? chart;
            SaveSystem.SelectedChartId = SelectedChart.id;
            if (DevDiag) Debug.Log("[LumenLeap] selectChart id=" + SelectedChart.id + " diff=" + SelectedChart.difficulty + " value=" + SelectedChart.difficultyValue.ToString("0.0"));
            Audio.PlayPreview(SelectedChart, true);
            if (State == AppState.SongSelect)
            {
                Ui.ShowSongSelect(SaveSystem.LoadAllCharts(), SelectedChart);
            }
            else if (State == AppState.Menu)
            {
                Ui.ShowMainMenu(SelectedChart, SaveSystem.GetBest(SelectedChart.id));
            }
        }

        public void PlaySelected()
        {
            if (State != AppState.SongSelect) return; // v4: a chart can only be started from the song-select screen
            if (SelectedChart == null) return;
            StartGame(SelectedChart, false, 0f, _autoPlay);
        }

        public void OpenEditorForSelected()
        {
            if (SelectedChart == null) { EnterEditor(SaveSystem.CreateBlankChart()); return; }
            var copy = SelectedChart.Clone();
            copy.isBuiltIn = SelectedChart.isBuiltIn;
            EnterEditor(copy);
        }

        public void EnterEditor(ChartData source)
        {
            DestroyRunner();
            DestroyStage();
            Ui.ClearScreen();
            Ui.ClearOverlay();
            Ui.HideHud();
            State = AppState.ChartEditor;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Audio.StopPreview();
            if (_editor != null) Destroy(_editor.gameObject);
            if (source == null) source = SaveSystem.CreateBlankChart();
            var go = new GameObject("ChartEditorController");
            _editor = go.AddComponent<ChartEditorController>();
            _editor.Initialize(this, source);
        }

        public void DestroyEditorAndEnterMenu(string selectChartId = null)
        {
            if (_editor != null) { Destroy(_editor.gameObject); _editor = null; }
            if (!string.IsNullOrEmpty(selectChartId))
            {
                var updated = SaveSystem.GetChart(selectChartId);
                if (updated != null)
                {
                    SelectedChart = updated;
                    SaveSystem.SelectedChartId = updated.id;
                }
            }
            else
            {
                SaveSystem.LoadAllCharts(true);
                if (SelectedChart != null)
                {
                    var updated = SaveSystem.GetChart(SelectedChart.id);
                    if (updated != null) SelectedChart = updated;
                }
            }
            EnterMenu();
        }

        public void StartGame(ChartData chart, bool testMode, float startBeat, bool autoplay)
        {
            if (chart == null) return;
            Ui.ClearScreen();
            Ui.ClearOverlay();
            DestroyRunner();
            DestroyStage();
            if (!testMode && _editor != null) { Destroy(_editor.gameObject); _editor = null; }
            if (testMode && _editor != null) _editor.HideForTest();
            _playChart = chart.Clone();
            _playTest = testMode;
            _playStartBeat = startBeat;
            State = AppState.Playing;
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Confined;
            Audio.StopPreview();
            var go = new GameObject("RunnerGame");
            Runner = go.AddComponent<RunnerGame>();
            Runner.Initialize(this, chart, testMode, startBeat, autoplay || _devAutoPlay);
            Ui.ShowHud(Runner.Chart);
            Runner.ApplyLiveSettings();
            Ui.Hud.Refresh(Runner);
        }

        public void StartEditorTest(ChartData chart, float startBeat)
        {
            _playChart = chart.Clone();
            _playTest = true;
            _playStartBeat = startBeat;
            StartGame(chart, true, startBeat, _autoPlay);
        }

        public void PauseGame()
        {
            if (State != AppState.Playing || Runner == null) return;
            State = AppState.Paused;
            Runner.PauseAudio();
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Ui.ShowPause(Runner);
        }

        public void ResumeGame()
        {
            if (State != AppState.Paused || Runner == null) return;
            State = AppState.Playing;
            Ui.ClearScreen();
            Ui.ClearOverlay();
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Confined;
            Runner.BeginResumeCountdown();
        }

        public void RetryRun()
        {
            if (_playChart == null) return;
            bool test = _playTest;
            float sb = _playStartBeat;
            StartGame(_playChart, test, sb, _autoPlay);
        }

        public void ReturnToSongSelect()
        {
            DestroyRunner();
            if (_editor != null) { Destroy(_editor.gameObject); _editor = null; }
            EnsureStage();
            State = AppState.SongSelect;
            Ui.ClearScreen();
            Ui.ClearOverlay();
            Ui.HideHud();
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Ui.ResetSongSelectPage(SelectedChart);
            Ui.ShowSongSelect(SaveSystem.LoadAllCharts(true), SelectedChart);
            if (SelectedChart != null) Audio.PlayPreview(SelectedChart, true);
        }

        public void ReturnToMenu()
        {
            EnterMenu();
        }

        public void ReturnToEditor()
        {
            DestroyRunner();
            Ui.ClearScreen();
            Ui.ClearOverlay();
            Ui.HideHud();
            State = AppState.ChartEditor;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Audio.StopPreview();
            if (_editor != null)
            {
                _editor.ShowAfterTest();
            }
            else
            {
                var chart = _playChart != null ? _playChart : SaveSystem.CreateBlankChart();
                EnterEditor(chart);
            }
        }

        public void NotifyRunFinished(RunnerGame runner, ResultData result)
        {
            LogResult("finished", runner, result);
            if (State != AppState.Playing) return;
            State = AppState.Result;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Ui.ShowResult(result);
        }

        public void NotifyRunFailed(RunnerGame runner, ResultData result)
        {
            LogResult("failed", runner, result);
            if (State != AppState.Playing) return;
            State = AppState.Result;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Ui.ShowResult(result);
        }

        private void LogResult(string how, RunnerGame runner, ResultData result)
        {
            if (result == null) return;
            Debug.Log(string.Format(
                "[LumenLeap] Run{0} chart={1} autoplay={2} test={3} score={4} acc={5:0.0000} perfect={6} great={7} good={8} bad={9} miss={10} total={11} maxCombo={12} fullCombo={13} rank={14} failReason={15}",
                how, result.chart != null ? result.chart.id : "?", runner != null && runner.IsAutoplay, result.isTest, result.score, result.accuracy,
                result.perfect, result.great, result.good, result.bad, result.miss, result.totalNotes, result.maxCombo,
                result.fullCombo, result.RankLetter, result.failReason));
        }

        // ==================================================================
        // Overlay settings / how-to
        // ==================================================================

        public void OpenSettings()
        {
            if (State == AppState.SettingsOverlay || State == AppState.HowToOverlay || State == AppState.ChartEditor) return;
            _overlayReturn = State;
            State = AppState.SettingsOverlay;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Ui.CancelOffsetTest();
            Ui.CancelRebind();
            Ui.ShowSettings();
        }

        public void OpenHowTo()
        {
            if (State == AppState.SettingsOverlay || State == AppState.HowToOverlay) return;
            _overlayReturn = State;
            State = AppState.HowToOverlay;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Ui.ShowHowTo();
        }

        // ==================================================================
        // Tutorial, skins and the 4 control mode practice flow
        // ==================================================================

        public string SkinId { get { return PlayerPrefs.GetString("ll_skin", "whale_default"); } }

        public void EquipSkin(string id)
        {
            PlayerPrefs.SetString("ll_skin", string.IsNullOrEmpty(id) ? "whale_default" : id);
            PlayerPrefs.Save();
            if (DevDiag) Debug.Log("[LumenLeap] equipSkin " + SkinId);
        }

        public void OpenSkinPicker()
        {
            if (State == AppState.SettingsOverlay || State == AppState.HowToOverlay) return;
            _overlayReturn = State;
            State = AppState.HowToOverlay;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            if (DevDiag) Debug.Log("[LumenLeap] skinPicker open");
            Ui.ShowSkinPicker();
        }

        public void OpenTutorial()
        {
            if (State == AppState.SettingsOverlay || State == AppState.HowToOverlay) return;
            _overlayReturn = State;
            State = AppState.HowToOverlay;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            if (DevDiag) Debug.Log("[LumenLeap] tutorial open");
            Ui.ShowTutorial(0);
        }

        public void StartTutorialPractice(int mode)
        {
            if (mode >= 0 && mode <= 3)
            {
                Settings.controlMode = mode;
                SaveSystem.SaveSettings();
            }
            if (DevDiag) Debug.Log("[LumenLeap] tutorialPractice mode=" + Settings.controlMode);
            Audio.StopPreview();
            StartGame(BuildTutorialChart(), false, 0f, false);
        }

        private ChartData BuildTutorialChart()
        {
            var c = new ChartData
            {
                id = "tutorial-basic", title = "新手教程 · 上手练习", subtitle = "BEGINNER PRACTICE", artist = "Lumen Leap Academy",
                difficulty = "教程", difficultyKey = "tutorial", colorHex = "#3EDCFF", audioName = "",
                description = "新手教程练习曲：蓝红块交替、两个长条、一个跳板。",
                bpm = 100f, sourceBpm = 100f, lengthBeats = 24f, rowStepBeats = 0.5f, jumpAirBeats = 2f,
                stars = 1, seed = 1, format = 2, leftExtra = 0, rightExtra = 0
            };
            int rows = Mathf.CeilToInt(c.lengthBeats / c.rowStepBeats) + 12;
            c.rows = new RowData[rows];
            string fx = c.DefaultFx();
            for (int r = 0; r < rows; r++) c.rows[r] = new RowData { mask = c.ActiveMask(), fx = fx };
            c.notes = new[]
            {
                new NoteData { beat = 2f, lane = 5, color = 0, height = 1.32f },
                new NoteData { beat = 3f, lane = 5, color = 1, height = 1.32f },
                new NoteData { beat = 4f, lane = 4, color = 0, height = 1.32f },
                new NoteData { beat = 5f, lane = 6, color = 1, height = 1.32f },
                new NoteData { beat = 6f, lane = 5, color = 0, height = 1.32f },
                new NoteData { beat = 7f, lane = 5, color = 1, height = 1.32f },
                new NoteData { beat = 16.5f, lane = 5, color = 0, height = 2.45f },
                new NoteData { beat = 17f, lane = 5, color = 1, height = 2.45f },
                new NoteData { beat = 17.5f, lane = 5, color = 0, height = 2.45f },
                new NoteData { beat = 18f, lane = 5, color = 1, height = 2.45f },
                new NoteData { beat = 19f, lane = 5, color = 0, height = 1.32f },
                new NoteData { beat = 20f, lane = 4, color = 1, height = 1.32f },
                new NoteData { beat = 21f, lane = 5, color = 0, height = 1.32f },
                new NoteData { beat = 22f, lane = 6, color = 1, height = 1.32f },
                new NoteData { beat = 23f, lane = 5, color = 0, height = 1.32f }
            };
            c.holds = new[]
            {
                new HoldData { beat = 9f, lane = 5, color = 0, lengthBeats = 1.5f, height = 1.32f },
                new HoldData { beat = 12f, lane = 5, color = 1, lengthBeats = 1.5f, height = 1.32f }
            };
            c.pads = new[] { new PadData { beat = 16f, lane = 5 } };
            c.noteCount = c.notes.Length + c.holds.Length;
            c.padCount = c.pads.Length;
            return c;
        }

        public void CloseOverlay()
        {
            if (State != AppState.SettingsOverlay && State != AppState.HowToOverlay) return;
            State = _overlayReturn;
            Ui.CancelOffsetTest();
            Ui.CancelRebind();
            Ui.ClearOverlay();
            SaveSystem.SaveSettings();
            Audio.ApplySettings();
            if (Runner != null) Runner.ApplyLiveSettings();
            if (State == AppState.Playing)
            {
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.Confined;
            }
        }

        public void ApplySettings()
        {
            SaveSystem.SaveSettings();
            if (Audio != null) Audio.ApplySettings();
            if (Runner != null) Runner.ApplyLiveSettings();
        }

        // ==================================================================
        // Offset calibration: runs a one-note, metronome-timed chart in the REAL gameplay scene/HUD
        // ==================================================================

        public void StartOffsetCalibration()
        {
            if (State != AppState.SettingsOverlay || _offsetCalibrating) return;
            _offsetCalibrating = true;
            var chart = BuildOffsetCalibrationChart();
            StartGame(chart, true, 0f, false);
            if (Runner != null) Runner.BeginOffsetProbe(2f); // beat index 2 = the 3rd click of the metronome
        }

        private ChartData BuildOffsetCalibrationChart()
        {
            var c = new ChartData
            {
                id = "offset-calibration",
                title = "偏移测试 · 第 3 拍挥刃",
                subtitle = "OFFSET TEST",
                artist = "Lumen Leap Studio",
                difficulty = "校准",
                difficultyKey = "custom",
                colorHex = "#3EDCFF",
                audioName = "",
                bpm = 80f,
                sourceBpm = 80f,
                lengthBeats = 16f,
                rowStepBeats = 0.5f,
                jumpAirBeats = 2f,
                stars = 1,
                seed = 1,
                format = 2,
                leftExtra = 0,
                rightExtra = 0,
                rows = new RowData[0],
                notes = new NoteData[0],
                pads = new PadData[0],
                holds = new HoldData[0]
            };
            c.EnsureDefaults();
            c.notes = new[] { new NoteData { beat = 2f, lane = ChartData.CenterLane, color = 0, height = 1.32f } };
            c.EnsureDefaults();
            return c;
        }

        private void FinishOffsetCalibration(int measuredMs)
        {
            _offsetCalibrating = false;
            if (GameApp.DevDiag) Debug.Log("[LumenLeap] offsetTest measured=" + measuredMs + "ms recommend=" + GameUi.RecommendOffsetMs(measuredMs) + "ms");
            EnterMenu();
            State = AppState.SettingsOverlay;
            _overlayReturn = AppState.Menu;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Ui.ShowOffsetTestResult(measuredMs);
        }

        private void AbortOffsetCalibration(string message)
        {
            _offsetCalibrating = false;
            EnterMenu();
            State = AppState.SettingsOverlay;
            _overlayReturn = AppState.Menu;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Ui.ShowOffsetTestMessage(message);
        }

        public void QuitGame()
        {
            SaveSystem.SaveSettings();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ==================================================================
        // Input + ticking
        // ==================================================================

        private void Update()
        {
            if (Ui != null && Ui.Hud != null) Ui.Hud.Tick(Time.unscaledDeltaTime);
            if (_offsetCalibrating && State == AppState.Playing && Runner != null)
            {
                if (Runner.OffsetProbeHit)
                {
                    FinishOffsetCalibration(Runner.OffsetProbeDeltaMs);
                    return;
                }
                if (Runner.Beat > 4.5f)
                {
                    AbortOffsetCalibration("没有检测到点击。请在第三拍光块与你重合时，用挥刃键 / 鼠标键点击；再试一次吧。");
                    return;
                }
            }
            switch (State)
            {
                case AppState.Menu:
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) OpenSongSelect();
                    break;
                case AppState.SongSelect:
                    if (Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f) Ui.ScrollSongList(-Mathf.Sign(Input.mouseScrollDelta.y) * 70f);
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) PlaySelected();
                    else if (Input.GetKeyDown(KeyCode.Escape)) { Audio.PlayBack(); ReturnToMenu(); }
                    break;
                case AppState.Playing:
                    if (_offsetCalibrating)
                    {
                        if (Input.GetKeyDown(KeyCode.Escape)) AbortOffsetCalibration("已取消偏移测试。");
                        break;
                    }
                    if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) PauseGame();
                    break;
                case AppState.Paused:
                    if (Input.GetKeyDown(KeyCode.Escape)) ResumeGame();
                    else if (Input.GetKeyDown(KeyCode.R)) RetryRun();
                    break;
                case AppState.SettingsOverlay:
                    // While a key-binding slot is waiting, consume key presses for rebinding first.
                    if (Ui != null && Ui.HandleRebindInput()) break;
                    if (Ui != null && Ui.IsOffsetTestOpen)
                    {
                        if (Input.GetKeyDown(KeyCode.Escape)) Ui.CloseOffsetTest();
                        break;
                    }
                    if (Input.GetKeyDown(KeyCode.Escape)) CloseOverlay();
                    break;
                case AppState.HowToOverlay:
                    if (Input.GetKeyDown(KeyCode.Escape)) CloseOverlay();
                    break;
                case AppState.Result:
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) RetryRun();
                    else if (Input.GetKeyDown(KeyCode.Escape))
                    {
                        if (_playTest && _editor != null) ReturnToEditor();
                        else ReturnToSongSelect();
                    }
                    break;
            }
        }

        // ==================================================================
        // Optional automated capture for documentation / QA
        // ==================================================================

        /// <summary>--selftest: deterministic checks of the pure v2 judgement / score / edge-fall rules in the built player.</summary>
        private void RunSelfTest()
        {
            int pass = 0, fail = 0;
            Action<bool, string> check = (cond, name) =>
            {
                if (cond) pass++;
                else { fail++; Debug.LogError("[LumenLeap] SelfTest FAIL " + name); }
            };

            check(RunnerGame.V2Tier(0f, 0.050f, false) == 0, "same lane 50ms perfect");
            check(RunnerGame.V2Tier(0f, 0.061f, false) == 1, "same lane 61ms great");
            check(RunnerGame.V2Tier(0f, 0.101f, false) == 2, "same lane 101ms good");
            check(RunnerGame.V2Tier(0f, 0.161f, false) == 3, "same lane 161ms bad");
            check(RunnerGame.V2Tier(0f, 0.181f, false) == -1, "same lane 181ms reject");
            check(RunnerGame.V2Tier(0f, 0.060f, false) == 0, "same lane 60ms boundary perfect");
            check(RunnerGame.V2Tier(0f, 0.100f, false) == 1, "same lane 100ms boundary great");
            check(RunnerGame.V2Tier(0f, 0.160f, false) == 2, "same lane 160ms boundary good");
            check(RunnerGame.V2Tier(0f, 0.180f, false) == 3, "same lane 180ms boundary bad");

            float near = ChartData.LaneWidth * 0.5f + ChartData.LaneWidth / 3f;
            check(RunnerGame.V2Tier(near - 0.01f, 0.0405f, false) == 1, "adjacent inner edge 40.5ms great");
            check(RunnerGame.V2Tier(near - 0.01f, 0.081f, false) == 2, "adjacent inner edge 81ms good");
            check(RunnerGame.V2Tier(near - 0.01f, 0.121f, false) == 3, "adjacent inner edge 121ms bad");
            check(RunnerGame.V2Tier(near - 0.01f, 0.179f, false) == 3, "adjacent bad holds 180ms");
            check(RunnerGame.V2Tier(near - 0.01f, 0.181f, false) == -1, "adjacent 181ms reject");
            check(RunnerGame.V2Tier(near + 0.05f, 0.001f, false) == -1, "too far away reject");
            float mid = ChartData.LaneWidth * 0.5f + ChartData.LaneWidth / 6f;
            check(RunnerGame.V2Tier(mid, 0.049f, false) == 0, "mid adjacent 49ms perfect");
            check(RunnerGame.V2Tier(mid, 0.052f, false) == 1, "mid adjacent 52ms great");
            check(RunnerGame.V2Tier(mid, 0.091f, false) == 2, "mid adjacent 91ms good");
            check(RunnerGame.V2Tier(mid, 0.141f, false) == 3, "mid adjacent 141ms bad");

            check(RunnerGame.V2Tier(0f, 0.050f, true) == 1, "wrong colour perfect->great");
            check(RunnerGame.V2Tier(0f, 0.070f, true) == 2, "wrong colour great->good");
            check(RunnerGame.V2Tier(0f, 0.110f, true) == 3, "wrong colour good->bad");
            check(RunnerGame.V2Tier(0f, 0.170f, true) == 3, "wrong colour bad stays bad");

            check(!RunnerGame.V2OutOfTrack(5.99f, 3, 7), "edge 5.99 supported");
            check(RunnerGame.V2OutOfTrack(6.02f, 3, 7), "edge 6.02 falls");
            check(!RunnerGame.V2OutOfTrack(-5.99f, 3, 7), "left edge -5.99 supported");
            check(RunnerGame.V2OutOfTrack(-6.02f, 3, 7), "left edge -6.02 falls");
            check(!RunnerGame.V2OutOfTrack(6.0f, 0, 10), "11-lane edge 6 still supported");
            check(RunnerGame.V2OutOfTrack(12.02f, 0, 10), "11-lane edge 12.02 falls");

            check(RunnerGame.ComputeV2Score(168, 1, 1, 0, 0) == 5952, "score one perfect of 168 = 5952");
            check(RunnerGame.ComputeV2Score(168, 168, 168, 0, 0) == 1000000, "score all perfect = 1,000,000");
            check(RunnerGame.ComputeV2Score(100, 27, 23, 15, 8) == 395400, "score mixed sample = 395400");
            check(RunnerGame.ComputeV2Score(10, 10, 10, 0, 0) == 1000000, "score cap");

            check(MoveKeys.Parse("D", KeyCode.A) == KeyCode.D, "parse key name D");
            check(MoveKeys.Parse("LeftArrow", KeyCode.A) == KeyCode.LeftArrow, "parse arrow key");
            check(MoveKeys.Parse("bogus", KeyCode.D) == KeyCode.D, "bad key name falls back");
            check(MoveKeys.Label(KeyCode.LeftArrow) == "←", "arrow label");
            check(!MoveKeys.IsBindableKey(KeyCode.Mouse0), "mouse not bindable");

            check(Mathf.Abs(RunnerGame.ComputeLiveAccuracy(1, 0, 0, 1) - 1f) < 1e-5f, "live acc 1 judged perfect = 100%");
            check(Mathf.Abs(RunnerGame.ComputeLiveAccuracy(1, 1, 0, 2) - 0.9f) < 1e-5f, "live acc P+G judged = 90%");
            check(Mathf.Abs(RunnerGame.ComputeLiveAccuracy(0, 0, 0, 0)) < 1e-6f, "live acc zero judged = 0");
            check(Mathf.Abs(RunnerGame.ComputeLiveAccuracy(23, 15, 8, 50) - (23f + 12f + 5.2f) / 50f) < 1e-5f, "live acc mixed judged");

            check(GameUi.OffsetDeltaMs(1.523f, 1.5f) == 23, "offset delta late = +23ms");
            check(GameUi.OffsetDeltaMs(1.48f, 1.5f) == -20, "offset delta early = -20ms");
            check(GameUi.RecommendOffsetMs(23) == 25, "offset recommendation rounds to 5ms");
            check(GameUi.RecommendOffsetMs(-18) == -20, "offset recommendation early -20ms");
            check(GameUi.RecommendOffsetMs(135) == 120, "offset recommendation clamps to +120ms");

            // v4: score-based grading boundaries + full-combo / V+ colours
            Func<int, string> grade = sc => new ResultData { score = sc, derivedRank = ResultData.RankFromScore(sc, false) }.RankLetter;
            check(grade(599999) == "F", "grade below 600000 = F");
            check(grade(600000) == "D" && grade(679999) == "D", "grade 600000-679999 = D");
            check(grade(680000) == "C" && grade(759999) == "C", "grade 680000-759999 = C");
            check(grade(760000) == "B" && grade(819999) == "B", "grade 760000-819999 = B");
            check(grade(820000) == "A" && grade(899999) == "A", "grade 820000-899999 = A");
            check(grade(900000) == "S" && grade(959999) == "S", "grade 900000-959999 = S");
            check(grade(960000) == "V" && grade(999999) == "V", "grade 960000-999999 = V");
            check(grade(1000000) == "V+", "grade 1000000 = V+");
            check(new ResultData { derivedRank = ResultData.RankFromScore(1000000, true) }.RankLetter == "F", "failed run = F");
            check(GameUi.RankColor("V+", false).r < GameUi.RankColor("S", false).r - 0.2f, "V+ is blue, other grades white");
            check(GameUi.RankColor("S", true) == GameUi.RankColor("V+", true), "full combo grades are all purple");
            check(!new SettingsData { controlMode = 0 }.MoveByMouse && !new SettingsData { controlMode = 0 }.SlashByKeyboard, "mode A: keyboard move + mouse slash");
            check(new SettingsData { controlMode = 1 }.MoveByMouse && new SettingsData { controlMode = 1 }.SlashByKeyboard, "mode B: mouse move + keyboard slash");
            check(!new SettingsData { controlMode = 2 }.MoveByMouse && new SettingsData { controlMode = 2 }.SlashByKeyboard, "mode C: keyboard move + keyboard slash");
            check(new SettingsData { controlMode = 3 }.MoveByMouse && !new SettingsData { controlMode = 3 }.SlashByKeyboard, "mode D: mouse move + mouse slash");

            Debug.Log("[LumenLeap] SelfTest " + (fail == 0 ? "PASS" : "FAIL") + " " + pass + "/" + (pass + fail));
            Application.Quit(fail == 0 ? 0 : 1);
        }

        private IEnumerator Capture(string name, float delay = 0f)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_devShotsDir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[LumenLeap] capture " + path);
            yield return null;
        }

        private IEnumerator DemoShotsRoutine()
        {
            // This routine is only enabled with the explicit --shots=<dir> developer flag.
            int idx = 0;
            yield return new WaitForSecondsRealtime(2.2f);
            if (State == AppState.Menu) yield return Capture("shot_" + (++idx).ToString("00") + "_menu");
            if (State == AppState.Menu)
            {
                OpenSongSelect();
                yield return new WaitForSecondsRealtime(0.7f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_songselect");
                OpenEditorForSelected();
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_editor");
                EnterMenu();
                yield return new WaitForSecondsRealtime(0.5f);
                OpenSettings();
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_settings");
                CloseOverlay();
                yield return new WaitForSecondsRealtime(0.3f);
                _autoPlay = true;
                StartGame(SelectedChart, false, 0f, true);
            }
            // wait for gameplay and result moments
            if (State == AppState.Playing)
            {
                float spb = SelectedChart != null ? SelectedChart.SecondsPerBeat : 0.5f;
                yield return new WaitForSecondsRealtime(0.35f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_countdown");
                yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, 4f * spb - 0.35f + spb * 1.05f));
                yield return Capture("shot_" + (++idx).ToString("00") + "_hold");
                yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, 8f - 4f * spb - spb * 1.05f));
                yield return Capture("shot_" + (++idx).ToString("00") + "_gameplay_a");
                yield return new WaitForSecondsRealtime(13.0f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_gameplay_b");
                float waited = 0f;
                while (State == AppState.Playing && waited < 120f) { waited += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_result");
            }
            Debug.Log("[LumenLeap] auto shots complete");
            yield return new WaitForSecondsRealtime(0.8f);
            Application.Quit();
        }
    }
}
