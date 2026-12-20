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
        public AudioManager Audio { get; private set; }
        public GameUi Ui { get; private set; }
        public HudUi Hud => Ui != null ? Ui.Hud : null;
        public Camera MainCamera { get; private set; }
        public RunnerGame Runner { get; private set; }
        public ChartData SelectedChart { get; private set; }
        public SettingsData Settings => SaveSystem.Settings;

        private MenuStage _stage;
        private ChartEditorController _editor;
        private AppState _overlayReturn = AppState.Menu;
        private ChartData _playChart;
        private bool _playTest;
        private float _playStartBeat;
        private bool _autoPlay;

        // Developer switches (only active when explicitly passed on the command line)
        private bool _devAutoPlay;
        private string _devDemoChart;
        private string _devLabChart;
        private string _devShotsDir;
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
            Runner.ResumeAudio();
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
            if (State != AppState.Playing) return;
            State = AppState.Result;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Ui.ShowResult(result);
        }

        public void NotifyRunFailed(RunnerGame runner, ResultData result)
        {
            if (State != AppState.Playing) return;
            State = AppState.Result;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Ui.ShowResult(result);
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

        public void CloseOverlay()
        {
            if (State != AppState.SettingsOverlay && State != AppState.HowToOverlay) return;
            State = _overlayReturn;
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
            switch (State)
            {
                case AppState.Menu:
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) PlaySelected();
                    break;
                case AppState.SongSelect:
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) PlaySelected();
                    else if (Input.GetKeyDown(KeyCode.Escape)) { Audio.PlayBack(); ReturnToMenu(); }
                    break;
                case AppState.Playing:
                    if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) PauseGame();
                    break;
                case AppState.Paused:
                    if (Input.GetKeyDown(KeyCode.Escape)) ResumeGame();
                    else if (Input.GetKeyDown(KeyCode.R)) RetryRun();
                    break;
                case AppState.SettingsOverlay:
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
                _autoPlay = true;
                StartGame(SelectedChart, false, 0f, true);
            }
            // wait for gameplay and result moments
            if (State == AppState.Playing)
            {
                yield return new WaitForSecondsRealtime(8.0f);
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
