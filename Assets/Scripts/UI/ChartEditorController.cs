using System;
using System.Collections.Generic;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LumenLeap
{
    /// <summary>In-game chart lab: paint notes/pads/tiles on a beat grid, preview with the song or a metronome, and test-play.</summary>
    public partial class ChartEditorController : MonoBehaviour
    {
        // ---- palette / tools ----
        private static readonly string[] ToolLabels =
        {
            "◆ 蓝块\n左手 · 蓝刃", "◆ 红块\n右手 · 红刃", "◇ 双色和弦\n蓝 + 红",
            "× 擦除\n清光块/跳板", "▲ 跳板\n自定腾空", "■ 地砖\n可设动效",
            "□ 虚空\n踩空失败", "↓ 掉落砖\n会坠入深渊", "↑ 飞天砖\n会升上星海",
            "▮ 蓝长条\n点起点→终点", "▮ 红长条\n点起点→终点", "⇄ 平移砖\n自定起止", "● 黄色音符\n轻触即中"
        };
        private static readonly string[] ToolNames =
        {
            "蓝刃光块", "红刃光块", "双色和弦", "擦除", "跳板", "地砖", "虚空", "掉落砖", "飞天砖",
            "蓝色长条（HOLD）", "红色长条（HOLD）", "平移砖", "黄色音符（Drag）"
        };
        private static readonly string[] ToolDescs =
        {
            "放置蓝色光块，左键挥蓝刃命中。",
            "放置红色光块，右键挥红刃命中。",
            "同格放蓝 + 红：左右键同时挥动命中。",
            "左键清除光块与跳板，地砖保留。",
            "点空格放跳板；点已有跳板可选中后单独调腾空时长。右键清除。",
            "点空格放普通地砖；点已有地砖可选中，在右侧设置移动 / 飞起 / 坠落 / 飞入动效。",
            "清空该格地砖与物件；踩到即失败。",
            "掉落砖：跑过后摇晃坠入深渊。",
            "飞天砖：跑过后旋转升入星海。",
            "蓝色长条：先点起点（打击位置），再点同列下方终点。按住左键到尾端。",
            "红色长条：先点起点（打击位置），再点同列下方终点。按住右键到尾端。",
            "点格子放置/选中。右侧输入起轨、终轨、开始拍、结束拍；右键清除。",
            "黄色音符：只有红蓝块的一半大；不用点击，人物经过/碰到即 PERFECT。可在格子中间点击贴在砖缝上。"
        };
        private static readonly Color[] ToolColors =
        {
            Palette.Cyan, Palette.Red, Palette.HotPink, Palette.Muted, Palette.Gold,
            Palette.Cyan, Palette.H("#6C82BC"), Palette.Orange, Palette.Violet, Palette.Cyan, Palette.Red, Palette.H("#5AD8C8"),
            Palette.Gold
        };

        private GameApp _app;
        private ChartData _chart;
        private bool _active;
        private bool _isDirty;
        private int _tool = 0;
        private enum ChartEditMode { Tiles = 0, Notes = 1 }
        private ChartEditMode _editMode = ChartEditMode.Notes;
        private int _noteDivisions = 16; // v34: equal slots across TWO beats (16 => step 1/8 beat)
        private int _selectedTileRow = -1, _selectedTileLane = -1;
        private float _playheadBeat = 0f;
        private int _viewRowStart = 0;
        private int _visibleRows = 14;
        private float _rowHeight = 62f;
        private int _zoomIndex = 2;
        private static readonly float[] RowHeights = { 48f, 54f, 62f, 72f, 88f, 104f }; // v21: allow larger than 72px
        private const float GridWidth = 1070f; // v28: make room for the vertical timeline cursor at the grid's right
        private const float RulerWidth = 70f;
        private const float LaneColWidth = 256f;
        private const float GridTop = 56f;
        private const int EditorLaneCount = 11; // always show all 11 editable lanes (default chart only activates the middle five)
        private const float FixedLineY = 682f; // blue playhead line stays here (grid-local px) for wheel scroll, zoom and preview
        private const float GridViewMaxHeight = 868f;

        // ---- UI refs ----
        private RectTransform _root, _gridPanel, _gridContent, _gridVisuals, _playheadLine, _hoverRect, _leftPanel, _rightPanel;
        private RectTransform _progressRail, _progressFill, _progressKnob;
        private RectTransform _selectionRect;
        private bool _hasCellSelection, _dragSelecting, _dragStartValid;
        // v54: the visible cyan slot is the WYSIWYG target. Remember the pointer and the exact beat of the drawn
        // highlight so redraws (edit, zoom, scroll, snap toggle) refresh it instead of leaving a stale rectangle.
        private bool _pointerInGrid;
        private Vector2 _lastGridPointer;
        private float _hoverBeat = -1f;
        private int _hoverRow = -1, _hoverLane = -1, _hoverVr = -1;
        private int _dragStartRow = -1, _dragStartLane = -1;
        private int _selMinRow, _selMaxRow, _selMinLane, _selMaxLane;
        private int _suppressGridClickFrame = -1;
        private bool _batchApplyingTool;
        private RectTransform _laneHeaderRoot;
        private EditorGridInput _gridInput;
        private InputField _titleField, _artistField;
        private Text _navTitle, _bpmText, _diffText, _countsTop, _zoomInfo, _positionInfo, _statusText;
        private Text _routeBtnText, _importAudioText, _importCoverText;
        private Text _padAirText;
        private RectTransform _padAirRoot;
        private RectTransform _modeRoot, _noteDivRoot, _tileFxPanel;
        private Text _modeTileText, _modeNoteText, _noteDivHint;
        private InputField _noteDivInput;
        private readonly List<RectTransform> _toolRects = new List<RectTransform>();
        private Text _fxTitle, _fxHint, _fxLoopText, _fxEaseText, _fxDirText, _fxPostureText;
        private Button[] _fxKindButtons;
        private InputField _fxStartBeat, _fxEndBeat, _fxStartX, _fxStartY, _fxStartZ, _fxEndX, _fxEndY, _fxEndZ, _fxSpeed;
        private RectTransform _tileColorChooser, _tileColorCursor;
        private RawImage _tileColorSpectrum;
        private Image _tileColorSwatch;
        private Texture2D _tileColorTexture;
        private Text _tileColorHexText, _fxColorButtonText;
        private float _tilePickHue = 0.55f, _tilePickSat = 0.72f;
        private RectTransform _slideRoot;
        private Text _slideTitle;
        private InputField _slideFromInput, _slideToInput, _slideStartInput, _slideEndInput;
        private int _selectedSlideIndex = -1;
        private bool _holdAnchorActive;
        private int _holdAnchorRow = -1, _holdAnchorLane = -1, _holdAnchorColor;
        private float _holdAnchorBeat = -1f;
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
        private float _previewFrac = 0f;   // v57: fractional row offset shared by preview scroll AND static playhead snapping
        private bool _previewUseMetro;
        private float _previewStartBeat;
        private float _previewStartRealtime;
        private float _previewSpeed = 1f;
        private float _previewMetroBeatAnchor;
        private float _previewMetroTimeAnchor;
        private Text _previewSpeedText;
        private InputField _musicOffsetField;
        private InputField _previewStartInput, _previewEndInput;
        private AudioClip _previewMetroClip;
        private string _previewMetroSig = "";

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
            _editMode = ChartEditMode.Notes;
            _noteDivisions = Mathf.Clamp(PlayerPrefs.GetInt("ll_editor_note_div", 16), 4, 48);
            _selectedTileRow = _selectedTileLane = -1;
            _previewSpeed = Mathf.Clamp(PlayerPrefs.GetFloat("ll_editor_preview_speed", 1f), 0.1f, 1.2f);
            _selectedPadBeat = -1f;
            _selectedPadLane = -1;
            _selectedSlideIndex = -1;
            _holdAnchorActive = false;
            _holdAnchorRow = -1;
            _holdAnchorLane = -1;
            _playheadBeat = 0f;
            _viewRowStart = 0;
            _zoomIndex = 2;
            _rowHeight = RowHeights[_zoomIndex];
            _visibleRows = Mathf.Max(4, Mathf.FloorToInt(GridViewMaxHeight / _rowHeight));
            if (_noteDivisions >= 24) _zoomIndex = 5; else if (_noteDivisions >= 8) _zoomIndex = 4;
            _rowHeight = RowHeights[_zoomIndex];
            _visibleRows = Mathf.Max(4, Mathf.FloorToInt(GridViewMaxHeight / _rowHeight));
            _viewRowStart = MinViewStart; // put beat 0 on the fixed blue line
            _previewFrac = 0f;
            _undo.Clear();
            _previewing = false;
            _pointerInGrid = false; _hoverBeat = -1f; _hoverRow = _hoverLane = _hoverVr = -1;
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
            if (_advWaveTexture != null) Destroy(_advWaveTexture);
            if (_tileColorTexture != null) Destroy(_tileColorTexture);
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
            _toolRects.Clear();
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
            // v28: the two 左扩/右扩 top-bar buttons are removed (lanes still auto-enable when editing an outer cell).

            // v13: slightly tighter right-side buttons to make room for the chart-package export button
            Btn(bar, "BackButton", "返回", 1830, 26, 66, 46, BackToMenu, BtnStyle.Ghost, 21);
            Btn(bar, "ExportButton", "导出谱面", 1520, 26, 100, 46, ExportChartPackage, BtnStyle.Cyan, 19);
            Btn(bar, "SaveButton", "保存", 1450, 26, 66, 46, () => SaveChart(false), BtnStyle.Secondary, 21);
            Btn(bar, "UndoButton", "撤销", 1380, 26, 66, 46, Undo, BtnStyle.Secondary, 21);
            Btn(bar, "AdvancedButton", "高级工具", 1200, 26, 164, 46, ToggleAdvancedPanel, BtnStyle.Cyan, 20);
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

            // v28: StatsBox frame/text removed; only the two song/cover buttons remain, directly on the left panel.
            var importAudioBtn = Btn(_leftPanel, "ImportAudioButton", "导入歌曲…", 26, 250, 134, 34, ImportSong, BtnStyle.Secondary, 16);
            _importAudioText = importAudioBtn.transform.Find("Label") != null ? importAudioBtn.transform.Find("Label").GetComponent<Text>() : null;
            var importCoverBtn = Btn(_leftPanel, "ImportCoverButton", "导入曲绘…", 162, 250, 132, 34, ImportCover, BtnStyle.Secondary, 16);
            _importCoverText = importCoverBtn.transform.Find("Label") != null ? importCoverBtn.transform.Find("Label").GetComponent<Text>() : null;
            UiKit.Separator(_leftPanel, 18, 314, 284, new Color(0.26f, 0.36f, 0.62f, 0.4f));

            Lbl(_leftPanel, "SecScroll", "滚 动 视 图", 20, 328, 220, 26, 19, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            // v21: removed the top row of scroll buttons and the bottom zoom caption (text overflowed / redundant).
            Btn(_leftPanel, "ToStartRow", "⏮ 首 拍", 20, 360, 134, 38, () => JumpToBeat(0f), BtnStyle.Ghost, 20);
            Btn(_leftPanel, "ToEndRow", "末 拍 ⏭", 166, 360, 134, 38, () => JumpToBeat(MaxPlayheadBeat), BtnStyle.Ghost, 20);
            Btn(_leftPanel, "ZoomOut", "− 缩小网格", 20, 408, 134, 42, () => ChangeZoom(-1), BtnStyle.Secondary, 20);
            Btn(_leftPanel, "ZoomIn", "+ 放大网格", 166, 408, 134, 42, () => ChangeZoom(1), BtnStyle.Secondary, 20);
            _zoomInfo = null; // v21: zoom level is self-evident from the larger grid; no caption row
            UiKit.Separator(_leftPanel, 18, 468, 284, new Color(0.26f, 0.36f, 0.62f, 0.4f));

            Lbl(_leftPanel, "SecListen", "试 听 与 拍 位", 20, 482, 220, 26, 19, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            Btn(_leftPanel, "PrevBeat", "◀ 上一拍", 20, 514, 134, 42, () => NudgePlayhead(-0.5f), BtnStyle.Secondary, 20);
            Btn(_leftPanel, "NextBeat", "下一拍 ▶", 166, 514, 134, 42, () => NudgePlayhead(0.5f), BtnStyle.Secondary, 20);
            Btn(_leftPanel, "Preview", "▶ 试听 / 停止  (空格)", 20, 564, 280, 46, TogglePreview, BtnStyle.Cyan, 21);
            _positionInfo = Lbl(_leftPanel, "PositionInfo", "", 20, 620, 280, 28, 16, Palette.Text, TextAnchor.MiddleCenter);
            UiKit.Separator(_leftPanel, 18, 656, 284, new Color(0.26f, 0.36f, 0.62f, 0.4f));
            // v17: preview speed (0.1..1.2x) and per-chart music offset (0.5ms resolution)
            Lbl(_leftPanel, "SecPreviewCfg", "试 听 参 数", 20, 665, 220, 24, 19, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            Lbl(_leftPanel, "SpeedLbl", "倍速", 20, 693, 46, 30, 16, Palette.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            Btn(_leftPanel, "SpeedMinus", "−", 66, 693, 34, 30, () => AdjustPreviewSpeed(-0.05f), BtnStyle.Ghost, 21);
            _previewSpeedText = Lbl(_leftPanel, "SpeedValue", "1.00×", 102, 693, 82, 30, 18, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Btn(_leftPanel, "SpeedPlus", "＋", 184, 693, 34, 30, () => AdjustPreviewSpeed(0.05f), BtnStyle.Ghost, 21);
            Btn(_leftPanel, "SpeedReset", "复位", 222, 693, 48, 30, () => SetPreviewSpeed(1f), BtnStyle.Ghost, 14);
            Lbl(_leftPanel, "OffsetLbl", "音乐偏移 ms（+晚  −早）", 20, 726, 280, 20, 13, Palette.Dim, TextAnchor.MiddleLeft);
            Btn(_leftPanel, "OffsetMinus", "−0.5", 20, 748, 56, 32, () => AdjustMusicOffset(-0.5f), BtnStyle.Secondary, 16);
            _musicOffsetField = UiKit.MakeInput(_leftPanel, "OffsetInput", 0, 1, 0, 1, 80, -748, 112, 32, "0.0", OnMusicOffsetEdited, 17);
            Lbl(_leftPanel, "OffsetUnit", "ms", 195, 748, 22, 32, 14, Palette.Dim, TextAnchor.MiddleLeft);
            Btn(_leftPanel, "OffsetPlus", "+0.5", 218, 748, 58, 32, () => AdjustMusicOffset(0.5f), BtnStyle.Secondary, 16);
            // v26: preview segment in audio-time seconds (song-select loops exactly this range with fades)
            Lbl(_leftPanel, "PreviewRangeLbl", "预览段", 20, 792, 44, 26, 13, Palette.Dim, TextAnchor.MiddleLeft);
            _previewStartInput = UiKit.MakeInput(_leftPanel, "PreviewStartInput", 0, 1, 0, 1, 68, -792, 74, 26, "0.00", OnPreviewStartSecEdited, 13);
            Lbl(_leftPanel, "PreviewRangeDash", "–", 144, 792, 10, 26, 14, Palette.Dim, TextAnchor.MiddleCenter);
            _previewEndInput = UiKit.MakeInput(_leftPanel, "PreviewEndInput", 0, 1, 0, 1, 156, -792, 74, 26, "0.00", OnPreviewEndSecEdited, 13);
            Lbl(_leftPanel, "PreviewRangeUnit", "秒", 232, 792, 14, 26, 13, Palette.Dim, TextAnchor.MiddleLeft);
            Btn(_leftPanel, "PreviewRangeReset", "全曲", 248, 792, 50, 26, ResetPreviewRange, BtnStyle.Ghost, 12);
            Lbl(_leftPanel, "KeyCheat", "空格 试听 · F5 试玩 · Ctrl+S 保存 · Ctrl+Z 撤销", 20, 892, 280, 24, 13, Palette.Muted, TextAnchor.MiddleCenter);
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
            _selectionRect = UiKit.TL(_gridContent, "DragSelection", RulerWidth, 0, 10, 10);
            UiKit.Round(_selectionRect, new Color(1f, 0.83f, 0.32f, 0.16f), false);
            UiKit.AddOutline(_selectionRect, new Color(1f, 0.83f, 0.32f, 0.95f));
            _selectionRect.gameObject.SetActive(false);
            _hoverRect = UiKit.TL(_gridContent, "HoverCell", 0, 0, 10, 10);
            UiKit.Round(_hoverRect, new Color(0.3f, 0.86f, 1f, 0.10f), false);
            UiKit.AddOutline(_hoverRect, new Color(0.34f, 0.9f, 1f, 0.8f));
            _hoverRect.gameObject.SetActive(false);

            _playheadLine = UiKit.TL(_gridContent, "Playhead", 0, 0, GridWidth, 3);
            _playheadImg = UiKit.AddImage(_playheadLine, Palette.Gold, false, false);
            var phHandle = UiKit.TL(_playheadLine, "Handle", -5, -4, 13, 13);
            UiKit.AddImage(phHandle, Color.white, false, false, ArtLib.Circle);
            _playheadLine.gameObject.SetActive(false);

            // v28: vertical chart position bar beside the grid (bottom = beat 0, top = last playable beat).
            _progressRail = UiKit.TL(_gridPanel, "ProgressRail", 1086, GridTop, 20, GridViewMaxHeight);
            var railBg = UiKit.Round(_progressRail, new Color(0.034f, 0.055f, 0.145f, 0.98f), true);
            railBg.raycastTarget = true;
            UiKit.AddOutline(_progressRail, new Color(0.24f, 0.36f, 0.64f, 0.9f));
            var railInput = _progressRail.gameObject.AddComponent<EditorProgressInput>();
            railInput.controller = this;
            railInput.rect = _progressRail;
            var railTrack = UiKit.TL(_progressRail, "Track", 7, 6, 6, GridViewMaxHeight - 12f);
            var railTrackImg = UiKit.Round(railTrack, new Color(0.014f, 0.028f, 0.085f, 0.97f), true);
            railTrackImg.raycastTarget = false;
            var railFill = UiKit.BL(_progressRail, "Fill", 7, 6, 6, 2);
            var railFillImg = UiKit.Round(railFill, new Color(0.24f, 0.86f, 1f, 0.96f), true);
            railFillImg.raycastTarget = false;
            _progressFill = railFill;
            var railKnob = UiKit.BL(_progressRail, "Knob", 1, 2, 18, 8);
            var railKnobImg = UiKit.Round(railKnob, Palette.Gold, true);
            railKnobImg.raycastTarget = false;
            _progressKnob = railKnob;
            UpdateProgressVisual();
        }

        private void BuildRightBar()
        {
            _rightPanel = UiKit.TL(_root, "RightBar", 1496, 112, 400, 944);
            UiKit.Round(_rightPanel, new Color(0.040f, 0.062f, 0.155f, 0.98f), false);
            UiKit.AddOutline(_rightPanel, new Color(0.22f, 0.31f, 0.56f, 0.8f));
            var modeTile = Btn(_rightPanel, "ModeTiles", "◈ 设置地砖", 18, 10, 178, 40, () => SetEditMode(ChartEditMode.Tiles), BtnStyle.Secondary, 20);
            var modeNote = Btn(_rightPanel, "ModeNotes", "♪ 设置音符", 204, 10, 178, 40, () => SetEditMode(ChartEditMode.Notes), BtnStyle.Secondary, 20);
            _modeTileText = modeTile.transform.Find("Label") != null ? modeTile.transform.Find("Label").GetComponent<Text>() : null;
            _modeNoteText = modeNote.transform.Find("Label") != null ? modeNote.transform.Find("Label").GetComponent<Text>() : null;

            for (int i = 0; i < ToolLabels.Length; i++)
            {
                int col = i % 3;
                int row = i / 3;
                float x = 18 + col * 122;
                float y = 56 + row * 60;
                var rt = UiKit.TL(_rightPanel, "Tool_" + i, x, y, 112, 56);
                _toolRects.Add(rt);
                var bg = UiKit.Round(rt, Palette.PanelAlt, true);
                var outline = UiKit.AddOutline(rt, new Color(0.24f, 0.33f, 0.58f, 0.8f));
                var txt = UiKit.AddText(UiKit.Stretch(rt, "Label", 3, 1, 3, 1), ToolLabels[i], 16, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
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
            _toolInfoDesc = Lbl(infoBox, "ToolDesc", "", 14, 38, 340, 38, 16, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            // v16: when the pad brush is active the info box becomes the jump-airtime editor (no extra vertical space needed).
            _padAirRoot = UiKit.TL(_rightPanel, "PadAirRoot", 24, 302, 352, 74);
            Lbl(_padAirRoot, "PadAirTitle", "▲ 跳板 · 腾空时长", 0, 0, 210, 26, 18, Palette.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            Lbl(_padAirRoot, "PadAirHint", "左键放/选 · 右键清除", 184, 0, 168, 26, 13, Palette.Dim, TextAnchor.MiddleRight);
            Btn(_padAirRoot, "PadAirMinus", "−", 0, 31, 40, 36, () => AdjustPadAir(-0.5f), BtnStyle.Ghost, 22);
            _padAirText = Lbl(_padAirRoot, "PadAirValue", "默认 2.0 拍", 44, 31, 238, 36, 18, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Btn(_padAirRoot, "PadAirPlus", "＋", 286, 31, 40, 36, () => AdjustPadAir(0.5f), BtnStyle.Ghost, 22);
            _padAirRoot.gameObject.SetActive(false);
            // v17: when the slide brush is active, the same info box becomes the per-slide start/end editor.
            _slideRoot = UiKit.TL(_rightPanel, "SlideRoot", 24, 302, 352, 74);
            _slideTitle = Lbl(_slideRoot, "SlideTitle", "⇄ 平移砖 · 起止设置", 0, 0, 250, 20, 15, Palette.H("#5AD8C8"), TextAnchor.MiddleLeft, FontStyle.Bold);
            Lbl(_slideRoot, "SlideHint", "右键清除", 224, 0, 114, 20, 12, Palette.Dim, TextAnchor.MiddleRight);
            Lbl(_slideRoot, "SlideFromLbl", "起点轨", 0, 23, 46, 24, 14, Palette.Muted);
            _slideFromInput = UiKit.MakeInput(_slideRoot, "SlideFromInput", 0, 1, 0, 1, 48, -21, 88, 28, "1", OnSlideFromLaneEdited, 16);
            Lbl(_slideRoot, "SlideToLbl", "终点轨", 148, 23, 46, 24, 14, Palette.Muted);
            _slideToInput = UiKit.MakeInput(_slideRoot, "SlideToInput", 0, 1, 0, 1, 196, -21, 88, 28, "1", OnSlideToLaneEdited, 16);
            Lbl(_slideRoot, "SlideStartLbl", "开始拍", 0, 51, 46, 24, 14, Palette.Muted);
            _slideStartInput = UiKit.MakeInput(_slideRoot, "SlideStartInput", 0, 1, 0, 1, 48, -49, 88, 28, "0", OnSlideStartBeatEdited, 16);
            Lbl(_slideRoot, "SlideEndLbl", "结束拍", 148, 51, 46, 24, 14, Palette.Muted);
            _slideEndInput = UiKit.MakeInput(_slideRoot, "SlideEndInput", 0, 1, 0, 1, 196, -49, 88, 28, "1", OnSlideEndBeatEdited, 16);
            if (_slideFromInput.placeholder is Text) { ((Text)_slideFromInput.placeholder).text = "–"; }
            if (_slideToInput.placeholder is Text) { ((Text)_slideToInput.placeholder).text = "–"; }
            if (_slideStartInput.placeholder is Text) { ((Text)_slideStartInput.placeholder).text = "–"; }
            if (_slideEndInput.placeholder is Text) { ((Text)_slideEndInput.placeholder).text = "–"; }
            _slideRoot.gameObject.SetActive(false);
            UiKit.Separator(_rightPanel, 18, 394, 364, new Color(0.26f, 0.36f, 0.62f, 0.4f));

            Lbl(_rightPanel, "SecTest", "试 玩 与 测 试", 20, 408, 240, 26, 19, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            var routeBtn = Btn(_rightPanel, "AutoRouteBtn", "路线检查", 260, 406, 120, 30, CheckAutoRoute, BtnStyle.Secondary, 16);
            _routeBtnText = routeBtn.transform.Find("Label") != null ? routeBtn.transform.Find("Label").GetComponent<Text>() : null;
            Btn(_rightPanel, "TestFromHere", "▶ 从当前位置试玩  F5", 18, 442, 174, 60, StartTestPlay, BtnStyle.Primary, 20);
            Btn(_rightPanel, "AutoPreview", "▶ 谱面预览（Auto）", 204, 442, 178, 60, StartAutoPreview, BtnStyle.Cyan, 20);
            Btn(_rightPanel, "TestFromStart", "从头试玩", 18, 514, 174, 46, () => { _playheadBeat = 0f; SetViewToPlayhead(); StartTestPlay(); }, BtnStyle.Secondary, 21);
            Btn(_rightPanel, "ResetCursor", "回到首拍", 204, 514, 178, 46, () => { _playheadBeat = 0f; StopPreview(false, false); SetViewToPlayhead(); UpdatePlayheadVisual(); }, BtnStyle.Ghost, 21);
            UiKit.Separator(_rightPanel, 18, 578, 364, new Color(0.26f, 0.36f, 0.62f, 0.4f));

            Lbl(_rightPanel, "SecStatus", "保 存 与 状 态", 20, 592, 260, 26, 19, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            _statusText = Lbl(_rightPanel, "StatusText", "", 18, 624, 364, 130, 20, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            Lbl(_rightPanel, "AutosaveNote", "提示：试玩、切换曲目或返回时会自动保存未保存的修改到自定义谱面。", 18, 764, 364, 44, 16, Palette.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UiKit.Separator(_rightPanel, 18, 810, 364, new Color(0.26f, 0.36f, 0.62f, 0.4f));
            Lbl(_rightPanel, "SecShortcut", "快 捷 键", 20, 822, 240, 24, 18, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            Lbl(_rightPanel, "ShortcutInfo", "滚轮 / ▲▼：滚动网格\n空格：试听 · F5：试玩 · Ctrl+S：保存\nCtrl+Z：撤销 · Esc：返回主菜单", 18, 852, 364, 80, 17, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);

            BuildNoteDivUI();
            BuildTileFxPanel();
            BuildAdvancedPanel();
        }

        // ==================================================================
        // v34: "设置地砖 / 设置音符" modes, note subdivisions, tile motion editor
        // ==================================================================

        private void BuildNoteDivUI()
        {
            _noteDivRoot = UiKit.TL(_rightPanel, "NoteDivRoot", 16, 184, 368, 106);
            UiKit.Round(_noteDivRoot, new Color(0.028f, 0.048f, 0.122f, 0.92f), false);
            UiKit.AddOutline(_noteDivRoot, new Color(0.24f, 0.34f, 0.62f, 0.75f));
            Lbl(_noteDivRoot, "NoteDivTitle", "音符细分 · 每 2 拍等分", 12, 4, 340, 26, 19, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            Btn(_noteDivRoot, "NoteDivMinus", "−", 10, 34, 38, 34, () => SetNoteDivisions(_noteDivisions - 1), BtnStyle.Ghost, 22);
            _noteDivInput = UiKit.MakeInput(_noteDivRoot, "NoteDivInput", 0, 1, 0, 1, 54, -34, 76, 34, "16", OnNoteDivEdited, 19);
            Btn(_noteDivRoot, "NoteDivPlus", "＋", 136, 34, 38, 34, () => SetNoteDivDivisions(_noteDivisions + 1), BtnStyle.Ghost, 22);
            Btn(_noteDivRoot, "NoteDiv16", "16 等分", 188, 34, 78, 34, () => SetNoteDivisions(16), BtnStyle.Ghost, 15);
            Btn(_noteDivRoot, "NoteDiv24", "24 等分", 272, 34, 78, 34, () => SetNoteDivisions(24), BtnStyle.Ghost, 15);
            _noteDivHint = Lbl(_noteDivRoot, "NoteDivHint", "", 12, 74, 350, 24, 13, Palette.Muted, TextAnchor.MiddleLeft);
        }

        private void BuildTileFxPanel()
        {
            _tileFxPanel = UiKit.TL(_rightPanel, "TileFxPanel", 10, 398, 380, 536);
            UiKit.Round(_tileFxPanel, new Color(0.026f, 0.046f, 0.118f, 0.99f), true);
            UiKit.AddOutline(_tileFxPanel, new Color(0.32f, 0.62f, 0.86f, 0.95f));
            _fxTitle = Lbl(_tileFxPanel, "FxTitle", "地砖动效", 14, 8, 270, 30, 22, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            Btn(_tileFxPanel, "FxClose", "关闭", 304, 8, 64, 30, CloseTileFxSelection, BtnStyle.Ghost, 15);
            _fxHint = Lbl(_tileFxPanel, "FxHint", "", 14, 42, 348, 40, 14, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);

            string[] kinds = { "move", "flyup", "fall", "flyin" };
            string[] labels = { "移动", "飞起", "坠落", "飞入" };
            _fxKindButtons = new Button[kinds.Length];
            for (int i = 0; i < kinds.Length; i++)
            {
                int k = i;
                _fxKindButtons[i] = Btn(_tileFxPanel, "FxKind" + i, labels[i], 8 + i * 91, 88, 85, 34,
                    () => SetTileFxKind(kinds[k]), BtnStyle.Secondary, 17);
            }
            // Column 1: start beat / end beat / speed.
            Lbl(_tileFxPanel, "FxStartBeatL", "开始拍", 12, 132, 112, 20, 13, Palette.Muted);
            _fxStartBeat = UiKit.MakeInput(_tileFxPanel, "FxStartBeat", 0, 1, 0, 1, 12, -151, 112, 32, "0", raw => OnFxFieldEdited(FxFieldId.StartBeat, raw), 17);
            Lbl(_tileFxPanel, "FxEndBeatL", "结束拍（移动）", 128, 132, 112, 20, 13, Palette.Muted);
            _fxEndBeat = UiKit.MakeInput(_tileFxPanel, "FxEndBeat", 0, 1, 0, 1, 128, -151, 112, 32, "", raw => OnFxFieldEdited(FxFieldId.EndBeat, raw), 17);
            Lbl(_tileFxPanel, "FxSpeedL", "速度（米/秒）", 244, 132, 114, 20, 13, Palette.Muted);
            _fxSpeed = UiKit.MakeInput(_tileFxPanel, "FxSpeed", 0, 1, 0, 1, 244, -151, 112, 32, "4", raw => OnFxFieldEdited(FxFieldId.Speed, raw), 17);

            Lbl(_tileFxPanel, "FxStartL", "起点偏移 X / Y / Z（米）", 12, 190, 344, 20, 13, Palette.Muted);
            _fxStartX = UiKit.MakeInput(_tileFxPanel, "FxStartX", 0, 1, 0, 1, 12, -210, 106, 32, "0", raw => OnFxFieldEdited(FxFieldId.StartX, raw), 17);
            _fxStartY = UiKit.MakeInput(_tileFxPanel, "FxStartY", 0, 1, 0, 1, 127, -210, 106, 32, "0", raw => OnFxFieldEdited(FxFieldId.StartY, raw), 17);
            _fxStartZ = UiKit.MakeInput(_tileFxPanel, "FxStartZ", 0, 1, 0, 1, 242, -210, 106, 32, "0", raw => OnFxFieldEdited(FxFieldId.StartZ, raw), 17);

            Lbl(_tileFxPanel, "FxEndL", "终点偏移 X / Y / Z（米，移动）", 12, 246, 344, 20, 13, Palette.Muted);
            _fxEndX = UiKit.MakeInput(_tileFxPanel, "FxEndX", 0, 1, 0, 1, 12, -266, 106, 32, "0", raw => OnFxFieldEdited(FxFieldId.EndX, raw), 17);
            _fxEndY = UiKit.MakeInput(_tileFxPanel, "FxEndY", 0, 1, 0, 1, 127, -266, 106, 32, "0", raw => OnFxFieldEdited(FxFieldId.EndY, raw), 17);
            _fxEndZ = UiKit.MakeInput(_tileFxPanel, "FxEndZ", 0, 1, 0, 1, 242, -266, 106, 32, "0", raw => OnFxFieldEdited(FxFieldId.EndZ, raw), 17);

            _fxLoopText = Btn(_tileFxPanel, "FxLoop", "循环：单次", 12, 304, 172, 36, ToggleFxLoop, BtnStyle.Secondary, 16).transform.Find("Label").GetComponent<Text>();
            _fxEaseText = Btn(_tileFxPanel, "FxEase", "速度：线性", 196, 304, 172, 36, CycleFxEase, BtnStyle.Secondary, 16).transform.Find("Label").GetComponent<Text>();
            _fxDirText = Btn(_tileFxPanel, "FxDir", "方向：竖直向上", 12, 346, 172, 36, CycleFxDir, BtnStyle.Secondary, 16).transform.Find("Label").GetComponent<Text>();
            _fxPostureText = Btn(_tileFxPanel, "FxPosture", "姿态：始终水平", 196, 346, 172, 36, ToggleFxPosture, BtnStyle.Secondary, 16).transform.Find("Label").GetComponent<Text>();

            Lbl(_tileFxPanel, "FxFootNote", "坐标为相对地砖原位的偏移（米）；飞入方向自动指向原位。\n循环=起止点往返；翻转=边移动边翻滚。", 14, 390, 210, 58, 12, Palette.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
            var colorBtn = Btn(_tileFxPanel, "FxColor", "地砖颜色…", 230, 404, 138, 36, OpenTileColorChooser, BtnStyle.Cyan, 15);
            _fxColorButtonText = colorBtn.transform.Find("Label").GetComponent<Text>();
            Btn(_tileFxPanel, "FxClear", "清除这块地砖的动效", 12, 460, 222, 38, ClearSelectedTileFx, BtnStyle.Ghost, 16);
            Btn(_tileFxPanel, "FxDone", "完成", 242, 460, 126, 38, CloseTileFxSelection, BtnStyle.Primary, 18);
            BuildTileColorChooser();
            _tileFxPanel.gameObject.SetActive(false);
        }

        private void BuildTileColorChooser()
        {
            _tileColorChooser = UiKit.TL(_tileFxPanel, "TileColorChooser", 0, 0, 380, 536);
            UiKit.Round(_tileColorChooser, new Color(0.018f, 0.030f, 0.080f, 0.998f), true);
            UiKit.AddOutline(_tileColorChooser, new Color(0.34f, 0.72f, 1f, 0.95f));
            Lbl(_tileColorChooser, "ColorTitle", "地砖颜色 · 色谱选择", 16, 12, 280, 32, 22, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            Lbl(_tileColorChooser, "ColorHint", "横向=色相，纵向=饱和度；点击或拖动色谱，再应用。", 16, 46, 348, 22, 13, Palette.Muted);
            _tileColorTexture = new Texture2D(168, 110, TextureFormat.RGBA32, false);
            _tileColorTexture.name = "TileColorSpectrum";
            _tileColorTexture.wrapMode = TextureWrapMode.Clamp;
            var cp = new Color[168 * 110];
            for (int y = 0; y < 110; y++) for (int x = 0; x < 168; x++)
                cp[y * 168 + x] = Color.HSVToRGB(x / 167f, 1f - y / 109f, 1f, false);
            _tileColorTexture.SetPixels(cp); _tileColorTexture.Apply(false, false);
            var spectrumRt = UiKit.TL(_tileColorChooser, "Spectrum", 14, 76, 352, 220);
            _tileColorSpectrum = spectrumRt.gameObject.AddComponent<RawImage>();
            _tileColorSpectrum.texture = _tileColorTexture; _tileColorSpectrum.color = Color.white; _tileColorSpectrum.raycastTarget = true;
            var picker = spectrumRt.gameObject.AddComponent<TileColorSpectrumInput>();
            picker.onPick = OnTileColorPicked;
            _tileColorCursor = UiKit.TL(spectrumRt, "Cursor", 180, 60, 18, 18);
            var cursorImg = UiKit.AddImage(_tileColorCursor, new Color(1f, 1f, 1f, 0.95f), false, false, ArtLib.CircleOutline);
            cursorImg.raycastTarget = false;
            var swatchRt = UiKit.TL(_tileColorChooser, "CurrentSwatch", 16, 318, 104, 52);
            _tileColorSwatch = UiKit.AddImage(swatchRt, Color.white, false, false);
            _tileColorHexText = Lbl(_tileColorChooser, "CurrentHex", "#FFFFFF", 136, 326, 220, 36, 22, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            Btn(_tileColorChooser, "ColorApply", "应用颜色", 14, 394, 120, 42, ApplyTileColorSelection, BtnStyle.Primary, 17);
            Btn(_tileColorChooser, "ColorReset", "恢复默认", 144, 394, 120, 42, ResetTileColorSelection, BtnStyle.Secondary, 17);
            Btn(_tileColorChooser, "ColorClose", "关闭", 274, 394, 92, 42, CloseTileColorChooser, BtnStyle.Ghost, 17);
            Lbl(_tileColorChooser, "ColorFoot", "颜色只作用于当前选中的这一块地砖；游戏内会同时染色顶面与砖体。", 16, 454, 348, 48, 13, Palette.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
            _tileColorChooser.gameObject.SetActive(false);
        }

        private enum FxFieldId { StartBeat, EndBeat, Speed, StartX, StartY, StartZ, EndX, EndY, EndZ }

        private void SetEditMode(ChartEditMode mode)
        {
            if (_editMode == mode) return;
            StopPreview(false, false);
            ClearHoldAnchor();
            ClearCellSelection();
            _selectedTileRow = _selectedTileLane = -1;
            _selectedSlideIndex = -1;
            _editMode = mode;
            SelectTool(mode == ChartEditMode.Tiles ? 5 : 0, false);
            if (mode == ChartEditMode.Notes) EnsureNoteZoom();
            ApplyEditModeUI();
            RefreshToolInfo();
            RefreshTileFxUI();
            UpdateNoteDivUI();
            RedrawGrid();
            SetStatus(mode == ChartEditMode.Tiles
                ? "设置地砖：可选 地砖 / 虚空 / 跳板。用「地砖」点已有地砖 → 打开右侧动效面板（移动 / 飞起 / 坠落 / 飞入）。"
                : "设置音符：地砖列保留作参考；按每 2 拍等分选择落点，蓝/红/和弦/长条均可放在细分格上。", Palette.Cyan);
        }

        private void ApplyEditModeUI()
        {
            bool tiles = _editMode == ChartEditMode.Tiles;
            if (_modeTileText != null) _modeTileText.color = tiles ? Palette.Cyan : Palette.Muted;
            if (_modeNoteText != null) _modeNoteText.color = tiles ? Palette.Muted : Palette.Cyan;
            int[] visible = tiles ? new[] { 5, 6, 4 } : new[] { 0, 1, 2, 3, 9, 10, 12 };
            for (int i = 0; i < _toolRects.Count; i++) _toolRects[i].gameObject.SetActive(false);
            for (int slot = 0; slot < visible.Length; slot++)
            {
                var rt = _toolRects[visible[slot]];
                rt.gameObject.SetActive(true);
                if (tiles)
                {
                    rt.sizeDelta = new Vector2(112f, 56f);
                    rt.anchoredPosition = new Vector2(18f + (slot % 3) * 122f, -(56f + (slot / 3) * 60f));
                    if (_toolTexts[visible[slot]] != null) _toolTexts[visible[slot]].fontSize = 16;
                }
                else
                {
                    // v39: seven note brushes (adds yellow) fit in two rows of four.
                    rt.sizeDelta = new Vector2(84f, 56f);
                    rt.anchoredPosition = new Vector2(12f + (slot % 4) * 92f, -(56f + (slot / 4) * 60f));
                    if (_toolTexts[visible[slot]] != null) _toolTexts[visible[slot]].fontSize = 14;
                }
            }
            if (_noteDivRoot != null) _noteDivRoot.gameObject.SetActive(!tiles);
            ApplyToolStyles();
        }

        private void EnsureNoteZoom()
        {
            if (_editMode != ChartEditMode.Notes) return;
            int desired = _noteDivisions >= 24 ? 5 : 4;
            if (_zoomIndex >= desired) return;
            _zoomIndex = desired;
            _rowHeight = RowHeights[_zoomIndex];
            _visibleRows = Mathf.Max(4, Mathf.FloorToInt(GridViewMaxHeight / _rowHeight));
            SnapScrollToPlayhead();
        }

        private float NoteStepBeats => 2f / Mathf.Max(1, _noteDivisions);

        private void UpdateNoteDivUI()
        {
            if (_noteDivInput != null && !_noteDivInput.isFocused) _noteDivInput.SetTextWithoutNotify(_noteDivisions.ToString());
            if (_noteDivHint != null)
            {
                float step = NoteStepBeats;
                _noteDivHint.text = "步长 " + step.ToString("0.000", CultureInfo.InvariantCulture) + " 拍 · 每拍 " +
                                    (step > 0.0001f ? (1f / step).ToString("0.##", CultureInfo.InvariantCulture) : "1") + " 格 · 点击细分格落点";
            }
        }

        private void OnNoteDivEdited(string raw)
        {
            int n;
            if (!int.TryParse((raw ?? "").Trim(), out n)) { UpdateNoteDivUI(); SetStatus("等分请输入 4–48 的整数。", Palette.Red); return; }
            SetNoteDivisions(n);
        }

        private void SetNoteDivDivisions(int n) { SetNoteDivisions(n); }

        private void SetNoteDivisions(int n)
        {
            n = Mathf.Clamp(n, 4, 48);
            _noteDivisions = n;
            PlayerPrefs.SetInt("ll_editor_note_div", n);
            ClearHoldAnchor();
            ClearCellSelection();
            if (_editMode == ChartEditMode.Notes) EnsureNoteZoom();
            UpdateNoteDivUI();
            if (_editMode == ChartEditMode.Notes)
            {
                SnapScrollToPlayhead();
                RedrawGrid();
                SetStatus("音符细分：每 2 拍等分 " + n + "（步长 " + NoteStepBeats.ToString("0.000", CultureInfo.InvariantCulture) + " 拍），点细分格放置。", Palette.Cyan);
            }
        }

        private float NoteBeatAtLocal(Vector2 local, int row, int vr)
        {
            float rowTop = vr * _rowHeight + _previewFrac * _rowHeight;
            float frac = Mathf.Clamp01(((-local.y) - rowTop) / Mathf.Max(1f, _rowHeight));
            float lo = _chart.BeatOfRow(row), hi = _chart.BeatOfRow(row + 1);
            float raw = lo + frac * _chart.rowStepBeats;
            if (!_snapEnabled) return Mathf.Clamp(raw, lo, Mathf.Max(lo, hi - 0.0001f));
            if (_snapToPreviousNote)
            {
                float colW = (GridWidth - RulerWidth) / EditorLaneCount;
                int lane = Mathf.Clamp(Mathf.FloorToInt((local.x - RulerWidth) / colW), 0, EditorLaneCount - 1);
                float centerX = (lane - ChartData.CenterLane) * ChartData.LaneWidth;
                float best = -1f;
                if (_chart.notes != null) foreach (var n in _chart.notes)
                    if (n != null && n.lane == lane && n.beat >= lo - 0.0001f && n.beat <= raw + 0.02f) best = Mathf.Max(best, n.beat);
                if (_chart.holds != null) foreach (var h in _chart.holds)
                    if (h != null && h.lane == lane && h.beat >= lo - 0.0001f && h.beat <= raw + 0.02f) best = Mathf.Max(best, h.beat);
                if (_chart.yellowNotes != null) foreach (var y in _chart.yellowNotes)
                    if (y != null && Mathf.Abs(y.x - centerX) <= 1.05f && y.beat >= lo - 0.0001f && y.beat <= raw + 0.02f) best = Mathf.Max(best, y.beat);
                if (best >= 0f) return best;
            }
            float step = NoteStepBeats;
            // v52: pick the slot whose interval CONTAINS the pointer (floor), not the nearest boundary.
            // Icons are drawn centred inside each slot; rounding from their centre picks the next slot for most
            // fraction positions (e.g. slot 0 centre 0.591 -> Mathf.Round -> 1), so visible notes could not be cleared.
            float snapped = Mathf.Floor(raw / step + 0.00001f) * step;
            float maxSnap = Mathf.Floor((hi - 0.0001f) / step) * step;
            if (snapped > maxSnap + 0.0001f) snapped = maxSnap;
            if (snapped < lo - 0.0001f) snapped = Mathf.Min(maxSnap, Mathf.Ceil((lo - 0.0001f) / step) * step);
            return Mathf.Clamp(snapped, lo, Mathf.Max(lo, hi - 0.0001f));
        }

        /// <summary>v56/v57: hit-test the exact-beat Y and canonical row of every drawn note icon.</summary>
        private bool TryHitExistingNoteIcon(Vector2 local, int row, int vr, int lane, out float beat)
        {
            beat = -1f;
            if (_chart == null || _chart.notes == null || _chart.notes.Length == 0) return false;
            float lo = _chart.BeatOfRow(row);
            float rowTop = vr * _rowHeight + _previewFrac * _rowHeight;
            float yInRow = (-local.y) - rowTop;
            float ch = _rowHeight - 4f, slotH = NoteSlotHeight;
            float sz = _noteDivisions > 4 ? Mathf.Clamp(slotH - 2f, 10f, 34f) : Mathf.Clamp(ch - 22f, 26f, 38f);
            float best = float.MaxValue;
            for (int i = 0; i < _chart.notes.Length; i++)
            {
                var n = _chart.notes[i];
                if (n == null || n.lane != lane || _chart.RowOfBeat(n.beat) != row) continue;
                float frac = Mathf.Clamp01((n.beat - lo) / Mathf.Max(0.0001f, _chart.rowStepBeats));
                float cy = _rowHeight * frac;
                float dist = Mathf.Abs(yInRow - cy);
                if (dist <= sz * 0.5f + 3f && dist < best) { best = dist; beat = n.beat; }
            }
            return beat >= 0f;
        }

        private float NoteSlotHeight => _rowHeight * Mathf.Clamp01(NoteStepBeats / Mathf.Max(0.0001f, _chart.rowStepBeats));

        private TileEffectData SelectedTileFx()
        {
            if (_chart == null || _selectedTileRow < 0) return null;
            return _chart.TileEffectAt(_selectedTileRow, _selectedTileLane);
        }

        private void CloseTileFxSelection()
        {
            if (_tileColorChooser != null) _tileColorChooser.gameObject.SetActive(false);
            _selectedTileRow = _selectedTileLane = -1;
            RefreshTileFxUI();
            RedrawGrid();
            SetStatus("已关闭地砖动效面板。", Palette.Muted);
        }

        private void RefreshTileFxUI()
        {
            if (_tileFxPanel == null) return;
            var e = SelectedTileFx();
            if (e == null)
            {
                if (_selectedTileRow >= 0) { _selectedTileRow = _selectedTileLane = -1; }
                _tileFxPanel.gameObject.SetActive(false);
                SetRightLowerVisible(true);
                return;
            }
            _tileFxPanel.gameObject.SetActive(true);
            if (_fxColorButtonText != null)
            {
                string hex = _chart.TileColorHex(_selectedTileRow, _selectedTileLane);
                _fxColorButtonText.text = string.IsNullOrEmpty(hex) ? "地砖颜色…" : hex;
            }
            SetRightLowerVisible(false);
            _fxTitle.text = "地砖动效 · 第 " + _chart.BeatOfRow(_selectedTileRow).ToString("0.0") + " 拍 / 轨 " + (_selectedTileLane + 1);
            bool move = e.kind == "move", flyin = e.kind == "flyin", fly = e.kind == "flyup" || e.kind == "fall";
            string kindLabel = e.kind == "flyup" ? "飞起" : (e.kind == "fall" ? "坠落" : (e.kind == "flyin" ? "飞入" : "移动"));
            if (_fxHint != null) _fxHint.text = e.kind == "move"
                ? "从开始拍到结束拍，按缓动从起点偏移移动到终点偏移；循环在起止点之间往返。"
                : (fly ? kindLabel + "：从开始拍起按速度（米/秒）沿方向离开；翻转=边移动边翻滚，始终水平=不旋转。"
                       : "飞入：开始拍前隐藏，从起点偏移（三维，米）按速度飞回地砖原位；方向自动由起点指向原位。");
            string[] kinds = { "move", "flyup", "fall", "flyin" };
            for (int i = 0; i < _fxKindButtons.Length; i++)
            {
                var t = _fxKindButtons[i].transform.Find("Label")?.GetComponent<Text>();
                if (t != null) t.color = e.kind == kinds[i] ? Palette.Cyan : Palette.Muted;
            }
            _fxStartBeat.interactable = true;
            _fxEndBeat.interactable = move;
            _fxSpeed.interactable = !move;
            _fxStartX.interactable = move || flyin;
            _fxStartY.interactable = move || flyin;
            _fxStartZ.interactable = move || flyin;
            _fxEndX.interactable = move;
            _fxEndY.interactable = move;
            _fxEndZ.interactable = move;
            if (!_fxStartBeat.isFocused) _fxStartBeat.SetTextWithoutNotify(e.startBeat.ToString("0.00", CultureInfo.InvariantCulture));
            if (!_fxEndBeat.isFocused) _fxEndBeat.SetTextWithoutNotify(e.endBeat.ToString("0.00", CultureInfo.InvariantCulture));
            if (!_fxSpeed.isFocused) _fxSpeed.SetTextWithoutNotify(e.speed.ToString("0.00", CultureInfo.InvariantCulture));
            if (!_fxStartX.isFocused) _fxStartX.SetTextWithoutNotify(e.startX.ToString("0.00", CultureInfo.InvariantCulture));
            if (!_fxStartY.isFocused) _fxStartY.SetTextWithoutNotify(e.startY.ToString("0.00", CultureInfo.InvariantCulture));
            if (!_fxStartZ.isFocused) _fxStartZ.SetTextWithoutNotify(e.startZ.ToString("0.00", CultureInfo.InvariantCulture));
            if (!_fxEndX.isFocused) _fxEndX.SetTextWithoutNotify(e.endX.ToString("0.00", CultureInfo.InvariantCulture));
            if (!_fxEndY.isFocused) _fxEndY.SetTextWithoutNotify(e.endY.ToString("0.00", CultureInfo.InvariantCulture));
            if (!_fxEndZ.isFocused) _fxEndZ.SetTextWithoutNotify(e.endZ.ToString("0.00", CultureInfo.InvariantCulture));
            _fxLoopText.text = e.loop != 0 ? "循环：往返循环" : "循环：单次";
            _fxLoopText.color = move ? Palette.Text : Palette.Dim;
            string[] easeLabels = { "速度：线性", "速度：先缓后快", "速度：先快后缓", "速度：缓入缓出" };
            _fxEaseText.text = easeLabels[Mathf.Clamp(e.easing, 0, 3)];
            _fxEaseText.color = (move || flyin) ? Palette.Text : Palette.Dim;
            string[] dirLabels = { "方向：向前 +Z", "方向：向后 −Z", "方向：竖直向上", "方向：竖直向下" };
            _fxDirText.text = flyin ? "方向：自动指向原位" : dirLabels[Mathf.Clamp(e.direction, 0, 3)];
            _fxDirText.color = fly ? Palette.Text : Palette.Dim;
            _fxPostureText.text = e.posture == 1 ? "姿态：会翻转" : "姿态：始终水平";
            _fxPostureText.color = (fly || flyin) ? Palette.Text : Palette.Dim;
        }

        private void OpenTileColorChooser()
        {
            if (_selectedTileRow < 0 || _tileColorChooser == null) return;
            string hex = _chart.TileColorHex(_selectedTileRow, _selectedTileLane);
            Color c;
            if (string.IsNullOrEmpty(hex) || !ColorUtility.TryParseHtmlString(hex, out c)) c = Palette.Cyan;
            float h, s, v; Color.RGBToHSV(c, out h, out s, out v);
            _tilePickHue = h; _tilePickSat = Mathf.Clamp01(s);
            UpdateTileColorPreview();
            _tileColorChooser.gameObject.SetActive(true);
            _tileColorChooser.SetAsLastSibling();
        }

        private void OnTileColorPicked(float u, float topV)
        {
            _tilePickHue = Mathf.Clamp01(u);
            _tilePickSat = 1f - Mathf.Clamp01(topV);
            UpdateTileColorPreview();
        }

        private Color PickedTileColor() { return Color.HSVToRGB(_tilePickHue, _tilePickSat, 1f, false); }

        private void UpdateTileColorPreview()
        {
            if (_tileColorSwatch != null) _tileColorSwatch.color = PickedTileColor();
            if (_tileColorHexText != null) _tileColorHexText.text = "#" + ColorUtility.ToHtmlStringRGB(PickedTileColor());
            if (_tileColorCursor != null) _tileColorCursor.anchoredPosition = new Vector2(_tilePickHue * 352f, -(1f - _tilePickSat) * 220f);
        }

        private void ApplyTileColorSelection()
        {
            if (_selectedTileRow < 0 || _chart == null) return;
            string hex = "#" + ColorUtility.ToHtmlStringRGB(PickedTileColor());
            PushUndo();
            var list = new List<TileColorEntry>(_chart.tileColors ?? new TileColorEntry[0]);
            list.RemoveAll(c => c == null || (c.row == _selectedTileRow && c.lane == _selectedTileLane));
            list.Add(new TileColorEntry { row = _selectedTileRow, lane = _selectedTileLane, colorHex = hex });
            _chart.tileColors = list.ToArray();
            _isDirty = true;
            if (_tileColorChooser != null) _tileColorChooser.gameObject.SetActive(false);
            AfterChartEdited("第 " + _chart.BeatOfRow(_selectedTileRow).ToString("0.0") + " 拍 / 轨道 " + (_selectedTileLane + 1) + " 地砖颜色已设为 " + hex + "。", PickedTileColor());
            RefreshTileFxUI();
        }

        private void ResetTileColorSelection()
        {
            if (_selectedTileRow < 0 || _chart == null) return;
            int row = _selectedTileRow, lane = _selectedTileLane;
            bool had = !string.IsNullOrEmpty(_chart.TileColorHex(row, lane));
            if (!had) { SetStatus("这块地砖已经使用默认颜色。", Palette.Muted); return; }
            PushUndo();
            var list = new List<TileColorEntry>(_chart.tileColors ?? new TileColorEntry[0]);
            list.RemoveAll(c => c == null || (c.row == row && c.lane == lane));
            _chart.tileColors = list.ToArray(); _isDirty = true;
            if (_tileColorChooser != null) _tileColorChooser.gameObject.SetActive(false);
            AfterChartEdited("已恢复该地砖的默认颜色。", Palette.Muted);
            RefreshTileFxUI();
        }

        private void CloseTileColorChooser()
        {
            if (_tileColorChooser != null) _tileColorChooser.gameObject.SetActive(false);
        }

        private void SetRightLowerVisible(bool visible)
        {
            if (_rightPanel == null) return;
            string[] names = { "SecTest", "AutoRouteBtn", "TestFromHere", "TestFromStart", "ResetCursor", "SecStatus", "StatusText", "AutosaveNote", "SecShortcut", "ShortcutInfo" };
            for (int i = 0; i < names.Length; i++)
            {
                var t = _rightPanel.Find(names[i]);
                if (t != null && t.gameObject.activeSelf != visible) t.gameObject.SetActive(visible);
            }
        }

        private TileEffectData CreateDefaultTileFx(int row, int lane)
        {
            float beat = _chart.BeatOfRow(row);
            char f = _chart.FxAt(row)[lane];
            var e = new TileEffectData { row = row, lane = lane, kind = "move", startBeat = beat, endBeat = Mathf.Min(_chart.lengthBeats, beat + 2f), endZ = 4f, speed = 4f };
            if (f == 'D') { e.kind = "fall"; e.direction = 3; e.speed = 6f; e.posture = 1; }
            else if (f == 'U') { e.kind = "flyup"; e.direction = 2; e.speed = 4f; e.posture = 1; }
            else if (f == 'X')
            {
                var s = _chart.SlideAt(row, lane);
                if (s != null)
                {
                    e.kind = "move"; e.startBeat = s.startBeat; e.endBeat = s.endBeat;
                    e.endX = (s.toLane - s.fromLane) * ChartData.LaneWidth;
                    e.endZ = 0f;
                }
            }
            return e;
        }

        private bool TrySelectTileForFx(int row, int lane)
        {
            if (!_chart.HasTile(row, lane)) return false;
            _selectedTileRow = row; _selectedTileLane = lane;
            if (_chart.TileEffectAt(row, lane) == null)
            {
                PushUndo();
                var list = new List<TileEffectData>(_chart.tileEffects ?? new TileEffectData[0]);
                list.Add(CreateDefaultTileFx(row, lane));
                _chart.tileEffects = list.ToArray();
                _isDirty = true;
                RefreshTileFxUI();
                AfterChartEdited("已选中第 " + _chart.BeatOfRow(row).ToString("0.0") + " 拍 / 轨道 " + (lane + 1) + " 的地砖，并添加默认动效；在右侧面板改类型和参数。", Palette.H("#5AD8C8"));
            }
            else
            {
                RefreshTileFxUI();
                RedrawGrid();
                SetStatus("已选中地砖：第 " + _chart.BeatOfRow(row).ToString("0.0") + " 拍 / 轨道 " + (lane + 1) + "。右侧修改移动 / 飞起 / 坠落 / 飞入。", Palette.H("#5AD8C8"));
            }
            return true;
        }

        private void SetTileFxKind(string kind)
        {
            var e = SelectedTileFx(); if (e == null || e.kind == kind) return;
            PushUndo();
            e.kind = kind;
            if (kind == "flyup") { e.direction = 2; e.speed = Mathf.Max(0.1f, e.speed); }
            else if (kind == "fall") { e.direction = 3; e.speed = Mathf.Max(0.1f, e.speed); }
            else if (kind == "flyin" && e.startX == 0f && e.startY == 0f && e.startZ == 0f) { e.startY = 6f; e.startZ = 18f; e.speed = 8f; }
            else if (kind == "move" && e.endBeat <= e.startBeat + 0.001f) { e.endBeat = Mathf.Min(_chart.lengthBeats, e.startBeat + 2f); }
            _isDirty = true;
            AfterChartEdited("地砖动效类型改为「" + (kind == "flyup" ? "飞起" : kind == "fall" ? "坠落" : kind == "flyin" ? "飞入" : "移动") + "」。", Palette.H("#5AD8C8"));
            RefreshTileFxUI();
        }

        private void ToggleFxLoop() { var e = SelectedTileFx(); if (e == null || e.kind != "move") return; PushUndo(); e.loop = e.loop == 0 ? 1 : 0; _isDirty = true; AfterChartEdited(e.loop != 0 ? "地砖移动已设为往返循环。" : "地砖移动已设为单次。", Palette.H("#5AD8C8")); RefreshTileFxUI(); }
        private void CycleFxEase() { var e = SelectedTileFx(); if (e == null || !(e.kind == "move" || e.kind == "flyin")) return; PushUndo(); e.easing = (e.easing + 1) & 3; _isDirty = true; AfterChartEdited("地砖速度曲线：" + new[] { "线性", "先缓后快", "先快后缓", "缓入缓出" }[e.easing] + "。", Palette.H("#5AD8C8")); RefreshTileFxUI(); }
        private void CycleFxDir() { var e = SelectedTileFx(); if (e == null || !(e.kind == "flyup" || e.kind == "fall")) return; PushUndo(); e.direction = (e.direction + 1) & 3; _isDirty = true; AfterChartEdited("地砖飞离方向：" + new[] { "向前 +Z", "向后 -Z", "竖直向上", "竖直向下" }[e.direction] + "。", Palette.H("#5AD8C8")); RefreshTileFxUI(); }
        private void ToggleFxPosture() { var e = SelectedTileFx(); if (e == null || e.kind == "move") return; PushUndo(); e.posture = e.posture == 0 ? 1 : 0; _isDirty = true; AfterChartEdited(e.posture == 1 ? "地砖姿态：会翻转。" : "地砖姿态：始终水平。", Palette.H("#5AD8C8")); RefreshTileFxUI(); }

        private void OnFxFieldEdited(FxFieldId field, string raw)
        {
            var e = SelectedTileFx();
            if (e == null) return;
            float v;
            if (!float.TryParse((raw ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) || float.IsNaN(v) || float.IsInfinity(v))
            { RefreshTileFxUI(); SetStatus("请输入有效的数字。", Palette.Red); return; }
            if (field == FxFieldId.Speed && (e.kind == "move" || v < 0.1f || v > 60f)) { RefreshTileFxUI(); SetStatus("速度请输入 0.1–60 米/秒。", Palette.Red); return; }
            if (field == FxFieldId.EndBeat && (e.kind != "move" || v <= e.startBeat + 0.0001f || v > _chart.lengthBeats)) { RefreshTileFxUI(); SetStatus("结束拍需大于开始拍且不超过总拍数（仅移动用）。", Palette.Red); return; }
            float old = 0f;
            switch (field)
            {
                case FxFieldId.StartBeat: old = e.startBeat; break; case FxFieldId.EndBeat: old = e.endBeat; break; case FxFieldId.Speed: old = e.speed; break;
                case FxFieldId.StartX: old = e.startX; break; case FxFieldId.StartY: old = e.startY; break; case FxFieldId.StartZ: old = e.startZ; break;
                case FxFieldId.EndX: old = e.endX; break; case FxFieldId.EndY: old = e.endY; break; case FxFieldId.EndZ: old = e.endZ; break;
            }
            if (Mathf.Abs(v - old) < 0.0001f) { RefreshTileFxUI(); return; }
            if (field == FxFieldId.StartBeat) { if (v < 0f || v > _chart.lengthBeats || (e.kind == "move" && v >= e.endBeat - 0.0001f)) { RefreshTileFxUI(); SetStatus("开始拍无效（移动需早于结束拍）。", Palette.Red); return; } }
            else if (field != FxFieldId.Speed) v = Mathf.Clamp(v, -200f, 200f);
            PushUndo();
            switch (field)
            {
                case FxFieldId.StartBeat: e.startBeat = v; break; case FxFieldId.EndBeat: e.endBeat = v; break; case FxFieldId.Speed: e.speed = Mathf.Clamp(v, 0.1f, 60f); break;
                case FxFieldId.StartX: e.startX = v; break; case FxFieldId.StartY: e.startY = v; break; case FxFieldId.StartZ: e.startZ = v; break;
                case FxFieldId.EndX: e.endX = v; break; case FxFieldId.EndY: e.endY = v; break; case FxFieldId.EndZ: e.endZ = v; break;
            }
            _isDirty = true;
            AfterChartEdited("地砖动效参数已更新。", Palette.H("#5AD8C8"));
            RefreshTileFxUI();
        }

        private void ClearSelectedTileFx()
        {
            if (_selectedTileRow < 0) return;
            PushUndo();
            int row = _selectedTileRow, lane = _selectedTileLane;
            var list = new List<TileEffectData>();
            foreach (var e in _chart.tileEffects ?? new TileEffectData[0]) if (e != null && !(e.row == row && e.lane == lane)) list.Add(e);
            _chart.tileEffects = list.ToArray();
            char f = _chart.FxAt(row)[lane];
            if (f == 'D' || f == 'U' || f == 'X') SetFx(row, lane, 'S');
            if (_chart.slides != null && _chart.slides.Length > 0)
            {
                var sl = new List<SlideData>();
                foreach (var s in _chart.slides) if (s == null || !(s.row == row && s.fromLane == lane)) sl.Add(s);
                _chart.slides = sl.ToArray();
            }
            _selectedTileRow = _selectedTileLane = -1;
            _isDirty = true;
            RefreshTileFxUI();
            AfterChartEdited("已清除该地砖的动效，恢复为普通地砖。", Palette.Muted);
        }

        private bool RemoveNotesAtBeat(float beat, int lane)
        {
            if (_chart.notes == null) return false;
            var list = new List<NoteData>();
            bool removed = false;
            for (int i = 0; i < _chart.notes.Length; i++)
            {
                var n = _chart.notes[i];
                if (n != null && n.lane == lane && Mathf.Abs(n.beat - beat) < 0.0005f) { removed = true; continue; }
                list.Add(n);
            }
            if (removed) _chart.notes = list.ToArray();
            return removed;
        }

        /// <summary>v39: snap the horizontal pointer position to a lane centre or the seam between two lanes.</summary>
        private float YellowXFromLocal(Vector2 local)
        {
            float colW = (GridWidth - RulerWidth) / EditorLaneCount;
            float fx = (local.x - RulerWidth) / colW; // 0..11 columns; .5 offsets are centres, integers are seams
            float half = Mathf.Floor(fx * 2f + 0.5f) * 0.5f;
            half = Mathf.Clamp(half, 0.5f, EditorLaneCount - 0.5f);
            return (half - (ChartData.CenterLane + 0.5f)) * ChartData.LaneWidth;
        }

        private YellowData YellowAt(float beat, float x)
        {
            if (_chart.yellowNotes == null) return null;
            for (int i = 0; i < _chart.yellowNotes.Length; i++)
            {
                var y = _chart.yellowNotes[i];
                if (y != null && Mathf.Abs(y.beat - beat) < 0.012f && Mathf.Abs(y.x - x) < 0.2f) return y;
            }
            return null;
        }

        private bool RemoveYellowAt(float beat, float x)
        {
            if (_chart.yellowNotes == null) return false;
            var list = new List<YellowData>();
            bool removed = false;
            for (int i = 0; i < _chart.yellowNotes.Length; i++)
            {
                var y = _chart.yellowNotes[i];
                if (y != null && Mathf.Abs(y.beat - beat) < 0.012f && Mathf.Abs(y.x - x) < 0.2f) { removed = true; continue; }
                list.Add(y);
            }
            if (removed) _chart.yellowNotes = list.ToArray();
            return removed;
        }

        /// <summary>v39: place/remove a yellow Drag note at the snapped centre-or-seam X for an exact sub-beat.</summary>
        private bool ApplyYellowAt(int row, float beat, Vector2 local)
        {
            float x = YellowXFromLocal(local);
            int lane = Mathf.Clamp(Mathf.RoundToInt(x / ChartData.LaneWidth + ChartData.CenterLane), 0, ChartData.MaxLanes - 1);
            bool found = YellowAt(beat, x) != null;
            PushUndo();
            if (found) RemoveYellowAt(beat, x);
            if (found)
            {
                _isDirty = true;
                AfterChartEdited("已移除第 " + beat.ToString("0.00") + " 拍 / X " + x.ToString("0.0") + " 的黄色音符。", Palette.Gold);
                return true;
            }
            EnsureLaneActive(lane);
            if (!_chart.IsAirBeat(beat)) EnsureTileSolid(row, lane);
            var list = new List<YellowData>(_chart.yellowNotes ?? new YellowData[0]);
            list.Add(new YellowData { beat = beat, x = x, height = _chart.NoteHeightForBeat(beat) });
            _chart.yellowNotes = list.ToArray();
            _isDirty = true;
            string seam = Mathf.Abs(x - 2f * Mathf.Round(x * 0.5f)) > 0.01f ? "（砖缝）" : "（轨道中心）";
            AfterChartEdited("已放置黄色音符：第 " + beat.ToString("0.00") + " 拍 · X " + x.ToString("0.0") + seam + " · 碰到即 PERFECT。", Palette.Gold);
            return true;
        }

        // ==================================================================
        // Header / counters / tools
        // ==================================================================

        private void RefreshEverything()
        {
            RefreshHeaderFields();
            ApplyEditModeUI();
            ApplyToolStyles();
            RefreshToolInfo();
            UpdateNoteDivUI();
            RefreshTileFxUI();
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
            RefreshPreviewSettingsUI();
            UpdateCounts();
        }

        private void RefreshPreviewSettingsUI()
        {
            if (_previewSpeedText != null) _previewSpeedText.text = _previewSpeed.ToString("0.00", CultureInfo.InvariantCulture) + "×";
            if (_musicOffsetField != null && !_musicOffsetField.isFocused)
                _musicOffsetField.SetTextWithoutNotify(_chart.musicOffsetMs.ToString("0.0", CultureInfo.InvariantCulture));
            if (_previewStartInput != null)
                _previewStartInput.SetTextWithoutNotify(_chart.previewStartSec.ToString("0.00", CultureInfo.InvariantCulture));
            if (_previewEndInput != null)
                _previewEndInput.SetTextWithoutNotify(_chart.previewEndSec.ToString("0.00", CultureInfo.InvariantCulture));
        }

        private void AdjustPreviewSpeed(float delta) { SetPreviewSpeed(_previewSpeed + delta); }

        private void SetPreviewSpeed(float value)
        {
            float next = Mathf.Clamp(Mathf.Round(value * 100f) / 100f, 0.1f, 1.2f);
            if (Mathf.Abs(next - _previewSpeed) < 0.0001f)
            {
                SetStatus("试听倍速范围 0.10×–1.20×（每次 0.05×）。", Palette.Gold);
                return;
            }
            if (_previewing && _previewUseMetro)
            {
                float current = _chart.BeatAtSeconds(_chart.SecondsAtBeat(_previewMetroBeatAnchor) +
                    (Time.unscaledTime - _previewMetroTimeAnchor) * _previewSpeed);
                _previewMetroBeatAnchor = current;
                _previewMetroTimeAnchor = Time.unscaledTime;
            }
            _previewSpeed = next;
            PlayerPrefs.SetFloat("ll_editor_preview_speed", _previewSpeed);
            if (_previewAudio != null) _previewAudio.pitch = _previewSpeed;
            RefreshPreviewSettingsUI();
            SetStatus("试听倍速已设为 " + _previewSpeed.ToString("0.00", CultureInfo.InvariantCulture) + "×（0.10–1.20×）" + (_previewing ? "，实时生效。" : "。"), Palette.Gold);
        }

        private void AdjustMusicOffset(float delta)
        {
            float next = Mathf.Clamp(Mathf.Round((_chart.musicOffsetMs + delta) * 2f) / 2f, -2000f, 2000f);
            if (Mathf.Abs(next - _chart.musicOffsetMs) < 0.001f) return;
            _chart.musicOffsetMs = next;
            _isDirty = true;
            RefreshPreviewSettingsUI();
            SetStatus("音乐偏移已设为 " + (next >= 0f ? "+" : "") + next.ToString("0.0", CultureInfo.InvariantCulture) + " ms（精确到 0.5 ms；正数＝音乐更晚，负数＝音乐更早）。", Palette.Cyan);
        }

        private void OnMusicOffsetEdited(string raw)
        {
            string s = (raw ?? "").Trim().Replace("，", ".").Replace(',', '.').Replace("ms", "").Replace("毫秒", "");
            float v;
            if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
            {
                RefreshPreviewSettingsUI();
                SetStatus("音乐偏移请输入毫秒数字，例如 -12.5 或 8.0。", Palette.Red);
                return;
            }
            v = Mathf.Clamp(Mathf.Round(v * 2f) / 2f, -2000f, 2000f);
            if (Mathf.Abs(v - _chart.musicOffsetMs) < 0.001f) { RefreshPreviewSettingsUI(); return; }
            _chart.musicOffsetMs = v;
            _isDirty = true;
            RefreshPreviewSettingsUI();
            SetStatus("音乐偏移已设为 " + (v >= 0f ? "+" : "") + v.ToString("0.0", CultureInfo.InvariantCulture) + " ms（精确到 0.5 ms；正数＝音乐更晚，负数＝音乐更早）。", Palette.Cyan);
        }

        private void ShowPreviewRangeStatus()
        {
            SetStatus("选曲预览时段：" + _chart.previewStartSec.ToString("0.00") + " – " + _chart.previewEndSec.ToString("0.00") +
                      " 秒（音频时间，直接对应音乐播放位置，不随 BPM / 音乐偏移变化）。选曲界面只循环这一段，每次起止自动淡入淡出。",
                      Palette.Cyan);
        }

        private void OnPreviewStartSecEdited(string raw)
        {
            float v;
            if (!float.TryParse((raw ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ||
                v < 0f || v >= _chart.previewEndSec - 0.001f || v >= _chart.PreviewDurationSec - 0.001f)
            {
                RefreshPreviewSettingsUI();
                SetStatus("预览开始时间需为 ≥0 且小于结束时间、小于谱面时长的数字（单位：秒）。", Palette.Red);
                return;
            }
            _chart.previewStartSec = Mathf.Round(v * 100f) / 100f;
            _chart.NormalizePreviewRange();
            _isDirty = true;
            RefreshPreviewSettingsUI();
            ShowPreviewRangeStatus();
        }

        private void OnPreviewEndSecEdited(string raw)
        {
            float v;
            if (!float.TryParse((raw ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ||
                v <= _chart.previewStartSec + 0.001f || v > _chart.PreviewDurationSec + 0.001f)
            {
                RefreshPreviewSettingsUI();
                SetStatus("预览结束时间需大于开始时间且不超过谱面时长 " + _chart.PreviewDurationSec.ToString("0.00") + " 秒。", Palette.Red);
                return;
            }
            _chart.previewEndSec = Mathf.Round(v * 100f) / 100f;
            _chart.NormalizePreviewRange();
            _isDirty = true;
            RefreshPreviewSettingsUI();
            ShowPreviewRangeStatus();
        }

        private void ResetPreviewRange()
        {
            PushUndo();
            _chart.previewStartSec = 0f;
            _chart.previewEndSec = _chart.PreviewDurationSec;
            _isDirty = true;
            RefreshPreviewSettingsUI();
            SetStatus("选曲预览已恢复为整曲循环（0.00 – " + _chart.PreviewDurationSec.ToString("0.00") + " 秒），仍带淡入淡出。", Palette.Cyan);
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
            int yellows = _chart.yellowNotes != null ? _chart.yellowNotes.Length : 0;
            int pads = _chart.pads != null ? _chart.pads.Length : 0;
            int lmin = _chart.LaneMin, lmax = _chart.LaneMax;
            _countsTop.text = "光块 " + (notes + holds) + " · 黄符 " + yellows + " · 跳板 " + pads + " · " + _chart.LaneCount + " 列";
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
            if (_zoomInfo != null) _zoomInfo.text = "网格行高 " + Mathf.RoundToInt(_rowHeight) + " px  ·  显示 " + _visibleRows + " 行";
            UpdatePositionInfo();
        }

        private void UpdatePositionInfo()
        {
            if (_positionInfo == null) return;
            int row = Mathf.Clamp(Mathf.FloorToInt(_playheadBeat / _chart.rowStepBeats + 0.0001f), 0, Mathf.Max(0, _chart.RowCount - 1));
            // v27: only beat number (rounded to integer) and audio time (mm:ss.ff, including music offset).
            int beatInt = Mathf.FloorToInt(row * _chart.rowStepBeats + 0.5f);
            float audioSec = Mathf.Max(0f, _chart.SecondsAtBeat(_playheadBeat) + _chart.musicOffsetMs * 0.001f);
            int centis = Mathf.RoundToInt(audioSec * 100f);
            string clock = (centis / 6000).ToString("00") + ":" + ((centis / 100) % 60).ToString("00") + "." + (centis % 100).ToString("00");
            _positionInfo.text = "第 " + beatInt + " 拍 · " + clock;
            UpdateProgressVisual();
        }

        private void UpdateProgressVisual()
        {
            if (_progressRail == null) return;
            float inner = Mathf.Max(1f, _progressRail.rect.height - 12f);
            float maxBeat = Mathf.Max(0.0001f, MaxPlayheadBeat);
            float frac = Mathf.Clamp01(_playheadBeat / maxBeat);
            if (_progressFill != null) _progressFill.sizeDelta = new Vector2(_progressFill.sizeDelta.x, Mathf.Max(2f, inner * frac));
            if (_progressKnob != null) _progressKnob.anchoredPosition = new Vector2(1f, 2f + inner * frac);
        }

        /// <summary>v28: click/drag on the vertical rail jumps to the closest row (bottom=0, top=last playable beat).</summary>
        public void AcceptProgressPointer(PointerEventData e, RectTransform area)
        {
            if (!_active || e == null || area == null || e.button != PointerEventData.InputButton.Left) return;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out local)) return;
            float t = Mathf.Clamp01(Mathf.InverseLerp(area.rect.yMin, area.rect.yMax, local.y));
            float step = Mathf.Max(0.0001f, _chart.rowStepBeats);
            float beat = Mathf.Round(t * MaxPlayheadBeat / step) * step;
            JumpToBeat(Mathf.Clamp(beat, 0f, MaxPlayheadBeat));
        }

        private void SelectTool(int idx, bool announce)
        {
            _tool = Mathf.Clamp(idx, 0, ToolLabels.Length - 1);
            if (_editMode == ChartEditMode.Tiles && _tool != 5 && _selectedTileRow >= 0)
            {
                _selectedTileRow = _selectedTileLane = -1;
                RefreshTileFxUI();
                RedrawGrid();
            }
            if (_tool != 4) ClearPadSelection();
            if (_tool != 11) _selectedSlideIndex = -1;
            if (_holdAnchorActive) { ClearHoldAnchor(); RedrawGrid(); }
            ApplyToolStyles();
            RefreshToolInfo();
            RefreshPadAirUI();
            if (announce)
            {
                if (_tool == 4) SetStatus("跳板笔刷：点空格放跳板，点已有跳板可选中；用右侧「跳板腾空」−/＋按 0.5 拍调整（未选中＝默认时长，选中后＝只改这一个）。右键或橡皮擦清除。", Palette.Gold);
                else if (_tool == 9 || _tool == 10) SetStatus("长条笔刷：先点起点（打击位置），再点同一列下方任意格作为结束位置；右键取消本次起点或清除已有长条。", _tool == 10 ? Palette.Red : Palette.Cyan);
                else if (_tool == 11) SetStatus("平移砖笔刷：点空格放置，点已有平移砖可选中；右侧四个输入框可改起点轨道、终点轨道、开始拍、结束拍；右键直接清除平移砖。", Palette.H("#5AD8C8"));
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
            bool slideTool = _tool == 11;
            _toolInfoTitle.gameObject.SetActive(!padTool && !slideTool);
            if (_toolInfoDesc != null) _toolInfoDesc.gameObject.SetActive(!padTool && !slideTool);
            if (_padAirRoot != null) _padAirRoot.gameObject.SetActive(padTool);
            if (_slideRoot != null) _slideRoot.gameObject.SetActive(slideTool);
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
            RefreshSlideUI();
        }

        private SlideData SelectedSlide()
        {
            if (_chart == null || _chart.slides == null || _selectedSlideIndex < 0 || _selectedSlideIndex >= _chart.slides.Length) return null;
            return _chart.slides[_selectedSlideIndex];
        }

        private void RefreshSlideUI()
        {
            if (_chart == null) return;
            SlideData s = SelectedSlide();
            if (_selectedSlideIndex >= 0 && s == null) _selectedSlideIndex = -1;
            bool has = s != null;
            if (_slideTitle != null) _slideTitle.text = has ? "⇄ 平移砖 · 起止设置" : "⇄ 平移砖 · 未选中";
            InputField[] fs = { _slideFromInput, _slideToInput, _slideStartInput, _slideEndInput };
            for (int i = 0; i < fs.Length; i++) if (fs[i] != null) fs[i].interactable = has;
            if (!has) return;
            if (_slideFromInput != null && !_slideFromInput.isFocused) _slideFromInput.SetTextWithoutNotify((s.fromLane + 1).ToString());
            if (_slideToInput != null && !_slideToInput.isFocused) _slideToInput.SetTextWithoutNotify((s.toLane + 1).ToString());
            if (_slideStartInput != null && !_slideStartInput.isFocused) _slideStartInput.SetTextWithoutNotify(s.startBeat.ToString("0.00", CultureInfo.InvariantCulture));
            if (_slideEndInput != null && !_slideEndInput.isFocused) _slideEndInput.SetTextWithoutNotify(s.endBeat.ToString("0.00", CultureInfo.InvariantCulture));
        }

        private int DefaultSlideToLane(int row, int lane)
        {
            bool leftFree = lane > 0 && !_chart.HasTile(row, lane - 1);
            bool rightFree = lane < ChartData.MaxLanes - 1 && !_chart.HasTile(row, lane + 1);
            int to = lane;
            if (leftFree && rightFree) to = lane >= ChartData.CenterLane ? lane + 1 : lane - 1;
            else if (leftFree) to = lane - 1;
            else if (rightFree) to = lane + 1;
            else to = lane < ChartData.MaxLanes - 1 ? lane + 1 : lane - 1; // both occupied: still give a visible default, editable in the panel
            return Mathf.Clamp(to, 0, ChartData.MaxLanes - 1);
        }

        private float DefaultSlideStartBeat(int row)
        {
            float st = _chart.BeatOfRow(row) + 0.70f * _chart.rowStepBeats;
            return Mathf.Clamp(st, 0f, Mathf.Max(0f, _chart.lengthBeats - _chart.rowStepBeats));
        }

        private float DefaultSlideEndBeat(float start)
        {
            return Mathf.Min(_chart.lengthBeats, start + Mathf.Max(_chart.rowStepBeats, 1f));
        }

        private bool TrySelectSlideAt(int row, int lane)
        {
            if (_chart == null || row < 0 || row >= _chart.RowCount || lane < 0 || lane >= EditorLaneCount) return false;
            string fx = _chart.FxAt(row);
            SlideData s = _chart.SlideAt(row, lane);
            if (s == null && (lane >= fx.Length || fx[lane] != 'X')) return false;
            if (s == null)
            {
                // legacy unconfigured X tile: turn it into an editable slide with the same sensible defaults
                PushUndo();
                s = new SlideData { row = row, fromLane = lane, toLane = DefaultSlideToLane(row, lane), startBeat = DefaultSlideStartBeat(row), endBeat = DefaultSlideEndBeat(DefaultSlideStartBeat(row)) };
                var sl = new List<SlideData>(_chart.slides ?? new SlideData[0]);
                sl.Add(s);
                _chart.slides = sl.ToArray();
                _selectedSlideIndex = sl.Count - 1;
                _isDirty = true;
                AfterChartEdited("已选中第 " + _chart.BeatOfRow(row).ToString("0.0") + " 拍平移砖并转为可自定义：起轨 " + (s.fromLane + 1) + " → 终轨 " + (s.toLane + 1) + "，开始 " + s.startBeat.ToString("0.00") + " 拍 → 结束 " + s.endBeat.ToString("0.00") + " 拍。", Palette.H("#5AD8C8"));
                return true;
            }
            var arr = _chart.slides;
            for (int i = 0; i < arr.Length; i++) if (ReferenceEquals(arr[i], s)) { _selectedSlideIndex = i; break; }
            RefreshSlideUI();
            RedrawGrid();
            SetStatus("已选中第 " + _chart.BeatOfRow(row).ToString("0.0") + " 拍平移砖：起轨 " + (s.fromLane + 1) + " → 终轨 " + (s.toLane + 1) +
                      "，移动 " + s.startBeat.ToString("0.00") + " → " + s.endBeat.ToString("0.00") + " 拍。用右侧四个输入框修改；右键清除。", Palette.H("#5AD8C8"));
            return true;
        }

        private bool ClearSlideAt(int row, int lane)
        {
            if (_chart == null || row < 0 || row >= _chart.RowCount) return false;
            bool removed = false;
            string fx = _chart.FxAt(row);
            if (lane >= 0 && lane < fx.Length && fx[lane] == 'X') { SetFx(row, lane, 'S'); removed = true; }
            if (_chart.slides != null && _chart.slides.Length > 0)
            {
                var list = new List<SlideData>();
                int before = _chart.slides.Length;
                for (int i = 0; i < _chart.slides.Length; i++)
                {
                    var s = _chart.slides[i];
                    if (s != null && s.row == row && s.fromLane == lane) continue;
                    list.Add(s);
                }
                if (list.Count != before) { _chart.slides = list.ToArray(); removed = true; }
            }
            if (removed) _selectedSlideIndex = -1;
            return removed;
        }

        private void OnSlideFromLaneEdited(string raw)
        {
            SlideData s = SelectedSlide();
            if (s == null) { RefreshSlideUI(); return; }
            int v;
            if (!int.TryParse((raw ?? "").Trim(), out v) || v < 1 || v > EditorLaneCount) { RefreshSlideUI(); SetStatus("起点轨道请输入 1–11。", Palette.Red); return; }
            int lane = v - 1;
            if (lane == s.fromLane) { RefreshSlideUI(); return; }
            PushUndo();
            SetFx(s.row, s.fromLane, 'S');
            s.fromLane = lane;
            EnsureTileSolid(s.row, lane);
            SetFx(s.row, lane, 'X');
            _isDirty = true;
            AfterChartEdited("平移砖起点轨道已改为 " + v + "（第 " + _chart.BeatOfRow(s.row).ToString("0.0") + " 拍）。", Palette.H("#5AD8C8"));
        }

        private void OnSlideToLaneEdited(string raw)
        {
            SlideData s = SelectedSlide();
            if (s == null) { RefreshSlideUI(); return; }
            int v;
            if (!int.TryParse((raw ?? "").Trim(), out v) || v < 1 || v > EditorLaneCount) { RefreshSlideUI(); SetStatus("终点轨道请输入 1–11。", Palette.Red); return; }
            s.toLane = v - 1;
            _isDirty = true;
            RefreshSlideUI();
            SetStatus("平移砖终点轨道已设为 " + v + "。移动 " + s.startBeat.ToString("0.00") + " → " + s.endBeat.ToString("0.00") + " 拍。", Palette.H("#5AD8C8"));
        }

        private void OnSlideStartBeatEdited(string raw)
        {
            SlideData s = SelectedSlide();
            if (s == null) { RefreshSlideUI(); return; }
            float v;
            if (!float.TryParse((raw ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) || v < 0f || v >= s.endBeat)
            { RefreshSlideUI(); SetStatus("开始拍请输入 ≥0 且小于结束拍的数字（单位：拍）。", Palette.Red); return; }
            s.startBeat = Mathf.Round(v * 100f) / 100f;
            _isDirty = true;
            RefreshSlideUI();
            SetStatus("平移砖移动开始时间设为 " + s.startBeat.ToString("0.00") + " 拍。", Palette.H("#5AD8C8"));
        }

        private void OnSlideEndBeatEdited(string raw)
        {
            SlideData s = SelectedSlide();
            if (s == null) { RefreshSlideUI(); return; }
            float v;
            if (!float.TryParse((raw ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) || v <= s.startBeat || v > _chart.lengthBeats)
            { RefreshSlideUI(); SetStatus("结束拍请输入大于开始拍且不超过谱面总拍数（" + _chart.lengthBeats.ToString("0.0") + "）的数字。", Palette.Red); return; }
            s.endBeat = Mathf.Round(v * 100f) / 100f;
            _isDirty = true;
            RefreshSlideUI();
            SetStatus("平移砖移动结束时间设为 " + s.endBeat.ToString("0.00") + " 拍。", Palette.H("#5AD8C8"));
        }

        private void ClearHoldAnchor()
        {
            _holdAnchorActive = false;
            _holdAnchorRow = -1;
            _holdAnchorLane = -1;
            _holdAnchorBeat = -1f;
        }

        /// <summary>v17: two-click hold authoring — first click sets the hit position, second (same column, below) sets the end.</summary>
        private void HandleHoldClick(int row, int lane, float clickBeat = -1f)
        {
            float beatAtClick = clickBeat >= 0f ? clickBeat : _chart.BeatOfRow(row);
            if (!_holdAnchorActive)
            {
                _holdAnchorActive = true;
                _holdAnchorRow = row;
                _holdAnchorLane = lane;
                _holdAnchorBeat = beatAtClick;
                _holdAnchorColor = _tool == 10 ? 1 : 0;
                RedrawGrid();
                SetStatus("长条起点（打击位置）已定：第 " + beatAtClick.ToString("0.00") + " 拍 / 轨道 " + (lane + 1) +
                          "。再点同一列下方任意格设置结束位置；右键可取消。", _holdAnchorColor == 0 ? Palette.Cyan : Palette.Red);
                return;
            }
            if (lane != _holdAnchorLane)
            {
                SetStatus("长条目前只支持同一列：请点轨道 " + (_holdAnchorLane + 1) + " 的格子作为结束位置，或右键取消后重新选起点。", Palette.Red);
                return;
            }
            float startBeat = _holdAnchorBeat >= 0f ? _holdAnchorBeat : _chart.BeatOfRow(_holdAnchorRow);
            if (beatAtClick <= startBeat + 0.0001f)
            {
                SetStatus("结束位置要在起点下方（更晚的拍）。当前起点：第 " + startBeat.ToString("0.00") + " 拍。", Palette.Red);
                return;
            }
            PushUndo();
            int lastRow = Mathf.Min(row, _chart.RowCount - 1);
            float slot = _editMode == ChartEditMode.Notes && _noteDivisions > 4 ? NoteStepBeats : _chart.rowStepBeats;
            float endBeat = clickBeat >= 0f ? Mathf.Min(_chart.lengthBeats, beatAtClick + slot) : _chart.BeatOfRow(lastRow) + _chart.rowStepBeats;
            float len = Mathf.Max(slot, endBeat - startBeat);
            int color = _holdAnchorColor;
            int startRow = _holdAnchorRow;
            if (clickBeat >= 0f) RemoveNotesAtBeat(startBeat, lane); else RemoveNotesInCell(startRow, lane);
            var hl = new List<HoldData>(_chart.holds ?? new HoldData[0]);
            hl.Add(new HoldData { beat = startBeat, lane = lane, color = color, lengthBeats = len, height = 1.32f });
            _chart.holds = hl.ToArray();
            for (int rr = startRow; rr <= lastRow; rr++) EnsureTileSolid(rr, lane);
            _isDirty = true;
            ClearHoldAnchor();
            AfterChartEdited("已放置" + (color == 0 ? "蓝" : "红") + "色长条：起点（打击位置）第 " + startBeat.ToString("0.0") + " 拍 → 结束第 " +
                              endBeat.ToString("0.0") + " 拍（共 " + len.ToString("0.00") + " 拍）。按住并留在本列到尾端；右键可清除。",
                              color == 0 ? Palette.Cyan : Palette.Red);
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
                    // v56: the number and a note at this beat share the exact beat-line Y coordinate.
                    float labelH = Mathf.Min(30f, rowH);
                    var beatLbl = UiKit.TL(_gridVisuals, "BeatLbl", 4, y - labelH * 0.5f, RulerWidth - 12, labelH);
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

                // v34: note-mode equal subdivisions inside every row (16 / 24 / any N across two beats).
                if (_editMode == ChartEditMode.Notes && _noteDivisions > 4)
                {
                    float rowLo = _chart.BeatOfRow(row), rowHi = rowLo + _chart.rowStepBeats;
                    float step = NoteStepBeats;
                    for (float sb = Mathf.Ceil((rowLo + 0.0001f) / step) * step; sb < rowHi - 0.0001f; sb += step)
                    {
                        float fy = (sb - rowLo) / _chart.rowStepBeats;
                        var subLine = UiKit.TL(_gridVisuals, "SubBeatLine", RulerWidth, y + fy * rowH, GridWidth - RulerWidth, 1);
                        UiKit.AddImage(subLine, new Color(0.30f, 0.48f, 0.80f, 0.22f), false, false);
                    }
                }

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
                    if (present)
                    {
                        string tileHex = _chart.TileColorHex(row, lane);
                        Color tileTint;
                        if (!string.IsNullOrEmpty(tileHex) && ColorUtility.TryParseHtmlString(tileHex, out tileTint))
                        {
                            fill = Color.Lerp(tileTint, new Color(0.035f, 0.05f, 0.11f, 1f), 0.50f);
                            border = Color.Lerp(tileTint, Color.white, 0.18f);
                        }
                    }
                    if (_holdAnchorActive && row == _holdAnchorRow && lane == _holdAnchorLane) border = Palette.Cyan;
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
                        // v34: place icons at their exact sub-beat slot; two colours at the same beat stay a side-by-side chord.
                        cellNotes.Sort((a, b) => { int cb = a.beat.CompareTo(b.beat); return cb != 0 ? cb : a.color.CompareTo(b.color); });
                        int ng = 0;
                        while (ng < cellNotes.Count)
                        {
                            var gn = cellNotes[ng];
                            int ge = ng + 1;
                            while (ge < cellNotes.Count && Mathf.Abs(cellNotes[ge].beat - gn.beat) < 0.0005f) ge++;
                            bool chordGroup = ge - ng >= 2;
                            float slotH = NoteSlotHeight;
                            float sz = _noteDivisions > 4 ? Mathf.Clamp(slotH - 2f, 10f, 34f) : Mathf.Clamp(ch - 22f, 26f, 38f);
                            float frac = Mathf.Clamp01((gn.beat - _chart.BeatOfRow(row)) / Mathf.Max(0.0001f, _chart.rowStepBeats));
                            // v56: icon centre = exact stored beat Y. Never add half a subdivision slot.
                            float iy = rowH * frac - 2f - sz * 0.5f;
                            for (int ni = ng; ni < ge && ni < ng + 2; ni++)
                            {
                                var n = cellNotes[ni];
                                float ix = cw * 0.5f - sz * 0.5f;
                                if (chordGroup) ix += ni == ng ? -21f : 21f;
                                var icon = UiKit.TL(cell, "NoteIcon@" + gn.beat.ToString("0.00000", System.Globalization.CultureInfo.InvariantCulture), ix, iy, sz, sz);
                                UiKit.AddImage(icon, Color.white, false, false, ArtLib.Spr(n.color == 0 ? "note_blue" : "note_red"));
                            }
                            if (gn.height >= 1.9f)
                            {
                                var air = UiKit.BL(cell, "AirLbl", 8, 1, 60, 18);
                                UiKit.AddText(air, "AIR", 13, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
                            }
                            ng = ge;
                        }
                    }

                    // v39: yellow Drag notes — half-size icons at arbitrary X (centre or seam).
                    if (_chart.yellowNotes != null)
                    {
                        float sloth = NoteSlotHeight;
                        float baseSz = _noteDivisions > 4 ? Mathf.Clamp(sloth - 2f, 10f, 34f) : Mathf.Clamp(ch - 22f, 26f, 38f);
                        float ysz = Mathf.Max(7f, baseSz * 0.5f);
                        for (int yi = 0; yi < _chart.yellowNotes.Length; yi++)
                        {
                            var yd = _chart.yellowNotes[yi];
                            if (yd == null || _chart.RowOfBeat(yd.beat) != row) continue;
                            float fpy = Mathf.Clamp01((yd.beat - _chart.BeatOfRow(row)) / Mathf.Max(0.0001f, _chart.rowStepBeats));
                            float fy = rowH * fpy - ysz * 0.5f;
                            float colF = yd.x / ChartData.LaneWidth + ChartData.CenterLane + 0.5f;
                            float px = RulerWidth + colF * cw - ysz * 0.5f;
                            var yicon = UiKit.TL(_gridVisuals, "YellowNoteIcon", px, y + fy, ysz, ysz);
                            UiKit.AddImage(yicon, _tool == 12 ? Color.white : new Color(1f, 1f, 1f, 0.9f), false, false, ArtLib.Spr("note_yellow"));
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

            UpdateSelectionVisual();
            if (_hoverRect != null) { _hoverRect.SetAsLastSibling(); _hoverRect.gameObject.SetActive(false); }
            if (_playheadLine != null) _playheadLine.SetAsLastSibling();
            // v57: hover + LocateCell always use the previewFrac offset. The grid visuals must use the same
            // fractional offset in editing too (SnapScrollToPlayhead/zoom can leave previewFrac nonzero without
            // playback). Otherwise the cyan target line and placed note icons are shifted by up to one row.
            if (_gridVisuals != null) _gridVisuals.anchoredPosition = new Vector2(0f, -_previewFrac * _rowHeight);
            UpdatePlayheadVisual();
            UpdateCounts();
            RefreshPointerHover();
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
            _pointerInGrid = true;
            _lastGridPointer = local;
            RefreshPointerHover();
        }

        /// <summary>Recompute the hover box from the remembered pointer position after grid/shape/snap changes.</summary>
        private void RefreshPointerHover()
        {
            int row, lane, vr;
            if (_hoverRect == null) return;
            if (_dragSelecting || !_pointerInGrid)
            {
                _hoverBeat = -1f;
                _hoverRect.gameObject.SetActive(false);
                return;
            }
            if (!LocateCell(_lastGridPointer, out row, out lane, out vr) || _previewing)
            {
                _hoverBeat = -1f;
                _hoverRect.gameObject.SetActive(false);
                return;
            }
            _hoverRect.gameObject.SetActive(true);
            float colW = (GridWidth - RulerWidth) / EditorLaneCount;
            if (_editMode == ChartEditMode.Notes)
            {
                float beat = NoteBeatAtLocal(_lastGridPointer, row, vr);
                _hoverBeat = beat; _hoverRow = row; _hoverLane = lane; _hoverVr = vr;
                float topFrac = Mathf.Clamp01((beat - _chart.BeatOfRow(row)) / _chart.rowStepBeats);
                float hoverH = Mathf.Clamp(NoteSlotHeight * 0.22f, 4f, 10f);
                _hoverRect.sizeDelta = new Vector2(colW - 4f, hoverH);
                _hoverRect.anchoredPosition = new Vector2(RulerWidth + lane * colW + 2f,
                    -(vr * _rowHeight + _previewFrac * _rowHeight + topFrac * _rowHeight - hoverH * 0.5f));
            }
            else
            {
                _hoverBeat = -1f;
                _hoverRect.sizeDelta = new Vector2(colW - 4f, _rowHeight - 4f);
                _hoverRect.anchoredPosition = new Vector2(RulerWidth + lane * colW + 2f, -(vr * _rowHeight + _previewFrac * _rowHeight + 2f));
            }
        }

        public void EditorPointerExit()
        {
            _pointerInGrid = false; _hoverBeat = -1f;
            if (_hoverRect != null) _hoverRect.gameObject.SetActive(false);
        }

        // ---- v29: left-drag rectangle selection over grid cells ----

        public void EditorPointerDown(Vector2 local, PointerEventData.InputButton button)
        {
            _dragStartValid = false; _dragStartRow = -1; _dragStartLane = -1;
            if (!_active || _previewing || button != PointerEventData.InputButton.Left) return;
            int row, lane, vr;
            if (LocateCell(local, out row, out lane, out vr))
            {
                _dragStartValid = true; _dragStartRow = row; _dragStartLane = lane;
            }
        }

        private void ClearCellSelection()
        {
            _hasCellSelection = false;
            _dragSelecting = false;
            _dragStartValid = false;
            _dragStartRow = _dragStartLane = -1;
            _selMinRow = _selMaxRow = _selMinLane = _selMaxLane = 0;
            if (_selectionRect != null) _selectionRect.gameObject.SetActive(false);
        }

        private void UpdateSelectionVisual()
        {
            if (_selectionRect == null) return;
            if (!_hasCellSelection || _previewing) { _selectionRect.gameObject.SetActive(false); return; }
            int topVisible = _viewRowStart + _visibleRows - 1;
            int r0 = Mathf.Max(_selMinRow, _viewRowStart);
            int r1 = Mathf.Min(_selMaxRow, topVisible);
            if (r0 > r1) { _selectionRect.gameObject.SetActive(false); return; }
            float colW = (GridWidth - RulerWidth) / EditorLaneCount;
            int vrTop = _visibleRows - 1 - (r1 - _viewRowStart);
            int vrBottom = _visibleRows - 1 - (r0 - _viewRowStart);
            float top = vrTop * _rowHeight + _previewFrac * _rowHeight + 2f;
            float bottom = (vrBottom + 1) * _rowHeight + _previewFrac * _rowHeight - 2f;
            _selectionRect.anchoredPosition = new Vector2(RulerWidth + _selMinLane * colW + 2f, -top);
            _selectionRect.sizeDelta = new Vector2((_selMaxLane - _selMinLane + 1) * colW - 4f, Mathf.Max(2f, bottom - top));
            _selectionRect.gameObject.SetActive(true);
        }

        private void UpdateDragSelection(Vector2 local)
        {
            _pointerInGrid = true; _lastGridPointer = local;
            int row, lane, vr;
            if (!LocateCell(local, out row, out lane, out vr)) return;
            _selMinRow = Mathf.Min(_dragStartRow, row); _selMaxRow = Mathf.Max(_dragStartRow, row);
            _selMinLane = Mathf.Min(_dragStartLane, lane); _selMaxLane = Mathf.Max(_dragStartLane, lane);
            if (_hoverRect != null) _hoverRect.gameObject.SetActive(false);
            UpdateSelectionVisual();
        }

        public void EditorDragBegin(Vector2 local, PointerEventData.InputButton button)
        {
            if (!_active || _previewing || button != PointerEventData.InputButton.Left || !_dragStartValid) return;
            // v40: allow drag selection in Notes mode at any subdivision. The selected rectangle covers whole rows × lanes
            // (all sub-beats inside it), which is what copy / mirror / shift / repeat operate on.
            if (_holdAnchorActive) { ClearHoldAnchor(); RedrawGrid(); }
            _dragSelecting = true;
            _hasCellSelection = true;
            _selMinRow = _selMaxRow = _dragStartRow;
            _selMinLane = _selMaxLane = _dragStartLane;
            UpdateDragSelection(local);
        }

        public void EditorDragUpdate(Vector2 local)
        {
            if (!_dragSelecting) return;
            UpdateDragSelection(local);
        }

        public void EditorDragEnd(Vector2 local, PointerEventData.InputButton button)
        {
            if (!_dragSelecting) return;
            UpdateDragSelection(local);
            _dragSelecting = false;
            _dragStartValid = false;
            _suppressGridClickFrame = Time.frameCount;
            RefreshPointerHover();
            if (_hasCellSelection)
            {
                int rows = _selMaxRow - _selMinRow + 1;
                int cols = _selMaxLane - _selMinLane + 1;
                SetStatus("已框选 " + rows + " × " + cols + " = " + (rows * cols) +
                          " 格（拍 " + _chart.BeatOfRow(_selMinRow).ToString("0.0") + "–" + _chart.BeatOfRow(_selMaxRow).ToString("0.0") +
                          "，轨道 " + (_selMinLane + 1) + "–" + (_selMaxLane + 1) +
                          "）。选好右侧笔刷后，左键点选区内任意格＝批量应用；Delete / 右键＝批量清除；Esc 取消选择。", Palette.Gold);
            }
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
            // The pointer-up click from a drag-select gesture must never paint the cell.
            if (_dragSelecting || Time.frameCount == _suppressGridClickFrame) return;
            if (_previewing) StopPreview(false, false);
            int row, lane, vr;
            if (!LocateCell(local, out row, out lane, out vr))
            {
                if (button == PointerEventData.InputButton.Left && _hasCellSelection) ClearCellSelection();
                return;
            }
            float clickedBeat = _chart.BeatOfRow(row); // clicking edits that row; the blue line never jumps to it
            bool notesMode = _editMode == ChartEditMode.Notes;
            float exactBeat = notesMode ? NoteBeatAtLocal(local, row, vr) : clickedBeat;
            if (notesMode && _hoverBeat >= 0f && _hoverRect != null && _hoverRect.gameObject.activeSelf &&
                _hoverRow == row && _hoverLane == lane && _hoverVr == vr)
                exactBeat = _hoverBeat;
            string shownBeat = notesMode ? exactBeat.ToString("0.00") : clickedBeat.ToString("0.0");
            if (button == PointerEventData.InputButton.Right)
            {
                if (_hasCellSelection)
                {
                    if (row >= _selMinRow && row <= _selMaxRow && lane >= _selMinLane && lane <= _selMaxLane)
                    {
                        DeleteSelectedCells();
                        return;
                    }
                    ClearCellSelection();
                }
                if (_holdAnchorActive)
                {
                    ClearHoldAnchor();
                    RedrawGrid();
                    SetStatus("已取消长条起点。", Palette.Muted);
                    return;
                }
                PushUndo();
                bool changed;
                if (notesMode)
                {
                    changed = _noteDivisions > 4 ? RemoveNotesAtBeat(exactBeat, lane) : RemoveNotesInCell(row, lane);
                    if (!changed)
                    {
                        float hitBeat;
                        if (TryHitExistingNoteIcon(local, row, vr, lane, out hitBeat) && RemoveNotesAtBeat(hitBeat, lane))
                        {
                            changed = true;
                            exactBeat = hitBeat; // report the actual off-grid beat that was erased
                            shownBeat = exactBeat.ToString("0.00");
                        }
                    }
                    changed |= RemoveHoldsCoveringCell(row, lane);
                    changed |= RemoveYellowAt(exactBeat, YellowXFromLocal(local));
                }
                else
                {
                    changed = RemoveNotesInCell(row, lane);
                    changed |= RemovePadAt(row, lane);
                    changed |= ClearSlideAt(row, lane);
                    changed |= RemoveHoldsCoveringCell(row, lane);
                }
                if (changed)
                {
                    _isDirty = true;
                    AfterChartEdited(notesMode ? "已清除第 " + shownBeat + " 拍 / 轨道 " + (lane + 1) + " 的音符（地砖保留）。"
                                                : "已清除第 " + clickedBeat.ToString("0.0") + " 拍 / 轨道 " + (lane + 1) + " 的光块、跳板或平移砖。", Palette.Muted);
                }
                else
                {
                    PopUndoIfUnchanged();
                    SetStatus(notesMode ? "这个细分格没有可清除的音符。" : "该格没有可清除的光块、跳板或平移砖。", Palette.Dim);
                }
                UpdatePlayheadVisual();
                return;
            }
            if (button != PointerEventData.InputButton.Left) return;
            if (_hasCellSelection)
            {
                if (row >= _selMinRow && row <= _selMaxRow && lane >= _selMinLane && lane <= _selMaxLane)
                {
                    if (notesMode && _noteDivisions > 4 && (_tool == 0 || _tool == 1 || _tool == 2))
                        ApplyToolToSelection(Mathf.Clamp(exactBeat - _chart.BeatOfRow(row), 0f, _chart.rowStepBeats));
                    else
                        ApplyToolToSelection();
                    return;
                }
                ClearCellSelection();
            }
            if (_tool == 4 && TrySelectPadAt(row, lane)) return;
            if (_tool == 11 && TrySelectSlideAt(row, lane)) return;
            if (notesMode && _tool == 12)
            {
                ApplyYellowAt(row, exactBeat, local);
                UpdatePlayheadVisual();
                return;
            }
            if (notesMode && _tool == 3)
            {
                PushUndo();
                if (RemoveYellowAt(exactBeat, YellowXFromLocal(local)))
                {
                    _isDirty = true;
                    AfterChartEdited("已擦除第 " + exactBeat.ToString("0.00") + " 拍的黄色音符。", Palette.Muted);
                    UpdatePlayheadVisual();
                    return;
                }
                PopUndoIfUnchanged();
            }
            if (_editMode == ChartEditMode.Tiles && _tool == 5 && _chart.HasTile(row, lane))
            {
                TrySelectTileForFx(row, lane);
                UpdatePlayheadVisual();
                return;
            }
            if (_editMode == ChartEditMode.Tiles && _tool == 5 && _selectedTileRow >= 0)
            {
                _selectedTileRow = _selectedTileLane = -1;
                RefreshTileFxUI();
            }
            if (_tool == 9 || _tool == 10) { HandleHoldClick(row, lane, notesMode ? exactBeat : -1f); UpdatePlayheadVisual(); return; }
            float applyBeat = notesMode ? exactBeat : -1f;
            if (notesMode && _tool == 3)
            {
                float hitBeat;
                if (TryHitExistingNoteIcon(local, row, vr, lane, out hitBeat)) applyBeat = hitBeat;
            }
            ApplyToolAt(row, lane, applyBeat);
            UpdatePlayheadVisual();
        }

        /// <summary>v29: one undoable operation that clears notes/pads/slides/holds covered by the drag selection.</summary>
        private void DeleteSelectedCells()
        {
            if (!_hasCellSelection) return;
            int rows = _selMaxRow - _selMinRow + 1;
            int cols = _selMaxLane - _selMinLane + 1;
            int r0 = _selMinRow, r1 = _selMaxRow, l0 = _selMinLane, l1 = _selMaxLane;
            PushUndo();
            bool changed = false;
            // v56: clear by the selection's beat interval × lane interval in one pass. This cannot miss a note
            // because of row helpers, duplicate beats, free snapping or an icon drawn on a subdivision boundary.
            float b0 = _chart.BeatOfRow(r0), b1 = _chart.BeatOfRow(r1 + 1);
            float pe = 0.0001f;
            if (_chart.notes != null)
            {
                int before = _chart.notes.Length;
                var nl = new List<NoteData>(_chart.notes);
                nl.RemoveAll(n => n != null && n.lane >= l0 && n.lane <= l1 && n.beat >= b0 - pe && n.beat < b1 - pe);
                if (nl.Count != before) { _chart.notes = nl.ToArray(); changed = true; }
            }
            if (_chart.holds != null)
            {
                int before = _chart.holds.Length;
                var hl = new List<HoldData>(_chart.holds);
                hl.RemoveAll(h => h != null && h.lane >= l0 && h.lane <= l1 && h.beat < b1 - pe &&
                                  h.beat + Mathf.Max(0.0001f, h.lengthBeats) > b0 + pe);
                if (hl.Count != before) { _chart.holds = hl.ToArray(); changed = true; }
            }
            if (_chart.yellowNotes != null)
            {
                float minX = ChartData.LaneCenterX(l0) - 1f, maxX = ChartData.LaneCenterX(l1) + 1f;
                var yl = new List<YellowData>(_chart.yellowNotes);
                int before = yl.Count;
                yl.RemoveAll(y => y != null && y.beat >= b0 - pe && y.beat < b1 - pe && y.x >= minX - pe && y.x <= maxX + pe);
                if (yl.Count != before) { _chart.yellowNotes = yl.ToArray(); changed = true; }
            }
            if (_editMode != ChartEditMode.Notes)
            {
                for (int r = r0; r <= r1; r++)
                    for (int l = l0; l <= l1; l++)
                    {
                        changed |= RemovePadAt(r, l);
                        changed |= ClearSlideAt(r, l);
                    }
            }
            if (changed)
            {
                _isDirty = true;
                AfterChartEdited("已批量清除选区（" + rows + " × " + cols + " = " + (rows * cols) + " 格）内的光块、黄符、跳板、长条或平移砖。选区保留，可继续换笔刷批量应用；Esc 取消。", Palette.Muted);
            }
            else
            {
                PopUndoIfUnchanged();
                SetStatus("选区里没有可清除的光块、黄符、跳板、长条或平移砖。", Palette.Dim);
            }
        }

        /// <summary>v30: apply the currently selected brush to every cell of the drag rectangle in one undo step.</summary>
        private void ApplyToolToSelection(float subOffset = -1f)
        {
            if (!_hasCellSelection) return;
            if (_tool == 3) { DeleteSelectedCells(); return; }
            int r0 = _selMinRow, r1 = _selMaxRow, l0 = _selMinLane, l1 = _selMaxLane;
            int rows = r1 - r0 + 1, cols = l1 - l0 + 1;
            PushUndo();
            if (_tool == 12)
            {
                var yl = new List<YellowData>(_chart.yellowNotes ?? new YellowData[0]);
                for (int r = r0; r <= r1; r++) for (int l = l0; l <= l1; l++)
                {
                    float beat = _chart.BeatOfRow(r), x = ChartData.LaneCenterX(l);
                    yl.RemoveAll(y => y != null && Mathf.Abs(y.beat - beat) < 0.012f && Mathf.Abs(y.x - x) < 0.2f);
                    EnsureLaneActive(l);
                    if (!_chart.IsAirBeat(beat)) EnsureTileSolid(r, l);
                    yl.Add(new YellowData { beat = beat, x = x, height = _chart.NoteHeightForBeat(beat) });
                }
                _chart.yellowNotes = yl.ToArray();
                _isDirty = true;
                AfterChartEdited("已在选区 " + rows + " × " + cols + " 格批量放置黄色音符。选区保留。", Palette.Gold);
                return;
            }
            _batchApplyingTool = true;
            try
            {
                // Replace conflicting per-cell objects first, so looping rows cannot erase a hold/pad just added above.
                if (_tool == 4)
                {
                    for (int r = r0; r <= r1; r++) for (int l = l0; l <= l1; l++) RemovePadAt(r, l);
                }
                else if (_tool == 11)
                {
                    for (int r = r0; r <= r1; r++) for (int l = l0; l <= l1; l++) ClearSlideAt(r, l);
                }
                else if (_tool == 9 || _tool == 10)
                {
                    for (int r = r0; r <= r1; r++) for (int l = l0; l <= l1; l++) RemoveHoldsCoveringCell(r, l);
                }
                for (int r = r0; r <= r1; r++)
                    for (int l = l0; l <= l1; l++)
                        ApplyToolAt(r, l, subOffset >= 0f ? _chart.BeatOfRow(r) + subOffset : -1f);
            }
            finally { _batchApplyingTool = false; }
            _isDirty = true;
            AfterChartEdited("已对选区（" + rows + " × " + cols + " = " + (rows * cols) + " 格）批量应用「" + ToolNames[_tool] + "」笔刷。选区保留，可继续换笔刷批量应用；Esc 取消。", ToolColors[_tool]);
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
            ClearCellSelection();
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
            RefreshTileFxUI();
            UpdateNoteDivUI();
            SetStatus(message, color);
        }

        private void ApplyToolAt(int row, int lane, float exactBeat = -1f)
        {
            if (!_batchApplyingTool) PushUndo();
            // All 11 lanes are visible/editable. Painting in an outer lane automatically enables it
            // (default charts keep only the middle five lanes active).
            if (_tool != 3 && (lane < _chart.LaneMin || lane > _chart.LaneMax)) EnsureLaneActive(lane);
            string msg = "";
            Color msgCol = Palette.Muted;
            float beat = _chart.BeatOfRow(row);
            bool exact = exactBeat >= 0f;
            float useBeat = exact ? exactBeat : beat;
            if (_tool == 3) // eraser
            {
                bool changed = exact ? RemoveNotesAtBeat(useBeat, lane) : RemoveNotesInCell(row, lane);
                changed |= RemoveHoldsCoveringCell(row, lane);
                if (_editMode != ChartEditMode.Notes)
                {
                    changed |= RemovePadAt(row, lane);
                    changed |= ClearSlideAt(row, lane);
                }
                if (!changed)
                {
                    PopUndoIfUnchanged();
                    SetStatus(_editMode == ChartEditMode.Notes ? "这个细分格没有音符可擦除。右键也可以清除。" : "该格没有光块、跳板或平移砖可擦除。右键也可以清除。", Palette.Dim);
                    return;
                }
                msg = _editMode == ChartEditMode.Notes ? "已擦除第 " + useBeat.ToString("0.00") + " 拍 / 轨道 " + (lane + 1) + " 的音符。"
                                                       : "已擦除第 " + beat.ToString("0.0") + " 拍 / 轨道 " + (lane + 1) + " 的光块、跳板或平移砖。";
            }
            else if (_tool == 0 || _tool == 1 || _tool == 2)
            {
                EnsureTileSolid(row, lane);
                if (exact) RemoveNotesAtBeat(useBeat, lane); else RemoveNotesInCell(row, lane);
                float h = _chart.NoteHeightForBeat(useBeat);
                var list = new List<NoteData>(_chart.notes);
                if (_tool == 0) list.Add(new NoteData { beat = useBeat, lane = lane, color = 0, height = h });
                else if (_tool == 1) list.Add(new NoteData { beat = useBeat, lane = lane, color = 1, height = h });
                else
                {
                    list.Add(new NoteData { beat = useBeat, lane = lane, color = 0, height = h });
                    list.Add(new NoteData { beat = useBeat, lane = lane, color = 1, height = h });
                }
                _chart.notes = list.ToArray();
                msgCol = _tool == 0 ? Palette.Cyan : (_tool == 1 ? Palette.Red : Palette.HotPink);
                msg = (_tool == 2 ? "已放置双色和弦" : (_tool == 0 ? "已放置蓝色光块" : "已放置红色光块")) +
                    " · 第 " + (exact ? useBeat.ToString("0.00") : beat.ToString("0.0")) + " 拍 · 轨道 " + (lane + 1) + (h > 1.9f ? "（空中）" : "（地面）") + "。";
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
                ClearSlideAt(row, lane);
                SetFx(row, lane, 'S');
                msg = "已把第 " + beat.ToString("0.0") + " 拍 / 轨道 " + (lane + 1) + " 设为实心砖。";
                msgCol = Palette.Cyan;
            }
            else if (_tool == 6) // void
            {
                ClearTile(row, lane);
                SetFx(row, lane, 'S');
                RemoveNotesInCell(row, lane);
                RemovePadAt(row, lane);
                ClearSlideAt(row, lane);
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
                int to = DefaultSlideToLane(row, lane);
                float st = DefaultSlideStartBeat(row);
                float en = DefaultSlideEndBeat(st);
                var sl = new List<SlideData>(_chart.slides ?? new SlideData[0]);
                sl.Add(new SlideData { row = row, fromLane = lane, toLane = to, startBeat = st, endBeat = en });
                _chart.slides = sl.ToArray();
                _selectedSlideIndex = sl.Count - 1;
                msg = "已在第 " + beat.ToString("0.0") + " 拍 / 轨道 " + (lane + 1) + " 放置平移砖：默认从轨道 " + (lane + 1) + " → " + (to + 1) +
                      "，移动 " + st.ToString("0.00") + " → " + en.ToString("0.00") + " 拍。用右侧四个输入框自定义；右键可删除。";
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
            if (!_batchApplyingTool) AfterChartEdited(msg, msgCol);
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
                if (n.lane == lane && _chart.RowOfBeat(n.beat) == row) { removed = true; continue; }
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

        /// <summary>v17: right-click/eraser on ANY cell covered by a hold removes that whole hold.</summary>
        private bool RemoveHoldsCoveringCell(int row, int lane)
        {
            if (_chart.holds == null || _chart.holds.Length == 0) return false;
            float cellLo = _chart.BeatOfRow(row) - 0.0001f;
            float cellHi = _chart.BeatOfRow(row + 1) - 0.0001f;
            var list = new List<HoldData>();
            bool removed = false;
            for (int i = 0; i < _chart.holds.Length; i++)
            {
                var h = _chart.holds[i];
                if (h == null) continue;
                float hb = h.beat;
                float he = h.beat + Mathf.Max(_chart.rowStepBeats, h.lengthBeats);
                if (h.lane == lane && hb < cellHi && he > cellLo + 0.0001f) { removed = true; continue; }
                list.Add(h);
            }
            if (removed) _chart.holds = list.ToArray();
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
            if (_chart.yellowNotes != null)
            {
                for (int i = 0; i < _chart.yellowNotes.Length; i++)
                {
                    var y = _chart.yellowNotes[i];
                    if (y != null) y.height = _chart.NoteHeightForBeat(y.beat);
                }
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
            float oldPreviewDuration = _chart.PreviewDurationSec;
            bool previewWasFull = _chart.previewStartSec <= 0.001f && Mathf.Abs(_chart.previewEndSec - oldPreviewDuration) <= 0.15f;
            _chart.bpm = newBpm;
            bool hasAudio = !string.IsNullOrEmpty(_chart.audioName);
            if (hasAudio)
            {
                // The imported recording always stays the real song. Keep its playable length in beats in sync
                // with the new BPM instead of silently swapping to a metronome when BPM != sourceBpm.
                AudioClip clip = _app.Audio.Clip(_chart.audioName);
                float newLength = clip != null && clip.length > 0.05f
                    ? _chart.BeatAtSeconds(clip.length)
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
            if (previewWasFull) _chart.previewEndSec = _chart.PreviewDurationSec;
            _chart.NormalizePreviewRange();
            _isDirty = true;
            _playheadBeat = Mathf.Clamp(_playheadBeat, 0f, MaxPlayheadBeat);
            SnapScrollToPlayhead();
            RefreshHeaderFields();
            RedrawGrid();
            UpdatePlayheadVisual();
            UpdatePositionInfo();
            SetStatus("BPM 已设为 " + newBpm + "。" + (hasAudio
                    ? "试听/试玩继续使用原曲；已按新速度图重算总拍数为 " + _chart.lengthBeats.ToString("0.#") + " 拍（约 " + _chart.PreviewDurationSec.ToString("0.0") + " 秒）。已写音符的拍号位置不变。"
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
            ClearCellSelection();
            _chart = chart;
            _chart.EnsureDefaults();
            _chart.isBuiltIn = builtIn;
            _chart.EnsureRowBuffer();
            _isDirty = false;
            _undo.Clear();
            _selectedPadBeat = -1f;
            _selectedPadLane = -1;
            _selectedSlideIndex = -1;
            _holdAnchorActive = false;
            _holdAnchorRow = -1;
            _holdAnchorLane = -1;
            _selectedTileRow = _selectedTileLane = -1;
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
            _chart.noteCount = _chart.notes.Length + (_chart.holds != null ? _chart.holds.Length : 0) +
                               (_chart.yellowNotes != null ? _chart.yellowNotes.Length : 0);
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
                bool reloadInPlace = string.Equals(Path.GetFullPath(src), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase);
                string temp = "";
                if (!reloadInPlace)
                {
                    // Decode a private copy first. The currently attached song is replaced only after the new one decoded successfully.
                    temp = Path.Combine(CustomAssetDir, ".import-" + Guid.NewGuid().ToString("N") + ext);
                    File.Copy(src, temp, false);
                }
                StartCoroutine(ImportSongRoutine(dest, temp, reloadInPlace));
            }
            catch (Exception e) { SetStatus("导入歌曲失败：" + e.Message, Palette.Red); }
        }

        private IEnumerator ImportSongRoutine(string dest, string temp, bool reloadInPlace)
        {
            SetStatus("正在读取歌曲……", Palette.Gold);
            AudioClip clip = null;
            string err = null;
            yield return _app.Audio.DecodeAudioFileRoutine(reloadInPlace ? dest : temp, (c, e) => { clip = c; err = e; });
            if (clip == null)
            {
                try { if (!string.IsNullOrEmpty(temp) && File.Exists(temp)) File.Delete(temp); } catch { }
                SetStatus("导入歌曲失败：" + (string.IsNullOrEmpty(err) ? "无法解码这个音频文件" : err), Palette.Red);
                yield break;
            }
            if (!reloadInPlace)
            {
                try { SaveSystem.ReplaceFileAtomically(temp, dest); }
                catch (Exception e)
                {
                    Destroy(clip);
                    try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                    SetStatus("导入歌曲失败：无法替换歌曲文件（" + e.Message + "），原歌曲保持不变。", Palette.Red);
                    yield break;
                }
            }
            string oldAudio = _chart.audioName;
            _app.Audio.CacheFileClip(dest, clip);
            if (!string.IsNullOrEmpty(oldAudio) && !string.Equals(oldAudio, dest, StringComparison.OrdinalIgnoreCase))
                _app.Audio.ForgetClip(oldAudio);
            _chart.audioName = dest;
            _chart.sourceBpm = _chart.bpm;
            // Extend the chart to cover the full imported recording (never shrink existing authored notes).
            float oldPreviewDuration = _chart.PreviewDurationSec;
            bool previewWasFullSong = _chart.previewStartSec <= 0.001f && Mathf.Abs(_chart.previewEndSec - oldPreviewDuration) <= 0.15f;
            float songBeats = _chart.BeatAtSeconds(clip.length);
            float rounded = Mathf.Max(_chart.rowStepBeats * 4f, Mathf.Round(songBeats / _chart.rowStepBeats) * _chart.rowStepBeats);
            if (rounded > _chart.lengthBeats) _chart.lengthBeats = rounded;
            if (previewWasFullSong) _chart.previewEndSec = _chart.PreviewDurationSec;
            _chart.NormalizePreviewRange();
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
                // v18: store a real center-cropped 1:1 PNG (512×512) so the square cover frame is filled exactly.
                string dest = Path.Combine(CustomAssetDir, SafeAssetPart(_chart.id) + "_cover.png");
                if (!ArtLib.WriteSquareCover(src, dest, 512))
                {
                    SetStatus("无法读取这张图片（或尺寸太小），曲绘没有改变。", Palette.Red);
                    return;
                }
                ArtLib.Forget(dest);
                var sp = ArtLib.Spr(dest);
                if (sp == null) { SetStatus("无法读取这张图片，曲绘没有改变。", Palette.Red); return; }
                _chart.jacket = dest;
                _isDirty = true;
                RefreshHeaderFields();
                SetStatus("曲绘已按中心裁剪为 1:1（" + sp.texture.width + "×" + sp.texture.height + " PNG）并导入：" + Path.GetFileName(dest) +
                          "。会完整铺满方形曲绘框，不会留白或突出。保存后选曲与结算会显示新曲绘。", Palette.Cyan);
            }
            catch (Exception e) { SetStatus("导入曲绘失败：" + e.Message, Palette.Red); }
        }

        private void TogglePreview()
        {
            if (_previewing) StopPreview(false, false);
            else StartPreview();
        }

        // ---- v34 dev QA hooks: drive the same SetEditMode / EditorClick / field handlers as the real UI ----
        public void DevV34Mode(bool tiles) { SetEditMode(tiles ? ChartEditMode.Tiles : ChartEditMode.Notes); }
        public void DevV34SelectTool(int idx) { SelectTool(idx, false); }
        public void DevV34NoteDiv(int n) { SetNoteDivisions(n); }
        public void DevV34FxKind(string kind) { SetTileFxKind(kind); }
        public void DevV34FxField(string field, string raw)
        {
            FxFieldId id;
            if (Enum.TryParse(field, true, out id)) OnFxFieldEdited(id, raw);
        }
        public void DevV34ToggleLoop() { ToggleFxLoop(); }
        public void DevV34CycleEase() { CycleFxEase(); }
        public void DevV34CycleDir() { CycleFxDir(); }
        public void DevV34TogglePosture() { ToggleFxPosture(); }
        public ChartData DevV34ChartCopy() { return _chart.Clone(); }
        public void DevV34StartTestPlay() { _playheadBeat = 0f; SnapScrollToPlayhead(); RedrawGrid(); StartTestPlay(); }
        public bool DevV34ClickSub(int row, int lane, float cellFrac, bool rightClick = false)
        {
            if (_chart == null || row < 0 || row >= _chart.RowCount || lane < 0 || lane >= EditorLaneCount) return false;
            _playheadBeat = Mathf.Clamp(_chart.BeatOfRow(row), 0f, MaxPlayheadBeat);
            SnapScrollToPlayhead();
            RedrawGrid();
            UpdatePlayheadVisual();
            UpdatePositionInfo();
            int vr = _viewRowStart + (_visibleRows - 1) - row;
            if (vr < 0 || vr >= _visibleRows) return false;
            float colW = (GridWidth - RulerWidth) / EditorLaneCount;
            float x = RulerWidth + (lane + 0.5f) * colW;
            float y = vr * _rowHeight + _previewFrac * _rowHeight + Mathf.Clamp01(cellFrac) * _rowHeight;
            EditorClick(new Vector2(x, -y), rightClick ? PointerEventData.InputButton.Right : PointerEventData.InputButton.Left);
            return true;
        }

        /// <summary>v52 QA: right/left click the visual centre of an existing note icon, exactly as a player would.</summary>
        public string DevV52NoteIconInfo(int noteIndex)
        {
            if (_chart == null || _chart.notes == null || noteIndex < 0 || noteIndex >= _chart.notes.Length) return "none";
            var n = _chart.notes[noteIndex];
            int row = Mathf.FloorToInt(n.beat / _chart.rowStepBeats + 0.0001f);
            float frac = Mathf.Clamp01((n.beat - _chart.BeatOfRow(row)) / Mathf.Max(0.0001f, _chart.rowStepBeats));
            float centerFromRowTop = _rowHeight * frac;
            return "idx=" + noteIndex + " beat=" + n.beat.ToString("0.0000") + " lane=" + n.lane + " row=" + row + " color=" + n.color +
                   " rowH=" + _rowHeight.ToString("0.0") + " iconFrac=" + (centerFromRowTop / _rowHeight).ToString("0.00000");
        }

        public bool DevV52FocusNote(int noteIndex)
        {
            if (_chart == null || _chart.notes == null || noteIndex < 0 || noteIndex >= _chart.notes.Length) return false;
            var n = _chart.notes[noteIndex];
            int row = Mathf.FloorToInt(n.beat / _chart.rowStepBeats + 0.0001f);
            if (row < 0 || row >= _chart.RowCount) return false;
            _playheadBeat = Mathf.Clamp(_chart.BeatOfRow(row), 0f, MaxPlayheadBeat);
            SnapScrollToPlayhead(); RedrawGrid(); UpdatePlayheadVisual(); UpdatePositionInfo();
            return true;
        }

        public bool DevV52ClickNoteIcon(int noteIndex, bool rightClick)
        {
            if (!DevV52FocusNote(noteIndex)) return false;
            var n = _chart.notes[noteIndex];
            int row = Mathf.FloorToInt(n.beat / _chart.rowStepBeats + 0.0001f);
            int vr = _viewRowStart + (_visibleRows - 1) - row;
            if (vr < 0 || vr >= _visibleRows) return false;
            float frac = Mathf.Clamp01((n.beat - _chart.BeatOfRow(row)) / Mathf.Max(0.0001f, _chart.rowStepBeats));
            float cy = vr * _rowHeight + _previewFrac * _rowHeight + _rowHeight * frac;
            float colW = (GridWidth - RulerWidth) / EditorLaneCount;
            float cx = RulerWidth + (n.lane + 0.5f) * colW;
            EditorClick(new Vector2(cx, -cy), rightClick ? PointerEventData.InputButton.Right : PointerEventData.InputButton.Left);
            return true;
        }

        public string DevV52ClearProbe()
        {
            return DevV34Probe() + " status=\"" + (_statusText != null ? _statusText.text : "") + "\"";
        }
        public int DevV52NoteCount() { return _chart != null && _chart.notes != null ? _chart.notes.Length : 0; }

        /// <summary>v54 QA: the real pointer path — hover highlights a subdivision slot, then the same local pointer
        /// clicks to place a note. Reports the highlight rectangle and the stored/drawn note position in the same row.</summary>
        public string DevV54HoverPlace(int row, int lane, float cellFrac, bool click = true)
        {
            if (_chart == null || row < 0 || row >= _chart.RowCount) return "bad-row";
            _playheadBeat = Mathf.Clamp(_chart.BeatOfRow(row), 0f, MaxPlayheadBeat);
            SnapScrollToPlayhead(); RedrawGrid(); UpdatePlayheadVisual(); UpdatePositionInfo();
            int vr = _viewRowStart + (_visibleRows - 1) - row;
            float colW = (GridWidth - RulerWidth) / EditorLaneCount;
            float x = RulerWidth + (lane + 0.5f) * colW;
            float y = vr * _rowHeight + _previewFrac * _rowHeight + Mathf.Clamp01(cellFrac) * _rowHeight;
            Vector2 local = new Vector2(x, -y);
            EditorPointerDown(local, PointerEventData.InputButton.Left);
            EditorPointerMove(local);
            float hTop = _hoverRect != null && _hoverRect.gameObject.activeSelf ? -_hoverRect.anchoredPosition.y : -1f;
            float hH = _hoverRect != null ? _hoverRect.sizeDelta.y : -1f;
            int before = _chart.notes.Length;
            if (click) EditorClick(local, PointerEventData.InputButton.Left);
            int after = _chart.notes.Length;
            string placed = "none";
            for (int i = 0; i < _chart.notes.Length; i++)
            {
                var n = _chart.notes[i];
                if (n == null || n.lane != lane || n.beat < _chart.BeatOfRow(row) - 0.0001f || n.beat >= _chart.BeatOfRow(row + 1) - 0.0001f) continue;
                float frac = Mathf.Clamp01((n.beat - _chart.BeatOfRow(row)) / _chart.rowStepBeats);
                placed = "beat=" + n.beat.ToString("0.0000") + " iconCenterInRow=" + (_rowHeight * frac).ToString("0.00");
            }
            float rowTop = vr * _rowHeight + _previewFrac * _rowHeight;
            return "cellFrac=" + cellFrac.ToString("0.000") + " hoverTopInRow=" + (hTop - rowTop).ToString("0.00") + " hoverCenterInRow=" + (hTop + hH * 0.5f - rowTop).ToString("0.00") + " hoverH=" + hH.ToString("0.00") +
                   " counts=" + before + "->" + after + " " + placed + " status=\"" + (_statusText != null ? _statusText.text : "") + "\"";
        }
        public void DevV54ZoomForQA(int index) { ChangeZoom(Mathf.Clamp(index, 0, RowHeights.Length - 1) - _zoomIndex); }
        public void DevV54ClearSelectionForQA() { ClearCellSelection(); }
        public void DevV55SetPreviewSpeed(float value) { SetPreviewSpeed(value); }
        public float DevPreviewSpeedForQA() { return _previewSpeed; }
        public string DevV58SetTileColor(int row, int lane, float hue, float saturation)
        {
            DevV34Mode(true); DevV34SelectTool(5); DevClickCellForQA(row, lane);
            OnTileColorPicked(Mathf.Clamp01(hue), 1f - Mathf.Clamp01(saturation));
            ApplyTileColorSelection();
            return "hex=" + _chart.TileColorHex(row, lane) + " entries=" + (_chart.tileColors != null ? _chart.tileColors.Length : 0) + " fx=" + (_chart.TileEffectAt(row, lane) != null);
        }
        public string DevV58OpenColorChooser()
        {
            OpenTileColorChooser();
            return "active=" + (_tileColorChooser != null && _tileColorChooser.gameObject.activeSelf) +
                   " spectrum=" + (_tileColorTexture != null ? _tileColorTexture.width + "x" + _tileColorTexture.height : "none");
        }
        public void DevV58CloseColorChooser() { CloseTileColorChooser(); }
        public string DevV54HoverState()
        {
            if (_hoverRect == null) return "no-hover";
            float top = -_hoverRect.anchoredPosition.y;
            return "active=" + _hoverRect.gameObject.activeSelf + " row=" + _hoverRow + " lane=" + _hoverLane + " beat=" + _hoverBeat.ToString("0.0000") +
                   " topAbs=" + top.ToString("0.0") + " centerAbs=" + (top + _hoverRect.sizeDelta.y * 0.5f).ToString("0.0") + " h=" + _hoverRect.sizeDelta.y.ToString("0.0");
        }
        public string DevV57Notes()
        {
            var sb = new System.Text.StringBuilder();
            if (_chart.notes != null)
                for (int i = 0; i < _chart.notes.Length; i++)
                {
                    var n = _chart.notes[i];
                    if (n == null) continue;
                    if (sb.Length > 0) sb.Append(" | ");
                    sb.Append(n.beat.ToString("0.00000")).Append("@lane").Append(n.lane).Append(" row").Append(_chart.RowOfBeat(n.beat));
                }
            return "notes=" + (_chart.notes != null ? _chart.notes.Length : 0) + " [" + sb + "]";
        }
        private static Vector2 DevRectCenterScreen(RectTransform rt)
        {
            Vector3 local = new Vector3((0.5f - rt.pivot.x) * rt.rect.width, (0.5f - rt.pivot.y) * rt.rect.height, 0f);
            return RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(local));
        }
        public string DevV57HoverScreen() { return _hoverRect != null && _hoverRect.gameObject.activeSelf ? "hoverXY=" + DevRectCenterScreen(_hoverRect).ToString("0.0") + " h=" + _hoverRect.sizeDelta.y.ToString("0.00") : "hover=inactive"; }
        public string DevV57IconScreens()
        {
            var sb = new System.Text.StringBuilder();
            if (_gridVisuals != null)
                foreach (var rt in _gridVisuals.GetComponentsInChildren<RectTransform>(true))
                {
                    if (!rt.name.StartsWith("NoteIcon@", System.StringComparison.Ordinal)) continue;
                    if (sb.Length > 0) sb.Append(" | ");
                    sb.Append(rt.name.Substring("NoteIcon@".Length)).Append(":y=").Append(DevRectCenterScreen(rt).y.ToString("0.0")).Append(" h=").Append(rt.rect.height.ToString("0.0"));
                }
            return "iconScreens=" + sb;
        }

        /// <summary>v39 QA: click at any horizontal fraction of a lane (0.5 = centre, 1.0 = seam to the next lane).</summary>
        public bool DevV39YellowClick(int row, int lane, float cellFrac, float colFrac)
        {
            if (_chart == null || row < 0 || row >= _chart.RowCount || lane < 0 || lane >= EditorLaneCount) return false;
            _playheadBeat = Mathf.Clamp(_chart.BeatOfRow(row), 0f, MaxPlayheadBeat);
            SnapScrollToPlayhead();
            RedrawGrid();
            UpdatePlayheadVisual();
            UpdatePositionInfo();
            int vr = _viewRowStart + (_visibleRows - 1) - row;
            if (vr < 0 || vr >= _visibleRows) return false;
            float colW = (GridWidth - RulerWidth) / EditorLaneCount;
            float x = RulerWidth + (lane + Mathf.Clamp01(colFrac)) * colW;
            float y = vr * _rowHeight + _previewFrac * _rowHeight + Mathf.Clamp01(cellFrac) * _rowHeight;
            EditorClick(new Vector2(x, -y), PointerEventData.InputButton.Left);
            return true;
        }

        public string DevV39YellowProbe()
        {
            int n = _chart.yellowNotes != null ? _chart.yellowNotes.Length : 0;
            string last = "none";
            if (n > 0)
            {
                var y = _chart.yellowNotes[n - 1];
                last = y.beat.ToString("0.000") + "/x" + y.x.ToString("0.0");
            }
            return "yellowCount=" + n + " last=" + last + " tool=" + _tool + " noteDiv=" + _noteDivisions;
        }
        public string DevV34Probe()
        {
            string s = "mode=" + _editMode + " tool=" + _tool + " zoom=" + _zoomIndex + " rowH=" + _rowHeight.ToString("0") +
                       " visibleRows=" + _visibleRows + " noteDiv=" + _noteDivisions + " noteStep=" + NoteStepBeats.ToString("0.00000") +
                       " notes=" + (_chart.notes != null ? _chart.notes.Length : 0) + " selectedRow=" + _selectedTileRow + " selectedLane=" + _selectedTileLane;
            var e = SelectedTileFx();
            if (e != null) s += " fx=" + e.kind + " start=" + e.startBeat.ToString("0.000") + " end=" + e.endBeat.ToString("0.000") +
                                " startPos=" + e.startX.ToString("0.0") + "," + e.startY.ToString("0.0") + "," + e.startZ.ToString("0.0") +
                                " endPos=" + e.endX.ToString("0.0") + "," + e.endY.ToString("0.0") + "," + e.endZ.ToString("0.0") +
                                " speed=" + e.speed.ToString("0.0") + " dir=" + e.direction + " posture=" + e.posture + " loop=" + e.loop + " easing=" + e.easing;
            if (_chart.notes != null)
            {
                float minStep = 999f;
                for (int i = 1; i < _chart.notes.Length; i++)
                {
                    if (_chart.notes[i] == null || _chart.notes[i - 1] == null) continue;
                    float db = Mathf.Abs(_chart.notes[i].beat - _chart.notes[i - 1].beat);
                    if (db > 0.0001f && db < minStep) minStep = db;
                }
                if (minStep < 900f) s += " smallestNoteGap=" + minStep.ToString("0.00000");
            }
            return s;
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
                   " lengthBeats=" + _chart.lengthBeats.ToString("0.0") + " clip=" + (_previewAudio != null && _previewAudio.clip != null ? _previewAudio.clip.name : "-") +
                   " speed=" + _previewSpeed.ToString("0.00") + " off=" + _chart.musicOffsetMs.ToString("0.0") +
                   " audioTime=" + (_previewAudio != null ? _previewAudio.time.ToString("0.000") : "-") +
                   " previewSec=" + _chart.previewStartSec.ToString("0.00") + ".." + _chart.previewEndSec.ToString("0.00") +
                   " zoom=" + _zoomIndex + " rowH=" + _rowHeight.ToString("0") + " visibleRows=" + _visibleRows +
                   " pos=\"" + (_positionInfo != null ? _positionInfo.text : "") + "\"";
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

        /// <summary>Dev-QA: send a real left-pointer-down to the vertical progress rail at the given 0..1 height.</summary>
        public bool DevProgressClickForQA(float normalized)
        {
            if (_progressRail == null) return false;
            var input = _progressRail.GetComponent<EditorProgressInput>();
            if (input == null) return false;
            float t = Mathf.Clamp01(normalized);
            var r = _progressRail.rect;
            Vector3 world = _progressRail.TransformPoint(new Vector3(r.center.x, Mathf.Lerp(r.yMin, r.yMax, t), 0f));
            var e = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, world)
            };
            input.OnPointerDown(e);
            return true;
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

        /// <summary>Dev-QA: click a visible grid cell through the real EditorClick path after scrolling it into view.</summary>
        public bool DevClickCellForQA(int row, int lane, bool rightClick = false)
        {
            if (_chart == null || row < 0 || row >= _chart.RowCount || lane < 0 || lane >= EditorLaneCount) return false;
            _playheadBeat = Mathf.Clamp(_chart.BeatOfRow(row), 0f, MaxPlayheadBeat);
            SnapScrollToPlayhead();
            RedrawGrid();
            UpdatePlayheadVisual();
            UpdatePositionInfo();
            int vr = _viewRowStart + (_visibleRows - 1) - row;
            if (vr < 0 || vr >= _visibleRows) return false;
            float colW = (GridWidth - RulerWidth) / EditorLaneCount;
            float x = RulerWidth + (lane + 0.5f) * colW;
            float y = vr * _rowHeight + _previewFrac * _rowHeight + _rowHeight * 0.5f;
            EditorClick(new Vector2(x, -y), rightClick ? PointerEventData.InputButton.Right : PointerEventData.InputButton.Left);
            return true;
        }

        /// <summary>v29: drive the same pointer-down/begin-drag/drag/end-drag methods the grid input uses.</summary>
        public bool DevDragSelectForQA(int rowA, int laneA, int rowB, int laneB, bool simulateReleaseClick = false)
        {
            if (_chart == null || rowA < 0 || rowB < 0 || rowA >= _chart.RowCount || rowB >= _chart.RowCount ||
                laneA < 0 || laneB < 0 || laneA >= EditorLaneCount || laneB >= EditorLaneCount) return false;
            _playheadBeat = Mathf.Clamp(_chart.BeatOfRow(rowA), 0f, MaxPlayheadBeat);
            SnapScrollToPlayhead();
            RedrawGrid();
            UpdatePlayheadVisual();
            UpdatePositionInfo();
            int vrA = _viewRowStart + (_visibleRows - 1) - rowA;
            int vrB = _viewRowStart + (_visibleRows - 1) - rowB;
            if (vrA < 0 || vrA >= _visibleRows || vrB < 0 || vrB >= _visibleRows) return false;
            float colW = (GridWidth - RulerWidth) / EditorLaneCount;
            Vector2 a = new Vector2(RulerWidth + (laneA + 0.5f) * colW, -(vrA * _rowHeight + _previewFrac * _rowHeight + _rowHeight * 0.5f));
            Vector2 b = new Vector2(RulerWidth + (laneB + 0.5f) * colW, -(vrB * _rowHeight + _previewFrac * _rowHeight + _rowHeight * 0.5f));
            EditorPointerDown(a, PointerEventData.InputButton.Left);
            EditorDragBegin(a, PointerEventData.InputButton.Left);
            EditorDragUpdate(a);
            EditorDragUpdate(b);
            if (simulateReleaseClick) EditorClick(b, PointerEventData.InputButton.Left); // click-before-EndDrag ordering guard
            EditorDragEnd(b, PointerEventData.InputButton.Left);
            if (simulateReleaseClick) EditorClick(b, PointerEventData.InputButton.Left); // must be suppressed by drag-end frame guard
            return _hasCellSelection;
        }

        public string DevSelectionProbe()
        {
            return "has=" + _hasCellSelection + " dragging=" + _dragSelecting +
                   " rows=" + (_hasCellSelection ? _selMinRow + ".." + _selMaxRow : "-") +
                   " lanes=" + (_hasCellSelection ? (_selMinLane + 1) + ".." + (_selMaxLane + 1) : "-") +
                   " count=" + (_hasCellSelection ? (_selMaxRow - _selMinRow + 1) * (_selMaxLane - _selMinLane + 1) : 0) +
                   " rect=" + (_selectionRect != null && _selectionRect.gameObject.activeSelf
                       ? _selectionRect.anchoredPosition.x.ToString("0.0") + "," + _selectionRect.anchoredPosition.y.ToString("0.0") + " " +
                         _selectionRect.sizeDelta.x.ToString("0.0") + "x" + _selectionRect.sizeDelta.y.ToString("0.0")
                       : "off") +
                   " notes=" + (_chart.notes != null ? _chart.notes.Length : 0) +
                   " holds=" + (_chart.holds != null ? _chart.holds.Length : 0) +
                   " pads=" + (_chart.pads != null ? _chart.pads.Length : 0) +
                   " slides=" + (_chart.slides != null ? _chart.slides.Length : 0) +
                   " undo=" + _undo.Count;
        }

        public void DevDeleteSelectionForQA() { DeleteSelectedCells(); }

        public string DevRegionStats(int r0, int r1, int l0, int l1)
        {
            int present = 0, gap = 0, drop = 0, fly = 0, slide = 0;
            r0 = Mathf.Clamp(r0, 0, _chart.RowCount - 1); r1 = Mathf.Clamp(r1, 0, _chart.RowCount - 1);
            l0 = Mathf.Clamp(l0, 0, EditorLaneCount - 1); l1 = Mathf.Clamp(l1, 0, EditorLaneCount - 1);
            for (int r = r0; r <= r1; r++)
                for (int l = l0; l <= l1; l++)
                {
                    if (_chart.HasTile(r, l)) present++; else gap++;
                    char f = _chart.FxAt(r)[l];
                    if (f == 'D') drop++; else if (f == 'U') fly++; else if (f == 'X') slide++;
                }
            return "present=" + present + " gap=" + gap + " D=" + drop + " U=" + fly + " X=" + slide +
                   " notes=" + (_chart.notes != null ? _chart.notes.Length : 0) +
                   " pads=" + (_chart.pads != null ? _chart.pads.Length : 0) +
                   " holds=" + (_chart.holds != null ? _chart.holds.Length : 0);
        }

        public string DevSlideProbe()
        {
            var s = SelectedSlide();
            int xs = 0;
            if (_chart.rows != null)
                for (int r = 0; r < _chart.rows.Length; r++) if (_chart.rows[r] != null && _chart.rows[r].fx != null) foreach (char c in _chart.rows[r].fx) if (c == 'X') xs++;
            return "tool=" + _tool + " slides=" + (_chart.slides != null ? _chart.slides.Length : 0) + " X=" + xs +
                   " selected=" + (s != null ? s.row + "/from" + (s.fromLane + 1) + "/to" + (s.toLane + 1) + "/start" + s.startBeat.ToString("0.00") + "/end" + s.endBeat.ToString("0.00") : "none") +
                   " title=\"" + (_slideTitle != null ? _slideTitle.text : "-") + "\"";
        }

        public string DevHoldProbe()
        {
            int n = _chart.holds != null ? _chart.holds.Length : 0;
            var h = n > 0 ? _chart.holds[n - 1] : null;
            return "tool=" + _tool + " anchor=" + _holdAnchorActive + "/row" + _holdAnchorRow + "/lane" + (_holdAnchorLane + 1) +
                   " holds=" + n + " last=" + (h != null ? h.beat.ToString("0.00") + ".." + (h.beat + h.lengthBeats).ToString("0.00") + "/len" + h.lengthBeats.ToString("0.00") + "/lane" + (h.lane + 1) + "/color" + h.color : "none") +
                   " notes=" + (_chart.notes != null ? _chart.notes.Length : 0);
        }

        /// <summary>Dev-QA: exercise the real StartTestPlay gate on a hold-only chart without saving the QA chart.</summary>
        public void DevStartHoldOnlyTestForQA()
        {
            bool wasDirty = _isDirty;
            _isDirty = false;
            StartTestPlay();
            _isDirty = wasDirty;
        }

        private void StartPreview()
        {
            if (_previewing) return;
            ClearCellSelection();
            float startBeat = Mathf.Clamp(Mathf.Round(_playheadBeat / _chart.rowStepBeats) * _chart.rowStepBeats, 0f, Mathf.Max(0f, _chart.lengthBeats - _chart.rowStepBeats));
            if (_previewLoopAB) startBeat = _chart.BeatAtSeconds(_chart.previewStartSec - _chart.musicOffsetMs * 0.001f);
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
                _previewAudio.pitch = _previewSpeed;
                _previewAudio.Play();
                float sec = _chart.SecondsAtBeat(startBeat) + _chart.musicOffsetMs * 0.001f;
                sec = Mathf.Clamp(sec, 0f, Mathf.Max(0f, songClip.length - 0.15f));
                if (sec > 0.01f) _previewAudio.time = sec;
            }
            else
            {
                _previewUseMetro = true;
                string metroSig = _chart.TempoSignature() + "|" + _chart.lengthBeats.ToString("0.###");
                if (_previewMetroClip == null || _previewMetroSig != metroSig)
                {
                    if (_previewMetroClip != null) Destroy(_previewMetroClip);
                    _previewMetroSig = metroSig;
                    _previewMetroClip = AudioManager.CreateClickTrack(_chart, 0f, _chart.lengthBeats, "EditorMetronome");
                }
                _previewAudio.Stop();
                _previewAudio.clip = _previewMetroClip;
                _previewAudio.loop = false;
                _previewAudio.volume = Mathf.Clamp01(_app.Settings.sfx) * _previewMetroVolume;
                _previewAudio.pitch = _previewSpeed;
                _previewAudio.Play();
                float metroStart = _chart.SecondsAtBeat(startBeat);
                if (metroStart > 0.001f) _previewAudio.time = Mathf.Min(metroStart, Mathf.Max(0f, _previewMetroClip.length - 0.02f));
                _previewMetroBeatAnchor = startBeat;
                _previewMetroTimeAnchor = Time.unscaledTime;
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
            if (_previewAudio != null) _previewAudio.pitch = 1f;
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
            StartTestPlay(false);
        }

        private void StartAutoPreview()
        {
            StartTestPlay(true);
        }

        private void StartTestPlay(bool autoplay)
        {
            StopPreview(false, false);
            int noteCount = (_chart.notes != null ? _chart.notes.Length : 0) + (_chart.holds != null ? _chart.holds.Length : 0) +
                            (_chart.yellowNotes != null ? _chart.yellowNotes.Length : 0);
            if (noteCount == 0)
            {
                SetStatus("谱面里还没有光块或长条。先选择蓝块 / 红块 / 长条笔刷放置至少一个可打击物件再试玩。", Palette.Gold);
                return;
            }
            ClearHoldAnchor();
            float sb = Mathf.Max(0f, Mathf.Floor(_playheadBeat / _chart.rowStepBeats) * _chart.rowStepBeats);
            // If we start inside empty/void cells the runner chooses the nearest solid row; the editor cursor stays as-is.
            if (_isDirty) SaveChart(true);
            _app.Audio.PlaySfx("sfx_start", 0.6f);
            _app.StartEditorTest(_chart, sb, autoplay, autoplay ? _previewSpeed : 1f);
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
                float beat;
                bool ended = false;
                if (_previewUseMetro)
                {
                    beat = _chart.BeatAtSeconds(_chart.SecondsAtBeat(_previewMetroBeatAnchor) +
                        (Time.unscaledTime - _previewMetroTimeAnchor) * _previewSpeed);
                    if (beat >= _chart.lengthBeats) ended = true;
                if (_previewAudio != null) _previewAudio.volume = Mathf.Clamp01(_app.Settings.sfx) * _previewMetroVolume;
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
                        beat = _chart.BeatAtSeconds(_previewAudio.time - _chart.musicOffsetMs * 0.001f);
                        if (beat < 0f) beat = 0f;
                        if (_previewAudio.volume != Mathf.Clamp01(_app.Settings.music) * 0.86f)
                            _previewAudio.volume = Mathf.Clamp01(_app.Settings.music) * 0.86f;
                    }
                }
                beat = ApplyABLoopIfNeeded(beat);
                if (ended && _previewUseMetro && _previewLoopAB && ABEndBeat >= _chart.lengthBeats - 0.01f && _previewStartBeat < _chart.lengthBeats - 0.01f)
                    ended = false;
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
                else if (_advOpen)
                {
                    ToggleAdvancedPanel();
                    return;
                }
                else if (_hasCellSelection)
                {
                    ClearCellSelection();
                    SetStatus("已取消框选。", Palette.Muted);
                }
                else
                {
                    BackToMenu();
                }
                return;
            }
            if (ctrl && Input.GetKeyDown(KeyCode.S)) { SaveChart(false); return; }
            if (typing) return;
            if (_hasCellSelection && (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace))) { DeleteSelectedCells(); return; }
            if (ctrl && Input.GetKeyDown(KeyCode.Z)) { Undo(); return; }
            if (ctrl && Input.GetKeyDown(KeyCode.C)) { CopySelectionToClipboard(); return; }
            if (ctrl && Input.GetKeyDown(KeyCode.V)) { PasteClipboardAt(_advTargetBeat); return; }
            if (ctrl && Input.GetKeyDown(KeyCode.M)) { MirrorSelectionByReported(); return; }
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
            bool backToSongSelect = _app.EditorOpenedFromSongSelect;
            _app.DestroyEditorAndEnterMenu(_chart.id);
            // v22: editing launched from song select returns there; editing from the library keeps the old flow.
            if (!backToSongSelect) _app.OpenChartLibrary();
        }
    }

    /// <summary>Pointer bridge for the editor grid (clicks, hover and mouse wheel).</summary>
    public class EditorGridInput : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler, IPointerExitHandler, IScrollHandler, IPointerDownHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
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
            if (controller != null)
            {
                var local = ToLocal(e);
                controller.EditorPointerDown(local, e.button);
                controller.EditorPointerMove(local);
            }
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (controller != null) controller.EditorDragBegin(ToLocal(e), e.button);
        }

        public void OnDrag(PointerEventData e)
        {
            if (controller != null) controller.EditorDragUpdate(ToLocal(e));
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (controller != null) controller.EditorDragEnd(ToLocal(e), e.button);
        }
    }

    /// <summary>v28: pointer bridge for the vertical chart progress rail beside the grid.</summary>
    public class EditorProgressInput : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public ChartEditorController controller;
        public RectTransform rect;

        public void OnPointerDown(PointerEventData e)
        {
            if (controller != null) controller.AcceptProgressPointer(e, rect);
        }

        public void OnDrag(PointerEventData e)
        {
            if (controller != null) controller.AcceptProgressPointer(e, rect);
        }
    }

    /// <summary>v58: normalized pointer bridge for the tile color spectrum (u=left→right, v=top→bottom).</summary>
    public class TileColorSpectrumInput : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public Action<float, float> onPick;
        public void OnPointerDown(PointerEventData e) { Pick(e); }
        public void OnDrag(PointerEventData e) { Pick(e); }
        private void Pick(PointerEventData e)
        {
            var rt = transform as RectTransform;
            if (rt == null || onPick == null) return;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out local)) return;
            var rect = rt.rect;
            float u = Mathf.Clamp01((local.x - rect.xMin) / Mathf.Max(1f, rect.width));
            float topV = Mathf.Clamp01((rect.yMax - local.y) / Mathf.Max(1f, rect.height));
            onPick(u, topV);
        }
    }
}
