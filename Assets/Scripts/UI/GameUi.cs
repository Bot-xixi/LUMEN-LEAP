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

            UiKit.MakeButton(root, "PlayButton", "开始演奏   ▶", 0, 1, 0, 1, 84, -390, 520, 86,
                () => _app.PlaySelected(), BtnStyle.Primary, 36);
            UiKit.MakeButton(root, "SongButton", "选择曲目", 0, 1, 0, 1, 84, -492, 252, 68,
                () => _app.OpenSongSelect(), BtnStyle.Secondary, 27);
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
                UiKit.LabelTR(card, "BestRank", "评级 " + best.rank, 32, 184, 160, 38, 23, accent, TextAnchor.MiddleRight, FontStyle.Bold, false, ArtLib.FontNum);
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
            UiKit.Round(heroTag, new Color(0.03f, 0.05f, 0.13f, 0.72f), false);
            UiKit.AddOutline(heroTag, new Color(0.3f, 0.4f, 0.7f, 0.55f));
            var dotB = UiKit.Center(heroTag, "dotB", -170, 0, 14, 14);
            UiKit.AddImage(dotB, Palette.Cyan, false, false, ArtLib.Circle);
            var dotR = UiKit.Center(heroTag, "dotR", -150, 0, 14, 14);
            UiKit.AddImage(dotR, Palette.Red, false, false, ArtLib.Circle);
            UiKit.LabelAt(heroTag, "TagText", "鲸鱼娘 · 左手蓝刃 / 右手红刃", 0.5f, 0.5f, 0.5f, 0.5f, 8, 0, 350, 44, 21, Palette.Text, TextAnchor.MiddleCenter);
            UiKit.LabelBR(root, "FooterTip", "鼠标左键 / 右键挥刃  ·  键盘横移（设置可改键位）", 62, 12, 700, 24, 17, Palette.Dim, TextAnchor.MiddleRight);
        }

        // ==================================================================
        // Song select
        // ==================================================================

        public void ResetSongSelectPage(ChartData selected)
        {
            int idx = 0;
            var charts = SaveSystem.LoadAllCharts();
            for (int i = 0; i < charts.Count; i++) if (selected != null && charts[i].id == selected.id) idx = i;
            _songPage = idx / SongPerPage;
        }

        public void ShowSongSelect(List<ChartData> charts, ChartData selected)
        {
            ClearScreen();
            ClearOverlay();
            _hud.Hide();
            if (charts == null) charts = new List<ChartData>();
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(charts.Count / (float)SongPerPage));
            _lastPageCount = pageCount;
            _songPage = Mathf.Clamp(_songPage, 0, pageCount - 1);

            var root = UiKit.Stretch(_screenRoot, "SongSelect");
            var dim = UiKit.Stretch(root, "Dim");
            UiKit.AddImage(dim, new Color(0.018f, 0.027f, 0.078f, 0.88f), false, true);

            UiKit.LabelTL(root, "Title", "选择曲目", 88, 40, 500, 72, 58, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(root, "Sub", "C H O O S E   Y O U R   T R A C K", 92, 110, 520, 28, 19, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            UiKit.LabelTL(root, "Desc", "每首曲目都有独立的 BPM、奔跑速度与手工谱面。调整灵敏度，找到属于你的节拍。", 610, 76, 900, 34, 22, Palette.Muted);
            UiKit.LabelTR(root, "PageTop", (_songPage + 1).ToString("00") + " / " + pageCount.ToString("00"), 90, 76, 220, 34, 24, Palette.Muted, TextAnchor.MiddleRight, FontStyle.Normal, false, ArtLib.FontNum);

            int first = _songPage * SongPerPage;
            for (int i = 0; i < SongPerPage; i++)
            {
                int ci = first + i;
                if (ci >= charts.Count) break;
                bool isSel = selected != null && charts[ci].id == selected.id;
                BuildSongCard(root, charts[ci], ci, 88 + i * 592, 170, isSel);
            }

            // bottom controls
            UiKit.MakeButton(root, "StartSelected", "开始演奏   ▶", 0, 1, 0, 1, 88, -902, 366, 78,
                () => _app.PlaySelected(), BtnStyle.Primary, 32);
            UiKit.MakeButton(root, "EditSelected", "在制谱工坊中编辑", 0, 1, 0, 1, 472, -902, 286, 78,
                () => _app.OpenEditorForSelected(), BtnStyle.Secondary, 25);
            UiKit.MakeButton(root, "BackMenu", "返回主菜单", 1, 1, 1, 1, -88, -906, 230, 70,
                () => _app.ReturnToMenu(), BtnStyle.Ghost, 24);
            if (pageCount > 1)
            {
                UiKit.MakeIconButton(root, "PrevPage", "‹", 0, 1, 0, 1, 790, -910, 58, 62,
                    () => { _songPage = (_songPage - 1 + _lastPageCount) % _lastPageCount; ShowSongSelect(SaveSystem.LoadAllCharts(), _app.SelectedChart); }, BtnStyle.Secondary, 36);
                UiKit.LabelTL(root, "PageMid", (_songPage + 1) + " / " + pageCount, 852, 910, 100, 60, 25, Palette.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, false, ArtLib.FontNum);
                UiKit.MakeIconButton(root, "NextPage", "›", 0, 1, 0, 1, 956, -910, 58, 62,
                    () => { _songPage = (_songPage + 1) % _lastPageCount; ShowSongSelect(SaveSystem.LoadAllCharts(), _app.SelectedChart); }, BtnStyle.Secondary, 36);
            }
            else
            {
                UiKit.LabelTL(root, "HotkeyHint", "点击卡片选择曲目  ·  Enter 开始演奏  ·  Esc 返回", 1080, 920, 470, 38, 19, Palette.Dim, TextAnchor.MiddleCenter);
            }
        }

        private void BuildSongCard(RectTransform root, ChartData chart, int index, float x, float y, bool selected)
        {
            Color accent = GameConstants.Hex(chart.colorHex);
            var card = UiKit.TL(root, "SongCard_" + chart.id, x, y, 560, 700);
            Color fill = new Color(0.052f, 0.08f, 0.18f, 0.97f);
            var bg = UiKit.Round(card, fill, true);
            UiKit.AddOutline(card, selected ? accent : new Color(0.22f, 0.31f, 0.56f, 0.85f));
            if (selected)
            {
                // faint inner glow at the top of the selected card
                var stripe = UiKit.TL(card, "SelStripe", 26, 16, 508, 4);
                UiKit.Round(stripe, accent, false);
            }

            UiKit.LabelTR(card, "Index", (index + 1).ToString("00"), 26, 18, 190, 112, 98, Palette.WithA(accent, 0.20f),
                TextAnchor.UpperRight, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.LabelTL(card, "Sub", chart.subtitle ?? "ORIGINAL TRACK", 34, 28, 390, 28, 19, accent,
                TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            var title = UiKit.LabelTL(card, "Title", chart.title, 34, 58, 492, 74, 48, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 28;
            title.resizeTextMaxSize = 48;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            UiKit.LabelTL(card, "Artist", chart.artist, 34, 132, 492, 30, 20, Palette.Muted);
            UiKit.Separator(card, 34, 170, 492, new Color(0.28f, 0.36f, 0.62f, 0.35f));

            UiKit.LabelTL(card, "BpmValue", Mathf.RoundToInt(chart.bpm).ToString(), 30, 176, 230, 118, 108, Palette.Text,
                TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.LabelTL(card, "BpmLabel", "B P M", 232, 240, 120, 38, 24, accent, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            string stars = "";
            for (int s = 0; s < 5; s++) stars += s < chart.stars ? "<color=#FFD35C>★</color>" : "<color=#41517E>★</color>";
            var starText = UiKit.LabelTR(card, "Stars", stars, 34, 212, 190, 40, 29, Palette.Gold, TextAnchor.MiddleRight);
            UiKit.Pill(card, "Diff", chart.difficulty, 0, 1, 0, 1, 34, -314, 120, 40, accent, 22);
            int sec = Mathf.RoundToInt(chart.lengthBeats * 60f / chart.bpm);
            UiKit.Pill(card, "Len", (sec / 60).ToString("0") + ":" + (sec % 60).ToString("00") + "  ·  " + (chart.isBuiltIn ? "内置曲目" : "自制谱面"),
                0, 1, 0, 1, 168, -314, 250, 40, Palette.Muted, 20, Palette.Text);
            var desc = UiKit.LabelTL(card, "Desc", chart.description, 34, 374, 490, 108, 23, new Color(0.78f, 0.84f, 0.96f),
                TextAnchor.UpperLeft, FontStyle.Normal, true);
            desc.lineSpacing = 1.12f;

            var record = UiKit.TL(card, "RecordBox", 30, 502, 500, 130);
            UiKit.Round(record, new Color(0.026f, 0.044f, 0.115f, 0.8f), false);
            UiKit.AddOutline(record, new Color(0.22f, 0.31f, 0.56f, 0.7f));
            UiKit.LabelTL(record, "RecordLbl", "最 佳 成 绩   /   B E S T", 20, 12, 420, 24, 17, Palette.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            var best = SaveSystem.GetBest(chart.id);
            if (best.hasRecord)
            {
                UiKit.LabelTL(record, "Score", best.score.ToString("N0"), 20, 38, 290, 54, 43, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
                UiKit.LabelTL(record, "Acc", "准确率 " + (best.accuracy * 100f).ToString("0.00") + "%   ·   最大连击 " + best.maxCombo, 20, 94, 360, 28, 19, Palette.Muted);
                UiKit.LabelAt(record, "Rank", best.rank, 1f, 0.5f, 1f, 0.5f, -22, 0, 120, 112, 76, accent, TextAnchor.MiddleRight, FontStyle.Bold, false, ArtLib.FontNum);
            }
            else
            {
                UiKit.LabelTL(record, "NoScore", "尚未留下成绩", 20, 44, 380, 42, 29, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiKit.LabelTL(record, "NoScoreSub", "握住双刃，去写下第一条光轨。", 20, 88, 420, 28, 19, Palette.Muted);
            }

            UiKit.LabelBL(card, "MetaCounts", "光块 " + chart.notes.Length + "   ·   跳板 " + chart.pads.Length + "   ·   种子 " + chart.seed, 34, 20, 380, 28, 19, Palette.Muted);
            if (selected)
            {
                UiKit.Pill(card, "SelectedPill", "当前选择", 1, 0, 1, 0, -28, 20, 114, 34, accent, 18);
            }
            else
            {
                UiKit.LabelBR(card, "PickHint", "点击选择", 30, 20, 120, 32, 19, Palette.Dim);
            }

            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(() => _app.SelectChart(chart));
            var fx = card.gameObject.AddComponent<UiButtonFx>();
            fx.Bind(btn, bg, fill);
        }

        // ==================================================================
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
            AddSliderRow(panel, "移动灵敏度", "横移速度（A/B 模式通用），默认 1.20×（0.50–2.40×）", y, 0.5f, 2.4f, s.sensitivity, Palette.Cyan,
                v => { s.sensitivity = v; _app.ApplySettings(); }, v => v.ToString("0.00") + "×");
            y += 86;
            AddSliderRow(panel, "奔跑速度", "开场采样：0.60× 慢跑 – 1.60× 疾跑，不改判定窗口", y, 0.6f, 1.6f, s.runSpeed, Palette.H("#6F8CFF"),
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

            // ---- control scheme: A keyboard-move/mouse-slash (default), B mouse-move/keyboard-slash ----
            UiKit.LabelTL(panel, "ModeLabel", "操作模式", 58, 640, 250, 36, 28, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.MakeButton(panel, "ModeKeyboard", "A · 键盘移动 / 鼠标挥刃", 0, 1, 0, 1, 346, -642, 310, 44,
                () => SetControlMode(0), s.controlMode == 0 ? BtnStyle.Cyan : BtnStyle.Secondary, 19);
            UiKit.MakeButton(panel, "ModeMouse", "B · 鼠标移动 / 键盘挥刃", 0, 1, 0, 1, 670, -642, 310, 44,
                () => SetControlMode(1), s.controlMode == 1 ? BtnStyle.Cyan : BtnStyle.Secondary, 19);
            UiKit.LabelTL(panel, "ModeHint", "A 默认：键盘横移 + 鼠标挥刃 ｜ B：鼠标横移（指针锁定）+ 键盘挥刃 ｜ 移动灵敏度两模式通用", 58, 688, 964, 24, 17, Palette.Muted);

            // ---- only show the key slots for the currently selected mode (A: movement, B: slash) ----
            UiKit.LabelTL(panel, "KeyBindHint", "点击键位后按新键 · Esc 取消 · Backspace 清除 · 重复键互换", 520, 723, 500, 24, 17, Palette.Muted, TextAnchor.MiddleRight);
            string[] slotPrefix = { "左移 1", "左移 2", "右移 1", "右移 2", "蓝刃挥砍", "红刃挥砍" };
            if (s.controlMode == 1)
            {
                UiKit.LabelTL(panel, "SlashBindLabel", "挥砍键位（鼠标模式：蓝刃 / 红刃）", 58, 720, 640, 30, 24, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                for (int i = 4; i < 6; i++)
                {
                    int captured = i;
                    var style = _rebindSlot == i ? BtnStyle.Primary : BtnStyle.Secondary;
                    UiKit.MakeButton(panel, "Bind" + i, slotPrefix[i] + "  ·  " + SlotKeyLabel(i), 0, 1, 0, 1, 58 + (i - 4) * 234, -754, 224, 46,
                        () => BeginRebind(captured), style, 20);
                }
            }
            else
            {
                UiKit.LabelTL(panel, "KeyBindLabel", "移动键位（键盘模式）", 58, 720, 360, 30, 24, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                for (int i = 0; i < 4; i++)
                {
                    int captured = i;
                    var style = _rebindSlot == i ? BtnStyle.Primary : BtnStyle.Secondary;
                    UiKit.MakeButton(panel, "Bind" + i, slotPrefix[i] + "  ·  " + SlotKeyLabel(i), 0, 1, 0, 1, 58 + i * 234, -754, 224, 46,
                        () => BeginRebind(captured), style, 20);
                }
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
            _app.Settings.controlMode = Mathf.Clamp(mode, 0, 1);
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

        public void ShowResult(ResultData r)
        {
            ClearScreen();
            ClearOverlay();
            _hud.Hide();
            var root = UiKit.Stretch(_screenRoot, "Result");
            var dim = UiKit.Stretch(root, "Dim");
            UiKit.AddImage(dim, new Color(0.008f, 0.012f, 0.04f, 0.84f), false, true);
            Color accent = r.failed ? Palette.Red : GameConstants.Hex(r.chart.colorHex);
            Color rankCol = r.RankLetter == "S" ? Palette.Gold : (r.RankLetter == "A" ? Palette.Cyan : (r.RankLetter == "B" ? Palette.Violet :
                (r.RankLetter == "C" ? Palette.Blue : (r.RankLetter == "F" ? Palette.Red : Palette.Muted))));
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

        /// <summary>Small toast strip at the bottom of the screen (used by the chart editor).</summary>
        public void Toast(string message, Color? color = null)
        {
            // Not implemented as a persistent manager here; chart editor owns its own status label.
        }
    }
}
