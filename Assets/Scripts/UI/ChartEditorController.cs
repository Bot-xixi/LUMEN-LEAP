using System;
using System.Collections.Generic;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LumenLeap
{
    /// <summary>In-game chart lab: paint notes/pads/tiles on a beat grid, preview with the song or a metronome, and test-play.</summary>
    public class ChartEditorController : MonoBehaviour
    {
        // ---- palette / tools ----
        private static readonly string[] ToolLabels =
        {
            "◆ 蓝块\n左手 · 蓝刃", "◆ 红块\n右手 · 红刃", "◇ 双色和弦\n蓝 + 红",
            "× 擦除\n清光块/跳板", "▲ 跳板\n自定腾空", "■ 实心砖\n保留地砖",
            "□ 虚空\n踩空失败", "↓ 掉落砖\n会坠入深渊", "↑ 飞天砖\n会升上星海",
            "▮ 蓝长条\n长按 · 1拍", "▮ 红长条\n长按 · 1拍", "⇄ 平移砖\n左右滑动"
        };
        private static readonly string[] ToolNames =
        {
            "蓝刃光块", "红刃光块", "双色和弦", "擦除", "跳板", "实心砖", "虚空", "掉落砖", "飞天砖",
            "蓝色长条（HOLD）", "红色长条（HOLD）", "平移砖"
        };
        private static readonly string[] ToolDescs =
        {
            "在格子中放置一枚蓝色光块，用鼠标左键斩击。",
            "在格子中放置一枚红色光块，用鼠标右键斩击。",
            "同一格内放置蓝红两枚光块，需要左右键一起挥动。",
            "左键清除该格的光块与跳板，地砖保持不变。",
            "放置跳板/点选已有跳板。右侧「跳板腾空」可按 0.5 拍调整：未选中时改默认时长，选中后用 ± 单独改这一个；右键清除。落点会自动补成实心砖。",
            "把该格变为实心砖，可正常站立。",
            "清空该格地砖并移除其上的光块与跳板；踩到即失败。",
            "变成掉落砖：跑过之后会摇晃并坠入深渊。",
            "变成飞天砖：跑过之后会旋转升入星海。",
            "放置 1 拍长的蓝色长条：按住左键并留在该列直到尾端；松手或移开会 MISS。只记 1 个音符。",
            "放置 1 拍长的红色长条：按住右键并留在该列直到尾端；松手或移开会 MISS。只记 1 个音符。",
            "平移砖：跑过之后会滑向相邻的空格再回来，约 1.8 秒后消失；两侧都有地砖时原地抖动不滑动（绝不重叠，纯地形视觉）。"
        };
        private static readonly Color[] ToolColors =
        {
            Palette.Cyan, Palette.Red, Palette.HotPink, Palette.Muted, Palette.Gold,
            Palette.Cyan, Palette.H("#6C82BC"), Palette.Orange, Palette.Violet, Palette.Cyan, Palette.Red, Palette.H("#5AD8C8")
        };

        private GameApp _app;
        private ChartData _chart;
        private bool _active;
        private bool _isDirty;
        private int _tool = 0;
        private float _playheadBeat = 0f;
        private int _viewRowStart = 0;
        private int _visibleRows = 14;
        private float _rowHeight = 62f;
        private int _zoomIndex = 2;
        private static readonly float[] RowHeights = { 48f, 54f, 62f, 72f };
        private const float GridWidth = 1094f;
        private const float RulerWidth = 70f;
        private const float LaneColWidth = 256f;
        private const float GridTop = 56f;
        private const int EditorLaneCount = 11; // always show all 11 editable lanes (default chart only activates the middle five)
        private const float FixedLineY = 682f; // blue playhead line stays here (grid-local px) for wheel scroll, zoom and preview
        private const float GridViewMaxHeight = 868f;

        // ---- UI refs ----
        private RectTransform _root, _gridPanel, _gridContent, _gridVisuals, _playheadLine, _hoverRect, _leftPanel, _rightPanel;
        private RectTransform _laneHeaderRoot;
        private EditorGridInput _gridInput;
        private InputField _titleField, _artistField;
        private Text _navTitle, _bpmText, _diffText, _countsTop, _infoStats, _zoomInfo, _positionInfo, _statusText;
        private Text _extendLeftText, _extendRightText;
        private Text _routeBtnText, _importAudioText, _importCoverText;
        private Text _padAirText;
        private RectTransform _padAirRoot;
        private float _selectedPadBeat = -1f;
        private int _selectedPadLane = -1;
        private Text _toolInfoTitle, _toolInfoDesc;
        private Image _diffBg, _diffOutline, _playheadImg;
        private UiButtonFx _diffFx;
        private readonly List<Image> _toolBgs = new List<Image>();
        private readonly List<Image> _toolOutlines = new List<Image>();
        private readonly List<Text> _toolTexts = new List<Text>();
        private readonly List<UiButtonFx> _toolFx = new List<UiButtonFx>();
        private readonly List<string> _undo = new List<string>();
        private readonly List<string> _toolLabelsRuntime = new List<string>();

        // ---- preview audio ----
        private AudioSource _previewAudio;
        private bool _previewing;
        private float _previewFrac = 0f;   // v9: fractional row offset while the grid scrolls smoothly during preview
        private bool _previewUseMetro;
        private float _previewStartBeat;
        private float _previewStartRealtime;
        private AudioClip _previewMetroClip;
        private float _previewMetroBpm;
        private int _previewMetroBeats;

        private float GridHeight => _visibleRows * _rowHeight;
        private int MinViewStart => Mathf.FloorToInt(FixedLineY / _rowHeight - (_visibleRows - 1) + 0.0001f);
        private int MaxViewStart
        {
            get
            {
                float lastBeat = Mathf.Max(0f, _chart.lengthBeats - _chart.rowStepBeats);
                float lastRow = lastBeat / _chart.rowStepBeats;
                return Mathf.Max(MinViewStart, Mathf.FloorToInt(lastRow + FixedLineY / _rowHeight - (_visibleRows - 1) + 0.0001f));
            }
        }
        private float RowAtLine => _viewRowStart + _previewFrac + (_visibleRows - 1) - FixedLineY / _rowHeight;
        private float MaxPlayheadBeat => Mathf.Max(0f, _chart.lengthBeats - _chart.rowStepBeats);

        // ==================================================================
        // Lifecycle
        // ==================================================================

        public void Initialize(GameApp app, ChartData source)
        {
            _app = app;
            _chart = source != null ? source.Clone() : SaveSystem.CreateBlankChart();
            _chart.EnsureDefaults();
            _chart.isBuiltIn = source != null && source.isBuiltIn;
            _isDirty = false;
            _tool = 0;
            _selectedPadBeat = -1f;
            _selectedPadLane = -1;
            _playheadBeat = 0f;
            _viewRowStart = 0;
            _zoomIndex = 2;
            _rowHeight = RowHeights[_zoomIndex];
            _visibleRows = Mathf.Max(4, Mathf.FloorToInt(GridViewMaxHeight / _rowHeight));
            _viewRowStart = MinViewStart; // put beat 0 on the fixed blue line
            _previewFrac = 0f;
            _undo.Clear();
            _previewing = false;
            _previewAudio = gameObject.AddComponent<AudioSource>();
            _previewAudio.playOnAwake = false;
            _previewAudio.spatialBlend = 0f;
            _previewAudio.loop = false;
            _previewAudio.priority = 15;
            RecalculateNoteHeights();
            EnsureTilesForGroundNotes();
            _chart.EnsureRowBuffer();
            _active = true;
            BuildUi();
            RefreshEverything();
            SetStatus("选择笔刷，点击格子开始写谱；右键清除光块或跳板。", Palette.Muted);
        }

        private void OnDestroy()
        {
            StopPreview(false, false);
            if (_root != null) { _root.gameObject.SetActive(false); Destroy(_root.gameObject); }
            if (_previewMetroClip != null) Destroy(_previewMetroClip);
        }

        public void HideForTest()
        {
            StopPreview(false, false);
            _active = false;
            if (_root != null) _root.gameObject.SetActive(false);
        }

        public void ShowAfterTest()
        {
            _active = true;
            if (_root != null)
            {
                _root.gameObject.SetActive(true);
                _root.SetAsLastSibling();
            }
            RefreshEverything();
            SetStatus("试玩结束，已回到制谱工坊。", Palette.Muted);
        }

        // ==================================================================
        // UI construction helpers
        // ==================================================================

        private Button Btn(Transform parent, string name, string label, float x, float y, float w, float h, Action click,
            BtnStyle style = BtnStyle.Secondary, int fontSize = 21)
        {
            return UiKit.MakeButton(parent, name, label, 0f, 1f, 0f, 1f, x, -y, w, h, click, style, fontSize);
        }

        private Text Lbl(Transform parent, string name, string text, float x, float y, float w, float h, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal, bool wrap = false, Font font = null)
        {
            return UiKit.LabelTL(parent, name, text, x, y, w, h, size, color, align, style, wrap, font);
        }

        private void BuildUi()
        {
            if (_root != null) Destroy(_root.gameObject);
            _toolBgs.Clear(); _toolOutlines.Clear(); _toolTexts.Clear(); _toolFx.Clear(); _toolLabelsRuntime.Clear();
            _gridPanel = null; _gridContent = null; _playheadLine = null; _hoverRect = null;

            _root = UiKit.Stretch(_app.Ui.CanvasRoot, "ChartEditorUI");
            _root.SetAsLastSibling();
            var bg = UiKit.Stretch(_root, "EditorBg");
            UiKit.AddImage(bg, new Color(0.022f, 0.034f, 0.095f, 1f), false, true);
            // subtle top and bottom glows (plain alpha images)
            var glow1 = UiKit.TL(_root, "BgGlowA", -160, -220, 900, 760);
            UiKit.AddImage(glow1, new Color(0.15f, 0.24f, 0.7f, 0.10f), false, false, ArtLib.Spr("glow_soft"));
            var glow2 = UiKit.BR(_root, "BgGlowB", -120, -180, 860, 700);
            UiKit.AddImage(glow2, new Color(0.65f, 0.16f, 0.42f, 0.08f), false, false, ArtLib.Spr("glow_soft"));

            BuildTopBar();
            BuildLeftBar();
            BuildGridPanel();
            BuildRightBar();
        }

        private void BuildTopBar()
        {
            var bar = UiKit.TL(_root, "TopBar", 0, 0, 1920, 96);
            UiKit.AddImage(bar, new Color(0.036f, 0.056f, 0.14f, 1f), false, false);
            var line = UiKit.TL(_root, "TopLine", 0, 94, 1920, 2);
            UiKit.AddImage(line, new Color(0.25f, 0.55f, 0.95f, 0.35f), false, false);
            var mark = UiKit.TL(bar, "TitleMark", 24, 22, 6, 52);
            UiKit.Round(mark, Palette.Cyan, false);
            Lbl(bar, "AppTitle", "制谱工坊", 40, 12, 190, 44, 34, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Lbl(bar, "AppSub", "C H A R T   L A B", 42, 56, 200, 24, 16, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);

            Btn(bar, "PrevChart", "‹", 228, 24, 42, 48, () => SwitchChart(-1), BtnStyle.Secondary, 32);
            _navTitle = Lbl(bar, "NavTitle", _chart.title, 278, 20, 202, 52, 24, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            _navTitle.resizeTextForBestFit = true;
            _navTitle.resizeTextMinSize = 15;
            _navTitle.resizeTextMaxSize = 24;
            _navTitle.verticalOverflow = VerticalWrapMode.Truncate;
            Btn(bar, "NextChart", "›", 488, 24, 42, 48, () => SwitchChart(1), BtnStyle.Secondary, 32);

            Lbl(bar, "BpmCap", "B P M  ·  曲 速", 550, 10, 190, 22, 14, Palette.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            Btn(bar, "BpmMinus5", "−5", 550, 40, 46, 42, () => ChangeBpm(-5), BtnStyle.Ghost, 19);
            Btn(bar, "BpmMinus1", "−1", 600, 40, 44, 42, () => ChangeBpm(-1), BtnStyle.Ghost, 20);
            _bpmText = Lbl(bar, "BpmValue", "120", 646, 36, 66, 48, 31, Palette.Gold, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            Btn(bar, "BpmPlus1", "+1", 714, 40, 44, 42, () => ChangeBpm(1), BtnStyle.Ghost, 20);
            Btn(bar, "BpmPlus5", "+5", 762, 40, 46, 42, () => ChangeBpm(5), BtnStyle.Ghost, 19);

            var diffRt = UiKit.TL(bar, "DifficultyButton", 838, 26, 136, 46);
            _diffBg = UiKit.Round(diffRt, Palette.PanelAlt, true);
            _diffOutline = UiKit.AddOutline(diffRt, new Color(0.36f, 0.45f, 0.74f, 0.8f));
            _diffText = UiKit.AddText(UiKit.Stretch(diffRt, "Label", 6, 1, 6, 3), _chart.difficulty, 23, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            var diffBtn = diffRt.gameObject.AddComponent<Button>();
            diffBtn.targetGraphic = _diffBg;
            diffBtn.transition = Selectable.Transition.None;
            diffBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            diffBtn.onClick.AddListener(CycleDifficulty);
            _diffFx = diffRt.gameObject.AddComponent<UiButtonFx>();
            _diffFx.Bind(diffBtn, _diffBg, Palette.PanelAlt);

            _countsTop = Lbl(bar, "CountsTop", "", 992, 28, 200, 42, 19, Palette.Muted);
            var extendLeft = Btn(bar, "ExtendLeft", "左扩 0/3", 1200, 33, 78, 38, () => ExtendSide(true), BtnStyle.Ghost, 16);
            _extendLeftText = extendLeft.transform.Find("Label") != null ? extendLeft.transform.Find("Label").GetComponent<Text>() : null;
            var extendRight = Btn(bar, "ExtendRight", "右扩 0/3", 1284, 33, 88, 38, () => ExtendSide(false), BtnStyle.Ghost, 16);
            _extendRightText = extendRight.transform.Find("Label") != null ? extendRight.transform.Find("Label").GetComponent<Text>() : null;

            // v13: slightly tighter right-side buttons to make room for the chart-package export button
            Btn(bar, "BackButton", "返回", 1830, 26, 66, 46, BackToMenu, BtnStyle.Ghost, 21);
            Btn(bar, "TestButton", "▶ 试玩 F5", 1694, 24, 130, 48, StartTestPlay, BtnStyle.Primary, 21);
            Btn(bar, "NewButton", "新建", 1624, 26, 66, 46, NewChart, BtnStyle.Secondary, 21);
            Btn(bar, "ExportButton", "导出谱面", 1520, 26, 100, 46, ExportChartPackage, BtnStyle.Cyan, 19);
            Btn(bar, "SaveButton", "保存", 1450, 26, 66, 46, () => SaveChart(false), BtnStyle.Secondary, 21);
            Btn(bar, "UndoButton", "撤销", 1380, 26, 66, 46, Undo, BtnStyle.Secondary, 21);
        }

        private void BuildLeftBar()
        {
            _leftPanel = UiKit.TL(_root, "LeftBar", 24, 112, 320, 944);
            UiKit.Round(_leftPanel, new Color(0.040f, 0.062f, 0.155f, 0.98f), false);
            UiKit.AddOutline(_leftPanel, new Color(0.22f, 0.31f, 0.56f, 0.8f));

            Lbl(_leftPanel, "SecInfo", "曲 目 信 息", 20, 14, 220, 28, 19, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            Lbl(_leftPanel, "LblTitle", "曲名", 20, 48, 200, 22, 16, Palette.Muted);
            _titleField = UiKit.MakeInput(_leftPanel, "TitleInput", 0, 1, 0, 1, 20, -72, 280, 48, _chart.title, OnTitleEdited, 24);
            Lbl(_leftPanel, "LblArtist", "作者 / 谱师", 20, 132, 200, 22, 16, Palette.Muted);
            _artistField = UiKit.MakeInput(_leftPanel, "ArtistInput", 0, 1, 0, 1, 20, -156, 280, 44, _chart.artist, OnArtistEdited, 19);

            var statsBox = UiKit.TL(_leftPanel, "StatsBox", 16, 216, 288, 132);
            UiKit.Round(statsBox, new Color(0.026f, 0.044f, 0.115f, 0.85f), false);
            UiKit.AddOutline(statsBox, new Color(0.22f, 0.31f, 0.56f, 0.6f));
            _infoStats = Lbl(statsBox, "Stats", "", 12, 8, 264, 76, 16, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            var importAudioBtn = Btn(statsBox, "ImportAudioButton", "导入歌曲…", 10, 86, 134, 34, ImportSong, BtnStyle.Secondary, 16);
            _importAudioText = importAudioBtn.transform.Find("Label") != null ? importAudioBtn.transform.Find("Label").GetComponent<Text>() : null;
            var importCoverBtn = Btn(statsBox, "ImportCoverButton", "导入曲绘…", 146, 86, 132, 34, ImportCover, BtnStyle.Secondary, 16);
            _importCoverText = importCoverBtn.transform.Find("Label") != null ? importCoverBtn.transform.Find("Label").GetComponent<Text>() : null;
            UiKit.Separator(_leftPanel, 18, 366, 284, new Color(0.26f, 0.36f, 0.62f, 0.4f));

            Lbl(_leftPanel, "SecScroll", "滚 动 视 图", 20, 380, 220, 26, 19, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            Btn(_leftPanel, "ScrollUp", "▲ 上移 4 行", 20, 412, 134, 42, () => ScrollRows(4), BtnStyle.Secondary, 20);
            Btn(_leftPanel, "ScrollDown", "▼ 下移 4 行", 166, 412, 134, 42, () => ScrollRows(-4), BtnStyle.Secondary, 20);
            Btn(_leftPanel, "ToStartRow", "⏮ 首 拍", 20, 462, 134, 38, () => JumpToBeat(0f), BtnStyle.Ghost, 20);
            Btn(_leftPanel, "ToEndRow", "末 拍 ⏭", 166, 462, 134, 38, () => JumpToBeat(MaxPlayheadBeat), BtnStyle.Ghost, 20);
            Btn(_leftPanel, "ZoomOut", "− 缩小网格", 20, 510, 134, 42, () => ChangeZoom(-1), BtnStyle.Secondary, 20);
            Btn(_leftPanel, "ZoomIn", "+ 放大网格", 166, 510, 134, 42, () => ChangeZoom(1), BtnStyle.Secondary, 20);
            _zoomInfo = Lbl(_leftPanel, "ZoomInfo", "", 20, 558, 280, 24, 16, Palette.Dim, TextAnchor.MiddleCenter);
            UiKit.Separator(_leftPanel, 18, 594, 284, new Color(0.26f, 0.36f, 0.62f, 0.4f));

            Lbl(_leftPanel, "SecListen", "试 听 与 拍 位", 20, 608, 220, 26, 19, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            Btn(_leftPanel, "PrevBeat", "◀ 上一拍", 20, 640, 134, 42, () => NudgePlayhead(-0.5f), BtnStyle.Secondary, 20);
            Btn(_leftPanel, "NextBeat", "下一拍 ▶", 166, 640, 134, 42, () => NudgePlayhead(0.5f), BtnStyle.Secondary, 20);
            Btn(_leftPanel, "Preview", "▶ 试听 / 停止  (空格)", 20, 690, 280, 46, TogglePreview, BtnStyle.Cyan, 21);
            _positionInfo = Lbl(_leftPanel, "PositionInfo", "", 20, 748, 280, 28, 19, Palette.Text, TextAnchor.MiddleCenter);
            UiKit.Separator(_leftPanel, 18, 786, 284, new Color(0.26f, 0.36f, 0.62f, 0.4f));
            Lbl(_leftPanel, "SecKeys", "操 作 速 查", 20, 800, 220, 26, 19, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            Lbl(_leftPanel, "KeyCheat", "左键落笔  ·  右键清除\n滚轮翻页  ·  空格试听 / 停止\nF5 试玩  ·  Ctrl+S 保存  ·  Ctrl+Z 撤销", 20, 834, 286, 94, 17, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
        }

        private void BuildGridPanel()
        {
            _gridPanel = UiKit.TL(_root, "GridPanel", 360, 112, 1120, 944);
            UiKit.Round(_gridPanel, new Color(0.040f, 0.062f, 0.155f, 0.98f), false);
            UiKit.AddOutline(_gridPanel, new Color(0.22f, 0.31f, 0.56f, 0.8f));
            Lbl(_gridPanel, "GridTitle", "节拍网格", 18, 6, 140, 28, 24, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Lbl(_gridPanel, "GridSub", "11 轨全显示 · 默认启用中间 5 轨 · 点外侧空格自动启用 · 点击编辑 / 右键清除", 142, 10, 780, 24, 15, Palette.Muted);
            UiKit.LabelTR(_gridPanel, "Legend",
                "<color=#3EDCFF>◆ 蓝刃</color>   <color=#FF4C70>◆ 红刃</color>   <color=#FFD35C>▲ 跳板</color>   <color=#8896BE>× 虚空</color>   <color=#FF9C4D>↓ 掉落</color>   <color=#9B7BFF>↑ 飞天</color>",
                18, 10, 760, 24, 16, Palette.Muted, TextAnchor.MiddleRight);

            _laneHeaderRoot = UiKit.TL(_gridPanel, "LaneHeaders", 0, 0, 1120, 56);

            _gridContent = UiKit.TL(_gridPanel, "GridContent", 12, GridTop, GridWidth, GridHeight);
            _gridContent.gameObject.AddComponent<RectMask2D>(); // clips the extra fractional-scroll row above the viewport
            var hit = _gridContent.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
            _gridInput = _gridContent.gameObject.AddComponent<EditorGridInput>();
            _gridInput.controller = this;
            _gridInput.rect = _gridContent;

            _gridVisuals = UiKit.Stretch(_gridContent, "GridVisuals");
            _hoverRect = UiKit.TL(_gridContent, "HoverCell", 0, 0, 10, 10);
            UiKit.Round(_hoverRect, new Color(0.3f, 0.86f, 1f, 0.10f), false);
            UiKit.AddOutline(_hoverRect, new Color(0.34f, 0.9f, 1f, 0.8f));
            _hoverRect.gameObject.SetActive(false);

            _playheadLine = UiKit.TL(_gridContent, "Playhead", 0, 0, GridWidth, 3);
            _playheadImg = UiKit.AddImage(_playheadLine, Palette.Gold, false, false);
            var phHandle = UiKit.TL(_playheadLine, "Handle", -5, -4, 13, 13);
            UiKit.AddImage(phHandle, Color.white, false, false, ArtLib.Circle);
            _playheadLine.gameObject.SetActive(false);
        }

        private void BuildRightBar()
        {
            _rightPanel = UiKit.TL(_root, "RightBar", 1496, 112, 400, 944);
            UiKit.Round(_rightPanel, new Color(0.040f, 0.062f, 0.155f, 0.98f), false);
            UiKit.AddOutline(_rightPanel, new Color(0.22f, 0.31f, 0.56f, 0.8f));
            Lbl(_rightPanel, "ToolsTitle", "笔 刷", 20, 14, 150, 30, 23, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            Lbl(_rightPanel, "ToolsSub", "左键落笔 · 右键清除", 158, 18, 224, 24, 16, Palette.Muted, TextAnchor.MiddleRight);

            for (int i = 0; i < ToolLabels.Length; i++)
            {
                int col = i % 3;
                int row = i / 3;
                float x = 18 + col * 122;
                float y = 56 + row * 60;
                var rt = UiKit.TL(_rightPanel, "Tool_" + i, x, y, 112, 56);
                var bg = UiKit.Round(rt, Palette.PanelAlt, true);
                var outline = UiKit.AddOutline(rt, new Color(0.24f, 0.33f, 0.58f, 0.8f));
                var txt = UiKit.AddText(UiKit.Stretch(rt, "Label", 3, 1, 3, 1), ToolLabels[i], 17, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
                txt.lineSpacing = 0.98f;
                var btn = rt.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.transition = Selectable.Transition.None;
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                int captured = i;
                btn.onClick.AddListener(() => SelectTool(captured, true));
                var fx = rt.gameObject.AddComponent<UiButtonFx>();
                fx.Bind(btn, bg, Palette.PanelAlt);
                _toolBgs.Add(bg);
                _toolOutlines.Add(outline);
                _toolTexts.Add(txt);
                _toolFx.Add(fx);
                _toolLabelsRuntime.Add(ToolLabels[i]);
            }

            var infoBox = UiKit.TL(_rightPanel, "ToolInfoBox", 16, 298, 368, 82);
            UiKit.Round(infoBox, new Color(0.026f, 0.044f, 0.115f, 0.85f), false);
            UiKit.AddOutline(infoBox, new Color(0.24f, 0.34f, 0.62f, 0.65f));
            _toolInfoTitle = Lbl(infoBox, "ToolTitle", "", 14, 8, 340, 30, 22, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            _toolInfoDesc = Lbl(infoBox, "ToolDesc", "", 14, 38, 340, 38, 17, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            // v16: when the pad brush is active the info box becomes the jump-airtime editor (no extra vertical space needed).
            _padAirRoot = UiKit.TL(_rightPanel, "PadAirRoot", 24, 302, 352, 74);
            Lbl(_padAirRoot, "PadAirTitle", "▲ 跳板 · 腾空时长", 0, 0, 210, 26, 18, Palette.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            Lbl(_padAirRoot, "PadAirHint", "左键放/选 · 右键清除", 184, 0, 168, 26, 13, Palette.Dim, TextAnchor.MiddleRight);
            Btn(_padAirRoot, "PadAirMinus", "−", 0, 31, 40, 36, () => AdjustPadAir(-0.5f), BtnStyle.Ghost, 22);
            _padAirText = Lbl(_padAirRoot, "PadAirValue", "默认 2.0 拍", 44, 31, 238, 36, 18, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Btn(_padAirRoot, "PadAirPlus", "＋", 286, 31, 40, 36, () => AdjustPadAir(0.5f), BtnStyle.Ghost, 22);
            _padAirRoot.gameObject.SetActive(false);
            UiKit.Separator(_rightPanel, 18, 394, 364, new Color(0.26f, 0.36f, 0.62f, 0.4f));

            Lbl(_rightPanel, "SecTest", "试 玩 与 测 试", 20, 408, 240, 26, 19, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            var routeBtn = Btn(_rightPanel, "AutoRouteBtn", "路线检查", 260, 406, 120, 30, CheckAutoRoute, BtnStyle.Secondary, 16);
            _routeBtnText = routeBtn.transform.Find("Label") != null ? routeBtn.transform.Find("Label").GetComponent<Text>() : null;
            Btn(_rightPanel, "TestFromHere", "▶ 从当前位置试玩  F5", 18, 442, 364, 60, StartTestPlay, BtnStyle.Primary, 26);
            Btn(_rightPanel, "TestFromStart", "从头试玩", 18, 514, 174, 46, () => { _playheadBeat = 0f; SetViewToPlayhead(); StartTestPlay(); }, BtnStyle.Secondary, 21);
            Btn(_rightPanel, "ResetCursor", "回到首拍", 204, 514, 178, 46, () => { _playheadBeat = 0f; StopPreview(false, false); SetViewToPlayhead(); UpdatePlayheadVisual(); }, BtnStyle.Ghost, 21);
            UiKit.Separator(_rightPanel, 18, 578, 364, new Color(0.26f, 0.36f, 0.62f, 0.4f));

            Lbl(_rightPanel, "SecStatus", "保 存 与 状 态", 20, 592, 260, 26, 19, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            _statusText = Lbl(_rightPanel, "StatusText", "", 18, 624, 364, 130, 20, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            Lbl(_rightPanel, "AutosaveNote", "提示：试玩、切换曲目或返回时会自动保存未保存的修改到自定义谱面。", 18, 764, 364, 44, 16, Palette.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UiKit.Separator(_rightPanel, 18, 810, 364, new Color(0.26f, 0.36f, 0.62f, 0.4f));
            Lbl(_rightPanel, "SecShortcut", "快 捷 键", 20, 822, 240, 24, 18, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            Lbl(_rightPanel, "ShortcutInfo", "滚轮 / ▲▼：滚动网格\n空格：试听 · F5：试玩 · Ctrl+S：保存\nCtrl+Z：撤销 · Esc：返回主菜单", 18, 852, 364, 80, 17, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
        }

        // ==================================================================
        // Header / counters / tools
        // ==================================================================

        private void RefreshEverything()
        {
            RefreshHeaderFields();
            ApplyToolStyles();
            RefreshToolInfo();
            RedrawGrid();
            UpdatePlayheadVisual();
            RefreshPadAirUI();
        }

        private void RefreshHeaderFields()
        {
            if (_chart == null) return;
            if (_titleField != null) _titleField.SetTextWithoutNotify(_chart.title ?? "");
            if (_artistField != null) _artistField.SetTextWithoutNotify(_chart.artist ?? "");
            if (_navTitle != null) _navTitle.text = _chart.title;
            if (_bpmText != null) _bpmText.text = Mathf.RoundToInt(_chart.bpm).ToString();
            Color accent = GameConstants.Hex(_chart.colorHex);
            if (_diffText != null) _diffText.text = _chart.difficulty;
            if (_diffBg != null)
            {
                Color fill = Color.Lerp(accent, Palette.PanelAlt, 0.72f);
                _diffBg.color = fill;
                _diffFx.SetBaseColor(fill);
            }
            if (_diffOutline != null) _diffOutline.color = new Color(accent.r, accent.g, accent.b, 0.85f);
            if (_routeBtnText != null)
                _routeBtnText.text = _chart.autoRouteValid ? "路线 ✓ 合理" : (string.IsNullOrEmpty(_chart.autoRouteError) ? "路线检查" : "路线 ✗ 有坑");
            if (_importAudioText != null) _importAudioText.text = AudioManager.IsFileAudio(_chart.audioName) ? "更换歌曲…" : "导入歌曲…";
            if (_importCoverText != null) _importCoverText.text = (!string.IsNullOrEmpty(_chart.jacket) && File.Exists(_chart.jacket)) ? "更换曲绘…" : "导入曲绘…";
            UpdateCounts();
        }

        private void CheckAutoRoute()
        {
            StopPreview(false, false);
            string err;
            bool ok = RunnerGame.RebuildAutoRoute(_chart, out err);
            _chart.autoRouteValid = ok;
            _chart.autoRouteError = ok ? "" : err;
            _isDirty = true;
            RefreshHeaderFields();
            if (ok) SetStatus("自动路线校验通过：共 " + _chart.autoRoute.Length + " 个路点。自动演示会按这条既定路线移动并击打音符。", Palette.Cyan);
            else SetStatus("自动路线不合理：" + err, Palette.Red);
        }

        private void UpdateCounts()
        {
            if (_countsTop == null) return;
            int notes = _chart.notes != null ? _chart.notes.Length : 0;
            int holds = _chart.holds != null ? _chart.holds.Length : 0;
            int pads = _chart.pads != null ? _chart.pads.Length : 0;
            int lmin = _chart.LaneMin, lmax = _chart.LaneMax;
            _countsTop.text = "光块 " + (notes + holds) + " · 跳板 " + pads + " · " + _chart.LaneCount + " 列";
            int drop = 0, fly = 0, slide = 0, gapCells = 0, gapRows = 0;
            int rows = Mathf.Min(_chart.RowCount, Mathf.CeilToInt(_chart.lengthBeats / _chart.rowStepBeats));
            for (int r = 0; r < rows; r++)
            {
                int m = _chart.MaskAtRow(r);
                string fx = _chart.FxAt(r);
                bool hasGap = false;
                for (int l = lmin; l <= lmax; l++)
                {
                    if ((m & (1 << l)) == 0) { gapCells++; hasGap = true; }
                    else if (fx[l] == 'D') drop++;
                    else if (fx[l] == 'U') fly++;
                    else if (fx[l] == 'X') slide++;
                }
                if (hasGap) gapRows++;
            }
            if (_infoStats != null)
            {
                float sec = _chart.lengthBeats * 60f / Mathf.Max(1f, _chart.bpm);
                _infoStats.text = Mathf.RoundToInt(_chart.bpm) + " BPM · " + _chart.difficulty + " · " + sec.ToString("0.0") + " 秒\n" +
                    "光块 " + notes + " + 长条 " + holds + " · 跳板 " + pads + " · " + _chart.LaneCount + " 列（扩 " + _chart.ClampedLeft + "/" + _chart.ClampedRight + "）\n" +
                    "掉落 " + drop + " · 飞天 " + fly + " · 平移 " + slide + " · 空心 " + gapCells;
            }
            if (_zoomInfo != null) _zoomInfo.text = "网格行高 " + Mathf.RoundToInt(_rowHeight) + " px  ·  显示 " + _visibleRows + " 行";
            if (_extendLeftText != null) _extendLeftText.text = "左扩 " + _chart.ClampedLeft + "/3";
            if (_extendRightText != null) _extendRightText.text = "右扩 " + _chart.ClampedRight + "/3";
            UpdatePositionInfo();
        }

        private void UpdatePositionInfo()
        {
            if (_positionInfo == null) return;
            int row = Mathf.Clamp(Mathf.FloorToInt(_playheadBeat / _chart.rowStepBeats + 0.0001f), 0, Mathf.Max(0, _chart.RowCount - 1));
            string state = _previewing ? "  ·  试听中" : "";
            _positionInfo.text = "当前位置  第 " + (row * _chart.rowStepBeats).ToString("0.0") + " 拍  ·  行 " + row + state;
        }

        private void SelectTool(int idx, bool announce)
        {
            _tool = Mathf.Clamp(idx, 0, ToolLabels.Length - 1);
            if (_tool != 4) ClearPadSelection();
            ApplyToolStyles();
            RefreshToolInfo();
            RefreshPadAirUI();
            if (announce)
            {
                if (_tool == 4) SetStatus("跳板笔刷：点空格放跳板，点已有跳板可选中；用右侧「跳板腾空」−/＋按 0.5 拍调整（未选中＝默认时长，选中后＝只改这一个）。右键或橡皮擦清除。", Palette.Gold);
                else SetStatus("已选择笔刷：" + ToolNames[_tool] + "。点击节拍格落笔，右键清除光块/跳板。", ToolColors[_tool]);
            }
        }

        private void ApplyToolStyles()
        {
            for (int i = 0; i < _toolBgs.Count; i++)
            {
                bool sel = i == _tool;
                Color accent = ToolColors[i];
                Color fill = sel ? Color.Lerp(accent, Palette.H("#0B1330"), 0.48f) : Palette.PanelAlt;
                _toolBgs[i].color = fill;
                if (_toolFx[i] != null) _toolFx[i].SetBaseColor(fill);
                _toolOutlines[i].color = sel ? accent : new Color(0.24f, 0.33f, 0.58f, 0.8f);
                _toolTexts[i].color = sel ? Color.white : new Color(0.88f, 0.92f, 1f);
            }
        }

        private void RefreshToolInfo()
        {
            if (_toolInfoTitle == null) return;
            _toolInfoTitle.text = ToolNames[_tool];
            _toolInfoTitle.color = ToolColors[_tool];
            _toolInfoDesc.text = ToolDescs[_tool];
            bool padTool = _tool == 4;
            _toolInfoTitle.gameObject.SetActive(!padTool);
            if (_toolInfoDesc != null) _toolInfoDesc.gameObject.SetActive(!padTool);
            if (_padAirRoot != null) _padAirRoot.gameObject.SetActive(padTool);
        }

        private PadData FindPadAt(int row, int lane)
        {
            if (_chart == null || _chart.pads == null) return null;
            float b = _chart.BeatOfRow(row);
            for (int i = 0; i < _chart.pads.Length; i++)
            {
                var p = _chart.pads[i];
                if (p != null && p.lane == lane && Mathf.Abs(p.beat - b) < 0.001f) return p;
            }
            return null;
        }

        private PadData SelectedPad()
        {
            if (_chart == null || _chart.pads == null || _selectedPadLane < 0) return null;
            for (int i = 0; i < _chart.pads.Length; i++)
            {
                var p = _chart.pads[i];
                if (p != null && p.lane == _selectedPadLane && Mathf.Abs(p.beat - _selectedPadBeat) < 0.001f) return p;
            }
            return null;
        }

        private void ClearPadSelection()
        {
            _selectedPadBeat = -1f;
            _selectedPadLane = -1;
        }

        private void RefreshPadAirUI()
        {
            PadData p = SelectedPad();
            if (_selectedPadLane >= 0 && p == null) ClearPadSelection();
            if (_padAirText != null && _chart != null)
            {
                _padAirText.text = p != null
                    ? "选中 " + _chart.PadAirBeats(p).ToString("0.0") + " 拍"
                    : "默认 " + _chart.jumpAirBeats.ToString("0.0") + " 拍";
                _padAirText.color = p != null ? Palette.Gold : Palette.Text;
            }
        }

        /// <summary>v16: +/- 0.5 beat. A selected pad gets its own airBeats; with none selected edits the chart default.</summary>
        private void AdjustPadAir(float delta)
        {
            if (_chart == null) return;
            if (_previewing) StopPreview(false, false);
            PadData selected = SelectedPad();
            if (_selectedPadLane >= 0 && selected == null) { ClearPadSelection(); RefreshPadAirUI(); return; }
            float step = _chart.rowStepBeats;
            if (selected != null)
            {
                float old = _chart.PadAirBeats(selected);
                int row = Mathf.RoundToInt(selected.beat / step);
                float maxAir = Mathf.Max(0.5f, (_chart.RowCount - 1 - row) * step);
                float nv = Mathf.Clamp(Mathf.Round((old + delta) * 2f) / 2f, 0.5f, Mathf.Min(12f, maxAir));
                if (Mathf.Abs(nv - old) < 0.001f) { SetStatus("跳板腾空范围 0.5–12 拍（0.5 拍步进），已到可调边界。", Palette.Gold); return; }
                PushUndo();
                selected.airBeats = nv;
                int landRow = row + Mathf.Max(1, Mathf.RoundToInt(nv / step));
                if (landRow < _chart.RowCount) EnsureTileSolid(landRow, selected.lane);
                _chart.autoRouteValid = false;
                _chart.autoRouteError = "跳板腾空已改变，请重新检查自动路线。";
                _isDirty = true;
                AfterChartEdited("第 " + selected.beat.ToString("0.0") + " 拍跳板腾空改为 " + nv.ToString("0.0") + " 拍（落点第 " + landRow + " 行已补实；右键可清除这个跳板）。", Palette.Cyan);
                RefreshPadAirUI();
            }
            else
            {
                float old = _chart.jumpAirBeats;
                float nv = Mathf.Clamp(Mathf.Round((old + delta) * 2f) / 2f, 0.5f, 12f);
                if (Mathf.Abs(nv - old) < 0.001f) { SetStatus("跳板默认腾空范围 0.5–12 拍（0.5 拍步进），已到可调边界。", Palette.Gold); return; }
                PushUndo();
                _chart.jumpAirBeats = nv;
                if (_chart.pads != null)
                {
                    for (int i = 0; i < _chart.pads.Length; i++)
                    {
                        var p = _chart.pads[i];
                        if (p == null || p.airBeats > 0.01f) continue; // individually-tuned pads keep their own time
                        int row = Mathf.RoundToInt(p.beat / step);
                        int landRow = row + Mathf.Max(1, Mathf.RoundToInt(nv / step));
                        if (landRow < _chart.RowCount) EnsureTileSolid(landRow, p.lane);
                    }
                }
                _chart.autoRouteValid = false;
                _chart.autoRouteError = "跳板腾空已改变，请重新检查自动路线。";
                _isDirty = true;
                AfterChartEdited("跳板默认腾空已设为 " + nv.ToString("0.0") + " 拍；未单独设置的跳板生效（落点已自动补实），已单独设置的跳板保持不变。", Palette.Cyan);
                RefreshPadAirUI();
            }
        }

        private void SetStatus(string text, Color? color = null)
        {
            if (_statusText == null) return;
            _statusText.text = text;
            _statusText.color = color ?? Palette.Muted;
        }

        // ==================================================================
        // Grid drawing
        // ==================================================================

        private void RedrawGrid()
        {
            if (_gridContent == null) return;
            if (_gridVisuals != null) UiKit.DestroyChildren(_gridVisuals);
            _visibleRows = Mathf.Max(4, Mathf.FloorToInt(GridViewMaxHeight / _rowHeight));
            _viewRowStart = Mathf.Clamp(_viewRowStart, MinViewStart, MaxViewStart);
            _previewFrac = Mathf.Clamp01(_previewFrac);
            _gridContent.sizeDelta = new Vector2(GridWidth, GridHeight);
            _gridInput.rect = _gridContent;
            float rowH = _rowHeight;
            float gridH = GridHeight;
            int lmin = _chart.LaneMin, lmax = _chart.LaneMax, cols = EditorLaneCount;
            float colW = (GridWidth - RulerWidth) / Mathf.Max(1, cols);

            // v2 lane headers follow the chart's dynamic 3..11 column range
            if (_laneHeaderRoot != null)
            {
                UiKit.DestroyChildren(_laneHeaderRoot);
                for (int i = 0; i < cols; i++)
                {
                    var h = UiKit.TL(_laneHeaderRoot, "LaneHeader" + i, 12 + RulerWidth + i * colW, 34, colW, 20);
                    Color hc = i == 5 ? Palette.Cyan : ((i >= lmin && i <= lmax) ? Palette.Muted : new Color(0.40f, 0.46f, 0.62f));
                    UiKit.AddText(h, "轨道 " + (i + 1) + (i == 5 ? " ●中" : ""), 14, hc, TextAnchor.MiddleCenter, FontStyle.Bold);
                }
            }

            // ruler background
            var rulerBg = UiKit.TL(_gridVisuals, "RulerBg", 0, 0, RulerWidth, gridH);
            UiKit.AddImage(rulerBg, new Color(0.028f, 0.046f, 0.115f, 0.9f), false, false);

            // One extra row is drawn above the viewport (negative vr). During preview the whole row grid is shifted by
            // a fractional amount, so the blue character line stays fixed while the grid moves down at a constant speed.
            for (int vr = -1; vr < _visibleRows; vr++)
            {
                // v6: falling-note editor — later beats are on top, earlier beats are below.
                // (_viewRowStart is the bottom-most / earliest visible row.)
                int row = _viewRowStart + (_visibleRows - 1 - vr);
                if (row < 0 || row >= _chart.RowCount) continue;
                float y = vr * rowH;
                bool beatStart = (row % 2) == 0;
                var bg = UiKit.TL(_gridVisuals, "RowBg", RulerWidth, y, GridWidth - RulerWidth, rowH);
                UiKit.AddImage(bg, beatStart ? new Color(0.060f, 0.095f, 0.21f, 1f) : new Color(0.043f, 0.070f, 0.16f, 1f), false, false);

                if (beatStart)
                {
                    var beatLbl = UiKit.TL(_gridVisuals, "BeatLbl", 4, y, RulerWidth - 12, rowH);
                    UiKit.AddText(beatLbl, Mathf.RoundToInt(row * _chart.rowStepBeats).ToString(), 18, Palette.Text, TextAnchor.MiddleRight, FontStyle.Bold, false, ArtLib.FontNum);
                    var line = UiKit.TL(_gridVisuals, "BeatLine", 0, y, GridWidth, 2);
                    UiKit.AddImage(line, new Color(0.33f, 0.48f, 0.86f, 0.46f), false, false);
                }
                else
                {
                    var tick = UiKit.TL(_gridVisuals, "HalfTick", RulerWidth - 24, y + rowH * 0.5f - 1, 16, 2);
                    UiKit.AddImage(tick, new Color(0.36f, 0.46f, 0.72f, 0.5f), false, false);
                }
                var rowLine = UiKit.TL(_gridVisuals, "RowLine", RulerWidth, y + rowH - 1, GridWidth - RulerWidth, 1);
                UiKit.AddImage(rowLine, new Color(0.26f, 0.36f, 0.62f, 0.28f), false, false);

                int mask = _chart.MaskAtRow(row);
                string fx = _chart.FxAt(row);
                for (int lane = 0; lane < EditorLaneCount; lane++)
                {
                    float cx = RulerWidth + lane * colW + 3f;
                    float cy = y + 2f;
                    float cw = colW - 6f;
                    float ch = rowH - 4f;
                    var cell = UiKit.TL(_gridVisuals, "Cell", cx, cy, cw, ch);
                    bool present = (mask & (1 << lane)) != 0;
                    char f = fx[lane];
                    bool hasPad = _chart.PadAt(row, lane);
                    PadData padHere = hasPad ? FindPadAt(row, lane) : null;
                    bool laneInRange = lane >= lmin && lane <= lmax;
                    List<NoteData> cellNotes = _chart.NotesInRow(row, lane);
                    cellNotes.Sort((a, b) => a.color.CompareTo(b.color));
                    Color fill, border;
                    if (!present)
                    {
                        if (!laneInRange)
                        {
                            // all 11 tracks are shown; lanes outside the default middle five are editable but not active yet
                            fill = new Color(0.032f, 0.043f, 0.095f, 0.90f);
                            border = new Color(0.30f, 0.37f, 0.52f, 0.35f);
                        }
                        else
                        {
                            fill = new Color(0.025f, 0.032f, 0.078f, 0.98f);
                            border = new Color(0.64f, 0.25f, 0.38f, 0.55f);
                        }
                    }
                    else if (f == 'D')
                    {
                        fill = new Color(0.22f, 0.125f, 0.075f, 0.96f);
                        border = new Color(1f, 0.61f, 0.3f, 0.62f);
                    }
                    else if (f == 'U')
                    {
                        fill = new Color(0.16f, 0.115f, 0.32f, 0.96f);
                        border = new Color(0.61f, 0.48f, 1f, 0.66f);
                    }
                    else if (f == 'X')
                    {
                        fill = new Color(0.075f, 0.215f, 0.23f, 0.96f);
                        border = new Color(0.36f, 0.85f, 0.8f, 0.7f);
                    }
                    else if (hasPad)
                    {
                        fill = new Color(0.20f, 0.17f, 0.075f, 0.96f);
                        border = new Color(1f, 0.83f, 0.36f, 0.72f);
                        if (padHere != null && _selectedPadLane == padHere.lane && Mathf.Abs(_selectedPadBeat - padHere.beat) < 0.001f)
                            border = Palette.Cyan;
                    }
                    else
                    {
                        fill = new Color(0.075f, 0.115f, 0.25f, 0.95f);
                        border = new Color(0.28f, 0.4f, 0.7f, 0.6f);
                    }
                    UiKit.Round(cell, fill, false);
                    UiKit.AddOutline(cell, border);

                    if (!present)
                    {
                        var voidLbl = UiKit.Stretch(cell, "VoidText", 0, 0, 0, 0);
                        if (laneInRange) UiKit.AddText(voidLbl, "×  虚空", 17, new Color(0.82f, 0.48f, 0.58f, 0.62f), TextAnchor.MiddleCenter, FontStyle.Bold);
                        else UiKit.AddText(voidLbl, "未启用", 14, new Color(0.45f, 0.52f, 0.68f, 0.55f), TextAnchor.MiddleCenter, FontStyle.Normal);
                    }
                    else
                    {
                        if (f == 'D')
                        {
                            var badge = UiKit.TR(cell, "BadgeD", 4, 2, Mathf.Min(108f, cw - 6f), 22);
                            UiKit.AddText(badge, "↓ 掉落", 15, Palette.Orange, TextAnchor.MiddleRight, FontStyle.Bold);
                        }
                        else if (f == 'U')
                        {
                            var badge = UiKit.TR(cell, "BadgeU", 4, 2, Mathf.Min(108f, cw - 6f), 22);
                            UiKit.AddText(badge, "↑ 飞天", 15, Palette.Violet, TextAnchor.MiddleRight, FontStyle.Bold);
                        }
                        else if (f == 'X')
                        {
                            var badge = UiKit.TR(cell, "BadgeX", 4, 2, Mathf.Min(108f, cw - 6f), 22);
                            UiKit.AddText(badge, "↔ 平移", 15, Palette.H("#5AD8C8"), TextAnchor.MiddleRight, FontStyle.Bold);
                        }
                        if (hasPad)
                        {
                            var padLbl = UiKit.TL(cell, "PadBadge", 8, 2, 120, 22);
                            bool padSelected = padHere != null && _selectedPadLane == padHere.lane && Mathf.Abs(_selectedPadBeat - padHere.beat) < 0.001f;
                            UiKit.AddText(padLbl, "▲ " + _chart.PadAirBeats(padHere).ToString("0.0") + "拍", 15,
                                padSelected ? Palette.Cyan : Palette.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
                        }
                    }

                    if (cellNotes != null && cellNotes.Count > 0)
                    {
                        float sz = Mathf.Clamp(ch - 22f, 26f, 38f);
                        bool chord = cellNotes.Count >= 2;
                        for (int ni = 0; ni < cellNotes.Count && ni < 2; ni++)
                        {
                            var n = cellNotes[ni];
                            float ix = cw * 0.5f - sz * 0.5f;
                            if (chord) ix += ni == 0 ? -21f : 21f;
                            float iy = ch * 0.54f - sz * 0.5f;
                            var icon = UiKit.TL(cell, "NoteIcon", ix, iy, sz, sz);
                            UiKit.AddImage(icon, Color.white, false, false, ArtLib.Spr(n.color == 0 ? "note_blue" : "note_red"));
                            if (ni == 0 && n.height >= 1.9f)
                            {
                                var air = UiKit.BL(cell, "AirLbl", 8, 1, 60, 18);
                                UiKit.AddText(air, "AIR", 13, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
                            }
                        }
                    }

                    // v2 HOLD cells: a colored bar + "长条 N拍" marker (bar sits above the note icon)
                    if (_chart.holds != null)
                    {
                        float lo = _chart.BeatOfRow(row) - 0.0001f;
                        float hi = _chart.BeatOfRow(row + 1) - 0.0001f;
                        for (int hi2 = 0; hi2 < _chart.holds.Length; hi2++)
                        {
                            var hh = _chart.holds[hi2];
                            if (hh == null || hh.lane != lane || hh.beat < lo || hh.beat >= hi) continue;
                            Color hc = hh.color == 0 ? Palette.Cyan : Palette.Red;
                            float bw = Mathf.Min(20f, cw * 0.4f);
                            var hbar = UiKit.TL(cell, "HoldBar", cw * 0.5f - bw * 0.5f, ch * 0.24f, bw, Mathf.Max(18f, rowH - 16f));
                            UiKit.Round(hbar, new Color(hc.r, hc.g, hc.b, 0.55f), false);
                            UiKit.AddOutline(hbar, hc);
                            var hlbl = UiKit.BL(cell, "HoldLbl", 4f, 1f, Mathf.Min(cw - 8f, 82f), 18f);
                            UiKit.AddText(hlbl, "长条 " + (hh.lengthBeats > 0f ? hh.lengthBeats : 1f) + "拍", 12, hc, TextAnchor.MiddleLeft, FontStyle.Bold);
                        }
                    }
                }
            }

            // ruler/content separator
            var vline = UiKit.TL(_gridVisuals, "RulerLine", RulerWidth - 1, 0, 2, gridH);
            UiKit.AddImage(vline, new Color(0.34f, 0.5f, 0.88f, 0.55f), false, false);

            if (_hoverRect != null) { _hoverRect.SetAsLastSibling(); _hoverRect.gameObject.SetActive(false); }
            if (_playheadLine != null) _playheadLine.SetAsLastSibling();
            if (_gridVisuals != null) _gridVisuals.anchoredPosition = new Vector2(0f, _previewing ? -_previewFrac * _rowHeight : 0f);
            UpdatePlayheadVisual();
            UpdateCounts();
        }

        private Vector2 CellTopLeft(Vector2 local)
        {
            // local is relative to the grid's top-left pivot (x right, y down)
            int vr = Mathf.FloorToInt((-local.y - _previewFrac * _rowHeight) / _rowHeight);
            float lx = local.x - RulerWidth;
            int lane = Mathf.FloorToInt(lx / LaneColWidth);
            return new Vector2(vr, lane);
        }

        private bool LocateCell(Vector2 local, out int row, out int lane, out int vr)
        {
            row = -1; lane = -1; vr = -1;
            if (local.x < RulerWidth) return false;
            // the whole row layer is shifted down by _previewFrac*rowHeight; compensate so clicks stay on the visible cell
            vr = Mathf.FloorToInt((-local.y - _previewFrac * _rowHeight) / _rowHeight);
            float colW = (GridWidth - RulerWidth) / EditorLaneCount;
            int col = Mathf.FloorToInt((local.x - RulerWidth) / colW);
            if (vr < 0 || vr >= _visibleRows || col < 0 || col >= EditorLaneCount) return false;
            lane = col;
            row = _viewRowStart + (_visibleRows - 1 - vr);
            return row >= 0 && row < _chart.RowCount;
        }

        public void EditorPointerMove(Vector2 local)
        {
            int row, lane, vr;
            if (_hoverRect == null) return;
            if (!LocateCell(local, out row, out lane, out vr) || _previewing)
            {
                _hoverRect.gameObject.SetActive(false);
                return;
            }
            _hoverRect.gameObject.SetActive(true);
            float colW = (GridWidth - RulerWidth) / EditorLaneCount;
            _hoverRect.sizeDelta = new Vector2(colW - 4f, _rowHeight - 4f);
            _hoverRect.anchoredPosition = new Vector2(RulerWidth + lane * colW + 2f, -(vr * _rowHeight + _previewFrac * _rowHeight + 2f));
        }

        public void EditorPointerExit()
        {
            if (_hoverRect != null) _hoverRect.gameObject.SetActive(false);
        }

        public void EditorScroll(float delta)
        {
            if (Mathf.Abs(delta) < 0.01f) return;
            StopPreview(false, false);
            // falling layout: wheel up reveals LATER beats (higher on screen); wheel down goes back toward earlier beats
            int step = delta > 0 ? 3 : -3;
            SetViewRow(_viewRowStart + step);
        }

        public void EditorClick(Vector2 local, PointerEventData.InputButton button)
        {
            if (_previewing) StopPreview(false, false);
            int row, lane, vr;
            if (!LocateCell(local, out row, out lane, out vr)) return;
            float clickedBeat = _chart.BeatOfRow(row); // clicking edits that row; the blue line never jumps to it
            if (button == PointerEventData.InputButton.Right)
            {
                PushUndo();
                bool changed = RemoveNotesInCell(row, lane);
                changed |= RemovePadAt(row, lane);
                if (changed)
                {
                    _isDirty = true;
                    AfterChartEdited("已清除第 " + clickedBeat.ToString("0.0") + " 拍 / 轨道 " + (lane + 1) + " 的光块与跳板。", Palette.Muted);
                }
                else
                {
                    PopUndoIfUnchanged();
                    SetStatus("该格没有可清除的光块或跳板。", Palette.Dim);
                }
                UpdatePlayheadVisual();
                return;
            }
            if (button != PointerEventData.InputButton.Left) return;
            if (_tool == 4 && TrySelectPadAt(row, lane)) return;
            ApplyToolAt(row, lane);
            UpdatePlayheadVisual();
        }

        /// <summary>v16: with the pad brush, left-clicking an existing pad selects it for individual airtime editing.</summary>
        private bool TrySelectPadAt(int row, int lane)
        {
            var p = FindPadAt(row, lane);
            if (p == null) return false;
            _selectedPadBeat = p.beat;
            _selectedPadLane = p.lane;
            RefreshPadAirUI();
            RedrawGrid();
            SetStatus("已选中第 " + p.beat.ToString("0.0") + " 拍（轨道 " + (p.lane + 1) + "）的跳板，当前腾空 " +
                      _chart.PadAirBeats(p).ToString("0.0") + " 拍。用右侧「跳板腾空」−/＋ 单独调整；右键或橡皮擦删除。", Palette.Gold);
            return true;
        }

        // ==================================================================
        // Editing operations
        // ==================================================================

        private void PushUndo()
        {
            _undo.Add(JsonUtility.ToJson(_chart));
            if (_undo.Count > 60) _undo.RemoveAt(0);
        }

        private void PopUndoIfUnchanged()
        {
            if (_undo.Count > 0) _undo.RemoveAt(_undo.Count - 1);
        }

        private void Undo()
        {
            if (_undo.Count == 0)
            {
                SetStatus("没有可撤销的操作。", Palette.Dim);
                return;
            }
            string json = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            StopPreview(false, false);
            try
            {
                var restored = JsonUtility.FromJson<ChartData>(json);
                if (restored != null)
                {
                    bool wasBuiltIn = _chart.isBuiltIn;
                    string fp = _chart.filePath;
                    _chart = restored;
                    _chart.isBuiltIn = wasBuiltIn;
                    _chart.filePath = fp;
                    _chart.EnsureDefaults();
                    _chart.EnsureRowBuffer();
                    _isDirty = true;
                    _playheadBeat = Mathf.Clamp(_playheadBeat, 0, Mathf.Max(0, _chart.lengthBeats - _chart.rowStepBeats));
                    SnapScrollToPlayhead();
                    RefreshEverything();
                    SetStatus("已撤销上一步操作。", Palette.Cyan);
                }
            }
            catch (Exception e)
            {
                SetStatus("撤销失败：" + e.Message, Palette.Red);
            }
        }

        private void AfterChartEdited(string message, Color color)
        {
            StopPreview(false, false);
            _chart.EnsureRowBuffer();
            RecalculateNoteHeights();
            EnsureTilesForGroundNotes();
            RefreshHeaderFields();
            RedrawGrid();
            UpdatePlayheadVisual();
            UpdatePositionInfo();
            RefreshPadAirUI();
            SetStatus(message, color);
        }

        private void ApplyToolAt(int row, int lane)
        {
            PushUndo();
            // All 11 lanes are visible/editable. Painting in an outer lane automatically enables it
            // (default charts keep only the middle five lanes active).
            if (_tool != 3 && (lane < _chart.LaneMin || lane > _chart.LaneMax)) EnsureLaneActive(lane);
            string msg = "";
            Color msgCol = Palette.Muted;
            float beat = _chart.BeatOfRow(row);
            if (_tool == 3) // eraser
            {
                bool changed = RemoveNotesInCell(row, lane);
                changed |= RemovePadAt(row, lane);
                if (!changed)
                {
                    PopUndoIfUnchanged();
                    SetStatus("该格没有光块或跳板可擦除。右键也可以清除。", Palette.Dim);
                    return;
                }
                msg = "已擦除第 " + beat.ToString("0.0") + " 拍 / 轨道 " + (lane + 1) + " 的光块与跳板。";
            }
            else if (_tool == 0 || _tool == 1 || _tool == 2)
            {
                EnsureTileSolid(row, lane);
                RemoveNotesInCell(row, lane);
                float h = _chart.NoteHeightForBeat(beat);
                var list = new List<NoteData>(_chart.notes);
                if (_tool == 0) list.Add(new NoteData { beat = beat, lane = lane, color = 0, height = h });
                else if (_tool == 1) list.Add(new NoteData { beat = beat, lane = lane, color = 1, height = h });
                else
                {
                    list.Add(new NoteData { beat = beat, lane = lane, color = 0, height = h });
                    list.Add(new NoteData { beat = beat, lane = lane, color = 1, height = h });
                }
                _chart.notes = list.ToArray();
                msgCol = _tool == 0 ? Palette.Cyan : (_tool == 1 ? Palette.Red : Palette.HotPink);
                msg = (_tool == 2 ? "已放置双色和弦" : (_tool == 0 ? "已放置蓝色光块" : "已放置红色光块")) +
                    " · 第 " + beat.ToString("0.0") + " 拍 · 轨道 " + (lane + 1) + (h > 1.9f ? "（空中）" : "（地面）") + "。";
            }
            else if (_tool == 4) // jump pad
            {
                float air = _chart.jumpAirBeats;
                int airRows = Mathf.Max(1, Mathf.RoundToInt(air / _chart.rowStepBeats));
                if (row + airRows >= _chart.RowCount) _chart.EnsureRowBuffer();
                EnsureTileSolid(row, lane);
                EnsureTileSolid(row + airRows, lane);
                var list = new List<PadData>(_chart.pads);
                list.Add(new PadData { beat = beat, lane = lane, airBeats = 0f });
                _chart.pads = list.ToArray();
                _selectedPadBeat = beat;
                _selectedPadLane = lane;
                msg = "已在第 " + beat.ToString("0.0") + " 拍 / 轨道 " + (lane + 1) + " 放置跳板（腾空 " + air.ToString("0.0") + " 拍，落点在第 " + (row + airRows) + " 行已自动补实）。已选中它，可用右侧「跳板腾空」单独调整。";
                msgCol = Palette.Gold;
            }
            else if (_tool == 5) // solid
            {
                EnsureTileSolid(row, lane);
                msg = "已把第 " + beat.ToString("0.0") + " 拍 / 轨道 " + (lane + 1) + " 设为实心砖。";
                msgCol = Palette.Cyan;
            }
            else if (_tool == 6) // void
            {
                ClearTile(row, lane);
                SetFx(row, lane, 'S');
                RemoveNotesInCell(row, lane);
                RemovePadAt(row, lane);
                msg = "已把第 " + beat.ToString("0.0") + " 拍 / 轨道 " + (lane + 1) + " 设为虚空（并清除了该格光块/跳板）。";
                msgCol = Palette.Muted;
            }
            else if (_tool == 7) // drop
            {
                EnsureTileSolid(row, lane);
                SetFx(row, lane, 'D');
                msg = "已设为掉落砖：跑过之后摇晃并坠入深渊。";
                msgCol = Palette.Orange;
            }
            else if (_tool == 8) // fly
            {
                EnsureTileSolid(row, lane);
                SetFx(row, lane, 'U');
                msg = "已设为飞天砖：跑过之后旋转升入星海。";
                msgCol = Palette.Violet;
            }
            else if (_tool == 11) // horizontal slide
            {
                EnsureTileSolid(row, lane);
                SetFx(row, lane, 'X');
                msg = "已设为平移砖：只有旁边是空格时才会滑过去（不会与其他地砖重叠），约 1.8 秒后消失。";
                msgCol = Palette.H("#5AD8C8");
            }
            else if (_tool == 9 || _tool == 10) // v2 HOLD brushes (1 beat long)
            {
                int color = _tool == 10 ? 1 : 0;
                float len = 1.0f;
                RemoveNotesInCell(row, lane);
                int r1 = Mathf.Min(_chart.RowCount - 1, row + Mathf.RoundToInt(len / _chart.rowStepBeats) - 1);
                for (int r = row; r <= r1; r++) EnsureTileSolid(r, lane);
                var hl = new List<HoldData>(_chart.holds ?? new HoldData[0]);
                hl.Add(new HoldData { beat = beat, lane = lane, color = color, lengthBeats = len, height = 1.32f });
                _chart.holds = hl.ToArray();
                msgCol = color == 0 ? Palette.Cyan : Palette.Red;
                msg = "已放置" + (color == 0 ? "蓝" : "红") + "色长条：第 " + beat.ToString("0.0") + " 拍起，" + len +
                    " 拍（" + (r1 - row + 1) + " 格）；按住" + (color == 0 ? "左" : "右") + "键并留在本列，松手或移开会 MISS。";
            }
            _isDirty = true;
            AfterChartEdited(msg, msgCol);
        }

        private bool EnsureTileSolid(int row, int lane)
        {
            if (row < 0 || row >= _chart.RowCount) return false;
            bool wasPresent = _chart.HasTile(row, lane);
            _chart.rows[row].mask |= (1 << lane);
            if (!wasPresent) SetFx(row, lane, 'S');
            return !wasPresent;
        }

        private void EnsureLaneActive(int lane)
        {
            if (lane < _chart.LaneMin) _chart.leftExtra = Mathf.Clamp(3 - lane, 0, 3);
            if (lane > _chart.LaneMax) _chart.rightExtra = Mathf.Clamp(lane - 7, 0, 3);
        }

        private void ClearTile(int row, int lane)
        {
            if (row < 0 || row >= _chart.RowCount) return;
            _chart.rows[row].mask &= ~(1 << lane);
        }

        private void SetFx(int row, int lane, char c)
        {
            if (row < 0 || row >= _chart.RowCount) return;
            char[] chars = _chart.FxAt(row).ToCharArray();
            chars[lane] = c;
            _chart.rows[row].fx = new string(chars);
        }

        private bool RemoveNotesInCell(int row, int lane)
        {
            var list = new List<NoteData>();
            float lo = _chart.BeatOfRow(row) - 0.0001f;
            float hi = _chart.BeatOfRow(row + 1) - 0.0001f;
            bool removed = false;
            for (int i = 0; i < _chart.notes.Length; i++)
            {
                var n = _chart.notes[i];
                if (n.lane == lane && n.beat >= lo && n.beat < hi) { removed = true; continue; }
                list.Add(n);
            }
            if (removed) _chart.notes = list.ToArray();

            // v2: placing/erasing a normal note in a cell also removes a HOLD that starts in that cell.
            if (_chart.holds != null && _chart.holds.Length > 0)
            {
                var hl = new List<HoldData>();
                int before = _chart.holds.Length;
                for (int i = 0; i < _chart.holds.Length; i++)
                {
                    var h = _chart.holds[i];
                    if (h == null) continue;
                    if (h.lane == lane && h.beat >= lo && h.beat < hi) { removed = true; continue; }
                    hl.Add(h);
                }
                if (hl.Count != before) _chart.holds = hl.ToArray();
            }
            return removed;
        }

        private bool RemovePadAt(int row, int lane)
        {
            float b = _chart.BeatOfRow(row);
            var list = new List<PadData>();
            bool removed = false;
            for (int i = 0; i < _chart.pads.Length; i++)
            {
                var p = _chart.pads[i];
                if (p.lane == lane && Mathf.Abs(p.beat - b) < 0.0001f) { removed = true; continue; }
                list.Add(p);
            }
            if (removed)
            {
                _chart.pads = list.ToArray();
                if (_selectedPadLane == lane && Mathf.Abs(_selectedPadBeat - b) < 0.0001f)
                {
                    ClearPadSelection();
                    RefreshPadAirUI();
                }
            }
            return removed;
        }

        private void RecalculateNoteHeights()
        {
            if (_chart.notes == null) return;
            for (int i = 0; i < _chart.notes.Length; i++)
            {
                var n = _chart.notes[i];
                if (n == null) continue;
                n.height = _chart.NoteHeightForBeat(n.beat);
            }
        }

        private void EnsureTilesForGroundNotes()
        {
            if (_chart.notes == null) return;
            for (int i = 0; i < _chart.notes.Length; i++)
            {
                var n = _chart.notes[i];
                if (n == null || n.height >= 1.9f) continue;
                int r = _chart.RowOfBeat(n.beat);
                if (r >= 0 && r < _chart.RowCount) _chart.rows[r].mask |= (1 << n.lane);
            }
            // v2: every cell covered by a HOLD stays solid, with a plain 'S' fx.
            if (_chart.holds != null)
            {
                for (int i = 0; i < _chart.holds.Length; i++)
                {
                    var h = _chart.holds[i];
                    if (h == null) continue;
                    h.height = 1.32f;
                    float len = h.lengthBeats > 0.01f ? h.lengthBeats : 1f;
                    int r0 = _chart.RowOfBeat(h.beat);
                    int r1 = _chart.RowOfBeat(h.beat + len - 0.0001f);
                    for (int r = Mathf.Max(0, r0); r <= r1 && r < _chart.RowCount; r++)
                    {
                        _chart.rows[r].mask |= (1 << h.lane);
                        SetFx(r, h.lane, 'S');
                    }
                }
            }
        }

        // ==================================================================
        // Editing operations: metadata / navigation
        // ==================================================================

        private void OnTitleEdited(string value)
        {
            value = (value ?? "").Trim();
            if (value.Length == 0)
            {
                if (_titleField != null) _titleField.SetTextWithoutNotify(_chart.title);
                return;
            }
            if (value == _chart.title) return;
            PushUndo();
            _chart.title = value;
            _isDirty = true;
            RefreshHeaderFields();
            SetStatus("曲名已改为「" + value + "」，记得保存。", Palette.Cyan);
        }

        private void OnArtistEdited(string value)
        {
            value = (value ?? "").Trim();
            if (value.Length == 0) value = "我的原创谱面";
            if (value == _chart.artist) return;
            PushUndo();
            _chart.artist = value;
            _isDirty = true;
            SetStatus("作者已改为「" + value + "」。", Palette.Cyan);
        }

        private void ChangeBpm(int delta)
        {
            int oldBpm = Mathf.RoundToInt(_chart.bpm);
            int newBpm = Mathf.Clamp(oldBpm + delta, 40, 300);
            if (newBpm == oldBpm) return;
            PushUndo();
            StopPreview(false, false);
            _chart.bpm = newBpm;
            bool hasAudio = !string.IsNullOrEmpty(_chart.audioName);
            if (hasAudio)
            {
                // The imported recording always stays the real song. Keep its playable length in beats in sync
                // with the new BPM instead of silently swapping to a metronome when BPM != sourceBpm.
                AudioClip clip = _app.Audio.Clip(_chart.audioName);
                float newLength = clip != null && clip.length > 0.05f
                    ? clip.length * newBpm / 60f
                    : _chart.lengthBeats * newBpm / Mathf.Max(1f, oldBpm);
                float step = _chart.rowStepBeats;
                newLength = Mathf.Round(newLength / step) * step;
                float authored = HighestAuthoredBeat();
                if (authored > 0f) newLength = Mathf.Max(newLength, Mathf.Ceil((authored + step * 4f) / step) * step);
                _chart.lengthBeats = Mathf.Max(step * 4f, newLength);
                _chart.sourceBpm = newBpm;
                _chart.EnsureRowBuffer();
            }
            else
            {
                _chart.sourceBpm = newBpm;
            }
            _isDirty = true;
            _playheadBeat = Mathf.Clamp(_playheadBeat, 0f, MaxPlayheadBeat);
            SnapScrollToPlayhead();
            RefreshHeaderFields();
            RedrawGrid();
            UpdatePlayheadVisual();
            UpdatePositionInfo();
            SetStatus("BPM 已设为 " + newBpm + "。" + (hasAudio
                    ? "试听/试玩继续使用原曲，不再改用节拍器；已按 " + newBpm + " BPM 重算总拍数为 " + _chart.lengthBeats.ToString("0.#") + " 拍（约 " + (_chart.lengthBeats * 60f / newBpm).ToString("0.0") + " 秒）。已写音符的拍号位置不变。"
                    : "尚未导入歌曲，试听/试玩使用 " + newBpm + " BPM 节拍器。"), Palette.Gold);
        }

        private float HighestAuthoredBeat()
        {
            float last = 0f;
            if (_chart.notes != null) for (int i = 0; i < _chart.notes.Length; i++) if (_chart.notes[i] != null) last = Mathf.Max(last, _chart.notes[i].beat);
            if (_chart.holds != null) for (int i = 0; i < _chart.holds.Length; i++) if (_chart.holds[i] != null) last = Mathf.Max(last, _chart.holds[i].beat + Mathf.Max(0f, _chart.holds[i].lengthBeats));
            if (_chart.pads != null) for (int i = 0; i < _chart.pads.Length; i++) if (_chart.pads[i] != null) last = Mathf.Max(last, _chart.pads[i].beat);
            if (_chart.autoRoute != null) for (int i = 0; i < _chart.autoRoute.Length; i++) if (_chart.autoRoute[i] != null) last = Mathf.Max(last, _chart.autoRoute[i].beat);
            return last;
        }

        /// <summary>v2: extend the active grid by one column on the left or right (max 3 per side).</summary>
        private void ExtendSide(bool left)
        {
            if (_chart == null) return;
            int cur = left ? _chart.ClampedLeft : _chart.ClampedRight;
            if (cur >= 3)
            {
                SetStatus(left ? "左侧已扩展到上限 3 列（总计最多 11 列）。" : "右侧已扩展到上限 3 列（总计最多 11 列）。", Palette.Gold);
                return;
            }
            StopPreview(false, false);
            PushUndo();
            if (left) _chart.leftExtra = cur + 1; else _chart.rightExtra = cur + 1;
            _chart.EnsureRowBuffer();
            int am = _chart.ActiveMask();
            int newLane = left ? _chart.LaneMin : _chart.LaneMax;
            for (int r = 0; r < _chart.RowCount; r++)
            {
                var row = _chart.rows[r];
                if (row == null) continue;
                row.mask &= am;
                row.mask |= (1 << newLane);
                char[] a = _chart.FxAt(r).ToCharArray();
                a[newLane] = 'S';
                row.fx = new string(a);
            }
            SnapScrollToPlayhead();
            _isDirty = true;
            RefreshEverything();
            SetStatus("已在" + (left ? "左" : "右") + "侧扩展 1 列：当前 " + _chart.LaneCount + " 列（左扩 " + _chart.ClampedLeft + "/3，右扩 " + _chart.ClampedRight + "/3）。注意最外列之外没有护栏，滑出去会坠入虚空。", Palette.Cyan);
        }

        private static readonly string[] DiffNames = { "轻松", "标准", "困难", "自定义" };
        private static readonly string[] DiffKeys = { "easy", "normal", "hard", "custom" };
        private static readonly string[] DiffHex = { "#3EDCFF", "#6F7DFF", "#FF5B8D", "#FFD35C" };

        private void CycleDifficulty()
        {
            PushUndo();
            int idx = 0;
            for (int i = 0; i < DiffNames.Length; i++) if (DiffNames[i] == _chart.difficulty || DiffKeys[i] == _chart.difficultyKey) { idx = i; break; }
            idx = (idx + 1) % DiffNames.Length;
            _chart.difficulty = DiffNames[idx];
            _chart.difficultyKey = DiffKeys[idx];
            _chart.colorHex = DiffHex[idx];
            _isDirty = true;
            RefreshHeaderFields();
            RedrawGrid();
            SetStatus("难度已改为「" + _chart.difficulty + "」，主题色随之更新。", Palette.Cyan);
        }

        private void SwitchChart(int delta)
        {
            if (_isDirty) SaveChart(true);
            StopPreview(false, false);
            var all = SaveSystem.LoadAllCharts(true);
            if (all == null || all.Count == 0) return;
            int idx = 0;
            for (int i = 0; i < all.Count; i++) if (all[i].id == _chart.id) { idx = i; break; }
            idx = (idx + delta + all.Count) % all.Count;
            var src = all[idx];
            LoadChartIntoEditor(src.Clone(), src.isBuiltIn, "已打开「" + src.title + "」" + (src.isBuiltIn ? "（内置谱面；保存后会存为你的自定义版本）" : "（自定义谱面）") + "。");
        }

        private void NewChart()
        {
            if (_isDirty) SaveChart(true);
            StopPreview(false, false);
            var blank = SaveSystem.CreateBlankChart();
            LoadChartIntoEditor(blank, false, "已新建空白谱面。默认 120 BPM、64 拍，可用上方按钮调整 BPM 与难度；保存后出现在选曲界面。");
        }

        private void LoadChartIntoEditor(ChartData chart, bool builtIn, string status)
        {
            _chart = chart;
            _chart.EnsureDefaults();
            _chart.isBuiltIn = builtIn;
            _chart.EnsureRowBuffer();
            _isDirty = false;
            _undo.Clear();
            _selectedPadBeat = -1f;
            _selectedPadLane = -1;
            _playheadBeat = 0f;
            _viewRowStart = MinViewStart;
            _previewFrac = 0f;
            RecalculateNoteHeights();
            EnsureTilesForGroundNotes();
            BuildUi();
            RefreshEverything();
            SetStatus(status, Palette.Muted);
            _app.Audio.PlaySfx("sfx_click", 0.5f);
        }

        private void ScrollRows(int delta)
        {
            if (_previewing) return;
            SetViewRow(_viewRowStart + delta);
        }

        private void SetViewRow(int start)
        {
            int clamped = Mathf.Clamp(start, MinViewStart, MaxViewStart);
            if (clamped == _viewRowStart) return;
            _viewRowStart = clamped;
            // wheel / scroll buttons only move the chart; the blue line is fixed and the beat under it changes
            _playheadBeat = Mathf.Clamp(Mathf.Round(RowAtLine) * _chart.rowStepBeats, 0f, MaxPlayheadBeat);
            RedrawGrid();
            UpdatePlayheadVisual();
            UpdatePositionInfo();
        }

        private void JumpToBeat(float beat)
        {
            StopPreview(false, false);
            _playheadBeat = Mathf.Clamp(beat, 0f, MaxPlayheadBeat);
            SnapScrollToPlayhead();
            RedrawGrid();
            UpdatePlayheadVisual();
            UpdatePositionInfo();
        }

        private void ChangeZoom(int delta)
        {
            if (_previewing) StopPreview(false, false);
            int newIndex = Mathf.Clamp(_zoomIndex + delta, 0, RowHeights.Length - 1);
            if (newIndex == _zoomIndex) return;
            _zoomIndex = newIndex;
            _rowHeight = RowHeights[_zoomIndex];
            _visibleRows = Mathf.Max(4, Mathf.FloorToInt(GridViewMaxHeight / _rowHeight));
            SnapScrollToPlayhead(); // keep the same beat under the fixed line; its screen Y stays 682
            RedrawGrid();
            UpdateCounts();
            UpdatePlayheadVisual();
            UpdatePositionInfo();
        }

        private void NudgePlayhead(float beats)
        {
            StopPreview(false, false);
            float step = _chart.rowStepBeats;
            _playheadBeat = Mathf.Clamp((Mathf.Round(_playheadBeat / step) + Mathf.Round(beats / step)) * step, 0f, MaxPlayheadBeat);
            SnapScrollToPlayhead(); // scroll the chart so the new beat sits exactly under the fixed blue line
            RedrawGrid();
            UpdatePlayheadVisual();
            UpdatePositionInfo();
        }

        private void SetViewToPlayhead()
        {
            SnapScrollToPlayhead();
            RedrawGrid();
            UpdatePlayheadVisual();
            UpdatePositionInfo();
        }

        /// <summary>Put the current beat exactly on the fixed blue line using integer viewStart + fractional scroll offset.</summary>
        private void SnapScrollToPlayhead()
        {
            float fRow = _playheadBeat / Mathf.Max(0.0001f, _chart.rowStepBeats);
            float desired = fRow + FixedLineY / _rowHeight - (_visibleRows - 1);
            int baseStart = Mathf.FloorToInt(desired + 0.0001f);
            int clamped = Mathf.Clamp(baseStart, MinViewStart, MaxViewStart);
            _viewRowStart = clamped;
            _previewFrac = clamped == baseStart ? Mathf.Clamp01(desired - baseStart) : 0f;
            // if an extreme chart end clamped the scroll, keep the reported beat in sync with what is under the line
            float rowAtLine = RowAtLine;
            if (Mathf.Abs(rowAtLine - fRow) > 0.01f)
                _playheadBeat = Mathf.Clamp(Mathf.Round(rowAtLine) * _chart.rowStepBeats, 0f, MaxPlayheadBeat);
        }

        private void EnsurePlayheadInView()
        {
            SnapScrollToPlayhead();
            RedrawGrid();
        }

        private void UpdatePlayheadVisual()
        {
            if (_playheadLine == null) return;
            // v14: the blue line is pinned to the same screen Y in editing, wheel scrolling, zooming and preview.
            _playheadLine.gameObject.SetActive(true);
            _playheadLine.anchoredPosition = new Vector2(0f, -FixedLineY);
            Color c = Palette.Cyan;
            if (_playheadImg != null) _playheadImg.color = new Color(c.r, c.g, c.b, 0.95f);
            _playheadLine.SetAsLastSibling();
        }

        /// <summary>v9: put the current beat on the fixed blue character line (PreviewLineRowsFromBottom from the bottom)
        /// and split the scroll position into an integer start row + a fractional pixel offset.</summary>
        private void SetPreviewScroll(float beat)
        {
            if (!_previewing) return;
            float fRow = beat / Mathf.Max(0.0001f, _chart.rowStepBeats);
            float desired = fRow + FixedLineY / _rowHeight - (_visibleRows - 1);
            int baseStart = Mathf.Clamp(Mathf.FloorToInt(desired + 0.0001f), MinViewStart, MaxViewStart);
            float frac = Mathf.Clamp01(desired - baseStart);
            bool changed = baseStart != _viewRowStart;
            _viewRowStart = baseStart;
            _previewFrac = frac;
            if (changed) RedrawGrid();
            else
            {
                if (_gridVisuals != null) _gridVisuals.anchoredPosition = new Vector2(0f, -_previewFrac * _rowHeight);
                UpdatePlayheadVisual();
            }
        }

        // ==================================================================
        // Save / preview / test
        // ==================================================================

        private bool SaveChart(bool silent)
        {
            try
            {
                _chart.EnsureDefaults();
                _chart.EnsureRowBuffer();
                RecalculateNoteHeights();
                _chart.noteCount = _chart.notes.Length + (_chart.holds != null ? _chart.holds.Length : 0);
                _chart.padCount = _chart.pads.Length;
                string routeErr;
                bool routeOk = RunnerGame.RebuildAutoRoute(_chart, out routeErr);
                _chart.autoRouteValid = routeOk;
                _chart.autoRouteError = routeOk ? "" : routeErr;
                string path = SaveSystem.SaveCustom(_chart);
                _chart.isBuiltIn = false;
                _isDirty = false;
                RefreshHeaderFields();
                if (!silent) SetStatus(routeOk
                    ? "已保存到自定义谱面：" + System.IO.Path.GetFileName(path) + "\n自动路线校验通过（" + _chart.autoRoute.Length + " 个路点），可点选曲界面的 Autoplay 自动演示。"
                    : "已保存：" + System.IO.Path.GetFileName(path) + "\n但自动路线不合理：" + routeErr,
                    routeOk ? Palette.Green : Palette.Red);
                return true;
            }
            catch (Exception e)
            {
                SetStatus("保存失败：" + e.Message, Palette.Red);
                return false;
            }
        }

        /// <summary>v13: export chart info + bundled custom audio/cover as one portable .llchart file.</summary>
        private void ExportChartPackage()
        {
            StopPreview(false, false);
            if (!SaveChart(true))
            {
                SetStatus("导出失败：保存谱面时发生错误。", Palette.Red);
                return;
            }
            string safeTitle = SafeAssetPart(_chart.title);
            string target = FilePicker.SaveFile("导出鲸跃谱面包（.llchart）", "鲸跃谱面包 (*.llchart)|*.llchart|所有文件|*.*|", safeTitle + ChartPackage.Extension, "llchart");
            if (string.IsNullOrEmpty(target)) return;
            if (string.IsNullOrEmpty(Path.GetExtension(target))) target += ChartPackage.Extension;
            string msg;
            bool ok = ChartPackage.Export(_chart, target, out msg);
            if (ok) SetStatus(msg + "\n把这个 .llchart 文件发给别人，对方在制谱工坊 → 谱面库 →「导入谱面包」就能直接加载。", Palette.Cyan);
            else SetStatus("导出失败：" + msg, Palette.Red);
        }

        // ---------------------------------------------------------------
        // v9: import a custom song file / jacket image into this chart
        // ---------------------------------------------------------------

        private static string SafeAssetPart(string s)
        {
            if (string.IsNullOrEmpty(s)) return "custom";
            foreach (char ch in Path.GetInvalidFileNameChars()) s = s.Replace(ch, '_');
            return s;
        }

        private string CustomAssetDir
        {
            get { return SaveSystem.CustomAssetsDir; }
        }

        private void ImportSong()
        {
            StopPreview(false, false);
            string src = FilePicker.OpenFile("导入歌曲（MP3 / OGG / WAV）", "音频文件 (*.mp3;*.ogg;*.wav)|*.mp3;*.ogg;*.wav|所有文件|*.*|", "mp3");
            if (string.IsNullOrEmpty(src)) return;
            string ext = (Path.GetExtension(src) ?? "").ToLowerInvariant();
            if (ext != ".mp3" && ext != ".ogg" && ext != ".wav")
            {
                SetStatus("不支持的歌曲格式：只支持 MP3 / OGG / WAV。", Palette.Red);
                return;
            }
            try
            {
                string dest = Path.Combine(CustomAssetDir, SafeAssetPart(_chart.id) + "_song" + ext);
                if (!string.Equals(Path.GetFullPath(src), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
                    File.Copy(src, dest, true);
                StartCoroutine(ImportSongRoutine(dest));
            }
            catch (Exception e) { SetStatus("导入歌曲失败：" + e.Message, Palette.Red); }
        }

        private IEnumerator ImportSongRoutine(string dest)
        {
            SetStatus("正在读取歌曲……", Palette.Gold);
            AudioClip clip = null;
            string err = null;
            yield return _app.Audio.LoadAudioFileRoutine(dest, (c, e) => { clip = c; err = e; });
            if (clip == null)
            {
                SetStatus("导入歌曲失败：" + (string.IsNullOrEmpty(err) ? "无法解码这个音频文件" : err), Palette.Red);
                yield break;
            }
            _chart.audioName = dest;
            _chart.sourceBpm = _chart.bpm;
            // Extend the chart to cover the full imported recording (never shrink existing authored notes).
            float songBeats = clip.length * _chart.bpm / 60f;
            float rounded = Mathf.Max(_chart.rowStepBeats * 4f, Mathf.Round(songBeats / _chart.rowStepBeats) * _chart.rowStepBeats);
            if (rounded > _chart.lengthBeats) _chart.lengthBeats = rounded;
            _chart.EnsureRowBuffer();
            _isDirty = true;
            RecalculateNoteHeights();
            EnsureTilesForGroundNotes();
            RefreshEverything();
            UpdatePlayheadVisual();
            SetStatus("已导入歌曲：" + Path.GetFileName(dest) + "（" + clip.length.ToString("0.0") + " 秒）。\nBPM 当前 " + Mathf.RoundToInt(_chart.bpm) + "；试听与试玩会直接使用原曲。", Palette.Cyan);
        }

        private void ImportCover()
        {
            string src = FilePicker.OpenFile("导入曲绘（PNG / JPG）", "图片文件 (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|所有文件|*.*|", "png");
            if (string.IsNullOrEmpty(src)) return;
            string ext = (Path.GetExtension(src) ?? "").ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg")
            {
                SetStatus("不支持的曲绘格式：只支持 PNG / JPG。", Palette.Red);
                return;
            }
            try
            {
                string dest = Path.Combine(CustomAssetDir, SafeAssetPart(_chart.id) + "_cover" + ext);
                if (!string.Equals(Path.GetFullPath(src), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
                    File.Copy(src, dest, true);
                var sp = ArtLib.Spr(dest);
                if (sp == null) { SetStatus("无法读取这张图片，曲绘没有改变。", Palette.Red); return; }
                _chart.jacket = dest;
                _isDirty = true;
                RefreshHeaderFields();
                SetStatus("曲绘已导入：" + Path.GetFileName(dest) + "（" + sp.texture.width + "×" + sp.texture.height + "）。保存后选曲与结算会显示新曲绘。", Palette.Cyan);
            }
            catch (Exception e) { SetStatus("导入曲绘失败：" + e.Message, Palette.Red); }
        }

        private void TogglePreview()
        {
            if (_previewing) StopPreview(false, false);
            else StartPreview();
        }

        // ---- internal QA hooks for the smooth preview (dev routines only) ----
        public void DevStartPreviewForQA() { if (_active && !_previewing) StartPreview(); }
        public void DevStopPreviewForQA() { if (_previewing) StopPreview(false, false); }
        public string DevPreviewProbe()
        {
            float lineY = _playheadLine != null ? -_playheadLine.anchoredPosition.y : -1f;
            float gridY = _gridVisuals != null ? _gridVisuals.anchoredPosition.y : 0f;
            return "beat=" + _playheadBeat.ToString("0.00") + " lineY=" + lineY.ToString("0.0") + " viewStart=" + _viewRowStart +
                   " frac=" + _previewFrac.ToString("0.000") + " gridY=" + gridY.ToString("0.0") + " previewing=" + _previewing +
                   " metro=" + _previewUseMetro + " bpm=" + _chart.bpm + " sourceBpm=" + _chart.sourceBpm +
                   " lengthBeats=" + _chart.lengthBeats.ToString("0.0") + " clip=" + (_previewAudio != null && _previewAudio.clip != null ? _previewAudio.clip.name : "-");
        }

        /// <summary>Dev-QA: report view range / playhead row so falling-direction scrolling can be verified from the log.</summary>
        public string DevScrollProbe()
        {
            int row = Mathf.FloorToInt(_playheadBeat / _chart.rowStepBeats + 0.0001f);
            float lineY = _playheadLine != null && _playheadLine.gameObject.activeSelf ? -_playheadLine.anchoredPosition.y : -999f;
            return "viewStart=" + _viewRowStart + " topRow=" + (_viewRowStart + _visibleRows - 1) + " playRow=" + row +
                   " lineY=" + lineY.ToString("0.0") + " beat=" + _playheadBeat.ToString("0.0") +
                   " bpm=" + _chart.bpm + " sourceBpm=" + _chart.sourceBpm + " lengthBeats=" + _chart.lengthBeats.ToString("0.0");
        }

        /// <summary>Dev-QA: drive an actual left click on a pad cell after bringing it onto the fixed blue line.</summary>
        public bool DevClickPadForQA(int padIndex)
        {
            if (_chart == null || _chart.pads == null || padIndex < 0 || padIndex >= _chart.pads.Length) return false;
            var p = _chart.pads[padIndex];
            if (p == null) return false;
            _playheadBeat = Mathf.Clamp(p.beat, 0f, MaxPlayheadBeat);
            SnapScrollToPlayhead();
            RedrawGrid();
            int row = Mathf.RoundToInt(p.beat / _chart.rowStepBeats);
            int vr = _viewRowStart + (_visibleRows - 1) - row;
            if (vr < 0 || vr >= _visibleRows) return false;
            float colW = (GridWidth - RulerWidth) / EditorLaneCount;
            float x = RulerWidth + (p.lane + 0.5f) * colW;
            float y = vr * _rowHeight + _previewFrac * _rowHeight + _rowHeight * 0.5f;
            EditorClick(new Vector2(x, -y), PointerEventData.InputButton.Left);
            return _selectedPadLane == p.lane && Mathf.Abs(_selectedPadBeat - p.beat) < 0.001f;
        }

        public string DevPadAirProbe()
        {
            var sel = SelectedPad();
            int n = _chart.pads != null ? _chart.pads.Length : 0;
            float first = n > 0 ? _chart.PadAirBeats(_chart.pads[0]) : -1f;
            float second = n > 1 ? _chart.PadAirBeats(_chart.pads[1]) : -1f;
            return "tool=" + _tool + " default=" + _chart.jumpAirBeats.ToString("0.0") +
                   " selected=" + (sel != null ? sel.beat.ToString("0.0") + "/lane" + (sel.lane + 1) + "/air" + _chart.PadAirBeats(sel).ToString("0.0") : "none") +
                   " pad0=" + first.ToString("0.0") + " pad1=" + second.ToString("0.0") + " pads=" + n +
                   " ui=\"" + (_padAirText != null ? _padAirText.text : "-") + "\" autoRouteValid=" + _chart.autoRouteValid;
        }

        private void StartPreview()
        {
            if (_previewing) return;
            float spb = _chart.SecondsPerBeat;
            float startBeat = Mathf.Clamp(Mathf.Round(_playheadBeat / _chart.rowStepBeats) * _chart.rowStepBeats, 0f, Mathf.Max(0f, _chart.lengthBeats - _chart.rowStepBeats));
            _playheadBeat = startBeat;
            _previewStartBeat = startBeat;
            AudioClip songClip = null;
            // v15: once a song/recording is attached, preview always plays it. Changing BPM re-times the chart,
            // it must never silently replace the user's music with a metronome.
            bool useSong = !string.IsNullOrEmpty(_chart.audioName);
            if (useSong) songClip = _app.Audio.Clip(_chart.audioName);
            if (useSong && songClip != null)
            {
                _previewUseMetro = false;
                _previewAudio.Stop();
                _previewAudio.clip = songClip;
                _previewAudio.loop = false;
                _previewAudio.volume = Mathf.Clamp01(_app.Settings.music) * 0.86f;
                _previewAudio.Play();
                float sec = startBeat * spb;
                if (sec > 0.01f) _previewAudio.time = Mathf.Min(sec, Mathf.Max(0f, songClip.length - 0.15f));
            }
            else
            {
                _previewUseMetro = true;
                int metroBeats = 4;
                if (_previewMetroClip == null || Mathf.Abs(_previewMetroBpm - _chart.bpm) > 0.01f || _previewMetroBeats != metroBeats)
                {
                    if (_previewMetroClip != null) Destroy(_previewMetroClip);
                    _previewMetroBpm = _chart.bpm;
                    _previewMetroBeats = metroBeats;
                    _previewMetroClip = AudioManager.CreateClickTrack(_chart.bpm, metroBeats, true, "EditorMetronome");
                }
                _previewAudio.Stop();
                _previewAudio.clip = _previewMetroClip;
                _previewAudio.loop = true;
                _previewAudio.volume = Mathf.Clamp01(_app.Settings.sfx) * 0.72f;
                _previewAudio.Play();
                _previewStartRealtime = Time.unscaledTime;
            }
            _previewing = true;
            _app.Audio.PlaySfx("sfx_click", 0.4f);
            SetPreviewScroll(_playheadBeat);
            UpdatePlayheadVisual();
            UpdatePositionInfo();
            SetStatus("正在试听 · 第 " + startBeat.ToString("0.0") + " 拍" + (_previewUseMetro ? "（节拍器）" : "（原曲）") + "。滚轮或空格停止。", Palette.Gold);
        }

        private void StopPreview(bool resetBeatToStart, bool naturalEnd)
        {
            if (_previewAudio != null) _previewAudio.Stop();
            bool was = _previewing;
            _previewing = false;
            if (was)
            {
                _previewFrac = 0f;
                if (resetBeatToStart || naturalEnd) _playheadBeat = _previewStartBeat;
                _playheadBeat = Mathf.Clamp(Mathf.Round(_playheadBeat / _chart.rowStepBeats) * _chart.rowStepBeats, 0f, MaxPlayheadBeat);
                SnapScrollToPlayhead(); // keep the blue line fixed when leaving preview; the chart stays at that beat
                RedrawGrid();
                UpdatePlayheadVisual();
                UpdatePositionInfo();
                if (naturalEnd) SetStatus("试听到达曲目结尾，已回到开始位置。", Palette.Muted);
            }
        }

        private void StartTestPlay()
        {
            StopPreview(false, false);
            if (_chart.notes == null || _chart.notes.Length == 0)
            {
                SetStatus("谱面里还没有光块。先选择蓝块/红块笔刷，在网格上放置至少一枚光块再试玩。", Palette.Gold);
                return;
            }
            float sb = Mathf.Max(0f, Mathf.Floor(_playheadBeat / _chart.rowStepBeats) * _chart.rowStepBeats);
            // If we start inside empty/void cells the runner chooses the nearest solid row; the editor cursor stays as-is.
            if (_isDirty) SaveChart(true);
            _app.Audio.PlaySfx("sfx_start", 0.6f);
            _app.StartEditorTest(_chart, sb);
        }

        // ==================================================================
        // Frame update & keyboard
        // ==================================================================

        private void Update()
        {
            if (!_active || _app == null || _app.State != AppState.ChartEditor) return;
            bool typing = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
                          EventSystem.current.currentSelectedGameObject.GetComponent<InputField>() != null;

            if (_previewing)
            {
                float spb = Mathf.Max(0.05f, _chart.SecondsPerBeat);
                float beat;
                bool ended = false;
                if (_previewUseMetro)
                {
                    beat = _previewStartBeat + (Time.unscaledTime - _previewStartRealtime) / spb;
                    if (beat >= _chart.lengthBeats) ended = true;
                    if (_previewAudio != null) _previewAudio.volume = Mathf.Clamp01(_app.Settings.sfx) * 0.72f;
                }
                else
                {
                    if (_previewAudio == null || !_previewAudio.isPlaying)
                    {
                        ended = true;
                        beat = _previewStartBeat;
                    }
                    else
                    {
                        beat = _previewAudio.time / spb;
                        if (_previewAudio.volume != Mathf.Clamp01(_app.Settings.music) * 0.86f)
                            _previewAudio.volume = Mathf.Clamp01(_app.Settings.music) * 0.86f;
                    }
                }
                _playheadBeat = Mathf.Clamp(beat, 0f, _chart.lengthBeats);
                // fixed blue character line + constant-speed fractional grid scroll
                SetPreviewScroll(_playheadBeat);
                UpdatePlayheadVisual();
                UpdatePositionInfo();
                if (ended)
                {
                    StopPreview(true, true);
                }
            }

            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (typing)
                {
                    if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                }
                else
                {
                    BackToMenu();
                }
                return;
            }
            if (ctrl && Input.GetKeyDown(KeyCode.S)) { SaveChart(false); return; }
            if (typing) return;
            if (ctrl && Input.GetKeyDown(KeyCode.Z)) { Undo(); return; }
            if (Input.GetKeyDown(KeyCode.Space)) { TogglePreview(); return; }
            if (Input.GetKeyDown(KeyCode.F5)) { StartTestPlay(); return; }
            if (Input.GetKeyDown(KeyCode.PageUp)) { ScrollRows(_visibleRows); return; }
            if (Input.GetKeyDown(KeyCode.PageDown)) { ScrollRows(-_visibleRows); return; }
            if (Input.GetKeyDown(KeyCode.UpArrow)) { NudgePlayhead(_chart.rowStepBeats); return; }
            if (Input.GetKeyDown(KeyCode.DownArrow)) { NudgePlayhead(-_chart.rowStepBeats); return; }
            // number keys select brushes quickly (1-9)
            for (int i = 0; i < 9; i++)
            {
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) { SelectTool(i, true); break; }
            }
        }

        private void BackToMenu()
        {
            StopPreview(false, false);
            if (_isDirty) SaveChart(true);
            _app.DestroyEditorAndEnterMenu(_chart.id);
            _app.OpenChartLibrary(); // v9: after editing, return to the all-charts library
        }
    }

    /// <summary>Pointer bridge for the editor grid (clicks, hover and mouse wheel).</summary>
    public class EditorGridInput : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler, IPointerExitHandler, IScrollHandler, IPointerDownHandler
    {
        public ChartEditorController controller;
        public RectTransform rect;

        private Vector2 ToLocal(PointerEventData e)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, null, out local);
            return local;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (controller == null) return;
            controller.EditorClick(ToLocal(e), e.button);
        }

        public void OnPointerMove(PointerEventData e)
        {
            if (controller == null) return;
            controller.EditorPointerMove(ToLocal(e));
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (controller != null) controller.EditorPointerExit();
        }

        public void OnScroll(PointerEventData e)
        {
            if (controller != null) controller.EditorScroll(e.scrollDelta.y);
        }

        public void OnPointerDown(PointerEventData e)
        {
            // Move the hover highlight immediately even if the pointer enters and clicks in the same frame.
            if (controller != null) controller.EditorPointerMove(ToLocal(e));
        }
    }
}
