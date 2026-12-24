using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LumenLeap
{
    /// <summary>Builds and presents every screen outside gameplay (menu, song select, modals).</summary>
    public partial class GameUi
    {
        private GameApp _app;
        private RectTransform _canvasRoot, _screenRoot, _overlayRoot, _hudHolder;
        private HudUi _hud = new HudUi();
        private int _songPage;
        private int _songSortMode = 0;
        private bool _songSortDesc = false;
        private bool _songSortMenuOpen;
        private RectTransform _songSortMenuRoot;
        private Text _songSortModeLabel, _songSortArrowLabel;
        private float _songScroll = 0f;
        private float _songScrollTarget = 0f;
        private float _songMaxScroll = 0f;
        private RectTransform _songListContent;
        private Text _songScrollLabel;
        private Text _songNotice;
        private List<SongGroupView> _songGroupsView;
        private RectTransform _chartLibContent;
        private float _chartLibScroll, _chartLibMaxScroll;
        private Text _chartLibInfo;
        // ---- ~3s loading animation between song select and gameplay ----
        private RectTransform _loadingFill, _loadingSpin;
        private CanvasGroup _loadingGroup;
        private Text _loadingPct;
        private float _loadingBarWidth = 760f;
        private ResultRevealAnimator _resultAnimator;
        private ResultExitAnimator _resultExitAnimator;
        private bool _resultWasFailed;
        private const int SongPerPage = 3;
        private int _rebindSlot = -1; // 0..3 while waiting for a new movement key
        public bool IsRebinding => _rebindSlot >= 0;

        // ---- offset calibration test (offset slider helper) ----
        private bool _offsetTestActive;
        private int _offsetStage; // 0 = intro/message, 2 = result
        private int _offsetMeasuredMs;
        private int _offsetRecommendMs;
        private string _offsetMessage = "";
        public bool IsOffsetTestOpen => _offsetTestActive;

        public HudUi Hud => _hud;
        public RectTransform CanvasRoot => _canvasRoot;
        public RectTransform ScreenRoot => _screenRoot;
        public RectTransform OverlayRoot => _overlayRoot;

        public void Initialize(GameApp app)
        {
            _app = app;
            var cgo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasRoot = (RectTransform)cgo.transform;
            var canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _screenRoot = UiKit.Stretch(_canvasRoot, "Screens");
            _hudHolder = UiKit.Stretch(_canvasRoot, "HudHolder");
            _overlayRoot = UiKit.Stretch(_canvasRoot, "Overlays");
            _hud.Build(_hudHolder);

            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                UnityEngine.Object.DontDestroyOnLoad(es);
            }
        }

        public void ClearScreen()
        {
            UiKit.DestroyChildren(_screenRoot);
        }

        public void ClearOverlay()
        {
            _editChartPromptOpen = false;
            _editPromptChart = null;
            UiKit.DestroyChildren(_overlayRoot);
        }

        public void HideHud() { _hud.Hide(); }
        public void ShowHud(ChartData chart) { _hud.Show(chart); }
        public HudUi GetHud() { return _hud; }

        // ==================================================================
        // Main menu
        // ==================================================================

        public void ShowMainMenu(ChartData chart, BestRecord best)
        {
            ClearScreen();
            ClearOverlay();
            _songSortMenuOpen = false;
            _hud.Hide();
            var root = UiKit.Stretch(_screenRoot, "MainMenu");

            var shade = UiKit.TL(root, "LeftShade", 0, 0, 768, 1080);
            UiKit.AddImage(shade, new Color(0.018f, 0.028f, 0.085f, 0.86f), false, false);
            var shade2 = UiKit.TL(root, "ShadeEdge", 768, 0, 160, 1080);
            UiKit.AddImage(shade2, new Color(0.018f, 0.028f, 0.085f, 0.32f), false, false);
            var edge = UiKit.TL(root, "EdgeLine", 768, 0, 2, 1080);
            UiKit.AddImage(edge, new Color(0.29f, 0.76f, 1f, 0.42f), false, false);

            var logo = UiKit.TL(root, "Logo", 48, 18, 720, 302);
            UiKit.AddImage(logo, Color.white, false, false, ArtLib.Spr("logo"));

            // v25: align the tag + button stack with the visible 420px-wide wordmark (x194..622).
            UiKit.LabelTL(root, "BuildTag", "ORIGINAL RHYTHM RUNNER   /   v1.0", 194, 337, 560, 28, 18, Palette.Cyan,
                TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);

            // v31: enlarge the buttons symmetrically around x=408 (same center line as the wordmark), keep the v24
            // vertical centering; hover-scaling is disabled so hovering one button never breaks the shared edges.
            var playButton = UiKit.MakeButton(root, "PlayButton", "选曲 / 开始演奏   ▶", 0, 1, 0, 1, 148, -560, 520, 96,
                () => _app.OpenSongSelect(), BtnStyle.Primary, 35);
            var tutorialButton = UiKit.MakeButton(root, "TutorialButton", "新手教程", 0, 1, 0, 1, 148, -662, 252, 76,
                () => _app.OpenTutorial(), BtnStyle.Secondary, 29);
            var labButton = UiKit.MakeButton(root, "LabButton", "制谱工坊", 0, 1, 0, 1, 416, -662, 252, 76,
                () => _app.OpenChartLibrary(), BtnStyle.Secondary, 29);
            // v22: 玩法说明内置在新手教程里，主菜单不再单独放入口；设置占满这一行。
            var settingsButton = UiKit.MakeButton(root, "SettingsButton", "设置", 0, 1, 0, 1, 148, -744, 520, 72,
                () => _app.OpenSettings(), BtnStyle.Ghost, 28);
            var quitButton = UiKit.MakeButton(root, "QuitButton", "退出游戏", 0, 1, 0, 1, 148, -822, 520, 62,
                () => _app.QuitGame(), BtnStyle.Ghost, 24);
            foreach (var menuButton in new[] { playButton, tutorialButton, labButton, settingsButton, quitButton })
            {
                var menuFx = menuButton != null ? menuButton.GetComponent<UiButtonFx>() : null;
                if (menuFx != null) menuFx.hoverScale = false;
            }

            // v23: the bottom-left "当前曲目 / NOW SELECTED" card is intentionally not shown on the main menu.
            // Song selection starts from the big "选曲 / 开始演奏" button above; the song-select screen shows details.

            // hero caption on the right side, over the 3D scene's lower-right corner
            var heroTag = UiKit.Rect(root, "HeroTag", 1f, 0f, 1f, 0f, -58, 38, 390, 64);
            var heroBg = UiKit.Round(heroTag, new Color(0.03f, 0.05f, 0.13f, 0.72f), true);
            UiKit.AddOutline(heroTag, new Color(0.3f, 0.4f, 0.7f, 0.55f));
            var dotB = UiKit.Center(heroTag, "dotB", -170, 0, 14, 14);
            UiKit.AddImage(dotB, Palette.Cyan, false, false, ArtLib.Circle);
            var dotR = UiKit.Center(heroTag, "dotR", -150, 0, 14, 14);
            UiKit.AddImage(dotR, Palette.Red, false, false, ArtLib.Circle);
            UiKit.LabelAt(heroTag, "TagText", HeroSkinLabel() + "  点击更换皮肤 ▸", 0.5f, 0.5f, 0.5f, 0.5f, 8, 0, 350, 44, 21, Palette.Text, TextAnchor.MiddleCenter);
            var heroBtn = heroTag.gameObject.AddComponent<Button>();
            heroBtn.targetGraphic = heroBg;
            heroBtn.transition = Selectable.Transition.None;
            heroBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            heroBtn.onClick.AddListener(() => _app.OpenSkinPicker());
            var heroFx = heroTag.gameObject.AddComponent<UiButtonFx>();
            heroFx.Bind(heroBtn, heroBg, new Color(0.03f, 0.05f, 0.13f, 0.72f));
            UiKit.LabelBR(root, "FooterTip", "鼠标左键 / 右键挥刃  ·  键盘横移（设置可改键位）", 62, 12, 700, 24, 17, Palette.Dim, TextAnchor.MiddleRight);
        }

        // ==================================================================
        // Song select
        // ==================================================================

        private class SongGroupView
        {
            public string id;
            public string title;
            public string artist;
            public string jacket;
            public int order;
            public float maxDiff;
            public List<ChartData> charts = new List<ChartData>();
        }

        private List<SongGroupView> BuildSongGroups(List<ChartData> charts)
        {
            var map = new Dictionary<string, SongGroupView>();
            var list = new List<SongGroupView>();
            if (charts != null)
            {
                for (int i = 0; i < charts.Count; i++)
                {
                    var c = charts[i];
                    if (c == null) continue;
                    string gid = string.IsNullOrEmpty(c.songId) ? c.id : c.songId;
                    SongGroupView g;
                    if (!map.TryGetValue(gid, out g))
                    {
                        g = new SongGroupView { id = gid, title = c.title, artist = c.artist, jacket = c.jacket, order = c.songOrder };
                        map[gid] = g; list.Add(g);
                    }
                    if (string.IsNullOrEmpty(g.jacket) && !string.IsNullOrEmpty(c.jacket)) g.jacket = c.jacket;
                    g.charts.Add(c);
                }
            }
            for (int i = 0; i < list.Count; i++)
            {
                var g = list[i];
                g.charts.Sort((a, b) => a.difficultyValue.CompareTo(b.difficultyValue));
                g.maxDiff = 0f;
                for (int j = 0; j < g.charts.Count; j++) g.maxDiff = Mathf.Max(g.maxDiff, g.charts[j].difficultyValue);
            }
            int mode = _songSortMode;
            bool desc = _songSortDesc;
            list.Sort((a, b) =>
            {
                int r;
                if (mode == 1) r = a.maxDiff.CompareTo(b.maxDiff);
                else if (mode == 2) r = string.Compare(a.title, b.title, StringComparison.Ordinal);
                else r = a.order.CompareTo(b.order);
                if (r == 0) r = string.CompareOrdinal(a.title, b.title);
                if (r == 0) r = string.CompareOrdinal(a.id, b.id);
                return desc ? -r : r;
            });
            return list;
        }

        public void ResetSongSelectPage(ChartData selected)
        {
            _songScroll = 0f;
        }

        /// <summary>Wheel up/down switches the selected song; selected song stays vertically centred in the left pane.</summary>
        public void ScrollSongList(float delta)
        {
            if (Mathf.Abs(delta) < 0.01f) return;
            StepSongSelection(delta < 0f ? -1 : 1);
        }

        private int CurrentSongGroupIndex()
        {
            if (_songGroupsView == null || _app == null || _app.SelectedChart == null) return -1;
            for (int i = 0; i < _songGroupsView.Count; i++)
                for (int j = 0; j < _songGroupsView[i].charts.Count; j++)
                    if (_songGroupsView[i].charts[j].id == _app.SelectedChart.id) return i;
            return -1;
        }

        private void StepSongSelection(int dir)
        {
            if (_songGroupsView == null || _songGroupsView.Count == 0) return;
            int idx = CurrentSongGroupIndex();
            if (idx < 0) idx = 0;
            int next = Mathf.Clamp(idx + dir, 0, _songGroupsView.Count - 1);
            if (next == idx) return;
            _app.SelectChart(PickChartPreservingDifficulty(_songGroupsView[next].charts, _app.SelectedChart));
        }

        public void SelectSongAtEdge(bool toTop)
        {
            if (_songGroupsView == null || _songGroupsView.Count == 0) return;
            int target = toTop ? 0 : _songGroupsView.Count - 1;
            if (target == CurrentSongGroupIndex()) return;
            _app.SelectChart(PickChartPreservingDifficulty(_songGroupsView[target].charts, _app.SelectedChart));
        }

        /// <summary>Smoothly slides the selected card to the vertical centre of the left pane.</summary>
        public void UpdateSongScroll(float dt)
        {
            if (_songListContent == null) return;
            if (Mathf.Abs(_songScrollTarget - _songScroll) < 0.05f) return;
            _songScroll = Mathf.Lerp(_songScroll, _songScrollTarget, 1f - Mathf.Exp(-dt * 13f));
            if (Mathf.Abs(_songScrollTarget - _songScroll) < 0.35f) _songScroll = _songScrollTarget;
            _songListContent.anchoredPosition = new Vector2(0f, _songScroll);
        }

        private void SetSongSortMode(int mode)
        {
            _songSortMode = Mathf.Clamp(mode, 0, 2);
            _songSortDesc = false;
            _songSortMenuOpen = false;
            ShowSongSelect(SaveSystem.LoadAllCharts(), _app.SelectedChart);
        }

        private void ToggleSongSortDir()
        {
            _songSortDesc = !_songSortDesc;
            _songSortMenuOpen = false;
            ShowSongSelect(SaveSystem.LoadAllCharts(), _app.SelectedChart);
        }

        public void DevV44SortMenu(bool open)
        {
            if (_songSortMenuRoot == null) return;
            _songSortMenuOpen = open;
            _songSortMenuRoot.gameObject.SetActive(open);
            RefreshSongSortControls();
        }
        public void DevV44PickSort(int mode) { SetSongSortMode(mode); }
        public void DevV44ToggleSortDir() { ToggleSongSortDir(); }
        public string DevV44SortProbe()
        {
            return "mode=" + _songSortMode + " desc=" + _songSortDesc + " menu=" + _songSortMenuOpen + " descText=" + SongSortModeName(_songSortMode);
        }

        private static string SongSortModeName(int mode)
        {
            return mode == 1 ? "按难度" : mode == 2 ? "按曲名" : "默认顺序";
        }

        private void RefreshSongSortControls()
        {
            if (_songSortModeLabel != null)
                _songSortModeLabel.text = "排序依据：" + SongSortModeName(_songSortMode) + (_songSortMenuOpen ? "  ▴" : "  ▾");
            if (_songSortArrowLabel != null)
            {
                // v45: a single arrow reflects the current direction; clicking the same button toggles it.
                _songSortArrowLabel.text = _songSortDesc ? "<color=#3EDCFF>↓</color>" : "<color=#3EDCFF>↑</color>";
            }
        }

        private void ToggleSongSortMenu()
        {
            if (_songSortMenuRoot == null) return;
            _songSortMenuOpen = !_songSortMenuOpen;
            _songSortMenuRoot.gameObject.SetActive(_songSortMenuOpen);
            RefreshSongSortControls();
        }

        private void CloseSongSortMenu()
        {
            if (!_songSortMenuOpen) return;
            _songSortMenuOpen = false;
            if (_songSortMenuRoot != null) _songSortMenuRoot.gameObject.SetActive(false);
            RefreshSongSortControls();
        }

        private void BuildSongSortMenu(RectTransform root)
        {
            _songSortMenuRoot = UiKit.TL(root, "SortMenuRoot", 0, 0, 1920, 1080);
            // Click outside the menu (below the header controls) to close it.
            var dismiss = UiKit.TL(_songSortMenuRoot, "SortDismiss", 0, 80, 1920, 1000);
            UiKit.AddImage(dismiss, new Color(0f, 0f, 0f, 0.001f), false, true);
            var db = dismiss.gameObject.AddComponent<Button>();
            db.transition = Selectable.Transition.None;
            db.onClick.AddListener(CloseSongSortMenu);
            var panel = UiKit.TL(_songSortMenuRoot, "SortMenu", 384, 78, 222, 164);
            UiKit.Round(panel, new Color(0.024f, 0.036f, 0.092f, 0.995f), true);
            UiKit.AddOutline(panel, new Color(0.24f, 0.60f, 0.86f, 0.95f));
            string[] labels = { "默认顺序", "按难度", "按曲名" };
            for (int i = 0; i < labels.Length; i++)
            {
                int mode = i;
                string lbl = (i == _songSortMode ? "✓  " : "       ") + labels[i];
                UiKit.MakeButton(panel, "SortOption" + i, lbl, 0, 1, 0, 1, 8, -(8 + i * 50), 206, 44,
                    () => SetSongSortMode(mode), i == _songSortMode ? BtnStyle.Cyan : BtnStyle.Ghost, 18);
            }
            _songSortMenuRoot.gameObject.SetActive(_songSortMenuOpen);
            RefreshSongSortControls();
        }
        private static ChartData DefaultChartForGroup(SongGroupView g)
        {
            return PickChartPreservingDifficulty(g.charts, null);
        }

        /// <summary>v8: switching songs keeps the chosen difficulty. The only automatic change is
        /// Max -> High when the target song has no Max chart.</summary>
        public static ChartData PickChartPreservingDifficulty(List<ChartData> groupCharts, ChartData current)
        {
            if (groupCharts == null || groupCharts.Count == 0) return null;
            if (current != null)
            {
                string key = current.difficultyKey ?? "";
                for (int i = 0; i < groupCharts.Count; i++)
                    if (string.Equals(groupCharts[i].difficultyKey, key, StringComparison.OrdinalIgnoreCase)) return groupCharts[i];
                if (string.Equals(key, "max", StringComparison.OrdinalIgnoreCase))
                {
                    for (int i = 0; i < groupCharts.Count; i++)
                        if (string.Equals(groupCharts[i].difficultyKey, "high", StringComparison.OrdinalIgnoreCase)) return groupCharts[i];
                }
            }
            // first entry / unknown custom difficulty: preserve the old High preference
            ChartData fallback = groupCharts[groupCharts.Count - 1];
            for (int i = 0; i < groupCharts.Count; i++)
                if (string.Equals(groupCharts[i].difficultyKey, "high", StringComparison.OrdinalIgnoreCase)) return groupCharts[i];
            return fallback;
        }

        /// <summary>v44: stable difficulty colours — Off steel, Low green, High hot pink, Max amber.</summary>
        public static Color DifficultyColor(ChartData chart)
        {
            if (chart == null) return Palette.Cyan;
            string k = ((chart.difficultyKey ?? "") + " " + (chart.difficulty ?? "")).ToLowerInvariant();
            if (k.Contains("off") || k.Contains("关闭") || k.Contains("休闲")) return Palette.H("#93A6CB");
            if (k.Contains("low") || k.Contains("简单") || k.Contains("初")) return Palette.Green;
            if (k.Contains("high") || k.Contains("困难") || k.Contains("进阶")) return Palette.HotPink;
            if (k.Contains("max") || k.Contains("极难") || k.Contains("极限")) return Palette.H("#FFB454");
            // Custom difficulty names get their own deterministic palette, disjoint from the four built-in families.
            var fallbacks = new[] { Palette.Cyan, Palette.Violet, Palette.Blue, Palette.H("#C6E35C"), Palette.H("#FF8B5E"), Palette.H("#E6EEFF") };
            int hash = 0; for (int i = 0; i < k.Length; i++) hash = (hash * 31 + k[i]) & 0x7fffffff;
            return fallbacks[hash % fallbacks.Length];
        }

        // ==================================================================
        // Loading animation: song select -> ~3s presentation -> gameplay
        // ==================================================================

        public void ShowLoading(ChartData chart)
        {
            if (chart == null) return;
            ClearScreen();
            ClearOverlay();
            _hud.Hide();
            var root = UiKit.Stretch(_screenRoot, "LoadingScreen");
            _loadingGroup = root.gameObject.AddComponent<CanvasGroup>();
            _loadingGroup.alpha = 0f;
            UiKit.AddImage(root, new Color(0.009f, 0.014f, 0.04f, 1f), false, true);
            Color accent = GameConstants.Hex(chart.colorHex);
            var halo = UiKit.Center(root, "LoadHalo", 0, 40, 760, 760);
            var haloImg = UiKit.AddImage(halo, new Color(accent.r, accent.g, accent.b, 0.22f), false, false, ArtLib.Spr("glow_soft"));
            haloImg.preserveAspect = true;
            var ring = UiKit.Center(root, "LoadRing", 0, 40, 470, 470);
            UiKit.AddImage(ring, new Color(accent.r, accent.g, accent.b, 0.38f), false, false, ArtLib.CircleOutline);
            _loadingSpin = UiKit.Center(root, "LoadSpinner", 0, 40, 470, 470);
            var dotGlow = UiKit.Center(_loadingSpin, "DotGlow", 0, 196, 76, 76);
            UiKit.AddImage(dotGlow, new Color(accent.r, accent.g, accent.b, 0.80f), false, false, ArtLib.Spr("glow_soft"));
            var dot = UiKit.Center(_loadingSpin, "Dot", 0, 196, 24, 24);
            UiKit.AddImage(dot, Color.white, false, false, ArtLib.Circle);
            var cover = UiKit.Center(root, "LoadCover", 0, 40, 320, 320);
            var cimg = UiKit.AddRoundedCover(cover, ArtLib.Spr(string.IsNullOrEmpty(chart.jacket) ? "logo" : chart.jacket), 18f);
            UiKit.AddOuterOutline(cover, new Color(accent.r, accent.g, accent.b, 0.85f), 9f);

            UiKit.LabelCenter(root, "LoadOverline", "N O W   L O A D I N G   /   光 轨 准 备 中", 0, -222, 1200, 30, 19, accent,
                TextAnchor.MiddleCenter, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.LabelCenter(root, "LoadTitle", chart.title, 0, -278, 1280, 66, 52, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.LabelCenter(root, "LoadMeta", chart.subtitle + "   ·   " + chart.difficulty + " " + chart.difficultyValue.ToString("0.0") + "   ·   " + Mathf.RoundToInt(chart.bpm) + " BPM",
                0, -338, 1280, 30, 21, Palette.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, false, ArtLib.FontNum);
            var bar = UiKit.Center(root, "LoadBar", 0, -388, 760, 12);
            UiKit.Round(bar, new Color(accent.r * 0.22f, accent.g * 0.22f, accent.b * 0.22f, 0.95f), false);
            UiKit.AddOutline(bar, new Color(accent.r, accent.g, accent.b, 0.5f));
            _loadingFill = UiKit.Rect(bar, "Fill", 0f, 0.5f, 0f, 0.5f, 0f, 0f, 0f, 8f);
            UiKit.Round(_loadingFill, accent, false);
            _loadingBarWidth = 760f;
            _loadingPct = UiKit.LabelCenter(root, "LoadPct", "0%", 0, -416, 300, 34, 25, accent, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.LabelCenter(root, "LoadHint", "正在校准节拍与光轨……马上出发", 0, -456, 900, 28, 19, Palette.Dim);
        }

        public void UpdateLoading(float t01, ChartData chart = null)
        {
            float p = Mathf.Clamp01(t01);
            if (_loadingGroup != null)
                _loadingGroup.alpha = Mathf.Clamp01(p / 0.14f) * Mathf.Clamp01((1f - p) / 0.10f);
            if (_loadingFill != null) _loadingFill.sizeDelta = new Vector2(_loadingBarWidth * p, 8f);
            if (_loadingPct != null) _loadingPct.text = Mathf.RoundToInt(p * 100f) + "%";
            if (_loadingSpin != null) _loadingSpin.localRotation = Quaternion.Euler(0f, 0f, -p * 540f);
        }

        // ==================================================================
        // v9: chart library — all charts first, pick one to edit, or create new
        // ==================================================================

        public void ShowChartLibrary(List<ChartData> charts)
        {
            ClearScreen();
            ClearOverlay();
            _hud.Hide();
            if (charts == null) charts = new List<ChartData>();
            var root = UiKit.Stretch(_screenRoot, "ChartLibrary");
            UiKit.AddImage(UiKit.Stretch(root, "Dim"), new Color(0.014f, 0.022f, 0.06f, 0.975f), false, true);
            UiKit.AddImage(UiKit.TL(root, "TopAccent", 0, 0, 1920, 7), Palette.Cyan, false, false);
            UiKit.LabelTL(root, "LibTitle", "制谱工坊 · 谱面库", 64, 14, 700, 58, 48, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(root, "LibSub", "C H A R T   L I B R A R Y   /   选择一张谱面开始编辑，或新建谱面（可导入歌曲与曲绘）", 68, 78, 1000, 30, 19, Palette.Cyan,
                TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.LabelTL(root, "LibCount", "共 " + charts.Count + " 张谱面 · 内置谱面编辑并保存后会存为你的自定义版本", 68, 112, 1200, 26, 17, Palette.Muted);
            UiKit.MakeButton(root, "LibNew", "＋ 新建谱面", 1, 1, 1, 1, -70, -28, 250, 62, () => _app.NewChartFromLibrary(), BtnStyle.Primary, 25);
            UiKit.MakeButton(root, "LibImport", "导入谱面包 .llchart", 1, 1, 1, 1, -336, -28, 234, 62, () => _app.ImportChartPackageFromDialog(), BtnStyle.Cyan, 20);
            UiKit.MakeButton(root, "LibBack", "‹ 返回主菜单", 1, 1, 1, 1, -582, -34, 230, 50, () => _app.CloseChartLibrary(), BtnStyle.Ghost, 21);

            const float viewX = 56f, viewY = 150f, viewW = 1808f, viewH = 772f, rowH = 70f;
            var view = UiKit.TL(root, "LibViewport", viewX, viewY, viewW, viewH);
            view.gameObject.AddComponent<RectMask2D>();
            var content = UiKit.TL(view, "LibContent", 0f, 0f, viewW, Mathf.Max(viewH, charts.Count * rowH));
            _chartLibContent = content;
            _chartLibScroll = 0f;
            _chartLibMaxScroll = Mathf.Max(0f, charts.Count * rowH - viewH);
            for (int i = 0; i < charts.Count; i++)
            {
                var c = charts[i];
                if (c == null) continue;
                Color accent = GameConstants.Hex(string.IsNullOrEmpty(c.colorHex) ? "#3EDCFF" : c.colorHex);
                var row = UiKit.TL(content, "LibRow_" + i, 4f, i * rowH + 4f, viewW - 20f, 62f);
                var rowBg = UiKit.Round(row, new Color(0.043f, 0.067f, 0.155f, 0.98f), true);
                UiKit.AddOutline(row, new Color(accent.r * 0.55f, accent.g * 0.55f, accent.b * 0.55f, 0.72f));
                UiKit.LabelTL(row, "Idx", (i + 1).ToString("00"), 18, 14, 44, 32, 20, Palette.Dim, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
                var tt = UiKit.LabelTL(row, "Title", c.title, 72, 4, 520, 30, 24, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                tt.resizeTextForBestFit = true; tt.resizeTextMinSize = 16; tt.resizeTextMaxSize = 24;
                UiKit.LabelTL(row, "Sub", string.IsNullOrEmpty(c.subtitle) ? "ORIGINAL TRACK" : c.subtitle, 72, 34, 520, 18, 12, accent, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
                UiKit.LabelTL(row, "Diff", c.difficulty + "  " + c.difficultyValue.ToString("0.0"), 620, 13, 150, 36, 23, accent, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
                UiKit.LabelTL(row, "Bpm", Mathf.RoundToInt(c.bpm) + " BPM", 790, 14, 140, 34, 22, Palette.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            int nn = (c.notes != null ? c.notes.Length : 0) + (c.holds != null ? c.holds.Length : 0) +
                     (c.yellowNotes != null ? c.yellowNotes.Length : 0);
                UiKit.LabelTL(row, "Stats", "光块 " + nn + "  ·  跳板 " + (c.pads != null ? c.pads.Length : 0) + "  ·  " + c.LaneCount + " 列", 950, 14, 340, 34, 20, Palette.Muted);
                UiKit.LabelTL(row, "Origin", c.isBuiltIn ? "内置谱面" : "自定义谱面", 1310, 14, 170, 34, 20, c.isBuiltIn ? Palette.Dim : Palette.Gold);
                UiKit.LabelTR(row, "EditTag", "编辑  ▸", 24, 14, 170, 34, 23, accent, TextAnchor.MiddleRight, FontStyle.Bold);
                var btn = row.gameObject.AddComponent<Button>();
                btn.targetGraphic = rowBg;
                btn.transition = Selectable.Transition.None;
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                ChartData picked = c;
                btn.onClick.AddListener(() => _app.EditChartFromLibrary(picked));
                var fx = row.gameObject.AddComponent<UiButtonFx>();
                fx.Bind(btn, rowBg, new Color(0.043f, 0.067f, 0.155f, 0.98f));
            }
            _chartLibInfo = UiKit.LabelTL(root, "LibHint", "滚轮浏览全部谱面 · 点击整行选择并编辑 · 「新建谱面」会打开一个空白谱面", 64, 936, 1000, 28, 18, Palette.Dim);
            UiKit.LabelTL(root, "LibScrollNote", "滚动位置 0 / " + Mathf.RoundToInt(_chartLibMaxScroll) + " px", 1200, 936, 700, 28, 17, Palette.Dim, TextAnchor.MiddleRight, FontStyle.Normal, false, ArtLib.FontNum);
        }

        public void ScrollChartLibrary(float delta)
        {
            if (_chartLibContent == null) return;
            float next = Mathf.Clamp(_chartLibScroll + delta, 0f, _chartLibMaxScroll);
            if (Mathf.Abs(next - _chartLibScroll) < 0.01f) return;
            _chartLibScroll = next;
            _chartLibContent.anchoredPosition = new Vector2(0f, _chartLibScroll);
        }

        public void SetChartLibraryInfo(string message, Color color)
        {
            if (_chartLibInfo == null) return;
            _chartLibInfo.text = message ?? "";
            _chartLibInfo.color = color;
        }

        public void ShowSongSelect(List<ChartData> charts, ChartData selected)
        {
            ClearScreen();
            ClearOverlay();
            _hud.Hide();
            if (charts == null) charts = new List<ChartData>();
            if (selected == null) selected = charts.Count > 0 ? charts[0] : null;
            if (selected == null) return;
            var groups = BuildSongGroups(charts);
            _songGroupsView = groups;

            var root = UiKit.Stretch(_screenRoot, "SongSelect");
            var dim = UiKit.Stretch(root, "Dim");
            UiKit.AddImage(dim, new Color(0.018f, 0.027f, 0.078f, 0.92f), false, true);

            UiKit.LabelTL(root, "Title", "选择曲目", 62, 22, 320, 72, 56, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(root, "Sub", "S E L E C T   T R A C K   ·   C H O O S E   Y O U R   R I D E", 66, 92, 700, 28, 18, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.LabelTL(root, "Desc", groups.Count + " 首曲目", 66, 130, 820, 26, 19, Palette.Muted);

            // ---- v44: one sort-basis dropdown + one direction toggle (both arrows shown, active one bright)) ----
            var sortByBtn = UiKit.MakeButton(root, "SortBy", "", 0, 1, 0, 1, 384, -30, 222, 40, ToggleSongSortMenu, BtnStyle.Secondary, 18);
            _songSortModeLabel = sortByBtn != null && sortByBtn.transform.Find("Label") != null ? sortByBtn.transform.Find("Label").GetComponent<Text>() : null;
            var sortDirBtn = UiKit.MakeButton(root, "SortDir", "", 0, 1, 0, 1, 616, -30, 94, 40, ToggleSongSortDir, BtnStyle.Secondary, 22);
            _songSortArrowLabel = sortDirBtn != null && sortDirBtn.transform.Find("Label") != null ? sortDirBtn.transform.Find("Label").GetComponent<Text>() : null;
            RefreshSongSortControls();

            // ---- top "回到顶部" button above the list ----
            UiKit.MakeButton(root, "ScrollToTop", "▲ 回到顶部", 0, 1, 0, 1, 56, -162, 160, 34,
                () => SelectSongAtEdge(true), BtnStyle.Ghost, 17);

            // ---- left half: full-height scrollable list (mouse wheel anywhere over the left half) ----
            const float viewX = 56f, viewY = 226f, viewW = 848f, viewH = 628f;   // centre y = 540 (screen middle)
            var viewport = UiKit.TL(root, "SongListViewport", viewX, viewY, viewW, viewH);
            viewport.gameObject.AddComponent<RectMask2D>();
            var viewBg = UiKit.Stretch(viewport, "ListBg");
            UiKit.AddImage(viewBg, new Color(0.02f, 0.035f, 0.09f, 0.7f), false, false);
            const float rowH = 260f, rowInner = 240f;
            float padY = viewH * 0.5f - rowInner * 0.5f;   // first/last card can also sit at the vertical centre
            float contentH = Mathf.Max(viewH, padY * 2f + Mathf.Max(0, groups.Count - 1) * rowH + rowInner);
            _songMaxScroll = Mathf.Max(0f, contentH - viewH);
            _songScroll = Mathf.Clamp(_songScroll, 0f, _songMaxScroll);
            var content = UiKit.TL(viewport, "SongListContent", 0f, 0f, viewW, contentH);
            _songListContent = content;
            content.anchoredPosition = new Vector2(0f, _songScroll);
            int selGroup = -1;
            for (int gi = 0; gi < groups.Count; gi++)
                for (int ci = 0; ci < groups[gi].charts.Count; ci++)
                    if (groups[gi].charts[ci].id == selected.id) selGroup = gi;
            _songScrollTarget = selGroup >= 0 ? Mathf.Clamp(selGroup * rowH, 0f, _songMaxScroll) : 0f;

            for (int gi = 0; gi < groups.Count; gi++)
            {
                var g = groups[gi];
                var gsel = gi == selGroup;
                ChartData any = DefaultChartForGroup(g);
                ChartData rowPick = gsel ? selected : PickChartPreservingDifficulty(g.charts, selected);
                Color accent = DifficultyColor(rowPick != null ? rowPick : any);
                var row = UiKit.TL(content, "SongRow_" + gi, 0f, padY + gi * rowH, viewW, rowInner);
                Color rowFill = gsel ? new Color(0.075f, 0.11f, 0.25f, 0.98f) : new Color(0.045f, 0.07f, 0.16f, 0.94f);
                var rowBg = UiKit.Round(row, rowFill, true);
                UiKit.AddOutline(row, gsel ? accent : new Color(accent.r * 0.55f, accent.g * 0.55f, accent.b * 0.55f, 0.72f));
                if (gsel)
                {
                    var stripe = UiKit.TL(row, "SelStripe", 0f, 26f, 5f, rowInner - 52f);
                    UiKit.Round(stripe, accent, false);
                }
                // jacket thumbnail
                var thumb = UiKit.TL(row, "Thumb", 24f, 42f, 150f, 150f);
                string jname = string.IsNullOrEmpty(g.jacket) ? "logo" : g.jacket;
                var thumbImg = UiKit.AddRoundedCover(thumb, ArtLib.Spr(jname), 24f);
                UiKit.AddOuterOutline(thumb, new Color(accent.r, accent.g, accent.b, 0.65f), 7f);
                // title / artist / meta
                var ttl = UiKit.LabelTL(row, "Title", g.title, 194f, 22f, 580f, 56f, 44, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                ttl.resizeTextForBestFit = true; ttl.resizeTextMinSize = 26; ttl.resizeTextMaxSize = 44;
                UiKit.LabelTL(row, "Sub", (string.IsNullOrEmpty(any.subtitle) ? "ORIGINAL TRACK" : any.subtitle) + "  ·  " + any.artist, 196f, 78f, 600f, 28f, 19, accent,
                    TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
                UiKit.LabelTL(row, "Bpm", Mathf.RoundToInt(any.bpm) + " BPM   ·   " + Mathf.RoundToInt(any.lengthBeats * 60f / any.bpm) + " 秒", 196f, 110f, 360f, 24f, 17, Palette.Muted);
                int chipCount = g.charts.Count;
                int chipCols = chipCount <= 4 ? Mathf.Max(1, chipCount) : Mathf.Min(6, Mathf.CeilToInt(chipCount / 2f));
                float chipWidth = (viewW - 196f - 16f - (chipCols - 1) * 10f) / Mathf.Max(1, chipCols);
                for (int di = 0; di < chipCount; di++)
                {
                    var dc = g.charts[di];
                    bool dsel = dc.id == selected.id;
                    int chipRow = di / chipCols, chipCol = di % chipCols;
                    float chipFont = chipRow > 0 ? 21f : 24f;
                    var chip = UiKit.LabelTL(row, "DiffChip" + di, dc.difficulty + " " + dc.difficultyValue.ToString("0.0"),
                        196f + chipCol * (chipWidth + 10f), 158f + chipRow * 32f, chipWidth, 30f, chipFont,
                        dsel ? accent : Palette.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
                    chip.resizeTextForBestFit = true; chip.resizeTextMinSize = 11; chip.resizeTextMaxSize = Mathf.RoundToInt(chipFont);
                    chip.horizontalOverflow = HorizontalWrapMode.Wrap; chip.verticalOverflow = VerticalWrapMode.Truncate;
                }
                var btn = row.gameObject.AddComponent<Button>();
                btn.targetGraphic = rowBg;
                btn.transition = Selectable.Transition.None;
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                ChartData picked = gsel ? selected : PickChartPreservingDifficulty(g.charts, selected);
                btn.onClick.AddListener(() => _app.SelectChart(picked));
                var fx = row.gameObject.AddComponent<UiButtonFx>();
                fx.Bind(btn, rowBg, rowFill);
            }

            // ---- bottom "回到底部" button under the list ----
            UiKit.MakeButton(root, "ScrollToBottom", "▼ 回到底部", 0, 1, 0, 1, 56, -862, 160, 34,
                () => SelectSongAtEdge(false), BtnStyle.Ghost, 17);
            _songScrollLabel = UiKit.LabelTL(root, "ScrollHint", "滚轮上/下切换曲目 · 选中曲目始终居中 · 也可点击相邻曲目或上/下按钮", 232, 862, 660, 30, 16, Palette.Dim);

            // ---- right: selected chart detail / jacket ----
            Color selAccent = DifficultyColor(selected);
            var detailBg = UiKit.TL(root, "DetailBackplate", 922f, 132f, 952f, 620f);
            UiKit.Round(detailBg, new Color(0.024f, 0.038f, 0.092f, 0.90f), false);
            UiKit.AddOutline(detailBg, new Color(selAccent.r, selAccent.g, selAccent.b, 0.75f));
            UiKit.LabelTL(root, "CoverLabel", "曲绘  /  JACKET", 946f, 137f, 500f, 24f, 16f, Palette.Dim, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            var cover = UiKit.TL(root, "SelectedJacket", 946f, 170f, 380f, 380f);
            var coverImg = UiKit.AddRoundedCover(cover, ArtLib.Spr(string.IsNullOrEmpty(selected.jacket) ? "logo" : selected.jacket), 18f);
            UiKit.AddOuterOutline(cover, new Color(selAccent.r, selAccent.g, selAccent.b, 0.8f), 9f);
            UiKit.LabelTL(root, "SelSubtitle", string.IsNullOrEmpty(selected.subtitle) ? "ORIGINAL TRACK" : selected.subtitle, 1350f, 160f, 500f, 28f, 20f, selAccent,
                TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            var selTitle = UiKit.LabelTL(root, "SelTitle", selected.title, 1348f, 188f, 520f, 64f, 50f, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            selTitle.resizeTextForBestFit = true; selTitle.resizeTextMinSize = 28; selTitle.resizeTextMaxSize = 50;
            UiKit.LabelTL(root, "SelArtist", selected.artist, 1350f, 252f, 500f, 28f, 20f, Palette.Muted);
            UiKit.LabelTL(root, "SelBpm", Mathf.RoundToInt(selected.bpm) + " BPM   ·   " + Mathf.RoundToInt(selected.lengthBeats * 60f / selected.bpm) + " 秒",
                1350f, 286f, 520f, 28f, 18f, Palette.Muted);
            var descText = UiKit.LabelTL(root, "SelDesc", selected.description, 1350f, 418f, 500f, 92f, 20f, new Color(0.78f, 0.84f, 0.96f), TextAnchor.UpperLeft, FontStyle.Normal, true);
            descText.lineSpacing = 1.1f;
            var best = SaveSystem.GetBest(selected.id);
            if (best.hasRecord)
            {
                // v62: 原难度值/最佳成绩长行移除；在难度值原位只显示最佳分数与准确率，评级单独放大。
                UiKit.LabelTL(root, "SelBestScore", best.score.ToString("N0") + "   ·   " + (best.accuracy * 100f).ToString("0.00") + "%",
                    1348f, 336f, 520f, 68f, 46f, selAccent, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
                UiKit.LabelTL(root, "BestRank2", best.rank, 1348f, 482f, 220f, 104f, 84f, RankColor(best.rank, best.fullCombo), TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            }

            // difficulty buttons for the selected song
            var curGroup = groups[Mathf.Max(0, selGroup)];
            float dbx = 946f, dby = 602f;
            int diffCount = curGroup.charts.Count;
            int diffCols = diffCount <= 4 ? Mathf.Max(1, diffCount) : Mathf.Min(6, Mathf.CeilToInt(diffCount / 2f));
            float diffWidth = (896f - (diffCols - 1) * 12f) / Mathf.Max(1, diffCols);
            bool diffTwoRows = diffCount > diffCols;
            for (int di = 0; di < diffCount; di++)
            {
                var dc = curGroup.charts[di];
                bool dsel = dc.id == selected.id;
                Color da = DifficultyColor(dc);
                // v47: solid difficulty-coloured buttons. The selected one is a touch brighter with a pale rim and bold label.
                Color dfill = Color.Lerp(da, Color.white, dsel ? 0.08f : 0f); dfill.a = 1f;
                Color dborder = dsel ? Color.Lerp(da, Color.white, 0.68f) : new Color(Mathf.Min(1f, da.r * 1.08f), Mathf.Min(1f, da.g * 1.08f), Mathf.Min(1f, da.b * 1.08f), 1f);
                Color dtext = new Color(0.035f, 0.055f, 0.115f, 1f);
                int drow = di / diffCols, dcol = di % diffCols;
                string dlabel = diffTwoRows ? dc.difficulty + "\n" + dc.difficultyValue.ToString("0.0")
                                             : dc.difficulty + "  ·  " + dc.difficultyValue.ToString("0.0");
                var diffBtn = UiKit.MakeButtonCustom(root, "DiffBtn" + di, dlabel, 0, 1, 0, 1,
                    dbx + dcol * (diffWidth + 12f), -(dby + drow * 68f), diffWidth, 62f, () => _app.SelectChart(dc),
                    dfill, dborder, dtext, diffTwoRows ? 18 : 23);
                if (diffBtn != null)
                {
                    var dt = diffBtn.GetComponentInChildren<Text>();
                    if (dt != null)
                    {
                        if (dsel) dt.fontStyle = FontStyle.Bold;
                        if (diffTwoRows) { dt.resizeTextForBestFit = true; dt.resizeTextMinSize = 11; dt.resizeTextMaxSize = 18; dt.lineSpacing = 0.95f; }
                    }
                }
            }

            // ---- bottom corners ----
            UiKit.MakeButton(root, "BackMenu", "‹  返回主菜单", 0, 0, 0, 0, 60, 32, 240, 64,
                () => _app.ReturnToMenu(), BtnStyle.Ghost, 24);
            UiKit.MakeButton(root, "StartSelected", "开始演奏   ▶", 1, 0, 1, 0, -60, 32, 330, 78,
                () => _app.PlaySelected(), BtnStyle.Primary, 31);
            UiKit.MakeButton(root, "AutoplaySelected", "▶  Autoplay", 1, 0, 1, 0, -404, 36, 210, 70,
                () => _app.AutoplaySelected(), BtnStyle.Cyan, 25);
            UiKit.MakeButton(root, "EditSelected", "编辑该谱面", 1, 0, 1, 0, -628, 34, 250, 70,
                () => _app.EditSelectedChartFromSongSelect(), BtnStyle.Secondary, 25);
            UiKit.LabelTL(root, "HotkeyHint", "选择曲目 / 难度后可立即开始 · Enter 开始演奏 · Esc 返回", 300, 998, 620, 26, 16, Palette.Dim, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            _songNotice = UiKit.LabelTL(root, "SongNotice", "", 300, 1030, 680, 26, 16, Palette.Red, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            BuildSongSortMenu(root);
        }

        public void SetSongSelectNotice(string message, Color color)
        {
            if (_songNotice == null) return;
            _songNotice.text = message ?? "";
            _songNotice.color = color;
        }
        public void ShowSettings()
        {
            ClearOverlay();
            var s = _app.Settings;
            var root = UiKit.Stretch(_overlayRoot, "SettingsOverlay");
            var dim = UiKit.Stretch(root, "Dim");
            UiKit.AddImage(dim, new Color(0.008f, 0.012f, 0.04f, 0.8f), false, true);
            var panel = UiKit.Center(root, "SettingsPanel", 0, 0, 1080, 1000);
            UiKit.Round(panel, new Color(0.05f, 0.076f, 0.17f, 0.99f), true);
            UiKit.AddOutline(panel, new Color(0.3f, 0.43f, 0.8f, 0.8f));
            var accentBar = UiKit.TL(panel, "Accent", 46, 36, 6, 62);
            UiKit.Round(accentBar, Palette.Cyan, false);
            UiKit.LabelTL(panel, "Title", "设置", 68, 28, 400, 60, 46, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(panel, "Sub", "S E T T I N G S   /   调整手感与音量", 70, 86, 640, 28, 18, Palette.Cyan,
                TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.MakeIconButton(panel, "CloseX", "×", 1, 1, 1, 1, -32, -24, 54, 54, () => _app.CloseOverlay(), BtnStyle.Ghost, 34);

            float y = 126;
            AddSliderRow(panel, "移动灵敏度", "横移速度（四模式通用），默认 1.20×（0.50–2.40×）", y, 0.5f, 2.4f, s.sensitivity, Palette.Cyan,
                v => { s.sensitivity = v; _app.ApplySettings(); }, v => v.ToString("0.00") + "×");
            y += 80;
            AddSliderRow(panel, "奔跑速度", "开场采样：0.50×–3.00×（1.00× 时地砖为方形，随速度拉伸）", y, 0.5f, 3.0f, s.runSpeed, Palette.H("#6F8CFF"),
                v => { s.runSpeed = v; _app.ApplySettings(); }, v => v.ToString("0.00") + "×");
            y += 80;
            AddSliderRow(panel, "主音量", "总输出音量，同时影响音乐与全部音效", y, 0f, 1f, s.master, Palette.Blue,
                v => { s.master = v; _app.ApplySettings(); }, v => Mathf.RoundToInt(v * 100f) + "%");
            y += 80;
            AddSliderRow(panel, "音乐音量", "原曲与菜单试听音乐的音量", y, 0f, 1f, s.music, Palette.HotPink,
                v => { s.music = v; _app.ApplySettings(); }, v => Mathf.RoundToInt(v * 100f) + "%");
            y += 80;
            AddSliderRow(panel, "音效音量", "命中、漏击与界面提示音（空挥无声）", y, 0f, 1f, s.sfx, Palette.Red,
                v => { s.sfx = v; _app.ApplySettings(); }, v => Mathf.RoundToInt(v * 100f) + "%");
            y += 80;
            AddSliderRow(panel, "判定偏移", "按得太早 → 调低；总是太晚 → 调高（±120 ms）", y, -120f, 120f, s.offsetMs, Palette.Gold,
                v => { s.offsetMs = Mathf.Round(v / 5f) * 5f; _app.ApplySettings(); }, v =>
                {
                    int iv = Mathf.RoundToInt(v / 5f) * 5;
                    return (iv >= 0 ? "+" : "") + iv + " ms";
                }, true);
            UiKit.MakeButton(panel, "OffsetTestButton", "偏移测试 ▸", 0, 1, 0, 1, 874, -606, 146, 30, () => ShowOffsetTest(), BtnStyle.Cyan, 17);
            UiKit.MakeButton(panel, "ChordGlowToggle", s.chordGlow ? "双押提示：开（红蓝同格发光）" : "双押提示：关",
                0, 1, 0, 1, 590, -606, 272, 30,
                () => { s.chordGlow = !s.chordGlow; _app.ApplySettings(); ShowSettings(); },
                s.chordGlow ? BtnStyle.Cyan : BtnStyle.Secondary, 15);

            // ---- control scheme: four larger two-line buttons; below only the selected mode's keyboard controls ----
            UiKit.LabelTL(panel, "ModeLabel", "操作模式", 58, 636, 180, 34, 27, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            string[] modeLabels = { "A\n键盘移动 + 鼠标挥刃", "B\n鼠标移动 + 键盘挥刃", "C\n键盘移动 + 键盘挥刃", "D\n鼠标移动 + 鼠标挥刃" };
            for (int mi = 0; mi < 4; mi++)
            {
                int captured = mi;
                UiKit.MakeButton(panel, "Mode" + mi, modeLabels[mi], 0, 1, 0, 1, 158 + mi * 219, -670, 210, 56,
                    () => SetControlMode(captured), s.controlMode == mi ? BtnStyle.Cyan : BtnStyle.Secondary, 19);
            }
            string modeNow;
            if (s.controlMode == 0) modeNow = "当前 A · 键盘移动（可改键） + 鼠标挥刃（无需键位）";
            else if (s.controlMode == 1) modeNow = "当前 B · 鼠标移动（无需键位） + 键盘挥刃（可改键）";
            else if (s.controlMode == 2) modeNow = "当前 C · 键盘移动 + 键盘挥刃（两组都可改键）";
            else modeNow = "当前 D · 鼠标移动 + 鼠标挥刃（无需任何自定义键位）";
            UiKit.LabelTL(panel, "ModeHint", modeNow + "  ·  下方只显示此模式用到的键位", 58, 730, 964, 24, 17, Palette.Cyan);

            bool needMoveKeys = !s.MoveByMouse;
            bool needSlashKeys = s.SlashByKeyboard;
            float keyY = 758f;
            if (needMoveKeys || needSlashKeys)
                UiKit.LabelTL(panel, "KeyBindHint", "点击键位后按新键 · Esc 取消 · Backspace 清除 · 重复键互换", 580, keyY, 442, 24, 15, Palette.Muted, TextAnchor.MiddleRight);
            string[] slotPrefix = { "左移 1", "左移 2", "右移 1", "右移 2", "蓝刃挥砍", "红刃挥砍" };
            if (needMoveKeys)
            {
                string moveOwner = s.controlMode == 0 ? "A 模式" : "C 模式";
                UiKit.LabelTL(panel, "KeyBindLabel", "移动键位 · " + moveOwner + "（键盘移动）", 58, keyY, 500, 24, 21, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                for (int i = 0; i < 4; i++)
                {
                    int captured = i;
                    var style = _rebindSlot == i ? BtnStyle.Primary : BtnStyle.Secondary;
                    UiKit.MakeButton(panel, "Bind" + i, slotPrefix[i] + "  ·  " + SlotKeyLabel(i), 0, 1, 0, 1, 58 + i * 234, -(keyY + 26f), 224, 40,
                        () => BeginRebind(captured), style, 19);
                }
                keyY += 68f;
            }
            if (needSlashKeys)
            {
                string slashOwner = s.controlMode == 2 ? "C 模式" : "B 模式";
                UiKit.LabelTL(panel, "SlashBindLabel", "挥刃键位 · " + slashOwner + "（键盘挥刃 · 独立键位）", 58, keyY, 500, 24, 21, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                for (int i = 4; i < 6; i++)
                {
                    int captured = i;
                    var style = _rebindSlot == i ? BtnStyle.Primary : BtnStyle.Secondary;
                    UiKit.MakeButton(panel, "Bind" + i, slotPrefix[i] + "  ·  " + SlotKeyLabel(i), 0, 1, 0, 1, 58 + (i - 4) * 234, -(keyY + 26f), 224, 40,
                        () => BeginRebind(captured), style, 19);
                }
                keyY += 68f;
            }
            if (!needMoveKeys && !needSlashKeys)
            {
                UiKit.LabelTL(panel, "NoKeyNeeded", "D 模式：移动与挥刃都由鼠标操作，无需配置任何键盘键位。", 58, keyY + 4f, 964, 40, 23, Palette.Muted, TextAnchor.MiddleLeft);
            }
            else
            {
                if (!needMoveKeys) UiKit.LabelTL(panel, "MouseMoveNoKeys", "鼠标移动 · 无需自定义键位", 58, keyY + 2f, 600, 30, 20, Palette.Dim, TextAnchor.MiddleLeft);
                if (!needSlashKeys) UiKit.LabelTL(panel, "MouseSlashNoKeys", "鼠标挥刃 · 无需自定义键位", 58, keyY + 2f + (!needMoveKeys ? 34f : 0f), 600, 30, 20, Palette.Dim, TextAnchor.MiddleLeft);
            }            // footer
            UiKit.Separator(panel, 58, 898, 964, new Color(0.28f, 0.37f, 0.62f, 0.36f));
            UiKit.LabelTL(panel, "AutoSave", "所有修改立即生效并自动保存", 58, 920, 480, 34, 20, Palette.Muted);
            UiKit.MakeButton(panel, "ResetDefaults", "恢复默认", 1, 1, 1, 1, -260, -910, 180, 64,
                () =>
                {
                    s.sensitivity = 1.2f; s.runSpeed = 1f; s.master = 0.88f; s.music = 0.84f; s.sfx = 0.86f; s.offsetMs = 0f;
                    s.chordGlow = true;
                    s.leftKey1 = "A"; s.leftKey2 = "LeftArrow"; s.rightKey1 = "D"; s.rightKey2 = "RightArrow";
                s.controlMode = 0; s.slashBlue = "Q"; s.slashRed = "E";
                    s.slashBlueC = "J"; s.slashRedC = "L";
                    _rebindSlot = -1;
                    _app.ApplySettings();
                    ShowSettings();
                }, BtnStyle.Secondary, 24);
            UiKit.MakeButton(panel, "Done", "完成", 1, 1, 1, 1, -46, -906, 200, 72, () => { _rebindSlot = -1; _app.CloseOverlay(); }, BtnStyle.Primary, 28);
        }

        private void SetControlMode(int mode)
        {
            _app.Settings.controlMode = Mathf.Clamp(mode, 0, 3);
            _rebindSlot = -1;
            _app.ApplySettings();
            ShowSettings();
        }

        private string SlotKeyLabel(int i)
        {
            if (_rebindSlot == i) return "请按键…";
            var s = _app.Settings;
            string raw = i == 0 ? s.leftKey1 : i == 1 ? s.leftKey2 : i == 2 ? s.rightKey1 : i == 3 ? s.rightKey2 :
                i == 4 ? s.SlashBlueKey : s.SlashRedKey;
            return MoveKeys.Label(MoveKeys.Parse(raw, KeyCode.None));
        }

        private static string GetSlotKey(SettingsData s, int i)
        {
            switch (i)
            {
                case 0: return s.leftKey1;
                case 1: return s.leftKey2;
                case 2: return s.rightKey1;
                case 3: return s.rightKey2;
                case 4: return s.SlashBlueKey;
                default: return s.SlashRedKey;
            }
        }

        private static void SetSlotKey(SettingsData s, int i, string v)
        {
            switch (i)
            {
                case 0: s.leftKey1 = v; break;
                case 1: s.leftKey2 = v; break;
                case 2: s.rightKey1 = v; break;
                case 3: s.rightKey2 = v; break;
                case 4: if (s.controlMode == 2) s.slashBlueC = v; else s.slashBlue = v; break;
                default: if (s.controlMode == 2) s.slashRedC = v; else s.slashRed = v; break;
            }
        }

        private void BeginRebind(int slot)
        {
            _rebindSlot = slot;
            ShowSettings();
        }

        public void CancelRebind()
        {
            _rebindSlot = -1;
        }

        /// <summary>Called from GameApp.Update while the settings overlay is open. Consumes the key press when rebinding.</summary>
        public bool HandleRebindInput()
        {
            if (_rebindSlot < 0) return false;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                _rebindSlot = -1;
                ShowSettings();
                return true;
            }
            foreach (KeyCode k in Enum.GetValues(typeof(KeyCode)))
            {
                if (!MoveKeys.IsBindableKey(k) || k == KeyCode.Escape) continue;
                if (!Input.GetKeyDown(k)) continue;
                ApplyRebind(k);
                return true;
            }
            return true;
        }

        private void ApplyRebind(KeyCode k)
        {
            var s = _app.Settings;
            string old = GetSlotKey(s, _rebindSlot);
            string newStr = (k == KeyCode.Backspace || k == KeyCode.Delete) ? "None" : k.ToString();
            if (newStr != "None")
            {
                // Swap only within the same group: 0..3 = movement keys, 4..5 = slash keys.
                int g0 = _rebindSlot < 4 ? 0 : 4;
                int g1 = _rebindSlot < 4 ? 3 : 5;
                for (int i = g0; i <= g1; i++)
                {
                    if (i == _rebindSlot) continue;
                    if (GetSlotKey(s, i) == newStr) SetSlotKey(s, i, old);
                }
            }
            SetSlotKey(s, _rebindSlot, newStr);
            _rebindSlot = -1;
            _app.ApplySettings();
            ShowSettings();
        }
        // ==================================================================
        // Offset calibration test (intro/result overlay; the test run itself uses the real gameplay scene)
        // ==================================================================

        public static int OffsetDeltaMs(float tapTime, float targetTime)
        {
            return Mathf.RoundToInt((tapTime - targetTime) * 1000f);
        }

        /// <summary>Recommendation snapped to the slider's 5ms step and clamped to ±120ms.</summary>
        public static int RecommendOffsetMs(int measuredMs)
        {
            return Mathf.Clamp(Mathf.RoundToInt(measuredMs / 5f) * 5, -120, 120);
        }

        private void ShowOffsetTest()
        {
            _rebindSlot = -1;
            _offsetTestActive = true;
            _offsetStage = 0;
            _offsetMeasuredMs = 0;
            _offsetRecommendMs = 0;
            _offsetMessage = "";
            ShowOffsetTestUi();
        }

        /// <summary>Leave the calibration overlay and go back to the settings page.</summary>
        public void CloseOffsetTest()
        {
            _offsetTestActive = false;
            _offsetStage = 0;
            ShowSettings();
        }

        /// <summary>Silent cleanup used when the whole settings overlay is closing.</summary>
        public void CancelOffsetTest()
        {
            _offsetTestActive = false;
            _offsetStage = 0;
        }

        /// <summary>Called by GameApp after the real gameplay-style calibration run measured a tap.</summary>
        public void ShowOffsetTestResult(int measuredMs)
        {
            _offsetTestActive = true;
            _offsetStage = 2;
            _offsetMeasuredMs = measuredMs;
            _offsetRecommendMs = RecommendOffsetMs(measuredMs);
            _offsetMessage = "";
            ShowOffsetTestUi();
        }

        /// <summary>Called by GameApp when the calibration run timed out or was cancelled.</summary>
        public void ShowOffsetTestMessage(string message)
        {
            _offsetTestActive = true;
            _offsetStage = 0;
            _offsetMessage = message;
            ShowOffsetTestUi();
        }

        private void ShowOffsetTestUi()
        {
            if (_app == null) return;
            ClearOverlay();

            var root = UiKit.Stretch(_overlayRoot, "OffsetTestOverlay");
            var dim = UiKit.Stretch(root, "Dim");
            UiKit.AddImage(dim, new Color(0.008f, 0.012f, 0.04f, 0.86f), false, true);
            var panel = UiKit.Center(root, "OffsetTestPanel", 0, 0, 1080, 1000);
            UiKit.Round(panel, new Color(0.05f, 0.076f, 0.17f, 0.99f), true);
            UiKit.AddOutline(panel, new Color(0.3f, 0.43f, 0.8f, 0.85f));
            var accentBar = UiKit.TL(panel, "Accent", 46, 36, 6, 62);
            UiKit.Round(accentBar, Palette.Cyan, false);
            UiKit.LabelTL(panel, "Title", "偏移测试", 68, 28, 500, 60, 46, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(panel, "Sub", "O F F S E T   T E S T   /   判定偏移校准", 70, 86, 800, 28, 18, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.MakeIconButton(panel, "CloseX", "×", 1, 1, 1, 1, -32, -24, 54, 54, () => CloseOffsetTest(), BtnStyle.Ghost, 34);

            if (_offsetStage == 0)
            {
                string intro =
                    "测试方法\n" +
                    "1. 点击「开始测试」会进入与正式游玩完全相同的游戏画面（场景 / 光块 / HUD）。\n" +
                    "2. 节拍器会从第 1 拍开始：滴、滴、滴…… 一个光块按正常速度从远处靠近。\n" +
                    "3. 第 3 拍（第 3 次滴声）光块正好与你重合的那一瞬间，按正式游玩的方式挥刃：\n" +
                    "   A 模式：鼠标左键或右键；B 模式：挥砍键（默认 Q / E）。左右手都算一次点击。\n\n" +
                    "测得 δ = 点击时刻 − 第三拍时刻：正数表示偏晚，负数表示偏早。\n" +
                    "系统会给出 ±5ms 档的建议判定偏移（太晚 → 调高，太早 → 调低），采用后立即保存。\n" +
                    "测试中角色固定在中间列、不会失败；按 Esc 可取消返回。";
                UiKit.LabelTL(panel, "OffsetIntro", intro, 76, 145, 940, 470, 23, new Color(0.8f, 0.86f, 0.97f), TextAnchor.UpperLeft, FontStyle.Normal, true);
                if (!string.IsNullOrEmpty(_offsetMessage))
                    UiKit.LabelTL(panel, "OffsetMsg", _offsetMessage, 76, 610, 928, 36, 24, Palette.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiKit.LabelTL(panel, "OffsetCur", "当前判定偏移：" + FormatOffsetMs(_app.Settings.offsetMs), 76, 672, 500, 36, 24, Palette.Muted);
                UiKit.MakeButton(panel, "OffsetStart", "开始测试", 0.5f, 0.5f, 0.5f, 0.5f, -190, -250, 340, 74, () => _app.StartOffsetCalibration(), BtnStyle.Primary, 30);
                UiKit.MakeButton(panel, "OffsetBack", "返回设置", 0.5f, 0.5f, 0.5f, 0.5f, 190, -250, 300, 74, () => CloseOffsetTest(), BtnStyle.Secondary, 26);
            }
            else
            {
                int ms = _offsetMeasuredMs;
                string dir = ms > 0 ? "偏晚" : (ms < 0 ? "偏早" : "正好");
                UiKit.LabelTL(panel, "OffsetMeasured", "测得 δ = " + (ms >= 0 ? "+" : "") + ms + " ms　（" + dir + "）", 76, 150, 928, 80, 48, Palette.Gold, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
                UiKit.LabelTL(panel, "OffsetMeasuredHint", "点击时刻 − 第三拍时刻；正数表示点击晚于第三拍，负数表示点击早于第三拍。", 76, 236, 928, 32, 22, Palette.Muted);
                UiKit.LabelTL(panel, "OffsetRecommend", "建议判定偏移：" + FormatOffsetMs(_offsetRecommendMs) + "　（±5ms 档）", 76, 320, 928, 56, 36, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiKit.LabelTL(panel, "OffsetCurrent2", "当前判定偏移：" + FormatOffsetMs(_app.Settings.offsetMs), 76, 386, 928, 36, 24, Palette.Muted);
                string extra = (ms > 120 || ms < -120)
                    ? "测得值超出 ±120ms 范围，建议值已夹取到边界；建议重新测试。"
                    : "采用后立即写入设置并保存。";
                UiKit.LabelTL(panel, "OffsetResultHint", extra, 76, 438, 928, 32, 22, Palette.Muted);
                UiKit.MakeButton(panel, "OffsetApply", "采用 " + FormatOffsetMs(_offsetRecommendMs), 0.5f, 0.5f, 0.5f, 0.5f, -270, -250, 300, 74, () => ApplyOffsetTestResult(), BtnStyle.Primary, 27);
                UiKit.MakeButton(panel, "OffsetRetry", "再测一次", 0.5f, 0.5f, 0.5f, 0.5f, 60, -250, 280, 74, () => _app.StartOffsetCalibration(), BtnStyle.Secondary, 27);
                UiKit.MakeButton(panel, "OffsetBack2", "返回设置", 0.5f, 0.5f, 0.5f, 0.5f, 350, -250, 260, 74, () => CloseOffsetTest(), BtnStyle.Ghost, 24);
            }
        }

        private static string FormatOffsetMs(float ms)
        {
            int iv = Mathf.RoundToInt(ms);
            return (iv >= 0 ? "+" : "") + iv + " ms";
        }

        private void ApplyOffsetTestResult()
        {
            _app.Settings.offsetMs = _offsetRecommendMs;
            if (GameApp.DevDiag) Debug.Log("[LumenLeap] offsetTest applied=" + _offsetRecommendMs + "ms");
            _app.ApplySettings();
            CloseOffsetTest();
        }
        private void AddSliderRow(RectTransform panel, string label, string hint, float y, float min, float max, float value,
            Color accent, Action<float> onChange, Func<float, string> format, bool wholeFive = false)
        {
            UiKit.LabelTL(panel, "Lbl_" + label, label, 58, y, 250, 36, 28, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(panel, "Hint_" + label, hint, 58, y + 38, 280, 26, 18, Palette.Muted);
            Text valText = null;
            UiKit.MakeSlider(panel, "Slider_" + label, 0, 1, 0, 1, 346, -y - 8, 540, 48, min, max, value, v =>
            {
                if (wholeFive) v = Mathf.Round(v / 5f) * 5f;
                onChange(v);
                if (valText != null) valText.text = format(v);
            }, accent, wholeFive);
            valText = UiKit.LabelTL(panel, "Val_" + label, format(value), 904, y + 1, 116, 46, 27, accent, TextAnchor.MiddleRight, FontStyle.Bold, false, ArtLib.FontNum);
            // note: valText local is captured by the slider closure through the closure object above
        }

        // ==================================================================
        // How-to-play overlay
        // ==================================================================

        public void ShowHowTo()
        {
            ClearOverlay();
            var root = UiKit.Stretch(_overlayRoot, "HowToOverlay");
            var dim = UiKit.Stretch(root, "Dim");
            UiKit.AddImage(dim, new Color(0.008f, 0.012f, 0.04f, 0.82f), false, true);
            var panel = UiKit.Center(root, "HowToPanel", 0, 0, 1320, 912);
            UiKit.Round(panel, new Color(0.05f, 0.076f, 0.17f, 0.995f), true);
            UiKit.AddOutline(panel, new Color(0.3f, 0.43f, 0.8f, 0.85f));
            var accentBar = UiKit.TL(panel, "Accent", 46, 34, 6, 62);
            UiKit.Round(accentBar, Palette.Cyan, false);
            UiKit.LabelTL(panel, "Title", "玩法说明", 68, 26, 500, 62, 46, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(panel, "Sub", "HOW TO PLAY   /   握住蓝红双刃，成为光轨上的鲸鱼娘", 70, 86, 940, 28, 18, Palette.Cyan,
                TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.MakeIconButton(panel, "CloseX", "×", 1, 1, 1, 1, -32, -24, 54, 54, () => _app.CloseOverlay(), BtnStyle.Ghost, 34);

            // hero intro strip
            var intro = UiKit.TL(panel, "Intro", 48, 122, 1224, 118);
            UiKit.Round(intro, new Color(0.03f, 0.05f, 0.13f, 0.85f), false);
            UiKit.AddOutline(intro, new Color(0.26f, 0.37f, 0.67f, 0.7f));
            var portrait = UiKit.TL(intro, "Portrait", 18, 11, 96, 96);
            UiKit.AddImage(portrait, Color.white, false, false, ArtLib.Spr("fish_portrait"));
            UiKit.LabelTL(intro, "Headline", "你是「鲸鱼娘」，一位手持双刃的光轨跑者", 132, 12, 1040, 42, 31, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(intro, "Lead", "自动向前奔跑，用键盘左右闪避。踩进虚空会失败；光块没有打中只显示 MISS，不会中断演奏。", 132, 56, 1050, 52, 22, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);

            // three control cards
            var c1 = UiKit.TL(panel, "MoveCard", 48, 256, 396, 170);
            CardBody(c1, Palette.Cyan);
            KeyCap(c1, "A", 24, 24, Palette.Cyan);
            KeyCap(c1, "D", 86, 24, Palette.Cyan);
            UiKit.LabelTL(c1, "T", "左右移动", 158, 22, 210, 42, 29, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(c1, "S", "默认 A / ← 左移 · D / → 右移（设置可改键）", 158, 62, 290, 28, 18, Palette.Cyan);
            UiKit.LabelTL(c1, "Dsc", "默认 5 列地砖，可向左右各扩 3 列；边缘外会坠入虚空。\n设置里可调灵敏度/速度，切换 A/B 操作模式与键位。", 24, 102, 350, 58, 21, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);

            var c2 = UiKit.TL(panel, "BlueCard", 464, 256, 396, 170);
            CardBody(c2, Palette.Cyan);
            var miB = UiKit.TL(c2, "Mouse", 24, 20, 50, 66);
            UiKit.AddImage(miB, Color.white, false, false, ArtLib.Spr("mouse_blue"));
            UiKit.LabelTL(c2, "T", "鼠标左键", 90, 22, 280, 42, 29, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(c2, "S", "挥动左手 · 蓝刃", 90, 62, 280, 28, 21, Palette.Text);
            UiKit.LabelTL(c2, "Dsc", "当光块临近时点击左键。长按可接住蓝色长条并连续挥砍。\n用错色光剑击中判定降一级。", 24, 102, 350, 58, 21, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);

            var c3 = UiKit.TL(panel, "RedCard", 880, 256, 392, 170);
            CardBody(c3, Palette.Red);
            var miR = UiKit.TL(c3, "Mouse", 24, 20, 50, 66);
            UiKit.AddImage(miR, Color.white, false, false, ArtLib.Spr("mouse_red"));
            UiKit.LabelTL(c3, "T", "鼠标右键", 90, 22, 280, 42, 29, Palette.Red, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(c3, "S", "挥动右手 · 红刃", 90, 62, 280, 28, 21, Palette.Text);
            UiKit.LabelTL(c3, "Dsc", "红色长条要按住右键并留在该列。\n双色和弦时，左右键一起上！", 24, 102, 350, 58, 21, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);

            // four mechanics cards
            float[] xs = { 48, 360, 672, 984 };
            string[] titles = { "光块 · 看准颜色", "跳板 · 空中斩击", "地砖 · 留意脚下", "制谱工坊 · 写下节拍" };
            Color[] cols = { Palette.Cyan, Palette.Gold, Palette.Violet, Palette.HotPink };
            for (int i = 0; i < 4; i++)
            {
                var card = UiKit.TL(panel, "InfoCard" + i, xs[i], 442, 298, 316);
                UiKit.Round(card, new Color(0.036f, 0.06f, 0.145f, 0.92f), false);
                UiKit.AddOutline(card, new Color(cols[i].r * 0.6f, cols[i].g * 0.6f, cols[i].b * 0.6f, 0.65f));
                UiKit.LabelTL(card, "T", titles[i], 22, 16, 260, 38, 25, cols[i], TextAnchor.MiddleLeft, FontStyle.Bold);
                if (i == 0)
                {
                    var nb = UiKit.TL(card, "NoteB", 22, 64, 64, 64);
                    UiKit.AddImage(nb, Color.white, false, false, ArtLib.Spr("note_blue"));
                    var nr = UiKit.TL(card, "NoteR", 92, 64, 64, 64);
                    UiKit.AddImage(nr, Color.white, false, false, ArtLib.Spr("note_red"));
                }
                else if (i == 1)
                {
                    var pad = UiKit.TL(card, "Pad", 22, 64, 76, 76);
                    UiKit.AddImage(pad, Color.white, false, false, ArtLib.Spr("jump_pad"));
                    UiKit.LabelTL(card, "PadTag", "2 拍腾空", 108, 86, 170, 36, 22, Palette.Gold);
                }
                else if (i == 2)
                {
                    var tile = UiKit.TL(card, "Tile", 22, 64, 76, 76);
                    UiKit.AddImage(tile, Color.white, false, false, ArtLib.Spr("tile_top"));
                    UiKit.LabelTL(card, "Drop", "↓ 掉落砖", 110, 68, 180, 30, 21, Palette.Orange, TextAnchor.MiddleLeft, FontStyle.Bold);
                    UiKit.LabelTL(card, "Fly", "↑ 飞天砖", 110, 104, 180, 30, 21, Palette.Violet, TextAnchor.MiddleLeft, FontStyle.Bold);
                }
                else
                {
                    UiKit.LabelTL(card, "BigIcon", "♪", 22, 58, 78, 86, 80, Palette.HotPink, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
                    UiKit.LabelTL(card, "LabTag", "菜单 → 制谱工坊", 104, 82, 184, 36, 22, Palette.HotPink, TextAnchor.MiddleLeft, FontStyle.Bold);
                }
                string body = "";
                if (i == 0) body = "Perfect ±60ms、Great ±100ms、Good ±160ms、BAD ±180ms；BAD 也会打碎方块并中断连击。错色降一级。相邻列内侧 1/3 擦边击打仍有效，但窗口线性收窄到 ±40/80/120ms；长按长条只记一个音符，松手或移开即 MISS。";
                else if (i == 1) body = "黄色箭头砖会自动把鲸鱼娘抛向空中，弧线固定 2 拍。空中光块只会出现在跳板的弧线上，落点必须踩到实心砖。";
                else if (i == 2) body = "没有砖的格子就是虚空，踩到就会失败。掉落砖会坠入深渊，飞天砖会升上星海——它们都是跑过之后才会告别的舞台。";
                else body = "内置制谱器：选择笔刷，点击节拍格放置蓝/红块、双色和弦、跳板与四种地砖状态。滚轮翻页、空格试听、F5 试玩、Ctrl+S 保存，也可修改 BPM 与曲名。";
                var bodyT = UiKit.LabelTL(card, "Body", body, 22, 154, 256, 150, 19, new Color(0.76f, 0.82f, 0.95f), TextAnchor.UpperLeft, FontStyle.Normal, true);
                bodyT.lineSpacing = 1.12f;
            }

            UiKit.LabelAt(root, "TinyTrick", "小技巧：漏击不用重来，先稳住脚步；跳板只看你触发瞬间是否站在它的那一列。", 0.5f, 0f, 0.5f, 0f, 0, 28, 1240, 30, 20, Palette.Muted, TextAnchor.MiddleCenter);
            UiKit.MakeButton(panel, "GotIt", "知道了，出发！", 0.5f, 0f, 0.5f, 0f, 0, 22, 320, 58, () => _app.CloseOverlay(), BtnStyle.Primary, 26);
        }

        private void CardBody(RectTransform rt, Color accent)
        {
            UiKit.Round(rt, new Color(0.036f, 0.06f, 0.145f, 0.95f), false);
            UiKit.AddOutline(rt, new Color(accent.r, accent.g, accent.b, 0.55f));
        }

        private void KeyCap(RectTransform parent, string label, float x, float y, Color accent)
        {
            var rt = UiKit.TL(parent, "Key_" + label, x, y, 54, 54);
            UiKit.Round(rt, new Color(0.09f, 0.14f, 0.31f, 1f), false);
            UiKit.AddOutline(rt, new Color(accent.r, accent.g, accent.b, 0.68f));
            UiKit.AddText(UiKit.Stretch(rt, "t", 0, 0, 0, 3), label, 31, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
        }

        // ==================================================================
        // Pause
        // ==================================================================

        public void ShowPause(RunnerGame runner)
        {
            ClearScreen();
            ClearOverlay();
            var root = UiKit.Stretch(_screenRoot, "Pause");
            var dim = UiKit.Stretch(root, "Dim");
            UiKit.AddImage(dim, new Color(0.008f, 0.012f, 0.04f, 0.74f), false, true);
            var panel = UiKit.Center(root, "PausePanel", 0, 0, 780, 834);
            UiKit.Round(panel, new Color(0.05f, 0.076f, 0.17f, 0.995f), true);
            UiKit.AddOutline(panel, new Color(0.3f, 0.43f, 0.8f, 0.85f));
            bool test = runner.IsTestMode;
            Color accent = test ? Palette.HotPink : GameConstants.Hex(runner.Chart.colorHex);
            UiKit.LabelCenter(panel, "Title", test ? "试玩暂停" : "暂 停", 0, 0, 660, 70, 50, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold)
                .rectTransform.anchoredPosition = new Vector2(0, 344);
            // Place the title using absolute anchoredPosition relative to the centred panel
            var titleText = panel.Find("Title");
            if (titleText != null) titleText.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 348);
            UiKit.LabelCenter(panel, "Song", (test ? "CHART LAB PLAYTEST   ·   " : "PAUSED   ·   ") + runner.Chart.title, 0, 0, 690, 34, 22, accent,
                TextAnchor.MiddleCenter, FontStyle.Normal, false, ArtLib.FontNum).rectTransform.anchoredPosition = new Vector2(0, 284);

            // stat boxes
            AddMiniStat(panel, "得分  SCORE", runner.Score.ToString("N0"), -228, 206, 220, accent);
            AddMiniStat(panel, "准确率  ACC", (runner.AccuracyLive * 100f).ToString("0.0") + "%", 0, 206, 220, accent);
            AddMiniStat(panel, "连击  COMBO", runner.Combo.ToString(), 228, 206, 220, accent);

            float y = 96f;
            UiKit.MakeButton(panel, "Resume", test ? "继续试玩" : "继续演奏", 0.5f, 0.5f, 0.5f, 0.5f, 0, y, 660, 72, () => _app.ResumeGame(), BtnStyle.Primary, 30);
            y -= 86f;
            UiKit.MakeButton(panel, "Retry", test ? "重新开始试玩" : "重新开始", 0.5f, 0.5f, 0.5f, 0.5f, 0, y, 660, 68, () => _app.RetryRun(), BtnStyle.Secondary, 27);
            y -= 82f;
            UiKit.MakeButton(panel, "PauseSettings", "设置", 0.5f, 0.5f, 0.5f, 0.5f, 0, y, 660, 64, () => _app.OpenSettings(), BtnStyle.Ghost, 26);
            y -= 78f;
            if (test)
            {
                UiKit.MakeButton(panel, "BackEditor", "返回制谱器", 0.5f, 0.5f, 0.5f, 0.5f, 0, y, 660, 68, () => _app.ReturnToEditor(), BtnStyle.Cyan, 27);
                y -= 82f;
                UiKit.MakeButton(panel, "QuitRun", "回到主菜单", 0.5f, 0.5f, 0.5f, 0.5f, 0, y, 660, 64, () => _app.ReturnToMenu(), BtnStyle.Ghost, 26);
            }
            else
            {
                UiKit.MakeButton(panel, "QuitSongSelect", "返回曲目选择", 0.5f, 0.5f, 0.5f, 0.5f, 0, y, 660, 64, () => _app.ReturnToSongSelect(), BtnStyle.Ghost, 26);
                y -= 76f;
                UiKit.MakeButton(panel, "QuitTitle", "回到主菜单", 0.5f, 0.5f, 0.5f, 0.5f, 0, y, 660, 60, () => _app.ReturnToMenu(), BtnStyle.Ghost, 24);
            }
            UiKit.LabelCenter(panel, "Foot", "ESC 继续   ·   R 重新开始", 0, -382, 660, 28, 19, Palette.Dim, TextAnchor.MiddleCenter);
        }

        private void AddMiniStat(RectTransform panel, string label, string value, float cx, float cy, float w, Color accent)
        {
            var rt = UiKit.Center(panel, "Stat_" + label, cx, cy, w, 98);
            UiKit.Round(rt, new Color(0.028f, 0.046f, 0.115f, 0.9f), false);
            UiKit.AddOutline(rt, new Color(accent.r * 0.55f, accent.g * 0.55f, accent.b * 0.55f, 0.65f));
            UiKit.LabelCenter(rt, "Lbl", label, 0, 29, w - 20, 24, 16, Palette.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.LabelCenter(rt, "Val", value, 0, -10, w - 20, 44, 32, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
        }

        // ==================================================================
        // Results
        // ==================================================================

        /// <summary>V+ (all-perfect / 1,000,000) is blue. Full-combo grades that are NOT all-perfect are purple; everything else is white.</summary>
        public static Color RankColor(string rank, bool fullCombo)
        {
            if (rank == "V+") return new Color(0.30f, 0.66f, 1f);   // AP/perfect score stays blue, never purple
            if (fullCombo) return new Color(0.72f, 0.52f, 1f);    // full combo but not AP = purple
            return Palette.Text;
        }

        /// <summary>Run outcome is separate from the score grade: Complete is blue, Failed is white.</summary>
        public static Color OutcomeColor(bool failed) => failed ? Palette.Text : new Color(0.30f, 0.66f, 1f);

        public void ShowResult(ResultData r)
        {
            _resultWasFailed = r.failed;
            ClearScreen();
            ClearOverlay();
            _hud.Hide();
            var root = UiKit.Stretch(_screenRoot, "Result");
            var dim = UiKit.Stretch(root, "Dim");
            UiKit.AddImage(dim, new Color(0.008f, 0.014f, 0.045f, 1f), false, true);
            Color accent = OutcomeColor(r.failed);
            Color rankCol = RankColor(r.RankLetter, r.fullCombo);
            UiKit.AddImage(UiKit.TL(root, "TopAccent", 0, 0, 1920, 7), accent, false, false);
            var bgGlow = UiKit.TL(root, "ResultGlow", 20, 110, 760, 760);
            var bgGlowImg = UiKit.AddImage(bgGlow, new Color(accent.r, accent.g, accent.b, 0.10f), false, false, ArtLib.Spr("glow_soft"));
            bgGlowImg.preserveAspect = true;

            // ---- full-width header ----
            string outcomeDetail = r.failed ? "中途跌落" : (r.isTest ? "试玩完成" : "完整打完");
            UiKit.LabelTL(root, "ResultKicker", r.OutcomeLabel.ToUpperInvariant() + "  /  " + outcomeDetail,
                82, 38, 760, 28, 19, accent, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            // v43: centre-top status badge (was tucked into the top-right corner).
            var statusPill = UiKit.TL(root, "ResultStatus", 780, 40, 360, 68);
            UiKit.Round(statusPill, new Color(accent.r * 0.20f, accent.g * 0.20f, accent.b * 0.20f, 0.96f), true);
            UiKit.AddOutline(statusPill, new Color(accent.r, accent.g, accent.b, 0.88f));
            UiKit.LabelCenter(statusPill, "Text", r.OutcomeLabel, 0, 0, 336, 56, 32, accent, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            string headline = r.failed ? "坠入虚空" : (r.fullCombo ? "全连通关！" : "演奏完成");
            UiKit.LabelTL(root, "Headline", headline, 78, 62, 900, 68, 54, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            string subline = r.failed ? (r.failReason + "。别灰心，再来一次，脚步会更稳。") :
                (r.fullCombo ? "没有一枚光块从刀尖溜走，这就是双刃的默契。" : "双刃已经记住了节拍，下一遍把每个判定都打得更漂亮。");
            UiKit.LabelTL(root, "Subline", subline, 82, 132, 1000, 30, 21, Palette.Muted);

            // ---- left: jacket / song / difficulty ----
            var cover = UiKit.TL(root, "ResultCover", 88, 192, 420, 420);
            var cimg = UiKit.AddRoundedCover(cover, ArtLib.Spr(string.IsNullOrEmpty(r.chart.jacket) ? "logo" : r.chart.jacket), 18f);
            UiKit.AddOuterOutline(cover, new Color(accent.r, accent.g, accent.b, 0.85f), 9f);
            var songTitle = UiKit.LabelTL(root, "SongTitle", r.chart.title, 90, 628, 520, 58, 42, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            songTitle.resizeTextForBestFit = true; songTitle.resizeTextMinSize = 26; songTitle.resizeTextMaxSize = 42;
            UiKit.LabelTL(root, "SongArtist", r.chart.subtitle + "  ·  " + r.chart.artist, 92, 690, 520, 28, 19, Palette.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            var diffPill = UiKit.TL(root, "SongDiff", 92, 734, 290, 40);
            UiKit.Round(diffPill, new Color(accent.r * 0.32f, accent.g * 0.32f, accent.b * 0.32f, 0.98f), true);
            UiKit.AddOutline(diffPill, new Color(accent.r, accent.g, accent.b, 0.75f));
            UiKit.LabelCenter(diffPill, "Text", r.chart.difficulty + "  ·  " + Mathf.RoundToInt(r.chart.bpm) + " BPM", 0, 0, 280, 34, 21, accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            string badge = null; Color badgeCol = Palette.Gold;
            if (r.isTest) { badge = "制谱工坊试玩 · 不计入最佳成绩"; badgeCol = Palette.HotPink; }
            else if (r.isAutoplay) { badge = "AUTOPLAY · 自动演示 · 成绩不保存"; badgeCol = Palette.Cyan; }
            else if (r.fullCombo) { badge = "FULL COMBO  ·  全连"; badgeCol = Palette.Cyan; }
            if (!string.IsNullOrEmpty(badge))
            {
                var bp = UiKit.TL(root, "ResultBadge", 92, 786, 380, 36);
                UiKit.Round(bp, new Color(badgeCol.r * 0.22f, badgeCol.g * 0.22f, badgeCol.b * 0.22f, 0.95f), true);
                UiKit.AddOutline(bp, new Color(badgeCol.r, badgeCol.g, badgeCol.b, 0.65f));
                UiKit.LabelCenter(bp, "Text", badge, 0, 0, 366, 30, 18, badgeCol, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            }

            // ---- right: rank / score / max combo ----
            var sep = UiKit.TL(root, "MidSep", 560, 190, 2, 640);
            UiKit.AddImage(sep, new Color(0.29f, 0.4f, 0.68f, 0.35f), false, false);
            UiKit.LabelTL(root, "ScoreKicker", "总 得 分   /   S C O R E", 620, 180, 600, 26, 18, Palette.Muted,
                TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            var scoreText = UiKit.LabelTL(root, "ScoreBig", "0000000", 614, 198, 820, 112, 88, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.AddShadow(scoreText, new Color(0, 0, 0, 0.45f), 0, -5);
            // v59: NEW BEST sits directly beside the large total score, separate from run-status badges.
            if (r.newBest && !r.isTest && !r.isAutoplay)
            {
                var nb = UiKit.TL(root, "NewBestBadge", 1132, 226, 228, 48);
                UiKit.Round(nb, new Color(0.32f, 0.25f, 0.055f, 0.96f), true);
                UiKit.AddOutline(nb, new Color(Palette.Gold.r, Palette.Gold.g, Palette.Gold.b, 0.88f));
                UiKit.LabelCenter(nb, "Text", "NEW BEST  ·  新纪录", 0, 0, 214, 40, 18, Palette.Gold, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            }
            UiKit.LabelTL(root, "ComboKicker", "MAX COMBO", 620, 324, 500, 28, 20, Palette.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.LabelTL(root, "MaxComboBig", r.maxCombo.ToString(), 618, 344, 500, 82, 68, accent, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);

            var circle = UiKit.TL(root, "RankCircle", 1510, 182, 300, 300);
            var glow = UiKit.Center(circle, "RankGlow", 0, 0, 470, 470);
            var gImg = UiKit.AddImage(glow, new Color(rankCol.r, rankCol.g, rankCol.b, 0.16f), false, false, ArtLib.Spr("glow_soft"));
            var ring = UiKit.Center(circle, "RankRing", 0, 0, 300, 300);
            UiKit.AddImage(ring, rankCol, false, false, ArtLib.CircleOutline);
            var ring2 = UiKit.Center(circle, "RankRing2", 0, 0, 262, 262);
            UiKit.AddImage(ring2, new Color(rankCol.r, rankCol.g, rankCol.b, 0.32f), false, false, ArtLib.CircleOutline);
            var rankText = UiKit.LabelCenter(circle, "Rank", r.RankLetter, 0, 0, 280, 270, 200, rankCol, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.AddShadow(rankText, new Color(0, 0, 0, 0.5f), 0, -7);
            UiKit.LabelTL(root, "RankCaption", "评级 · 按当前得分  /  RANK", 1480, 148, 360, 26, 19, Palette.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, false, ArtLib.FontNum);

            // ---- counts: PERFECT / GREAT / GOOD / BAD / MISS in one single row (no percentages) ----
            string[] jl = { "PERFECT", "GREAT", "GOOD", "BAD", "MISS" };
            int[] jv = { r.perfect, r.great, r.good, r.bad, r.miss };
            Color[] jc = { Palette.Gold, Palette.Cyan, new Color(0.88f, 0.92f, 1f), new Color(1f, 0.72f, 0.42f), new Color(1f, 0.43f, 0.53f) };
            for (int i = 0; i < 5; i++)
            {
                var card = UiKit.TL(root, "JudgeCard_" + jl[i], 620f + i * 243f, 486f, 224f, 142f);
                UiKit.Round(card, new Color(0.028f, 0.046f, 0.115f, 0.9f), false);
                UiKit.AddOutline(card, new Color(jc[i].r * 0.46f, jc[i].g * 0.46f, jc[i].b * 0.46f, 0.62f));
                UiKit.LabelTL(card, "Lbl", jl[i], 12, 16, 200, 30, 24, Palette.Muted, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
                UiKit.LabelTL(card, "Val", jv[i].ToString(), 12, 50, 200, 76, 60, jc[i], TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            }

            // ---- bottom actions ----
            if (r.isTest)
            {
                UiKit.MakeButton(root, "BackToEditor", "返回制谱器", 1, 0, 1, 0, -60f, 32f, 250f, 68f, () => _app.RequestResultExit(ResultExitKind.Editor), BtnStyle.Primary, 27);
                UiKit.MakeButton(root, "RetryTest", "再试一次", 1, 0, 1, 0, -326f, 32f, 240f, 68f, () => _app.RequestResultExit(ResultExitKind.Retry), BtnStyle.Secondary, 25);
                UiKit.MakeButton(root, "TestToMenu", "主菜单", 1, 0, 1, 0, -582f, 32f, 200f, 68f, () => _app.RequestResultExit(ResultExitKind.Menu), BtnStyle.Ghost, 23);
            }
            else
            {
                UiKit.MakeButton(root, "Retry", "再来一次", 1, 0, 1, 0, -60f, 32f, 250f, 68f, () => _app.RequestResultExit(ResultExitKind.Retry), BtnStyle.Primary, 27);
                UiKit.MakeButton(root, "BackSelect", "选择曲目", 1, 0, 1, 0, -326f, 32f, 240f, 68f, () => _app.RequestResultExit(ResultExitKind.SongSelect), BtnStyle.Secondary, 26);
                UiKit.MakeButton(root, "BackMenu", "主菜单", 1, 0, 1, 0, -582f, 32f, 200f, 68f, () => _app.RequestResultExit(ResultExitKind.Menu), BtnStyle.Ghost, 23);
            }
            _resultAnimator = root.gameObject.AddComponent<ResultRevealAnimator>();
            _resultAnimator.Init(root, scoreText, r, accent);
        }

        public string DevResultAnimatorProbe()
        {
            return _resultAnimator != null ? _resultAnimator.Probe() : "no-animator";
        }

        public bool IsResultExitTransitionActive => _resultExitAnimator != null && _resultExitAnimator.isActiveAndEnabled;

        public void PlayResultExitTransition(Action onMidpoint, Action onFinished)
        {
            if (_resultExitAnimator != null) return;
            var fxRoot = UiKit.Stretch(_canvasRoot, "ResultExitFx");
            fxRoot.SetAsLastSibling();
            var animator = fxRoot.gameObject.AddComponent<ResultExitAnimator>();
            _resultExitAnimator = animator;
            animator.Init(OutcomeColor(_resultWasFailed), onMidpoint, () =>
            {
                _resultExitAnimator = null;
                if (onFinished != null) onFinished();
            });
        }

        public string DevResultExitProbe()
        {
            return _resultExitAnimator != null ? _resultExitAnimator.Probe() : "none";
        }
        private void AddResultStat(RectTransform panel, string label, string value, float x, float y, float w, float h, Color accent)
        {
            var rt = UiKit.TL(panel, "Stat_" + label, x, y, w, h);
            UiKit.Round(rt, new Color(0.028f, 0.046f, 0.115f, 0.86f), false);
            UiKit.AddOutline(rt, new Color(accent.r * 0.5f, accent.g * 0.5f, accent.b * 0.5f, 0.55f));
            UiKit.LabelBL(rt, "Val", value, 20, 12, w - 40, 48, 38, accent, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.LabelTR(rt, "Lbl", label, 18, 22, w - 36, 28, 18, Palette.Muted, TextAnchor.MiddleRight);
        }

        // ==================================================================
        // Beginner tutorial (guide pages + 4-mode practice)
        // ==================================================================

        public void ShowTutorial(int page)
        {
            if (_app == null) return;
            ClearOverlay();
            var root = UiKit.Stretch(_overlayRoot, "TutorialOverlay");
            var dim = UiKit.Stretch(root, "Dim");
            UiKit.AddImage(dim, new Color(0.008f, 0.012f, 0.04f, 0.88f), false, true);
            var panel = UiKit.Center(root, "TutorialPanel", 0, 0, 1300, 940);
            UiKit.Round(panel, new Color(0.05f, 0.076f, 0.17f, 0.99f), true);
            UiKit.AddOutline(panel, new Color(0.3f, 0.43f, 0.8f, 0.85f));
            var accentBar = UiKit.TL(panel, "Accent", 46, 36, 6, 62);
            UiKit.Round(accentBar, Palette.Cyan, false);
            UiKit.LabelTL(panel, "Title", "新手教程", 68, 28, 500, 60, 46, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(panel, "Sub", "B E G I N N E R ' S   G U I D E   /   从第一次挥刃到完整通关", 70, 86, 900, 28, 18, Palette.Cyan,
                TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.MakeIconButton(panel, "TutClose", "×", 1, 1, 1, 1, -32, -24, 54, 54, () => _app.CloseOverlay(), BtnStyle.Ghost, 34);

            UiKit.LabelTL(panel, "H1", "选择一种键位模式，开始完整实机教程", 68, 128, 1100, 46, 32, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(panel, "Intro", "点击下面任意一张大卡片，就会以该模式开始。教程中字幕直接显示在游戏画面上，音乐和游戏全程不暂停；讲解期间不会出现音符。",
                68, 174, 1160, 30, 20, Palette.Muted);
            string[] names = { "A  键盘移动 · 鼠标挥刃", "B  鼠标移动 · 键盘挥刃", "C  键盘移动 · 键盘挥刃", "D  鼠标移动 · 鼠标挥刃" };
            string[] descs = {
                "默认模式。A / ← / D / → 横移；鼠标左键 = 蓝刃，右键 = 红刃。",
                "移动鼠标左右横移（指针会锁定）；键盘 Q = 蓝刃，E = 红刃。",
                "左手 A / ← / D / → 横移，右手 J = 蓝刃，L = 红刃。全程只用键盘，左右手分工。",
                "移动鼠标左右横移（指针锁定）；鼠标左 / 右键挥刃。"
            };
            string[] keys = { "A/←  D/→  ·  鼠标左键 / 右键", "鼠标左右移动  ·  Q / E", "A/←  D/→  ·  J / L", "鼠标左右移动  ·  鼠标左键 / 右键" };
            for (int i = 0; i < 4; i++)
            {
                int mode = i;
                float cx = 64f + (i % 2) * 596f;
                float cy = 214f + (i / 2) * 248f;
                var card = UiKit.TL(panel, "TutModeCard" + i, cx, cy, 580f, 230f);
                Color mc = i == 0 ? Palette.Cyan : (i == 1 ? Palette.Gold : (i == 2 ? new Color(0.55f, 0.80f, 1f) : new Color(0.80f, 0.63f, 1f)));
                var bg = UiKit.Round(card, new Color(0.03f, 0.05f, 0.125f, 0.95f), true);
                UiKit.AddOutline(card, new Color(mc.r, mc.g, mc.b, 0.65f));
                UiKit.LabelTL(card, "Name", names[i], 24, 16, 530, 40, 26, mc, TextAnchor.MiddleLeft, FontStyle.Bold);
                var dd = UiKit.LabelTL(card, "Desc", descs[i], 24, 60, 530, 72, 21, new Color(0.82f, 0.87f, 0.97f), TextAnchor.UpperLeft, FontStyle.Normal, true);
                dd.lineSpacing = 1.10f;
                UiKit.LabelTL(card, "ModeKeyHint", keys[i], 24, 138, 400, 26, 17, Palette.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
                UiKit.LabelTR(card, "StartHint", "点击卡片开始完整教程  ▸", 24, 182, 360, 34, 21, mc, TextAnchor.MiddleRight, FontStyle.Bold);
                var btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.transition = Selectable.Transition.None;
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                btn.onClick.AddListener(() => _app.StartTutorialPractice(mode));
                var fx = card.gameObject.AddComponent<UiButtonFx>();
                fx.Bind(btn, bg, new Color(0.03f, 0.05f, 0.125f, 0.95f));
            }
            UiKit.LabelTL(panel, "ModeFoot", "键位可在「设置」里修改；移动灵敏度对四种模式通用。选哪种都可以完成整段教程。", 70, 742, 1160, 30, 20, Palette.Muted);
            UiKit.LabelTL(panel, "ModeFoot2", "教程内容：左右移动 → 地形变化（飞走 / 下沉 / 左右平移）→ 跳板 → 蓝音符 → 红音符 → 红蓝双押 → 长条 → 综合段 → 结语", 70, 780, 1160, 30, 19, Palette.Dim);
            UiKit.LabelTL(panel, "ModeFoot3", "教程结束后会回到结算页；可以随时按 Esc 暂停/退出，音乐不会因为字幕而停下。", 70, 816, 1160, 30, 19, Palette.Dim);
        }
        // Character skin picker: original navy maid and winter whale-girl
        // ==================================================================

        private string HeroSkinLabel()
        {
            return _app != null && _app.SkinId == "whale_winter" ? "冬装鲸鱼娘" : "鲸鱼娘";
        }

        /// <summary>v50: EquipSkin updates the menu caption live even while the skin picker is still open.</summary>
        public void RefreshHeroSkinLabel()
        {
            var go = GameObject.Find("TagText");
            if (go == null) return;
            var txt = go.GetComponent<Text>();
            if (txt != null) txt.text = HeroSkinLabel() + "  点击更换皮肤 ▸";
        }

        public void ShowSkinPicker()
        {
            if (_app == null) return;
            ClearOverlay();
            var root = UiKit.Stretch(_overlayRoot, "SkinOverlay");
            var dim = UiKit.Stretch(root, "Dim");
            UiKit.AddImage(dim, new Color(0.008f, 0.012f, 0.04f, 0.86f), false, true);
            var panel = UiKit.Center(root, "SkinPanel", 0, 0, 1140, 760);
            UiKit.Round(panel, new Color(0.045f, 0.069f, 0.16f, 0.995f), true);
            UiKit.AddOutline(panel, new Color(0.30f, 0.43f, 0.8f, 0.85f));
            var accentBar = UiKit.TL(panel, "Accent", 42, 34, 6, 62);
            UiKit.Round(accentBar, Palette.Cyan, false);
            UiKit.LabelTL(panel, "Title", "角色皮肤", 64, 24, 500, 60, 46, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(panel, "Sub", "C H A R A C T E R   S K I N   /   鲸鱼娘", 66, 86, 760, 28, 18, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.MakeIconButton(panel, "SkinClose", "×", 1, 1, 1, 1, -32, -24, 54, 54, () => _app.CloseOverlay(), BtnStyle.Ghost, 34);

            string[] ids = { "whale_default", "whale_winter" };
            string[] titles = { "初始造型 蓝发鲸鱼娘", "冬装鲸鱼娘" };
            string[] portraits = { "fish_portrait", "fish_winter_portrait" };
            string[] descs =
            {
                "蓝发鲸鱼娘 + 女仆裙基础造型。\n左手蓝刃、右手红刃，配鲸鱼发饰与尾巴。",
                "毛绒鲸鱼帽、浅蓝围巾与奶白冬装外套。\n一蓝一红冰晶双刃，挥砍带同色弯月斩击。"
            };
            for (int i = 0; i < ids.Length; i++)
            {
                string skinId = ids[i];
                bool equipped = _app.SkinId == skinId;
                Color accent = i == 0 ? Palette.Cyan : new Color(1f, 0.72f, 0.44f);
                var card = UiKit.TL(panel, "SkinCard" + i, 60 + i * 520, 138, 500, 510);
                var bg = UiKit.Round(card, equipped ? new Color(0.075f, 0.12f, 0.25f, 0.99f) : new Color(0.043f, 0.064f, 0.15f, 0.96f), true);
                UiKit.AddOutline(card, equipped ? accent : new Color(0.24f, 0.34f, 0.56f, 0.8f));
                var cardBtn = card.gameObject.AddComponent<Button>();
                cardBtn.targetGraphic = bg; cardBtn.transition = Selectable.Transition.None;
                cardBtn.onClick.AddListener(() => { _app.EquipSkin(skinId); ShowSkinPicker(); });
                var fx = card.gameObject.AddComponent<UiButtonFx>(); fx.Bind(cardBtn, bg, new Color(0.043f, 0.064f, 0.15f, 0.96f));
                var portraitFrame = UiKit.TL(card, "SkinPortraitFrame" + i, 85, 14, 330, 330);
                // The nine-slice outline is painted a few pixels inside its rect. Keep the artwork itself inset so its
                // rounded background can never peek past the visible frame (v51 fixes the v49 report).
                var portrait = UiKit.TL(portraitFrame, "SkinPortrait" + i, 12, 12, 306, 306);
                UiKit.AddRoundedCover(portrait, ArtLib.Spr(portraits[i]), 16f);
                UiKit.AddOutline(portraitFrame, equipped ? accent : new Color(0.28f, 0.42f, 0.7f, 0.7f));
                UiKit.LabelTL(card, "SkinName" + i, titles[i], 20, 344, 460, 42, i == 0 ? 28 : 31, equipped ? accent : Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
                UiKit.LabelTL(card, "SkinDesc" + i, descs[i], 26, 386, 448, 64, 18, new Color(0.82f, 0.87f, 0.97f), TextAnchor.UpperCenter, FontStyle.Normal, true);
                UiKit.MakeButton(card, "SkinEquip" + i, equipped ? "当前使用中 ✓" : "装备此皮肤", 0, 1, 0, 1, 102, -438, 296, 54,
                    () => { _app.EquipSkin(skinId); ShowSkinPicker(); }, equipped ? BtnStyle.Cyan : BtnStyle.Primary, 23);
            }
            UiKit.LabelTL(panel, "SkinTip", "已拥有 2 套皮肤，点击卡片或下方按钮装备；菜单形象和谱面 3D 会一起切换。", 64, 674, 760, 32, 18, Palette.Muted);
            UiKit.MakeButton(panel, "SkinDone", "完成", 0, 1, 0, 1, 884, -660, 208, 62, () => _app.CloseOverlay(), BtnStyle.Primary, 24);
        }
        public string DevV48SkinProbe()
        {
            return "skin=" + (_app != null ? _app.SkinId : "?") + " card0=" + (GameObject.Find("SkinCard0") != null) +
                   " card1=" + (GameObject.Find("SkinCard1") != null) +
                   " winterEquip=" + (GameObject.Find("SkinEquip1") != null ? GameObject.Find("SkinEquip1").GetComponentInChildren<Text>().text : "missing");
        }

        public string DevV50HeroTag()
        {
            var go = GameObject.Find("TagText");
            if (go == null) return "missing";
            var txt = go.GetComponent<Text>();
            return txt != null ? txt.text : "no-text";
        }

        /// <summary>Small toast strip at the bottom of the screen (used by the chart editor).</summary>
        public void Toast(string message, Color? color = null)
        {
            // Not implemented as a persistent manager here; chart editor owns its own status label.
        }
    }

    /// <summary>v60: full-screen Complete/qualification/Failed transition followed by staggered result reveal and score roll-up.</summary>
    public class ResultRevealAnimator : MonoBehaviour
    {
        private class Module
        {
            public CanvasGroup group;
            public RectTransform rt;
            public Vector2 basePos;
            public float delay;
        }

        private CanvasGroup _transition;
        private RectTransform _heroRt, _subRt, _lineRt;
        private Text _hero, _sub, _scoreText;
        private readonly List<Module> _modules = new List<Module>();
        private Color _completeColor, _fullComboColor, _allPerfectColor, _failedColor;
        private int _targetScore, _displayedScore;
        private float _time;
        private bool _failed, _fullCombo, _allPerfect;
        private string _heroWord = "Complete";
        private string _subWord = "";

        public void Init(RectTransform root, Text scoreText, ResultData r, Color outcomeColor)
        {
            _scoreText = scoreText;
            _targetScore = Mathf.Clamp(r.score, 0, 9999999);
            _failed = r.failed;
            _fullCombo = r.fullCombo;
            _allPerfect = r.fullCombo && r.totalNotes > 0 && r.perfect == r.totalNotes && r.great == 0 && r.good == 0 && r.bad == 0 && r.miss == 0;
            _completeColor = Palette.Gold;
            _fullComboColor = GameUi.RankColor("V", true);
            _allPerfectColor = GameUi.RankColor("V+", false);
            _failedColor = Palette.Red;
            if (_scoreText != null) _scoreText.text = "0000000";

            var overlayRt = UiKit.Stretch(root, "ResultTransition");
            _transition = overlayRt.gameObject.AddComponent<CanvasGroup>();
            _transition.alpha = 0f; _transition.blocksRaycasts = true; _transition.interactable = false;
            UiKit.AddImage(overlayRt, new Color(0.006f, 0.010f, 0.035f, 1f), false, true);
            var glowRt = UiKit.Center(overlayRt, "ResultTransitionGlow", 0, 30, 1050, 520);
            var glow = UiKit.AddImage(glowRt, new Color(outcomeColor.r, outcomeColor.g, outcomeColor.b, 0.18f), false, false, ArtLib.Spr("glow_soft"));
            glow.preserveAspect = true;
            _heroRt = UiKit.Center(overlayRt, "ResultTransitionHero", 0, 30, 1500, 190);
            _hero = UiKit.AddText(_heroRt, "Complete", 112, outcomeColor, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            _subRt = UiKit.Center(overlayRt, "ResultTransitionSub", 0, -92, 1200, 46);
            _sub = UiKit.AddText(_subRt, "", 24, Palette.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, false, ArtLib.FontNum);
            _lineRt = UiKit.Center(overlayRt, "ResultTransitionLine", 0, -126, 420, 4);
            UiKit.AddImage(_lineRt, outcomeColor, false, false);
            overlayRt.SetAsLastSibling();

            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i) as RectTransform;
                if (child == null || child == overlayRt) continue;
                string n = child.name;
                if (n == "Dim" || n == "TopAccent" || n == "ResultGlow") continue;
                var cg = child.gameObject.GetComponent<CanvasGroup>();
                if (cg == null) cg = child.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0f; cg.interactable = false; cg.blocksRaycasts = false;
                _modules.Add(new Module { group = cg, rt = child, basePos = child.anchoredPosition, delay = ModuleDelay(n, i) });
            }
        }

        private static float ModuleDelay(string n, int index)
        {
            if (n == "ResultKicker" || n == "ResultStatus" || n == "Headline" || n == "Subline") return 1.08f + index * 0.045f;
            if (n == "ResultCover") return 1.15f;
            if (n == "SongTitle" || n == "SongArtist" || n == "SongDiff" || n == "ResultBadge") return 1.22f + index * 0.030f;
            if (n == "ScoreKicker" || n == "ScoreBig" || n == "NewBestBadge") return 1.18f + index * 0.035f;
            if (n == "ComboKicker" || n == "MaxComboBig") return 1.28f + index * 0.035f;
            if (n == "RankCircle" || n == "RankCaption") return 1.34f;
            if (n.StartsWith("JudgeCard_")) return 1.42f + index * 0.055f;
            if (n == "Retry" || n == "BackSelect" || n == "BackMenu" || n == "BackToEditor" || n == "RetryTest" || n == "TestToMenu") return 1.72f;
            return 1.20f;
        }

        private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        private void Update()
        {
            _time += Time.unscaledDeltaTime;
            float t = _time;
            if (_transition != null)
            {
                float fadeIn = Smooth(t / 0.14f);
                float fadeOut = 1f - Smooth((t - 1.18f) / 0.34f);
                _transition.alpha = fadeIn * fadeOut;
                _transition.blocksRaycasts = fadeOut > 0.02f;
                if (fadeOut <= 0f && _transition.gameObject.activeSelf) _transition.gameObject.SetActive(false);
            }

            Color hc; float stageStart;
            if (_failed)
            {
                _heroWord = "Failed"; _subWord = "RUN FAILED  /  中途跌落"; hc = _failedColor; stageStart = 0.12f;
            }
            else if (_allPerfect)
            {
                _heroWord = "All Perfect"; _subWord = "ALL PERFECT  /  全 Perfect"; hc = _allPerfectColor; stageStart = 0.10f;
            }
            else if (_fullCombo)
            {
                _heroWord = "Full Combo"; _subWord = "FULL COMBO  /  全连"; hc = _fullComboColor; stageStart = 0.10f;
            }
            else
            {
                _heroWord = "Complete"; _subWord = "STAGE COMPLETE  /  演奏完成"; hc = _completeColor; stageStart = 0.10f;
            }
            if (_hero != null)
            {
                _hero.text = _heroWord; _hero.color = hc;
                float pop = 1f - Mathf.Exp(-(t - stageStart) * 7.5f);
                _heroRt.localScale = Vector3.one * (0.84f + 0.16f * Smooth((t - stageStart) / 0.28f) + 0.025f * pop);
            }
            if (_sub != null) { _sub.text = _subWord; _sub.color = new Color(hc.r, hc.g, hc.b, 0.88f); }
            if (_lineRt != null) _lineRt.GetComponent<Image>().color = hc;

            for (int i = 0; i < _modules.Count; i++)
            {
                var m = _modules[i];
                float u = Smooth((t - m.delay) / 0.42f);
                m.group.alpha = u;
                m.group.interactable = u > 0.92f;
                m.group.blocksRaycasts = u > 0.92f;
                m.rt.anchoredPosition = m.basePos + new Vector2(0f, 24f * (1f - u));
            }

            const float rollStart = 1.18f, rollDuration = 1.35f;
            float p = Mathf.Clamp01((t - rollStart) / rollDuration);
            float roll = 1f - Mathf.Pow(1f - p, 3f); // fast first, then slows into the exact score
            _displayedScore = Mathf.RoundToInt(_targetScore * roll);
            if (_scoreText != null) _scoreText.text = _displayedScore.ToString("D7");
            if (p >= 1f) _displayedScore = _targetScore;
        }

        public string Probe()
        {
            return "t=" + _time.ToString("0.00") + " hero=" + _heroWord + " score=" + (_scoreText != null ? _scoreText.text : "?") +
                   " target=" + _targetScore + " transition=" + (_transition != null && _transition.gameObject.activeSelf) +
                   " modules=" + _modules.Count;
        }
    }

    /// <summary>v66: short blade-flash veil between the Result screen and its destination. The exit half
    /// lasts exactly as long as AudioManager.ResultFadeOutSeconds so the music dissolve is covered;
    /// the midpoint builds the destination while the veil is opaque, then reveals it.</summary>
    public class ResultExitAnimator : MonoBehaviour
    {
        private const float ExitSeconds = AudioManager.ResultFadeOutSeconds;
        private const float RevealSeconds = 0.24f;

        private CanvasGroup _group;
        private Image _veil, _glow, _slashA, _slashB, _hairline;
        private RectTransform _glowRt, _slashARt, _slashBRt, _hairRt;
        private Text _mark;
        private Color _accent;
        private float _t;
        private bool _midpointSent, _done;
        private Action _onMidpoint, _onFinished;

        public void Init(Color accent, Action onMidpoint, Action onFinished)
        {
            _accent = accent;
            _onMidpoint = onMidpoint;
            _onFinished = onFinished;
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 1f;
            _group.interactable = false;
            _group.blocksRaycasts = true;

            var veilRt = UiKit.Stretch(transform, "Veil");
            _veil = UiKit.AddImage(veilRt, new Color(0.006f, 0.010f, 0.035f, 0f), false, true);

            _glowRt = UiKit.Center(transform, "ExitGlow", 0f, 0f, 1500f, 460f);
            _glow = UiKit.AddImage(_glowRt, new Color(accent.r, accent.g, accent.b, 0f), false, false, ArtLib.Spr("glow_soft"));
            _glow.preserveAspect = true;

            _slashARt = UiKit.Center(transform, "ExitSlashA", 0f, 0f, 1320f, 7f);
            _slashA = UiKit.AddImage(_slashARt, new Color(accent.r, accent.g, accent.b, 0f), false, false);
            _slashARt.localRotation = Quaternion.Euler(0f, 0f, 18f);

            _slashBRt = UiKit.Center(transform, "ExitSlashB", 0f, 0f, 1320f, 3f);
            _slashB = UiKit.AddImage(_slashBRt, new Color(1f, 1f, 1f, 0f), false, false);
            _slashBRt.localRotation = Quaternion.Euler(0f, 0f, -18f);

            _hairRt = UiKit.Center(transform, "ExitHairline", 0f, 0f, 440f, 3f);
            _hairline = UiKit.AddImage(_hairRt, new Color(1f, 1f, 1f, 0f), false, false);
            _mark = UiKit.LabelCenter(transform, "ExitMark", "L U M E N   L E A P", 0f, -172f, 720f, 30f, 17f,
                new Color(accent.r, accent.g, accent.b, 0f), TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            ApplyExitPose(0f);
        }

        private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        private void ApplyExitPose(float u)
        {
            float e = Smooth(u);
            float pulse = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
            _veil.color = new Color(0.006f, 0.010f, 0.035f, e);
            _glow.color = new Color(_accent.r, _accent.g, _accent.b, 0.24f * pulse);
            _glowRt.localScale = Vector3.one * (0.72f + 0.38f * e);
            float swA = Smooth(u / 0.78f);
            float swB = Smooth((u - 0.08f) / 0.78f);
            _slashARt.localScale = new Vector3(Mathf.Max(0.001f, swA), 1f, 1f);
            _slashBRt.localScale = new Vector3(Mathf.Max(0.001f, swB), 1f, 1f);
            _slashA.color = new Color(_accent.r, _accent.g, _accent.b, 0.92f * pulse);
            _slashB.color = new Color(1f, 1f, 1f, 0.68f * pulse);
            _hairRt.sizeDelta = new Vector2(140f + 560f * e, 3f);
            _hairline.color = new Color(1f, 1f, 1f, 0.78f * pulse);
            _mark.color = new Color(_accent.r, _accent.g, _accent.b, 0.86f * pulse);
        }

        private void Update()
        {
            if (_done) return;
            _t += Mathf.Min(Mathf.Max(0f, Time.unscaledDeltaTime), 0.05f);
            if (!_midpointSent)
            {
                float u = Mathf.Clamp01(_t / ExitSeconds);
                ApplyExitPose(u);
                if (u < 1f) return;
                _veil.color = new Color(0.006f, 0.010f, 0.035f, 1f);
                _glow.color = new Color(_accent.r, _accent.g, _accent.b, 0f);
                _slashA.color = new Color(_accent.r, _accent.g, _accent.b, 0f);
                _slashB.color = new Color(1f, 1f, 1f, 0f);
                _hairline.color = new Color(1f, 1f, 1f, 0f);
                _mark.color = new Color(_accent.r, _accent.g, _accent.b, 0f);
                _midpointSent = true;
                if (_onMidpoint != null) _onMidpoint();
                return;
            }
            float r = Mathf.Clamp01((_t - ExitSeconds) / RevealSeconds);
            _group.alpha = 1f - Smooth(r);
            if (r >= 1f) Finish();
        }

        private void Finish()
        {
            if (_done) return;
            _done = true;
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            var cb = _onFinished;
            _onFinished = null;
            _onMidpoint = null;
            if (cb != null) cb();
            Destroy(gameObject);
        }

        public string Probe()
        {
            string phase = _done ? "done" : (_midpointSent ? "reveal" : "exit");
            return "t=" + _t.ToString("0.000") + " phase=" + phase + " mid=" + _midpointSent + " done=" + _done +
                   " veil=" + _veil.color.a.ToString("0.000") + " alpha="+_group.alpha.ToString("0.000") +
                   " slash=" + _slashARt.localScale.x.ToString("0.000");
        }
    }
}
