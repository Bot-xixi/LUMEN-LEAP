using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LumenLeap
{
    /// <summary>Builds and presents every screen outside gameplay (menu, song select, modals).</summary>
    public class GameUi
    {
        private GameApp _app;
        private RectTransform _canvasRoot, _screenRoot, _overlayRoot, _hudHolder;
        private HudUi _hud = new HudUi();
        private int _songPage;
        private int _lastPageCount = 1;
        private int _songSortMode = 0;
        private bool _songSortDesc = false;
        private float _songScroll = 0f;
        private float _songMaxScroll = 0f;
        private RectTransform _songListContent;
        private Text _songScrollLabel;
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

            UiKit.LabelTL(root, "BuildTag", "ORIGINAL RHYTHM RUNNER   /   v1.0", 86, 337, 560, 28, 18, Palette.Cyan,
                TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);

            UiKit.MakeButton(root, "PlayButton", "选曲 / 开始演奏   ▶", 0, 1, 0, 1, 84, -390, 520, 86,
                () => _app.OpenSongSelect(), BtnStyle.Primary, 33);
            UiKit.MakeButton(root, "TutorialButton", "新手教程", 0, 1, 0, 1, 84, -492, 252, 68,
                () => _app.OpenTutorial(), BtnStyle.Secondary, 27);
            UiKit.MakeButton(root, "LabButton", "制谱工坊", 0, 1, 0, 1, 352, -492, 252, 68,
                () => _app.OpenEditorForSelected(), BtnStyle.Secondary, 27);
            UiKit.MakeButton(root, "HowToButton", "玩法说明", 0, 1, 0, 1, 84, -574, 252, 64,
                () => _app.OpenHowTo(), BtnStyle.Ghost, 26);
            UiKit.MakeButton(root, "SettingsButton", "设置", 0, 1, 0, 1, 352, -574, 252, 64,
                () => _app.OpenSettings(), BtnStyle.Ghost, 26);
            UiKit.MakeButton(root, "QuitButton", "退出游戏", 0, 1, 0, 1, 84, -652, 520, 54,
                () => _app.QuitGame(), BtnStyle.Ghost, 22);

            // Selected chart card (clickable)
            Color accent = GameConstants.Hex(chart.colorHex);
            var card = UiKit.TL(root, "SelectedChartCard", 84, 746, 590, 286);
            var cardBg = UiKit.Round(card, new Color(0.048f, 0.074f, 0.17f, 0.95f), true);
            UiKit.AddOutline(card, new Color(accent.r, accent.g, accent.b, 0.62f));
            var bar = UiKit.TL(card, "AccentBar", 14, 24, 6, 238);
            UiKit.Round(bar, accent, false);
            UiKit.LabelTL(card, "NowLabel", "当 前 曲 目   /   NOW SELECTED", 34, 16, 500, 26, 18, Palette.Cyan,
                TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.LabelTL(card, "CardTitle", chart.title, 34, 44, 530, 52, 37, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            var sub = UiKit.LabelTL(card, "CardSub", chart.subtitle + "  ·  " + Mathf.RoundToInt(chart.bpm) + " BPM", 34, 93, 530, 28, 20, accent,
                TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.Pill(card, "DiffPill", chart.difficulty, 0, 1, 0, 1, 34, -130, 112, 36, accent, 20);
            UiKit.LabelTL(card, "Artist", chart.artist, 158, 127, 400, 34, 20, Palette.Muted);
            UiKit.Separator(card, 34, 172, 522, new Color(0.28f, 0.38f, 0.68f, 0.38f));
            if (best != null && best.hasRecord)
            {
                UiKit.LabelTL(card, "BestLbl", "最佳成绩", 34, 186, 120, 32, 20, Palette.Muted);
                UiKit.LabelTL(card, "BestScore", best.score.ToString("N0"), 144, 181, 240, 44, 34, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
                UiKit.LabelTL(card, "BestAcc", "准确率 " + (best.accuracy * 100f).ToString("0.0") + "%" + (best.fullCombo ? "  ·  FC" : ""), 34, 228, 380, 30, 20, Palette.Muted);
                UiKit.LabelTR(card, "BestRank", "评级 " + best.rank, 32, 184, 160, 38, 23, RankColor(best.rank, best.fullCombo), TextAnchor.MiddleRight, FontStyle.Bold, false, ArtLib.FontNum);
            }
            else
            {
                UiKit.LabelTL(card, "NoBest", "尚未留下成绩", 34, 186, 300, 38, 27, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiKit.LabelTL(card, "NoBestHint", "点击卡片查看所有曲目，去创造第一条光轨。", 34, 226, 500, 30, 20, Palette.Muted);
            }
            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = cardBg;
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(() => _app.OpenSongSelect());
            var fx = card.gameObject.AddComponent<UiButtonFx>();
            fx.Bind(btn, cardBg, new Color(0.048f, 0.074f, 0.17f, 0.95f));

            // hero caption on the right side, over the 3D scene's lower-right corner
            var heroTag = UiKit.Rect(root, "HeroTag", 1f, 0f, 1f, 0f, -58, 38, 390, 64);
            var heroBg = UiKit.Round(heroTag, new Color(0.03f, 0.05f, 0.13f, 0.72f), true);
            UiKit.AddOutline(heroTag, new Color(0.3f, 0.4f, 0.7f, 0.55f));
            var dotB = UiKit.Center(heroTag, "dotB", -170, 0, 14, 14);
            UiKit.AddImage(dotB, Palette.Cyan, false, false, ArtLib.Circle);
            var dotR = UiKit.Center(heroTag, "dotR", -150, 0, 14, 14);
            UiKit.AddImage(dotR, Palette.Red, false, false, ArtLib.Circle);
            UiKit.LabelAt(heroTag, "TagText", "鲸鱼娘 · 点击更换皮肤 ▸", 0.5f, 0.5f, 0.5f, 0.5f, 8, 0, 350, 44, 21, Palette.Text, TextAnchor.MiddleCenter);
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

        public void ScrollSongList(float delta)
        {
            float next = Mathf.Clamp(_songScroll + delta, 0f, _songMaxScroll);
            if (Mathf.Abs(next - _songScroll) < 0.01f) return;
            _songScroll = next;
            if (_songListContent != null) _songListContent.anchoredPosition = new Vector2(0f, _songScroll);
            if (_songScrollLabel != null) _songScrollLabel.text = "滚动位置 " + Mathf.RoundToInt(_songScroll) + " / " + Mathf.RoundToInt(_songMaxScroll) + " px   ·   鼠标滚轮或 ▲▼";
        }

        private void SetSongSortMode(int mode)
        {
            _songSortMode = Mathf.Clamp(mode, 0, 2);
            _songSortDesc = false;
            _songScroll = 0f;
            ShowSongSelect(SaveSystem.LoadAllCharts(), _app.SelectedChart);
        }

        private void ToggleSongSortDir()
        {
            _songSortDesc = !_songSortDesc;
            _songScroll = 0f;
            ShowSongSelect(SaveSystem.LoadAllCharts(), _app.SelectedChart);
        }

        private static ChartData DefaultChartForGroup(SongGroupView g)
        {
            ChartData fallback = g.charts.Count > 0 ? g.charts[g.charts.Count - 1] : null;
            for (int i = 0; i < g.charts.Count; i++)
                if (string.Equals(g.charts[i].difficultyKey, "high", StringComparison.OrdinalIgnoreCase)) return g.charts[i];
            return fallback;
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

            var root = UiKit.Stretch(_screenRoot, "SongSelect");
            var dim = UiKit.Stretch(root, "Dim");
            UiKit.AddImage(dim, new Color(0.018f, 0.027f, 0.078f, 0.92f), false, true);

            UiKit.LabelTL(root, "Title", "选择曲目", 70, 28, 500, 72, 56, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(root, "Sub", "S E L E C T   T R A C K   ·   C H O O S E   Y O U R   R I D E", 74, 96, 720, 28, 18, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.LabelTL(root, "Desc", groups.Count + " 首曲目 · " + charts.Count + " 张难度谱面 · 滚轮滚动 · 选择难度后开始演奏", 74, 132, 720, 26, 19, Palette.Muted);

            // ---- sort controls ----
            UiKit.LabelTL(root, "SortLabel", "排序", 1124, 58, 70, 36, 22, Palette.Muted, TextAnchor.MiddleRight);
            UiKit.MakeButton(root, "SortOrder", "默认顺序", 0, 1, 0, 1, 1204, -56, 132, 40, () => SetSongSortMode(0),
                _songSortMode == 0 ? BtnStyle.Cyan : BtnStyle.Ghost, 19);
            UiKit.MakeButton(root, "SortDiff", "按难度", 0, 1, 0, 1, 1344, -56, 118, 40, () => SetSongSortMode(1),
                _songSortMode == 1 ? BtnStyle.Cyan : BtnStyle.Ghost, 19);
            UiKit.MakeButton(root, "SortTitle", "按曲名", 0, 1, 0, 1, 1470, -56, 118, 40, () => SetSongSortMode(2),
                _songSortMode == 2 ? BtnStyle.Cyan : BtnStyle.Ghost, 19);
            UiKit.MakeButton(root, "SortDir", _songSortDesc ? "降序 ↓" : "升序 ↑", 0, 1, 0, 1, 1640, -56, 112, 40, () => ToggleSongSortDir(), BtnStyle.Secondary, 19);
            UiKit.LabelTL(root, "SortNow", "当前：" + (_songSortMode == 0 ? "默认顺序" : (_songSortMode == 1 ? "按难度值" : "按曲名")) + (_songSortDesc ? " · 降序" : " · 升序"),
                1204, 98, 560, 28, 17, Palette.Dim, TextAnchor.MiddleRight);

            // ---- scrolling list viewport ----
            const float viewX = 70f, viewY = 168f, viewW = 716f, viewH = 520f;
            var viewport = UiKit.TL(root, "SongListViewport", viewX, viewY, viewW, viewH);
            var mask = viewport.gameObject.AddComponent<RectMask2D>();
            var viewBg = UiKit.Stretch(viewport, "ListBg");
            UiKit.AddImage(viewBg, new Color(0.02f, 0.035f, 0.09f, 0.7f), false, false);
            const float rowH = 214f, rowInner = 196f;
            float contentH = Mathf.Max(viewH, groups.Count * rowH);
            _songMaxScroll = Mathf.Max(0f, contentH - viewH);
            _songScroll = Mathf.Clamp(_songScroll, 0f, _songMaxScroll);
            var content = UiKit.TL(viewport, "SongListContent", 0f, 0f, viewW, contentH);
            _songListContent = content;
            content.anchoredPosition = new Vector2(0f, _songScroll);
            int selGroup = -1;
            for (int gi = 0; gi < groups.Count; gi++)
                for (int ci = 0; ci < groups[gi].charts.Count; ci++)
                    if (groups[gi].charts[ci].id == selected.id) selGroup = gi;

            for (int gi = 0; gi < groups.Count; gi++)
            {
                var g = groups[gi];
                var gsel = gi == selGroup;
                ChartData any = DefaultChartForGroup(g);
                Color accent = GameConstants.Hex(any != null ? any.colorHex : "#3EDCFF");
                var row = UiKit.TL(content, "SongRow_" + gi, 0f, gi * rowH, viewW, rowInner);
                Color rowFill = gsel ? new Color(0.075f, 0.11f, 0.25f, 0.98f) : new Color(0.045f, 0.07f, 0.16f, 0.94f);
                var rowBg = UiKit.Round(row, rowFill, true);
                UiKit.AddOutline(row, gsel ? accent : new Color(0.22f, 0.31f, 0.56f, 0.8f));
                if (gsel)
                {
                    var stripe = UiKit.TL(row, "SelStripe", 0f, 22f, 5f, rowInner - 44f);
                    UiKit.Round(stripe, accent, false);
                }
                // cover thumbnail
                var thumb = UiKit.TL(row, "Thumb", 20f, 36f, 128f, 128f);
                string jname = string.IsNullOrEmpty(g.jacket) ? "logo" : g.jacket;
                var thumbImg = UiKit.AddImage(thumb, Color.white, false, false, ArtLib.Spr(jname));
                thumbImg.preserveAspect = true;
                UiKit.AddOutline(thumb, new Color(accent.r, accent.g, accent.b, 0.65f));
                // title / artist
                var ttl = UiKit.LabelTL(row, "Title", g.title, 170f, 18f, 480f, 52f, 40, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                ttl.resizeTextForBestFit = true; ttl.resizeTextMinSize = 24; ttl.resizeTextMaxSize = 40;
                UiKit.LabelTL(row, "Sub", (string.IsNullOrEmpty(any.subtitle) ? "ORIGINAL TRACK" : any.subtitle) + "  ·  " + any.artist, 172f, 68f, 500f, 26f, 18, accent,
                    TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
                UiKit.LabelTL(row, "Bpm", Mathf.RoundToInt(any.bpm) + " BPM   ·   " + Mathf.RoundToInt(any.lengthBeats * 60f / any.bpm) + " 秒", 172f, 96f, 300f, 24f, 17, Palette.Muted);
                for (int di = 0; di < g.charts.Count; di++)
                {
                    var dc = g.charts[di];
                    bool dsel = dc.id == selected.id;
                    UiKit.LabelTL(row, "DiffChip" + di, dc.difficulty + " " + dc.difficultyValue.ToString("0.0"), 172f + di * 108f, 136f, 104f, 34f, 24,
                        dsel ? accent : Palette.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
                }
                UiKit.LabelTR(row, "Counts", g.charts.Count + " 个难度   ·   " + (gsel ? "已选" : "点击选择"), 24f, 154f, 260f, 28f, 17f, gsel ? accent : Palette.Dim, TextAnchor.MiddleRight);
                var btn = row.gameObject.AddComponent<Button>();
                btn.targetGraphic = rowBg;
                btn.transition = Selectable.Transition.None;
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                ChartData picked = gsel ? selected : DefaultChartForGroup(g);
                btn.onClick.AddListener(() => _app.SelectChart(picked));
                var fx = row.gameObject.AddComponent<UiButtonFx>();
                fx.Bind(btn, rowBg, rowFill);
            }

            // scroll buttons + hint
            UiKit.MakeButton(root, "ScrollUp", "▲ 上滚", 0, 1, 0, 1, 70, -700, 126, 38, () => ScrollSongList(-130f), BtnStyle.Ghost, 18);
            UiKit.MakeButton(root, "ScrollDown", "▼ 下滚", 0, 1, 0, 1, 204, -700, 126, 38, () => ScrollSongList(130f), BtnStyle.Ghost, 18);
            _songScrollLabel = UiKit.LabelTL(root, "ScrollHint", "滚动位置 " + Mathf.RoundToInt(_songScroll) + " / " + Mathf.RoundToInt(_songMaxScroll) + " px   ·   鼠标滚轮或 ▲▼", 344, 702, 440, 34, 17, Palette.Dim);

            // ---- selected chart detail / jacket ----
            Color selAccent = GameConstants.Hex(selected.colorHex);
            var detailBg = UiKit.TL(root, "DetailBackplate", 818f, 132f, 1052f, 620f);
            UiKit.Round(detailBg, new Color(0.024f, 0.038f, 0.092f, 0.90f), false);
            UiKit.AddOutline(detailBg, new Color(0.22f, 0.31f, 0.56f, 0.75f));
            UiKit.LabelTL(root, "CoverLabel", "曲绘  /  JACKET", 830, 138, 500, 24, 16, Palette.Dim, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            var cover = UiKit.TL(root, "SelectedJacket", 830f, 168f, 400f, 400f);
            var coverImg = UiKit.AddImage(cover, Color.white, false, false, ArtLib.Spr(string.IsNullOrEmpty(selected.jacket) ? "logo" : selected.jacket));
            coverImg.preserveAspect = true;
            UiKit.AddOutline(cover, new Color(selAccent.r, selAccent.g, selAccent.b, 0.8f), 2f);
            // details to the right of the jacket
            UiKit.LabelTL(root, "SelSubtitle", string.IsNullOrEmpty(selected.subtitle) ? "ORIGINAL TRACK" : selected.subtitle, 1258f, 164f, 520f, 28f, 20, selAccent,
                TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            var selTitle = UiKit.LabelTL(root, "SelTitle", selected.title, 1256f, 192f, 560f, 64f, 50, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            selTitle.resizeTextForBestFit = true; selTitle.resizeTextMinSize = 30; selTitle.resizeTextMaxSize = 50;
            UiKit.LabelTL(root, "SelArtist", selected.artist, 1258f, 258f, 520f, 28f, 20, Palette.Muted);
            UiKit.LabelTL(root, "SelBpm", Mathf.RoundToInt(selected.bpm) + " BPM   ·   " + Mathf.RoundToInt(selected.lengthBeats * 60f / selected.bpm) + " 秒   ·   " + selected.notes.Length + " 光块 + " + selected.holds.Length + " 长条   ·   " + selected.pads.Length + " 跳板",
                1258f, 294f, 580f, 28f, 19, Palette.Muted);
            UiKit.LabelTL(root, "SelDiffLabel", "当前难度", 1258f, 334f, 160f, 28f, 20, Palette.Muted);
            UiKit.LabelTL(root, "SelDiffName", selected.difficulty, 1258f, 358f, 250f, 58f, 44, selAccent, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.LabelTL(root, "SelDiffNumLbl", "难度值", 1510f, 342f, 120f, 26f, 19, Palette.Muted);
            UiKit.LabelTL(root, "SelDiffNum", selected.difficultyValue.ToString("0.0"), 1508f, 360f, 220f, 64f, 52, Palette.Gold, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            var descText = UiKit.LabelTL(root, "SelDesc", selected.description, 1258f, 430f, 560f, 92f, 21, new Color(0.78f, 0.84f, 0.96f), TextAnchor.UpperLeft, FontStyle.Normal, true);
            descText.lineSpacing = 1.1f;
            var best = SaveSystem.GetBest(selected.id);
            if (best.hasRecord)
            {
                UiKit.LabelTL(root, "BestTag", "最佳成绩   " + best.score.ToString("N0") + "   ·   准确率 " + (best.accuracy * 100f).ToString("0.00") + "%   ·   最大连击 " + best.maxCombo, 1258f, 528f, 520f, 30f, 21, Palette.Muted);
                UiKit.LabelTL(root, "BestRank2", best.rank, 1258f, 554f, 140f, 64f, 52f, RankColor(best.rank, best.fullCombo), TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            }
            else UiKit.LabelTL(root, "BestNone", "这张谱面还没有最佳成绩", 1258f, 536f, 520f, 32f, 21, Palette.Dim);

            // difficulty buttons for the selected song
            var curGroup = groups[Mathf.Max(0, selGroup)];
            float dbx = 830f, dby = 630f;
            for (int di = 0; di < curGroup.charts.Count; di++)
            {
                var dc = curGroup.charts[di];
                bool dsel = dc.id == selected.id;
                UiKit.MakeButton(root, "DiffBtn" + di, dc.difficulty + "  ·  " + dc.difficultyValue.ToString("0.0"), 0, 1, 0, 1,
                    dbx + di * 232f, -dby, 222f, 66f, () => _app.SelectChart(dc), dsel ? BtnStyle.Cyan : BtnStyle.Secondary, 24);
            }
            UiKit.LabelTL(root, "DiffHint", "每个难度有独立谱面与最佳成绩；切换难度会立刻试听对应 BPM 的曲目。", 830f, 704f, 960f, 28f, 18, Palette.Dim);

            // ---- bottom actions ----
            UiKit.MakeButton(root, "StartSelected", "开始演奏   ▶", 0, 1, 0, 1, 830f, -900f, 380f, 78f,
                () => _app.PlaySelected(), BtnStyle.Primary, 33);
            UiKit.MakeButton(root, "EditSelected", "在制谱工坊中编辑", 0, 1, 0, 1, 1224f, -902f, 280f, 74f,
                () => _app.OpenEditorForSelected(), BtnStyle.Secondary, 24);
            UiKit.MakeButton(root, "BackMenu", "返回主菜单", 1, 1, 1, 1, -70f, -904f, 230f, 70f,
                () => _app.ReturnToMenu(), BtnStyle.Ghost, 24);
            UiKit.LabelTL(root, "HotkeyHint", "点击曲目 / 难度选择  ·  Enter 开始演奏  ·  Esc 返回  ·  滚轮滚动列表", 830f, 996f, 980f, 34f, 18, Palette.Dim, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
        }
        // Settings overlay
        // ==================================================================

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
            y += 86;
            AddSliderRow(panel, "奔跑速度", "开场采样：0.50×–3.00×（1.00× 时地砖为方形，随速度拉伸）", y, 0.5f, 3.0f, s.runSpeed, Palette.H("#6F8CFF"),
                v => { s.runSpeed = v; _app.ApplySettings(); }, v => v.ToString("0.00") + "×");
            y += 86;
            AddSliderRow(panel, "主音量", "总输出音量，同时影响音乐与全部音效", y, 0f, 1f, s.master, Palette.Blue,
                v => { s.master = v; _app.ApplySettings(); }, v => Mathf.RoundToInt(v * 100f) + "%");
            y += 86;
            AddSliderRow(panel, "音乐音量", "原曲与菜单试听音乐的音量", y, 0f, 1f, s.music, Palette.HotPink,
                v => { s.music = v; _app.ApplySettings(); }, v => Mathf.RoundToInt(v * 100f) + "%");
            y += 86;
            AddSliderRow(panel, "音效音量", "挥刃、命中、漏击与界面提示音", y, 0f, 1f, s.sfx, Palette.Red,
                v => { s.sfx = v; _app.ApplySettings(); }, v => Mathf.RoundToInt(v * 100f) + "%");
            y += 86;
            AddSliderRow(panel, "判定偏移", "按得太早 → 调低；总是太晚 → 调高（±120 ms）", y, -120f, 120f, s.offsetMs, Palette.Gold,
                v => { s.offsetMs = Mathf.Round(v / 5f) * 5f; _app.ApplySettings(); }, v =>
                {
                    int iv = Mathf.RoundToInt(v / 5f) * 5;
                    return (iv >= 0 ? "+" : "") + iv + " ms";
                }, true);
            UiKit.MakeButton(panel, "OffsetTestButton", "偏移测试 ▸", 0, 1, 0, 1, 874, -606, 146, 30, () => ShowOffsetTest(), BtnStyle.Cyan, 17);

            // ---- control scheme: 4 combinations of movement source x slash source ----
            UiKit.LabelTL(panel, "ModeLabel", "操作模式", 58, 640, 160, 36, 28, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            string[] modeLabels = { "A 键移·鼠刃", "B 鼠移·键刃", "C 键移·键刃", "D 鼠移·鼠刃" };
            for (int mi = 0; mi < 4; mi++)
            {
                int captured = mi;
                UiKit.MakeButton(panel, "Mode" + mi, modeLabels[mi], 0, 1, 0, 1, 252 + mi * 194, -642, 188, 44,
                    () => SetControlMode(captured), s.controlMode == mi ? BtnStyle.Cyan : BtnStyle.Secondary, 18);
            }
            UiKit.LabelTL(panel, "ModeHint", "A 键移+鼠刃 ｜ B 鼠移+键刃 ｜ C 键移+键刃 ｜ D 鼠移+鼠刃 · 移动灵敏度四模式通用", 58, 688, 964, 24, 17, Palette.Muted);

            // ---- key slots shown only for the selected mode's keyboard-controlled parts ----
            UiKit.LabelTL(panel, "KeyBindHint", "点击键位后按新键 · Esc 取消 · Backspace 清除 · 重复键互换", 500, 712, 520, 24, 16, Palette.Muted, TextAnchor.MiddleRight);
            string[] slotPrefix = { "左移 1", "左移 2", "右移 1", "右移 2", "蓝刃挥砍", "红刃挥砍" };
            bool needMoveKeys = !s.MoveByMouse;
            bool needSlashKeys = s.SlashByKeyboard;
            float keyY = 712f;
            if (needMoveKeys)
            {
                UiKit.LabelTL(panel, "KeyBindLabel", "移动键位（键盘移动）", 58, keyY, 360, 26, 22, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                for (int i = 0; i < 4; i++)
                {
                    int captured = i;
                    var style = _rebindSlot == i ? BtnStyle.Primary : BtnStyle.Secondary;
                    UiKit.MakeButton(panel, "Bind" + i, slotPrefix[i] + "  ·  " + SlotKeyLabel(i), 0, 1, 0, 1, 58 + i * 234, -(keyY + 27f), 224, 42,
                        () => BeginRebind(captured), style, 19);
                }
                keyY += 74f;
            }
            if (needSlashKeys)
            {
                UiKit.LabelTL(panel, "SlashBindLabel", "挥砍键位（键盘挥刃）", 58, keyY, 400, 26, 22, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                for (int i = 4; i < 6; i++)
                {
                    int captured = i;
                    var style = _rebindSlot == i ? BtnStyle.Primary : BtnStyle.Secondary;
                    UiKit.MakeButton(panel, "Bind" + i, slotPrefix[i] + "  ·  " + SlotKeyLabel(i), 0, 1, 0, 1, 58 + (i - 4) * 234, -(keyY + 27f), 224, 42,
                        () => BeginRebind(captured), style, 19);
                }
            }
            if (!needMoveKeys && !needSlashKeys)
            {
                UiKit.LabelTL(panel, "NoKeyNeeded", "D 模式：移动与挥刃都由鼠标操作，无需配置键盘键位。", 58, 742, 900, 40, 23, Palette.Muted, TextAnchor.MiddleLeft);
            }
            // footer
            UiKit.Separator(panel, 58, 898, 964, new Color(0.28f, 0.37f, 0.62f, 0.36f));
            UiKit.LabelTL(panel, "AutoSave", "所有修改立即生效并自动保存", 58, 920, 480, 34, 20, Palette.Muted);
            UiKit.MakeButton(panel, "ResetDefaults", "恢复默认", 1, 1, 1, 1, -260, -910, 180, 64,
                () =>
                {
                    s.sensitivity = 1.2f; s.runSpeed = 1f; s.master = 0.88f; s.music = 0.84f; s.sfx = 0.86f; s.offsetMs = 0f;
                    s.leftKey1 = "A"; s.leftKey2 = "LeftArrow"; s.rightKey1 = "D"; s.rightKey2 = "RightArrow";
                    s.controlMode = 0; s.slashBlue = "Q"; s.slashRed = "E";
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
                i == 4 ? s.slashBlue : s.slashRed;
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
                case 4: return s.slashBlue;
                default: return s.slashRed;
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
                case 4: s.slashBlue = v; break;
                default: s.slashRed = v; break;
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

        /// <summary>Grade colour: full combo is always purple; otherwise V+ blue, all other grades white.</summary>
        public static Color RankColor(string rank, bool fullCombo)
        {
            if (fullCombo) return new Color(0.72f, 0.52f, 1f);
            if (rank == "V+") return new Color(0.30f, 0.66f, 1f);
            return Palette.Text;
        }

        public void ShowResult(ResultData r)
        {
            ClearScreen();
            ClearOverlay();
            _hud.Hide();
            var root = UiKit.Stretch(_screenRoot, "Result");
            var dim = UiKit.Stretch(root, "Dim");
            UiKit.AddImage(dim, new Color(0.008f, 0.012f, 0.04f, 0.84f), false, true);
            Color accent = r.failed ? Palette.Red : GameConstants.Hex(r.chart.colorHex);
            Color rankCol = RankColor(r.RankLetter, r.fullCombo);
            var panel = UiKit.Center(root, "ResultPanel", 0, 0, 1200, 858);
            UiKit.Round(panel, new Color(0.05f, 0.075f, 0.17f, 0.995f), true);
            UiKit.AddOutline(panel, new Color(accent.r, accent.g, accent.b, 0.8f));

            // left: rank showcase
            var glow = UiKit.Center(panel, "RankGlow", -372, 76, 520, 520);
            var gImg = UiKit.AddImage(glow, new Color(rankCol.r, rankCol.g, rankCol.b, 0.16f), false, false, ArtLib.Spr("glow_soft"));
            var circle = UiKit.Center(panel, "RankCircle", -372, 78, 292, 292);
            UiKit.AddImage(circle, new Color(0.03f, 0.05f, 0.13f, 0.96f), false, false, ArtLib.Circle);
            var ring = UiKit.Center(circle, "RankRing", 0, 0, 300, 300);
            UiKit.AddImage(ring, rankCol, false, false, ArtLib.CircleOutline);
            var ring2 = UiKit.Center(circle, "RankRing2", 0, 0, 262, 262);
            UiKit.AddImage(ring2, new Color(rankCol.r, rankCol.g, rankCol.b, 0.32f), false, false, ArtLib.CircleOutline);
            var rankText = UiKit.LabelCenter(circle, "Rank", r.RankLetter, 0, 0, 280, 270, 206, rankCol, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.AddShadow(rankText, new Color(0, 0, 0, 0.5f), 0, -7);
            UiKit.LabelCenter(panel, "RankCaption", r.failed ? "本次评级  /  RANK" : "评级  /  RANK", -372, -98, 340, 28, 20, Palette.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, false, ArtLib.FontNum);
            var songTitle = UiKit.LabelAt(panel, "SongTitle", r.chart.title, 0.5f, 0.5f, 0.5f, 0.5f, -372, -160, 380, 48, 34, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.LabelCenter(panel, "SongArtist", r.chart.subtitle + "  ·  " + r.chart.artist, -372, -200, 390, 30, 18, Palette.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.Pill(panel, "SongDiff", r.chart.difficulty + "  ·  " + Mathf.RoundToInt(r.chart.bpm) + " BPM", 0.5f, 0.5f, 0.5f, 0.5f, -372, -248, 228, 38, accent, 20);
            if (r.isTest)
            {
                UiKit.Pill(panel, "TestTag", "制谱工坊试玩 · 不计入最佳成绩", 0.5f, 0.5f, 0.5f, 0.5f, -372, -304, 340, 36, Palette.HotPink, 18);
            }
            else if (r.newBest)
            {
                UiKit.Pill(panel, "NewBest", "NEW BEST  ·  新纪录", 0.5f, 0.5f, 0.5f, 0.5f, -372, -304, 248, 38, Palette.Gold, 20);
            }
            else if (r.fullCombo)
            {
                UiKit.Pill(panel, "Fc", "FULL COMBO  ·  全连", 0.5f, 0.5f, 0.5f, 0.5f, -372, -304, 248, 38, Palette.Cyan, 20);
            }

            // separator
            var sep = UiKit.TL(panel, "MidSep", 420, 48, 2, 760);
            UiKit.AddImage(sep, new Color(0.29f, 0.4f, 0.68f, 0.35f), false, false);

            // right: header
            UiKit.LabelTL(panel, "ResultKicker", r.failed ? "RUN FAILED  /  本次演奏" : (r.isTest ? "PLAYTEST COMPLETE  /  试玩完成" : "STAGE CLEAR  /  演奏完成"), 470, 34, 660, 28, 19, accent,
                TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            string headline = r.failed ? "坠入虚空" : (r.fullCombo ? "全连通关！" : "演奏完成");
            UiKit.LabelTL(panel, "Headline", headline, 468, 60, 500, 68, 50, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            string subline = r.failed ? (r.failReason + "。别灰心，再来一次，脚步会更稳。") :
                (r.fullCombo ? "没有一枚光块从刀尖溜走，这就是双刃的默契。" : "双刃已经记住了节拍，下一遍瞄准更高的准确率。");
            UiKit.LabelTL(panel, "Subline", subline, 470, 128, 680, 30, 21, r.failed ? new Color(1f, 0.72f, 0.8f) : Palette.Muted);

            // score
            UiKit.LabelTL(panel, "ScoreKicker", "总 得 分   /   S C O R E", 470, 174, 480, 26, 18, Palette.Muted,
                TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            var scoreText = UiKit.LabelTL(panel, "ScoreBig", r.score.ToString("N0"), 466, 196, 680, 98, 80, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.AddShadow(scoreText, new Color(0, 0, 0, 0.45f), 0, -5);
            UiKit.LabelTR(panel, "AccBig", "准确率  " + (r.accuracy * 100f).ToString("0.00") + "%", 40, 222, 300, 42, 28, accent, TextAnchor.MiddleRight, FontStyle.Bold);
            UiKit.LabelTR(panel, "MaxComboTop", "最大连击  " + r.maxCombo, 40, 264, 300, 30, 21, Palette.Muted, TextAnchor.MiddleRight);

            // stat tiles (v2: 3 columns — P/GREAT/GOOD, BAD/MISS/NOTES — then max combo / combo score)
            float sx = 466f, sy = 318f;
            AddResultStat(panel, "PERFECT · 100%", r.perfect.ToString(), sx, sy, 214, 90, Palette.Gold);
            AddResultStat(panel, "GREAT · 80%", r.great.ToString(), sx + 226, sy, 214, 90, Palette.Cyan);
            AddResultStat(panel, "GOOD · 65%", r.good.ToString(), sx + 452, sy, 214, 90, new Color(0.86f, 0.9f, 1f));
            AddResultStat(panel, "BAD · 0%", r.bad.ToString(), sx, sy + 100, 214, 90, new Color(1f, 0.72f, 0.42f));
            AddResultStat(panel, "MISS · 0%", r.miss.ToString(), sx + 226, sy + 100, 214, 90, new Color(1f, 0.43f, 0.53f));
            AddResultStat(panel, "音符总数 / NOTES", r.totalNotes.ToString(), sx + 452, sy + 100, 214, 90, Palette.Muted);
            int comboScore = Mathf.RoundToInt(50000f * r.maxCombo / Mathf.Max(1, r.totalNotes));
            AddResultStat(panel, "最大连击 / MAX COMBO", r.maxCombo.ToString(), sx, sy + 200, 330, 90, Palette.Muted);
            AddResultStat(panel, "连击分 / COMBO SCORE", comboScore.ToString("N0") + " / 50,000", sx + 340, sy + 200, 330, 90, accent);

            // commentary box
            var msg = UiKit.TL(panel, "MessageBox", 466, 656, 686, 66);
            UiKit.Round(msg, new Color(0.028f, 0.046f, 0.115f, 0.8f), false);
            UiKit.AddOutline(msg, new Color(accent.r * 0.5f, accent.g * 0.5f, accent.b * 0.5f, 0.6f));
            string msgText;
            if (r.failed) msgText = "已命中 " + (r.perfect + r.great + r.good) + " 枚光块 · 掉入虚空前连击 " + r.maxCombo + " · 再试一次即可把落点记牢。";
            else if (r.fullCombo) msgText = r.perfect == r.totalNotes
                ? "全连达成！" + r.totalNotes + " 枚光块全部 Perfect，双刃合一，无懈可击。"
                : "全连达成！" + r.totalNotes + " 枚光块全部命中。试着把 Perfect 比例再推高一点。";
            else msgText = "命中 " + (r.perfect + r.great + r.good) + " / " + r.totalNotes + " 枚光块，其中 BAD " + r.bad + "、MISS " + r.miss + "。BAD 与 MISS 准确率记 0。";
            UiKit.LabelTL(msg, "Text", msgText, 18, 15, 650, 36, 21, new Color(0.8f, 0.86f, 0.97f));

            // buttons
            if (r.isTest)
            {
                UiKit.MakeButton(panel, "BackToEditor", "返回制谱器", 1, 1, 1, 1, -704, -756, 224, 68, () => _app.ReturnToEditor(), BtnStyle.Primary, 26);
                UiKit.MakeButton(panel, "RetryTest", "再试一次", 1, 1, 1, 1, -466, -756, 222, 68, () => _app.RetryRun(), BtnStyle.Secondary, 25);
                UiKit.MakeButton(panel, "TestToMenu", "主菜单", 1, 1, 1, 1, -242, -760, 200, 62, () => _app.ReturnToMenu(), BtnStyle.Ghost, 23);
            }
            else
            {
                UiKit.MakeButton(panel, "Retry", "再来一次", 1, 1, 1, 1, -704, -756, 224, 68, () => _app.RetryRun(), BtnStyle.Primary, 27);
                UiKit.MakeButton(panel, "BackSelect", "选择曲目", 1, 1, 1, 1, -466, -756, 222, 68, () => _app.ReturnToSongSelect(), BtnStyle.Secondary, 26);
                UiKit.MakeButton(panel, "BackMenu", "主菜单", 1, 1, 1, 1, -242, -760, 200, 62, () => _app.ReturnToMenu(), BtnStyle.Ghost, 23);
            }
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

        private int _tutorialPage = 0;

        public void ShowTutorial(int page)
        {
            if (_app == null) return;
            _tutorialPage = Mathf.Clamp(page, 0, 3);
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

            if (_tutorialPage == 0)
            {
                UiKit.LabelTL(panel, "H1", "先学会看谱，再迎着节拍挥刃", 68, 148, 900, 54, 38, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                string body =
                    "1. 光块来到你面前的一瞬间，用对应颜色的光剑击中它。\n" +
                    "   蓝色光块 → 蓝刃（左手）；红色光块 → 红刃（右手）。\n\n" +
                    "2. 判定窗口：Perfect ±60ms ／ Great ±100ms ／ Good ±160ms ／ BAD ±180ms。\n" +
                    "   超过 ±180ms 仍未击中 → MISS。用错颜色仍会击碎光块，但判定降一级。\n\n" +
                    "3. 你脚下的光轨会不断向前延伸；跑过的地砖会消失，别掉出边缘。\n\n" +
                    "4. 长条 HOLD：在起点按住对应手，并留在那一列直到尾端。\n" +
                    "   按住时单手每 0.19s 连砍；整条只结算一次，起手时机就是判定时机。\n\n" +
                    "5. 跳板：踩上后会腾空；空中的光块也要用对应手击打。\n" +
                    "   跳板的判定宽度是地砖宽度的 1.2 倍，靠近边缘也能起跳。\n\n" +
                    "6. 暂停后继续，会有 3 秒倒计时和卡点音效，再继续演奏。\n\n" +
                    "7. 设置里的「偏移测试」可用真实游玩画面校准你的判定偏移。";
                var bodyText = UiKit.LabelTL(panel, "TutBody0", body, 70, 210, 1160, 620, 24, new Color(0.82f, 0.87f, 0.97f), TextAnchor.UpperLeft, FontStyle.Normal, true);
                bodyText.lineSpacing = 1.16f;
            }
            else if (_tutorialPage == 1)
            {
                UiKit.LabelTL(panel, "H1", "四种键位模式，都要会一点", 68, 128, 1000, 46, 32, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                string[] names = { "A  键盘移动 · 鼠标挥刃", "B  鼠标移动 · 键盘挥刃", "C  键盘移动 · 键盘挥刃", "D  鼠标移动 · 鼠标挥刃" };
                string[] descs = {
                    "默认模式。A / ← / D / → 横移；鼠标左键 = 蓝刃，右键 = 红刃。",
                    "移动鼠标左右横移（指针会锁定）；键盘 Q = 蓝刃，E = 红刃。",
                    "键盘 A / ← / D / → 横移；键盘 Q / E 挥刃。全程不用鼠标。",
                    "移动鼠标左右横移（指针锁定）；鼠标左 / 右键挥刃。"
                };
                for (int i = 0; i < 4; i++)
                {
                    int mode = i;
                    float cx = 64f + (i % 2) * 596f;
                    float cy = 184f + (i / 2) * 246f;
                    var card = UiKit.TL(panel, "TutModeCard" + i, cx, cy, 580f, 228f);
                    Color mc = i == 0 ? Palette.Cyan : (i == 1 ? Palette.Gold : (i == 2 ? new Color(0.55f, 0.80f, 1f) : new Color(0.80f, 0.63f, 1f)));
                    UiKit.Round(card, new Color(0.03f, 0.05f, 0.125f, 0.95f), false);
                    UiKit.AddOutline(card, new Color(mc.r, mc.g, mc.b, 0.55f));
                    UiKit.LabelTL(card, "Name", names[i], 24, 16, 530, 40, 26, mc, TextAnchor.MiddleLeft, FontStyle.Bold);
                    var dd = UiKit.LabelTL(card, "Desc", descs[i], 24, 60, 530, 76, 21, new Color(0.82f, 0.87f, 0.97f), TextAnchor.UpperLeft, FontStyle.Normal, true);
                    dd.lineSpacing = 1.12f;
                    UiKit.LabelTL(card, "ModeKeyHint", i == 0 ? "A/←  D/→    ·    鼠标左键/右键" : (i == 1 ? "鼠标左右移动   ·    Q / E" : (i == 2 ? "A/←  D/→    ·    Q / E" : "鼠标左右移动   ·    鼠标左键/右键")),
                        24, 142, 400, 26, 17, Palette.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
                    UiKit.MakeButton(card, "Try" + i, "用模式 " + (char)('A' + i) + " 练习", 0, 1, 0, 1, 356, -166, 200, 44, () => _app.StartTutorialPractice(mode), BtnStyle.Secondary, 19);
                }
                UiKit.LabelTL(panel, "ModeFoot", "键位可在「设置」中自由修改；移动灵敏度对四种模式通用。", 70, 676, 1160, 30, 20, Palette.Muted);
            }
            else if (_tutorialPage == 2)
            {
                UiKit.LabelTL(panel, "H1", "长条、跳板与暂停，细节决定能不能全连", 68, 148, 1000, 50, 32, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                string body =
                    "◆ 长条 HOLD\n" +
                    "   • 长条起点被判定的一瞬间，起点的水晶会立即消失，只剩延展的光带。\n" +
                    "   • 按住对应手并保持在同一列；松手或移开会直接中断。\n\n" +
                    "◆ 跳板 JUMP PAD\n" +
                    "   • 踩到跳板会腾空约 2 拍；空中的光块依然要挥刃。\n" +
                    "   • 判定宽度 = 地砖宽度 × 1.2，站在边缘也能起跳。\n\n" +
                    "◆ 暂停 / 继续\n" +
                    "   • 暂停时音乐停下；按「继续演奏」后会显示 3 → 2 → 1 → GO 的倒计时并播放卡点音。\n\n" +
                    "◆ 偏移校准\n" +
                    "   • 设置 → 偏移测试：进入与正式游玩一致的场景，80 BPM 第 3 拍单音符测试。\n" +
                    "   • 测得的 δ = 点击时刻 − 第三拍；采用 ±5ms 档建议后会立即保存。\n\n" +
                    "◆ 评级\n" +
                    "   • 按分数：F / D / C / B / A / S / V / V+。V+ 为蓝色，全连无论等级都为紫色。";
                var bodyText = UiKit.LabelTL(panel, "TutBody2", body, 70, 216, 1160, 600, 24, new Color(0.82f, 0.87f, 0.97f), TextAnchor.UpperLeft, FontStyle.Normal, true);
                bodyText.lineSpacing = 1.12f;
            }
            else
            {
                UiKit.LabelTL(panel, "H1", "现在轮到你了：完整地上手一遍", 68, 150, 1000, 54, 38, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                string body =
                    "点击「开始练习」会进入真实游玩画面：\n\n" +
                    "    · 谱面「新手教程 · 上手练习」：100 BPM，24 拍，15 个光块 + 2 条长条 + 1 个跳板。\n" +
                    "    · 蓝红块交替出现，并包含两个长条与跳板，覆盖基础的全部操作。\n" +
                    "    · 没有虚空缺口，放心练习移动和挥刃。\n\n" +
                    "按当前操作模式开始；也可以回到上一页，四种模式分别练习。\n" +
                    "练习中按 Esc 可暂停，暂停菜单可以重新开始、回主菜单或返回曲选。\n\n" +
                    "练完之后，去选曲界面挑选一首曲子的 Off 难度开始第一场正式演奏吧！";
                var bt = UiKit.LabelTL(panel, "TutBody3", body, 70, 226, 1160, 380, 25, new Color(0.82f, 0.87f, 0.97f), TextAnchor.UpperLeft, FontStyle.Normal, true);
                bt.lineSpacing = 1.18f;
                UiKit.MakeButton(panel, "TutStart", "开始练习（当前模式）", 0, 1, 0, 1, 70, -640, 480, 80, () => _app.StartTutorialPractice(-1), BtnStyle.Primary, 30);
                UiKit.MakeButton(panel, "TutPickMode", "查看四种模式", 0, 1, 0, 1, 568, -642, 260, 76, () => ShowTutorial(1), BtnStyle.Secondary, 24);
            }

            if (_tutorialPage > 0)
                UiKit.MakeButton(panel, "TutPrev", "‹ 上一页", 0, 1, 0, 1, 64, -844, 220, 56, () => ShowTutorial(_tutorialPage - 1), BtnStyle.Secondary, 23);
            if (_tutorialPage < 3)
                UiKit.MakeButton(panel, "TutNext", "下一页 ›", 1, 1, 1, 1, -64, -844, 220, 56, () => ShowTutorial(_tutorialPage + 1), BtnStyle.Primary, 23);
            else
                UiKit.MakeButton(panel, "TutFinish", "关闭教程", 1, 1, 1, 1, -64, -844, 220, 56, () => _app.CloseOverlay(), BtnStyle.Ghost, 23);
            UiKit.LabelTL(panel, "TutPage", (_tutorialPage + 1) + " / 4", 580, 856, 140, 34, 20, Palette.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, false, ArtLib.FontNum);
        }

        // ==================================================================
        // Character skin picker (only one skin for now, but fully interactive)
        // ==================================================================

        public void ShowSkinPicker()
        {
            if (_app == null) return;
            ClearOverlay();
            var root = UiKit.Stretch(_overlayRoot, "SkinOverlay");
            var dim = UiKit.Stretch(root, "Dim");
            UiKit.AddImage(dim, new Color(0.008f, 0.012f, 0.04f, 0.85f), false, true);
            var panel = UiKit.Center(root, "SkinPanel", 0, 0, 980, 700);
            UiKit.Round(panel, new Color(0.05f, 0.076f, 0.17f, 0.99f), true);
            UiKit.AddOutline(panel, new Color(0.3f, 0.43f, 0.8f, 0.85f));
            var accentBar = UiKit.TL(panel, "Accent", 46, 36, 6, 62);
            UiKit.Round(accentBar, Palette.Cyan, false);
            UiKit.LabelTL(panel, "Title", "角色皮肤", 68, 28, 500, 60, 46, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(panel, "Sub", "C H A R A C T E R   S K I N   /   鲸鱼娘", 70, 88, 760, 28, 18, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.MakeIconButton(panel, "SkinClose", "×", 1, 1, 1, 1, -32, -24, 54, 54, () => _app.CloseOverlay(), BtnStyle.Ghost, 34);

            var portrait = UiKit.TL(panel, "SkinPortrait", 76, 150, 350, 350);
            var pImg = UiKit.AddImage(portrait, Color.white, false, false, ArtLib.Spr("fish_portrait"));
            pImg.preserveAspect = true;
            UiKit.AddOutline(portrait, new Color(0.3f, 0.78f, 1f, 0.7f));
            UiKit.LabelTL(panel, "SkinName", "初始造型 · 蓝发鲸鱼娘", 480, 172, 450, 50, 34, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(panel, "SkinDesc", "左手蓝刃、右手红刃，鲸鱼发饰与女仆裙的初始造型。\n当前版本只有这一套皮肤，后续会继续加入新服装。", 480, 232, 440, 100, 22, new Color(0.82f, 0.87f, 0.97f), TextAnchor.UpperLeft, FontStyle.Normal, true);
            bool equipped = _app.SkinId == "whale_default";
            UiKit.MakeButton(panel, "SkinEquip", equipped ? "当前使用中 ✓" : "装备此皮肤", 0, 1, 0, 1, 480, -364, 300, 62, () => { _app.EquipSkin("whale_default"); ShowSkinPicker(); }, equipped ? BtnStyle.Cyan : BtnStyle.Primary, 24);
            UiKit.LabelTL(panel, "SkinTip", "已拥有 1 / 1 套皮肤 · 点击皮肤卡片即可装备", 480, 440, 460, 30, 18, Palette.Muted);
            UiKit.MakeButton(panel, "SkinDone", "完成", 1, 1, 1, 1, -64, -592, 220, 62, () => _app.CloseOverlay(), BtnStyle.Primary, 24);
        }
        /// <summary>Small toast strip at the bottom of the screen (used by the chart editor).</summary>
        public void Toast(string message, Color? color = null)
        {
            // Not implemented as a persistent manager here; chart editor owns its own status label.
        }
    }
}
