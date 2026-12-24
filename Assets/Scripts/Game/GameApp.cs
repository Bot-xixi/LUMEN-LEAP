using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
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
        private bool _lastRunAutoplay;
        private float _lastRunPlaybackSpeed = 1f;
        private bool _offsetCalibrating;
        private bool _editorOpenedFromSongSelect;
        public bool EditorOpenedFromSongSelect => _editorOpenedFromSongSelect;
        // ---- scripted beginner lesson: timed on-screen subtitles, driven by Runner.Beat ----
        private struct TutorialCaption { public float from, to; public string step, text; }
        private TutorialCaption[] _tutorialCaptions;
        private int _tutorialCaptionIndex = -1;

        // Developer switches (only active when explicitly passed on the command line)
        private bool _devAutoPlay;
        private string _devDemoChart;
        private string _devLabChart;
        private string _devShotsDir;
        private string _devTutorialShotsDir;
        private string _devV7ShotsDir;
        private string _devV8ShotsDir;
        private string _devSettingsShotsDir;
        private string _devSwingShotsDir;
        private string _devScrollShotsDir;
        private string _devPackageTestDir;
        private string _devPadAirShotsDir;
        private string _devV17ShotsDir;
        private string _devCoverQADir;
        private string _devRangeQADir;
        private string _devV22ShotsDir;
        private string _devJudgeQADir;
        private string _devDeepFishQADir;
        private string _devV34QADir;
        private string _devV52QADir;
        private string _devV53QADir;
        private string _devV54QADir;
        private string _devV55QADir;
        private string _devV56QADir;
        private string _devV58QADir;
        private string _devV60QADir;
        private string _devV63QADir;
        private string _devV64QADir;
        private string _devV65QADir;
        private string _devV65FailQADir;
        private bool _resultExitPending;
        private string _devV57QADir;
        private string _devV37QADir;
        private string _devV38QADir;
        private string _devV39QADir;
        private string _devV40QADir;
        private string _devV43QADir;
        private string _devV46QADir;
        private string _devWinterQADir;
        private string _devV42QADir;
        private bool _devSelfTest;
        private bool _devFilePickTest;
        private bool _devSavePickTest;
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
            DeepFish3DModel.Prewarm(); // shared GLB import; gameplay instantiates it synchronously without a 2D flash
            if (!string.IsNullOrEmpty(_devDeepFishQADir)) { EnterMenu(); StartCoroutine(DeepFishPlayQARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV34QADir)) { EnterMenu(); StartCoroutine(V34QARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV52QADir)) { EnterMenu(); StartCoroutine(V52ClearQARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV53QADir)) { EnterMenu(); StartCoroutine(V53CombatQARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV54QADir)) { EnterMenu(); StartCoroutine(V54HoverPlaceQARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV55QADir)) { EnterMenu(); StartCoroutine(V55PlanarSwingAndAutoSpeedQARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV56QADir)) { EnterMenu(); StartCoroutine(V56AlignAndBatchClearQARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV58QADir)) { EnterMenu(); StartCoroutine(V58TileColorAndJumpQARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV60QADir)) { EnterMenu(); StartCoroutine(V60ResultTransitionQARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV63QADir)) { EnterMenu(); StartCoroutine(V63CompleteResultMusicQARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV64QADir)) { EnterMenu(); StartCoroutine(V64HoldNoBadQARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV65QADir)) { EnterMenu(); StartCoroutine(V65CompleteResultMusicQARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV65FailQADir)) { EnterMenu(); StartCoroutine(V65FailedResultMusicQARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV57QADir)) { EnterMenu(); StartCoroutine(V57FreeSnapPlacementQARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV37QADir)) { EnterMenu(); StartCoroutine(V37QARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV38QADir)) { EnterMenu(); StartCoroutine(V38QARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV39QADir)) { EnterMenu(); StartCoroutine(V39QARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV40QADir)) { EnterMenu(); StartCoroutine(V40QARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV43QADir)) { EnterMenu(); StartCoroutine(V43QARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV46QADir)) { EnterMenu(); StartCoroutine(V46QARoutine()); return; }
            if (!string.IsNullOrEmpty(_devWinterQADir)) { EnterMenu(); StartCoroutine(WinterQARoutine()); return; }
            if (!string.IsNullOrEmpty(_devV42QADir)) { EnterMenu(); StartCoroutine(V42QARoutine()); return; }
            if (_devFilePickTest) { StartCoroutine(FilePickTestRoutine()); return; }
            if (_devSavePickTest) { StartCoroutine(SavePickTestRoutine()); return; }
            Directory.CreateDirectory(SaveSystem.CustomAssetsDir); // visible local store for imported audio / cover files
            PreloadCustomAudio();
            if (!string.IsNullOrEmpty(_devPackageTestDir)) { StartCoroutine(PackageTestRoutine()); return; }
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
                else if (a.StartsWith("--tutorialshots=")) { _devTutorialShotsDir = a.Substring("--tutorialshots=".Length).Trim('"'); _devAutoPlay = true; }
                else if (a.StartsWith("--v7shots=")) { _devV7ShotsDir = a.Substring("--v7shots=".Length).Trim('"'); _devAutoPlay = true; }
                else if (a.StartsWith("--v8shots=")) { _devV8ShotsDir = a.Substring("--v8shots=".Length).Trim('"'); }
                else if (a.StartsWith("--settingsshots=")) { _devSettingsShotsDir = a.Substring("--settingsshots=".Length).Trim('"'); }
                else if (a.StartsWith("--swingshots=")) { _devSwingShotsDir = a.Substring("--swingshots=".Length).Trim('"'); }
                else if (a.StartsWith("--scrollshots=")) { _devScrollShotsDir = a.Substring("--scrollshots=".Length).Trim('"'); }
                else if (a.StartsWith("--packagetest=")) { _devPackageTestDir = a.Substring("--packagetest=".Length).Trim('"'); }
                else if (a.StartsWith("--padairshots=")) { _devPadAirShotsDir = a.Substring("--padairshots=".Length).Trim('"'); }
                else if (a.StartsWith("--v17shots=")) { _devV17ShotsDir = a.Substring("--v17shots=".Length).Trim('"'); }
                else if (a.StartsWith("--coverqa=")) { _devCoverQADir = a.Substring("--coverqa=".Length).Trim('"'); }
                else if (a.StartsWith("--rangeqa=")) { _devRangeQADir = a.Substring("--rangeqa=".Length).Trim('"'); }
                else if (a.StartsWith("--v22shots=")) { _devV22ShotsDir = a.Substring("--v22shots=".Length).Trim('"'); }
                else if (a.StartsWith("--judgeqa=")) { _devJudgeQADir = a.Substring("--judgeqa=".Length).Trim('"'); }
                else if (a.StartsWith("--deepfishqa=")) { _devDeepFishQADir = a.Substring("--deepfishqa=".Length).Trim('"'); }
                else if (a.StartsWith("--v34qa=")) { _devV34QADir = a.Substring("--v34qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v37qa=")) { _devV37QADir = a.Substring("--v37qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v38qa=")) { _devV38QADir = a.Substring("--v38qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v39qa=")) { _devV39QADir = a.Substring("--v39qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v40qa=")) { _devV40QADir = a.Substring("--v40qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v43qa=")) { _devV43QADir = a.Substring("--v43qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v52qa=")) { _devV52QADir = a.Substring("--v52qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v53qa=")) { _devV53QADir = a.Substring("--v53qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v54qa=")) { _devV54QADir = a.Substring("--v54qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v55qa=")) { _devV55QADir = a.Substring("--v55qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v56qa=")) { _devV56QADir = a.Substring("--v56qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v58qa=")) { _devV58QADir = a.Substring("--v58qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v60qa=")) { _devV60QADir = a.Substring("--v60qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v63qa=")) { _devV63QADir = a.Substring("--v63qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v64qa=")) { _devV64QADir = a.Substring("--v64qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v65qa=")) { _devV65QADir = a.Substring("--v65qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v65failqa=")) { _devV65FailQADir = a.Substring("--v65failqa=".Length).Trim('"'); }
                else if (a.StartsWith("--v57qa=")) { _devV57QADir = a.Substring("--v57qa=".Length).Trim('"'); }
                else if (a.StartsWith("--v46qa=")) { _devV46QADir = a.Substring("--v46qa=".Length).Trim('"'); }
                else if (a.StartsWith("--winterqa=")) { _devWinterQADir = a.Substring("--winterqa=".Length).Trim('"'); }
                else if (a.StartsWith("--v42qa=")) { _devV42QADir = a.Substring("--v42qa=".Length).Trim('"'); }
                else if (a == "--selftest") _devSelfTest = true;
                else if (a == "--filepicktest") _devFilePickTest = true;
                else if (a == "--savepicktest") _devSavePickTest = true;
                else if (a == "--diag") DevDiag = true;
            }
            _autoPlay = _devAutoPlay;
            if (!string.IsNullOrEmpty(_devTutorialShotsDir))
            {
                Directory.CreateDirectory(_devTutorialShotsDir);
                _devShotsDir = _devTutorialShotsDir;
                StartCoroutine(TutorialShotsRoutine());
            }
            else if (!string.IsNullOrEmpty(_devV7ShotsDir))
            {
                Directory.CreateDirectory(_devV7ShotsDir);
                _devShotsDir = _devV7ShotsDir;
                StartCoroutine(V7ShotsRoutine());
            }
            else if (!string.IsNullOrEmpty(_devV8ShotsDir))
            {
                Directory.CreateDirectory(_devV8ShotsDir);
                _devShotsDir = _devV8ShotsDir;
                StartCoroutine(V8ShotsRoutine());
            }
            else if (!string.IsNullOrEmpty(_devSettingsShotsDir))
            {
                Directory.CreateDirectory(_devSettingsShotsDir);
                _devShotsDir = _devSettingsShotsDir;
                StartCoroutine(SettingsShotsRoutine());
            }
            else if (!string.IsNullOrEmpty(_devSwingShotsDir))
            {
                Directory.CreateDirectory(_devSwingShotsDir);
                _devShotsDir = _devSwingShotsDir;
                StartCoroutine(SwingShotsRoutine());
            }
            else if (!string.IsNullOrEmpty(_devScrollShotsDir))
            {
                Directory.CreateDirectory(_devScrollShotsDir);
                _devShotsDir = _devScrollShotsDir;
                StartCoroutine(ScrollShotsRoutine());
            }
            else if (!string.IsNullOrEmpty(_devPadAirShotsDir))
            {
                Directory.CreateDirectory(_devPadAirShotsDir);
                _devShotsDir = _devPadAirShotsDir;
                StartCoroutine(PadAirShotsRoutine());
            }
            else if (!string.IsNullOrEmpty(_devV17ShotsDir))
            {
                Directory.CreateDirectory(_devV17ShotsDir);
                _devShotsDir = _devV17ShotsDir;
                StartCoroutine(V17ShotsRoutine());
            }
            else if (!string.IsNullOrEmpty(_devCoverQADir))
            {
                Directory.CreateDirectory(_devCoverQADir);
                _devShotsDir = _devCoverQADir;
                StartCoroutine(CoverQARoutine());
            }
            else if (!string.IsNullOrEmpty(_devRangeQADir))
            {
                Directory.CreateDirectory(_devRangeQADir);
                _devShotsDir = _devRangeQADir;
                StartCoroutine(RangeQARoutine());
            }
            else if (!string.IsNullOrEmpty(_devV22ShotsDir))
            {
                Directory.CreateDirectory(_devV22ShotsDir);
                _devShotsDir = _devV22ShotsDir;
                StartCoroutine(V22ShotsRoutine());
            }
            else if (!string.IsNullOrEmpty(_devJudgeQADir))
            {
                Directory.CreateDirectory(_devJudgeQADir);
                _devShotsDir = _devJudgeQADir;
                StartCoroutine(JudgeQARoutine());
            }
            else if (!string.IsNullOrEmpty(_devShotsDir))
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
            Audio.FadeOutResultMusic();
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
            Audio.StopPreview();
            Audio.FadeOutResultMusic();
            Audio.PlayMenuTheme();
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
            if (State == AppState.Menu) { Audio.StopPreview(); Audio.PlayMenuTheme(); }
            else Audio.PlayPreview(SelectedChart, true);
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
            StartCoroutine(LoadingThenStart(SelectedChart, _autoPlay));
        }

        /// <summary>v9: "Autoplay" launches the chart's saved auto route. All player input is ignored and the score is not recorded.</summary>
        public void AutoplaySelected()
        {
            if (State != AppState.SongSelect || SelectedChart == null) return;
            var chart = SelectedChart;
            string err = "";
            bool ok;
            if (chart.autoRoute == null || chart.autoRoute.Length == 0) ok = RunnerGame.RebuildAutoRoute(chart, out err);
            else ok = RunnerGame.ValidateAutoRoute(chart, out err);
            chart.autoRouteValid = ok;
            chart.autoRouteError = ok ? "" : err;
            if (!ok)
            {
                Ui.SetSongSelectNotice("自动演示不可用：" + err, new Color(1f, 0.5f, 0.6f));
                Debug.Log("[LumenLeap] autoRoute invalid chart=" + chart.id + " reason=" + err);
                return;
            }
            Ui.SetSongSelectNotice("", Color.white);
            if (DevDiag) Debug.Log("[LumenLeap] autoRoute valid chart=" + chart.id + " points=" + chart.autoRoute.Length);
            StartCoroutine(LoadingThenStart(chart, true));
        }

        /// <summary>~3s loading animation between "开始演奏" and the gameplay scene (no input during it).</summary>
        private IEnumerator LoadingThenStart(ChartData chart, bool autoplay)
        {
            State = AppState.Loading;
            Audio.StopPreview();
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Ui.ShowLoading(chart);
            if (AudioManager.IsFileAudio(chart.audioName) && !Audio.HasClip(chart.audioName))
                yield return Audio.LoadAudioFileRoutine(chart.audioName);
            float t = 0f;
            const float dur = 3f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                Ui.UpdateLoading(Mathf.Clamp01(t / dur), chart);
                yield return null;
            }
            Ui.UpdateLoading(1f, chart);
            StartGame(chart, false, 0f, autoplay);
        }

        private void PreloadCustomAudio()
        {
            var charts = SaveSystem.LoadAllCharts();
            for (int i = 0; i < charts.Count; i++)
            {
                var a = charts[i] != null ? charts[i].audioName : "";
                if (AudioManager.IsFileAudio(a) && !Audio.HasClip(a)) StartCoroutine(Audio.LoadAudioFileRoutine(a));
            }
        }

        /// <summary>Developer check for the native import dialog: run with --filepicktest; the window can be closed externally.</summary>
        private IEnumerator FilePickTestRoutine()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            Debug.Log("[LumenLeap] filepicktest open title=LumenLeapFilePickTest");
            string path = FilePicker.OpenFile("LumenLeapFilePickTest", "所有文件|*.*|", "txt");
            Debug.Log("[LumenLeap] filepicktest returned path=" + path);
            yield return new WaitForSecondsRealtime(0.25f);
            Application.Quit();
        }

        private IEnumerator SavePickTestRoutine()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            Debug.Log("[LumenLeap] savepicktest open title=LumenLeapSaveFilePickTest");
            string path = FilePicker.SaveFile("LumenLeapSaveFilePickTest", "鲸跃谱面包 (*.llchart)|*.llchart|所有文件|*.*|", "LumenLeapSavePickTest.llchart", "llchart");
            Debug.Log("[LumenLeap] savepicktest returned path=" + path);
            yield return new WaitForSecondsRealtime(0.25f);
            Application.Quit();
        }

        public void OpenEditorForSelected()
        {
            if (SelectedChart == null) { EnterEditor(SaveSystem.CreateBlankChart()); return; }
            var copy = SelectedChart.Clone();
            copy.isBuiltIn = SelectedChart.isBuiltIn;
            EnterEditor(copy);
        }

        /// <summary>v46: the song-select "编辑该谱面" button first opens the edit-current / create-new-difficulty chooser.</summary>
        public void EditSelectedChartFromSongSelect()
        {
            if (State != AppState.SongSelect || SelectedChart == null) return;
            Ui.ShowEditChartPrompt(SelectedChart);
        }

        /// <summary>v22/v46: edit the currently selected difficulty (entered from the new chooser).</summary>
        public void EditCurrentDifficultyFromSongSelect()
        {
            if (State != AppState.SongSelect || SelectedChart == null) return;
            Ui.CloseEditChartPrompt();
            var copy = SelectedChart.Clone();
            copy.isBuiltIn = SelectedChart.isBuiltIn;
            EnterEditor(copy);
            _editorOpenedFromSongSelect = true;
        }

        private static string DifficultySlug(string raw)
        {
            var sb = new System.Text.StringBuilder();
            string s = (raw ?? "").Trim().ToLowerInvariant();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                bool ascii = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
                if (ascii) sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
            }
            return sb.ToString().Trim('-');
        }

        private static string DifficultyHash(string raw)
        {
            uint h = 2166136261u;
            string s = raw ?? "";
            for (int i = 0; i < s.Length; i++) { h ^= s[i]; h *= 16777619u; }
            return h.ToString("x8");
        }

        /// <summary>v68: validate and create a new sibling difficulty as an EMPTY playable chart.
        /// Only song-level metadata/timing (audio, BPM, length, width, preview and bpm map) is inherited;
        /// notes/holds/yellow notes/pads/tiles effects/stage events are never copied. The original chart
        /// is never modified; the new blank chart is saved as a separate custom JSON and opened in the editor.</summary>
        public bool TryCreateNewDifficultyFromSelected(string rawName, string rawValue, out string error)
        {
            error = "";
            if (State != AppState.SongSelect || SelectedChart == null) { error = "当前不在选曲界面。"; return false; }
            string name = (rawName ?? "").Trim();
            if (name.Length < 1 || name.Length > 24) { error = "难度名称需为 1–24 个字符。"; return false; }
            for (int i = 0; i < name.Length; i++) if (char.IsControl(name[i])) { error = "难度名称不能包含控制字符。"; return false; }
            float value;
            string vs = (rawValue ?? "").Trim().Replace(',', '.');
            if (!float.TryParse(vs, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value) ||
                float.IsNaN(value) || float.IsInfinity(value) || value < 0.1f || value > 99.9f)
            { error = "难度值请输入 0.1–99.9 之间的数字。"; return false; }
            value = Mathf.Round(value * 10f) / 10f;

            ChartData src = SelectedChart;
            var all = SaveSystem.LoadAllCharts();
            string groupKey = string.IsNullOrEmpty(src.songId) ? src.id : src.songId;
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i]; if (c == null) continue;
                string g = string.IsNullOrEmpty(c.songId) ? c.id : c.songId;
                if (g == groupKey && string.Equals((c.difficulty ?? "").Trim(), name, StringComparison.OrdinalIgnoreCase))
                { error = "这首歌已经有「" + name + "」难度了，请换一个名称。"; return false; }
            }
            string baseKey = DifficultySlug(name);
            if (baseKey.Length == 0) baseKey = "difficulty-" + DifficultyHash(name);
            string key = baseKey; int suffix = 2;
            while (HasDifficultyKey(all, groupKey, key)) { key = baseKey + "-" + suffix; suffix++; }
            string baseId = groupKey + "-" + key;
            string id = baseId; suffix = 2;
            while (HasChartId(all, id)) { id = baseId + "-" + suffix; suffix++; }

            ChartData created = SaveSystem.CreateBlankChart();
            created.id = id;
            created.songId = groupKey;
            created.title = src.title;
            created.subtitle = src.subtitle;
            created.artist = src.artist;
            created.audioName = src.audioName;
            created.jacket = src.jacket;
            created.songOrder = src.songOrder;
            created.bpm = src.bpm;
            created.sourceBpm = src.sourceBpm;
            created.lengthBeats = src.lengthBeats;
            created.rowStepBeats = src.rowStepBeats;
            created.jumpAirBeats = src.jumpAirBeats;
            created.musicOffsetMs = src.musicOffsetMs;
            created.previewStartSec = src.previewStartSec;
            created.previewEndSec = src.previewEndSec;
            created.leftExtra = src.leftExtra;
            created.rightExtra = src.rightExtra;
            // A tempo map is song timing (needed to stay synced with the same recording), not note data.
            // JsonUtility cannot deserialize a top-level array; Clone() deep-copies the
            // chart as an object, then we detach only the tempo-map array from it.
            created.bpmChanges = src.Clone().bpmChanges;
            created.difficulty = name;
            created.difficultyKey = key;
            created.difficultyValue = value;
            created.stars = Mathf.Clamp(Mathf.RoundToInt(value), 1, 20);
            created.description = "新建空谱面：从空白的光轨开始编写《" + src.title + "》的新难度。";
            created.isBuiltIn = false;
            created.filePath = null;
            created.format = 2;
            created.noteCount = 0;
            created.padCount = 0;
            created.notes = new NoteData[0];
            created.holds = new HoldData[0];
            created.yellowNotes = new YellowData[0];
            created.pads = new PadData[0];
            created.slides = new SlideData[0];
            created.tileEffects = new TileEffectData[0];
            created.tileColors = new TileColorEntry[0];
            created.stageEvents = new StageEventData[0];
            created.autoRoute = new AutoRoutePoint[0];
            created.autoRouteValid = false;
            created.autoRouteError = "";
            created.colorHex = "#" + ColorUtility.ToHtmlStringRGB(GameUi.DifficultyColor(created));
            int blankRows = Mathf.CeilToInt(created.lengthBeats / created.rowStepBeats) + 12;
            created.rows = new RowData[blankRows];
            int blankMask = created.ActiveMask();
            for (int r = 0; r < blankRows; r++) created.rows[r] = new RowData { mask = blankMask, fx = created.DefaultFx() };
            try { SaveSystem.SaveCustom(created); }
            catch (Exception e) { error = "保存新难度失败：" + e.Message; return false; }

            var refreshed = SaveSystem.LoadAllCharts(true);
            ChartData persisted = created;
            for (int i = 0; i < refreshed.Count; i++) if (refreshed[i] != null && refreshed[i].id == id) { persisted = refreshed[i]; break; }
            SelectedChart = persisted;
            SaveSystem.SelectedChartId = persisted.id;
            Ui.ClearOverlay();
            EnterEditor(persisted.Clone());
            _editorOpenedFromSongSelect = true;
            Debug.Log("[LumenLeap] v68 blankDifficulty id=" + persisted.id + " name=" + persisted.difficulty + " key=" + persisted.difficultyKey +
                      " value=" + persisted.difficultyValue.ToString("0.0") + " from=" + src.id + " file=" + persisted.filePath +
                      " notes=" + persisted.notes.Length + " holds=" + persisted.holds.Length + " yellow=" + persisted.yellowNotes.Length +
                      " pads=" + persisted.pads.Length + " slides=" + persisted.slides.Length + " tileEffects=" + persisted.tileEffects.Length +
                      " tileColors=" + persisted.tileColors.Length + " stageEvents=" + persisted.stageEvents.Length +
                      " rows=" + persisted.rows.Length + " rowStep=" + persisted.rowStepBeats.ToString("0.###") +
                      " bpm=" + persisted.bpm.ToString("0.###") + " length=" + persisted.lengthBeats.ToString("0.###") +
                      " lanes=" + persisted.LaneCount + " audio=" + persisted.audioName + " bpmChanges=" + persisted.bpmChanges.Length);
            return true;
        }

        private static bool HasDifficultyKey(List<ChartData> all, string groupKey, string key)
        {
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i]; if (c == null) continue;
                string g = string.IsNullOrEmpty(c.songId) ? c.id : c.songId;
                if (g == groupKey && string.Equals(c.difficultyKey ?? "", key, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static bool HasChartId(List<ChartData> all, string id)
        {
            for (int i = 0; i < all.Count; i++) if (all[i] != null && string.Equals(all[i].id, id, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>v9: the chart-lab entry shows the whole chart library first (pick any chart to edit, or create a new one).</summary>
        public void OpenChartLibrary()
        {
            if (State != AppState.Menu && State != AppState.SongSelect) return;
            if (_editor != null) { Destroy(_editor.gameObject); _editor = null; }
            DestroyRunner();
            EnsureStage();
            State = AppState.ChartLibrary;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Audio.StopPreview();
            Audio.FadeOutResultMusic();
            Audio.StopMenuTheme();
            Ui.ClearScreen();
            Ui.ClearOverlay();
            Ui.HideHud();
            Ui.ShowChartLibrary(SaveSystem.LoadAllCharts(true));
        }

        public void EditChartFromLibrary(ChartData chart)
        {
            if (State != AppState.ChartLibrary || chart == null) return;
            EnterEditor(chart);
        }

        public void NewChartFromLibrary()
        {
            if (State != AppState.ChartLibrary) return;
            EnterEditor(SaveSystem.CreateBlankChart());
        }

        public void CloseChartLibrary()
        {
            if (State != AppState.ChartLibrary) return;
            EnterMenu();
        }

        /// <summary>v13: import a portable .llchart package (chart + bundled audio/cover) from the chart library.</summary>
        public void ImportChartPackageFromDialog()
        {
            if (State != AppState.ChartLibrary) return;
            string path = FilePicker.OpenFile("导入谱面包（.llchart）", "鲸跃谱面包 (*.llchart)|*.llchart|所有文件|*.*|", "llchart");
            if (string.IsNullOrEmpty(path)) return;
            ChartData imported;
            string message;
            if (!ChartPackage.Import(path, out imported, out message))
            {
                Ui.SetChartLibraryInfo("导入失败：" + message, new Color(1f, 0.45f, 0.55f));
                Debug.Log("[LumenLeap] chartPackage import failed path=" + path + " msg=" + message);
                return;
            }
            if (AudioManager.IsFileAudio(imported.audioName) && !Audio.HasClip(imported.audioName))
                StartCoroutine(Audio.LoadAudioFileRoutine(imported.audioName));
            Ui.ShowChartLibrary(SaveSystem.LoadAllCharts(true));
            Ui.SetChartLibraryInfo("✓ " + message, Palette.Cyan);
            Debug.Log("[LumenLeap] chartPackage imported id=" + imported.id + " title=" + imported.title + " audio=" + imported.audioName + " jacket=" + imported.jacket + " msg=" + message);
        }

        public void EnterEditor(ChartData source)
        {
            _editorOpenedFromSongSelect = false;
            DestroyRunner();
            DestroyStage();
            Ui.ClearScreen();
            Ui.ClearOverlay();
            Ui.HideHud();
            State = AppState.ChartEditor;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Audio.StopPreview();
            Audio.FadeOutResultMusic();
            Audio.StopMenuTheme();
            if (_editor != null) Destroy(_editor.gameObject);
            if (source == null) source = SaveSystem.CreateBlankChart();
            var go = new GameObject("ChartEditorController");
            _editor = go.AddComponent<ChartEditorController>();
            _editor.Initialize(this, source);
        }

        public void DestroyEditorAndEnterMenu(string selectChartId = null)
        {
            bool returnToSelect = _editorOpenedFromSongSelect;
            _editorOpenedFromSongSelect = false;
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
            if (returnToSelect) ReturnToSongSelect();
            else EnterMenu();
        }

        public void StartGame(ChartData chart, bool testMode, float startBeat, bool autoplay, float playbackSpeed = 1f)
        {
            if (chart == null) return;
            if (chart.id != "tutorial-basic")
            {
                _tutorialCaptions = null;
                _tutorialCaptionIndex = -1;
                if (Ui != null) Ui.Hud.HideTutorialCaption();
            }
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
            Audio.FadeOutResultMusic();
            Audio.StopMenuTheme();
            var go = new GameObject("RunnerGame");
            Runner = go.AddComponent<RunnerGame>();
            _lastRunAutoplay = autoplay || _devAutoPlay;
            _lastRunPlaybackSpeed = Mathf.Clamp(playbackSpeed <= 0f ? 1f : playbackSpeed, 0.1f, 1.2f);
            Runner.Initialize(this, chart, testMode, startBeat, autoplay || _devAutoPlay, _lastRunPlaybackSpeed);
            Ui.ShowHud(Runner.Chart);
            Runner.ApplyLiveSettings();
            Ui.Hud.Refresh(Runner);
        }

        public void StartEditorTest(ChartData chart, float startBeat, bool autoplay = false, float playbackSpeed = 1f)
        {
            _playChart = chart.Clone();
            _playTest = true;
            _playStartBeat = startBeat;
            bool auto = autoplay || _autoPlay;
            // v55: only the editor's preview Auto carries its current 试听倍速 into the runner (manual test stays 1x).
            StartGame(chart, true, startBeat, auto, auto ? playbackSpeed : 1f);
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
            StartGame(_playChart, test, sb, _lastRunAutoplay, _lastRunPlaybackSpeed);
        }

        public bool ResultExitPending => _resultExitPending;

        /// <summary>v66: every Result exit button/hotkey goes through a short visual transition that
        /// covers the 0.45 s result-music fade before the destination is built.</summary>
        public void RequestResultExit(ResultExitKind kind)
        {
            if (State != AppState.Result || _resultExitPending || Ui == null) return;
            if (kind == ResultExitKind.Retry && _playChart == null) return;
            _resultExitPending = true;
            Audio.FadeOutResultMusic();
            if (DevDiag) Debug.Log("[LumenLeap] resultExit begin kind=" + kind);
            Ui.PlayResultExitTransition(
                () =>
                {
                    if (DevDiag) Debug.Log("[LumenLeap] resultExit midpoint kind=" + kind);
                    CommitResultExit(kind);
                },
                () =>
                {
                    _resultExitPending = false;
                    if (DevDiag) Debug.Log("[LumenLeap] resultExit done kind=" + kind);
                });
        }

        private void CommitResultExit(ResultExitKind kind)
        {
            if (State != AppState.Result) return;
            switch (kind)
            {
                case ResultExitKind.Retry: RetryRun(); break;
                case ResultExitKind.SongSelect: ReturnToSongSelect(); break;
                case ResultExitKind.Menu: ReturnToMenu(); break;
                case ResultExitKind.Editor: ReturnToEditor(); break;
            }
        }

        public void ReturnToSongSelect()
        {
            Audio.FadeOutResultMusic();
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
            Audio.FadeOutResultMusic();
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
            // v63: finished (Complete/Full Combo/All Perfect) results get the new original
            // bright looping fanfare; Failed keeps its existing lowered run-music behaviour.
            if (!result.failed) Audio.PlayCompleteTheme();
            Ui.ShowResult(result);
        }

        public void NotifyRunFailed(RunnerGame runner, ResultData result)
        {
            LogResult("failed", runner, result);
            if (State != AppState.Playing) return;
            State = AppState.Result;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            // v65: hand the current slowed run-track to AudioManager as the loopable Failed theme.
            Audio.PlayFailedResultTheme(runner != null ? runner.RunMusicSource : null, runner != null && runner.UsingMetronome);
            Ui.ShowResult(result);
        }

        private void LogResult(string how, RunnerGame runner, ResultData result)
        {
            if (result == null) return;
            Debug.Log(string.Format(
                "[LumenLeap] Run{0} outcome={1} chart={2} autoplay={3} test={4} score={5} acc={6:0.0000} perfect={7} great={8} good={9} bad={10} miss={11} total={12} maxCombo={13} fullCombo={14} rank={15} failReason={16}",
                how, result.OutcomeLabel, result.chart != null ? result.chart.id : "?", runner != null && runner.IsAutoplay, result.isTest, result.score, result.accuracy,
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
            if (Ui != null) Ui.RefreshHeroSkinLabel();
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
            // StartGame clears old captions for normal charts; build the new lesson captions right after it.
            StartGame(BuildTutorialChart(), false, 0f, _autoPlay);
            _tutorialCaptions = BuildTutorialCaptions();
            _tutorialCaptionIndex = -1;
        }

        private static string TutKeyLabel(string raw)
        {
            return MoveKeys.Label(MoveKeys.Parse(raw, KeyCode.None));
        }

        private string TutMoveHint()
        {
            var s = Settings;
            if (s.MoveByMouse) return "左右移动鼠标（指针会锁定）";
            return TutKeyLabel(s.leftKey1) + " / " + TutKeyLabel(s.leftKey2) + " 左移、" + TutKeyLabel(s.rightKey1) + " / " + TutKeyLabel(s.rightKey2) + " 右移";
        }

        private string TutBlueAction()
        {
            var s = Settings;
            return s.SlashByKeyboard ? "按 " + TutKeyLabel(s.SlashBlueKey) + " 蓝刃" : "点击鼠标左键（蓝刃）";
        }

        private string TutRedAction()
        {
            var s = Settings;
            return s.SlashByKeyboard ? "按 " + TutKeyLabel(s.SlashRedKey) + " 红刃" : "点击鼠标右键（红刃）";
        }

        private static void AddTutCaption(List<TutorialCaption> list, float from, float to, string step, string text)
        {
            list.Add(new TutorialCaption { from = from, to = to, step = step, text = text });
        }

        private TutorialCaption[] BuildTutorialCaptions()
        {
            var l = new List<TutorialCaption>();
            string mv = TutMoveHint();
            string blue = TutBlueAction();
            string red = TutRedAction();
            AddTutCaption(l, 0f, 4f, "新手教程 · 欢迎", "欢迎来到《鲸跃光轨》！这是会陪你一路向前的双刃音游：跟着节拍，在光轨上奔跑并挥刃击碎光块。");
            AddTutCaption(l, 4f, 8f, "01 · 左右移动", "先学左右移动：" + mv + "。试着左右移动，站在光轨中央。");
            AddTutCaption(l, 8f, 13f, "02 · 地形会变化", "看前方：地砖会飞走、下沉、左右平移。注意左半边会塌陷——先读完提示，再提前移到右半边！");
            AddTutCaption(l, 13f, 18f, "地形变化 · 往右", "左边开始塌陷了！还有几拍才到塌陷区——保持在右边两列有光的地砖上。");
            AddTutCaption(l, 18f, 23f, "地形变化 · 准备", "很好！接下来右半边也会塌陷。看准前方的缺口，准备往左边移动 ←");
            AddTutCaption(l, 23f, 28f, "地形变化 · 往左", "右边已经开始塌陷！趁现在迅速移到左边三列有光的地砖上，站稳就安全。");
            AddTutCaption(l, 28f, 32f, "地形变化 · 完成", "干得漂亮！地砖会消失或移动，提前观察、左右调整就能稳稳通过。");
            AddTutCaption(l, 32f, 38f, "03 · 跳板", "踩上发光的跳板会自动腾空约 2 拍。空中的光块，要在腾空时挥刃才能打到。");
            AddTutCaption(l, 38f, 44f, "跳板 · 试一次", "前方中央有一块跳板——走到中间那列，踩上去试试！起跳后不用再按跳跃键。");
            AddTutCaption(l, 44f, 57f, "跳板 · 连续跳", "连续跳板来了！保持在中间那列，接住每一块跳板。");
            AddTutCaption(l, 57f, 61f, "跳板 · 完成", "漂亮！跳板能带你越过地形，也能够到空中的音符。");
            AddTutCaption(l, 61f, 66f, "04 · 蓝色音符", "现在认识蓝色光块。当它到达你面前时，" + blue + " 挥砍。");
            AddTutCaption(l, 66f, 75f, "蓝色音符 · 练习", "蓝色音符已经出现！看清它靠近的时机：" + blue + " 挥砍！");
            AddTutCaption(l, 75f, 80f, "05 · 红色音符", "接下来是红色光块：红色要用红刃——" + red + "。看清颜色再出手。");
            AddTutCaption(l, 80f, 90f, "红色音符 · 练习", "红色音符已经出现！看清颜色再出手：" + red + " 挥砍！");
            AddTutCaption(l, 90f, 95f, "06 · 红蓝双押", "蓝色和红色光块在同一格同时出现时，" + blue + " 和 " + red + " 要一起按，左右手同时挥刃！");
            AddTutCaption(l, 95f, 105f, "双押 · 练习", "双押练习：两只手一起挥刃，同时击碎红蓝两颗光块！");
            AddTutCaption(l, 105f, 110f, "07 · 长条 HOLD", "长条音符：在起点按住对应的手并保持到光带尽头；中途松开或移开就会 MISS。");
            AddTutCaption(l, 110f, 115f, "长条 · 蓝长条", "蓝色长条已经在前方了——" + blue + " 并按住不放，直到光带结束！");
            AddTutCaption(l, 115f, 120f, "长条 · 红长条", "接着是红色长条：" + red + " 并按住，直到光带结束。");
            AddTutCaption(l, 120f, 124f, "长条 · 完成", "太棒了！长条不能只点一下，要一直按住并留在同一列。");
            AddTutCaption(l, 124f, 128f, "08 · 综合练习", "把学到的都用上：看准颜色、提前移动、配合双押和长条。准备好了吗？");
            AddTutCaption(l, 128f, 135f, "综合练习 · 开始", "综合练习开始！看清光块的颜色和位置，连续挥刃吧。");
            AddTutCaption(l, 135f, 140f, "教程完成", "恭喜！你已经熟悉《鲸跃光轨》的玩法了。去选曲界面挑战一首真正的歌曲吧！");
            return l.ToArray();
        }
        private void UpdateTutorialCaptions()
        {
            if (Runner == null || _tutorialCaptions == null) return;
            if (!Runner.IsRunning || Runner.IsFalling || Runner.IsFinished)
            {
                if (_tutorialCaptionIndex != -1)
                {
                    Ui.Hud.HideTutorialCaption();
                    _tutorialCaptionIndex = -1;
                }
                return;
            }
            float b = Runner.Beat;
            int idx = -1;
            for (int i = 0; i < _tutorialCaptions.Length; i++)
            {
                if (b >= _tutorialCaptions[i].from && b < _tutorialCaptions[i].to) { idx = i; break; }
            }
            if (idx == _tutorialCaptionIndex) return;
            _tutorialCaptionIndex = idx;
            if (idx >= 0)
            {
                Ui.Hud.ShowTutorialCaption(_tutorialCaptions[idx].step, _tutorialCaptions[idx].text);
                if (DevDiag) Debug.Log("[LumenLeap] tutorialCaption beat=" + b.ToString("0.0") + " [" + idx + "] " + _tutorialCaptions[idx].step);
            }
            else
            {
                Ui.Hud.HideTutorialCaption();
                if (DevDiag) Debug.Log("[LumenLeap] tutorialCaption beat=" + b.ToString("0.0") + " (none)");
            }
        }

        private ChartData BuildTutorialChart()
        {
            var c = new ChartData
            {
                id = "tutorial-basic", title = "新手教程 · 完整互动教程", subtitle = "BEGINNER LESSON", artist = "Lumen Leap Academy",
                difficulty = "教程", difficultyKey = "tutorial", colorHex = "#3EDCFF", audioName = "song_normal",
                description = "新手互动教程：字幕讲解 + 移动 / 地形 / 跳板 / 蓝 / 红 / 双押 / 长条 / 综合练习。",
                bpm = 128f, sourceBpm = 128f, lengthBeats = 140f, rowStepBeats = 0.5f, jumpAirBeats = 2f,
                stars = 1, seed = 1, format = 2, leftExtra = 0, rightExtra = 0
            };
            int rows = Mathf.CeilToInt(c.lengthBeats / c.rowStepBeats) + 12;
            c.rows = new RowData[rows];
            string fx = c.DefaultFx();
            for (int r = 0; r < rows; r++) c.rows[r] = new RowData { mask = c.ActiveMask(), fx = fx };
            // Terrain starts as a full deck. At beats 13 and 23 the left / right strips collapse with a drop
            // animation (RunnerGame.UpdateTutorialCollapse); the collapse site is reached at beats 19 / 29,
            // leaving six beats of reaction time after the preceding subtitle has been readable.
            // Show the three tile-motion effects on safe outer lanes while the text explains terrain.
            for (int r = 20; r < 30; r++) { var f = c.rows[r].fx.ToCharArray(); f[3] = 'X'; f[7] = 'D'; c.rows[r].fx = new string(f); }
            for (int r = 74; r < 80; r++) { var f = c.rows[r].fx.ToCharArray(); f[3] = 'U'; f[7] = 'X'; c.rows[r].fx = new string(f); }

            var ns = new List<NoteData>();
            // Blue notes: four easy centre-lane hits.
            foreach (float b in new[] { 69f, 71f, 73f, 75f }) ns.Add(new NoteData { beat = b, lane = 5, color = 0, height = 1.32f });
            // Red notes: four.
            foreach (float b in new[] { 83f, 85f, 87f, 89f }) ns.Add(new NoteData { beat = b, lane = 5, color = 1, height = 1.32f });
            // Red+blue chords: three.
            foreach (float b in new[] { 98f, 100f, 102f })
            {
                ns.Add(new NoteData { beat = b, lane = 5, color = 0, height = 1.32f });
                ns.Add(new NoteData { beat = b, lane = 5, color = 1, height = 1.32f });
            }
            // Comprehensive section: chord → blue left → red right → final blue hold.
            ns.Add(new NoteData { beat = 131f, lane = 5, color = 0, height = 1.32f });
            ns.Add(new NoteData { beat = 131f, lane = 5, color = 1, height = 1.32f });
            ns.Add(new NoteData { beat = 133f, lane = 4, color = 0, height = 1.32f });
            ns.Add(new NoteData { beat = 134.5f, lane = 6, color = 1, height = 1.32f });
            ns.Sort((a, b) => { int k = a.beat.CompareTo(b.beat); return k != 0 ? k : a.color.CompareTo(b.color); });
            c.notes = ns.ToArray();
            c.holds = new[]
            {
                new HoldData { beat = 114f, lane = 5, color = 0, lengthBeats = 2f, height = 1.32f },
                new HoldData { beat = 118f, lane = 5, color = 1, lengthBeats = 2.5f, height = 1.32f },
                new HoldData { beat = 136f, lane = 5, color = 0, lengthBeats = 1.5f, height = 1.32f }
            };
            c.pads = new[]
            {
                new PadData { beat = 45f, lane = 5 }, new PadData { beat = 49.5f, lane = 5 }, new PadData { beat = 52f, lane = 5 },
                new PadData { beat = 54.5f, lane = 5 }, new PadData { beat = 57f, lane = 5 }
            };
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
            if (_resultExitPending)
            {
                // Block Result hotkeys / double-activation until the visual covers the destination switch.
                if (Ui != null && Ui.IsResultExitTransitionActive) return;
                _resultExitPending = false;
            }
            // tutorial subtitles: driven by the chart beat, non-modal, never pause the music
            if (State == AppState.Playing && Runner != null && _tutorialCaptions != null) UpdateTutorialCaptions();
            else if (_tutorialCaptions != null && Ui != null)
            {
                Ui.Hud.HideTutorialCaption();
                _tutorialCaptionIndex = -1;
            }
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
                    if (Ui != null && Ui.IsEditChartPromptOpen)
                    {
                        if (Input.GetKeyDown(KeyCode.Escape)) Ui.CloseEditChartPrompt();
                        break;
                    }
                    Ui.UpdateSongScroll(Time.unscaledDeltaTime);
                    // whole left half of the screen is the scroll surface
                    if (Input.mousePosition.x < Screen.width * 0.5f && Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f)
                        Ui.ScrollSongList(-Mathf.Sign(Input.mouseScrollDelta.y) * 70f);
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) PlaySelected();
                    else if (Input.GetKeyDown(KeyCode.Escape)) { Audio.PlayBack(); ReturnToMenu(); }
                    break;
                case AppState.Loading:
                    break;
                case AppState.ChartLibrary:
                    if (Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f)
                        Ui.ScrollChartLibrary(-Mathf.Sign(Input.mouseScrollDelta.y) * 70f);
                    if (Input.GetKeyDown(KeyCode.Escape)) { Audio.PlayBack(); CloseChartLibrary(); }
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
                    if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) ResumeGame();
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
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) RequestResultExit(ResultExitKind.Retry);
                    else if (Input.GetKeyDown(KeyCode.Escape)) RequestResultExit(_playTest && _editor != null ? ResultExitKind.Editor : ResultExitKind.SongSelect);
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
            check(RunnerGame.HoldHeadJudgement(0) == Judgement.Perfect, "hold head perfect stays perfect");
            check(RunnerGame.HoldHeadJudgement(1) == Judgement.Great, "hold head great stays great");
            check(RunnerGame.HoldHeadJudgement(2) == Judgement.Good, "hold head good stays good");
            check(RunnerGame.HoldHeadJudgement(3) == Judgement.Miss, "hold head bad tier becomes miss");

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
            Func<int, string> grade = sc => new ResultData { score = sc, derivedRank = ResultData.RankFromScore(sc) }.RankLetter;
            check(grade(599999) == "F", "grade below 600000 = F");
            check(grade(600000) == "D" && grade(679999) == "D", "grade 600000-679999 = D");
            check(grade(680000) == "C" && grade(759999) == "C", "grade 680000-759999 = C");
            check(grade(760000) == "B" && grade(819999) == "B", "grade 760000-819999 = B");
            check(grade(820000) == "A" && grade(899999) == "A", "grade 820000-899999 = A");
            check(grade(900000) == "S" && grade(959999) == "S", "grade 900000-959999 = S");
            check(grade(960000) == "V" && grade(999999) == "V", "grade 960000-999999 = V");
            check(grade(1000000) == "V+", "grade 1000000 = V+");
            var failedHighScore = new ResultData { failed = true, finished = false, score = 700000, derivedRank = ResultData.RankFromScore(700000) };
            check(failedHighScore.OutcomeLabel == "Failed" && failedHighScore.RankLetter == "C", "mid-run fall keeps its score-based C grade while outcome is Failed");
            var completeLowScore = new ResultData { failed = false, finished = true, score = 550000, derivedRank = ResultData.RankFromScore(550000) };
            check(completeLowScore.OutcomeLabel == "Complete" && completeLowScore.RankLetter == "F", "completed low-score run is Complete, never Failed, with grade F");
            check(GameUi.OutcomeColor(false).b > GameUi.OutcomeColor(false).r && GameUi.OutcomeColor(false).b > GameUi.OutcomeColor(false).g &&
                  GameUi.OutcomeColor(true).r > 0.9f && GameUi.OutcomeColor(true).g > 0.9f && GameUi.OutcomeColor(true).b > 0.9f,
                "Complete status is blue and Failed status is white");
            check(GameUi.DifficultyColor(new ChartData { difficulty = "Off" }).Equals(GameUi.DifficultyColor(new ChartData { difficulty = "Off", title = "other" })),
                "difficulty colours do not depend on the song");
            check(GameUi.RankColor("V+", false).r < GameUi.RankColor("S", false).r - 0.2f, "V+ is blue, other grades white");
            check(GameUi.RankColor("S", true).r < GameUi.RankColor("S", false).r - 0.1f, "full combo (not AP) grades are purple");
            check(GameUi.RankColor("V+", true).r < GameUi.RankColor("S", true).r - 0.1f, "AP V+ stays blue, not purple");
            var chordProbe = new[] { new NoteData { beat = 1f, lane = 5, color = 0 }, new NoteData { beat = 1f, lane = 5, color = 1 } };
            check(RunnerGame.HasChordPartner(chordProbe, chordProbe[0]) && RunnerGame.HasChordPartner(chordProbe, chordProbe[1]), "chord partner detection");
            check(!RunnerGame.HasChordPartner(new[] { new NoteData { beat = 1f, lane = 5, color = 0 } }, new NoteData { beat = 1f, lane = 5, color = 0 }), "single note is not a chord");
            // v8: switching songs keeps the chosen difficulty; only Max on a song without Max falls back to High
            var diffTestCharts = SaveSystem.LoadAllCharts(true);
            System.Func<string, List<ChartData>> diffGroup = sid =>
            {
                var g = new List<ChartData>();
                for (int i = 0; i < diffTestCharts.Count; i++) if (diffTestCharts[i].songId == sid) g.Add(diffTestCharts[i]);
                return g;
            };
            var diffOverMax = diffTestCharts.Find(c => c.id == "overclock-nebula");
            var diffOverLow = diffTestCharts.Find(c => c.id == "overclock-nebula-low");
            var diffOverHigh = diffTestCharts.Find(c => c.id == "overclock-nebula-high");
            var diffOverOff = diffTestCharts.Find(c => c.id == "overclock-nebula-off");
            check(diffOverMax != null && GameUi.PickChartPreservingDifficulty(diffGroup("lumen-leap"), diffOverMax).difficultyKey == "max", "switching to a song with Max keeps Max");
            check(GameUi.PickChartPreservingDifficulty(diffGroup("neon-warmup"), diffOverMax).difficultyKey == "high", "Max falls back to High only on a song without Max");
            check(GameUi.PickChartPreservingDifficulty(diffGroup("neon-warmup"), diffOverLow).difficultyKey == "low", "switching songs keeps Low");
            check(GameUi.PickChartPreservingDifficulty(diffGroup("lumen-leap"), diffOverHigh).difficultyKey == "high", "switching songs keeps High");
            check(GameUi.PickChartPreservingDifficulty(diffGroup("overclock-nebula"), diffTestCharts.Find(c => c.id == "lumen-leap-off")).difficultyKey == "off", "switching songs keeps Off");
            check(!new SettingsData { controlMode = 0 }.MoveByMouse && !new SettingsData { controlMode = 0 }.SlashByKeyboard, "mode A: keyboard move + mouse slash");
            check(new SettingsData { controlMode = 1 }.MoveByMouse && new SettingsData { controlMode = 1 }.SlashByKeyboard, "mode B: mouse move + keyboard slash");
            check(!new SettingsData { controlMode = 2 }.MoveByMouse && new SettingsData { controlMode = 2 }.SlashByKeyboard, "mode C: keyboard move + keyboard slash");
            check(new SettingsData { controlMode = 3 }.MoveByMouse && !new SettingsData { controlMode = 3 }.SlashByKeyboard, "mode D: mouse move + mouse slash");
            check(new SettingsData { controlMode = 2 }.SlashBlueKey == "J" && new SettingsData { controlMode = 2 }.SlashRedKey == "L", "mode C defaults AD + J/L not Q/E");
            check(new SettingsData { controlMode = 1 }.SlashBlueKey == "Q" && new SettingsData { controlMode = 1 }.SlashRedKey == "E", "mode B defaults Q/E");

            // v5: scripted tutorial chart / caption timing
            var tc = BuildTutorialChart();
            check(tc.lengthBeats == 140f && tc.bpm == 128f && tc.audioName == "song_normal", "tutorial uses 140 beats of song_normal at 128 BPM");
            check(tc.notes.Length == 18 && tc.holds.Length == 3 && tc.pads.Length == 5, "tutorial chart 18 notes + 3 holds + 5 pads");
            check(tc.notes[0].beat == 69f, "no tutorial notes while the welcome / move / terrain / pad explanations play; blue practice starts at 69");
            var tcap = BuildTutorialCaptions();
            check(tcap.Length == 24 && tcap[0].from == 0f && tcap[tcap.Length - 1].to == 140f && tcap[tcap.Length - 1].step == "教程完成", "tutorial 24 timed captions cover beats 0..140");
            // v16: jump-pad airtime defaults and per-pad overrides
            var pc = new ChartData { jumpAirBeats = 2f, rowStepBeats = 0.5f };
            pc.EnsureDefaults();
            var pp = new PadData { beat = 10f, lane = 5 };
            pc.pads = new[] { pp };
            check(Mathf.Abs(pc.PadAirBeats(pp) - 2f) < 0.01f, "jump pad without override uses the chart default airtime");
            pp.airBeats = 3f;
            check(Mathf.Abs(pc.PadAirBeats(pp) - 3f) < 0.01f && pc.IsAirBeat(10.25f + 2.9f) && !pc.IsAirBeat(10.25f + 3.1f), "per-pad jump airtime 3 beats extends the airborne window");
            pp.airBeats = 0f;
            pc.jumpAirBeats = 4f;
            check(Mathf.Abs(pc.PadAirBeats(pp) - 4f) < 0.01f && pc.IsAirBeat(10.25f + 3.9f) && !pc.IsAirBeat(10.25f + 4.1f), "changed chart default applies to pads without an override");
            var padRouteChart = BuildTutorialChart();
            var p0 = padRouteChart.pads[0];
            p0.airBeats = 3f;
            var padRoute = RunnerGame.BuildAutoRoute(padRouteChart, 0f);
            bool padLandFound = false;
            for (int i = 0; i < padRoute.Count; i++)
                if (padRoute[i].kind == "land" && Mathf.Abs(padRoute[i].beat - (p0.beat + padRouteChart.rowStepBeats * 0.5f + 3f)) < 0.001f) padLandFound = true;
            check(padLandFound, "auto-route landing waypoint uses the per-pad airtime");
            // v9: autoplay route is pre-designed per chart and the validator must catch a void fall
            var routeCharts = SaveSystem.LoadAllCharts(true);
            int routeTotal = 0, routePass = 0;
            for (int ri = 0; ri < routeCharts.Count; ri++)
            {
                var rc = routeCharts[ri];
                if (rc == null) continue;
                // a freshly-created custom chart legitimately has zero notes (the author is still writing it);
                // it has no playable route to validate yet and must not fail the built-in route self-test
                if (((rc.notes != null ? rc.notes.Length : 0) + (rc.holds != null ? rc.holds.Length : 0)) == 0)
                {
                    Debug.Log("[LumenLeap] route selftest skip empty chart id=" + rc.id);
                    continue;
                }
                routeTotal++;
                string re;
                if (RunnerGame.RebuildAutoRoute(rc, out re)) routePass++;
                else Debug.Log("[LumenLeap] route selftest FAIL " + rc.id + " :: " + re);
            }
            check(routeTotal >= 11 && routePass == routeTotal, "all built-in / custom charts have a valid pre-designed autoplay route");
            var brokenChart = SaveSystem.GetChart("neon-warmup").Clone();
            brokenChart.rows[10].mask = 0;
            string brokenErr;
            check(!RunnerGame.RebuildAutoRoute(brokenChart, out brokenErr) && !string.IsNullOrEmpty(brokenErr), "autoplay route validator detects a void-tile fall");
            var autoRecordProbe = new ResultData { chart = SaveSystem.GetChart("neon-warmup"), score = 1000000, accuracy = 1f, totalNotes = 96, derivedRank = 0, finished = true, fullCombo = true, isAutoplay = true };
            check(!SaveSystem.RecordBest(autoRecordProbe), "autoplay score is never written to best records");

            // v38: replacing a decoded file clip must swap the cache slot and release the previous clip.
            string cacheKey = "__selftest_file_clip__";
            var clipA = AudioClip.Create("selftest_clip_a", 128, 1, 44100, false);
            var clipB = AudioClip.Create("selftest_clip_b", 256, 1, 44100, false);
            Audio.CacheFileClip(cacheKey, clipA);
            check(ReferenceEquals(Audio.Clip(cacheKey), clipA), "file clip is published under its final key");
            Audio.CacheFileClip(cacheKey, clipB);
            check(ReferenceEquals(Audio.Clip(cacheKey), clipB), "replacing a file clip invalidates the previous cache entry");
            Audio.ForgetClip(cacheKey);
            check(!Audio.HasClip(cacheKey), "forgetting a file clip removes its cache entry");

            string atomRoot = Path.Combine(Path.GetTempPath(), "lumenleap-selftest-" + Guid.NewGuid().ToString("N"));
            bool atomOk = false;
            try
            {
                Directory.CreateDirectory(atomRoot);
                string atomTarget = Path.Combine(atomRoot, "target.json");
                string atomTemp = Path.Combine(atomRoot, "target.json.tmp");
                File.WriteAllText(atomTarget, "old");
                File.WriteAllText(atomTemp, "new");
                SaveSystem.ReplaceFileAtomically(atomTemp, atomTarget);
                atomOk = File.ReadAllText(atomTarget) == "new" && !File.Exists(atomTemp);
            }
            finally { try { if (Directory.Exists(atomRoot)) Directory.Delete(atomRoot, true); } catch { } }
            check(atomOk, "atomic file replacement commits complete new data and consumes the temp file");

            var tempoProbe = new ChartData { bpm = 120f, sourceBpm = 120f, lengthBeats = 16f, rowStepBeats = 0.5f };
            tempoProbe.bpmChanges = new[] { new BpmChangeData { beat = 4f, bpm = 60f }, new BpmChangeData { beat = 8f, bpm = 180f } };
            tempoProbe.EnsureDefaults();
            check(Mathf.Abs(tempoProbe.SecondsAtBeat(4f) - 2f) < 0.001f && Mathf.Abs(tempoProbe.TempoAtBeat(4f) - 60f) < 0.001f,
                "segmented BPM: first tempo segment starts exactly on its change beat");
            check(Mathf.Abs(tempoProbe.SecondsAtBeat(8f) - 6f) < 0.001f && Mathf.Abs(tempoProbe.SecondsAtBeat(16f) - (6f + 8f * 60f / 180f)) < 0.001f,
                "segmented BPM: later segments accumulate their own seconds-per-beat");
            check(Mathf.Abs(tempoProbe.BeatAtSeconds(tempoProbe.SecondsAtBeat(11.25f)) - 11.25f) < 0.001f,
                "segmented BPM: beat/seconds inverse mapping round-trips across changes");
            check(Mathf.Abs(new ChartData { bpm = 120f, lengthBeats = 8f }.PreviewDurationSec - 4f) < 0.001f,
                "constant-BPM preview duration remains compatible");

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

        /// <summary>--tutorialshots=&lt;dir&gt;: internal QA capture of the scripted tutorial (autoplay, no desktop input).</summary>
        private IEnumerator TutorialShotsRoutine()
        {
            yield return new WaitForSecondsRealtime(2.2f);
            if (State != AppState.Menu) yield break;
            OpenTutorial();
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Capture("tutorial_00_modepicker");
            StartTutorialPractice(2);     // mode C: keyboard move + keyboard slash (J/L)
            float[] beats = { 2f, 6f, 12f, 18f, 23f, 28f, 34f, 37f, 43f, 48f, 60f, 65f, 72f, 78f, 85f, 93f, 100f, 106f, 112f, 117f, 124f, 130f, 137f };
            int k = 0;
            foreach (float target in beats)
            {
                float waited = 0f;
                while (Runner != null && State == AppState.Playing && !Runner.IsFinished && Runner.Beat < target && waited < 90f)
                {
                    waited += 0.04f;
                    yield return new WaitForSecondsRealtime(0.04f);
                }
                if (State != AppState.Playing || Runner == null) break;
                yield return Capture("tutorial_" + (++k).ToString("00") + "_b" + Mathf.RoundToInt(target));
            }
            float endWait = 0f;
            while (State == AppState.Playing && endWait < 110f) { endWait += 0.25f; yield return new WaitForSecondsRealtime(0.25f); }
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Capture("tutorial_99_result");
            Debug.Log("[LumenLeap] tutorial auto shots complete state=" + State + " k=" + k);
            yield return new WaitForSecondsRealtime(0.8f);
            Application.Quit();
        }

        /// <summary>--v8shots=&lt;dir&gt;: internal QA for keeping the chosen difficulty while switching songs (no desktop input).</summary>
        private IEnumerator V8ShotsRoutine()
        {
            yield return new WaitForSecondsRealtime(2.0f);
            if (State != AppState.Menu) yield break;
            OpenSongSelect();
            yield return new WaitForSecondsRealtime(0.5f);
            SelectChart(SaveSystem.GetChart("overclock-nebula"));
            yield return new WaitForSecondsRealtime(0.75f);
            yield return Capture("v8_01_oc_max");
            Debug.Log("[LumenLeap] v8check start max -> " + SelectedChart.id + " / " + SelectedChart.difficultyKey);
            Ui.ScrollSongList(-70f);                        // wheel up: overclock -> lumen (lumen HAS Max)
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Capture("v8_02_lumen_keeps_max");
            Debug.Log("[LumenLeap] v8check max -> lumen => " + SelectedChart.id + " / " + SelectedChart.difficultyKey);
            Ui.ScrollSongList(-70f);                        // wheel up: lumen -> neon (neon has NO Max)
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Capture("v8_03_neon_max_falls_to_high");
            Debug.Log("[LumenLeap] v8check max -> neon(no max) => " + SelectedChart.id + " / " + SelectedChart.difficultyKey);
            Ui.ScrollSongList(70f);                         // wheel down: neon -> lumen; now High stays High
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Capture("v8_04_lumen_high_stays");
            Debug.Log("[LumenLeap] v8check high -> lumen => " + SelectedChart.id + " / " + SelectedChart.difficultyKey);
            SelectChart(SaveSystem.GetChart("overclock-nebula-low"));
            yield return new WaitForSecondsRealtime(0.5f);
            Ui.ScrollSongList(-70f);                        // low -> lumen Low
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Capture("v8_05_lumen_keeps_low");
            Debug.Log("[LumenLeap] v8check low -> lumen => " + SelectedChart.id + " / " + SelectedChart.difficultyKey);
            SelectChart(SaveSystem.GetChart("lumen-leap-off"));
            yield return new WaitForSecondsRealtime(0.6f);
            var row0 = GameObject.Find("SongRow_0");        // clicking a neighbouring card = same path as real click
            if (row0 != null)
            {
                var b0 = row0.GetComponent<UnityEngine.UI.Button>();
                if (b0 != null) b0.onClick.Invoke();
            }
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Capture("v8_06_click_neighbor_keeps_off");
            Debug.Log("[LumenLeap] v8check off + click neighbor => " + SelectedChart.id + " / " + SelectedChart.difficultyKey);
            yield return new WaitForSecondsRealtime(0.4f);
            Debug.Log("[LumenLeap] v8 difficulty auto shots complete");
            Application.Quit();
        }

        /// <summary>--v7shots=&lt;dir&gt;: internal QA for the carousel song-select + 3s loading transition (no desktop input).</summary>
        private IEnumerator V7ShotsRoutine()
        {
            yield return new WaitForSecondsRealtime(2.2f);
            if (State != AppState.Menu) yield break;
            OpenSongSelect();
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Capture("v7_01_songselect_current_center");
            Ui.SelectSongAtEdge(true);
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Capture("v7_02_songselect_top_center");
            Ui.ScrollSongList(70f);              // same path as wheel down: next song
            yield return new WaitForSecondsRealtime(0.10f);
            yield return Capture("v7_03_slide_mid");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Capture("v7_04_next_center");
            Ui.ScrollSongList(-70f);             // wheel up: previous song
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Capture("v7_05_back_center");
            Ui.SelectSongAtEdge(false);
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Capture("v7_06_bottom_center");
            Ui.SelectSongAtEdge(true);
            yield return new WaitForSecondsRealtime(0.9f);
            PlaySelected();                      // shows loading, then StartGame after 3s
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Capture("v7_07_loading_025");
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Capture("v7_08_loading_115");
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Capture("v7_09_loading_235");
            float w = 0f;
            while (State == AppState.Loading && w < 5f) { w += 0.05f; yield return new WaitForSecondsRealtime(0.05f); }
            yield return new WaitForSecondsRealtime(0.45f);
            yield return Capture("v7_10_after_loading");
            yield return new WaitForSecondsRealtime(4.2f);
            yield return Capture("v7_11_gameplay");
            Debug.Log("[LumenLeap] v7 auto shots complete state=" + State);
            yield return new WaitForSecondsRealtime(0.6f);
            Application.Quit();
        }

        /// <summary>--packagetest=&lt;dir&gt;: round-trip a .llchart with real WAV+PNG bytes (custom) and a built-in-resource chart.</summary>
        private IEnumerator PackageTestRoutine()
        {
            yield return new WaitForSecondsRealtime(1.2f);
            string dir = _devPackageTestDir;
            string wav = Path.Combine(dir, "qa_song.wav");
            string png = Path.Combine(dir, "qa_cover.png");
            string tag = DateTime.Now.ToString("HHmmss");
            Debug.Log("[LumenLeap] packageTest inputs wav=" + File.Exists(wav) + " png=" + File.Exists(png) + " assetsDir=" + SaveSystem.CustomAssetsDir);
            if (!File.Exists(wav) || !File.Exists(png)) { Application.Quit(); yield break; }
            string audioCopy = Path.Combine(SaveSystem.CustomAssetsDir, "qa_pkg_" + tag + "_song.wav");
            string coverCopy = Path.Combine(SaveSystem.CustomAssetsDir, "qa_pkg_" + tag + "_cover.png");
            try { File.Copy(wav, audioCopy, true); File.Copy(png, coverCopy, true); } catch (Exception e) { Debug.Log("[LumenLeap] packageTest copy error " + e); Application.Quit(); yield break; }
            var baseChart = SaveSystem.GetChart("lumen-leap-high") ?? SaveSystem.LoadAllCharts(true)[0];
            ChartData src = baseChart.Clone();
            src.id = "qa-package-src-" + tag; src.songId = src.id; src.title = "QA 谱面包往返"; src.artist = "QA"; src.difficulty = "QA测试"; src.songOrder = 9999;
            src.audioName = audioCopy; src.sourceBpm = src.bpm; src.jacket = coverCopy;
            float qaSlowBpm = Mathf.Max(40f, src.bpm * 0.75f);
            src.bpmChanges = new[] { new BpmChangeData { beat = 4f, bpm = qaSlowBpm }, new BpmChangeData { beat = 8f, bpm = src.bpm } };
            src.tileColors = new[] { new TileColorEntry { row = 18, lane = 5, colorHex = "#FF0000" } };
            string pkg = Path.Combine(dir, "qa_roundtrip.llchart");
            string em; bool eOk = ChartPackage.Export(src, pkg, out em);
            Debug.Log("[LumenLeap] packageTest export ok=" + eOk + " msg=" + em + " bytes=" + (eOk && File.Exists(pkg) ? new FileInfo(pkg).Length : 0));
            var countBefore = SaveSystem.LoadAllCharts(true).Count;
            ChartData imp; string im; bool iOk = ChartPackage.Import(pkg, out imp, out im);
            Debug.Log("[LumenLeap] packageTest import ok=" + iOk + " msg=" + im);
            if (iOk && imp != null)
            {
                bool info = imp.title == src.title && imp.artist == src.artist && imp.difficulty == src.difficulty &&
                            imp.notes.Length == src.notes.Length && imp.pads.Length == src.pads.Length && imp.holds.Length == src.holds.Length &&
                            imp.bpmChanges != null && imp.bpmChanges.Length == 2 && Mathf.Abs(imp.bpmChanges[0].bpm - qaSlowBpm) < 0.001f &&
                            imp.tileColors != null && imp.tileColors.Length == 1 && imp.tileColors[0].colorHex == "#FF0000" &&
                            Mathf.Abs(imp.bpm - src.bpm) < 0.001f && imp.leftExtra == src.leftExtra && imp.rightExtra == src.rightExtra;
                bool sameAudio = imp.audioName != audioCopy && File.Exists(imp.audioName) && new FileInfo(imp.audioName).Length == new FileInfo(audioCopy).Length;
                bool sameCover = imp.jacket != coverCopy && File.Exists(imp.jacket) && new FileInfo(imp.jacket).Length == new FileInfo(coverCopy).Length;
                AudioClip clip = null; string aerr = null;
                yield return Audio.LoadAudioFileRoutine(imp.audioName, (c, e) => { clip = c; aerr = e; });
                var countAfter = SaveSystem.LoadAllCharts(true).Count;
                Debug.Log("[LumenLeap] packageTest verify info=" + info + " audioRebased=" + sameAudio + " coverRebased=" + sameCover +
                          " audioDecoded=" + (clip != null) + " clipLength=" + (clip != null ? clip.length.ToString("0.00") : "0") +
                          " audioErr=" + aerr + " newId=" + imp.id + " standaloneSongId=" + (imp.songId == imp.id) +
                          " chartCount=" + countBefore + "->" + countAfter + " autoRoute=" + imp.autoRouteValid);
                Audio.ForgetClip(imp.audioName);
                try { if (File.Exists(imp.filePath)) File.Delete(imp.filePath); } catch { }
                try { if (File.Exists(imp.audioName)) File.Delete(imp.audioName); } catch { }
                try { if (File.Exists(imp.jacket)) File.Delete(imp.jacket); } catch { }
            }
            try { File.Delete(audioCopy); File.Delete(coverCopy); } catch { }
            SaveSystem.InvalidateChartCache();

            // built-in references should stay built-in names (nothing absolute to break on another PC)
            ChartData bi = SaveSystem.GetChart("lumen-leap-off").Clone();
            bi.id = "qa-package-builtin-" + tag; bi.songId = bi.id; bi.songOrder = 9999;
            string biAudio = bi.audioName, biCover = bi.jacket;
            string pkg2 = Path.Combine(dir, "qa_builtin.llchart");
            string em2; bool eb = ChartPackage.Export(bi, pkg2, out em2);
            ChartData imp2; string im2; bool ib = ChartPackage.Import(pkg2, out imp2, out im2);
            Debug.Log("[LumenLeap] packageTest builtin export=" + eb + " import=" + ib + " audioRef=" + (imp2 != null ? imp2.audioName : "") +
                      " jacketRef=" + (imp2 != null ? imp2.jacket : "") + " expectedAudio=" + biAudio + " expectedJacket=" + biCover +
                      " same=" + (imp2 != null && imp2.audioName == biAudio && imp2.jacket == biCover) + " msg=" + em2 + "/" + im2);
            if (imp2 != null) { try { if (File.Exists(imp2.filePath)) File.Delete(imp2.filePath); } catch { } }
            SaveSystem.InvalidateChartCache();

            // Hardened import: reject invalid BPM and archives with excessive entry counts.
            ChartData bad = src.Clone();
            bad.id = "qa-package-bad-" + tag; bad.songId = bad.id; bad.bpm = 10f; bad.sourceBpm = 10f;
            string badPkg = Path.Combine(dir, "qa_invalid_bpm.llchart");
            bool badExported = ChartPackage.Export(bad, badPkg, out em2);
            ChartData badImp; string badMsg;
            bool badAccepted = ChartPackage.Import(badPkg, out badImp, out badMsg);
            string manyPkg = Path.Combine(dir, "qa_too_many_entries.llchart");
            try
            {
                using (var fs2 = new FileStream(manyPkg, FileMode.Create, FileAccess.Write))
                using (var z2 = new ZipArchive(fs2, ZipArchiveMode.Create))
                    for (int i = 0; i < 33; i++) z2.CreateEntry("junk" + i);
            }
            catch { }
            ChartData manyImp; string manyMsg;
            bool manyAccepted = ChartPackage.Import(manyPkg, out manyImp, out manyMsg);
            Debug.Log("[LumenLeap] packageTest guards badBpmExported=" + badExported + " badBpmAccepted=" + badAccepted +
                      " manyEntriesAccepted=" + manyAccepted + " badMsg=" + badMsg + " manyMsg=" + manyMsg);
            if (badImp != null) { try { if (File.Exists(badImp.filePath)) File.Delete(badImp.filePath); } catch { } }
            Debug.Log("[LumenLeap] packageTest complete");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        private static bool DevClickButton(string name)
        {
            var go = GameObject.Find(name);
            if (go == null) return false;
            var b = go.GetComponent<UnityEngine.UI.Button>();
            if (b == null) return false;
            b.onClick.Invoke();
            return true;
        }

        private static bool DevSetInput(string name, string value)
        {
            var go = GameObject.Find(name);
            if (go == null) return false;
            var f = go.GetComponent<UnityEngine.UI.InputField>();
            if (f == null) return false;
            f.text = value;
            f.onEndEdit.Invoke(value);
            return true;
        }

        /// <summary>--v37qa=&lt;dir&gt;: verify a real autoplay HOLD keeps emitting shatter shards (and capture the 3D sword).</summary>
        private IEnumerator V37QARoutine()
        {
            Directory.CreateDirectory(_devV37QADir);
            _devShotsDir = _devV37QADir;
            yield return new WaitForSecondsRealtime(1.8f);
            if (State != AppState.Menu) yield break;
            StartGame(SaveSystem.GetChart("lumen-leap-low").Clone(), true, 0f, true);
            float waited = 0f;
            while (Runner != null && !Runner.DevV37Holding && waited < 3f) { waited += Time.unscaledDeltaTime; yield return null; }
            Debug.Log("[LumenLeap] v37 holdStart waited=" + waited.ToString("0.000") + " " + (Runner != null ? Runner.DevV37HoldProbe() : "no-runner"));
            yield return Capture("v37_hold_01_start");
            for (int i = 0; i < 7; i++)
            {
                yield return new WaitForSecondsRealtime(0.11f);
                Debug.Log("[LumenLeap] v37 holdTick " + i + " " + (Runner != null ? Runner.DevV37HoldProbe() : "no-runner"));
                if (i == 1 || i == 3 || i == 5) yield return Capture("v37_hold_0" + (i + 2) + "_particles");
            }
            float total = 0f;
            while (Runner != null && Runner.DevV37Holding && total < 2f) { total += Time.unscaledDeltaTime; yield return null; }
            Debug.Log("[LumenLeap] v37 holdDone total=" + total.ToString("0.000") + " " + (Runner != null ? Runner.DevV37HoldProbe() : "no-runner"));
            Debug.Log("[LumenLeap] v37qa complete state=" + State + " runner=" + (Runner != null) + " avatar=" + (Runner != null ? Runner.DevV36AvatarProbe() : "no-runner"));
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        /// <summary>--winterqa=&lt;dir&gt;: equip whale_winter, capture the skin picker/gameplay/winter weapons and slash VFX, then restore skin.</summary>
        private IEnumerator WinterQARoutine()
        {
            Directory.CreateDirectory(_devWinterQADir);
            _devShotsDir = _devWinterQADir;
            yield return new WaitForSecondsRealtime(1.8f);
            if (State != AppState.Menu) yield break;
            string oldSkin = SkinId;
            EquipSkin("whale_default");
            yield return new WaitForSecondsRealtime(0.35f);
            Debug.Log("[LumenLeap] v50 menuDefault " + (_stage != null ? _stage.DevV50ShowcaseProbe() : "no-stage") + " tag=" + Ui.DevV50HeroTag());
            yield return Capture("v50_01_menu_default");
            OpenSkinPicker();
            yield return new WaitForSecondsRealtime(0.35f);
            Debug.Log("[LumenLeap] v48 skinPickerStart " + Ui.DevV48SkinProbe());
            var winterCard = GameObject.Find("SkinCard1");
            if (winterCard != null) winterCard.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v48 skinPickerClickedWinter " + Ui.DevV48SkinProbe());
            Debug.Log("[LumenLeap] v50 menuAfterClickedWinter " + (_stage != null ? _stage.DevV50ShowcaseProbe() : "no-stage") + " tag=" + Ui.DevV50HeroTag());
            var defaultCard = GameObject.Find("SkinCard0");
            if (defaultCard != null) defaultCard.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v48 skinPickerClickedDefault " + Ui.DevV48SkinProbe());
            Debug.Log("[LumenLeap] v50 menuAfterClickedDefault " + (_stage != null ? _stage.DevV50ShowcaseProbe() : "no-stage") + " tag=" + Ui.DevV50HeroTag());
            winterCard = GameObject.Find("SkinCard1");
            if (winterCard != null) winterCard.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v48 skinPicker " + Ui.DevV48SkinProbe());
            yield return Capture("winter_01_skin_picker");
            CloseOverlay();
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[LumenLeap] v50 menuWinter " + (_stage != null ? _stage.DevV50ShowcaseProbe() : "no-stage") + " tag=" + Ui.DevV50HeroTag());
            yield return Capture("v50_02_menu_winter");
            var chart = SaveSystem.GetChart("lumen-leap-low").Clone();
            StartGame(chart, true, 0f, true);
            float waited = 0f;
            while ((Runner == null || Runner.DevV36AvatarProbe().IndexOf("modelReady=True", StringComparison.Ordinal) < 0) && waited < 10f)
            { waited += Time.unscaledDeltaTime; yield return null; }
            yield return new WaitForSecondsRealtime(0.35f);
            Debug.Log("[LumenLeap] v48 winterReady waited=" + waited.ToString("0.00") + " " + (Runner != null ? Runner.DevV48WinterProbe() : "no-runner")); Debug.Log("[LumenLeap] v48 bounds " + (Runner != null ? Runner.DevV48WinterBounds() : "no-runner"));
            yield return Capture("winter_02_gameplay_run");
            Runner.DevTriggerSlash(0);
            yield return new WaitForSecondsRealtime(0.05f);
            Debug.Log("[LumenLeap] v48 slashL1 " + Runner.DevV48WinterProbe());
            yield return Capture("winter_03_slash_blue_a");
            yield return new WaitForSecondsRealtime(0.055f);
            Debug.Log("[LumenLeap] v48 slashL2 " + Runner.DevV48WinterProbe());
            yield return Capture("winter_04_slash_blue_b");
            yield return new WaitForSecondsRealtime(0.06f);
            Debug.Log("[LumenLeap] v48 slashL3 " + Runner.DevV48WinterProbe());
            yield return Capture("winter_05_slash_blue_c");
            yield return new WaitForSecondsRealtime(0.35f);
            Runner.DevTriggerSlash(1);
            yield return new WaitForSecondsRealtime(0.065f);
            Debug.Log("[LumenLeap] v48 slashR1 " + Runner.DevV48WinterProbe());
            yield return Capture("winter_06_slash_red_a");
            yield return new WaitForSecondsRealtime(0.06f);
            Debug.Log("[LumenLeap] v48 slashR2 " + Runner.DevV48WinterProbe());
            yield return Capture("winter_07_slash_red_b");
            EquipSkin(oldSkin);
            Debug.Log("[LumenLeap] winterqa complete skinRestored=" + oldSkin);
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        /// <summary>--v46qa=&lt;dir&gt;: exercise the edit-current/create-new-difficulty chooser and a real new difficulty roundtrip, then clean up its QA file.</summary>
        private IEnumerator V46QARoutine()
        {
            Directory.CreateDirectory(_devV46QADir);
            _devShotsDir = _devV46QADir;
            yield return new WaitForSecondsRealtime(1.5f);
            if (State != AppState.Menu) yield break;
            var original = SelectedChart;
            string originalId = SaveSystem.SelectedChartId;
            var src = SaveSystem.GetChart("lumen-leap-high");
            SelectedChart = src; State = AppState.SongSelect;
            Ui.ShowSongSelect(SaveSystem.LoadAllCharts(true), src);
            yield return new WaitForSecondsRealtime(0.6f);
            int beforeCount = SaveSystem.LoadAllCharts().Count;
            DevClickButton("EditSelected");
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[LumenLeap] v46 prompt open=" + Ui.IsEditChartPromptOpen + " state=" + State + " editor=" + (_editor != null) + " " + Ui.DevV46PromptProbe());
            yield return Capture("v46_01_edit_choice_prompt");

            DevClickButton("CreateNewDifficultyButton");
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[LumenLeap] v46 form " + Ui.DevV46PromptProbe());
            yield return Capture("v46_02_create_new_difficulty_form");
            var nf = GameObject.Find("NewDifficultyName"); var vf = GameObject.Find("NewDifficultyValue");
            var nameField = nf != null ? nf.GetComponent<UnityEngine.UI.InputField>() : null;
            var valueField = vf != null ? vf.GetComponent<UnityEngine.UI.InputField>() : null;
            if (nameField != null) nameField.text = "High";
            if (valueField != null) valueField.text = "8.8";
            yield return null;
            DevClickButton("ConfirmNewDifficultyButton");
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[LumenLeap] v46 duplicateRejected " + Ui.DevV46PromptProbe() + " state=" + State + " editor=" + (_editor != null) + " count=" + SaveSystem.LoadAllCharts().Count);
            yield return Capture("v46_03_duplicate_name_rejected");

            nf = GameObject.Find("NewDifficultyName"); vf = GameObject.Find("NewDifficultyValue");
            nameField = nf != null ? nf.GetComponent<UnityEngine.UI.InputField>() : null;
            valueField = vf != null ? vf.GetComponent<UnityEngine.UI.InputField>() : null;
            string uniqueName = "QA 新难度 " + DateTime.Now.ToString("HHmmss");
            if (nameField != null) nameField.text = uniqueName;
            if (valueField != null) valueField.text = "9.8";
            yield return null;
            DevClickButton("ConfirmNewDifficultyButton");
            yield return new WaitForSecondsRealtime(0.8f);
            string newId = SelectedChart != null ? SelectedChart.id : "none";
            string newPath = SelectedChart != null ? SelectedChart.filePath : "";
            int afterCount = SaveSystem.LoadAllCharts(true).Count;
            ChartData blankPersisted = null;
            var afterCharts = SaveSystem.LoadAllCharts();
            for (int i = 0; i < afterCharts.Count; i++) if (afterCharts[i] != null && afterCharts[i].id == newId) { blankPersisted = afterCharts[i]; break; }
            int blankNonFullRows = 0;
            if (blankPersisted != null && blankPersisted.rows != null)
            {
                int blankActive = blankPersisted.ActiveMask();
                for (int i = 0; i < blankPersisted.rows.Length; i++) if (blankPersisted.rows[i] == null || blankPersisted.rows[i].mask != blankActive || blankPersisted.rows[i].fx != blankPersisted.DefaultFx()) blankNonFullRows++;
            }
            int blankFullRows = blankPersisted != null && blankPersisted.rows != null ? blankPersisted.rows.Length - blankNonFullRows : 0;
            bool blankAllEmpty = blankPersisted != null && blankPersisted.notes.Length == 0 && blankPersisted.holds.Length == 0 &&
                                 blankPersisted.yellowNotes.Length == 0 && blankPersisted.pads.Length == 0 && blankPersisted.slides.Length == 0 &&
                                 blankPersisted.tileEffects.Length == 0 && blankPersisted.tileColors.Length == 0 && blankPersisted.stageEvents.Length == 0;
            bool blankSongKept = blankPersisted != null && blankPersisted.title == src.title && blankPersisted.audioName == src.audioName &&
                                 Mathf.Abs(blankPersisted.bpm - src.bpm) < 0.001f && Mathf.Abs(blankPersisted.lengthBeats - src.lengthBeats) < 0.001f &&
                                 blankPersisted.jacket == src.jacket && blankPersisted.LaneCount == src.LaneCount;
            Debug.Log("[LumenLeap] v46 created state=" + State + " editor=" + (_editor != null) + " fromSelect=" + EditorOpenedFromSongSelect +
                      " id=" + newId + " name=" + (SelectedChart != null ? SelectedChart.difficulty : "?") +
                      " key=" + (SelectedChart != null ? SelectedChart.difficultyKey : "?") + " value=" + (SelectedChart != null ? SelectedChart.difficultyValue.ToString("0.0") : "?") +
                      " count=" + beforeCount + "->" + afterCount + " file=" + newPath + " fileExists=" + (!string.IsNullOrEmpty(newPath) && File.Exists(newPath)));
            Debug.Log("[LumenLeap] v68 blankDifficultyCheck allEmpty=" + blankAllEmpty + " songKept=" + blankSongKept +
                      " notes=" + (blankPersisted != null ? blankPersisted.notes.Length : -1) +
                      " holds=" + (blankPersisted != null ? blankPersisted.holds.Length : -1) +
                      " yellow=" + (blankPersisted != null ? blankPersisted.yellowNotes.Length : -1) +
                      " pads=" + (blankPersisted != null ? blankPersisted.pads.Length : -1) +
                      " slides=" + (blankPersisted != null ? blankPersisted.slides.Length : -1) +
                      " tileEffects=" + (blankPersisted != null ? blankPersisted.tileEffects.Length : -1) +
                      " tileColors=" + (blankPersisted != null ? blankPersisted.tileColors.Length : -1) +
                      " stageEvents=" + (blankPersisted != null ? blankPersisted.stageEvents.Length : -1) +
                      " fullRows=" + blankFullRows + "/" + (blankPersisted != null && blankPersisted.rows != null ? blankPersisted.rows.Length : -1) +
                      " nonFullRows=" + blankNonFullRows + " bpm=" + (blankPersisted != null ? blankPersisted.bpm.ToString("0.###") : "?") +
                      " length=" + (blankPersisted != null ? blankPersisted.lengthBeats.ToString("0.###") : "?") +
                      " lanes=" + (blankPersisted != null ? blankPersisted.LaneCount : -1) + " audio=" + (blankPersisted != null ? blankPersisted.audioName : "?") +
                      " bpmChanges=" + (blankPersisted != null ? blankPersisted.bpmChanges.Length : -1));
            yield return Capture("v46_04_editor_created_difficulty");
            var again = SaveSystem.LoadAllCharts(true);
            ChartData origAfter = null; for (int i = 0; i < again.Count; i++) if (again[i] != null && again[i].id == src.id) origAfter = again[i];
            Debug.Log("[LumenLeap] v46 sourceUntouched id=" + src.id + " difficulty=" + (origAfter != null ? origAfter.difficulty : "MISSING") +
                      " value=" + (origAfter != null ? origAfter.difficultyValue.ToString("0.0") : "?") +
                      " notes=" + (origAfter != null ? origAfter.notes.Length.ToString() : "?") + " pads=" + (origAfter != null ? origAfter.pads.Length.ToString() : "?") +
                      " holds=" + (origAfter != null ? origAfter.holds.Length.ToString() : "?"));
            DevClickButton("BackButton");
            yield return new WaitForSecondsRealtime(0.8f);
            Debug.Log("[LumenLeap] v46 afterBack state=" + State + " selected=" + (SelectedChart != null ? SelectedChart.id : "none") + " sameNew=" + ((SelectedChart != null ? SelectedChart.id : "") == newId));
            yield return Capture("v46_05_songselect_new_difficulty");

            bool cleaned = false;
            try
            {
                if (!string.IsNullOrEmpty(newPath) && File.Exists(newPath) && newPath.IndexOf(newId, StringComparison.OrdinalIgnoreCase) >= 0)
                { File.Delete(newPath); cleaned = true; }
            }
            catch { }
            SaveSystem.LoadAllCharts(true);
            SaveSystem.SelectedChartId = originalId;
            if (original != null) SelectedChart = SaveSystem.GetChart(originalId);
            Debug.Log("[LumenLeap] v46qa complete cleaned=" + cleaned + " finalCount=" + SaveSystem.LoadAllCharts(true).Count);
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        /// <summary>--v43qa=&lt;dir&gt;: capture the four built-in difficulty frame colours and log their RGB values.</summary>
        private IEnumerator V43QARoutine()
        {
            Directory.CreateDirectory(_devV43QADir);
            _devShotsDir = _devV43QADir;
            yield return new WaitForSecondsRealtime(1.4f);
            if (State != AppState.Menu) yield break;
            var charts = SaveSystem.LoadAllCharts();
            var original = SelectedChart;
            string[] ids = { "lumen-leap-off", "neon-warmup-low", "overclock-nebula-high", "lumen-leap" };
            string[] tags = { "off_steel", "low_green", "high_pink", "max_amber" };
            for (int i = 0; i < ids.Length; i++)
            {
                ChartData c = charts.Find(x => x != null && x.id == ids[i]);
                if (c == null) c = SaveSystem.GetChart(ids[i]);
                if (c == null) continue;
                SelectedChart = c;
                State = AppState.SongSelect;
                Ui.ShowSongSelect(charts, c);
                yield return new WaitForSecondsRealtime(0.8f);
                Color dc = GameUi.DifficultyColor(c);
                Debug.Log("[LumenLeap] v43 diffColor id=" + c.id + " difficulty=" + c.difficulty + " key=" + c.difficultyKey +
                          " rgb=" + dc.r.ToString("0.000") + "," + dc.g.ToString("0.000") + "," + dc.b.ToString("0.000"));
                yield return Capture("v43_songselect_" + (i + 1) + "_" + tags[i]);
                if (i == 2)
                {
                    Ui.DevV44SortMenu(true);
                    yield return new WaitForSecondsRealtime(0.25f);
                    yield return Capture("v44_sort_menu_open");
                    Ui.DevV44SortMenu(false);
                    Ui.DevV44PickSort(2);
                    yield return new WaitForSecondsRealtime(0.4f);
                    Debug.Log("[LumenLeap] v44 sortTitle " + Ui.DevV44SortProbe());
                    yield return Capture("v44_sort_by_title");
                    Ui.DevV44ToggleSortDir();
                    yield return new WaitForSecondsRealtime(0.4f);
                    Debug.Log("[LumenLeap] v44 sortTitleDesc " + Ui.DevV44SortProbe());
                    yield return Capture("v44_sort_by_title_desc");
                    Ui.DevV44PickSort(0);
                    yield return new WaitForSecondsRealtime(0.4f);
                }
            }
            if (original != null)
            {
                SelectedChart = original;
                State = AppState.SongSelect;
                Ui.ShowSongSelect(charts, original);
            }
            Debug.Log("[LumenLeap] v43qa complete");
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        /// <summary>--v40qa=&lt;dir&gt;: exercise selection transforms, snap modes, events, validator, waveform and batch tile FX.</summary>
        private IEnumerator V40QARoutine()
        {
            Directory.CreateDirectory(_devV40QADir);
            _devShotsDir = _devV40QADir;
            yield return new WaitForSecondsRealtime(1.5f);
            if (State != AppState.Menu) yield break;
            var ch = SaveSystem.GetChart("lumen-leap-low").Clone();
            EnterEditor(ch);
            yield return new WaitForSecondsRealtime(0.5f);
            _editor.DevV34Mode(false);
            _editor.DevV34SelectTool(0);
            _editor.DevV34NoteDiv(16);
            yield return null;
            _editor.DevV40SnapMode(0); float g = _editor.DevV40SnapBeat(17, 5, 0.37f);
            _editor.DevV40SnapMode(1); float pv = _editor.DevV40SnapBeat(17, 5, 0.37f);
            _editor.DevV40SnapMode(2); float fr = _editor.DevV40SnapBeat(17, 5, 0.37f);
            _editor.DevV40SnapMode(0);
            Debug.Log("[LumenLeap] v40 snap grid=" + g.ToString("0.0000") + " prev=" + pv.ToString("0.0000") + " free=" + fr.ToString("0.0000"));
            _editor.DevV40OpenAdv(true);
            yield return new WaitForSecondsRealtime(0.6f);
            Debug.Log("[LumenLeap] v40 wave " + _editor.DevV40WaveProbe());
            yield return Capture("v40_advanced_panel");
            _editor.DevV40Validate();
            yield return null;
            var bad = SaveSystem.GetChart("lumen-leap-low").Clone();
            var badNotes = new List<NoteData>(bad.notes);
            badNotes.Add(new NoteData { beat = 8f, lane = 5, color = 0, height = 1.32f });
            badNotes.Add(new NoteData { beat = bad.lengthBeats + 4f, lane = 5, color = 0, height = 1.32f });
            bad.notes = badNotes.ToArray();
            bad.holds[0].lane = 0; // no tile on lane 0 in this chart: forced HOLD-through-void
            var badChords = new List<NoteData>(bad.notes);
            for (int bi = 0; bi < 5; bi++) { badChords.Add(new NoteData { beat = 30f + bi * 0.25f, lane = 5, color = 0, height = 1.32f }); badChords.Add(new NoteData { beat = 30f + bi * 0.25f, lane = 5, color = 1, height = 1.32f }); }
            bad.notes = badChords.ToArray();
            int bve, bvw; string badReport = ChartValidator.Run(bad, out bve, out bvw);
            Debug.Log("[LumenLeap] v40 validatorBad errors=" + bve + " warnings=" + bvw + " report=" + badReport.Replace("\n", " | "));
            bool s1 = _editor.DevDragSelectForQA(16, 4, 20, 6);
            Debug.Log("[LumenLeap] v40 sel copy=" + s1 + " " + _editor.DevV40Probe());
            _editor.DevV40Copy();
            _editor.DevV40Paste(40f);
            Debug.Log("[LumenLeap] v40 paste " + _editor.DevV40Probe());
            _editor.DevV40Mirror();
            Debug.Log("[LumenLeap] v40 mirror " + _editor.DevV40Probe());
            bool s2 = _editor.DevDragSelectForQA(16, 4, 20, 6);
            Debug.Log("[LumenLeap] v40 sel repeat=" + s2 + " " + _editor.DevV40Probe());
            _editor.DevV40Repeat(4f, 2);
            Debug.Log("[LumenLeap] v40 repeat " + _editor.DevV40Probe());
            _editor.DevV40Shift(2f);
            Debug.Log("[LumenLeap] v40 shift " + _editor.DevV40Probe());
            _editor.DevV40EventAt(8f, 0, 1.45f, "");
            _editor.DevV40EventAt(9f, 1, 1f, "sunset");
            _editor.DevV40EventAt(10f, 2, 1f, "gold");
            Debug.Log("[LumenLeap] v40 events " + _editor.DevV40EventProbe());
            _editor.DevV40Validate();
            yield return Capture("v40_advanced_events");
            // batch FX on solid rows; use the real tile-mode click to select a source tile first.
            _editor.DevV34Mode(true);
            _editor.DevV34SelectTool(5);
            bool tclick = _editor.DevClickCellForQA(18, 5);
            yield return null;
            Debug.Log("[LumenLeap] v40 tileSource click=" + tclick + " " + _editor.DevV40TileFxProbe());
            bool s3 = _editor.DevDragSelectForQA(16, 4, 20, 6);
            Debug.Log("[LumenLeap] v40 tileSel=" + s3 + " " + _editor.DevV40Probe());
            _editor.DevV40BatchCopy(); Debug.Log("[LumenLeap] v40 batchCopy " + _editor.DevV40TileFxProbe());
            _editor.DevV40BatchJitter(); Debug.Log("[LumenLeap] v40 batchJitter " + _editor.DevV40TileFxProbe());
            _editor.DevV40BatchReverse(); Debug.Log("[LumenLeap] v40 batchReverse " + _editor.DevV40TileFxProbe());
            yield return Capture("v40_batch_fx");
            _editor.DevV40BatchClear(); Debug.Log("[LumenLeap] v40 batchClear " + _editor.DevV40TileFxProbe());
            DestroyEditorAndEnterMenu();
            yield return new WaitForSecondsRealtime(0.3f);
            var play = SaveSystem.GetChart("lumen-leap-low").Clone();
            play.stageEvents = new[] {
                new StageEventData { beat = 8f, kind = "brightness", value = 1.45f },
                new StageEventData { beat = 9f, kind = "background", text = "sunset" },
                new StageEventData { beat = 10f, kind = "tilecolor", text = "gold" } };
            StartGame(play, true, 0f, true);
            float t = 0f; while (Runner != null && Runner.Beat < 7.9f && t < 12f) { t += Time.unscaledDeltaTime; yield return null; }
            Debug.Log("[LumenLeap] v40 stageBefore exp=" + ArtLib.SkyMaterial.GetFloat("_Exposure").ToString("0.000") + " tint=" + ArtLib.SkyMaterial.GetColor("_Tint"));
            t = 0f; while (Runner != null && Runner.Beat < 8.12f && t < 4f) { t += Time.unscaledDeltaTime; yield return null; }
            Debug.Log("[LumenLeap] v40 stageBright exp=" + ArtLib.SkyMaterial.GetFloat("_Exposure").ToString("0.000"));
            t = 0f; while (Runner != null && Runner.Beat < 9.12f && t < 4f) { t += Time.unscaledDeltaTime; yield return null; }
            Debug.Log("[LumenLeap] v40 stageBg tint=" + ArtLib.SkyMaterial.GetColor("_Tint"));
            t = 0f; while (Runner != null && Runner.Beat < 10.12f && t < 4f) { t += Time.unscaledDeltaTime; yield return null; }
            Debug.Log("[LumenLeap] v40 stageTile face=" + ArtLib.TileFace("S").GetColor("_Color"));
            yield return Capture("v40_stage_lighting");
            Debug.Log("[LumenLeap] v40qa complete state=" + State + " runner=" + (Runner != null));
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        /// <summary>--v39qa=&lt;dir&gt;: exercise the yellow touch brush (centre/seam) and an autoplay chart with yellow notes.</summary>
        private IEnumerator V39QARoutine()
        {
            Directory.CreateDirectory(_devV39QADir);
            _devShotsDir = _devV39QADir;
            yield return new WaitForSecondsRealtime(1.5f);
            if (State != AppState.Menu) yield break;
            var edit = SaveSystem.GetChart("lumen-leap-low").Clone();
            EnterEditor(edit);
            yield return new WaitForSecondsRealtime(0.5f);
            _editor.DevV34Mode(false);
            _editor.DevV34SelectTool(12);
            _editor.DevV34NoteDiv(16);
            yield return new WaitForSecondsRealtime(0.15f);
            bool c1 = _editor.DevV39YellowClick(16, 5, 0.25f, 0.5f); // lane centre, x=0
            yield return null;
            Debug.Log("[LumenLeap] v39 yellowCentre click=" + c1 + " " + _editor.DevV39YellowProbe());
            bool c2 = _editor.DevV39YellowClick(17, 5, 0.35f, 1.0f); // right seam, x=+1
            yield return null;
            Debug.Log("[LumenLeap] v39 yellowSeam click=" + c2 + " " + _editor.DevV39YellowProbe());
            yield return Capture("v39_editor_yellow_seam");
            bool c3 = _editor.DevV39YellowClick(17, 5, 0.35f, 1.0f); // same spot → toggle off
            yield return null;
            Debug.Log("[LumenLeap] v39 yellowToggle click=" + c3 + " " + _editor.DevV39YellowProbe());
            _editor.DevV34SelectTool(3);
            bool c4 = _editor.DevV39YellowClick(16, 5, 0.25f, 0.5f); // eraser also clears yellow
            yield return null;
            Debug.Log("[LumenLeap] v39 yellowErase click=" + c4 + " " + _editor.DevV39YellowProbe());
            DestroyEditorAndEnterMenu();
            yield return new WaitForSecondsRealtime(0.3f);

            var chart = SaveSystem.GetChart("lumen-leap-low").Clone();
            int authoredYellow = chart.yellowNotes != null ? chart.yellowNotes.Length : 0;
            string routeErr = "";
            bool routeOk = RunnerGame.RebuildAutoRoute(chart, out routeErr);
            Debug.Log("[LumenLeap] v39 chartYellow=" + authoredYellow + " route=" + routeOk + " " + routeErr);
            StartGame(chart, true, 0f, true);
            float t = 0f;
            while (Runner != null && Runner.Beat < 9.08f && t < 12f) { t += Time.unscaledDeltaTime; yield return null; }
            Debug.Log("[LumenLeap] v39 yellowPlaying " + (Runner != null ? Runner.DevV39YellowProbe() : "no-runner"));
            yield return Capture("v39_yellow_contact");
            t = 0f;
            while (Runner != null && Runner.Beat < 14.2f && t < 15f) { t += Time.unscaledDeltaTime; yield return null; }
            Debug.Log("[LumenLeap] v39 yellowDone " + (Runner != null ? Runner.DevV39YellowProbe() : "no-runner") +
                      " score=" + (Runner != null ? Runner.Score : -1) + " miss=" + (Runner != null ? Runner.MissCount : -1));
            yield return Capture("v39_yellow_done");
            Debug.Log("[LumenLeap] v39qa complete state=" + State + " runner=" + (Runner != null));
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        /// <summary>--v42qa=&lt;dir&gt;: segmented BPM math/UI, built-in rounded cover and editor AutoPlay preview.</summary>
        private IEnumerator V42QARoutine()
        {
            Directory.CreateDirectory(_devV42QADir);
            _devShotsDir = _devV42QADir;
            yield return new WaitForSecondsRealtime(1.2f);
            var ch = SaveSystem.CreateBlankChart();
            ch.id = "qa-v42"; ch.songId = ch.id; ch.title = "v42 QA"; ch.bpm = 120f; ch.sourceBpm = 120f; ch.lengthBeats = 16f;
            ch.EnsureDefaults();
            ch.notes = new[] {
                new NoteData { beat = 8f, lane = ChartData.CenterLane, color = 0, height = 1.32f },
                new NoteData { beat = 12f, lane = ChartData.CenterLane, color = 1, height = 1.32f }
            };
            EnterEditor(ch);
            yield return new WaitForSecondsRealtime(0.45f);
            _editor.DevV42SetTempo(8f, 180f);
            yield return null;
            Debug.Log("[LumenLeap] v42 tempo " + _editor.DevV42Probe());
            var rs = ArtLib.RoundedCover(ArtLib.Spr("jacket-lumen-leap"), 18f, 380f);
            Debug.Log("[LumenLeap] v42 builtinRounded=" + (rs != null && rs.name.EndsWith("_rounded")) + " name=" + (rs != null ? rs.name : "null"));
            _editor.DevV42StartAutoPreview();
            float wait = 0f; while (Runner != null && Runner.Beat < 8.2f && wait < 8f) { wait += Time.unscaledDeltaTime; yield return null; }
            Debug.Log("[LumenLeap] v42 preview state=" + State + " autoplay=" + (Runner != null && Runner.IsAutoplay) + " test=" + _playTest +
                      " beat=" + (Runner != null ? Runner.Beat.ToString("0.000") : "-") + " perfect=" + (Runner != null ? Runner.PerfectCount : -1) +
                      " elapsed=" + wait.ToString("0.00"));
            wait = 0f; while (Runner != null && Runner.Beat < 12.2f && wait < 6f) { wait += Time.unscaledDeltaTime; yield return null; }
            Debug.Log("[LumenLeap] v42 previewDone beat=" + (Runner != null ? Runner.Beat.ToString("0.000") : "-") +
                      " perfect=" + (Runner != null ? Runner.PerfectCount : -1) + " miss=" + (Runner != null ? Runner.MissCount : -1));
            ReturnToEditor();
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log("[LumenLeap] v42 previewReturn state=" + State + " editor=" + (_editor != null));
            _editor.DevV42SetTempo(8f, 180f);
            _editor.DevV40OpenAdv(true);
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Capture("v42_editor_tempo");
            Debug.Log("[LumenLeap] v42qa complete");
            Application.Quit();
        }

        /// <summary>--v38qa=&lt;dir&gt;: verify Complete/Failed are independent from the score grade and capture both result states.</summary>
        private IEnumerator V38QARoutine()
        {
            Directory.CreateDirectory(_devV38QADir);
            _devShotsDir = _devV38QADir;
            yield return new WaitForSecondsRealtime(1.2f);
            var chart = SaveSystem.GetChart("lumen-leap-low") ?? SaveSystem.GetChart("lumen-leap");
            var complete = new ResultData
            {
                chart = chart, finished = true, failed = false, score = 550000, accuracy = 0.55f,
                perfect = 10, great = 5, good = 4, bad = 2, miss = 3, totalNotes = 24, maxCombo = 12,
                derivedRank = ResultData.RankFromScore(550000), newBest = true
            };
            Ui.ShowResult(complete);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v38 result complete outcome=" + complete.OutcomeLabel + " rank=" + complete.RankLetter +
                      " color=" + GameUi.OutcomeColor(complete.failed) + " newBest=" + complete.newBest + " anim=" + Ui.DevResultAnimatorProbe());
            yield return new WaitForSecondsRealtime(2.45f);
            Debug.Log("[LumenLeap] v38 result completeFinal anim=" + Ui.DevResultAnimatorProbe());
            yield return Capture("v38_01_complete_rank_f");
            var failed = new ResultData
            {
                chart = chart, finished = false, failed = true, failReason = "踩空，坠入虚空", score = 720000, accuracy = 0.72f,
                perfect = 12, great = 8, good = 5, bad = 1, miss = 4, totalNotes = 48, maxCombo = 24,
                derivedRank = ResultData.RankFromScore(720000)
            };
            Ui.ShowResult(failed);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v38 result failed outcome=" + failed.OutcomeLabel + " rank=" + failed.RankLetter +
                      " color=" + GameUi.OutcomeColor(failed.failed) + " anim=" + Ui.DevResultAnimatorProbe());
            yield return new WaitForSecondsRealtime(2.45f);
            Debug.Log("[LumenLeap] v38 result failedFinal anim=" + Ui.DevResultAnimatorProbe());
            yield return Capture("v38_02_failed_rank_c");
            Debug.Log("[LumenLeap] v38qa complete");
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        /// <summary>--v34qa=&lt;dir&gt;: exercise the tile/note modes, sub-beat note slots, tile FX panel and one runtime autoplay.</summary>
        /// <summary>--v57qa=&lt;dir&gt;: placing in free-snap mode must keep the new icon exactly at the cyan target line.</summary>
        private IEnumerator V57FreeSnapPlacementQARoutine()
        {
            Directory.CreateDirectory(_devV57QADir);
            _devShotsDir = _devV57QADir;
            yield return new WaitForSecondsRealtime(1.1f);
            var ch = SaveSystem.CreateBlankChart();
            ch.id = "qa-v57"; ch.title = "v57 QA"; ch.bpm = 120f; ch.sourceBpm = 120f; ch.lengthBeats = 20f; ch.EnsureDefaults();
            EnterEditor(ch);
            yield return new WaitForSecondsRealtime(0.4f);
            // QA uses direct pointer calls; silence the real OS cursor so it cannot overwrite the deterministic hover.
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null) es.enabled = false;
            _editor.DevV34Mode(false); _editor.DevV34SelectTool(0); _editor.DevV34NoteDiv(16); _editor.DevV54ZoomForQA(5);
            yield return null;
            _editor.DevV40SnapMode(2);
            Debug.Log("[LumenLeap] v57 freeBefore " + _editor.DevV40Probe());
            Debug.Log("[LumenLeap] v57 viewBefore " + _editor.DevPreviewProbe());
            for (int i = 0; i < 5; i++)
            {
                float f = 0.10f + i * 0.20f;
                Debug.Log("[LumenLeap] v57 freeHover " + i + " " + _editor.DevV54HoverPlace(20 + i, 5, f, false));
                Debug.Log("[LumenLeap] v57 freeClick " + i + " " + _editor.DevV54HoverPlace(20 + i, 5, f, true));
                yield return null;
                Debug.Log("[LumenLeap] v57 freeScreen " + i + " " + _editor.DevV57HoverScreen() + " " + _editor.DevV57IconScreens());
                if (i == 4) yield return Capture("v57_free_after_click");
            }
            Debug.Log("[LumenLeap] v57 freeNearBottom " + _editor.DevV54HoverPlace(26, 5, 0.992f, true));
            yield return null;
            yield return Capture("v57_free_near_bottom");
            float[] edges = { 0.999f, 0.9999f, 1f };
            for (int i = 0; i < edges.Length; i++)
            {
                Debug.Log("[LumenLeap] v57 freeEdgeHover " + i + " " + _editor.DevV54HoverState());
                Debug.Log("[LumenLeap] v57 freeEdgeHoverCall " + i + " " + _editor.DevV54HoverPlace(27 + i, 5, edges[i], false));
                Debug.Log("[LumenLeap] v57 freeEdgeState " + i + " " + _editor.DevV54HoverState());
                Debug.Log("[LumenLeap] v57 freeEdgeClick " + i + " " + _editor.DevV54HoverPlace(27 + i, 5, edges[i], true));
                Debug.Log("[LumenLeap] v57 freeEdgeAfter " + i + " " + _editor.DevV54HoverState());
                Debug.Log("[LumenLeap] v57 notes " + i + " " + _editor.DevV57Notes());
                yield return null;
                Debug.Log("[LumenLeap] v57 freeEdgeScreen " + i + " " + _editor.DevV57HoverScreen() + " " + _editor.DevV57IconScreens());
                if (i == 1) yield return Capture("v57_free_edge_after_click");
            }
            _editor.DevV40SnapMode(0);
            yield return null;
            Debug.Log("[LumenLeap] v57 gridBegin " + _editor.DevV40Probe() + " " + _editor.DevPreviewProbe());
            _editor.DevV54HoverPlace(34, 5, 0.85f, false);
            Debug.Log("[LumenLeap] v57 gridHover " + _editor.DevV54HoverState());
            yield return null;
            Debug.Log("[LumenLeap] v57 gridHoverScreen " + _editor.DevV57HoverScreen());
            Debug.Log("[LumenLeap] v57 gridClick " + _editor.DevV54HoverPlace(34, 5, 0.85f, true));
            yield return null;
            Debug.Log("[LumenLeap] v57 gridScreen " + _editor.DevV57HoverScreen() + " " + _editor.DevV57IconScreens());
            Debug.Log("[LumenLeap] v57 gridAtBoundary " + _editor.DevV54HoverPlace(35, 5, 1f, true));
            yield return null;
            Debug.Log("[LumenLeap] v57 gridBoundaryScreen " + _editor.DevV57HoverScreen() + " " + _editor.DevV57IconScreens());
            Debug.Log("[LumenLeap] v57 notes final " + _editor.DevV57Notes());
            Debug.Log("[LumenLeap] v57 freeEnd " + _editor.DevV52ClearProbe());
            Application.Quit();
        }

        /// <summary>--v60qa=&lt;dir&gt;: transition statuses (Complete/Full Combo/All Perfect/Failed), reveal and padded score roll.</summary>
        private IEnumerator V60ResultTransitionQARoutine()
        {
            Directory.CreateDirectory(_devV60QADir);
            _devShotsDir = _devV60QADir;
            yield return new WaitForSecondsRealtime(1.0f);
            var chart = SaveSystem.GetChart("lumen-leap-low") ?? SaveSystem.GetChart("lumen-leap");
            var normal = new ResultData { chart = chart, finished = true, failed = false, score = 12345, totalNotes = 100, perfect = 10, great = 5,
                good = 3, bad = 1, miss = 2, maxCombo = 20, derivedRank = ResultData.RankFromScore(12345) };
            Ui.ShowResult(normal);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v60 normalEarly " + Ui.DevResultAnimatorProbe());
            yield return new WaitForSecondsRealtime(2.45f);
            Debug.Log("[LumenLeap] v60 normalFinal " + Ui.DevResultAnimatorProbe());
            yield return Capture("v60_01_complete_score_roll");

            var fc = new ResultData { chart = chart, finished = true, failed = false, score = 800000, totalNotes = 100, perfect = 80, great = 20,
                maxCombo = 100, fullCombo = true, derivedRank = ResultData.RankFromScore(800000) };
            Ui.ShowResult(fc);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v60 fullComboEarly " + Ui.DevResultAnimatorProbe());
            yield return new WaitForSecondsRealtime(2.4f);
            Debug.Log("[LumenLeap] v60 fullComboFinal " + Ui.DevResultAnimatorProbe());

            var ap = new ResultData { chart = chart, finished = true, failed = false, score = 1000000, totalNotes = 100, perfect = 100,
                maxCombo = 100, fullCombo = true, derivedRank = ResultData.RankFromScore(1000000) };
            Ui.ShowResult(ap);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v60 allPerfectEarly " + Ui.DevResultAnimatorProbe());
            yield return new WaitForSecondsRealtime(0.57f);
            yield return Capture("v60_02_all_perfect_transition");
            yield return new WaitForSecondsRealtime(1.9f);
            Debug.Log("[LumenLeap] v60 allPerfectFinal " + Ui.DevResultAnimatorProbe());

            var failed = new ResultData { chart = chart, finished = false, failed = true, failReason = "踩空", score = 321, totalNotes = 100,
                perfect = 1, miss = 1, maxCombo = 1, derivedRank = ResultData.RankFromScore(321) };
            Ui.ShowResult(failed);
            yield return new WaitForSecondsRealtime(0.28f);
            Debug.Log("[LumenLeap] v60 failed " + Ui.DevResultAnimatorProbe());
            yield return Capture("v60_03_failed_transition");
            Debug.Log("[LumenLeap] v60qa complete");
            Application.Quit();
        }

        /// <summary>--v63qa=&lt;dir&gt;: Complete starts the new looping anthem, leaving stops it, Failed does not start it.</summary>
        private IEnumerator V63CompleteResultMusicQARoutine()
        {
            Directory.CreateDirectory(_devV63QADir);
            _devShotsDir = _devV63QADir;
            yield return new WaitForSecondsRealtime(0.8f);
            var chart = SaveSystem.GetChart("lumen-leap-low");
            if (chart == null) chart = SelectedChart;
            Debug.Log("[LumenLeap] v63 pre " + Audio.DevCompleteThemeProbe());

            State = AppState.Playing;
            var ok = new ResultData
            {
                chart = chart, finished = true, failed = false, score = 965455, accuracy = 0.9636f, totalNotes = 100,
                perfect = 80, great = 10, good = 5, bad = 2, miss = 3, maxCombo = 60, fullCombo = false,
                derivedRank = ResultData.RankFromScore(965455)
            };
            NotifyRunFinished(null, ok);
            yield return new WaitForSecondsRealtime(0.35f);
            Debug.Log("[LumenLeap] v63 completeStart " + Audio.DevCompleteThemeProbe() + " state=" + State);
            yield return Capture("v63_01_complete_result_music");
            yield return new WaitForSecondsRealtime(1.95f);
            Debug.Log("[LumenLeap] v63 completeSettled " + Audio.DevCompleteThemeProbe() + " anim=" + Ui.DevResultAnimatorProbe());
            yield return Capture("v63_02_complete_result_settled");

            Audio.DevV63SeekCompleteNearEnd(0.22f);
            yield return new WaitForSecondsRealtime(0.7f);
            Debug.Log("[LumenLeap] v63 loopWrap " + Audio.DevCompleteThemeProbe());

            State = AppState.SongSelect;
            yield return null;
            yield return null;
            Debug.Log("[LumenLeap] v63 afterLeaveFadeStart " + Audio.DevCompleteThemeProbe());
            yield return new WaitForSecondsRealtime(0.15f);
            Debug.Log("[LumenLeap] v63 afterLeaveMid " + Audio.DevCompleteThemeProbe());
            yield return new WaitForSecondsRealtime(0.50f);
            Debug.Log("[LumenLeap] v63 afterLeaveFaded " + Audio.DevCompleteThemeProbe());

            State = AppState.Playing;
            var fail = new ResultData
            {
                chart = chart, finished = false, failed = true, failReason = "踩空", score = 321, totalNotes = 100,
                perfect = 1, miss = 1, maxCombo = 1, derivedRank = ResultData.RankFromScore(321)
            };
            NotifyRunFailed(null, fail);
            yield return null;
            Debug.Log("[LumenLeap] v63 failedDoesNotStart " + Audio.DevCompleteThemeProbe() + " failedTheme=" + Audio.DevFailedThemeProbe() + " state=" + State);
            Debug.Log("[LumenLeap] v63qa complete");
            Application.Quit();
        }

        /// <summary>--v64qa=&lt;dir&gt;: wrong-colour hold head in the BAD tier becomes an immediate MISS; normal BAD still exists.</summary>
        private IEnumerator V64HoldNoBadQARoutine()
        {
            Directory.CreateDirectory(_devV64QADir);
            _devShotsDir = _devV64QADir;
            yield return new WaitForSecondsRealtime(0.8f);
            Debug.Log("[LumenLeap] v64 holdTier P=" + (int)RunnerGame.HoldHeadJudgement(0) +
                      " G=" + (int)RunnerGame.HoldHeadJudgement(1) + " Good=" + (int)RunnerGame.HoldHeadJudgement(2) +
                      " BadTier=" + RunnerGame.HoldHeadJudgement(3));
            var chart = SaveSystem.GetChart("lumen-leap-low");
            if (chart == null) chart = SelectedChart;

            // One runner, three direct manual-hand probes at explicit judge times (no restart needed).
            StartGame(chart, true, 0f, false);
            yield return null;

            // 1) Blue HOLD at beat 1, pressed with RED hand 120 ms late: normal-timing Good + wrong colour
            // would have been a BAD-tier hold head. v64 must immediately record MISS and never enter HOLD.
            float t1 = Runner.Chart.SecondsAtBeat(1f) + 0.120f;
            Runner.DevV64Attempt(1, t1);
            Debug.Log("[LumenLeap] v64 wrongColorGoodTier->miss " + Runner.DevV64HoldStateProbe());
            Debug.Log("[LumenLeap] v64 holdViews after miss " + Runner.DevV64HoldViewsProbe());
            yield return null;
            yield return Capture("v64_01_hold_bad_to_miss");

            // 2) Normal tap (beat 8 blue, correct colour, 170 ms within BAD): ordinary notes still keep BAD.
            Runner.DevV64Attempt(0, Runner.Chart.SecondsAtBeat(8f) + 0.170f);
            Debug.Log("[LumenLeap] v64 normalTapBadKept " + Runner.DevV64HoldStateProbe());

            // 3) The second (red) HOLD at beat 4 with BLUE hand exactly on time: Perfect demotes to
            // Great (not MISS) and still begins the HOLD with holdKind=Great.
            Runner.DevV64Attempt(0, Runner.Chart.SecondsAtBeat(4f));
            Debug.Log("[LumenLeap] v64 wrongColorPerfect->great " + Runner.DevV64HoldStateProbe());
            Debug.Log("[LumenLeap] v64 holdViews after perfect " + Runner.DevV64HoldViewsProbe());
            Debug.Log("[LumenLeap] v64qa complete");
            Application.Quit();
        }

        /// <summary>--v65qa=&lt;dir&gt;: exercise a real FinishRun (near the end, autoplay) and verify
        /// the Complete theme starts on the first Result frame, loops, then fades after returning to select.</summary>
        private IEnumerator V65CompleteResultMusicQARoutine()
        {
            Directory.CreateDirectory(_devV65QADir);
            _devShotsDir = _devV65QADir;
            yield return new WaitForSecondsRealtime(0.8f);
            var chart = SaveSystem.GetChart("neon-warmup-off");
            if (chart == null) chart = SelectedChart;
            float startBeat = Mathf.Max(0f, chart.lengthBeats - 4f);
            StartGame(chart, true, startBeat, true);
            Debug.Log("[LumenLeap] v65 completeRunBegin state=" + State + " startBeat=" + startBeat.ToString("0.00") +
                      " run=" + Runner.DevV65RunMusicProbe() + " complete=" + Audio.DevCompleteThemeProbe());
            float waited = 0f;
            while (State == AppState.Playing && waited < 12f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Debug.Log("[LumenLeap] v65 completeResultFirstFrame state=" + State + " waited=" + waited.ToString("0.000") +
                      " complete=" + Audio.DevCompleteThemeProbe() + " anim=" + Ui.DevResultAnimatorProbe());
            yield return new WaitForSecondsRealtime(0.15f);
            Debug.Log("[LumenLeap] v65 completeFadeInMid " + Audio.DevCompleteThemeProbe());
            yield return new WaitForSecondsRealtime(0.45f);
            Debug.Log("[LumenLeap] v65 completePlaying state=" + State + " complete=" + Audio.DevCompleteThemeProbe());
            yield return Capture("v66_01_complete_result_music");

            Audio.DevV63SeekCompleteNearEnd(0.22f);
            yield return new WaitForSecondsRealtime(0.70f);
            Debug.Log("[LumenLeap] v65 completeLoopWrap " + Audio.DevCompleteThemeProbe());

            RequestResultExit(ResultExitKind.SongSelect); // same path as the select-song / Esc exit button
            Debug.Log("[LumenLeap] v65 completeExitRequest state=" + State + " pending=" + _resultExitPending +
                      " exit=" + Ui.DevResultExitProbe() + " complete=" + Audio.DevCompleteThemeProbe());
            yield return new WaitForSecondsRealtime(0.15f);
            Debug.Log("[LumenLeap] v65 completeExitMid state=" + State + " pending=" + _resultExitPending +
                      " exit=" + Ui.DevResultExitProbe() + " complete=" + Audio.DevCompleteThemeProbe());
            yield return Capture("v66_02_complete_exit_transition");
            Debug.Log("[LumenLeap] v65 completeExitAfterShot state=" + State + " pending=" + _resultExitPending +
                      " exit=" + Ui.DevResultExitProbe() + " complete=" + Audio.DevCompleteThemeProbe());
            yield return new WaitForSecondsRealtime(0.10f);
            Debug.Log("[LumenLeap] v65 completeExitStillResult state=" + State + " pending=" + _resultExitPending +
                      " exit=" + Ui.DevResultExitProbe() + " complete=" + Audio.DevCompleteThemeProbe());
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v65 completeExitReveal state=" + State + " pending=" + _resultExitPending +
                      " exit=" + Ui.DevResultExitProbe() + " complete=" + Audio.DevCompleteThemeProbe());
            yield return new WaitForSecondsRealtime(0.40f);
            Debug.Log("[LumenLeap] v65 completeExitDone state=" + State + " pending=" + _resultExitPending +
                      " exit=" + Ui.DevResultExitProbe() + " complete=" + Audio.DevCompleteThemeProbe());
            Debug.Log("[LumenLeap] v65qa complete");
            Application.Quit();
        }

        /// <summary>--v65failqa=&lt;dir&gt;: exercise the real fall → Failed result hand-off. The slowed run
        /// track becomes a manager-owned loop at Result start, wraps, then fades after returning to menu.</summary>
        private IEnumerator V65FailedResultMusicQARoutine()
        {
            Directory.CreateDirectory(_devV65FailQADir);
            _devShotsDir = _devV65FailQADir;
            yield return new WaitForSecondsRealtime(0.8f);
            var chart = SaveSystem.GetChart("neon-warmup-off");
            if (chart == null) chart = SelectedChart;
            StartGame(chart, true, 0f, false);
            yield return null;
            Debug.Log("[LumenLeap] v65 failBeforeFall state=" + State + " run=" + Runner.DevV65RunMusicProbe() +
                      " failed=" + Audio.DevFailedThemeProbe());
            Runner.DevV65BeginFall();
            float waited = 0f;
            while (State == AppState.Playing && waited < 4f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Debug.Log("[LumenLeap] v65 failedResultFirstFrame state=" + State + " waited=" + waited.ToString("0.000") +
                      " failed=" + Audio.DevFailedThemeProbe() + " run=" + Runner.DevV65RunMusicProbe());
            yield return new WaitForSecondsRealtime(0.15f);
            Debug.Log("[LumenLeap] v65 failedFadeInMid " + Audio.DevFailedThemeProbe());
            yield return new WaitForSecondsRealtime(0.85f);
            Debug.Log("[LumenLeap] v65 failedPlayingAfter1s state=" + State + " failed=" + Audio.DevFailedThemeProbe());
            yield return Capture("v66_03_failed_result_music");

            Audio.DevV65SeekFailedNearEnd(0.25f);
            yield return new WaitForSecondsRealtime(0.65f);
            Debug.Log("[LumenLeap] v65 failedLoopWrap " + Audio.DevFailedThemeProbe());

            RequestResultExit(ResultExitKind.Menu); // same path as the main-menu exit button
            Debug.Log("[LumenLeap] v65 failedExitRequest state=" + State + " pending=" + _resultExitPending +
                      " exit=" + Ui.DevResultExitProbe() + " failed=" + Audio.DevFailedThemeProbe());
            yield return new WaitForSecondsRealtime(0.15f);
            Debug.Log("[LumenLeap] v65 failedExitMid state=" + State + " pending=" + _resultExitPending +
                      " exit=" + Ui.DevResultExitProbe() + " failed=" + Audio.DevFailedThemeProbe());
            yield return Capture("v66_04_failed_exit_transition");
            Debug.Log("[LumenLeap] v65 failedExitAfterShot state=" + State + " pending=" + _resultExitPending +
                      " exit=" + Ui.DevResultExitProbe() + " failed=" + Audio.DevFailedThemeProbe());
            yield return new WaitForSecondsRealtime(0.10f);
            Debug.Log("[LumenLeap] v65 failedExitStillResult state=" + State + " pending=" + _resultExitPending +
                      " exit=" + Ui.DevResultExitProbe() + " failed=" + Audio.DevFailedThemeProbe());
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v65 failedExitReveal state=" + State + " pending=" + _resultExitPending +
                      " exit=" + Ui.DevResultExitProbe() + " failed=" + Audio.DevFailedThemeProbe());
            yield return new WaitForSecondsRealtime(0.40f);
            Debug.Log("[LumenLeap] v65 failedExitDone state=" + State + " pending=" + _resultExitPending +
                      " exit=" + Ui.DevResultExitProbe() + " failed=" + Audio.DevFailedThemeProbe());
            Debug.Log("[LumenLeap] v65failqa complete");
            Application.Quit();
        }

        /// <summary>--v58qa=&lt;dir&gt;: per-tile spectrum color survives into rendering; jump pads never trigger a slash.</summary>
        private IEnumerator V58TileColorAndJumpQARoutine()
        {
            Directory.CreateDirectory(_devV58QADir);
            _devShotsDir = _devV58QADir;
            yield return new WaitForSecondsRealtime(1.0f);
            var ch = SaveSystem.GetChart("lumen-leap-low").Clone();
            EnterEditor(ch);
            yield return new WaitForSecondsRealtime(0.4f);
            string picked = _editor.DevV58SetTileColor(18, 5, 0f, 1f);
            yield return null;
            yield return Capture("v58_tile_color_editor");
            Debug.Log("[LumenLeap] v58 colorChooser " + _editor.DevV58OpenColorChooser());
            yield return null;
            yield return Capture("v58_tile_color_spectrum");
            _editor.DevV58CloseColorChooser();
            var play = _editor.DevV34ChartCopy();
            Debug.Log("[LumenLeap] v58 colorEditor " + picked + " savedCount=" + play.tileColors.Length);
            StartGame(play, true, 0f, true);
            yield return new WaitForSecondsRealtime(0.45f);
            Debug.Log("[LumenLeap] v58 colorRuntime " + (Runner != null ? Runner.DevV58TileColorProbe(18, 5) : "no-runner"));
            ReturnToEditor();
            yield return new WaitForSecondsRealtime(0.2f);

            var jump = SaveSystem.CreateBlankChart();
            jump.id = "qa-v58-jump"; jump.bpm = 120f; jump.sourceBpm = 120f; jump.lengthBeats = 8f; jump.EnsureDefaults();
            jump.notes = new NoteData[0]; jump.holds = new HoldData[0]; jump.yellowNotes = new YellowData[0];
            jump.pads = new[] { new PadData { beat = 0f, lane = ChartData.CenterLane, airBeats = 2f } };
            StartGame(jump, true, 0f, true);
            float wait = 0f; while (Runner != null && !Runner.InAir && wait < 2f) { wait += Time.unscaledDeltaTime; yield return null; }
            Debug.Log("[LumenLeap] v58 jump " + (Runner != null ? Runner.DevV58JumpProbe() : "no-runner") + " waited=" + wait.ToString("0.000"));
            Debug.Log("[LumenLeap] v58qa complete");
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        /// <summary>--v56qa=&lt;dir&gt;: note icon centre must equal stored-beat Y, and drag selection must batch-clear it.</summary>
        private IEnumerator V56AlignAndBatchClearQARoutine()
        {
            Directory.CreateDirectory(_devV56QADir);
            _devShotsDir = _devV56QADir;
            yield return new WaitForSecondsRealtime(1.1f);
            var ch = SaveSystem.CreateBlankChart();
            ch.id = "qa-v56"; ch.title = "v56 QA"; ch.bpm = 120f; ch.sourceBpm = 120f; ch.lengthBeats = 16f; ch.EnsureDefaults();
            EnterEditor(ch);
            yield return new WaitForSecondsRealtime(0.4f);
            _editor.DevV34Mode(false); _editor.DevV34SelectTool(0); _editor.DevV34NoteDiv(16); _editor.DevV54ZoomForQA(5);
            yield return null;
            Debug.Log("[LumenLeap] v56 align " + _editor.DevV54HoverPlace(20, 5, 0.37f, true));
            _editor.DevV54HoverPlace(20, 5, 0.11f, true);
            _editor.DevV54HoverPlace(20, 5, 0.62f, true);
            _editor.DevV54HoverPlace(20, 5, 0.86f, true);
            int before = _editor.DevV52NoteCount();
            bool selected = _editor.DevDragSelectForQA(20, 5, 20, 5, false);
            yield return null;
            yield return Capture("v56_before_batch_clear");
            _editor.DevDeleteSelectionForQA();
            yield return null;
            int after = _editor.DevV52NoteCount();
            Debug.Log("[LumenLeap] v56 batchClear before=" + before + " selected=" + selected + " after=" + after + " " + _editor.DevV52ClearProbe());
            yield return Capture("v56_after_batch_clear");
            Debug.Log("[LumenLeap] v56qa complete");
            Application.Quit();
        }

        /// <summary>--v55qa=&lt;dir&gt;: freeze the new camera-aware 3D swing at several angles to measure its rear-view
        /// straightness, then verify editor Auto preview carries 试听倍速 into clock/audio/movement/animation.</summary>
        private IEnumerator V55PlanarSwingAndAutoSpeedQARoutine()
        {
            Directory.CreateDirectory(_devV55QADir);
            _devShotsDir = _devV55QADir;
            yield return new WaitForSecondsRealtime(1.8f);
            if (State != AppState.Menu) yield break;
            string oldSkin = SkinId;
            EquipSkin("whale_winter");
            yield return new WaitForSecondsRealtime(0.2f);
            StartGame(SaveSystem.GetChart("lumen-leap-low").Clone(), true, 0f, true);
            float waited = 0f;
            while ((Runner == null || Runner.DevV36AvatarProbe().IndexOf("modelReady=True", StringComparison.Ordinal) < 0) && waited < 10f)
            { waited += Time.unscaledDeltaTime; yield return null; }
            Time.timeScale = 0f;
            yield return null; yield return null;
            float[] leftPhases = { 0.10f, 0.16f, 0.23f, 0.31f, 0.39f, 0.46f, 0.52f };
            for (int i = 0; i < leftPhases.Length; i++)
            {
                Runner.DevV53SetAttackPhase(leftPhases[i], -1f);
                yield return null; yield return null;
                Debug.Log("[LumenLeap] v55 swingL phase=" + leftPhases[i].ToString("0.000") + " " + Runner.DevV55SwingProbe());
                if (i == 0) yield return Capture("v55_01_winter_left_start");
                if (i == 3) yield return Capture("v55_02_winter_left_mid");
                if (i == 6) yield return Capture("v55_03_winter_left_end");
            }
            float[] rightPhases = { 0.10f, 0.16f, 0.23f, 0.31f, 0.39f, 0.46f, 0.52f };
            for (int i = 0; i < rightPhases.Length; i++)
            {
                Runner.DevV53SetAttackPhase(-1f, rightPhases[i]);
                yield return null; yield return null;
                Debug.Log("[LumenLeap] v55 swingR phase=" + rightPhases[i].ToString("0.000") + " " + Runner.DevV55SwingProbe());
                if (i == 0) yield return Capture("v55_04_winter_right_start");
                if (i == 3) yield return Capture("v55_05_winter_right_mid");
                if (i == 6) yield return Capture("v55_06_winter_right_end");
            }
            Runner.DevV53SetAttackPhase(-1f, -1f);
            yield return null; yield return null;
            Time.timeScale = 1f;
            ReturnToEditor();
            yield return new WaitForSecondsRealtime(0.45f);
            if (State != AppState.ChartEditor || _editor == null) { Debug.Log("[LumenLeap] v55 speed setup FAILED"); Application.Quit(); yield break; }
            float oldSpeed = _editor.DevPreviewSpeedForQA();
            for (int pass = 0; pass < 2; pass++)
            {
                float factor = pass == 0 ? 0.5f : 1f;
                _editor.DevV55SetPreviewSpeed(factor);
                yield return null;
                _editor.DevV42StartAutoPreview();
                yield return new WaitForSecondsRealtime(0.35f);
                if (Runner == null || State != AppState.Playing) { Debug.Log("[LumenLeap] v55 speed auto did not start factor=" + factor.ToString("0.00")); break; }
                string tag = pass == 0 ? "half" : "full";
                float t0 = Time.unscaledTime;
                Debug.Log("[LumenLeap] v55 auto" + tag + "Start " + Runner.DevV55SpeedProbe());
                float span = 0f;
                while (span < 1.50f) { span += Time.unscaledDeltaTime; yield return null; }
                float realSpan = Time.unscaledTime - t0;
                Debug.Log("[LumenLeap] v55 auto" + tag + "End span=" + realSpan.ToString("0.0000") + " " + Runner.DevV55SpeedProbe());
                if (pass == 0) yield return Capture("v55_07_editor_auto_half_speed");
                ReturnToEditor();
                yield return new WaitForSecondsRealtime(0.4f);
            }
            _editor.DevV55SetPreviewSpeed(oldSpeed);
            EquipSkin(oldSkin);
            Debug.Log("[LumenLeap] v55 QA complete skinRestored=" + oldSkin + " previewSpeedRestored=" + oldSpeed.ToString("0.00"));
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        /// <summary>--v54qa=&lt;dir&gt;: use the real pointer path (pointer-down, hover, click) to verify where a note
        /// is drawn relative to the cyan subdivision-slot highlight, for all four slots.</summary>
        private IEnumerator V54HoverPlaceQARoutine()
        {
            Directory.CreateDirectory(_devV54QADir);
            _devShotsDir = _devV54QADir;
            yield return new WaitForSecondsRealtime(1.8f);
            if (State != AppState.Menu) yield break;
            int oldDiv = PlayerPrefs.GetInt("ll_editor_note_div", 16);
            PlayerPrefs.SetInt("ll_editor_note_div", 16);
            EnterEditor(SaveSystem.CreateBlankChart());
            yield return new WaitForSecondsRealtime(0.8f);
            _editor.DevV54ZoomForQA(5);
            yield return null;
            Debug.Log("[LumenLeap] v54 setup " + _editor.DevV34Probe());
            float[] fracs = { 0.10f, 0.35f, 0.60f, 0.85f };
            for (int i = 0; i < fracs.Length; i++)
            {
                Debug.Log("[LumenLeap] v54 hoverOnly " + i + " " + _editor.DevV54HoverPlace(30, 8, fracs[i], false));
                if (i == 3) yield return Capture("v54_before_place_hover_bottom");
                Debug.Log("[LumenLeap] v54 afterClick " + i + " " + _editor.DevV54HoverPlace(30, 8, fracs[i], true));
                if (i == 3) yield return Capture("v54_after_place_bottom");
            }
            _editor.DevV54HoverPlace(30, 8, 0.85f, false);
            Debug.Log("[LumenLeap] v54 hoverBeforeScroll " + _editor.DevV54HoverState());
            _editor.EditorScroll(-1f);
            Debug.Log("[LumenLeap] v54 hoverAfterScroll " + _editor.DevV54HoverState());
            _editor.DevV54HoverPlace(32, 8, 0.10f, true);
            Debug.Log("[LumenLeap] v54 snapGridHover " + _editor.DevV54HoverPlace(32, 8, 0.85f, false) + " state " + _editor.DevV54HoverState());
            _editor.DevV40SnapMode(1);
            Debug.Log("[LumenLeap] v54 snapPreviousRefreshesHover " + _editor.DevV54HoverState());
            _editor.DevV40SnapMode(0);
            Debug.Log("[LumenLeap] v54 snapGridRestoredHover " + _editor.DevV54HoverState());
            // v54 regression: a drag selection previously hijacked a left click and wrote notes at the row start.
            // A note brush inside a selected cell must now place at the same relative sub-slot as the cyan hover.
            _editor.DevV54ClearSelectionForQA();
            bool selected = _editor.DevDragSelectForQA(31, 8, 31, 8, false);
            Debug.Log("[LumenLeap] v54 selectionOneCell selected=" + selected + " " + _editor.DevSelectionProbe());
            Debug.Log("[LumenLeap] v54 selectionHover " + _editor.DevV54HoverPlace(31, 8, 0.85f, false));
            yield return Capture("v54_selection_hover_bottom");
            Debug.Log("[LumenLeap] v54 selectionClick " + _editor.DevV54HoverPlace(31, 8, 0.85f, true));
            yield return Capture("v54_selection_after_place_bottom");
            Debug.Log("[LumenLeap] v54 selectionAfter " + _editor.DevSelectionProbe());
            _editor.DevV54ClearSelectionForQA();
            Debug.Log("[LumenLeap] v54 clearProbe " + _editor.DevV52ClearProbe());
            PlayerPrefs.SetInt("ll_editor_note_div", oldDiv);
            Debug.Log("[LumenLeap] v54 QA complete");
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        /// <summary>--v53qa=&lt;dir&gt;: freeze attack phases and capture the common two-skin arm/sword silhouette,
        /// plus tip-anchored slash anchor and the larger note-shatter burst.</summary>
        private IEnumerator V53CombatQARoutine()
        {
            Directory.CreateDirectory(_devV53QADir);
            _devShotsDir = _devV53QADir;
            yield return new WaitForSecondsRealtime(1.8f);
            if (State != AppState.Menu) yield break;
            string oldSkin = SkinId;
            EquipSkin("whale_winter");
            yield return new WaitForSecondsRealtime(0.2f);
            StartGame(SaveSystem.GetChart("lumen-leap-low").Clone(), true, 0f, true);
            float waited = 0f;
            while ((Runner == null || Runner.DevV36AvatarProbe().IndexOf("modelReady=True", StringComparison.Ordinal) < 0) && waited < 10f)
            { waited += Time.unscaledDeltaTime; yield return null; }
            Time.timeScale = 0f;
            yield return null; yield return null;
            Runner.DevV53SetAttackPhase(-1f, -1f);
            yield return null; yield return null;
            Debug.Log("[LumenLeap] v53 winterIdle " + Runner.DevV48WinterProbe());
            yield return Capture("v53_01_winter_idle");

            Runner.DevV53SetAttackPhase(0.05f, -1f);
            yield return null; yield return null;
            Debug.Log("[LumenLeap] v53 winterLeftRaised " + Runner.DevV48WinterProbe());
            yield return Capture("v53_02_winter_left_raised");
            Runner.DevV53SetAttackPhase(0.31f, -1f);
            yield return null; yield return null;
            Debug.Log("[LumenLeap] v53 winterLeftMid " + Runner.DevV48WinterProbe());
            yield return Capture("v53_03_winter_left_mid");
            Runner.DevV53SetAttackPhase(0.46f, -1f);
            yield return null; yield return null;
            Debug.Log("[LumenLeap] v53 winterLeftDown " + Runner.DevV48WinterProbe());
            yield return Capture("v53_04_winter_left_down");
            Runner.DevV53SetAttackPhase(-1f, -1f);
            yield return null; yield return null;
            Runner.DevV53SetAttackPhase(-1f, 0.05f);
            yield return null; yield return null;
            Debug.Log("[LumenLeap] v53 winterRightRaised " + Runner.DevV48WinterProbe());
            yield return Capture("v53_05_winter_right_raised");
            Runner.DevV53SetAttackPhase(-1f, 0.31f);
            yield return null; yield return null;
            Debug.Log("[LumenLeap] v53 winterRightMid " + Runner.DevV48WinterProbe());
            yield return Capture("v53_06_winter_right_mid");
            Runner.DevV53SetAttackPhase(-1f, 0.46f);
            yield return null; yield return null;
            Debug.Log("[LumenLeap] v53 winterRightDown " + Runner.DevV48WinterProbe());
            yield return Capture("v53_07_winter_right_down");
            Runner.DevV53SetAttackPhase(-1f, -1f);
            yield return null; yield return null;

            EquipSkin("whale_default");
            yield return null; yield return null; yield return null;
            Debug.Log("[LumenLeap] v53 defaultIdle " + Runner.DevV48WinterProbe());
            yield return Capture("v53_08_default_idle");
            Runner.DevV53SetAttackPhase(0.05f, 0.05f);
            yield return null; yield return null;
            Debug.Log("[LumenLeap] v53 defaultBothRaised " + Runner.DevV48WinterProbe());
            yield return Capture("v53_09_default_both_raised");
            Runner.DevV53SetAttackPhase(-1f, -1f);
            Time.timeScale = 1f;
            EquipSkin(oldSkin);
            Debug.Log("[LumenLeap] v53 combat QA complete skinRestored=" + oldSkin);
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        /// <summary>--v52qa=&lt;dir&gt;: clear visible subdivision note icons by right-clicking their drawn centres,
        /// including all four slots, the eraser tool and a free-snap (off-grid) note.</summary>
        private IEnumerator V52ClearQARoutine()
        {
            Directory.CreateDirectory(_devV52QADir);
            _devShotsDir = _devV52QADir;
            yield return new WaitForSecondsRealtime(1.8f);
            if (State != AppState.Menu) yield break;
            int oldDiv = PlayerPrefs.GetInt("ll_editor_note_div", 16);
            PlayerPrefs.SetInt("ll_editor_note_div", 16);
            EnterEditor(SaveSystem.GetChart("lumen-leap-low").Clone());
            yield return new WaitForSecondsRealtime(0.8f);
            Debug.Log("[LumenLeap] v52 before count=" + _editor.DevV52NoteCount() + " " + _editor.DevV52ClearProbe());
            Debug.Log("[LumenLeap] v52 targetIcon " + _editor.DevV52NoteIconInfo(0));
            _editor.DevV52FocusNote(0);
            yield return null;
            yield return Capture("v52_01_note_icon_before");
            bool clicked = _editor.DevV52ClickNoteIcon(0, true);
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[LumenLeap] v52 afterRightClickIcon clicked=" + clicked + " count=" + _editor.DevV52NoteCount() + " " + _editor.DevV52ClearProbe());
            yield return Capture("v52_02_note_icon_after_rightclick");

            // Place one note in each of the four vertical subdivision slots of row 30 / lane 8, then clear by icon centre.
            _editor.DevV34SelectTool(0);
            float[] fracs = { 0.10f, 0.35f, 0.60f, 0.85f };
            for (int i = 0; i < fracs.Length; i++)
            {
                bool placed = _editor.DevV34ClickSub(30, 8, fracs[i]);
                yield return null;
                int cnt = _editor.DevV52NoteCount();
                Debug.Log("[LumenLeap] v52 slotAdd i=" + i + " placed=" + placed + " count=" + cnt + " " + _editor.DevV52NoteIconInfo(cnt - 1));
            }
            Debug.Log("[LumenLeap] v52 fourSlotsAfterAdd " + _editor.DevV52ClearProbe());
            yield return Capture("v52_03_four_subdiv_notes");
            for (int i = fracs.Length - 1; i >= 0; i--)
            {
                int idx = _editor.DevV52NoteCount() - 1;
                bool c = _editor.DevV52ClickNoteIcon(idx, true);
                yield return new WaitForSecondsRealtime(0.12f);
                Debug.Log("[LumenLeap] v52 slotRemove i=" + i + " clicked=" + c + " count=" + _editor.DevV52NoteCount() + " " + _editor.DevV52ClearProbe());
            }
            yield return Capture("v52_04_after_four_slots_cleared");

            // Left-click with the eraser brush at the icon centre.
            _editor.DevV34SelectTool(0);
            bool placedE = _editor.DevV34ClickSub(32, 9, 0.35f);
            int eIdx = _editor.DevV52NoteCount() - 1;
            Debug.Log("[LumenLeap] v52 eraserSetup placed=" + placedE + " count=" + _editor.DevV52NoteCount() + " " + _editor.DevV52NoteIconInfo(eIdx));
            _editor.DevV34SelectTool(3);
            bool clickedE = _editor.DevV52ClickNoteIcon(eIdx, false);
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log("[LumenLeap] v52 eraserAfter clicked=" + clickedE + " count=" + _editor.DevV52NoteCount() + " " + _editor.DevV52ClearProbe());

            // Free-snap note at 17.15 (off the .125 grid). The drawn icon is centred in its slot; clear after restoring grid snap.
            _editor.DevV34SelectTool(0);
            _editor.DevV40SnapMode(2);
            bool placedF = _editor.DevV34ClickSub(34, 9, 0.30f);
            int fIdx = _editor.DevV52NoteCount() - 1;
            Debug.Log("[LumenLeap] v52 freeSetup placed=" + placedF + " count=" + _editor.DevV52NoteCount() + " " + _editor.DevV52NoteIconInfo(fIdx) + " " + _editor.DevV40Probe());
            _editor.DevV40SnapMode(0);
            bool clickedF = _editor.DevV52ClickNoteIcon(fIdx, true);
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log("[LumenLeap] v52 freeAfter clicked=" + clickedF + " count=" + _editor.DevV52NoteCount() + " " + _editor.DevV52ClearProbe());
            yield return Capture("v52_05_after_eraser_and_free_note");
            _editor.DevV34SelectTool(0);
            _editor.DevV40SnapMode(0);
            PlayerPrefs.SetInt("ll_editor_note_div", oldDiv);
            Debug.Log("[LumenLeap] v52 clear QA complete");
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        private IEnumerator V34QARoutine()
        {
            Directory.CreateDirectory(_devV34QADir);
            _devShotsDir = _devV34QADir;
            yield return new WaitForSecondsRealtime(1.8f);
            if (State != AppState.Menu) yield break;
            PlayerPrefs.SetInt("ll_editor_note_div", 16);
            EnterEditor(SaveSystem.GetChart("lumen-leap-low").Clone());
            yield return new WaitForSecondsRealtime(0.8f);
            Debug.Log("[LumenLeap] v34 initial " + _editor.DevV34Probe());
            yield return Capture("v34_01_notes_mode_16");
            bool a = _editor.DevV34ClickSub(4, 4, 0.30f);
            _editor.DevV34SelectTool(1); bool b = _editor.DevV34ClickSub(4, 4, 0.50f);
            _editor.DevV34SelectTool(2); bool c2 = _editor.DevV34ClickSub(4, 3, 0.10f);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v34 notes16 clicks=" + a + "," + b + "," + c2 + " " + _editor.DevV34Probe());
            yield return Capture("v34_02_notes_subdivided");
            _editor.DevV34NoteDiv(24);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v34 notes24 " + _editor.DevV34Probe());
            yield return Capture("v34_03_notes_24");
            _editor.DevV34SelectTool(0); bool d = _editor.DevV34ClickSub(6, 6, 0.20f);
            bool d2 = _editor.DevV34ClickSub(6, 6, 0.36f);
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log("[LumenLeap] v34 notes24 click=" + d + "," + d2 + " " + _editor.DevV34Probe());
            _editor.DevV34Mode(true);
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[LumenLeap] v34 tilesMode " + _editor.DevV34Probe());
            yield return Capture("v34_04_tiles_mode");
            bool sel = _editor.DevClickCellForQA(2, 5);
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log("[LumenLeap] v34 tileSelected=" + sel + " " + _editor.DevV34Probe());
            yield return Capture("v34_05_tile_move_default");
            _editor.DevV34CycleEase(); _editor.DevV34ToggleLoop();
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log("[LumenLeap] v34 moveLoopEase " + _editor.DevV34Probe());
            yield return Capture("v34_06_tile_move_loop_ease");
            _editor.DevV34FxField("EndBeat", "3.50"); _editor.DevV34FxField("EndZ", "6");
            Debug.Log("[LumenLeap] v34 moveFields " + _editor.DevV34Probe());
            _editor.DevV34FxKind("flyup");
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log("[LumenLeap] v34 flyup " + _editor.DevV34Probe());
            yield return Capture("v34_07_tile_flyup");
            _editor.DevV34FxKind("fall");
            Debug.Log("[LumenLeap] v34 fall " + _editor.DevV34Probe());
            yield return Capture("v34_08_tile_fall");
            _editor.DevV34FxKind("flyin");
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log("[LumenLeap] v34 flyin " + _editor.DevV34Probe());
            yield return Capture("v34_09_tile_flyin");
            // Add a second, fresh tile effect (default move) for the runtime check while the first tile stays a fly-in.
            bool sel2 = _editor.DevClickCellForQA(2, 4);
            _editor.DevV34CycleEase();
            Debug.Log("[LumenLeap] v34 secondTile sel=" + sel2 + " " + _editor.DevV34Probe());
            Debug.Log("[LumenLeap] v34 runtimeSetup " + _editor.DevV34Probe());
            _autoPlay = true;
            StartEditorTest(_editor.DevV34ChartCopy(), 0f);
            yield return new WaitForSecondsRealtime(0.45f);
            Debug.Log("[LumenLeap] v34 runtimeA state=" + State + " runner=" + (Runner != null));
            Debug.Log("[LumenLeap] v34 tileA flyin=" + Runner.DevV34TileProbe(2, 5));
            Debug.Log("[LumenLeap] v34 tileA move=" + Runner.DevV34TileProbe(2, 4));
            yield return Capture("v34_10_runtime_move_a");
            yield return new WaitForSecondsRealtime(0.45f);
            Debug.Log("[LumenLeap] v34 tileB flyin=" + Runner.DevV34TileProbe(2, 5));
            Debug.Log("[LumenLeap] v34 tileB move=" + Runner.DevV34TileProbe(2, 4));
            yield return Capture("v34_11_runtime_move_b");
            yield return new WaitForSecondsRealtime(0.45f);
            Debug.Log("[LumenLeap] v34 tileC flyin=" + Runner.DevV34TileProbe(2, 5));
            Debug.Log("[LumenLeap] v34 tileC move=" + Runner.DevV34TileProbe(2, 4));
            yield return Capture("v34_12_runtime_move_c");
            Debug.Log("[LumenLeap] v34qa complete state=" + State + " runner=" + (Runner != null));
            PlayerPrefs.SetInt("ll_editor_note_div", 16);
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        /// <summary>--deepfishqa=&lt;dir&gt;: screenshot the 3D avatar in menu and real autoplay gameplay.</summary>
        private IEnumerator DeepFishPlayQARoutine()
        {
            Directory.CreateDirectory(_devDeepFishQADir);
            _devShotsDir = _devDeepFishQADir;
            yield return new WaitForSecondsRealtime(1.8f);
            if (State != AppState.Menu) yield break;
            yield return Capture("deepfishqa_01_menu");
            OpenSongSelect();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Capture("deepfishqa_02_songselect");
            StartGame(SaveSystem.GetChart("lumen-leap-low").Clone(), true, 0f, true);
            yield return null;
            Debug.Log("[LumenLeap] v36 firstFrame " + (Runner != null ? Runner.DevV36AvatarProbe() : "no-runner"));
            yield return Capture("deepfishqa_03a_first_frame");
            yield return new WaitForSecondsRealtime(0.12f);
            Debug.Log("[LumenLeap] v36 firstRun " + (Runner != null ? Runner.DevV36AvatarProbe() : "no-runner"));
            yield return Capture("deepfishqa_03b_first_run");
            yield return new WaitForSecondsRealtime(3.1f);
            yield return Capture("deepfishqa_03_countdown");
            Debug.Log("[LumenLeap] v36 pose03 " + Runner.DevV36AvatarProbe());
            yield return new WaitForSecondsRealtime(1.0f);
            Debug.Log("[LumenLeap] v36 pose04 " + Runner.DevV36AvatarProbe());
            yield return Capture("deepfishqa_04_gameplay_hold");
            yield return new WaitForSecondsRealtime(0.9f);
            Debug.Log("[LumenLeap] v36 pose05 " + Runner.DevV36AvatarProbe());
            yield return Capture("deepfishqa_05_gameplay_run");
            yield return new WaitForSecondsRealtime(0.7f);
            Debug.Log("[LumenLeap] v36 pose06 " + Runner.DevV36AvatarProbe());
            yield return Capture("deepfishqa_06_gameplay_run2");
            Debug.Log("[LumenLeap] deepfishqa complete state=" + State + " runner=" + (Runner != null));
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        /// <summary>--judgeqa=&lt;dir&gt;: cycle the judgement popup words and verify no subtitle remains.</summary>
        private IEnumerator JudgeQARoutine()
        {
            yield return new WaitForSecondsRealtime(1.8f);
            if (State != AppState.Menu) yield break;
            StartGame(SaveSystem.GetChart("lumen-leap-low").Clone(), true, 0f, false);
            yield return new WaitForSecondsRealtime(0.12f);
            Ui.Hud.ShowJudgement(Judgement.Miss, 0);
            yield return new WaitForSecondsRealtime(0.06f);
            Debug.Log("[LumenLeap] judgeQA miss " + Ui.Hud.DevJudgementProbe());
            yield return Capture("v32_01_miss_word_only");
            Ui.Hud.ShowJudgement(Judgement.Perfect, 12);
            yield return new WaitForSecondsRealtime(0.035f);
            Debug.Log("[LumenLeap] judgeQA perfect " + Ui.Hud.DevJudgementProbe());
            Ui.Hud.ShowJudgement(Judgement.Great, 12);
            yield return new WaitForSecondsRealtime(0.035f);
            Debug.Log("[LumenLeap] judgeQA great " + Ui.Hud.DevJudgementProbe());
            Ui.Hud.ShowJudgement(Judgement.Good, 12);
            yield return new WaitForSecondsRealtime(0.035f);
            Debug.Log("[LumenLeap] judgeQA good " + Ui.Hud.DevJudgementProbe());
            Ui.Hud.ShowJudgement(Judgement.Bad, 0);
            yield return new WaitForSecondsRealtime(0.035f);
            Debug.Log("[LumenLeap] judgeQA bad " + Ui.Hud.DevJudgementProbe());
            Ui.Hud.ShowHold();
            yield return new WaitForSecondsRealtime(0.035f);
            Debug.Log("[LumenLeap] judgeQA hold " + Ui.Hud.DevJudgementProbe());
            Debug.Log("[LumenLeap] judgeQA complete");
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        /// <summary>--v22shots=&lt;dir&gt;: verify main-menu theme routing, removed HowTo button, card jacket, and direct "编辑该谱面" round-trip.</summary>
        private IEnumerator V22ShotsRoutine()
        {
            yield return new WaitForSecondsRealtime(2.0f);
            if (State != AppState.Menu) yield break;
            string beforeId = SelectedChart != null ? SelectedChart.id : "none";
            Debug.Log("[LumenLeap] v22 menu " + Audio.DevMenuProbe() + " howto=" + (GameObject.Find("HowToButton") != null) +
                      " cardJacket=" + (GameObject.Find("CardJacket") != null) +
                      " songCard=" + (GameObject.Find("SelectedChartCard") != null));
            foreach (string mn in new[] { "PlayButton", "TutorialButton", "LabButton", "SettingsButton", "QuitButton" })
            {
                var mg = GameObject.Find(mn);
                if (mg == null) continue;
                var mrt = mg.GetComponent<RectTransform>();
                var mfx = mg.GetComponent<UiButtonFx>();
                Vector3 worldCenter = mrt.TransformPoint(mrt.rect.center);
                Vector3 screenCenter = RectTransformUtility.WorldToScreenPoint(null, worldCenter);
                Debug.Log("[LumenLeap] v31 mainButton " + mn + " size=" + mrt.rect.width.ToString("0") + "x" + mrt.rect.height.ToString("0") +
                          " screenCenterX=" + screenCenter.x.ToString("0.0") + " hoverScale=" + (mfx != null && mfx.hoverScale));
            }
            yield return Capture("v22_01_main_menu_opening_theme");
            yield return new WaitForSecondsRealtime(2.0f);
            Debug.Log("[LumenLeap] v22 menuLater " + Audio.DevMenuProbe());
            OpenSongSelect();
            yield return new WaitForSecondsRealtime(0.6f);
            var edit = GameObject.Find("EditSelected");
            string editLabel = "none";
            if (edit != null)
            {
                var editText = edit.GetComponentInChildren<UnityEngine.UI.Text>();
                if (editText != null) editLabel = editText.text;
            }
            Debug.Log("[LumenLeap] v22 songselect state=" + State + " editLabel=\"" + editLabel + "\" " + Audio.DevMenuProbe());
            yield return Capture("v22_02_songselect_edit_button");
            DevClickButton("EditSelected");
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[LumenLeap] v22 editPrompt open=" + Ui.IsEditChartPromptOpen + " state=" + State + " " + Ui.DevV46PromptProbe());
            yield return Capture("v22_02b_edit_prompt");
            DevClickButton("EditCurrentDifficultyButton");
            yield return new WaitForSecondsRealtime(0.8f);
            Debug.Log("[LumenLeap] v22 afterEdit state=" + State + " editor=" + (_editor != null) + " fromSelect=" + EditorOpenedFromSongSelect +
                      " selectedId=" + (SelectedChart != null ? SelectedChart.id : "none"));
            yield return Capture("v22_03_editor_from_songselect");
            DevClickButton("BackButton");
            yield return new WaitForSecondsRealtime(0.8f);
            Debug.Log("[LumenLeap] v22 afterBack state=" + State + " fromSelect=" + EditorOpenedFromSongSelect +
                      " selectedId=" + (SelectedChart != null ? SelectedChart.id : "none") + " sameId=" + ((SelectedChart != null ? SelectedChart.id : "") == beforeId) +
                      " " + Audio.DevMenuProbe());
            yield return Capture("v22_04_songselect_after_edit_exit");
            ReturnToMenu();
            yield return new WaitForSecondsRealtime(0.6f);
            Debug.Log("[LumenLeap] v22 themeRestart state=" + State + " " + Audio.DevMenuProbe());
            yield return Capture("v22_05_menu_theme_restart");
            OpenSettings();
            yield return new WaitForSecondsRealtime(0.35f);
            Debug.Log("[LumenLeap] v22 settingsOverlay state=" + State + " return=" + OverlayReturnState + " " + Audio.DevMenuProbe());
            CloseOverlay();
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v22 settingsClosed state=" + State + " " + Audio.DevMenuProbe());
            Debug.Log("[LumenLeap] v22 shots complete");
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit();
        }

        /// <summary>--rangeqa=&lt;dir&gt;: verify editor preview-range inputs and the song-select loop/fade envelope.</summary>
        private IEnumerator RangeQARoutine()
        {
            yield return new WaitForSecondsRealtime(1.8f);
            if (State != AppState.Menu) yield break;
            var c = SaveSystem.GetChart("lumen-leap-low").Clone();
            c.previewStartSec = 9f; c.previewEndSec = 11f; c.musicOffsetMs = 0f;
            c.NormalizePreviewRange();
            Debug.Log("[LumenLeap] rangeQA chartSec start=" + c.previewStartSec.ToString("0.000") + " end=" + c.previewEndSec.ToString("0.000") +
                      " durationSec=" + c.PreviewDurationSec.ToString("0.000") + " lenBeats=" + c.lengthBeats);
            var legacy = SaveSystem.GetChart("lumen-leap-low").Clone();
            legacy.previewStartSec = -1f; legacy.previewEndSec = -1f;
            legacy.musicOffsetMs = 0f;
            legacy.previewStartBeat = 20f; legacy.previewEndBeat = 24f;
            legacy.NormalizePreviewRange();
            Debug.Log("[LumenLeap] rangeQA legacyBeatsToSec start=" + legacy.previewStartSec.ToString("0.000") + " end=" + legacy.previewEndSec.ToString("0.000") +
                      " expected=9.375..11.250");
            EnterEditor(c);
            yield return new WaitForSecondsRealtime(0.8f);
            Debug.Log("[LumenLeap] rangeQA editor " + _editor.DevPreviewProbe());
            yield return Capture("rangeqa_01_editor_range");
            Debug.Log("[LumenLeap] rangeQA layoutRemoved ExtendLeft=" + (GameObject.Find("ExtendLeft") == null) +
                      " ExtendRight=" + (GameObject.Find("ExtendRight") == null) + " StatsBox=" + (GameObject.Find("StatsBox") == null) +
                      " Stats=" + (GameObject.Find("Stats") == null) + " ImportAudio=" + (GameObject.Find("ImportAudioButton") != null) +
                      " ImportCover=" + (GameObject.Find("ImportCoverButton") != null));
            bool rail25 = _editor.DevProgressClickForQA(0.25f);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] rangeQA progressClick25=" + rail25 + " " + _editor.DevPreviewProbe());
            yield return Capture("rangeqa_06_progressbar_25");
            bool rail80 = _editor.DevProgressClickForQA(0.80f);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] rangeQA progressClick80=" + rail80 + " " + _editor.DevPreviewProbe());
            yield return Capture("rangeqa_07_progressbar_80");
            _editor.DevClickCellForQA(49, 0, true); // 24.5 beat: rounded integer beat + audio clock screenshot
            yield return new WaitForSecondsRealtime(0.15f);
            Debug.Log("[LumenLeap] rangeQA positionHalf " + _editor.DevPreviewProbe());
            DevClickButton("Preview");
            yield return new WaitForSecondsRealtime(0.45f);
            Debug.Log("[LumenLeap] rangeQA previewAt24_5 " + _editor.DevPreviewProbe());
            yield return Capture("rangeqa_03_editor_beat_time");
            DevClickButton("Preview");
            yield return new WaitForSecondsRealtime(0.15f);
            DevClickButton("ZoomIn");
            yield return new WaitForSecondsRealtime(0.1f);
            DevClickButton("ZoomIn");
            yield return new WaitForSecondsRealtime(0.1f);
            DevClickButton("ZoomIn"); // one extra click: should stay at the new max (104px / 8 rows)
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] rangeQA zoomMax " + _editor.DevPreviewProbe());
            yield return Capture("rangeqa_04_editor_zoom_max");
            DevClickButton("Tool_11");
            yield return new WaitForSecondsRealtime(0.2f);
            yield return Capture("rangeqa_05_slide_panel_no_selection");
            DevSetInput("PreviewStartInput", "9.25");
            yield return new WaitForSecondsRealtime(0.15f);
            DevSetInput("PreviewEndInput", "12.5");
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log("[LumenLeap] rangeQA afterInputs " + _editor.DevPreviewProbe());
            yield return Capture("rangeqa_02_editor_inputs");
            DevSetInput("PreviewEndInput", "abc");
            yield return new WaitForSecondsRealtime(0.15f);
            Debug.Log("[LumenLeap] rangeQA invalidInput " + _editor.DevPreviewProbe());
            DevSetInput("PreviewEndInput", "4"); // invalid: end<=start, should reject and restore 12.5
            yield return new WaitForSecondsRealtime(0.15f);
            Debug.Log("[LumenLeap] rangeQA invalidEndLeStart " + _editor.DevPreviewProbe());
            DevSetInput("PreviewEndInput", "999"); // invalid: beyond duration, should reject too
            yield return new WaitForSecondsRealtime(0.15f);
            Debug.Log("[LumenLeap] rangeQA invalidBeyondDuration " + _editor.DevPreviewProbe());
            Debug.Log("[LumenLeap] rangeQA selectionBefore " + _editor.DevSelectionProbe());
            bool dragSelected = _editor.DevDragSelectForQA(100, 3, 106, 5, true); // inject a same-frame click; drag-end guard must swallow it
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] rangeQA dragSelect=" + dragSelected + " " + _editor.DevSelectionProbe());
            yield return Capture("rangeqa_08_drag_selection");
            _editor.DevClickCellForQA(103, 4, true); // right-click inside the selection => batch clear via the real EditorClick branch
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[LumenLeap] rangeQA selectionAfterDelete " + _editor.DevSelectionProbe());
            yield return Capture("rangeqa_09_after_batch_delete");
            DevClickButton("Tool_0");
            yield return new WaitForSecondsRealtime(0.1f);
            Debug.Log("[LumenLeap] rangeQA noteRegionBefore " + _editor.DevRegionStats(100, 104, 3, 4));
            bool dragForNotes = _editor.DevDragSelectForQA(100, 3, 104, 4, true);
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log("[LumenLeap] rangeQA dragForNotes=" + dragForNotes + " " + _editor.DevSelectionProbe());
            _editor.DevClickCellForQA(102, 4, false); // left-click inside selection => apply current (blue note) brush to all 10 cells
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[LumenLeap] rangeQA batchApplyNotes " + _editor.DevSelectionProbe() + " region " + _editor.DevRegionStats(100, 104, 3, 4));
            yield return Capture("rangeqa_10_batch_apply_notes");
            DevClickButton("Tool_6");
            yield return new WaitForSecondsRealtime(0.1f);
            bool dragForVoid = _editor.DevDragSelectForQA(100, 3, 102, 4, true);
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log("[LumenLeap] rangeQA dragForVoid=" + dragForVoid + " " + _editor.DevSelectionProbe());
            _editor.DevClickCellForQA(101, 3, false); // left-click inside selection => set all 6 cells to void
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[LumenLeap] rangeQA batchApplyVoid " + _editor.DevSelectionProbe() + " region " + _editor.DevRegionStats(100, 102, 3, 4));
            yield return Capture("rangeqa_11_batch_apply_void");
            DevClickButton("Tool_5");
            yield return new WaitForSecondsRealtime(0.1f);
            _editor.DevClickCellForQA(101, 3, false); // same selection still active => set all 6 back to solid
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[LumenLeap] rangeQA batchApplySolid " + _editor.DevSelectionProbe() + " region " + _editor.DevRegionStats(100, 102, 3, 4));
            yield return Capture("rangeqa_12_batch_apply_solid");

            var ac = SaveSystem.GetChart("lumen-leap-low").Clone();
            ac.previewStartSec = 9f; ac.previewEndSec = 11f; ac.musicOffsetMs = 10f; // offset must NOT shift a seconds-based range
            Audio.PlayPreview(ac, true);
            yield return new WaitForSecondsRealtime(0.06f);
            Debug.Log("[LumenLeap] rangeQA audio t0 " + Audio.DevPreviewProbe());
            yield return new WaitForSecondsRealtime(0.55f);
            Debug.Log("[LumenLeap] rangeQA audio t1 " + Audio.DevPreviewProbe());
            yield return new WaitForSecondsRealtime(0.85f);
            Debug.Log("[LumenLeap] rangeQA audio t2 " + Audio.DevPreviewProbe());
            yield return new WaitForSecondsRealtime(0.55f);
            Debug.Log("[LumenLeap] rangeQA audio t3 " + Audio.DevPreviewProbe());
            yield return new WaitForSecondsRealtime(0.35f);
            Debug.Log("[LumenLeap] rangeQA audio t4 " + Audio.DevPreviewProbe());
            Audio.StopPreview();
            Debug.Log("[LumenLeap] rangeQA complete");
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit();
        }

        /// <summary>--coverqa=&lt;dir&gt;: verify square-cropped legacy display and 1:1 PNG writing from the current cover.</summary>
        private IEnumerator CoverQARoutine()
        {
            yield return new WaitForSecondsRealtime(1.8f);
            if (State != AppState.Menu) yield break;
            var sel = SelectedChart;
            string jacket = sel != null ? sel.jacket : "";
            var legacy = !string.IsNullOrEmpty(jacket) ? ArtLib.Spr(jacket) : null;
            Debug.Log("[LumenLeap] coverQA legacy jacket=" + jacket + " texture=" + (legacy != null && legacy.texture != null ? legacy.texture.width + "x" + legacy.texture.height : "null") +
                      " spriteRect=" + (legacy != null ? legacy.rect.width.ToString("0") + "x" + legacy.rect.height.ToString("0") : "null"));
            OpenSongSelect();
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Capture("coverqa_01_songselect_legacy_cropped");
            string outp = Path.Combine(_devCoverQADir, "qa_cover_square.png");
            bool ok = ArtLib.WriteSquareCover(jacket, outp, 512);
            if (ok)
            {
                ArtLib.Forget(outp);
                var sq = ArtLib.Spr(outp);
                Debug.Log("[LumenLeap] coverQA cropped ok=" + ok + " bytes=" + new FileInfo(outp).Length +
                          " texture=" + (sq != null && sq.texture != null ? sq.texture.width + "x" + sq.texture.height : "null") +
                          " spriteRect=" + (sq != null ? sq.rect.width.ToString("0") + "x" + sq.rect.height.ToString("0") : "null"));
            }
            else Debug.Log("[LumenLeap] coverQA cropped ok=False");
            Debug.Log("[LumenLeap] coverQA complete");
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit();
        }

        /// <summary>--v17shots=&lt;dir&gt;: exercise preview speed/offset, slide + hold authoring, hold-only test play, camera speed invariance and tutorial hit visibility.</summary>
        private IEnumerator V17ShotsRoutine()
        {
            yield return new WaitForSecondsRealtime(1.8f);
            if (State != AppState.Menu) yield break;
            PlayerPrefs.SetFloat("ll_editor_preview_speed", 1f); // QA deterministic start and restore before finishing
            PlayerPrefs.Save();
            var chart = SaveSystem.GetChart("lumen-leap-low").Clone();
            EnterEditor(chart);
            yield return new WaitForSecondsRealtime(0.8f);
            Debug.Log("[LumenLeap] v17 editorInitial " + _editor.DevPreviewProbe());
            yield return Capture("v17_01_editor_new_ui");

            DevClickButton("SpeedMinus"); DevClickButton("SpeedMinus");
            yield return new WaitForSecondsRealtime(0.15f);
            Debug.Log("[LumenLeap] v17 speedAfter2Minus " + _editor.DevPreviewProbe());
            DevSetInput("OffsetInput", "12.5");
            yield return new WaitForSecondsRealtime(0.15f);
            Debug.Log("[LumenLeap] v17 offsetAfterEdit " + _editor.DevPreviewProbe());
            DevClickButton("Preview");
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v17 previewSpeedA " + _editor.DevPreviewProbe());
            yield return Capture("v17_02_preview_speed09_offset125");
            yield return new WaitForSecondsRealtime(1.0f);
            Debug.Log("[LumenLeap] v17 previewSpeedB " + _editor.DevPreviewProbe());
            DevClickButton("Preview");
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log("[LumenLeap] v17 previewStopped " + _editor.DevPreviewProbe());

            DevClickButton("Tool_11");
            yield return new WaitForSecondsRealtime(0.2f);
            bool slideClick = _editor.DevClickCellForQA(8, 5);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v17 slidePlaced click=" + slideClick + " " + _editor.DevSlideProbe());
            yield return Capture("v17_03_slide_new");
            DevSetInput("SlideFromInput", "4");
            yield return new WaitForSecondsRealtime(0.15f);
            DevSetInput("SlideToInput", "8");
            yield return new WaitForSecondsRealtime(0.15f);
            DevSetInput("SlideStartInput", "3.25");
            yield return new WaitForSecondsRealtime(0.15f);
            DevSetInput("SlideEndInput", "4.75");
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v17 slideEdited " + _editor.DevSlideProbe());
            yield return Capture("v17_04_slide_configured");
            bool slideDelete = _editor.DevClickCellForQA(8, 3, true);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v17 slideDeleted click=" + slideDelete + " " + _editor.DevSlideProbe());

            DevClickButton("Tool_9");
            yield return new WaitForSecondsRealtime(0.2f);
            _editor.DevClickCellForQA(10, 4);
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log("[LumenLeap] v17 holdAnchor " + _editor.DevHoldProbe());
            _editor.DevClickCellForQA(15, 4);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v17 holdPlaced " + _editor.DevHoldProbe());
            yield return Capture("v17_05_hold_placed");
            DevClickButton("ToStartRow");
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Capture("v17_05b_hold_full_view");
            bool holdClick = _editor.DevClickCellForQA(12, 4, true);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v17 holdDeletedMid click=" + holdClick + " " + _editor.DevHoldProbe());

            var blank = SaveSystem.CreateBlankChart();
            blank.audioName = "song_normal";
            EnterEditor(blank);
            yield return new WaitForSecondsRealtime(0.7f);
            DevClickButton("Tool_10");
            yield return new WaitForSecondsRealtime(0.2f);
            _editor.DevClickCellForQA(2, 5);
            yield return new WaitForSecondsRealtime(0.15f);
            _editor.DevClickCellForQA(8, 5);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v17 holdOnly " + _editor.DevHoldProbe());
            yield return Capture("v17_06_hold_only_editor");
            _editor.DevClickCellForQA(0, 0); // move the view to beat 0 (also opens a harmless pending anchor; StartTestPlay clears it)
            yield return new WaitForSecondsRealtime(0.15f);
            _editor.DevStartHoldOnlyTestForQA();
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] v17 holdOnlyAfterTest state=" + State + " runner=" + (Runner != null) + " metro=" + (Runner != null && Runner.UsingMetronome) +
                      " holds=" + (Runner != null && Runner.Chart != null && Runner.Chart.holds != null ? Runner.Chart.holds.Length : -1) +
                      " " + (Runner != null ? Runner.DevNoteStateProbe() : "no-runner"));
            yield return Capture("v17_07_hold_only_play");

            float oldSpeed = Settings.runSpeed;
            Settings.runSpeed = 1f;
            StartGame(SaveSystem.GetChart("lumen-leap-low").Clone(), true, 0f, false);
            yield return new WaitForSecondsRealtime(0.7f);
            Debug.Log("[LumenLeap] v17 cameraSpeed1 " + Runner.DevCameraProbe());
            yield return Capture("v17_08_camera_speed1");
            Settings.runSpeed = 2f;
            StartGame(SaveSystem.GetChart("lumen-leap-low").Clone(), true, 0f, false);
            yield return new WaitForSecondsRealtime(0.7f);
            Debug.Log("[LumenLeap] v17 cameraSpeed2 " + Runner.DevCameraProbe());
            yield return Capture("v17_09_camera_speed2");
            Settings.runSpeed = oldSpeed;

            StartGame(BuildTutorialChart(), true, 69f, true);
            yield return new WaitForSecondsRealtime(0.55f);
            Debug.Log("[LumenLeap] v17 tutorialAfterHit " + Runner.DevNoteStateProbe());
            yield return Capture("v17_10_tutorial_after_hit");
            PlayerPrefs.SetFloat("ll_editor_preview_speed", 1f);
            PlayerPrefs.Save();
            Debug.Log("[LumenLeap] v17 shots complete");
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit();
        }

        /// <summary>--padairshots=&lt;dir&gt;: drive the real pad brush / pad-air +/- buttons and log default + per-pad values.</summary>
        private IEnumerator PadAirShotsRoutine()
        {
            yield return new WaitForSecondsRealtime(1.8f);
            if (State != AppState.Menu) yield break;
            var airChart = SaveSystem.GetChart("lumen-leap-high").Clone();
            Debug.Log("[LumenLeap] padAir start pads=" + airChart.pads.Length + " default=" + airChart.jumpAirBeats);
            EnterEditor(airChart);
            yield return new WaitForSecondsRealtime(0.8f);
            Debug.Log("[LumenLeap] padAir probe initial " + _editor.DevPadAirProbe());
            yield return Capture("padair_00_initial");

            var t4 = GameObject.Find("Tool_4");
            if (t4 != null) { var b = t4.GetComponent<UnityEngine.UI.Button>(); if (b != null) b.onClick.Invoke(); }
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] padAir probe tool4 " + _editor.DevPadAirProbe());

            bool sel0 = _editor.DevClickPadForQA(0);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] padAir probe selected0=" + sel0 + " " + _editor.DevPadAirProbe());
            yield return Capture("padair_01_pad0_selected");

            var plus = GameObject.Find("PadAirPlus");
            if (plus != null) { var b = plus.GetComponent<UnityEngine.UI.Button>(); if (b != null) b.onClick.Invoke(); }
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] padAir probe pad0Plus1 " + _editor.DevPadAirProbe());
            if (plus != null) { var b = plus.GetComponent<UnityEngine.UI.Button>(); if (b != null) b.onClick.Invoke(); }
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] padAir probe pad0Plus2 " + _editor.DevPadAirProbe());
            yield return Capture("padair_02_pad0_air3");

            bool sel1 = _editor.DevClickPadForQA(1);
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] padAir probe selected1=" + sel1 + " " + _editor.DevPadAirProbe());
            yield return Capture("padair_03_pad1_selected");

            var t0 = GameObject.Find("Tool_0");
            if (t0 != null) { var b = t0.GetComponent<UnityEngine.UI.Button>(); if (b != null) b.onClick.Invoke(); }
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log("[LumenLeap] padAir probe tool0Cleared " + _editor.DevPadAirProbe());
            var t4b = GameObject.Find("Tool_4");
            if (t4b != null) { var b = t4b.GetComponent<UnityEngine.UI.Button>(); if (b != null) b.onClick.Invoke(); }
            yield return new WaitForSecondsRealtime(0.2f);
            var plus2 = GameObject.Find("PadAirPlus");
            if (plus2 != null) { var b = plus2.GetComponent<UnityEngine.UI.Button>(); if (b != null) b.onClick.Invoke(); }
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] padAir probe defaultPlus1 " + _editor.DevPadAirProbe());
            yield return Capture("padair_04_default25");
            Debug.Log("[LumenLeap] padAir shots complete");
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit();
        }

        /// <summary>--scrollshots=&lt;dir&gt;: verify the falling-layout editor scroll directions (wheel + arrow-step line movement).</summary>
        private IEnumerator ScrollShotsRoutine()
        {
            yield return new WaitForSecondsRealtime(1.8f);
            if (State != AppState.Menu) yield break;
            OpenEditorForSelected();
            yield return new WaitForSecondsRealtime(0.7f);
            Debug.Log("[LumenLeap] scrollProbe initial " + _editor.DevScrollProbe());
            yield return Capture("scroll_00_initial");
            _editor.EditorScroll(1f); // wheel up -> later beats (higher rows)
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] scrollProbe wheelUp " + _editor.DevScrollProbe());
            yield return Capture("scroll_01_wheel_up_later");
            _editor.EditorScroll(-1f); // wheel down -> earlier beats
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] scrollProbe wheelDown " + _editor.DevScrollProbe());
            yield return Capture("scroll_02_wheel_down_earlier");
            for (int i = 1; i <= 15; i++)
            {
                var nb = GameObject.Find("NextBeat");
                if (nb != null)
                {
                    var b = nb.GetComponent<UnityEngine.UI.Button>();
                    if (b != null) b.onClick.Invoke();
                }
                yield return new WaitForSecondsRealtime(0.06f);
                if (i == 1 || i == 5 || i == 13 || i == 14 || i == 15)
                {
                    Debug.Log("[LumenLeap] scrollProbe next" + i + " " + _editor.DevScrollProbe());
                    yield return Capture("scroll_next_" + i.ToString("00"));
                }
            }
            _editor.DevStartPreviewForQA();
            yield return new WaitForSecondsRealtime(0.12f);
            Debug.Log("[LumenLeap] scrollProbe previewStart " + _editor.DevPreviewProbe());
            yield return Capture("scroll_preview_start");
            yield return new WaitForSecondsRealtime(0.8f);
            Debug.Log("[LumenLeap] scrollProbe previewRun " + _editor.DevPreviewProbe());
            yield return Capture("scroll_preview_run");
            _editor.DevStopPreviewForQA();
            yield return new WaitForSecondsRealtime(0.15f);
            Debug.Log("[LumenLeap] scrollProbe afterPreview " + _editor.DevScrollProbe());
            yield return Capture("scroll_after_preview");
            var zo = GameObject.Find("ZoomOut");
            if (zo != null)
            {
                var zb = zo.GetComponent<UnityEngine.UI.Button>();
                if (zb != null) zb.onClick.Invoke();
            }
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] scrollProbe zoomOut " + _editor.DevScrollProbe());
            yield return Capture("scroll_zoom_out");
            var zi = GameObject.Find("ZoomIn");
            if (zi != null)
            {
                var zb = zi.GetComponent<UnityEngine.UI.Button>();
                if (zb != null) zb.onClick.Invoke();
            }
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] scrollProbe zoomRestored " + _editor.DevScrollProbe());
            var bp = GameObject.Find("BpmPlus1");
            if (bp != null)
            {
                var bb = bp.GetComponent<UnityEngine.UI.Button>();
                if (bb != null) bb.onClick.Invoke();
            }
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log("[LumenLeap] scrollProbe bpmPlus1 " + _editor.DevScrollProbe());
            yield return Capture("scroll_bpm_plus1");
            Debug.Log("[LumenLeap] scroll shots complete");
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit();
        }

        /// <summary>--swingshots=&lt;dir&gt;: capture the fixed 2D avatar and forced blue/red swing frames for visual QA.</summary>
        private IEnumerator SwingShotsRoutine()
        {
            yield return new WaitForSecondsRealtime(2.2f);
            if (State != AppState.Menu) yield break;
            yield return Capture("avatar_menu_hold");
            StartGame(SelectedChart, false, 0f, true);
            yield return new WaitForSecondsRealtime(4.85f); // 4s countdown + a few frames of gameplay
            yield return Capture("avatar_gameplay_idle");
            Runner.DevTriggerSlash(0);
            yield return new WaitForSecondsRealtime(0.04f);
            Debug.Log("[LumenLeap] v36 slashBlueA " + Runner.DevV36AvatarProbe());
            yield return Capture("avatar_swing_blue_a");
            yield return new WaitForSecondsRealtime(0.06f);
            Debug.Log("[LumenLeap] v36 slashBlueB " + Runner.DevV36AvatarProbe());
            yield return Capture("avatar_swing_blue_b");
            yield return new WaitForSecondsRealtime(0.06f);
            Debug.Log("[LumenLeap] v36 slashBlueC " + Runner.DevV36AvatarProbe());
            yield return Capture("avatar_swing_blue_c");
            yield return new WaitForSecondsRealtime(0.09f);
            Debug.Log("[LumenLeap] v36 slashBlueD " + Runner.DevV36AvatarProbe());
            yield return Capture("avatar_swing_blue_d");
            yield return new WaitForSecondsRealtime(0.35f);
            Runner.DevTriggerSlash(1);
            yield return new WaitForSecondsRealtime(0.04f);
            Debug.Log("[LumenLeap] v36 slashRedA " + Runner.DevV36AvatarProbe());
            yield return Capture("avatar_swing_red_a");
            yield return new WaitForSecondsRealtime(0.06f);
            Debug.Log("[LumenLeap] v36 slashRedB " + Runner.DevV36AvatarProbe());
            yield return Capture("avatar_swing_red_b");
            yield return new WaitForSecondsRealtime(0.06f);
            Debug.Log("[LumenLeap] v36 slashRedC " + Runner.DevV36AvatarProbe());
            yield return Capture("avatar_swing_red_c");
            yield return new WaitForSecondsRealtime(0.09f);
            Debug.Log("[LumenLeap] v36 slashRedD " + Runner.DevV36AvatarProbe());
            yield return Capture("avatar_swing_red_d");
            Debug.Log("[LumenLeap] swing shots complete state=" + State + " autoplay=" + (Runner != null && Runner.IsAutoplay));
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit();
        }

        /// <summary>--settingsshots=&lt;dir&gt;: capture the settings panel for modes A/B/C/D and verify only relevant bind rows exist.</summary>
        private IEnumerator SettingsShotsRoutine()
        {
            yield return new WaitForSecondsRealtime(1.6f);
            if (State != AppState.Menu) yield break;
            int originalMode = Settings.controlMode;
            OpenSettings();
            yield return new WaitForSecondsRealtime(0.45f);
            for (int m = 0; m < 4; m++)
            {
                var mb = GameObject.Find("Mode" + m);
                if (mb != null)
                {
                    var b = mb.GetComponent<UnityEngine.UI.Button>();
                    if (b != null) b.onClick.Invoke();
                }
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Capture("settings_mode" + m);
                Debug.Log("[LumenLeap] settingsProbe mode=" + Settings.controlMode +
                          " bind0=" + (GameObject.Find("Bind0") != null) +
                          " bind4=" + (GameObject.Find("Bind4") != null) +
                          " noKey=" + (GameObject.Find("NoKeyNeeded") != null) +
                          " mouseMove=" + (GameObject.Find("MouseMoveNoKeys") != null) +
                          " mouseSlash=" + (GameObject.Find("MouseSlashNoKeys") != null));
            }
            var orig = GameObject.Find("Mode" + originalMode);
            if (orig != null)
            {
                var ob = orig.GetComponent<UnityEngine.UI.Button>();
                if (ob != null) ob.onClick.Invoke();
            }
            yield return new WaitForSecondsRealtime(0.3f);
            CloseOverlay();
            yield return new WaitForSecondsRealtime(0.4f);
            Debug.Log("[LumenLeap] settings shots complete originalMode=" + originalMode + " now=" + Settings.controlMode);
            Application.Quit();
        }

        private IEnumerator DemoShotsRoutine()
        {
            // Explicit --shots=<dir> developer flow (no desktop input): menu -> song select -> library -> editor/preview ->
            // settings -> real Autoplay button path -> countdown -> gameplay -> new fullscreen result.
            int idx = 0;
            yield return new WaitForSecondsRealtime(2.2f);
            if (State == AppState.Menu) yield return Capture("shot_" + (++idx).ToString("00") + "_menu");
            if (State == AppState.Menu)
            {
                OpenSongSelect();
                yield return new WaitForSecondsRealtime(0.7f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_songselect");
                OpenChartLibrary();
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_library");
                EditChartFromLibrary(SelectedChart);
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_editor");
                if (_editor != null)
                {
                    _editor.DevStartPreviewForQA();
                    yield return new WaitForSecondsRealtime(0.35f);
                    yield return Capture("shot_" + (++idx).ToString("00") + "_editor_preview_a");
                    Debug.Log("[LumenLeap] previewProbe A " + _editor.DevPreviewProbe());
                    yield return new WaitForSecondsRealtime(0.55f);
                    yield return Capture("shot_" + (++idx).ToString("00") + "_editor_preview_b");
                    Debug.Log("[LumenLeap] previewProbe B " + _editor.DevPreviewProbe());
                    _editor.DevStopPreviewForQA();
                    yield return new WaitForSecondsRealtime(0.15f);
                }
                EnterMenu();
                yield return new WaitForSecondsRealtime(0.5f);
                OpenSettings();
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_settings");
                CloseOverlay();
                yield return new WaitForSecondsRealtime(0.3f);
                OpenSongSelect();
                yield return new WaitForSecondsRealtime(0.5f);
                int bestBefore = SaveSystem.GetBest(SelectedChart.id).score;
                AutoplaySelected();                        // validates/stores the route, runs the 3s loading, then StartGame(autoplay=true)
                float lw = 0f;
                while (State == AppState.Loading && lw < 6f) { lw += 0.05f; yield return new WaitForSecondsRealtime(0.05f); }
                Debug.Log("[LumenLeap] shots autoplayQA loadingDone state=" + State + " isAutoplay=" + (Runner != null && Runner.IsAutoplay));
                Debug.Log("[LumenLeap] shots bestBefore=" + bestBefore);
            }
            if (State == AppState.Playing)
            {
                yield return new WaitForSecondsRealtime(0.35f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_countdown");
                yield return new WaitForSecondsRealtime(4.0f - 0.35f + 0.5f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_hold");
                yield return new WaitForSecondsRealtime(3.5f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_gameplay_a");
                yield return new WaitForSecondsRealtime(13.0f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_gameplay_b");
                float waited = 0f;
                while (State == AppState.Playing && waited < 120f) { waited += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Capture("shot_" + (++idx).ToString("00") + "_result");
                int bestAfter = SaveSystem.GetBest(SelectedChart.id).score;
                Debug.Log("[LumenLeap] shots autoplayQA bestAfter=" + bestAfter + " isAutoplay=" + (Runner != null && Runner.IsAutoplay) + " state=" + State);
            }
            Debug.Log("[LumenLeap] auto shots complete");
            yield return new WaitForSecondsRealtime(0.8f);
            Application.Quit();
        }
    }
}
